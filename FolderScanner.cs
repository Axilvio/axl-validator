using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Text.Json;

namespace axl_validator;

public static class FolderScanner
{
    public static FolderIndex Scan(Endpoint endpoint, CompareOptions options, IProgress<ProgressInfo>? progress, CancellationToken token, string? resumeSessionPath = null, bool resume = true)
    {
        var displayRoot = PathSafety.FullPath(endpoint.Path);
        if (resumeSessionPath != null) PathSafety.EnsureOutputOutsideRoots(resumeSessionPath, displayRoot);
        var scanRoot = options.UseLongPathPrefix ? LongPathUtil.ToExtendedPath(displayRoot) : displayRoot;
        var state = LoadOrCreateState(endpoint, displayRoot, scanRoot, options, resumeSessionPath, resume);
        if (state.Resumed)
            state.Diagnostics.Add(Diagnostic(endpoint, "RESUMED_SCAN", Severity.Important, ".", "Сканирование продолжено из контрольной точки.", "Ранее прочитанные объекты могли измениться.", "Повторить полное сканирование без контрольной точки."));


        var index = new FolderIndex
        {
            EndpointName = endpoint.Name,
            Role = endpoint.Role,
            RootPath = displayRoot,
            CreatedUtc = DateTime.UtcNow,
            Options = options,
            Items = state.Items,
            Diagnostics = state.Diagnostics
        };

        var processedSinceSave = 0;

        while (state.PendingDirectories.Count > 0)
        {
            token.ThrowIfCancellationRequested();
            var current = state.PendingDirectories[^1];
            state.PendingDirectories.RemoveAt(state.PendingDirectories.Count - 1);

            if (!state.ProcessedDirectories.Add(current))
                continue;

            processedSinceSave++;

            if (processedSinceSave % 50 == 0)
                progress?.Report(new ProgressInfo { Status = $"{endpoint.Name}: папок {state.ProcessedDirectories.Count:n0}, объектов {index.Items.Count:n0}" });

            string[] entries;

            try
            {
                if (!PathSafety.IsWithin(scanRoot, current)) throw new IOException("Directory escaped the scan root.");
                PathSafety.RejectReparseAncestors(current);
                entries = Directory.EnumerateFileSystemEntries(current).ToArray();
            }
            catch (Exception ex) when (IsExpectedIoException(ex))
            {
                index.Diagnostics.Add(Diagnostic(endpoint, "SCAN_ERROR", Severity.Critical, Relative(scanRoot, current), ex.Message, "Нет доступа, путь недоступен, файл занят или SMB-сессия открыта под другим пользователем.", "Проверьте права и подключение к выбранному ресурсу; повторите проверку, не отключая другие SMB-сеансы."));
                continue;
            }

            var visible = new List<string>();

            foreach (var entry in entries)
            {
                token.ThrowIfCancellationRequested();
                var rel = Relative(scanRoot, entry);

                if (PatternMatcher.IsExcluded(rel, options.Exclusions))
                    continue;

                if (options.IncludeOnlyRelativeRoots.Count > 0 && !IsIncluded(rel, options.IncludeOnlyRelativeRoots))
                    continue;

                visible.Add(entry);

                if (options.DetectLongPaths && LongPathUtil.FromExtendedPath(entry).Length >= options.LongPathWarningLimit)
                    index.Diagnostics.Add(Diagnostic(endpoint, "LONG_PATH_WARNING", Severity.Warning, rel, $"Длина полного пути: {LongPathUtil.FromExtendedPath(entry).Length} символов.", "Старые приложения и копировщики могут не обработать путь.", "Включить Long Paths или сократить структуру папок."));

                if (options.CheckFilenameCompatibility)
                    index.Diagnostics.AddRange(CompatibilityChecker.Check(endpoint.Name, endpoint.Role, rel));

                try
                {
                    var attr = File.GetAttributes(entry);
                    if ((attr & FileAttributes.ReparsePoint) != 0)
                    {
                        index.Diagnostics.Add(Diagnostic(endpoint, "REPARSE_POINT_SKIPPED", Severity.Important, rel, "Точка повторной обработки пропущена.", "Ссылка может вести за пределы корня или образовать цикл.", "Проверьте ссылку отдельно; содержимое не сканировалось."));
                        continue;
                    }
                    var isDir = (attr & FileAttributes.Directory) == FileAttributes.Directory;

                    if (isDir)
                    {
                        var item = new ScanItem
                        {
                            EndpointName = endpoint.Name,
                            Role = endpoint.Role,
                            RootPath = displayRoot,
                            RelativePath = rel,
                            Type = ItemTypes.Directory,
                            LastWriteUtc = Directory.GetLastWriteTimeUtc(entry),
                            Attributes = attr.ToString(),
                            AclSddl = options.CheckAcl ? ReadAcl(entry, true, index, endpoint, rel) : "",
                            Owner = options.CheckAcl ? ReadOwner(entry, true) : ""
                        };
                        index.Items.Add(item);
                        state.PendingDirectories.Add(entry);
                    }
                    else
                    {
                        if (options.Mode == CheckMode.StructureOnly)
                            continue;

                        var info = new FileInfo(entry);
                        var item = new ScanItem
                        {
                            EndpointName = endpoint.Name,
                            Role = endpoint.Role,
                            RootPath = displayRoot,
                            RelativePath = rel,
                            Type = ItemTypes.File,
                            Size = info.Exists ? info.Length : null,
                            LastWriteUtc = info.Exists ? info.LastWriteTimeUtc : null,
                            Attributes = attr.ToString(),
                            AclSddl = options.CheckAcl ? ReadAcl(entry, false, index, endpoint, rel) : "",
                            Owner = options.CheckAcl ? ReadOwner(entry, false) : ""
                        };

                        if (options.CheckLockedFiles)
                            CheckLockedFile(endpoint, entry, rel, index);

                        if (!info.Exists || !item.Size.HasValue || !item.LastWriteUtc.HasValue)
                            throw new IOException("File metadata became unavailable.");
                        if (options.CheckHash)
                        {
                            item.Sha256 = ComputeSha256(entry, endpoint, rel, index, token);
                            info.Refresh();
                            if (!info.Exists || item.Size != info.Length || item.LastWriteUtc != info.LastWriteTimeUtc)
                            {
                                item.Sha256 = "";
                                index.Diagnostics.Add(Diagnostic(endpoint, "FILE_CHANGED_DURING_SCAN", Severity.Critical, rel, "Файл изменился во время чтения.", "Несогласованный снимок.", "Повторить проверку при остановленной записи."));
                            }
                        }

                        index.Items.Add(item);
                    }
                }
                catch (Exception ex) when (IsExpectedIoException(ex))
                {
                    index.Diagnostics.Add(Diagnostic(endpoint, "READ_ERROR", Severity.Critical, rel, ex.Message, "Не удалось прочитать объект.", "Проверить права/блокировки/длинный путь и повторить проверку."));
                }
            }

            if (options.CheckEmptyDirectories && current != scanRoot && visible.Count == 0)
            {
                var rel = Relative(scanRoot, current);
                var item = index.Items.FirstOrDefault(x => x.RelativePath.Equals(rel, StringComparison.OrdinalIgnoreCase) && x.Type == ItemTypes.Directory);
                if (item != null)
                    item.IsEmptyDirectory = true;
            }

            if (resumeSessionPath != null && processedSinceSave >= options.ResumeCheckpointEveryDirectories)
            {
                state.Items = index.Items;
                state.Diagnostics = index.Diagnostics;
                SaveState(resumeSessionPath, state);
                processedSinceSave = 0;
            }
        }

        if (options.CheckFilenameCompatibility)
            index.Diagnostics.AddRange(CompatibilityChecker.FindCaseConflicts(index));

        index.IsComplete = !index.Diagnostics.Any(x => IsIncompleteDiagnostic(x.Code));
        if (resumeSessionPath != null && state.OwnsCheckpoint)
        {
            try { PathSafety.EnsureOutputOutsideRoots(resumeSessionPath, displayRoot); if (File.Exists(resumeSessionPath)) File.Delete(resumeSessionPath); } catch { }
        }

        progress?.Report(new ProgressInfo { Status = $"{endpoint.Name}: сканирование завершено.", LogLine = $"{endpoint.Name}: файлов {index.FileCount:n0}, папок {index.DirectoryCount:n0}, диагностика {index.Diagnostics.Count:n0}" });
        return index;
    }

