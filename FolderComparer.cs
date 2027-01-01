namespace axl_validator;

public static class FolderComparer
{
    public static CompareResult CompareOneToOne(FolderIndex source, FolderIndex target, CompareOptions options, string scenarioName = "Обычное сравнение")
    {
        var result = new CompareResult { ScenarioName = scenarioName, SourceIndexes = new() { source }, TargetIndexes = new() { target } };
        ComparePair(source, target, options, result);
        AddDuplicateRows(result, options);
        AddReadinessAndRecommendations(result);
        return result;
    }

    public static CompareResult CompareOneSourceToManyTargets(FolderIndex source, List<FolderIndex> targets, CompareOptions options)
    {
        var result = new CompareResult { ScenarioName = "Один источник → несколько копий", SourceIndexes = new() { source }, TargetIndexes = targets };
        foreach (var target in targets)
            ComparePair(source, target, options, result);
        AddDuplicateRows(result, options);
        AddReadinessAndRecommendations(result);
        return result;
    }

    public static CompareResult CompareManyMappings(List<(FolderIndex Source, FolderIndex Target)> mappings, CompareOptions options)
    {
        var result = new CompareResult { ScenarioName = "Несколько источников → архив/назначения" };
        foreach (var (source, target) in mappings)
        {
            result.SourceIndexes.Add(source);
            result.TargetIndexes.Add(target);
            ComparePair(source, target, options, result);
        }
        AddDuplicateRows(result, options);
        AddReadinessAndRecommendations(result);
        return result;
    }

