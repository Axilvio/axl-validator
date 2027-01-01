using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;

namespace axl_validator;

public sealed class ReportPaths
{
    public string Folder { get; set; } = "";
    public string CsvPath { get; set; } = "";
    public string HtmlPath { get; set; } = "";
    public string JsonPath { get; set; } = "";
    public string ManagementHtmlPath { get; set; } = "";
    public string InventoryHtmlPath { get; set; } = "";
}

public static class Reports
{
    private static string T(string ru, string en) => Localization.Text(ru, en);
    private static string D(string value) => Localization.Display(value);
    private static void ValidateReportDestination(string path, CompareResult result) =>
        PathSafety.EnsureOutputOutsideRoots(path, result.SourceIndexes.Concat(result.TargetIndexes).Select(x => x.RootPath).ToArray());
    private static StreamWriter NewWriter(string path, Encoding encoding)
    {
        PathSafety.RejectReparseAncestors(path);
        return new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None), encoding);
    }
    private static void WriteNewText(string path, string value, Encoding encoding)
    {
        using var writer = NewWriter(path, encoding);
        writer.Write(value);
    }

    public static ReportPaths WriteAll(string folder, CompareResult result, ReportSettings? settings = null)
    {
        settings ??= new ReportSettings();
        ValidateReportDestination(folder, result);
        Directory.CreateDirectory(folder);
        var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_" + Guid.NewGuid().ToString("N")[..8];

        var paths = new ReportPaths
        {
            Folder = folder,
            CsvPath = Path.Combine(folder, $"smb_compare_{stamp}.csv"),
            HtmlPath = Path.Combine(folder, $"smb_compare_{stamp}.html"),
            JsonPath = Path.Combine(folder, $"smb_compare_{stamp}.json"),
            ManagementHtmlPath = Path.Combine(folder, $"management_report_{stamp}.html"),
            InventoryHtmlPath = Path.Combine(folder, $"inventory_{stamp}.html")
        };

        WriteCsv(paths.CsvPath, result.Rows, settings);
        WriteHtml(paths.HtmlPath, result, settings);
        WriteJson(paths.JsonPath, result);

        if (settings.IncludeManagementReport)
            WriteManagementReport(paths.ManagementHtmlPath, result);

        if (settings.IncludeInventoryReport)
            WriteInventory(paths.InventoryHtmlPath, result);

        return paths;
    }

    public static void WriteCsv(string path, IEnumerable<CompareRow> rows, ReportSettings settings)
    {
        var fields = settings.SelectedFields();
        using var writer = NewWriter(path, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        writer.WriteLine(string.Join(";", fields.Select(f => E(f.Title))));

        foreach (var row in rows)
            writer.WriteLine(string.Join(";", fields.Select(f => E(f.Getter(row)))));
    }

    public static void WriteJson(string path, CompareResult result)
    {
        ValidateReportDestination(path, result);
        WriteNewText(path, JsonSerializer.Serialize(result, AppDb.JsonOptions()), new UTF8Encoding(false));
    }

    public static void WriteHtml(string path, CompareResult result, ReportSettings settings)
    {
        ValidateReportDestination(path, result);
        var fields = settings.SelectedFields();

        var sb = new StringBuilder();
        var title = T("AXL Validator — технический отчёт","AXL Validator — technical report");
        Header(sb, title);

        sb.AppendLine($"<h1>{H(title)}</h1>");
        sb.AppendLine($"<p class='muted'>{T("Создано","Created")}: {H(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"))}</p>");

        SummaryBlock(sb, result);

        if (settings.IncludeRecommendations)
        {
            sb.AppendLine($"<section><h2>{T("Рекомендации","Recommendations")}</h2><ol>");
            foreach (var rec in result.Recommendations)
                sb.AppendLine($"<li>{H(D(rec))}</li>");
            sb.AppendLine("</ol></section>");
        }

        sb.AppendLine($"<section><h2>{T("Фильтры","Filters")}</h2><div class='filters'>");
        sb.AppendLine($"<label>{T("Поиск","Search")}<input id='q' oninput='filterRows()' placeholder='{H(T("путь, ошибка, рекомендация","path, error, recommendation"))}'></label>");
        foreach (var filter in new[] { ("sev", T("Критичность","Severity")), ("prob", T("Проблема","Problem")), ("src", T("Источник","Source")), ("tgt", T("Копия","Target")), ("side", T("Сторона","Side")) })
            sb.AppendLine($"<label>{H(filter.Item2)}<select id='{filter.Item1}' onchange='filterRows()'><option value=''>{T("Все","All")}</option></select></label>");
        sb.AppendLine("</div></section>");
        sb.AppendLine($"<section><h2>{T("Расхождения","Differences")}</h2><table id='tbl'><thead><tr>");
        for (var i = 0; i < fields.Count; i++)
            sb.AppendLine($"<th onclick='sortTable({i})'>{H(fields[i].Title)}</th>");
        sb.AppendLine("</tr></thead><tbody>");

        foreach (var r in result.Rows)
        {
            sb.AppendLine($"<tr data-sev='{H(ReportSettings.TranslateSeverity(r.Severity))}' data-prob='{H(D(r.Problem))}' data-src='{H(r.SourceName)}' data-tgt='{H(r.TargetName)}' data-side='{H(D(r.Side))}'>");

            foreach (var field in fields)
            {
                var value = field.Getter(r);
                var css = field.Key is "RelativePath" or "MatchingPath" or "SourceHash" or "TargetHash" or "SourceAcl" or "TargetAcl"
                    ? " class='path'"
                    : "";

                if (field.Key == "Severity")
                    sb.AppendLine($"<td class='{Css(r.Severity)}'>{H(value)}</td>");
                else if (field.Key == "Problem")
                    sb.AppendLine($"<td><b>{H(value)}</b></td>");
                else
                    sb.AppendLine($"<td{css}>{H(value)}</td>");
            }

            sb.AppendLine("</tr>");
        }

        sb.AppendLine("</tbody></table></section>");
        Script(sb);
        Footer(sb);
        WriteNewText(path, sb.ToString(), new UTF8Encoding(false));
    }

    public static void WriteManagementReport(string path, CompareResult result)
    {
        var s = result.Summary;
        ValidateReportDestination(path, result);
        var ready = !s.Incomplete && s.TotalProblems == 0;
        var almost = !s.Incomplete && !result.Rows.Any(x => x.Severity == Severity.Critical) && s.ReadinessScore >= 99.5;
        var status = s.Incomplete ? T("Проверка неполная","Scan incomplete") : ready ? T("Готово","Ready") : almost ? T("Почти готово","Nearly ready") : T("Не готово","Not ready");
        var cls = ready ? "ok" : almost ? "warn" : "bad";

        var sb = new StringBuilder();
        var title = T("Краткий отчёт по миграции файлового хранилища","Storage migration overview");
        Header(sb, title);
        sb.AppendLine($"<h1>{H(title)}</h1>");
        sb.AppendLine($"<div class='big {cls}'>{T("Статус","Status")}: {H(status)}</div>");
        sb.AppendLine($"<div class='big'>{T("Готовность копии","Copy readiness")}: {(s.Incomplete ? T("не определена","unknown") : s.ReadinessScore.ToString("0.##")+"%")}</div>");
        SummaryBlock(sb, result);

        sb.AppendLine($"<section><h2>{T("Вывод","Conclusion")}</h2>");
        sb.AppendLine(ready
            ? T("<p>По выбранным параметрам проверки копия соответствует источнику.</p>","<p>The copy matches the source for the selected checks.</p>")
            : T("<p>Старое хранилище пока отключать нельзя. Нужно устранить проблемы, затем повторить проверку.</p>","<p>Do not retire the source storage yet. Resolve the issues and repeat the check.</p>"));
        sb.AppendLine($"</section><section><h2>{T("Что сделать","Next steps")}</h2><ol>");

        foreach (var rec in result.Recommendations.Take(8))
            sb.AppendLine($"<li>{H(D(rec))}</li>");

        sb.AppendLine("</ol></section>");
        Footer(sb);
        WriteNewText(path, sb.ToString(), new UTF8Encoding(false));
    }

    private static void WriteInventory(string path, CompareResult result)
    {
        var sb = new StringBuilder();
        var title = T("Инвентаризация хранилищ","Storage inventory");
        Header(sb, title);
        sb.AppendLine($"<h1>{H(title)}</h1>");

        foreach (var index in result.SourceIndexes.Concat(result.TargetIndexes))
        {
            var inv = InventoryAnalyzer.Analyze(index);
            sb.AppendLine($"<section><h2>{H(index.EndpointName)} — {H(index.RootPath)}</h2><div class='cards'>");
            Card(sb, T("Файлов","Files"), inv.FileCount.ToString("n0"), "");
            Card(sb, T("Папок","Folders"), inv.DirectoryCount.ToString("n0"), "");
            Card(sb, T("Объем","Size"), FormatBytes(inv.TotalBytes), "");
            Card(sb, T("Пустых папок","Empty folders"), inv.EmptyDirectories.Count.ToString("n0"), "warn");
            sb.AppendLine("</div>");

            sb.AppendLine(T("<h3>Топ папок по объему</h3><table><tr><th>Папка</th><th>Объем</th></tr>","<h3>Largest folders</h3><table><tr><th>Folder</th><th>Size</th></tr>"));
            foreach (var x in inv.TopFolders.Take(20))
                sb.AppendLine($"<tr><td class='path'>{H(x.Key)}</td><td>{H(FormatBytes(x.Value))}</td></tr>");
            sb.AppendLine("</table>");

            sb.AppendLine(T("<h3>Топ расширений</h3><table><tr><th>Расширение</th><th>Файлов</th></tr>","<h3>Top extensions</h3><table><tr><th>Extension</th><th>Files</th></tr>"));
            foreach (var x in inv.Extensions.Take(20))
                sb.AppendLine($"<tr><td>{H(x.Key)}</td><td>{x.Value:n0}</td></tr>");
            sb.AppendLine("</table>");

            sb.AppendLine(T("<h3>Самые большие файлы</h3><table><tr><th>Путь</th><th>Размер</th></tr>","<h3>Largest files</h3><table><tr><th>Path</th><th>Size</th></tr>"));
            foreach (var x in inv.TopFiles.Take(30))
                sb.AppendLine($"<tr><td class='path'>{H(x.RelativePath)}</td><td>{H(FormatBytes(x.Size ?? 0))}</td></tr>");
            sb.AppendLine("</table></section>");
        }

        Footer(sb);
        WriteNewText(path, sb.ToString(), new UTF8Encoding(false));
    }

    public static string CreateDiagnosticPackage(string folder, CompareResult? result, ReportPaths? reports, string logText, bool maskPaths)
    {
        PathSafety.EnsureOutputOutsideRoots(folder, result == null ? Array.Empty<string>() :
            result.SourceIndexes.Concat(result.TargetIndexes).Select(i => i.RootPath).ToArray());
        Directory.CreateDirectory(folder);
        var zipPath = Path.Combine(folder, $"diagnostic_package_{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}.zip");
        using var file = new FileStream(zipPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using var zip = new ZipArchive(file, ZipArchiveMode.Create);
        void AddText(string name, string text)
        {
            using var writer = new StreamWriter(zip.CreateEntry(name, CompressionLevel.Optimal).Open(), new UTF8Encoding(false));
            writer.Write(text);
        }
        AddText("environment.txt", $"Product: AXL Validator{Environment.NewLine}OS: {Environment.OSVersion}{Environment.NewLine}LongPathsEnabled: {LongPathUtil.IsLongPathsEnabled()}{Environment.NewLine}");
        if (result != null)
            AddText("summary.json", JsonSerializer.Serialize(result.Summary, AppDb.JsonOptions()));
        if (maskPaths)
            AddText("privacy.txt", "Privacy mode: raw logs, device names, report rows, file paths and ACLs omitted. Review before sharing.");
        else
        {
            AddText("log.txt", logText);
            if (reports != null)
                foreach (var report in new[] { reports.CsvPath, reports.HtmlPath, reports.ManagementHtmlPath })
                    if (File.Exists(report))
                    {
                        PathSafety.RejectReparseAncestors(report);
                        zip.CreateEntryFromFile(report, Path.GetFileName(report), CompressionLevel.Optimal);
                    }
        }
        return zipPath;
    }

    private static void Header(StringBuilder sb, string title)
    {
        sb.AppendLine($"<!doctype html><html lang='{Localization.Language}'><head><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'>");
        sb.AppendLine($"<title>{H(title)}</title>");
        sb.AppendLine("""
<style>
body{font-family:Segoe UI,Arial,sans-serif;background:#f5f7fb;color:#172033;margin:24px}
h1{margin-bottom:4px}.muted{color:#667085}section{background:white;border:1px solid #e5e7eb;border-radius:16px;padding:16px;margin:16px 0;box-shadow:0 8px 24px rgba(0,0,0,.04)}
.cards{display:grid;grid-template-columns:repeat(auto-fit,minmax(180px,1fr));gap:12px}.card{background:#f9fafb;border:1px solid #e5e7eb;border-radius:14px;padding:14px}.card b{display:block;font-size:24px;margin-top:6px}
table{width:100%;border-collapse:collapse;background:white}th,td{padding:8px;border-bottom:1px solid #e5e7eb;text-align:left;font-size:13px;vertical-align:top}
th{background:#111827;color:white;position:sticky;top:0;cursor:pointer}.path{font-family:Consolas,monospace;word-break:break-all}
.filters{display:grid;grid-template-columns:repeat(auto-fit,minmax(190px,1fr));gap:12px}input,select{width:100%;padding:9px;border:1px solid #d0d5dd;border-radius:10px;box-sizing:border-box}
.bad,.Critical{color:#b42318}.warn,.Warning,.Important{color:#b54708}.ok,.Info{color:#027a48}.big{font-size:24px;font-weight:700;margin:12px 0}
</style>
""");
        sb.AppendLine("</head><body>");
    }

    private static void SummaryBlock(StringBuilder sb, CompareResult result)
    {
        var s = result.Summary;
        sb.AppendLine(T("<section><h2>Сводка</h2><div class='cards'>","<section><h2>Summary</h2><div class='cards'>"));
        Card(sb, T("Сценарий","Scenario"), D(result.ScenarioName), "");
        Card(sb, T("Готовность","Readiness"), s.Incomplete ? T("Не определена","Unknown") : $"{s.ReadinessScore:0.##}%", !s.Incomplete && s.ReadinessScore >= 99.9 ? "ok" : "bad");
        Card(sb, T("Проблем всего","Total issues"), s.TotalProblems.ToString("n0"), s.TotalProblems == 0 ? "ok" : "bad");
        Card(sb, T("Отсутствует","Missing"), s.MissingInTarget.ToString("n0"), s.MissingInTarget == 0 ? "ok" : "bad");
        Card(sb, T("Объем недостающих","Missing bytes"), FormatBytes(s.MissingBytes), s.MissingBytes == 0 ? "ok" : "bad");
        Card(sb, T("Разный SHA-256","SHA-256 mismatch"), s.HashMismatch.ToString("n0"), s.HashMismatch == 0 ? "ok" : "bad");
        Card(sb, T("Разный размер","Size mismatch"), s.SizeMismatch.ToString("n0"), s.SizeMismatch == 0 ? "ok" : "warn");
        Card(sb, T("Ошибки/диагностика","Diagnostics"), s.Diagnostics.ToString("n0"), s.Diagnostics == 0 ? "ok" : "warn");
        Card(sb, T("ACL отличаются","ACL mismatch"), s.AclMismatch.ToString("n0"), s.AclMismatch == 0 ? "ok" : "warn");
        Card(sb, T("Проблемы имен","Filename compatibility"), s.CompatibilityIssues.ToString("n0"), s.CompatibilityIssues == 0 ? "ok" : "warn");
        sb.AppendLine("</div></section>");
    }

    private static void Card(StringBuilder sb, string title, string value, string cls)
    {
        sb.AppendLine($"<div class='card'><span>{H(title)}</span><b class='{cls}'>{H(value)}</b></div>");
    }

    private static void Script(StringBuilder sb)
    {
        sb.AppendLine("""
<script>
function uniq(attr){const set=new Set();document.querySelectorAll('#tbl tbody tr').forEach(r=>{const v=r.getAttribute(attr)||'';if(v)set.add(v);});return Array.from(set).sort();}
function fill(id,attr){const s=document.getElementById(id);if(!s)return;uniq(attr).forEach(v=>{let o=document.createElement('option');o.value=v;o.textContent=v;s.appendChild(o);});}
fill('sev','data-sev');fill('prob','data-prob');fill('src','data-src');fill('tgt','data-tgt');fill('side','data-side');
function filterRows(){const q=(document.getElementById('q').value||'').toLowerCase();const sev=document.getElementById('sev').value,prob=document.getElementById('prob').value,src=document.getElementById('src').value,tgt=document.getElementById('tgt').value,side=document.getElementById('side').value;document.querySelectorAll('#tbl tbody tr').forEach(r=>{const ok=(!q||r.innerText.toLowerCase().includes(q))&&(!sev||r.dataset.sev===sev)&&(!prob||r.dataset.prob===prob)&&(!src||r.dataset.src===src)&&(!tgt||r.dataset.tgt===tgt)&&(!side||r.dataset.side===side);r.style.display=ok?'':'none';});}
let sortDir=1;function sortTable(n){const tbody=document.querySelector('#tbl tbody');const rows=Array.from(tbody.rows);rows.sort((a,b)=>a.cells[n].innerText.localeCompare(b.cells[n].innerText,document.documentElement.lang,{numeric:true})*sortDir);sortDir*=-1;rows.forEach(r=>tbody.appendChild(r));}
</script>
""");
    }

    private static void Footer(StringBuilder sb) => sb.AppendLine("</body></html>");

    private static string E(string value)
    {
        // Spreadsheet formula injection: neutralize leading formula/control characters after whitespace.
        var significant = value.TrimStart();
        if (value.Length > 0 && (value[0] is '\t' or '\r' or '\n' ||
            significant.Length > 0 && significant[0] is '=' or '+' or '-' or '@'))
            value = "'" + value;
        return value.Contains(';') || value.Contains('"') || value.Contains('\n') || value.Contains('\r')
            ? "\"" + value.Replace("\"", "\"\"") + "\""
            : value;
    }

    public static string FormatBytes(long bytes)
    {
        string[] units = Localization.English ? new[] { "B", "KiB", "MiB", "GiB", "TiB", "PiB" } : new[] { "Б", "КиБ", "МиБ", "ГиБ", "ТиБ", "ПиБ" };
        double value = bytes;
        var unit = 0;

        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return $"{value:0.##} {units[unit]}";
    }

    private static string Css(Severity s) => s == Severity.Critical ? "bad" : s == Severity.Info ? "ok" : "warn";
    private static string H(string value) => WebUtility.HtmlEncode(value);
}
