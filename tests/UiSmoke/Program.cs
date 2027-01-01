using System.Globalization;
using System.Drawing;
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
        // Native handles and layout at this process/monitor's real DPI, even
        // on a non-interactive CI desktop. Do not change global display settings.
        form.ShowInTaskbar = false;
        form.Opacity = 0;
        form.StartPosition = FormStartPosition.Manual;
        form.Location = Screen.PrimaryScreen?.WorkingArea.Location ?? Point.Empty;
        form.Show();
        Application.DoEvents();
        ResizeAndLayout(form, 1440, 900);
        Console.WriteLine($"DPI: {language} actual DeviceDpi={form.DeviceDpi}, client={form.ClientSize.Width}x{form.ClientSize.Height}, working area={Screen.FromControl(form).WorkingArea.Width}x{Screen.FromControl(form).WorkingArea.Height}");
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
        VerifyWizardGeometry(form, language, "1440x900 request", expanded: true);
        ResizeAndLayout(form, 1280, 720);
        VerifyWizardGeometry(form, language, "1280x720 request", expanded: true);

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
        VerifyWizardGeometry(form, language, "1280x720 results", expanded: false);
        ResizeAndLayout(form, 1440, 900);
        VerifyWizardGeometry(form, language, "1440x900 results", expanded: false);
        var toggle = Field<Button>(form, "_settingsToggle");
        toggle.PerformClick();
        Application.DoEvents();
        Check(Field<Control>(form, "_settingsPanel").Visible, language + ": pinned settings toggle re-expands paths after comparison");
        toggle.PerformClick();
        Application.DoEvents();
        Check(!Field<Control>(form, "_settingsPanel").Visible, language + ": pinned settings toggle collapses again");
        Check(grid.ScrollBars == ScrollBars.Both && grid.AutoSizeColumnsMode == DataGridViewAutoSizeColumnsMode.None &&
            grid.Columns["Path"].DisplayIndex == 2 && grid.Columns["Problem"].Width >= TextWidth(grid, grid.Columns["Problem"].HeaderText, grid.ColumnHeadersDefaultCellStyle.Font ?? grid.Font),
            language + ": result grid exposes wide columns and horizontal scrolling");
        var details = Field<RichTextBox>(form, "_rowDetailsBox");
        Check(details.ReadOnly && details.Text.Contains("sample-a.txt", StringComparison.Ordinal) &&
            (details.Text.Contains("File exists", StringComparison.Ordinal) || details.Text.Contains("Файл есть", StringComparison.Ordinal)),
            language + ": complete selected path and detail remain readable/copyable");
        Reach(details);
        Check(VisibleFraction(details).Width >= details.ClientSize.Width - 3 && VisibleFraction(details).Height >= Math.Min(details.ClientSize.Height, details.Font.Height * 3),
            language + ": details pane is reachable by scrolling");

        // Native preview controls, built from synthetic text only. No Robocopy process or confirmation is invoked.
        VerifyPreviewGeometry(form, language);

        for (var i = 0; i < tabs.TabPages.Count; i++)
        {
            tabs.SelectedIndex = i;
            tabs.TabPages[i].PerformLayout();
            Application.DoEvents();
            var activeButtons = Descendants(tabs.TabPages[i]).OfType<Button>().Where(b => b.Visible).ToArray();
            foreach (var button in activeButtons) { Reach(button); RequireFits(button, language + ": " + tabs.TabPages[i].Text); }
        }
        Check(form.ClientSize.Width > 0 && tabs.Width > 0 && tabs.Height > 0, language + ": all seven tabs lay out and visible buttons fit at actual DPI");
    }

    private static void ResizeAndLayout(ClassicMainForm form, int width, int height)
    {
        form.Size = new Size(width, height);
        typeof(ClassicMainForm).GetMethod("ConstrainWindowToScreen", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(form, null);
        form.PerformLayout();
        foreach (var control in Descendants(form).Where(c => c.Visible)) control.PerformLayout();
        Application.DoEvents();
    }

    private static void Reach(Control target)
    {
        // Use the genuine scrolling container; do not resize, hide, or move children to make assertions pass.
        for (Control? parent = target.Parent; parent != null; parent = parent.Parent)
            if (parent is ScrollableControl sc && sc.AutoScroll)
                sc.ScrollControlIntoView(target);
        Application.DoEvents();
    }

    private static Rectangle VisibleFraction(Control control)
    {
        if (!control.Visible || control.ClientSize.Width <= 0 || control.ClientSize.Height <= 0)
            return Rectangle.Empty;
        var rectangle = control.RectangleToScreen(control.ClientRectangle);
        for (Control? ancestor = control.Parent; ancestor != null; ancestor = ancestor.Parent)
            rectangle = Rectangle.Intersect(rectangle, ancestor.RectangleToScreen(ancestor.ClientRectangle));
        return rectangle;
    }

    private static int TextWidth(Control c, string text, Font font)
    {
        using var graphics = c.CreateGraphics();
        return TextRenderer.MeasureText(graphics, text, font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width;
    }

    private static void RequireFits(Control control, string context)
    {
        var visible = VisibleFraction(control);
        var preferred = control.GetPreferredSize(Size.Empty);
        var clipped = visible.Width < control.ClientSize.Width - 3 || visible.Height < control.ClientSize.Height - 3;
        var textFit = control is TextBoxBase || control is ComboBox || control is NumericUpDown
            ? control.Height + 3 >= preferred.Height
            : control.Size.Width + 3 >= preferred.Width && control.Size.Height + 3 >= preferred.Height;
        if (clipped || !textFit || control.ClientSize.Width <= 0 || control.ClientSize.Height <= 0)
            throw new Exception($"FAIL geometry: {context} {control.GetType().Name} '{(control is TextBoxBase ? control.AccessibleName : control.Text)}' actual={control.Size} preferred={preferred} visible={visible.Size} DPI={control.DeviceDpi}");
    }

    private static void VerifyWizardGeometry(ClassicMainForm form, string lang, string context, bool expanded)
    {
        var tabs = Field<TabControl>(form, "_tabs");
        tabs.SelectedIndex = 0;
        Application.DoEvents();
        // Buttons must fit completely in the pinned action row without scrolling.
        var stop = Field<Button>(form, "_stopButton");
        var actionButtons = stop.Parent!.Controls.OfType<Button>().ToArray();
        foreach (var button in actionButtons) RequireFits(button, lang + ": " + context + " pinned action");
        Check(actionButtons.Length == 7, lang + ": " + context + " all seven action buttons fully visible and text fits");

        var languageSelect = Field<ComboBox>(form, "_languageBox");
        foreach (Control control in languageSelect.Parent!.Controls)
            RequireFits(control, lang + ": " + context + " header");
        Check(true, lang + ": " + context + " language and header controls fit");

        foreach (var label in new[] { Field<Label>(form, "_statusLabel"), Field<Label>(form, "_lastCompareLabel"), Field<Label>(form, "_fileCountLabel") })
            RequireFits(label, lang + ": " + context + " footer");
        var progress = Field<ProgressBar>(form, "_progress");
        var progressVisible = VisibleFraction(progress);
        Check(progressVisible.Width >= progress.ClientSize.Width - 3 && progressVisible.Height >= progress.ClientSize.Height - 3,
            lang + ": " + context + " footer labels and progress fully visible");

        if (expanded)
        {
            var settings = Field<Control>(form, "_settingsPanel");
            Check(settings.Visible, lang + ": " + context + " source settings initially expanded");
            foreach (var control in Descendants(settings).Where(c => c.Visible && c is Button or CheckBox or TextBox or ComboBox or NumericUpDown or Label))
            {
                Reach(control);
                RequireFits(control, lang + ": " + context + " path/options");
            }
            Check(true, lang + ": " + context + " source/target/report browse, options and labels reachable and fit");
        }
        else Check(!Field<Control>(form, "_settingsPanel").Visible, lang + ": " + context + " comparison collapses settings to reveal results");
        foreach (var name in new[] {"_readyValue","_problemValue","_missingValue","_hashValue","_sizeValue","_accessValue"})
        {
            var label = Field<Label>(form, name);
            Reach(label);
            RequireFits(label, lang + ": " + context + " metric");
        }
        Check(true, lang + ": " + context + " all metric values reachable and text fully fits");
        var filter = Field<ComboBox>(form, "_problemFilter");
        Reach(filter);
        RequireFits(filter, lang + ": " + context + " issue filter");
        var search = Field<TextBox>(form, "_tableSearch");
        Reach(search);
        RequireFits(search, lang + ": " + context + " table search");
        Check(true, lang + ": " + context + " results controls reachable via scrolling");
    }

    private static void VerifyPreviewGeometry(ClassicMainForm owner, string lang)
    {
        using var preview = (Form)typeof(ClassicMainForm).GetMethod("BuildCopyPreviewDialog", BindingFlags.NonPublic | BindingFlags.Instance)!
            .Invoke(owner, new object[] { "synthetic-source", "synthetic-target", "synthetic-log", "Synthetic read-only preview", true })!;
        preview.Opacity = 0;
        preview.ShowInTaskbar = false;
        preview.Show(owner);
        Application.DoEvents();
        var buttons = Descendants(preview).OfType<Button>().ToArray();
        var confirm = buttons.Single(x => x.DialogResult == DialogResult.Yes);
        var cancel = buttons.Single(x => x.DialogResult == DialogResult.Cancel);
        var review = Descendants(preview).OfType<CheckBox>().Single();
        Check(!confirm.Enabled && ReferenceEquals(preview.AcceptButton, cancel) && ReferenceEquals(preview.CancelButton, cancel),
            lang + ": actual preview defaults to cancel and confirmation starts disabled");
        foreach (var control in buttons.Cast<Control>().Append(review))
            RequireFits(control, lang + ": preview at actual DPI");
        Check(true, lang + ": preview log/cancel/confirm/review controls fully visible and text fits");
        review.Checked = true;
        Check(confirm.Enabled, lang + ": review checkbox gates confirmation without executing a copy");
        review.Checked = false;
        Check(!confirm.Enabled, lang + ": removing review disables confirmation");
        preview.Close();
    }

}