    private static void ComparePair(FolderIndex source, FolderIndex target, CompareOptions options, CompareResult result)
    {
        foreach (var index in new[] { source, target })
        {
            if (!index.IsComplete || index.Diagnostics.Any(d => FolderScanner.IsIncompleteDiagnostic(d.Code)) ||
                (options.Mode != CheckMode.StructureOnly && index.Options.Mode == CheckMode.StructureOnly) ||
                index.Options.CaseInsensitive != options.CaseInsensitive ||
                !index.Options.IncludeOnlyRelativeRoots.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).SequenceEqual(options.IncludeOnlyRelativeRoots.OrderBy(x => x, StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase) ||
                !index.Options.Exclusions.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).SequenceEqual(options.Exclusions.OrderBy(x => x, StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase))
            {
                result.Summary.Incomplete = true;
                result.Rows.Add(new CompareRow { Selected = false, Severity = Severity.Critical,
                    Problem = "НЕПОЛНАЯ ПРОВЕРКА", SourceName = index.Role == EndpointRole.Source ? index.EndpointName : "",
                    TargetName = index.Role == EndpointRole.Target ? index.EndpointName : "", Side = index.Role == EndpointRole.Source ? "Источник" : "Копия",
                    Details = "Индекс неполный или создан с другой областью проверки.", Recommendation = "Создать новый индекс с теми же параметрами." });
                result.Summary.Diagnostics++;
            }
        }
        var comparer = options.CaseInsensitive ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var sourceMap = BuildMap(source.Items, comparer);
        var targetMap = BuildMap(target.Items, comparer);
        if (sourceMap.Count != source.Items.Count || targetMap.Count != target.Items.Count)
        {
            result.Summary.Incomplete = true;
            result.Summary.Diagnostics++;
            result.Rows.Add(new CompareRow { Selected = false, Severity = Severity.Critical, Problem = "НЕПОЛНАЯ ПРОВЕРКА",
                SourceName = source.EndpointName, TargetName = target.EndpointName, Side = "Оба",
                Details = "Индекс содержит конфликтующие пути.", Recommendation = "Устранить конфликт путей и повторить проверку." });
        }

        result.Summary.SourceFiles += source.FileCount;
        result.Summary.SourceDirectories += source.DirectoryCount;
        result.Summary.TargetFiles += target.FileCount;
        result.Summary.TargetDirectories += target.DirectoryCount;
        result.Summary.SourceBytes += source.TotalBytes;
        result.Summary.TargetBytes += target.TotalBytes;

        foreach (var d in source.Diagnostics.Concat(target.Diagnostics))
        {
            result.Rows.Add(new CompareRow
            {
                Selected = false,
                Severity = d.Severity,
                Problem = DiagnosticProblem(d.Code),
                SourceName = d.Role == EndpointRole.Source ? d.EndpointName : "",
                TargetName = d.Role == EndpointRole.Target ? d.EndpointName : "",
                Side = d.Role == EndpointRole.Source ? "Источник" : "Копия",
                RelativePath = d.RelativePath,
                Details = $"{d.Details} Причина: {d.Cause}",
                Recommendation = d.Recommendation
            });
            result.Summary.Diagnostics++;
            if (d.Code.Contains("FILENAME") || d.Code.Contains("RESERVED") || d.Code.Contains("CONFLICT"))
                result.Summary.CompatibilityIssues++;
        }

        var missingRows = new List<CompareRow>();
        var extraRows = new List<CompareRow>();

        foreach (var pair in sourceMap.OrderBy(x => x.Key, comparer))
        {
            var s = pair.Value;

            if (!targetMap.TryGetValue(pair.Key, out var t))
            {
                var row = new CompareRow
                {
                    Severity = s.Type == ItemTypes.File ? Severity.Critical : Severity.Important,
                    Problem = "ОТСУТСТВУЕТ В КОПИИ",
                    SourceName = source.EndpointName,
                    TargetName = target.EndpointName,
                    Side = "Копия",
                    RelativePath = s.RelativePath,
                    SourceType = s.Type,
                    SourceSize = s.Size,
                    SourceLastWriteUtc = s.LastWriteUtc,
                    SourceHash = s.Sha256,
                    SourceAcl = s.AclSddl,
                    Details = s.Type == ItemTypes.File ? "Файл есть в источнике, но отсутствует в копии." : "Папка есть в источнике, но отсутствует в копии.",
                    Recommendation = "Докопировать объект из источника в копию, затем повторить проверку."
                };
                result.Rows.Add(row);
                missingRows.Add(row);
                result.Summary.MissingInTarget++;
                if (s.Type == ItemTypes.File && s.Size.HasValue) result.Summary.MissingBytes += s.Size.Value;
                if (s.IsEmptyDirectory) result.Summary.EmptyDirectoryIssues++;
                continue;
            }

            if (s.Type != t.Type)
            {
                result.Rows.Add(new CompareRow
                {
                    Severity = Severity.Critical,
                    Problem = "РАЗНЫЙ ТИП",
                    SourceName = source.EndpointName,
                    TargetName = target.EndpointName,
                    Side = "Оба",
                    RelativePath = s.RelativePath,
                    SourceType = s.Type,
                    TargetType = t.Type,
                    Details = "По одному пути в источнике и копии разные типы объектов.",
                    Recommendation = "Проверить вручную: обычно требуется переименовать конфликтующий объект и докопировать правильный."
                });
                result.Summary.TypeMismatch++;
                continue;
            }

            bool missingEvidence = (options.CheckAcl && (string.IsNullOrWhiteSpace(s.AclSddl) || string.IsNullOrWhiteSpace(t.AclSddl))) ||
                (options.CheckDate && (!s.LastWriteUtc.HasValue || !t.LastWriteUtc.HasValue)) ||
                (s.Type == ItemTypes.File && ((options.CheckHash && (!ValidHash(s.Sha256) || !ValidHash(t.Sha256))) ||
                                             (options.CheckSize && (!s.Size.HasValue || !t.Size.HasValue))));
            if (missingEvidence)
            {
                result.Summary.Incomplete = true;
                result.Summary.Diagnostics++;
                result.Rows.Add(Row(Severity.Critical, "НЕПОЛНАЯ ПРОВЕРКА", source, target, "Оба", s, t,
                    "Отсутствуют данные для выбранного способа проверки.", "Повторить сканирование с нужными параметрами."));
            }

            // ACL and attributes apply to directories as well as files.
            if (options.CheckAcl && !string.IsNullOrWhiteSpace(s.AclSddl) && !string.IsNullOrWhiteSpace(t.AclSddl) && !s.AclSddl.Equals(t.AclSddl, StringComparison.OrdinalIgnoreCase))
            {
                result.Rows.Add(Row(Severity.Important, "РАЗНЫЕ ПРАВА ACL", source, target, "Оба", s, t, "NTFS/SMB ACL отличается.", "Перенос прав требует отдельной проверки и разрешения администратора."));
                result.Summary.AclMismatch++;
            }
            if (s.Type != ItemTypes.File || t.Type != ItemTypes.File)
                continue;

            if (options.CheckSize && s.Size != t.Size)
            {
                result.Rows.Add(Row(Severity.Critical, "РАЗНЫЙ РАЗМЕР ФАЙЛА", source, target, "Оба", s, t, "Файл существует в обеих папках, но размер отличается.", "Перезаписать файл из источника или повторно скопировать."));
                result.Summary.SizeMismatch++;
                result.Summary.DifferentBytes += Math.Abs((s.Size ?? 0) - (t.Size ?? 0));
            }

            if (options.CheckDate && s.LastWriteUtc.HasValue && t.LastWriteUtc.HasValue && Math.Abs((s.LastWriteUtc.Value - t.LastWriteUtc.Value).TotalSeconds) > options.DateToleranceSeconds)
            {
                result.Rows.Add(Row(Severity.Warning, "РАЗНАЯ ДАТА ИЗМЕНЕНИЯ", source, target, "Оба", s, t, $"Дата изменения отличается больше чем на {options.DateToleranceSeconds} сек.", "Если SHA-256 совпадает, это обычно не критично. Для сохранения дат использовать robocopy /COPY:DAT."));
                result.Summary.DateMismatch++;
            }

            if (options.CheckHash && !string.IsNullOrWhiteSpace(s.Sha256) && !string.IsNullOrWhiteSpace(t.Sha256) && !s.Sha256.Equals(t.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                result.Rows.Add(Row(Severity.Critical, "РАЗНЫЙ SHA-256", source, target, "Оба", s, t, "Размер может совпадать, но содержимое отличается.", "Копию нельзя считать достоверной. Перезаписать файл и повторить SHA-256 проверку."));
                result.Summary.HashMismatch++;
            }


            if (options.CompareAttributes && !string.Equals(s.Attributes, t.Attributes, StringComparison.OrdinalIgnoreCase))
            {
                result.Rows.Add(Row(Severity.Warning, "РАЗНЫЕ АТРИБУТЫ", source, target, "Оба", s, t, $"Источник: {s.Attributes}. Копия: {t.Attributes}.", "Если атрибуты важны, использовать robocopy /COPY:DAT."));
                result.Summary.AttributeMismatch++;
            }
        }

        if (options.IncludeExtraInTarget)
        {
            foreach (var pair in targetMap.OrderBy(x => x.Key, comparer))
            {
                if (sourceMap.ContainsKey(pair.Key)) continue;
                var t = pair.Value;
                var row = new CompareRow
                {
                    Severity = Severity.Info,
                    Problem = "ЛИШНЕЕ В КОПИИ",
                    SourceName = source.EndpointName,
                    TargetName = target.EndpointName,
                    Side = "Копия",
                    RelativePath = t.RelativePath,
                    TargetType = t.Type,
                    TargetSize = t.Size,
                    TargetLastWriteUtc = t.LastWriteUtc,
                    TargetHash = t.Sha256,
                    Details = t.Type == ItemTypes.File ? "Файл есть в копии, но отсутствует в источнике." : "Папка есть в копии, но отсутствует в источнике.",
                    Recommendation = "Не удалять автоматически. Проверить, не появился ли объект после миграции."
                };
                result.Rows.Add(row);
                extraRows.Add(row);
                result.Summary.ExtraInTarget++;
            }
        }

        if (options.DetectRenamedOrMoved)
            AddRenamedMovedHints(source, target, missingRows, result);

        result.Rows = result.Rows.OrderByDescending(x => x.Severity).ThenBy(x => x.Problem).ThenBy(x => x.SourceName).ThenBy(x => x.TargetName).ThenBy(x => x.RelativePath, comparer).ToList();
    }

    private static bool ValidHash(string? value) => value is { Length: 64 } && value.All(Uri.IsHexDigit);

    private static Dictionary<string, ScanItem> BuildMap(List<ScanItem> items, StringComparer comparer)
    {
        var map = new Dictionary<string, ScanItem>(comparer);
        foreach (var item in items) map.TryAdd(item.RelativePath, item);
        return map;
    }

    private static CompareRow Row(Severity severity, string problem, FolderIndex source, FolderIndex target, string side, ScanItem s, ScanItem t, string details, string rec) => new()
    {
        Severity = severity,
        Problem = problem,
        SourceName = source.EndpointName,
        TargetName = target.EndpointName,
        Side = side,
        RelativePath = s.RelativePath,
        SourceType = s.Type,
        TargetType = t.Type,
        SourceSize = s.Size,
        TargetSize = t.Size,
        SourceLastWriteUtc = s.LastWriteUtc,
        TargetLastWriteUtc = t.LastWriteUtc,
        SourceHash = s.Sha256,
        TargetHash = t.Sha256,
        SourceAcl = s.AclSddl,
        TargetAcl = t.AclSddl,
        Details = details,
        Recommendation = rec
    };

    private static void AddRenamedMovedHints(FolderIndex source, FolderIndex target, List<CompareRow> missingRows, CompareResult result)
    {
        var targetByHash = target.Items.Where(x => x.Type == ItemTypes.File && !string.IsNullOrWhiteSpace(x.Sha256)).GroupBy(x => x.Sha256, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
        var targetBySize = target.Items.Where(x => x.Type == ItemTypes.File && x.Size.HasValue).GroupBy(x => x.Size!.Value).ToDictionary(g => g.Key, g => g.ToList());

        foreach (var missing in missingRows.Where(x => x.SourceType == ItemTypes.File))
        {
            List<ScanItem>? matches = null;
            if (!string.IsNullOrWhiteSpace(missing.SourceHash))
                targetByHash.TryGetValue(missing.SourceHash, out matches);
            if ((matches == null || matches.Count == 0) && missing.SourceSize.HasValue)
                targetBySize.TryGetValue(missing.SourceSize.Value, out matches);

            var best = matches?.FirstOrDefault(x => !x.RelativePath.Equals(missing.RelativePath, StringComparison.OrdinalIgnoreCase));
            if (best == null) continue;

            result.Rows.Add(new CompareRow
            {
                Selected = false,
                Severity = Severity.Warning,
                Problem = "ВОЗМОЖНО ПЕРЕМЕЩЕН ИЛИ ПЕРЕИМЕНОВАН",
                SourceName = source.EndpointName,
                TargetName = target.EndpointName,
                Side = "Оба",
                RelativePath = missing.RelativePath,
                MatchingPath = best.RelativePath,
                SourceType = ItemTypes.File,
                TargetType = ItemTypes.File,
                SourceSize = missing.SourceSize,
                TargetSize = best.Size,
                SourceHash = missing.SourceHash,
                TargetHash = best.Sha256,
                Details = "Отсутствующий файл похож на другой файл в копии по SHA-256 или размеру.",
                Recommendation = "Проверить вручную: возможно файл не потерян, а перемещен или переименован."
            });
            result.Summary.PossibleRenamedMoved++;
        }
    }

    private static void AddDuplicateRows(CompareResult result, CompareOptions options)
    {
        if (!options.DetectDuplicates) return;
        foreach (var index in result.SourceIndexes.Concat(result.TargetIndexes))
        {
            var groups = index.Items.Where(x => x.Type == ItemTypes.File).Where(x => !string.IsNullOrWhiteSpace(x.Sha256) || x.Size.HasValue).GroupBy(x => !string.IsNullOrWhiteSpace(x.Sha256) ? "h:" + x.Sha256 : "s:" + x.Size).Where(g => g.Count() > 1).Take(500);
            foreach (var g in groups)
            {
                result.Rows.Add(new CompareRow
                {
                    Selected = false,
                    Severity = Severity.Info,
                    Problem = "ВОЗМОЖНЫЙ ДУБЛЬ",
                    SourceName = index.Role == EndpointRole.Source ? index.EndpointName : "",
                    TargetName = index.Role == EndpointRole.Target ? index.EndpointName : "",
                    Side = index.Role == EndpointRole.Source ? "Источник" : "Копия",
                    RelativePath = g.First().RelativePath,
                    Details = $"Найдено похожих/одинаковых файлов: {g.Count():n0}.",
                    Recommendation = "Это не ошибка миграции, но полезно для инвентаризации и очистки хранилища."
                });
                result.Summary.PossibleDuplicates++;
            }
        }
    }

    private static void AddReadinessAndRecommendations(CompareResult result)
    {
        var s = result.Summary;
        var critical = result.Rows.Count(r => r.Severity == Severity.Critical);
        var important = result.Rows.Count(r => r.Severity == Severity.Important);
        var warnings = result.Rows.Count(r => r.Severity == Severity.Warning);
        var totalObjects = Math.Max(1, s.SourceFiles + s.SourceDirectories);
        var penalty = Math.Min(75, critical * 100.0 / totalObjects * 4) + Math.Min(18, important * 100.0 / totalObjects * 1.5) + Math.Min(7, warnings * 100.0 / totalObjects * 0.3);
        s.ReadinessScore = s.Incomplete ? 0 : Math.Max(0, Math.Round(100 - penalty, 2));
        if (s.Incomplete) result.Recommendations.Add("Проверка неполная. Итоговый процент не подтверждает готовность копии.");

        if (s.MissingInTarget > 0) result.Recommendations.Add($"Докопировать отсутствующие объекты: {s.MissingInTarget:n0}. Объем недостающих файлов: {Reports.FormatBytes(s.MissingBytes)}.");
        if (s.HashMismatch > 0) result.Recommendations.Add($"Перезаписать файлы с разным SHA-256: {s.HashMismatch:n0}.");
        if (s.SizeMismatch > 0) result.Recommendations.Add($"Проверить и перезаписать файлы с разным размером: {s.SizeMismatch:n0}.");
        if (s.Diagnostics > 0) result.Recommendations.Add("Устранить ошибки доступа/чтения. Непроверенные папки означают, что итоговый отчет может быть неполным.");
        if (s.AclMismatch > 0) result.Recommendations.Add("ACL отличаются. Если нужно 1 к 1, переносить права через robocopy /COPY:DATSOU.");
        if (s.CompatibilityIssues > 0) result.Recommendations.Add("Есть проблемы совместимости имен/путей: длинные пути, reserved names или конфликт регистра.");
        if (!s.Incomplete && s.ReadinessScore >= 99.9 && s.TotalProblems == 0) result.Recommendations.Add("Расхождений не найдено. Копия готова по выбранным параметрам.");
        else if (s.ReadinessScore < 99) result.Recommendations.Add("Старое хранилище отключать рано. Исправить критичные проблемы и повторить проверку.");
    }

    private static string DiagnosticProblem(string code) => code switch
    {
        "SCAN_ERROR" => "ОШИБКА ДОСТУПА",
        "REPARSE_POINT_SKIPPED" => "НЕПОЛНАЯ ПРОВЕРКА",
        "RESUMED_SCAN" => "НЕПОЛНАЯ ПРОВЕРКА",
        "INCLUDE_ROOT_MISSING" => "НЕПОЛНАЯ ПРОВЕРКА",
        "FILE_CHANGED_DURING_SCAN" => "НЕПОЛНАЯ ПРОВЕРКА",
        "READ_ERROR" => "ОШИБКА ЧТЕНИЯ",
        "HASH_ERROR" => "ОШИБКА SHA-256",
        "ACL_READ_ERROR" => "ОШИБКА ЧТЕНИЯ ACL",
        "LONG_PATH_WARNING" => "ДЛИННЫЙ ПУТЬ",
        "LOCKED_OR_SHARED_FILE" => "ФАЙЛ ЗАНЯТ",
        "FILENAME_TRAILING_SPACE_OR_DOT" => "ПРОБЛЕМА ИМЕНИ",
        "WINDOWS_RESERVED_NAME" => "ЗАРЕЗЕРВИРОВАННОЕ ИМЯ WINDOWS",
        "CONTROL_CHARACTER_IN_NAME" => "ПРОБЛЕМА ИМЕНИ",
        "CASE_ONLY_PATH_CONFLICT" => "КОНФЛИКТ РЕГИСТРА",
        _ => "ДИАГНОСТИКА"
    };
}
