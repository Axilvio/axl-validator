using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace axl_validator;

// Legacy enum values retained only to reject callers that request destructive modes.
public enum RobocopyMode { DryRun, CopyMissing, CopyDifferent, Mirror }

public static class RobocopyTools
{
    private static readonly object PreviewLock = new();
    private static (string Source, string Target, string SourceStamp, string TargetStamp, DateTimeOffset Finished)? _preview;
    private static readonly SemaphoreSlim Operation = new(1, 1);
    private static readonly string[] CopyFlags = { "/E", "/XC", "/XN", "/XO", "/XJ", "/XJD", "/XJF", "/COPY:DAT", "/NODCOPY", "/R:2", "/W:2", "/NP" };

    // The preview and execution share the same fixed argument plan. There are no
    // user-supplied switches, wildcard filters, shell interpolation or delete/overwrite flags.
    public static IReadOnlyList<string> BuildArguments(string sourceRoot, string targetRoot, RobocopyMode mode, bool copyAcl = false)
    {
        if (mode is not (RobocopyMode.DryRun or RobocopyMode.CopyMissing))
            throw new InvalidOperationException("Only a preview or copying missing files is supported. Mirror and overwrite are disabled.");
        if (copyAcl)
            throw new InvalidOperationException("Copying ACLs, ownership and audit permissions is disabled. Compare ACLs without changing them.");
        var (source, target) = ValidateCopyRoots(sourceRoot, targetRoot, inspectTrees: false);
        var args = new List<string> { source, target };
        args.AddRange(CopyFlags);
        if (mode == RobocopyMode.DryRun) args.Add("/L");
        return args.AsReadOnly();
    }

