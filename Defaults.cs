namespace axl_validator;

public static class Defaults
{
    public static List<string> Exclusions() => new()
    {
        "Thumbs.db", "desktop.ini", ".DS_Store", "~$*", "*.tmp", "*.temp",
        "@eaDir", "@eaDir/*", "#recycle", "#recycle/*",
        "$RECYCLE.BIN", "$RECYCLE.BIN/*",
        "System Volume Information", "System Volume Information/*"
    };

    public static List<string> ImportantExtensions() => new()
    {
        ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".pdf",
        ".dwg", ".psd", ".ai", ".cdr", ".zip", ".rar", ".7z",
        ".1cd", ".dt", ".bak", ".pst", ".ost", ".sql", ".mdb", ".accdb"
    };

    public static CompareOptions Options() => new()
    {
        Mode = CheckMode.Standard,
        CaseInsensitive = true,
        IncludeExtraInTarget = true,
        CheckSize = true,
        DetectLongPaths = true,
        UseLongPathPrefix = true,
        CheckFilenameCompatibility = true,
        DetectDuplicates = true,
        DetectRenamedOrMoved = true,
        CheckEmptyDirectories = true,
        Exclusions = Exclusions(),
        ImportantExtensions = ImportantExtensions()
    };
}
