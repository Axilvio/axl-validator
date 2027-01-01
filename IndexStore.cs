using System.Text;
using System.Text.Json;

namespace axl_validator;

public static class IndexStore
{
    public static void Save(string path, FolderIndex index)
    {
        Validate(index);
        PathSafety.EnsureOutputOutsideRoots(path, index.RootPath);
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        JsonSerializer.Serialize(stream, index, AppDb.JsonOptions());
    }

    public static FolderIndex Load(string path)
    {
        PathSafety.RejectReparseAncestors(path);
        using var stream = File.OpenRead(path);
        var index = JsonSerializer.Deserialize<FolderIndex>(stream, AppDb.JsonOptions())
            ?? throw new InvalidOperationException("Invalid index.");
        Validate(index);
        return index;
    }

    private static void Validate(FolderIndex index)
    {
        if (string.IsNullOrWhiteSpace(index.RootPath) || string.IsNullOrWhiteSpace(index.EndpointName) || index.Items == null ||
            index.Diagnostics == null || index.Options == null || !Enum.IsDefined(index.Role) || !Enum.IsDefined(index.Options.Mode) ||
            index.Options.Exclusions == null || index.Options.IncludeOnlyRelativeRoots == null || index.Options.ImportantExtensions == null)
            throw new InvalidDataException("Index metadata is missing or invalid.");
        var root = PathSafety.FullPath(index.RootPath);
        foreach (var item in index.Items)
        {
            if (item == null || item.Type is not (ItemTypes.File or ItemTypes.Directory) || item.Size < 0 ||
                item.RootPath != index.RootPath || item.EndpointName != index.EndpointName || item.Role != index.Role ||
                item.Sha256 == null || item.AclSddl == null || item.Attributes == null)
                throw new InvalidDataException("Invalid index item.");
            _ = PathSafety.IncludedPath(root, item.RelativePath);
        }
        foreach (var d in index.Diagnostics)
            if (d == null || !Enum.IsDefined(d.Severity) || string.IsNullOrWhiteSpace(d.Code) ||
                d.EndpointName != index.EndpointName || d.Role != index.Role)
                throw new InvalidDataException("Invalid index diagnostic.");
    }
}