    public static bool IsIncompleteDiagnostic(string code) => code is
        "SCAN_ERROR" or "READ_ERROR" or "HASH_ERROR" or "ACL_READ_ERROR" or "REPARSE_POINT_SKIPPED" or
        "RESUMED_SCAN" or "FILE_CHANGED_DURING_SCAN" or "INCLUDE_ROOT_MISSING" or "MISSING_EVIDENCE" or "LOCKED_OR_SHARED_FILE";

    private static ScanState LoadOrCreateState(Endpoint endpoint, string displayRoot, string scanRoot, CompareOptions options, string? path, bool resume)
    {
        var fingerprint = JsonSerializer.Serialize(options, AppDb.JsonOptions());
        if (path != null && File.Exists(path))
        {
            if (!resume) throw new IOException("Checkpoint already exists. Choose a new report directory or remove your old checkpoint.");
            var loaded = JsonSerializer.Deserialize<ScanState>(File.ReadAllText(path), AppDb.JsonOptions());
            if (loaded == null || loaded.Schema != 2 || loaded.DisplayRoot != displayRoot || loaded.ScanRoot != scanRoot ||
                loaded.Role != endpoint.Role || loaded.EndpointName != endpoint.Name || loaded.OptionsFingerprint != fingerprint ||
                loaded.PendingDirectories == null || loaded.ProcessedDirectories == null || loaded.Items == null || loaded.Diagnostics == null ||
                loaded.PendingDirectories.Concat(loaded.ProcessedDirectories).Any(x => !PathSafety.IsWithin(scanRoot, x)) ||
                loaded.Items.Any(x => x == null || x.RootPath != displayRoot || x.EndpointName != endpoint.Name || x.Role != endpoint.Role ||
                    !PathSafety.IsWithin(displayRoot, PathSafety.IncludedPath(displayRoot, x.RelativePath))))
                throw new IOException("Checkpoint does not match the scan or is invalid. Use a new report directory.");
            loaded.Resumed = true;
            loaded.OwnsCheckpoint = true;
            loaded.ProcessedDirectories = new HashSet<string>(loaded.ProcessedDirectories, StringComparer.OrdinalIgnoreCase);
            return loaded;
        }

        // Scan from root even with selected subtrees; ancestors are traversed without escaping the root.
        var state = new ScanState { EndpointName = endpoint.Name, Role = endpoint.Role, DisplayRoot = displayRoot,
            ScanRoot = scanRoot, OptionsFingerprint = fingerprint, PendingDirectories = new() { scanRoot } };
        foreach (var rel in options.IncludeOnlyRelativeRoots)
        {
            var full = PathSafety.IncludedPath(displayRoot, rel);
            if (!Directory.Exists(LongPathUtil.ToExtendedPath(full)))
                state.Diagnostics.Add(Diagnostic(endpoint, "INCLUDE_ROOT_MISSING", Severity.Critical, rel,
                    "Выбранная папка не найдена.", "Указанный относительный корень отсутствует.", "Проверьте выбранный путь."));
        }
        return state;
    }

