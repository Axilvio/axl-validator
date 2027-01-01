using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace axl_validator;

public static class PatternMatcher
{
    public static bool IsExcluded(string relativePath, IReadOnlyCollection<string> patterns)
    {
        if (patterns.Count == 0) return false;
        var normalizedPath = relativePath.Replace('\\', '/').Trim('/');
        var fileName = Path.GetFileName(normalizedPath);

        foreach (var raw in patterns)
        {
            var pattern = raw.Trim().Replace('\\', '/').Trim('/');
            if (string.IsNullOrWhiteSpace(pattern)) continue;
            if (Match(normalizedPath, pattern)) return true;
            if (!pattern.Contains('/'))
            {
                if (Match(fileName, pattern)) return true;
                if (normalizedPath.Split('/', StringSplitOptions.RemoveEmptyEntries).Any(seg => Match(seg, pattern))) return true;
            }
        }
        return false;
    }

    private static bool Match(string text, string wildcard)
    {
        var regex = "^" + Regex.Escape(wildcard).Replace("\\*", ".*").Replace("\\?", ".") + "$";
        return Regex.IsMatch(text, regex, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking, TimeSpan.FromSeconds(1));
    }
}

public static class LongPathUtil
{
    public static string ToExtendedPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !OperatingSystem.IsWindows()) return path;
        var p = path.Trim();
        if (p.StartsWith(@"\\?\")) return p;
        if (p.StartsWith(@"\\")) return @"\\?\UNC\" + p[2..];
        if (Path.IsPathFullyQualified(p)) return @"\\?\" + p;
        return p;
    }

    public static string FromExtendedPath(string path)
    {
        if (path.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase)) return @"\\" + path[8..];
        if (path.StartsWith(@"\\?\", StringComparison.OrdinalIgnoreCase)) return path[4..];
        return path;
    }

    public static bool IsLongPathsEnabled()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\FileSystem", false);
            return key?.GetValue("LongPathsEnabled") is int i && i == 1;
        }
        catch { return false; }
    }

    public static bool TryEnableLongPaths(out string message)
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\FileSystem", true);
            if (key == null) { message = "Не удалось открыть ключ FileSystem."; return false; }
            key.SetValue("LongPathsEnabled", 1, RegistryValueKind.DWord);
            message = "LongPathsEnabled установлен в 1. Может потребоваться перезагрузка.";
            return true;
        }
        catch (Exception ex) { message = ex.Message; return false; }
    }
}

public static class CompatibilityChecker
{
    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON","PRN","AUX","NUL","COM1","COM2","COM3","COM4","COM5","COM6","COM7","COM8","COM9","LPT1","LPT2","LPT3","LPT4","LPT5","LPT6","LPT7","LPT8","LPT9"
    };

    public static List<DiagnosticItem> Check(string endpointName, EndpointRole role, string relativePath)
    {
        var result = new List<DiagnosticItem>();
        var name = Path.GetFileName(relativePath.Replace('\\','/'));
        if (string.IsNullOrWhiteSpace(name)) return result;
        var baseName = Path.GetFileNameWithoutExtension(name);

        if (name.EndsWith(" ") || name.EndsWith("."))
            result.Add(D(endpointName, role, "FILENAME_TRAILING_SPACE_OR_DOT", relativePath, "Имя заканчивается пробелом или точкой.", "Windows/SMB может некорректно обработать путь.", "Переименовать объект."));

        if (ReservedNames.Contains(baseName))
            result.Add(D(endpointName, role, "WINDOWS_RESERVED_NAME", relativePath, $"Имя {baseName} зарезервировано Windows.", "Конфликт совместимости.", "Переименовать объект."));

        if (name.Any(char.IsControl))
            result.Add(D(endpointName, role, "CONTROL_CHARACTER_IN_NAME", relativePath, "В имени есть управляющий символ.", "Некоторые клиенты не смогут читать путь.", "Переименовать объект."));

        return result;
    }

    public static IEnumerable<DiagnosticItem> FindCaseConflicts(FolderIndex index)
    {
        foreach (var g in index.Items.GroupBy(x => x.RelativePath, StringComparer.OrdinalIgnoreCase).Where(g => g.Select(x => x.RelativePath).Distinct(StringComparer.Ordinal).Count() > 1))
            yield return new DiagnosticItem { EndpointName = index.EndpointName, Role = index.Role, Severity = Severity.Critical, Code = "CASE_ONLY_PATH_CONFLICT", RelativePath = g.Key, Details = "Пути отличаются только регистром.", Cause = "На Windows/SMB это конфликт.", Recommendation = "Переименовать конфликтующие объекты." };
    }

    private static DiagnosticItem D(string ep, EndpointRole role, string code, string path, string details, string cause, string rec) => new()
    {
        EndpointName = ep, Role = role, Severity = Severity.Warning, Code = code, RelativePath = path, Details = details, Cause = cause, Recommendation = rec
    };
}


