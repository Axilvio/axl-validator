using System.Text.Json.Serialization;

namespace axl_validator;

public enum EndpointRole { Source, Target }
public enum CheckMode { StructureOnly, Standard, Deep }
public enum Severity { Info = 0, Warning = 1, Important = 2, Critical = 3 }

public sealed class Endpoint
{
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
    public EndpointRole Role { get; set; }
    public override string ToString() => $"{Name}: {Path}";
}

public sealed class CompareOptions
{
    public CheckMode Mode { get; set; } = CheckMode.Standard;
    public bool CaseInsensitive { get; set; } = true;
    public bool IncludeExtraInTarget { get; set; } = true;
    public bool CheckSize { get; set; } = true;
    public bool CheckDate { get; set; } = false;
    public bool CheckHash { get; set; } = false;
    public bool CheckAcl { get; set; } = false;
    public bool CheckLockedFiles { get; set; } = false;
    public bool DetectLongPaths { get; set; } = true;
    public bool UseLongPathPrefix { get; set; } = true;
    public bool CheckFilenameCompatibility { get; set; } = true;
    public bool DetectDuplicates { get; set; } = true;
    public bool DetectRenamedOrMoved { get; set; } = true;
    public bool CheckEmptyDirectories { get; set; } = true;
    public bool CompareAttributes { get; set; } = false;
    public int DateToleranceSeconds { get; set; } = 2;
    public int LongPathWarningLimit { get; set; } = 240;
    public int ResumeCheckpointEveryDirectories { get; set; } = 200;
    public List<string> Exclusions { get; set; } = new();
    public List<string> IncludeOnlyRelativeRoots { get; set; } = new();
    public List<string> ImportantExtensions { get; set; } = new();
}

public sealed class ScanItem
{
    public string EndpointName { get; set; } = "";
    public EndpointRole Role { get; set; }
    public string RootPath { get; set; } = "";
    public string RelativePath { get; set; } = "";
    public string Type { get; set; } = "";
    public long? Size { get; set; }
    public DateTime? LastWriteUtc { get; set; }
    public string Sha256 { get; set; } = "";
    public string AclSddl { get; set; } = "";
    public string Owner { get; set; } = "";
    public string Attributes { get; set; } = "";
    public bool IsEmptyDirectory { get; set; }
}

public sealed class DiagnosticItem
{
    public string EndpointName { get; set; } = "";
    public EndpointRole Role { get; set; }
    public Severity Severity { get; set; } = Severity.Warning;
    public string Code { get; set; } = "";
    public string RelativePath { get; set; } = "";
    public string Details { get; set; } = "";
    public string Cause { get; set; } = "";
    public string Recommendation { get; set; } = "";
}

public sealed class FolderIndex
{
    public string EndpointName { get; set; } = "";
    public EndpointRole Role { get; set; }
    public string RootPath { get; set; } = "";
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public CompareOptions Options { get; set; } = new();
    public List<ScanItem> Items { get; set; } = new();
    public List<DiagnosticItem> Diagnostics { get; set; } = new();
    public bool IsComplete { get; set; } = false;

    [JsonIgnore] public int FileCount => Items.Count(x => x.Type == ItemTypes.File);
    [JsonIgnore] public int DirectoryCount => Items.Count(x => x.Type == ItemTypes.Directory);
    [JsonIgnore] public long TotalBytes => Items.Where(x => x.Type == ItemTypes.File && x.Size.HasValue).Sum(x => x.Size!.Value);
}

public sealed class CompareRow
{
    public bool Selected { get; set; } = true;
    public Severity Severity { get; set; } = Severity.Warning;
    public string Problem { get; set; } = "";
    public string SourceName { get; set; } = "";
    public string TargetName { get; set; } = "";
    public string Side { get; set; } = "";
    public string RelativePath { get; set; } = "";
    public string MatchingPath { get; set; } = "";
    public string SourceType { get; set; } = "";
    public string TargetType { get; set; } = "";
    public long? SourceSize { get; set; }
    public long? TargetSize { get; set; }
    public DateTime? SourceLastWriteUtc { get; set; }
    public DateTime? TargetLastWriteUtc { get; set; }
    public string SourceHash { get; set; } = "";
    public string TargetHash { get; set; } = "";
    public string SourceAcl { get; set; } = "";
    public string TargetAcl { get; set; } = "";
    public string Details { get; set; } = "";
    public string Recommendation { get; set; } = "";
}

public sealed class CompareSummary
{
    public int SourceFiles { get; set; }
    public int SourceDirectories { get; set; }
    public int TargetFiles { get; set; }
    public int TargetDirectories { get; set; }
    public long SourceBytes { get; set; }
    public long TargetBytes { get; set; }
    public int MissingInTarget { get; set; }
    public int ExtraInTarget { get; set; }
    public int TypeMismatch { get; set; }
    public int SizeMismatch { get; set; }
    public int DateMismatch { get; set; }
    public int HashMismatch { get; set; }
    public int AclMismatch { get; set; }
    public int AttributeMismatch { get; set; }
    public int Diagnostics { get; set; }
    public int EmptyDirectoryIssues { get; set; }
    public int PossibleDuplicates { get; set; }
    public int PossibleRenamedMoved { get; set; }
    public int CompatibilityIssues { get; set; }
    public long MissingBytes { get; set; }
    public long DifferentBytes { get; set; }
    public double ReadinessScore { get; set; }
    public bool Incomplete { get; set; }
    public int TotalProblems => MissingInTarget + ExtraInTarget + TypeMismatch + SizeMismatch + DateMismatch + HashMismatch + AclMismatch + AttributeMismatch + Diagnostics + EmptyDirectoryIssues + PossibleDuplicates + PossibleRenamedMoved + CompatibilityIssues;
}

public sealed class CompareResult
{
    public string ScenarioName { get; set; } = "";
    public List<FolderIndex> SourceIndexes { get; set; } = new();
    public List<FolderIndex> TargetIndexes { get; set; } = new();
    public CompareSummary Summary { get; set; } = new();
    public List<CompareRow> Rows { get; set; } = new();
    public List<string> Recommendations { get; set; } = new();
}

public sealed class ProgressInfo
{
    public string Status { get; set; } = "";
    public string? LogLine { get; set; }
    public int? Percent { get; set; }
}

public sealed class InventoryReport
{
    public int FileCount { get; set; }
    public int DirectoryCount { get; set; }
    public long TotalBytes { get; set; }
    public List<KeyValuePair<string, long>> TopFolders { get; set; } = new();
    public List<ScanItem> TopFiles { get; set; } = new();
    public List<KeyValuePair<string, int>> Extensions { get; set; } = new();
    public List<ScanItem> OldFiles { get; set; } = new();
    public List<ScanItem> EmptyDirectories { get; set; } = new();
}

public static class ItemTypes
{
    public const string File = "file";
    public const string Directory = "dir";
}
