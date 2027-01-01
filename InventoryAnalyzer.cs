namespace axl_validator;

public static class InventoryAnalyzer
{
    public static InventoryReport Analyze(FolderIndex index)
    {
        var report = new InventoryReport
        {
            FileCount = index.FileCount,
            DirectoryCount = index.DirectoryCount,
            TotalBytes = index.TotalBytes
        };

        report.TopFiles = index.Items.Where(x => x.Type == ItemTypes.File && x.Size.HasValue).OrderByDescending(x => x.Size).Take(100).ToList();
        report.Extensions = index.Items.Where(x => x.Type == ItemTypes.File).GroupBy(x => Path.GetExtension(x.RelativePath).ToLowerInvariant()).Select(g => new KeyValuePair<string, int>(string.IsNullOrWhiteSpace(g.Key) ? "(без расширения)" : g.Key, g.Count())).OrderByDescending(x => x.Value).Take(50).ToList();
        report.TopFolders = index.Items.Where(x => x.Type == ItemTypes.File && x.Size.HasValue).GroupBy(x => FirstSegment(x.RelativePath)).Select(g => new KeyValuePair<string, long>(g.Key, g.Sum(x => x.Size ?? 0))).OrderByDescending(x => x.Value).Take(50).ToList();
        report.OldFiles = index.Items.Where(x => x.Type == ItemTypes.File && x.LastWriteUtc.HasValue && x.LastWriteUtc.Value < DateTime.UtcNow.AddYears(-3)).OrderBy(x => x.LastWriteUtc).Take(100).ToList();
        report.EmptyDirectories = index.Items.Where(x => x.Type == ItemTypes.Directory && x.IsEmptyDirectory).Take(500).ToList();
        return report;
    }

    private static string FirstSegment(string path)
    {
        var normalized = path.Replace('\\', '/').Trim('/');
        if (string.IsNullOrWhiteSpace(normalized)) return "(root)";
        var slash = normalized.IndexOf('/');
        return slash >= 0 ? normalized[..slash] : normalized;
    }
}