    private static void SaveState(string path, ScanState state)
    {
        PathSafety.EnsureOutputOutsideRoots(path, state.DisplayRoot);
        if (File.Exists(path) && !state.OwnsCheckpoint)
            throw new IOException("Unexpected existing checkpoint; refusing to overwrite it.");
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                JsonSerializer.Serialize(stream, state, AppDb.JsonOptions());
            PathSafety.EnsureOutputOutsideRoots(path, state.DisplayRoot);
            File.Move(temp, path, state.OwnsCheckpoint);
            state.OwnsCheckpoint = true;
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    private static bool IsIncluded(string relative, List<string> roots)
    {
        var normalized = relative.Replace('\\', '/').Trim('/');
        return roots.Any(root =>
        {
            var r = root.Replace('\\', '/').Trim('/');
            return normalized.Equals(r, StringComparison.OrdinalIgnoreCase) ||
                normalized.StartsWith(r + "/", StringComparison.OrdinalIgnoreCase) ||
                r.StartsWith(normalized + "/", StringComparison.OrdinalIgnoreCase);
        });
    }

    private static void CheckLockedFile(Endpoint endpoint, string path, string rel, FolderIndex index)
    {
        try { using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None, 1); }
        catch (IOException ex) { index.Diagnostics.Add(Diagnostic(endpoint, "LOCKED_OR_SHARED_FILE", Severity.Warning, rel, ex.Message, "Файл может быть открыт пользователем.", "Повторить проверку после рабочего дня.")); }
        catch { }
    }

