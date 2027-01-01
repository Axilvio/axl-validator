using System.Globalization;
namespace axl_validator;

public static class CliRunner
{
    private static string T(string ru, string en) => Localization.English ? en : ru;
    public static int Run(string[] args)
    {
        try
        {
            if (args.Length == 0 || (args.Length == 1 && (args[0].Equals("help", StringComparison.OrdinalIgnoreCase) || args[0] == "--help")))
            {
                Help();
                return 0;
            }
            var cmd = args[0].ToLowerInvariant();
            if (cmd is not ("compare" or "index")) throw new ArgumentException("Unknown command: " + cmd);
            var map = Parse(cmd, args.Skip(1).ToArray());
            if (map.TryGetValue("lang", out var lang)) Localization.SetLanguage(lang.ToLowerInvariant());
            return cmd == "compare" ? Compare(map) : CreateIndex(map);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(T("ОШИБКА: ", "ERROR: ") + ex.Message);
            return 3;
        }
    }

    private static int Compare(Dictionary<string, string> map)
    {
        var source = PathSafety.ValidateAbsoluteDirectory(Need(map, "source"));
        var target = PathSafety.ValidateAbsoluteDirectory(Need(map, "target"));
        if (PathSafety.IsWithin(source, target) || PathSafety.IsWithin(target, source))
            throw new ArgumentException("Source and target must not overlap.");
        var report = PathSafety.FullPath(map.TryGetValue("report", out var r) ? r : Environment.CurrentDirectory);
        PathSafety.EnsureOutputOutsideRoots(report, source, target);

        var options = Defaults.Options();
        if (map.TryGetValue("mode", out var mode))
            options.Mode = mode.ToLowerInvariant() switch { "structure" => CheckMode.StructureOnly, "standard" => CheckMode.Standard, "deep" => CheckMode.Deep, _ => throw new ArgumentException("Invalid --mode (structure|standard|deep).") };
        if (options.Mode == CheckMode.StructureOnly && (map.ContainsKey("hash") || map.ContainsKey("date") || map.ContainsKey("acl") || map.ContainsKey("locked")))
            throw new ArgumentException("File checks are incompatible with structure-only mode.");
        options.CheckHash = map.ContainsKey("hash") || options.Mode == CheckMode.Deep;
        options.CheckDate = map.ContainsKey("date") || options.Mode == CheckMode.Deep;
        options.CheckAcl = map.ContainsKey("acl");
        options.CheckLockedFiles = map.ContainsKey("locked");
        Directory.CreateDirectory(report);
        var run = Guid.NewGuid().ToString("N");
        var src = FolderScanner.Scan(new Endpoint { Name = "source", Path = source, Role = EndpointRole.Source }, options, null, CancellationToken.None, Path.Combine(report, $"source-{run}.scan.session.json"));
        var tgt = FolderScanner.Scan(new Endpoint { Name = "target", Path = target, Role = EndpointRole.Target }, options, null, CancellationToken.None, Path.Combine(report, $"target-{run}.scan.session.json"));
        var result = FolderComparer.CompareOneToOne(src, tgt, options);
        var paths = Reports.WriteAll(report, result);

        Console.WriteLine(result.Summary.Incomplete ? T("Проверка неполная.", "Scan incomplete.") : T("Готово.", "Done."));
        Console.WriteLine(T("Готовность: ", "Readiness: ") + (result.Summary.Incomplete ? T("не определена", "unknown") : result.Summary.ReadinessScore.ToString("0.##", CultureInfo.InvariantCulture) + "%"));
        Console.WriteLine(T("Проблем: ", "Problems: ") + result.Summary.TotalProblems);
        Console.WriteLine("HTML: " + paths.HtmlPath);
        if (result.Summary.Incomplete) return 3;
        if (map.ContainsKey("exit-code"))
        {
            if (result.Rows.Any(x => x.Severity == Severity.Critical)) return 2;
            if (result.Summary.TotalProblems > 0) return 1;
        }
        return 0;
    }

    private static int CreateIndex(Dictionary<string, string> map)
    {
        var path = PathSafety.ValidateAbsoluteDirectory(Need(map, "path"));
        var output = PathSafety.FullPath(Need(map, "out"));
        PathSafety.EnsureOutputOutsideRoots(output, path);
        if (File.Exists(output) || Directory.Exists(output)) throw new IOException("Index destination already exists.");
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        var name = map.TryGetValue("name", out var n) ? n : "index";
        var options = Defaults.Options();
        options.CheckHash = map.ContainsKey("hash");
        options.CheckAcl = map.ContainsKey("acl");
        var index = FolderScanner.Scan(new Endpoint { Name = name, Path = path, Role = EndpointRole.Source }, options, null, CancellationToken.None, output + "." + Guid.NewGuid().ToString("N") + ".session.json");
        IndexStore.Save(output, index);
        Console.WriteLine(T("Индекс сохранён: ", "Index saved: ") + output);
        return index.IsComplete ? 0 : 3;
    }

    private static Dictionary<string, string> Parse(string command, string[] args)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var values = (command == "compare" ? new[] { "source", "target", "report", "mode", "lang" } : new[] { "path", "out", "name", "lang" }).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var flags = (command == "compare" ? new[] { "hash", "date", "acl", "locked", "exit-code" } : new[] { "hash", "acl" }).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < args.Length; i++)
        {
            var a = args[i];
            if (!a.StartsWith("--") || a.Length == 2) throw new ArgumentException("Unexpected argument: " + a);
            var key = a[2..];
            if (result.ContainsKey(key)) throw new ArgumentException("Duplicate argument: " + a);
            if (values.Contains(key))
            {
                if (i + 1 == args.Length || args[i+1].StartsWith("--") || string.IsNullOrWhiteSpace(args[i+1]))
                    throw new ArgumentException("Missing value for " + a);
                result.Add(key, args[++i]);
            }
            else if (flags.Contains(key)) result.Add(key, "true");
            else throw new ArgumentException("Unknown argument: " + a);
        }
        if (result.TryGetValue("lang", out var lang) && !lang.Equals("en", StringComparison.OrdinalIgnoreCase) && !lang.Equals("ru", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Invalid --lang (en|ru).");
        return result;
    }

    private static string Need(Dictionary<string, string> map, string key) =>
        map.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : throw new ArgumentException("Missing --" + key);

    private static void Help()
    {
        Console.WriteLine("""
AXL Validator — read-only comparison and inventory

compare --source "C:\Source" --target "C:\Target" --report "C:\Reports" --mode standard --exit-code
compare --source "C:\Source" --target "C:\Target" --report "C:\Reports" --mode deep --hash --acl --lang en
index --path "C:\Source" --out "C:\Reports\index.smbcmpindex.json" --name "Test" --lang ru

Exit codes:
0 - completed (with --exit-code: no differences)
1 - non-critical differences (compare --exit-code)
2 - critical differences (compare --exit-code)
3 - execution error or incomplete scan (always)
""");
    }
}