    public static string ExportRepairScript(string path, string sourceRoot, string targetRoot, IEnumerable<CompareRow> rows, RobocopyMode mode, bool copyAcl)
    {
        if (mode != RobocopyMode.DryRun || copyAcl)
            throw new InvalidOperationException("Only a read-only copy-missing preview script can be exported.");
        // The script previews the entire pair of roots, not individual selected rows.
        var (source, target) = ValidateCopyRoots(sourceRoot, targetRoot, inspectTrees: false);
        EnsureOutsideRoots(path, source, target);
        var args = BuildArguments(source, target, mode);
        // CMD performs percent expansion even in quotes. Reject metacharacters in
        // exported paths instead of attempting unsafe shell escaping.
        static string QuoteCmd(string value)
        {
            if (value.IndexOfAny(new[] { '%', '!', '&', '|', '<', '>', '^', '"', '\r', '\n' }) >= 0)
                throw new ArgumentException("This path cannot safely be represented in a CMD script. Use the in-app preview instead.");
            return "\"" + value + new string('\\', value.Length - value.TrimEnd('\\').Length) + "\"";
        }
        var cmd = "\"%SystemRoot%\\System32\\robocopy.exe\" " +
                  string.Join(" ", args.Select((arg, index) => index < 2 ? QuoteCmd(arg) : arg));
        using var writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None), new UTF8Encoding(false));
        writer.Write("@echo off\r\nsetlocal DisableDelayedExpansion\r\nchcp 65001 >nul\r\n" +
            "echo Read-only preview: no files copied, overwritten or deleted.\r\n" +
            "echo Review the output. This script does not perform repair.\r\n" +
            cmd + "\r\nset \"rc=%ERRORLEVEL%\"\r\nexit /b %rc%\r\n");
        return path;
    }

    public static async Task<string> RunRobocopyAsync(string sourceRoot, string targetRoot, string logPath, RobocopyMode mode, bool copyAcl, CancellationToken token)
    {
        await Operation.WaitAsync(token);
        try { return await RunCoreAsync(sourceRoot, targetRoot, logPath, mode, copyAcl, token); }
        finally { Operation.Release(); }
    }

    private static async Task<string> RunCoreAsync(string sourceRoot, string targetRoot, string logPath, RobocopyMode mode, bool copyAcl, CancellationToken token)
    {
        var args = BuildArguments(sourceRoot, targetRoot, mode, copyAcl);
        var (source, target) = ValidateCopyRoots(sourceRoot, targetRoot, inspectTrees: false);
        EnsureOutsideRoots(logPath, source, target);
        token.ThrowIfCancellationRequested();

        (string Source, string Target, string SourceStamp, string TargetStamp, DateTimeOffset Finished)? approved = null;
        lock (PreviewLock)
        {
            if (mode == RobocopyMode.DryRun) _preview = null;
            else
            {
                if (_preview is not { } p ||
                    !source.Equals(p.Source, StringComparison.OrdinalIgnoreCase) ||
                    !target.Equals(p.Target, StringComparison.OrdinalIgnoreCase) ||
                    DateTimeOffset.UtcNow - p.Finished > TimeSpan.FromMinutes(10))
                    throw new InvalidOperationException("A fresh successful preview of these exact paths is required before copying.");
                approved = p;
                _preview = null; // one use; cancellation or failure requires another preview
            }
        }

        // Re-check all existing paths immediately before launching the process.
        // This rejects links/junctions instead of trusting arbitrary target redirects.
        var before = await Task.Run(() => (Source: TreeStamp(source, token), Target: TreeStamp(target, token)), token);
        if (approved is { } snapshot && (snapshot.SourceStamp != before.Source || snapshot.TargetStamp != before.Target))
            throw new InvalidOperationException("The source or destination changed after preview. Run a fresh preview and review again.");
        var log = Path.GetFullPath(logPath);
        if (File.Exists(log) || Directory.Exists(log))
            throw new IOException("Choose a new log filename; existing files are not overwritten.");
        var parent = Path.GetDirectoryName(log) ?? throw new ArgumentException("Log path requires a directory.");
        Directory.CreateDirectory(parent);
        EnsureNoReparseAncestors(parent);
        token.ThrowIfCancellationRequested();

        using var process = new Process();
        process.StartInfo.FileName = Path.Combine(Environment.SystemDirectory, "robocopy.exe");
        process.StartInfo.UseShellExecute = false;
        process.StartInfo.RedirectStandardOutput = true;
        process.StartInfo.RedirectStandardError = true;
        process.StartInfo.CreateNoWindow = true;
        foreach (var argument in args) process.StartInfo.ArgumentList.Add(argument);
        process.StartInfo.ArgumentList.Add("/TEE");
        process.StartInfo.ArgumentList.Add("/LOG:" + log);
        if (!process.Start()) throw new IOException("Robocopy did not start.");
        using var registration = token.Register(() =>
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        });
        // Drain both streams concurrently, and cap UI memory; complete output remains in the private log.
        var stdout = ReadBoundedAsync(process.StandardOutput, token);
        var stderr = ReadBoundedAsync(process.StandardError, token);
        try
        {
            await process.WaitForExitAsync(token);
            await Task.WhenAll(stdout, stderr);
            token.ThrowIfCancellationRequested();
        }
        catch (OperationCanceledException)
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
            try { await process.WaitForExitAsync(); } catch { }
            try { await Task.WhenAll(stdout, stderr); } catch { }
            throw;
        }

        var output = (await stdout) + Environment.NewLine + (await stderr) + Environment.NewLine +
                     "ExitCode: " + process.ExitCode + Environment.NewLine + "Log: " + log;
        if (process.ExitCode >= 8) throw new IOException("Robocopy reported failure (exit code " + process.ExitCode + "). Review the log: " + log);
        if (mode == RobocopyMode.DryRun)
        {
            var after = await Task.Run(() => (Source: TreeStamp(source, token), Target: TreeStamp(target, token)), token);
            if (before != after)
                throw new InvalidOperationException("Directory metadata changed during preview. No copy was approved; run preview again.");
            lock (PreviewLock) _preview = (source, target, after.Source, after.Target, DateTimeOffset.UtcNow);
        }
        return output;
    }

    private static async Task<string> ReadBoundedAsync(StreamReader reader, CancellationToken token)
    {
        const int cap = 80_000;
        var buffer = new char[4096];
        var text = new StringBuilder();
        var truncated = false;
        while (true)
        {
            var count = await reader.ReadAsync(buffer.AsMemory(), token);
            if (count == 0) break;
            var n = Math.Min(cap - text.Length, count);
            if (n > 0) text.Append(buffer, 0, n);
            if (n < count) truncated = true;
        }
        if (truncated) text.AppendLine("\n[Output truncated in UI; read the full local log before approving.]");
        return text.ToString();
    }

    public static (string Source, string Target) ValidateCopyRoots(string sourceRoot, string targetRoot, bool inspectTrees = false, CancellationToken token = default)
    {
        var source = NormalizeAbsoluteWindowsPath(sourceRoot);
        var target = NormalizeAbsoluteWindowsPath(targetRoot);
        if (Within(source, target) || Within(target, source))
            throw new ArgumentException("Source and destination must be separate, non-overlapping directories.");
        if (!Directory.Exists(source) || !Directory.Exists(target))
            throw new DirectoryNotFoundException("Both source and destination must already exist and be accessible.");
        EnsureNoReparseAncestors(source);
        EnsureNoReparseAncestors(target);
        if (inspectTrees)
        {
            RejectReparseTree(source, token);
            RejectReparseTree(target, token);
        }
        return (source, target);
    }

    // Reject Windows device aliases, relative paths, control characters, alternate data
    // streams, ambiguous trailing dots/spaces and drive roots. UNC share roots are supported.
    internal static string NormalizeAbsoluteWindowsPath(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || !OperatingSystem.IsWindows() ||
            value.Any(c => char.IsControl(c) || c is '"' or '<' or '>' or '|' or '?' or '*') ||
            value.StartsWith(@"\\?\", StringComparison.Ordinal) || value.StartsWith(@"\\.\", StringComparison.Ordinal))
            throw new ArgumentException("Use an absolute local Windows or UNC path without device prefixes or special filename characters.");
        var normalized = value.Replace('/', '\\');
        // Validate after slash normalization as well; //./ and mixed-slash device
        // namespaces must not bypass the ordinary path policy.
        if (normalized.StartsWith(@"\\?\", StringComparison.Ordinal) || normalized.StartsWith(@"\\.\", StringComparison.Ordinal))
            throw new ArgumentException("Use an absolute local Windows or UNC path without device prefixes or special filename characters.");
        var unc = normalized.StartsWith(@"\\", StringComparison.Ordinal);
        var local = normalized.Length >= 3 && char.IsAsciiLetter(normalized[0]) && normalized[1] == ':' && normalized[2] == '\\';
        if (!Path.IsPathFullyQualified(normalized) || (!unc && !local))
            throw new ArgumentException("Use a complete local path or UNC server/share path.");
        var segments = normalized[(unc ? 2 : 3)..].TrimEnd('\\').Split('\\', StringSplitOptions.None);
        if ((unc && segments.Length < 2) ||
            segments.Any(segment => string.IsNullOrEmpty(segment) || segment is "." or ".." || segment.EndsWith(' ') ||
                segment.EndsWith('.') || segment.Contains(':') || IsReservedDosName(segment)))
            throw new ArgumentException("Ambiguous path segments or alternate data streams are not allowed.");
        var root = Path.GetPathRoot(normalized) ?? throw new ArgumentException("Invalid path root.");
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(normalized));
        if (root.Length <= 3 && full.Equals(Path.TrimEndingDirectorySeparator(root), StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Whole drive roots cannot be used for copy/repair.");
        return full;
    }

    private static bool IsReservedDosName(string segment)
    {
        var stem = segment.Split('.')[0].TrimEnd(' ').ToUpperInvariant();
        return stem is "CON" or "PRN" or "AUX" or "NUL" or "CLOCK$" or "CONIN$" or "CONOUT$" ||
               (stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) || stem.StartsWith("LPT", StringComparison.Ordinal)) &&
                "123456789¹²³".Contains(stem[3]));
    }

    internal static bool Within(string candidate, string parent)
        => candidate.Equals(parent, StringComparison.OrdinalIgnoreCase) ||
           candidate.StartsWith(parent.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);

    internal static void EnsureOutsideRoots(string output, string source, string target)
    {
        var path = NormalizeAbsoluteWindowsPath(output);
        if (Within(path, source) || Within(path, target))
            throw new ArgumentException("Output/log files must be outside both compared directories.");
        var parent = Path.GetDirectoryName(path) ?? throw new ArgumentException("Output path requires a parent directory.");
        EnsureNoReparseAncestors(parent);
        if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Output links are not allowed.");
    }

    internal static void EnsureNoReparseAncestors(string path)
    {
        PathSafety.RejectReparseAncestors(path);
    }

    private static void RejectReparseTree(string root, CancellationToken token) => _ = TreeStamp(root, token);

    // Hash only metadata (not file contents), so a fresh preview catches renamed/new/
    // missing paths and ordinary file changes without reading every file. This is not
    // a filesystem transaction: users must quiesce shares, and concurrent external
    // writers must not be trusted in the small interval between the scan and Robocopy.
    private static string TreeStamp(string root, CancellationToken token)
    {
        EnsureNoReparseAncestors(root);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        void Add(string value)
        {
            var bytes = Encoding.UTF8.GetBytes(value);
            hash.AppendData(BitConverter.GetBytes(bytes.Length));
            hash.AppendData(bytes);
        }
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.TryPop(out var dir))
        {
            token.ThrowIfCancellationRequested();
            var info = new DirectoryInfo(dir);
            if ((info.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("A junction or symbolic link was found. Copy is blocked; use comparison instead.");
            Add(Path.GetRelativePath(root, dir));
            Add(info.CreationTimeUtc.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Add(info.LastWriteTimeUtc.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Add(((int)info.Attributes).ToString(System.Globalization.CultureInfo.InvariantCulture));
            foreach (var entry in Directory.EnumerateFileSystemEntries(dir).OrderBy(x => x, StringComparer.Ordinal))
            {
                token.ThrowIfCancellationRequested();
                var attributes = File.GetAttributes(entry);
                if ((attributes & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("A junction or symbolic link was found. Copy is blocked; use comparison instead.");
                if ((attributes & FileAttributes.Directory) != 0) pending.Push(entry);
                else
                {
                    var file = new FileInfo(entry);
                    Add(Path.GetRelativePath(root, entry));
                    Add(file.Length.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    Add(file.CreationTimeUtc.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    Add(file.LastWriteTimeUtc.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    Add(((int)attributes).ToString(System.Globalization.CultureInfo.InvariantCulture));
                }
            }
        }
        return Convert.ToHexString(hash.GetHashAndReset());
    }
}
