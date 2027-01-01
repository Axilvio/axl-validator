namespace axl_validator;

public sealed class ReportSettings
{
    public List<string> IncludedFieldKeys { get; set; } = DefaultFieldKeys();
    public bool IncludeTechnicalDetails { get; set; } = true;
    public bool IncludeRecommendations { get; set; } = true;
    public bool IncludeManagementReport { get; set; } = true;
    public bool IncludeInventoryReport { get; set; } = true;

    public static List<ReportField> AllFields() => new()
    {
        new("Selected", Localization.Text("Выбрано","Selected"), r => r.Selected ? Localization.Text("Да","Yes") : Localization.Text("Нет","No")),
        new("Severity", Localization.Text("Критичность","Severity"), r => TranslateSeverity(r.Severity)),
        new("Problem", Localization.Text("Тип проблемы","Problem type"), r => Localization.Display(r.Problem)),
        new("SourceName", Localization.Text("Источник","Source"), r => r.SourceName),
        new("TargetName", Localization.Text("Копия","Target"), r => r.TargetName),
        new("Side", Localization.Text("Сторона","Side"), r => Localization.Display(r.Side)),
        new("RelativePath", Localization.Text("Путь","Path"), r => r.RelativePath),
        new("MatchingPath", Localization.Text("Похожий путь","Matching path"), r => r.MatchingPath),
        new("SourceType", Localization.Text("Тип в источнике","Source type"), r => TranslateType(r.SourceType)),
        new("TargetType", Localization.Text("Тип в копии","Target type"), r => TranslateType(r.TargetType)),
        new("SourceSize", Localization.Text("Размер в источнике","Source size"), r => r.SourceSize?.ToString() ?? ""),
        new("TargetSize", Localization.Text("Размер в копии","Target size"), r => r.TargetSize?.ToString() ?? ""),
        new("SourceLastWriteUtc", Localization.Text("Дата источника UTC","Source timestamp UTC"), r => r.SourceLastWriteUtc?.ToString("u") ?? ""),
        new("TargetLastWriteUtc", Localization.Text("Дата копии UTC","Target timestamp UTC"), r => r.TargetLastWriteUtc?.ToString("u") ?? ""),
        new("SourceHash", Localization.Text("SHA-256 источника","Source SHA-256"), r => r.SourceHash),
        new("TargetHash", Localization.Text("SHA-256 копии","Target SHA-256"), r => r.TargetHash),
        new("Details", Localization.Text("Детали","Details"), r => Localization.Display(r.Details)),
        new("Recommendation", Localization.Text("Рекомендация","Recommendation"), r => Localization.Display(r.Recommendation)),
        new("SourceAcl", Localization.Text("ACL источника","Source ACL"), r => r.SourceAcl),
        new("TargetAcl", Localization.Text("ACL копии","Target ACL"), r => r.TargetAcl)
    };

    public static List<string> DefaultFieldKeys() => new()
    {
        "Severity",
        "Problem",
        "SourceName",
        "TargetName",
        "Side",
        "RelativePath",
        "MatchingPath",
        "SourceSize",
        "TargetSize",
        "SourceLastWriteUtc",
        "TargetLastWriteUtc",
        "Details",
        "Recommendation"
    };

    public List<ReportField> SelectedFields()
    {
        var all = AllFields();
        var keys = IncludedFieldKeys is not { Count: > 0 } ? DefaultFieldKeys() : IncludedFieldKeys;
        var selected = all.Where(f => keys.Contains(f.Key, StringComparer.OrdinalIgnoreCase))
            .Where(f => IncludeTechnicalDetails || f.Key is not ("SourceHash" or "TargetHash" or "SourceAcl" or "TargetAcl" or "Details"))
            .Where(f => IncludeRecommendations || f.Key != "Recommendation").ToList();
        return selected.Count > 0 ? selected : all.Where(f => f.Key is "Severity" or "Problem").ToList();
    }

    public static string TranslateSeverity(Severity severity) => severity switch
    {
        Severity.Critical => Localization.Text("Критично","Critical"),
        Severity.Important => Localization.Text("Важно","Important"),
        Severity.Warning => Localization.Text("Предупреждение","Warning"),
        Severity.Info => Localization.Text("Информация","Information"),
        _ => severity.ToString()
    };

    public static string TranslateType(string type) => type switch
    {
        ItemTypes.File => Localization.Text("Файл","File"),
        ItemTypes.Directory => Localization.Text("Папка","Directory"),
        "" => "",
        _ => type
    };
}

public sealed class ReportField
{
    public string Key { get; }
    public string Title { get; }
    public Func<CompareRow, string> Getter { get; }

    public ReportField(string key, string title, Func<CompareRow, string> getter)
    {
        Key = key;
        Title = title;
        Getter = getter;
    }

    public override string ToString() => Title;
}
