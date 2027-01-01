using System.Globalization;
using System.Reflection;
using System.Windows.Forms;
using axl_validator;

internal static class UiSmoke
{
    private static int _passed;

    [STAThread]
    private static void Main()
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Native Windows STA is required.");
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        var root = Path.Combine(Path.GetTempPath(), "axl-ui-smoke-" + Guid.NewGuid().ToString("N"));
        var data = Path.Combine(root, "data");
        var otherData = Path.Combine(root, "other-data");
        var source = Path.Combine(root, "source");
        var target = Path.Combine(root, "target");
        var reports = Path.Combine(root, "reports");
        Directory.CreateDirectory(root);
        try
        {
            // Explicit injected disposable store. Do not initialize the real user's settings.
            var db = new AppDb(data);
            db.SetSetting("source", source);
            db.SetSetting("target", target);
            db.SetSetting("report", reports);
            db.SetJsonSetting("options", new axl_validator.CompareOptions { Mode = CheckMode.Deep, CheckHash = true });
            db.SetSetting("language", "en");
            Check(new AppDb(data).GetSetting("language") == "en", "language persists in isolated instance");
            Check(new AppDb(otherData).GetSetting("language", "") == "", "separate instance remains independent");

            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ru-RU");
            Localization.SetLanguage(null);
            Check(Localization.Language == "ru" && Localization.Text("Ошибка") == "Ошибка", "Russian Windows culture fallback");
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
            Localization.SetLanguage("invalid");
            Check(Localization.Language == "en" && Localization.Text("Ошибка") == "Error", "English Windows culture fallback for invalid preference");
            Check(Localization.Display("НЕПОЛНАЯ ПРОВЕРКА") == "INCOMPLETE CHECK", "incomplete canonical code translates");
            Check(Localization.Display("Unknown OS diagnostic: test.txt") == "Unknown OS diagnostic: test.txt", "unknown diagnostic stays verbatim");

            CheckLocale(data, "en", new[] {"Validation wizard","Reports","Report fields","Settings","Tools","History","Log"}, "Copy missing files","Robocopy preview","Export preview .cmd","All issues","Severity","MISSING IN TARGET","INCOMPLETE CHECK","Incomplete");

            db = new AppDb(data);
            db.SetSetting("language", "ru");
            Check(new AppDb(data).GetSetting("language") == "ru", "Russian preference persists on reopen");
            CheckLocale(data, "ru", new[] {"Мастер проверки","Отчеты","Поля отчета","Настройки","Инструменты","История","Лог"}, "Копировать отсутствующие","Пробный Robocopy","Экспорт .cmd (пробный)","Все проблемы","Критичность","ОТСУТСТВУЕТ В КОПИИ","НЕПОЛНАЯ ПРОВЕРКА","Неполная");

            Check(!Directory.Exists(source) && !Directory.Exists(target) && !Directory.Exists(reports), "UI initialization and synthetic rendering create no scan/copy/report paths");
            Console.WriteLine($"UI smoke PASS: {_passed} native Windows checks; no copy or scan performed.");
        }
        finally
        {
            // Only this test's uniquely generated temporary fixtures.
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    private static IEnumerable<Control> Descendants(Control root)
    {
        foreach (Control child in root.Controls)
        {
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }

    private static T Field<T>(ClassicMainForm form, string name)
    {
        return (T)(typeof(ClassicMainForm).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(form)
            ?? throw new Exception("Test field not found: " + name));
    }

    private static void Check(bool condition, string description)
    {
        if (!condition) throw new Exception("FAIL: " + description);
        _passed++;
        Console.WriteLine("PASS: " + description);
    }

    private static void CheckLocale(string data, string language, string[] tabsExpected, string copy, string preview, string export,
        string allIssues, string severity, string missing, string incomplete, string incompleteMetric)
    {
        using var form = new ClassicMainForm(new AppDb(data));
        form.Size = new System.Drawing.Size(1280, 720);
        form.CreateControl();
        form.PerformLayout();
        var controls = Descendants(form).ToArray();
        var tabs = Field<TabControl>(form, "_tabs");
        Check(Localization.Language == language && tabs.TabPages.Cast<TabPage>().Select(x => x.Text).SequenceEqual(tabsExpected), language + ": actual native tab labels");
        var buttons = controls.OfType<Button>().Select(x => x.Text).ToArray();
        Check(buttons.Contains(copy) && buttons.Contains(preview) && buttons.Contains(export), language + ": explicit copy/preview/export labels");
        Check(!buttons.Any(x => new[]{"Mirror","Overwrite","Зеркал","Перезапис"}.Any(k => x.Contains(k, StringComparison.OrdinalIgnoreCase))), language + ": no mirror/overwrite action exposed");
        var languageSelect = Field<ComboBox>(form, "_languageBox");
        Check(languageSelect.Items.Count == 2 && languageSelect.SelectedIndex == (language == "en" ? 1 : 0), language + ": restored selector value");
        Check(Field<ComboBox>(form, "_modeBox").SelectedIndex == 2 && Field<CheckBox>(form, "_hashBox").Checked, language + ": persisted deep check mode");
        var reportFields = Field<CheckedListBox>(form, "_reportFieldsList");
        Check(reportFields.Items.Count >= 15 && reportFields.Items.Cast<ReportField>().Any(x => x.Key == "Severity" && x.Title == severity), language + ": actual report fields localized and canonical keys retained");
        Check(Field<ComboBox>(form, "_problemFilter").Items[0]?.ToString() == allIssues, language + ": issue filter default localized");
        Check(Field<Button>(form, "_stopButton").Enabled == false, language + ": cancellation disabled while idle");

        var synthetic = new CompareResult
        {
            Summary = new CompareSummary { Incomplete = true, MissingInTarget = 1, SourceFiles = 2, TargetFiles = 1, ReadinessScore = 0 },
            Rows =
            {
                new CompareRow { Problem = "ОТСУТСТВУЕТ В КОПИИ", Severity = Severity.Critical, RelativePath = "sample-a.txt", Side = "Копия", Details = "Файл есть в источнике, но отсутствует в копии." },
                new CompareRow { Problem = "НЕПОЛНАЯ ПРОВЕРКА", Severity = Severity.Warning, RelativePath = "sample-b.txt", Side = "Оба", Details = "Индекс неполный или создан с другой областью проверки." }
            }
        };
        typeof(ClassicMainForm).GetField("_lastResult",BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(form,synthetic);
        Field<List<CompareRow>>(form, "_allRows").AddRange(synthetic.Rows);
        typeof(ClassicMainForm).GetMethod("ApplyResultToUi",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(form,null);
        var grid = Field<DataGridView>(form, "_grid");
        Check(grid.Columns[0].HeaderText == severity, language + ": issue grid headers localized");
        Check(grid.Rows.Count == 2 && grid.Rows.Cast<DataGridViewRow>().Any(x => x.Cells[1].Value?.ToString() == missing) &&
              grid.Rows.Cast<DataGridViewRow>().Any(x => x.Cells[1].Value?.ToString() == incomplete), language + ": displayed problem codes localized");
        Check(Field<Label>(form, "_readyValue").Text == incompleteMetric, language + ": incomplete readiness is prominent");
        Check(synthetic.Rows[0].Problem == "ОТСУТСТВУЕТ В КОПИИ" && synthetic.Rows[0].RelativePath == "sample-a.txt", language + ": underlying codes and paths unchanged");
        var filter = Field<ComboBox>(form, "_problemFilter");
        filter.SelectedIndex = filter.Items.Cast<object>().Select((x,i) => (Text:x.ToString(),Index:i)).Single(x => x.Text == missing).Index;
        Check(grid.Rows.Count == 1 && grid.Rows[0].Cells[5].Value?.ToString() == "sample-a.txt", language + ": localized filter retains canonical selection");
        filter.SelectedIndex = 0;
        Check(grid.Rows.Count == 2, language + ": all filter resets correctly");
        for (var i = 0; i < tabs.TabPages.Count; i++)
        {
            tabs.SelectedIndex = i;
            tabs.TabPages[i].PerformLayout();
        }
        Check(form.ClientSize.Width > 1000 && tabs.Width > 0 && tabs.Height > 0, language + ": native layout initializes at 1280x720");
    }
}