    private static string ComputeSha256(string path, Endpoint endpoint, string rel, FolderIndex index, CancellationToken token)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024, FileOptions.SequentialScan);
            var buffer = new byte[128 * 1024];
            using var incremental = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0) { token.ThrowIfCancellationRequested(); incremental.AppendData(buffer, 0, read); }
            var hash = incremental.GetHashAndReset();
            token.ThrowIfCancellationRequested();
            return Convert.ToHexString(hash).ToLowerInvariant();
        }
        catch (Exception ex) when (IsExpectedIoException(ex))
        {
            index.Diagnostics.Add(Diagnostic(endpoint, "HASH_ERROR", Severity.Critical, rel, ex.Message, "Файл не удалось прочитать полностью для SHA-256.", "Проверить права/блокировки и повторить глубокую проверку."));
            return "";
        }
    }

    private static string ReadAcl(string path, bool isDirectory, FolderIndex index, Endpoint endpoint, string rel)
    {
        try
        {
            var sections = AccessControlSections.Access | AccessControlSections.Owner | AccessControlSections.Group;
            FileSystemSecurity security;

            if (isDirectory)
                security = System.IO.FileSystemAclExtensions.GetAccessControl(new DirectoryInfo(path), sections);
            else
                security = System.IO.FileSystemAclExtensions.GetAccessControl(new FileInfo(path), sections);

            return security.GetSecurityDescriptorSddlForm(sections);
        }
        catch (Exception ex)
        {
            index.Diagnostics.Add(Diagnostic(endpoint, "ACL_READ_ERROR", Severity.Important, rel, ex.Message, "Не удалось прочитать ACL/владельца.", "Запустить от администратора или пользователем с правом чтения разрешений."));
            return "";
        }
    }

    private static string ReadOwner(string path, bool isDirectory)
    {
        try
        {
            FileSystemSecurity security;

            if (isDirectory)
                security = System.IO.FileSystemAclExtensions.GetAccessControl(new DirectoryInfo(path), AccessControlSections.Owner);
            else
                security = System.IO.FileSystemAclExtensions.GetAccessControl(new FileInfo(path), AccessControlSections.Owner);

            return security.GetOwner(typeof(System.Security.Principal.NTAccount))?.ToString() ?? string.Empty ?? "";
        }
        catch { return ""; }
    }

    public static string Relative(string root, string path)
    {
        try { return LongPathUtil.FromExtendedPath(Path.GetRelativePath(root, path)).Replace('\\', '/'); }
        catch { return LongPathUtil.FromExtendedPath(path).Replace('\\', '/'); }
    }

    private static DiagnosticItem Diagnostic(Endpoint ep, string code, Severity sev, string rel, string details, string cause, string rec) => new()
    {
        EndpointName = ep.Name, Role = ep.Role, Severity = sev, Code = code, RelativePath = rel, Details = details, Cause = cause, Recommendation = rec
    };

    private static bool IsExpectedIoException(Exception ex) => ex is UnauthorizedAccessException or IOException or PathTooLongException or DirectoryNotFoundException or FileNotFoundException or NotSupportedException or System.Security.SecurityException;

    private sealed class ScanState
    {
        public int Schema { get; set; } = 2;
        public string OptionsFingerprint { get; set; } = "";
        [System.Text.Json.Serialization.JsonIgnore] public bool Resumed { get; set; }
        [System.Text.Json.Serialization.JsonIgnore] public bool OwnsCheckpoint { get; set; }
        public string EndpointName { get; set; } = "";
        public EndpointRole Role { get; set; }
        public string DisplayRoot { get; set; } = "";
        public string ScanRoot { get; set; } = "";
        public List<string> PendingDirectories { get; set; } = new();
        public HashSet<string> ProcessedDirectories { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public List<ScanItem> Items { get; set; } = new();
        public List<DiagnosticItem> Diagnostics { get; set; } = new();
    }
}
