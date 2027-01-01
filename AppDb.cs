using System.Text.Json;

namespace axl_validator;

public sealed class AppDb
{
    private static readonly object Sync = new();

    public static string DataFolder
    {
        get
        {
            var baseFolder = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(baseFolder))
                throw new InvalidOperationException("Local application data directory is unavailable.");

            var folder = Path.Combine(baseFolder, "axl_validator");
            PathSafety.RejectReparseAncestors(folder);
            Directory.CreateDirectory(folder);
            return folder;
        }
    }

    private readonly string _dataDirectory;
    private string SettingsPath => Path.Combine(_dataDirectory, "settings.json");
    private string HistoryPath => Path.Combine(_dataDirectory, "history.json");
    private string SnapshotsPath => Path.Combine(_dataDirectory, "snapshots.json");
    private string ProfilesPath => Path.Combine(_dataDirectory, "profiles.json");

    private readonly Dictionary<string, string> _settings;
    private readonly List<HistoryEntry> _history;
    private readonly List<SnapshotEntry> _snapshots;
    private readonly Dictionary<string, CompareOptions> _profiles;

    public AppDb(string? dataDirectory = null)
    {
        // Explicit per-instance injection is used by disposable UI tests; no environment or global override.
        _dataDirectory = dataDirectory == null ? DataFolder : PathSafety.ValidateAbsoluteDirectory(dataDirectory, mustExist: false);
        PathSafety.EnsureOutputOutsideRoots(_dataDirectory);
        Directory.CreateDirectory(_dataDirectory);
        PathSafety.RejectReparseAncestors(_dataDirectory);
        try
        {
            _settings = LoadJson(SettingsPath, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
            _history = LoadJson(HistoryPath, new List<HistoryEntry>());
            _snapshots = LoadJson(SnapshotsPath, new List<SnapshotEntry>());
            _profiles = LoadJson(ProfilesPath, new Dictionary<string, CompareOptions>(StringComparer.OrdinalIgnoreCase));
        }
        catch (Exception ex)
        {
            StartupLog.Write(ex);
            _settings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            _history = new List<HistoryEntry>();
            _snapshots = new List<SnapshotEntry>();
            _profiles = new Dictionary<string, CompareOptions>(StringComparer.OrdinalIgnoreCase);
        }
    }

    public string GetSetting(string key, string fallback = "")
    {
        lock (Sync)
        {
            return _settings.TryGetValue(key, out var value) ? value : fallback;
        }
    }

    public void SetSetting(string key, string value)
    {
        lock (Sync)
        {
            _settings[key] = value;
            SaveJson(SettingsPath, _settings);
        }
    }

    public T GetJsonSetting<T>(string key, T fallback)
    {
        var json = GetSetting(key, "");
        if (string.IsNullOrWhiteSpace(json))
            return fallback;

        try
        {
            return JsonSerializer.Deserialize<T>(json, JsonOptions()) ?? fallback;
        }
        catch (Exception ex)
        {
            StartupLog.Write(ex);
            return fallback;
        }
    }

    public void SetJsonSetting<T>(string key, T value)
    {
        try
        {
            SetSetting(key, JsonSerializer.Serialize(value, JsonOptions()));
        }
        catch (Exception ex)
        {
            StartupLog.Write(ex);
        }
    }

    public void AddHistory(HistoryEntry entry)
    {
        lock (Sync)
        {
            _history.Insert(0, entry);

            if (_history.Count > 300)
                _history.RemoveRange(300, _history.Count - 300);

            SaveJson(HistoryPath, _history);
        }
    }

    public List<HistoryEntry> GetHistory()
    {
        lock (Sync)
        {
            return _history
                .OrderByDescending(x => x.DateLocal)
                .Take(200)
                .ToList();
        }
    }

    public void SaveSnapshot(string label, CompareResult result)
    {
        lock (Sync)
        {
            _snapshots.Insert(0, new SnapshotEntry
            {
                DateLocal = DateTime.Now,
                Label = label,
                Scenario = result.ScenarioName,
                Problems = result.Summary.TotalProblems,
                Missing = result.Summary.MissingInTarget,
                HashMismatch = result.Summary.HashMismatch,
                Readiness = result.Summary.ReadinessScore
            });

            if (_snapshots.Count > 300)
                _snapshots.RemoveRange(300, _snapshots.Count - 300);

            SaveJson(SnapshotsPath, _snapshots);
        }
    }

    public List<SnapshotEntry> GetSnapshots()
    {
        lock (Sync)
        {
            return _snapshots
                .OrderByDescending(x => x.DateLocal)
                .Take(200)
                .ToList();
        }
    }

    public void SaveProfile(string name, CompareOptions options)
    {
        lock (Sync)
        {
            _profiles[name] = options;
            SaveJson(ProfilesPath, _profiles);
        }
    }

    private static T LoadJson<T>(string path, T fallback)
    {
        try
        {
            if (!File.Exists(path))
                return fallback;

            PathSafety.RejectReparseAncestors(path);
            var json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json))
                return fallback;

            return JsonSerializer.Deserialize<T>(json, JsonOptions()) ?? fallback;
        }
        catch (Exception ex)
        {
            StartupLog.Write(ex);
            return fallback;
        }
    }

    private static void SaveJson<T>(string path, T value)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            PathSafety.RejectReparseAncestors(path);
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    JsonSerializer.Serialize(stream, value, JsonOptions());
                PathSafety.RejectReparseAncestors(path);
                File.Move(temp, path, true);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        catch (Exception ex)
        {
            StartupLog.Write(ex);
        }
    }

    public static JsonSerializerOptions JsonOptions() => new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };
}

public sealed class HistoryEntry
{
    public DateTime DateLocal { get; set; } = DateTime.Now;
    public string Scenario { get; set; } = "";
    public string Source { get; set; } = "";
    public string Target { get; set; } = "";
    public int Problems { get; set; }
    public double Readiness { get; set; }
    public string ReportFolder { get; set; } = "";
    public string HtmlReport { get; set; } = "";
    public string ManagementReport { get; set; } = "";

    public override string ToString()
    {
        return $"{DateLocal:yyyy-MM-dd HH:mm} | {Localization.Display(Scenario)} | {Localization.Text("готовность","readiness")} {Readiness:0.##}% | {Localization.Text("проблем","issues")} {Problems:n0}";
    }
}

public sealed class SnapshotEntry
{
    public DateTime DateLocal { get; set; }
    public string Label { get; set; } = "";
    public string Scenario { get; set; } = "";
    public int Problems { get; set; }
    public int Missing { get; set; }
    public int HashMismatch { get; set; }
    public double Readiness { get; set; }

    public override string ToString()
    {
        return $"{DateLocal:yyyy-MM-dd HH:mm} | {Label} | {Localization.Display(Scenario)} | {Localization.Text("проблем","issues")} {Problems:n0}, {Localization.Text("отсутствует","missing")} {Missing:n0}, SHA {HashMismatch:n0}, {Localization.Text("готовность","readiness")} {Readiness:0.##}%";
    }
}
