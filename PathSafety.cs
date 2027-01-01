namespace axl_validator;

/// <summary>Lexical containment plus existing-ancestor reparse checks. Not a security boundary against concurrent filesystem changes or aliases.</summary>
public static class PathSafety
{
    public static string FullPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Path is required.");
        if (OperatingSystem.IsWindows())
        {
            path = path.Replace('/', '\\');
            if (path.StartsWith(@"\\.\", StringComparison.OrdinalIgnoreCase) ||
                (path.StartsWith(@"\\?\", StringComparison.OrdinalIgnoreCase) &&
                 !path.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase) &&
                 !(path.Length >= 7 && char.IsAsciiLetter(path[4]) && path[5] == ':' && path[6] == '\\')))
                throw new ArgumentException("Device namespace paths are not supported.");
        }
        var normal = LongPathUtil.FromExtendedPath(path);
        if (normal.StartsWith(@"\\.\", StringComparison.OrdinalIgnoreCase) || normal.StartsWith(@"\\?\", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Device namespace paths are not supported.");
        var full = Path.GetFullPath(normal);
        if (OperatingSystem.IsWindows() && full.Contains(':') && (full.Length < 2 || full[1] != ':' || full.AsSpan(2).Contains(':')))
            throw new ArgumentException("Alternate data streams are not supported.");
        return Path.TrimEndingDirectorySeparator(full);
    }


    public static string ValidateAbsoluteDirectory(string path, bool mustExist = true)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(LongPathUtil.FromExtendedPath(path)))
            throw new ArgumentException("An absolute directory path is required.");
        var normal = LongPathUtil.FromExtendedPath(path);
        if (normal.StartsWith(@"\\.\", StringComparison.OrdinalIgnoreCase) || normal.StartsWith(@"\\?\", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Device namespace paths are not supported.");
        var root = Path.GetPathRoot(normal) ?? "";
        foreach (var segment in normal[root.Length..].Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries))
            if (segment is "." or ".." || segment.EndsWith(' ') || segment.EndsWith('.') || segment.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new ArgumentException("Invalid directory segment: " + segment);
        var full = FullPath(normal);
        RejectReparseAncestors(full);
        if (mustExist && !Directory.Exists(LongPathUtil.ToExtendedPath(full))) throw new DirectoryNotFoundException(full);
        return full;
    }

    public static bool IsWithin(string root, string candidate)
    {
        var relative = Path.GetRelativePath(FullPath(root), FullPath(candidate));
        return relative == "." || (!Path.IsPathRooted(relative) && relative != ".." &&
            !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) &&
            !relative.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal));
    }

    public static string IncludedPath(string root, string relative)
    {
        var value = relative.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
        if (string.IsNullOrWhiteSpace(value) || Path.IsPathRooted(value) || value.Contains(':') ||
            value.Split(Path.DirectorySeparatorChar).Any(p => p is "." or ".."))
            throw new ArgumentException("Include roots must be relative paths inside the scanned root.");
        var full = FullPath(Path.Combine(FullPath(root), value));
        if (!IsWithin(root, full)) throw new ArgumentException("Include root escapes the scan root.");
        return full;
    }

    public static void RejectReparseAncestors(string path)
    {
        var current = FullPath(path);
        while (!string.IsNullOrWhiteSpace(current))
        {
            try
            {
                if ((File.GetAttributes(LongPathUtil.ToExtendedPath(current)) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Reparse points are not supported for this path: " + current);
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
            var parent = Path.GetDirectoryName(current);
            if (string.IsNullOrEmpty(parent) || parent == current) break;
            current = parent;
        }
    }

    public static void EnsureOutputOutsideRoots(string output, params string[] roots)
    {
        var full = FullPath(output);
        if (Path.GetPathRoot(full) == full) throw new ArgumentException("Output must not be a filesystem root.");
        RejectReparseAncestors(full);
        foreach (var root in roots.Where(r => !string.IsNullOrWhiteSpace(r)))
            if (IsWithin(root, full)) throw new ArgumentException("Report or index destination must be outside every scanned root.");
    }
}
