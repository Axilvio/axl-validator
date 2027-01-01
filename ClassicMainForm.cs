using System.Diagnostics;

namespace axl_validator;

public sealed class ClassicMainForm : Form
{
    private readonly AppDb _db;
    private readonly TabControl _tabs = new();

    private readonly TextBox _sourceBox = new();
    private readonly TextBox _targetBox = new();
    private readonly TextBox _reportBox = new();
    private readonly ComboBox _modeBox = new();

    private readonly CheckBox _hashBox = new();
    private readonly CheckBox _dateBox = new();
    private readonly CheckBox _aclBox = new();
    private readonly CheckBox _lockedBox = new();
    private readonly CheckBox _duplicatesBox = new();
    private readonly CheckBox _movedBox = new();
    private readonly CheckBox _compatBox = new();
    private readonly CheckBox _longPathsBox = new();
    private readonly CheckBox _attributesBox = new();

    private readonly NumericUpDown _dateToleranceBox = new();
    private readonly NumericUpDown _longPathLimitBox = new();

    private readonly Label _readyValue = new();
    private readonly Label _problemValue = new();
    private readonly Label _missingValue = new();
    private readonly Label _hashValue = new();
    private readonly Label _sizeValue = new();
    private readonly Label _accessValue = new();

    private readonly TreeView _problemTree = new();
    private readonly DataGridView _grid = new();
    private readonly ComboBox _problemFilter = new();
    private readonly ComboBox _severityFilter = new();
    private readonly TextBox _tableSearch = new();
    private readonly RichTextBox _recommendationsBox = new();
    private readonly RichTextBox _rowDetailsBox = new();
    private Panel? _masterScroll;
    private Control? _settingsPanel;
    private Button? _settingsToggle;

    private readonly CheckedListBox _reportFieldsList = new();
    private readonly TextBox _exclusionsBox = new();
    private readonly TextBox _includeOnlyBox = new();
    private readonly TextBox _importantExtBox = new();
    private readonly RichTextBox _logBox = new();
    private readonly ListBox _historyBox = new();

    private readonly Label _statusLabel = new();
    private readonly Label _lastCompareLabel = new();
    private readonly Label _fileCountLabel = new();
    private readonly ProgressBar _progress = new();
    private Button? _stopButton;
    private readonly ComboBox _languageBox = new();
    private readonly List<Control> _disabledDuringOperation = new();
    private bool _operationRunning;
    private sealed record DisplayOption(string Key, string Label)
    {
        public override string ToString() => Label;
    }

    private CancellationTokenSource? _cts;
    private CompareResult? _lastResult;
    private ReportPaths? _lastReports;
    private readonly List<CompareRow> _allRows = new();

    private readonly Font _font = new("Segoe UI", 9F);
    private readonly Font _fontSmall = new("Segoe UI", 8.5F);
    private readonly Font _fontSemi = new("Segoe UI Semibold", 9F);
    private readonly Font _fontTitle = new("Segoe UI Semibold", 14F);
    private readonly Font _fontMetric = new("Segoe UI Semibold", 16F);

    private readonly Color _accent = Color.FromArgb(37, 99, 235);
    private readonly Color _green = Color.FromArgb(22, 163, 74);
    private readonly Color _red = Color.FromArgb(220, 38, 38);
    private readonly Color _orange = Color.FromArgb(234, 88, 12);
    private readonly Color _bg = Color.FromArgb(248, 250, 252);

    public ClassicMainForm(AppDb? db = null)
    {
        _db = db ?? new AppDb();
        Localization.SetLanguage(_db.GetSetting("language", ""));
        Text = "AXL Validator";
        SuspendLayout();
        // All design sizes below are 96-DPI logical units. Windows scales the
        // controls normally; preferred-size rows measure their actual fonts.
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(1280, 780);
        MinimumSize = new Size(540, 300);
        StartPosition = FormStartPosition.CenterScreen;
        Font = _font;
        BackColor = _bg;

        BuildUi();
        LoadSettings();
        LoadReportFields();
        RefreshHistory();
        ResetResultView();
        ResumeLayout(true);
        Shown += (_, _) => ConstrainWindowToScreen();
        DpiChanged += (_, _) => BeginInvoke(new Action(() => { ConstrainWindowToScreen(); SizeGridForDpi(); }));
        FormClosing += (_, e) =>
        {
            if (!_operationRunning) return;
            e.Cancel = true;
            MessageBox.Show(this, Localization.Text("Сначала остановите операцию и дождитесь её завершения.", "Stop the operation and wait for it to finish before closing."), Localization.Text("Подтверждение"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        };
    }

    private void BuildUi()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 3,
            ColumnCount = 1,
            Padding = new Padding(6),
            BackColor = _bg
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(root);

        root.Controls.Add(BuildHeader(), 0, 0);
        _tabs.Dock = DockStyle.Fill;
        _tabs.Font = _fontSemi;
        _tabs.Multiline = true;
        root.Controls.Add(_tabs, 0, 1);
        root.Controls.Add(BuildStatusBar(), 0, 2);

        BuildMasterTab();
        BuildReportsTab();
        BuildReportFieldsTab();
        BuildSettingsTab();
        BuildToolsTab();
        BuildHistoryTab();
        BuildLogTab();
    }

    private void ConstrainWindowToScreen()
    {
        var working = Screen.FromControl(this).WorkingArea;
        // Never set an unachievable scaled minimum on a small/high-DPI screen.
        MinimumSize = new Size(Math.Min(UiLayout.Px(this, 540), working.Width),
                               Math.Min(UiLayout.Px(this, 300), working.Height));
        if (WindowState != FormWindowState.Normal) return;
        var width = Math.Min(Width, working.Width);
        var height = Math.Min(Height, working.Height);
        Bounds = new Rectangle(
            Math.Clamp(Left, working.Left, Math.Max(working.Left, working.Right - width)),
            Math.Clamp(Top, working.Top, Math.Max(working.Top, working.Bottom - height)),
            width, height);
    }

    private Control BuildHeader()
    {
        var panel = UiLayout.WrapRow();
        panel.BackColor = _bg;
        var title = new Label
        {
            Text = "AXL Validator",
            AutoSize = true,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = _fontTitle,
            Margin = new Padding(4, 5, 14, 4)
        };
        panel.Controls.Add(title);
        var help = MainButton(Localization.Text("Справка"), () => MessageBox.Show(this,
            Localization.Text("1. Укажите источник и копию.\n2. Нажмите «Преддиагностика» или «Сравнить».\n3. Проверьте дерево и таблицу проблем.\n4. Сформируйте отчеты или .cmd для исправления."),
            "AXL Validator", MessageBoxButtons.OK, MessageBoxIcon.Information), 75);
        var openReports = MainButton(Localization.Text("Папка отчетов"), () => Open(GetReportFolder()), 110);
        _languageBox.Width = 105;
        _languageBox.Margin = new Padding(4, 3, 5, 3);
        _languageBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _languageBox.Items.AddRange(new object[] { new DisplayOption("ru", "Русский"), new DisplayOption("en", "English") });
        _languageBox.SelectedIndex = Localization.English ? 1 : 0;
        _languageBox.AccessibleName = Localization.Text("Язык интерфейса", "Interface language");
        _languageBox.SelectedIndexChanged += (_, _) =>
        {
            if (_languageBox.SelectedItem is not DisplayOption selected || selected.Key == Localization.Language) return;
            if (MessageBox.Show(this,
                Localization.Text("Сохранить настройки и перезапустить приложение с выбранным языком? Результаты текущей проверки останутся в сохранённых отчётах.", "Save settings and restart the app in the selected language? Current results remain in saved reports."),
                Localization.Text("Язык интерфейса", "Interface language"), MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            {
                _languageBox.SelectedIndex = Localization.English ? 1 : 0;
                return;
            }
            SaveSettings();
            _db.SetSetting("language", selected.Key);
            Application.Restart();
        };


        panel.Controls.Add(_languageBox);
        panel.Controls.Add(openReports);
        panel.Controls.Add(help);
        return panel;
    }

    private Control BuildStatusBar()
    {
        var flow = UiLayout.WrapRow();
        flow.BackColor = Color.White;
        flow.Padding = new Padding(4, 1, 4, 1);
        _statusLabel.Text = Localization.Text("● Готово");
        _statusLabel.ForeColor = _green;
        _lastCompareLabel.Text = Localization.Text("Последняя проверка: —");
        _fileCountLabel.Text = Localization.Text("Файлов: 0");
        foreach (var label in new[] { _statusLabel, _lastCompareLabel, _fileCountLabel })
        {
            label.AutoSize = true;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.Margin = new Padding(4, 4, 14, 3);
            flow.Controls.Add(label);
        }
        _progress.Size = new Size(112, 16);
        _progress.Margin = new Padding(5, 5, 5, 3);
        flow.Controls.Add(_progress);
        return flow;
    }

    private void BuildMasterTab()
    {
        var tab = new TabPage(Localization.Text("Мастер проверки"));
        _tabs.TabPages.Add(tab);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, Padding = new Padding(4) };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        tab.Controls.Add(root);
        // The operation controls remain visible while scrolling the wizard.
        root.Controls.Add(BuildActionRow(), 0, 0);
        _masterScroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, TabStop = true, AccessibleName = Localization.Text("Параметры и результаты", "Settings and results") };
        root.Controls.Add(_masterScroll, 0, 1);
        var stack = UiLayout.Stack(3);
        _masterScroll.Controls.Add(stack);
        _settingsPanel = BuildMainSettingsRow();
        stack.Controls.Add(_settingsPanel, 0, 0);
        stack.Controls.Add(BuildMetricsRow(), 0, 1);
        stack.Controls.Add(BuildResultSplit(), 0, 2);
    }

    private void SetSettingsExpanded(bool expanded)
    {
        if (_settingsPanel == null) return;
        _settingsPanel.Visible = expanded;
        if (_settingsToggle != null)
            _settingsToggle.Text = expanded ? Localization.Text("Скрыть параметры", "Hide settings") : Localization.Text("Показать параметры", "Show settings");
        if (_masterScroll != null)
        {
            _masterScroll.AutoScrollPosition = Point.Empty;
            _masterScroll.PerformLayout();
        }
    }

    private Control BuildMainSettingsRow()
    {
        var grid = UiLayout.Stack(3);
        var paths = BuildPathsGroup();
        var checks = BuildChecksGroup();
        var parameters = BuildParamsGroup();
        var current = 0;
        var reflowing = false;
        void Reflow()
        {
            if (reflowing || grid.Width <= 0) return;
            // Width thresholds are logical, so 175% at 1440 physical pixels stays
            // in the scrollable single-column layout while roomy 100% windows use
            // a more compact side-by-side arrangement.
            var columns = grid.Width >= UiLayout.Px(grid, 1400) ? 3 :
                          grid.Width >= UiLayout.Px(grid, 1000) ? 2 : 1;
            if (columns == current) return;
            current = columns;
            reflowing = true;
            grid.SuspendLayout();
            try
            {
                grid.Controls.Clear();
                grid.SetColumnSpan(parameters, 1);
                grid.ColumnStyles.Clear();
                grid.RowStyles.Clear();
                grid.ColumnCount = columns;
                grid.RowCount = 4 - columns;
                for (var i = 0; i < grid.RowCount; i++) grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                if (columns == 1)
                {
                    grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                    grid.Controls.Add(paths, 0, 0);
                    grid.Controls.Add(checks, 0, 1);
                    grid.Controls.Add(parameters, 0, 2);
                }
                else if (columns == 2)
                {
                    grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 57));
                    grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 43));
                    grid.Controls.Add(paths, 0, 0);
                    grid.Controls.Add(checks, 1, 0);
                    grid.Controls.Add(parameters, 0, 1);
                    grid.SetColumnSpan(parameters, 2);
                }
                else
                {
                    grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
                    grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));
                    grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22));
                    grid.Controls.Add(paths, 0, 0);
                    grid.Controls.Add(checks, 1, 0);
                    grid.Controls.Add(parameters, 2, 0);
                }
            }
            finally
            {
                grid.ResumeLayout(true);
                reflowing = false;
            }
        }
        grid.SizeChanged += (_, _) => Reflow();
        grid.HandleCreated += (_, _) => Reflow();
        Reflow();
        return grid;
    }

    private Control BuildPathsGroup()
    {
        var group = AutoGroup(Localization.Text("Пути и режим"));
        var grid = UiLayout.Stack(4);
        grid.ColumnCount = 3;
        grid.ColumnStyles.Clear();
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        group.Controls.Add(grid);
        AddPathRow(grid, 0, Localization.Text("Источник"), _sourceBox, @"\\OLD-NAS\Share");
        AddPathRow(grid, 1, Localization.Text("Копия"), _targetBox, @"\\NEW-NAS\Share");
        AddPathRow(grid, 2, Localization.Text("Отчеты"), _reportBox, @"C:\Reports");
        grid.Controls.Add(TextLabel(Localization.Text("Режим")), 0, 3);
        _modeBox.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _modeBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _modeBox.AccessibleName = Localization.Text("Режим");
        _modeBox.Items.AddRange(new object[] { Localization.Text("Стандарт"), Localization.Text("Только структура"), Localization.Text("Глубокий SHA-256") });
        _modeBox.SelectedIndex = 0;
        _modeBox.SelectedIndexChanged += (_, _) => ApplyModePreset();
        grid.Controls.Add(_modeBox, 1, 3);
        grid.SetColumnSpan(_modeBox, 2);
        return group;
    }

    private Control BuildChecksGroup()
    {
        var group = AutoGroup(Localization.Text("Опции проверки"));
        var flow = UiLayout.WrapRow();
        group.Controls.Add(flow);
        AddCheck(flow, _hashBox, "SHA-256");
        AddCheck(flow, _dateBox, Localization.Text("Дата"));
        AddCheck(flow, _aclBox, Localization.Text("ACL/права"));
        AddCheck(flow, _lockedBox, Localization.Text("Занятые"));
        AddCheck(flow, _duplicatesBox, Localization.Text("Дубли"));
        AddCheck(flow, _movedBox, Localization.Text("Перемещ."));
        AddCheck(flow, _compatBox, Localization.Text("Имена"));
        AddCheck(flow, _longPathsBox, Localization.Text("Длинные пути", "Long paths"));
        AddCheck(flow, _attributesBox, Localization.Text("Атрибуты"));
        return group;
    }

    private Control BuildParamsGroup()
    {
        var group = AutoGroup(Localization.Text("Параметры"));
        var flow = UiLayout.WrapRow();
        group.Controls.Add(flow);
        var timeLabel = Localization.Text("Допуск даты, с", "Date tolerance, s");
        var lengthLabel = Localization.Text("Длина пути", "Path limit");
        _dateToleranceBox.Minimum = 0;
        _dateToleranceBox.Maximum = 3600;
        _dateToleranceBox.Value = 2;
        _dateToleranceBox.Width = 86;
        _dateToleranceBox.AccessibleName = timeLabel;
        _longPathLimitBox.Minimum = 120;
        _longPathLimitBox.Maximum = 32000;
        _longPathLimitBox.Value = 240;
        _longPathLimitBox.Width = 96;
        _longPathLimitBox.AccessibleName = lengthLabel;
        // Keep each label and its value together when the outer row wraps.
        flow.Controls.Add(UiLayout.LabelledPair(timeLabel, _dateToleranceBox));
        flow.Controls.Add(UiLayout.LabelledPair(lengthLabel, _longPathLimitBox));
        return group;
    }

    private Control BuildActionRow()
    {
        var group = AutoGroup(Localization.Text("Действия"));
        var panel = UiLayout.WrapRow();
        group.Controls.Add(panel);
        panel.Controls.Add(MainButton(Localization.Text("Преддиагностика"), async () => await StartCompareAsync(false), 145));
        panel.Controls.Add(PrimaryButton(Localization.Text("Сравнить"), async () => await StartCompareAsync(true), 120));
        panel.Controls.Add(MainButton(Localization.Text("Пробный Robocopy"), async () => await RunRobocopyAsync(RobocopyMode.DryRun), 175));
        panel.Controls.Add(GreenButton(Localization.Text("Копировать отсутствующие", "Copy missing files"), async () => await RunRobocopyAsync(RobocopyMode.CopyMissing), 195));
        panel.Controls.Add(MainButton(Localization.Text("Экспорт .cmd (пробный)", "Export preview .cmd"), ExportRepairScript, 175));
        _stopButton = MainButton(Localization.Text("Остановить"), () => _cts?.Cancel(), 105);
        _stopButton.Enabled = false;
        panel.Controls.Add(_stopButton);

        _settingsToggle = MainButton(Localization.Text("Скрыть параметры", "Hide settings"),
            () => SetSettingsExpanded(_settingsPanel?.Visible != true), 120);
        panel.Controls.Add(_settingsToggle);
        return group;
    }

    private Control BuildMetricsRow()
    {
        var flow = UiLayout.WrapRow();
        flow.Controls.Add(MetricBox(Localization.Text("Готовность"), _readyValue, "0%", _green));
        flow.Controls.Add(MetricBox(Localization.Text("Проблем"), _problemValue, "0", _red));
        flow.Controls.Add(MetricBox(Localization.Text("Отсутствует"), _missingValue, "0", _orange));
        flow.Controls.Add(MetricBox("SHA-256", _hashValue, "0", _red));
        flow.Controls.Add(MetricBox(Localization.Text("Размер"), _sizeValue, "0", _orange));
        flow.Controls.Add(MetricBox(Localization.Text("Доступ"), _accessValue, "0", _red));
        return flow;
    }

    private Control MetricBox(string title, Label valueLabel, string value, Color color)
    {
        var card = new TableLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, RowCount = 2,
            MinimumSize = new Size(105, 54), Padding = new Padding(7, 4, 7, 4), Margin = new Padding(3), BackColor = Color.White
        };
        card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        card.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        card.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var heading = new Label { Text = title, AutoSize = true, Anchor = AnchorStyles.Left, Font = _fontSemi };
        valueLabel.Text = value;
        valueLabel.AutoSize = true;
        valueLabel.Anchor = AnchorStyles.Left;
        valueLabel.Font = _fontMetric;
        valueLabel.ForeColor = color;
        valueLabel.Margin = new Padding(3, 0, 3, 1);
        card.Controls.Add(heading, 0, 0);
        card.Controls.Add(valueLabel, 0, 1);
        return card;
    }

    private Control BuildResultSplit()
    {
        var stack = UiLayout.Stack(3);
        stack.Controls.Add(BuildProblemGridGroup(), 0, 0);
        stack.Controls.Add(BuildRowDetailsGroup(), 0, 1);
        var secondary = UiLayout.Stack(2);
        secondary.Controls.Add(BuildProblemTreeGroup(), 0, 0);
        secondary.Controls.Add(BuildRecommendationsGroup(), 0, 1);
        stack.Controls.Add(secondary, 0, 2);
        return stack;
    }

    private Control BuildRowDetailsGroup()
    {
        var group = AutoGroup(Localization.Text("Детали выбранной строки", "Selected issue details"));
        _rowDetailsBox.Dock = DockStyle.Top;
        _rowDetailsBox.Height = 120;
        _rowDetailsBox.MinimumSize = new Size(0, 90);
        _rowDetailsBox.ReadOnly = true;
        _rowDetailsBox.Font = _font;
        _rowDetailsBox.AccessibleName = group.Text;
        _rowDetailsBox.Text = Localization.Text("Выберите строку, чтобы увидеть полный путь, детали и рекомендацию.", "Select a row to see its complete path, details and recommendation.");
        group.Controls.Add(_rowDetailsBox);
        return group;
    }

    private Control BuildProblemTreeGroup()
    {
        var group = AutoGroup(Localization.Text("Структура проблем"));
        var layout = UiLayout.Stack(2);
        var search = new TextBox { Dock = DockStyle.Fill, PlaceholderText = Localization.Text("Поиск...") };
        search.AccessibleName = Localization.Text("Поиск по дереву", "Search issue tree");
        search.TextChanged += (_, _) =>
        {
            var query = search.Text.Trim();
            foreach (TreeNode root in _problemTree.Nodes)
                foreach (TreeNode source in root.Nodes)
                    foreach (TreeNode node in source.Nodes)
                        node.BackColor = query.Length > 0 && node.Text.Contains(query, StringComparison.OrdinalIgnoreCase) ? Color.FromArgb(219, 234, 254) : Color.White;
        };
        _problemTree.Dock = DockStyle.Top;
        _problemTree.Height = 130;
        _problemTree.BorderStyle = BorderStyle.FixedSingle;
        layout.Controls.Add(search, 0, 0);
        layout.Controls.Add(_problemTree, 0, 1);
        group.Controls.Add(layout);
        return group;
    }

    private Control BuildProblemGridGroup()
    {
        var group = AutoGroup(Localization.Text("Список проблем"));
        var layout = UiLayout.Stack(2);
        var filters = UiLayout.WrapRow();
        _problemFilter.Width = 180;
        _problemFilter.DropDownStyle = ComboBoxStyle.DropDownList;
        _problemFilter.AccessibleName = Localization.Text("Тип проблемы");
        _problemFilter.SelectedIndexChanged += (_, _) => ApplyTableFilters();
        _severityFilter.Width = 138;
        _severityFilter.DropDownStyle = ComboBoxStyle.DropDownList;
        _severityFilter.AccessibleName = Localization.Text("Критичность");
        _severityFilter.SelectedIndexChanged += (_, _) => ApplyTableFilters();
        _tableSearch.Width = 160;
        _tableSearch.PlaceholderText = Localization.Text("Поиск в таблице...");
        _tableSearch.AccessibleName = _tableSearch.PlaceholderText;
        _tableSearch.TextChanged += (_, _) => ApplyTableFilters();
        filters.Controls.Add(_problemFilter);
        filters.Controls.Add(_severityFilter);
        filters.Controls.Add(_tableSearch);
        filters.Controls.Add(MainButton(Localization.Text("Экспорт"), () => GenerateReports(), 76));
        filters.Controls.Add(MainButton(Localization.Text("Полные детали", "Full details"), ShowSelectedIssue, 100));
        layout.Controls.Add(filters, 0, 0);
        SetupGrid();
        layout.Controls.Add(_grid, 0, 1);
        group.Controls.Add(layout);
        return group;
    }

    private Control BuildRecommendationsGroup()
    {
        var group = AutoGroup(Localization.Text("Рекомендации"));
        _recommendationsBox.Dock = DockStyle.Top;
        _recommendationsBox.Height = 120;
        _recommendationsBox.ReadOnly = true;
        _recommendationsBox.BorderStyle = BorderStyle.FixedSingle;
        _recommendationsBox.Font = _fontSmall;
        _recommendationsBox.Text = Localization.Text("• Сначала запустите преддиагностику.\n• Затем выполните стандартное сравнение.\n• Для финального аудита включите SHA-256.\n• Старое хранилище отключайте только после устранения критичных проблем.");
        group.Controls.Add(_recommendationsBox);
        return group;
    }

    private void BuildReportsTab()
    {
        var tab = new TabPage(Localization.Text("Отчеты"));
        _tabs.TabPages.Add(tab);
        var group = Group(Localization.Text("Управление отчетами"));
        group.Dock = DockStyle.Fill;
        tab.Controls.Add(group);
        var panel = UiLayout.WrapRow();
        group.Controls.Add(panel);
        panel.Controls.Add(MainButton(Localization.Text("Сформировать отчеты"), () => GenerateReports(), 180));
        panel.Controls.Add(MainButton(Localization.Text("Открыть HTML"), () => Open(_lastReports?.HtmlPath), 130));
        panel.Controls.Add(MainButton(Localization.Text("Отчет руководству"), () => Open(_lastReports?.ManagementHtmlPath), 180));
        panel.Controls.Add(MainButton(Localization.Text("Инвентаризация"), () => Open(_lastReports?.InventoryHtmlPath), 160));
        panel.Controls.Add(MainButton(Localization.Text("Папка отчетов"), () => Open(GetReportFolder()), 150));
    }

    private void BuildReportFieldsTab()
    {
        var tab = new TabPage(Localization.Text("Поля отчета"));
        _tabs.TabPages.Add(tab);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Padding = new Padding(8) };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tab.Controls.Add(root);
        var fieldsGroup = Group(Localization.Text("Выбор колонок"));
        _reportFieldsList.Dock = DockStyle.Fill;
        _reportFieldsList.CheckOnClick = true;
        _reportFieldsList.HorizontalScrollbar = true;
        _reportFieldsList.Font = new Font("Segoe UI", 10);
        fieldsGroup.Controls.Add(_reportFieldsList);
        root.Controls.Add(fieldsGroup, 0, 0);
        var hintGroup = Group(Localization.Text("Подсказка"));
        var hint = new RichTextBox { Dock = DockStyle.Fill, ReadOnly = true, BorderStyle = BorderStyle.FixedSingle, Text = Localization.Text("Короткий отчет:\n• критичность\n• тип проблемы\n• источник\n• копия\n• путь\n• детали\n• рекомендация\n\nТехнический аудит:\n• SHA-256\n• ACL\n• даты\n• типы объектов\n\nДля руководства обычно не нужны SHA-256 и ACL.") };
        hintGroup.Controls.Add(hint);
        root.Controls.Add(hintGroup, 1, 0);
        var actions = UiLayout.WrapRow();
        actions.Controls.Add(MainButton(Localization.Text("Выбрать все"), SelectAllReportFields, 130));
        actions.Controls.Add(MainButton(Localization.Text("Рекомендуемые"), SelectDefaultReportFields, 150));
        actions.Controls.Add(PrimaryButton(Localization.Text("Сохранить"), SaveReportSettings, 120));
        root.Controls.Add(actions, 0, 1);
        root.SetColumnSpan(actions, 2);
    }

    private void BuildSettingsTab()
    {
        var tab = new TabPage(Localization.Text("Настройки"));
        _tabs.TabPages.Add(tab);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(6) };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        tab.Controls.Add(root);
        var actions = UiLayout.WrapRow();
        actions.Controls.Add(PrimaryButton(Localization.Text("Сохранить настройки"), SaveSettingsWithMessage, 180));
        actions.Controls.Add(MainButton(Localization.Text("Сбросить исключения"), () => _exclusionsBox.Text = string.Join(Environment.NewLine, Defaults.Exclusions()), 180));
        root.Controls.Add(actions, 0, 0);
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        root.Controls.Add(scroll, 0, 1);
        var stack = UiLayout.Stack(3);
        scroll.Controls.Add(stack);
        SetupMulti(_exclusionsBox);
        SetupMulti(_includeOnlyBox);
        SetupMulti(_importantExtBox);
        stack.Controls.Add(WrapTextBox(Localization.Text("Исключения"), _exclusionsBox), 0, 0);
        stack.Controls.Add(WrapTextBox(Localization.Text("Проверять только папки"), _includeOnlyBox), 0, 1);
        stack.Controls.Add(WrapTextBox(Localization.Text("Важные расширения"), _importantExtBox), 0, 2);
    }

    private Control WrapTextBox(string title, TextBox box)
    {
        var group = AutoGroup(title);
        box.Dock = DockStyle.Top;
        box.Height = 115;
        box.AccessibleName = title;
        group.Controls.Add(box);
        return group;
    }

    private void BuildToolsTab()
    {
        var tab = new TabPage(Localization.Text("Инструменты"));
        _tabs.TabPages.Add(tab);
        var group = Group(Localization.Text("Инструменты администратора"));
        group.Dock = DockStyle.Fill;
        tab.Controls.Add(group);
        var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(8), WrapContents = true, AutoScroll = true };
        group.Controls.Add(panel);
        panel.Controls.Add(MainButton(Localization.Text("Проверить Long Paths"), CheckLongPaths, 190));
        panel.Controls.Add(MainButton(Localization.Text("Включить Long Paths"), EnableLongPaths, 190));
        panel.Controls.Add(MainButton(Localization.Text("Индекс источника"), async () => await CreateIndexAsync(_sourceBox.Text, "source", EndpointRole.Source), 190));
        panel.Controls.Add(MainButton(Localization.Text("Индекс копии"), async () => await CreateIndexAsync(_targetBox.Text, "target", EndpointRole.Target), 180));
        panel.Controls.Add(MainButton(Localization.Text("Сравнить индексы"), CompareIndexes, 180));
        panel.Controls.Add(MainButton(Localization.Text("Планировщик"), ExportScheduler, 150));
        panel.Controls.Add(MainButton(Localization.Text("Диагностический пакет"), CreateDiagPackage, 210));
    }

    private void BuildHistoryTab()
    {
        var tab = new TabPage(Localization.Text("История"));
        _tabs.TabPages.Add(tab);
        var group = Group(Localization.Text("История проверок"));
        group.Dock = DockStyle.Fill;
        tab.Controls.Add(group);
        _historyBox.Dock = DockStyle.Fill;
        _historyBox.HorizontalScrollbar = true;
        _historyBox.Font = new Font("Consolas", 10);
        group.Controls.Add(_historyBox);
    }

    private void BuildLogTab()
    {
        var tab = new TabPage(Localization.Text("Лог"));
        _tabs.TabPages.Add(tab);
        var group = Group(Localization.Text("Лог приложения"));
        group.Dock = DockStyle.Fill;
        tab.Controls.Add(group);
        _logBox.Dock = DockStyle.Fill;
        _logBox.ReadOnly = true;
        _logBox.Font = new Font("Consolas", 9);
        group.Controls.Add(_logBox);
    }

    private async Task StartCompareAsync(bool fullCompare)
    {
        var source = _sourceBox.Text.Trim();
        var target = _targetBox.Text.Trim();
        if (!Directory.Exists(source) || !Directory.Exists(target))
        {
            MessageBox.Show(this, Localization.Text("Источник или копия недоступны. Проверь UNC-пути и права доступа."), Localization.Text("Ошибка"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        source = PathSafety.ValidateAbsoluteDirectory(source);
        target = PathSafety.ValidateAbsoluteDirectory(target);
        if (PathSafety.IsWithin(source, target) || PathSafety.IsWithin(target, source))
        {
            MessageBox.Show(this, Localization.Text("Источник и копия должны быть отдельными непересекающимися папками.", "Source and target must be separate, non-overlapping directories."), Localization.Text("Ошибка"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        SaveSettings();
        var options = GetOptions();
        if (!fullCompare)
        {
            options.CheckHash = false;
            options.CheckAcl = false;
        }
        SetRunning(true);
        var started = DateTime.Now;
        _cts = new CancellationTokenSource();
        try
        {
            var progress = new Progress<ProgressInfo>(p =>
            {
                if (!string.IsNullOrWhiteSpace(p.Status)) _statusLabel.Text = "● " + Localization.Display(p.Status);
                if (!string.IsNullOrWhiteSpace(p.LogLine)) Log(Localization.Display(p.LogLine));
            });
            var reportFolder = GetReportFolder();
            var sessionId = Guid.NewGuid().ToString("N");
            var token = _cts.Token;
            var result = await Task.Run(() =>
            {
                var src = FolderScanner.Scan(new Endpoint { Name = "Источник 1", Path = source, Role = EndpointRole.Source }, options, progress, token, Path.Combine(reportFolder, $"source_{sessionId}.session.json"), resume: false);
                var tgt = FolderScanner.Scan(new Endpoint { Name = "Копия 1", Path = target, Role = EndpointRole.Target }, options, progress, token, Path.Combine(reportFolder, $"target_{sessionId}.session.json"), resume: false);
                return FolderComparer.CompareOneToOne(src, tgt, options, fullCompare ? "Миграция 1 к 1" : "Преддиагностика");
            });
            _lastResult = result;
            _allRows.Clear();
            _allRows.AddRange(result.Rows);
            ApplyResultToUi();
            GenerateReports(silent: true);
            _db.AddHistory(new HistoryEntry
            {
                DateLocal = DateTime.Now,
                Scenario = result.ScenarioName,
                Source = source,
                Target = target,
                Problems = result.Summary.TotalProblems,
                Readiness = result.Summary.ReadinessScore,
                ReportFolder = reportFolder,
                HtmlReport = _lastReports?.HtmlPath ?? "",
                ManagementReport = _lastReports?.ManagementHtmlPath ?? ""
            });
            RefreshHistory();
            _lastCompareLabel.Text = Localization.Text("Последняя проверка: ") + DateTime.Now.ToString("g", Localization.Culture);
            _statusLabel.Text = result.Summary.Incomplete ? Localization.Text("● Проверка неполная", "● Check incomplete") : Localization.Text("● Проверка завершена");
            _progress.Style = ProgressBarStyle.Continuous;
            _progress.Value = 100;
        }
        catch (OperationCanceledException)
        {
            _statusLabel.Text = Localization.Text("● Остановлено");
            Log(Localization.Text("Остановлено пользователем."));
        }
        catch (Exception ex)
        {
            _statusLabel.Text = Localization.Text("● Ошибка");
            Log(Localization.Text("ОШИБКА: ") + ex);
            MessageBox.Show(this, Localization.Display(ex.Message), Localization.Text("Ошибка"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _cts?.Dispose();
            _cts = null;
            SetRunning(false);
            Log(Localization.Text("Время выполнения: ") + (DateTime.Now - started).ToString(@"hh\:mm\:ss"));
        }
    }

    private void ApplyResultToUi()
    {
        if (_lastResult == null) return;
        var s = _lastResult.Summary;
        _readyValue.Text = s.Incomplete ? Localization.Text("Неполная", "Incomplete") : s.ReadinessScore.ToString("0.##", Localization.Culture) + "%";
        _readyValue.ForeColor = s.Incomplete ? _orange : _green;
        _problemValue.Text = s.TotalProblems.ToString("n0");
        _missingValue.Text = s.MissingInTarget.ToString("n0");
        _hashValue.Text = s.HashMismatch.ToString("n0");
        _sizeValue.Text = s.SizeMismatch.ToString("n0");
        _accessValue.Text = _lastResult.Rows.Count(r => r.Problem.Contains("ДОСТУП", StringComparison.OrdinalIgnoreCase)).ToString("n0");
        _fileCountLabel.Text = Localization.Text("Файлов: ") + (s.SourceFiles + s.TargetFiles).ToString("n0", Localization.Culture);
        _recommendationsBox.Text = string.Join(Environment.NewLine, _lastResult.Recommendations.Take(8).Select(x => "• " + Localization.Display(x)));
        if (s.Incomplete)
            _recommendationsBox.Text = Localization.Text("⚠ Проверка неполная: не считайте копию подтверждённой.", "⚠ Check incomplete: do not treat the copy as verified.") + Environment.NewLine + _recommendationsBox.Text;
        if (string.IsNullOrWhiteSpace(_recommendationsBox.Text)) _recommendationsBox.Text = Localization.Text("• Расхождений не найдено.");
        RefreshFilters();
        ApplyTableFilters();
        FillTreeFromResult();
        SetSettingsExpanded(false);
    }

    private void ResetResultView()
    {
        _readyValue.Text = "0%";
        _problemValue.Text = "0";
        _missingValue.Text = "0";
        _hashValue.Text = "0";
        _sizeValue.Text = "0";
        _accessValue.Text = "0";
        _problemTree.Nodes.Clear();
        var root = _problemTree.Nodes.Add(Localization.Text("Все проблемы    0"));
        root.Nodes.Add(Localization.Text("Источник    0"));
        root.Nodes.Add(Localization.Text("Копия    0"));
        root.Expand();
        RefreshFilters();
        ApplyTableFilters();
    }

    private void RefreshFilters()
    {
        FillCombo(_problemFilter, _allRows.Select(x => x.Problem), Localization.Text("Все проблемы"));
        FillCombo(_severityFilter, _allRows.Select(x => x.Severity.ToString()), Localization.Text("Все уровни"), x => Localization.Text(x switch { "Critical" => "Критично", "Important" => "Важно", "Warning" => "Предупреждение", "Info" => "Информация", _ => x }));
    }

    private void ApplyTableFilters()
    {
        IEnumerable<CompareRow> rows = _allRows;
        var problem = (_problemFilter.SelectedItem as DisplayOption)?.Key;
        if (!string.IsNullOrWhiteSpace(problem)) rows = rows.Where(x => x.Problem == problem);
        var severity = (_severityFilter.SelectedItem as DisplayOption)?.Key;
        if (!string.IsNullOrWhiteSpace(severity)) rows = rows.Where(x => x.Severity.ToString() == severity);
        var q = _tableSearch.Text.Trim();
        if (!string.IsNullOrWhiteSpace(q))
        {
            rows = rows.Where(x => x.RelativePath.Contains(q, StringComparison.OrdinalIgnoreCase) || x.Problem.Contains(q, StringComparison.OrdinalIgnoreCase) || x.SourceName.Contains(q, StringComparison.OrdinalIgnoreCase) || x.TargetName.Contains(q, StringComparison.OrdinalIgnoreCase) || x.Details.Contains(q, StringComparison.OrdinalIgnoreCase) || Localization.Display(x.Problem).Contains(q, StringComparison.OrdinalIgnoreCase) || Localization.Display(x.Details).Contains(q, StringComparison.OrdinalIgnoreCase));
        }
        FillGrid(rows.ToList());
    }

    private void FillGrid(List<CompareRow> rows)
    {
        _grid.Rows.Clear();
        foreach (var r in rows)
        {
            var rowIndex = _grid.Rows.Add(Localization.Text(r.Severity switch { Severity.Critical => "Критично", Severity.Important => "Важно", Severity.Warning => "Предупреждение", _ => "Информация" }), Localization.Display(r.Problem), Localization.Display(r.SourceName), Localization.Display(r.TargetName), Localization.Display(r.Side), r.RelativePath, Localization.Display(r.Details));
            _grid.Rows[rowIndex].Tag = r;
        }
        if (_grid.Rows.Count > 0) _grid.CurrentCell = _grid.Rows[0].Cells[0];
        UpdateSelectedIssue();
    }

    private void FillTreeFromResult()
    {
        _problemTree.BeginUpdate();
        _problemTree.Nodes.Clear();
        var root = _problemTree.Nodes.Add(Localization.Text("Все проблемы") + $"    {_allRows.Count:n0}");
        foreach (var sourceGroup in _allRows.GroupBy(x => string.IsNullOrWhiteSpace(x.SourceName) ? Localization.Text("(без источника)") : x.SourceName))
        {
            var sourceNode = root.Nodes.Add($"{Localization.Display(sourceGroup.Key)}    {sourceGroup.Count():n0}");
            foreach (var problemGroup in sourceGroup.GroupBy(x => x.Problem).OrderByDescending(x => x.Count()))
                sourceNode.Nodes.Add($"{Localization.Display(problemGroup.Key)}    {problemGroup.Count():n0}");
        }
        root.Expand();
        _problemTree.EndUpdate();
    }

    private void SetupGrid()
    {
        _grid.Dock = DockStyle.Top;
        _grid.Height = 220;
        _grid.MinimumSize = new Size(0, 150);
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.ReadOnly = true;
        _grid.RowHeadersVisible = false;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        _grid.ScrollBars = ScrollBars.Both;
        _grid.ShowCellToolTips = true;
        _grid.MultiSelect = false;
        _grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
        _grid.ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText;
        _grid.AccessibleName = Localization.Text("Список проблем");
        _grid.BackgroundColor = Color.White;
        _grid.BorderStyle = BorderStyle.FixedSingle;
        _grid.EnableHeadersVisualStyles = false;
        _grid.GridColor = Color.Gainsboro;
        _grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(15, 23, 42);
        _grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
        _grid.ColumnHeadersDefaultCellStyle.Font = _fontSemi;
        _grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
        _grid.DefaultCellStyle.SelectionForeColor = Color.Black;
        _grid.Columns.Clear();
        _grid.Columns.Add("Severity", Localization.Text("Критичность"));
        _grid.Columns.Add("Problem", Localization.Text("Тип проблемы"));
        _grid.Columns.Add("Source", Localization.Text("Источник"));
        _grid.Columns.Add("Target", Localization.Text("Копия"));
        _grid.Columns.Add("Side", Localization.Text("Сторона"));
        _grid.Columns.Add("Path", Localization.Text("Путь"));
        _grid.Columns.Add("Details", Localization.Text("Детали"));
        // Preserve canonical column indices, but show path ahead of secondary metadata.
        _grid.Columns["Path"].DisplayIndex = 2;
        _grid.Columns["Details"].DisplayIndex = 3;
        _grid.SelectionChanged += (_, _) => UpdateSelectedIssue();
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) ShowSelectedIssue(); };
        _grid.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter && _grid.CurrentRow != null)
            {
                e.SuppressKeyPress = true;
                ShowSelectedIssue();
            }
        };
        _grid.HandleCreated += (_, _) => SizeGridForDpi();
        SizeGridForDpi();
    }

    private void SizeGridForDpi()
    {
        if (_grid.Columns.Count != 7) return;
        var logicalWidths = new[] { 95, 220, 105, 105, 90, 260, 340 };
        for (var i = 0; i < _grid.Columns.Count; i++)
        {
            var col = _grid.Columns[i];
            var minimum = TextRenderer.MeasureText(col.HeaderText, _fontSemi).Width + UiLayout.Px(_grid, 14);
            col.MinimumWidth = Math.Max(32, minimum);
            col.Width = Math.Max(minimum, UiLayout.Px(_grid, logicalWidths[i]));
        }
        _grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        _grid.ColumnHeadersHeight = Math.Max(_fontSemi.Height + UiLayout.Px(_grid, 12), UiLayout.Px(_grid, 28));
        _grid.RowTemplate.Height = Math.Max(_font.Height + UiLayout.Px(_grid, 10), UiLayout.Px(_grid, 25));
        foreach (DataGridViewRow row in _grid.Rows) row.Height = _grid.RowTemplate.Height;
    }

    private string SelectedIssueText()
    {
        if (_grid.CurrentRow?.Tag is not CompareRow issue)
            return Localization.Text("Выберите строку, чтобы увидеть полный путь, детали и рекомендацию.", "Select a row to see its complete path, details and recommendation.");
        var nl = Environment.NewLine;
        return Localization.Text("Тип проблемы") + ": " + Localization.Display(issue.Problem) + nl +
               Localization.Text("Путь") + ": " + issue.RelativePath + nl +
               Localization.Text("Похожий путь", "Matching path") + ": " + issue.MatchingPath + nl +
               Localization.Text("Источник") + ": " + Localization.Display(issue.SourceName) + nl +
               Localization.Text("Копия") + ": " + Localization.Display(issue.TargetName) + nl +
               Localization.Text("Сторона") + ": " + Localization.Display(issue.Side) + nl + nl +
               Localization.Text("Детали") + ": " + Localization.Display(issue.Details) + nl + nl +
               Localization.Text("Рекомендация", "Recommendation") + ": " + Localization.Display(issue.Recommendation);
    }

    private void UpdateSelectedIssue() => _rowDetailsBox.Text = SelectedIssueText();

    private void ShowSelectedIssue()
    {
        using var form = new Form
        {
            Text = Localization.Text("Детали выбранной строки", "Selected issue details"),
            Font = _font, StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false,
            AutoScaleMode = AutoScaleMode.Dpi, AutoScaleDimensions = new SizeF(96F, 96F),
            Size = new Size(760, 500)
        };
        var body = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, Padding = new Padding(8) };
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.Controls.Add(new RichTextBox { Dock = DockStyle.Fill, ReadOnly = true, Font = _font, Text = SelectedIssueText() }, 0, 0);
        var buttons = UiLayout.WrapRow();
        var close = MainButton(Localization.Text("Закрыть", "Close"), () => form.Close(), 86);
        close.DialogResult = DialogResult.Cancel;
        form.CancelButton = close;
        body.Controls.Add(buttons, 0, 1);
        buttons.Controls.Add(close);
        form.Controls.Add(body);
        form.Shown += (_, _) => UiLayout.ClampDialog(form);
        form.ShowDialog(this);
    }

    private async Task RunRobocopyAsync(RobocopyMode mode)
    {
        if (_operationRunning || mode is not (RobocopyMode.DryRun or RobocopyMode.CopyMissing)) return;
        var source = _sourceBox.Text.Trim();
        var target = _targetBox.Text.Trim();
        if (!Directory.Exists(source) || !Directory.Exists(target))
        {
            MessageBox.Show(this, Localization.Text("Источник или копия недоступны."), Localization.Text("Ошибка"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        SetRunning(true);
        _cts = new CancellationTokenSource();
        try
        {
            // The identical source and target are captured once. The preview always precedes a real copy.
            var folder = GetReportFolder();
            var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            var previewLog = Path.Combine(folder, $"robocopy_preview_{stamp}.log");
            _statusLabel.Text = Localization.Text("● Пробный запуск Robocopy", "● Robocopy preview");
            var preview = await RobocopyTools.RunRobocopyAsync(source, target, previewLog, RobocopyMode.DryRun, false, _cts.Token);
            Log(preview);
            _cts.Token.ThrowIfCancellationRequested();
            if (mode == RobocopyMode.DryRun)
            {
                _statusLabel.Text = Localization.Text("● Пробный запуск завершён", "● Preview completed");
                ShowCopyPreview(source, target, previewLog, preview, confirmCopy: false);
                return;
            }

            // Default Cancel. Copy mode intentionally excludes existing files, overwrites, deletes, and ACL changes.
            if (!ShowCopyPreview(source, target, previewLog, preview, confirmCopy: true))
            {
                _statusLabel.Text = Localization.Text("● Копирование отменено", "● Copy cancelled");
                return;
            }
            _cts.Token.ThrowIfCancellationRequested();
            var copyLog = Path.Combine(folder, $"robocopy_copy_{stamp}.log");
            _statusLabel.Text = Localization.Text("● Копируются отсутствующие файлы", "● Copying missing files");
            var output = await RobocopyTools.RunRobocopyAsync(source, target, copyLog, RobocopyMode.CopyMissing, false, _cts.Token);
            Log(output);
            _statusLabel.Text = Localization.Text("● Копирование завершено", "● Copy completed");
            MessageBox.Show(this, Localization.Text("Копирование завершено. Повторите сравнение. Лог:\n", "Copy completed. Run validation again. Log:\n") + copyLog, "Robocopy", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (OperationCanceledException)
        {
            _statusLabel.Text = Localization.Text("● Остановлено");
            Log(Localization.Text("Остановлено пользователем."));
        }
        catch (Exception ex)
        {
            _statusLabel.Text = Localization.Text("● Ошибка");
            Log("ROBOCOPY ERROR: " + ex);
            MessageBox.Show(this, Localization.Display(ex.Message), Localization.Text("Robocopy ошибка"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _cts?.Dispose();
            _cts = null;
            SetRunning(false);
        }
    }

    private bool ShowCopyPreview(string source, string target, string logPath, string preview, bool confirmCopy)
    {
        using var form = BuildCopyPreviewDialog(source, target, logPath, preview, confirmCopy);
        return form.ShowDialog(this) == DialogResult.Yes;
    }

    private Form BuildCopyPreviewDialog(string source, string target, string logPath, string preview, bool confirmCopy)
    {
        var form = new Form
        {
            Text = Localization.Text("Пробный запуск: только отсутствующие файлы", "Preview: missing files only"),
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(850, 600),
            MinimumSize = new Size(420, 300),
            AutoScaleMode = AutoScaleMode.Dpi,
            AutoScaleDimensions = new SizeF(96F, 96F),
            Font = _font,
            ShowInTaskbar = false
        };
        var body = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, Padding = new Padding(12) };
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var heading = new TextBox
        {
            Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
            Text = Localization.Text("Пробный запуск не копирует и не удаляет объекты.", "Preview does not copy or delete items.") + Environment.NewLine +
                   Localization.Text("Источник") + ": " + source + Environment.NewLine +
                   Localization.Text("Копия") + ": " + target + Environment.NewLine +
                   Localization.Text("Режим записи создаёт только отсутствующие файлы/папки; существующие данные, ACL и удаление исключены. Проверьте объём, пути и резервную копию. Состав дерева может измениться после просмотра.", "Copy mode creates missing files/folders only; existing files, ACL changes and deletions are excluded. Review scope, paths and backups. The tree may change after preview.") + Environment.NewLine +
                   Localization.Text("Лог") + ": " + logPath
        };
        var details = new RichTextBox { Dock = DockStyle.Fill, ReadOnly = true, WordWrap = false, Font = new Font("Consolas", 9F), Text = preview };
        var actions = UiLayout.WrapRow();
        var cancel = new Button { Text = confirmCopy ? Localization.Text("Отмена", "Cancel") : Localization.Text("Закрыть", "Close"), DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(78, 32) };
        actions.Controls.Add(cancel);
        form.CancelButton = cancel;
        form.AcceptButton = cancel;
        if (confirmCopy)
        {
            var accept = new Button { Text = Localization.Text("Подтверждаю копирование", "Confirm copy missing files"), DialogResult = DialogResult.Yes, AutoSize = true, MinimumSize = new Size(110, 32), Enabled = false };
            var reviewed = new CheckBox { Text = Localization.Text("Проверил полный лог и пути", "Reviewed full log and paths"), AutoSize = true, Margin = new Padding(4, 12, 4, 4) };
            reviewed.CheckedChanged += (_, _) => accept.Enabled = reviewed.Checked;
            actions.Controls.Add(accept);
            actions.Controls.Add(reviewed);
        }
        var openLog = new Button { Text = Localization.Text("Открыть полный лог", "Open full log"), AutoSize = true, MinimumSize = new Size(100, 32) };
        openLog.Click += (_, _) => SafeUi(() => Open(logPath));
        actions.Controls.Add(openLog);
        body.Controls.Add(heading, 0, 0);
        body.Controls.Add(details, 0, 1);
        body.Controls.Add(actions, 0, 2);
        form.Controls.Add(body);
        form.Shown += (_, _) => { UiLayout.ClampDialog(form); cancel.Focus(); };
        return form;
    }

    private void ExportRepairScript()
    {
        var source = _sourceBox.Text.Trim();
        var target = _targetBox.Text.Trim();
        if (!Directory.Exists(source) || !Directory.Exists(target))
        {
            MessageBox.Show(this, Localization.Text("Источник или копия недоступны."), Localization.Text("Ошибка"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        using var dialog = new SaveFileDialog { Filter = Localization.Text("CMD файл (*.cmd)|*.cmd"), FileName = $"axl_validator_preview_{DateTime.Now:yyyyMMdd_HHmmss}.cmd" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        PathSafety.EnsureOutputOutsideRoots(dialog.FileName, source, target);
        RobocopyTools.ExportRepairScript(dialog.FileName, source, target, _allRows, RobocopyMode.DryRun, false);
        MessageBox.Show(this, Localization.Text("Сохранён .cmd только для просмотра отсутствующих файлов во всём исходном дереве, без копирования.", "Saved a preview-only .cmd for missing files in the full source tree. It does not copy files."), Localization.Text("Готово"), MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void GenerateReports(bool silent = false)
    {
        if (_lastResult == null)
        {
            if (!silent) MessageBox.Show(this, Localization.Text("Сначала выполните сравнение."), Localization.Text("Нет данных"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        _lastReports = Reports.WriteAll(GetReportFolder(), _lastResult, GetReportSettings());
        Log(Localization.Text("Отчеты созданы: ") + _lastReports.HtmlPath);
        if (!silent) MessageBox.Show(this, Localization.Text("Отчеты сформированы."), Localization.Text("Готово"), MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private ReportSettings GetReportSettings()
    {
        var settings = new ReportSettings { IncludedFieldKeys = new List<string>(), IncludeRecommendations = true, IncludeTechnicalDetails = true, IncludeManagementReport = true, IncludeInventoryReport = true };
        foreach (var item in _reportFieldsList.CheckedItems)
            if (item is ReportField field) settings.IncludedFieldKeys.Add(field.Key);
        if (settings.IncludedFieldKeys.Count == 0) settings.IncludedFieldKeys = ReportSettings.DefaultFieldKeys();
        return settings;
    }

    private void LoadReportFields()
    {
        _reportFieldsList.Items.Clear();
        var saved = _db.GetJsonSetting("reportSettings", new ReportSettings());
        var selected = saved.IncludedFieldKeys.Count == 0 ? ReportSettings.DefaultFieldKeys() : saved.IncludedFieldKeys;
        foreach (var field in ReportSettings.AllFields()) _reportFieldsList.Items.Add(new ReportField(field.Key, Localization.Display(field.Title), field.Getter), selected.Contains(field.Key, StringComparer.OrdinalIgnoreCase));
    }

    private void SelectAllReportFields()
    {
        for (var i = 0; i < _reportFieldsList.Items.Count; i++) _reportFieldsList.SetItemChecked(i, true);
    }

    private void SelectDefaultReportFields()
    {
        var defaults = ReportSettings.DefaultFieldKeys();
        for (var i = 0; i < _reportFieldsList.Items.Count; i++)
            if (_reportFieldsList.Items[i] is ReportField field) _reportFieldsList.SetItemChecked(i, defaults.Contains(field.Key, StringComparer.OrdinalIgnoreCase));
    }

    private void SaveReportSettings()
    {
        _db.SetJsonSetting("reportSettings", GetReportSettings());
        MessageBox.Show(this, Localization.Text("Набор полей отчета сохранен."), Localization.Text("Готово"), MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private async Task CreateIndexAsync(string path, string name, EndpointRole role)
    {
        if (!Directory.Exists(path))
        {
            MessageBox.Show(this, Localization.Text("Папка недоступна."), Localization.Text("Ошибка"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        using var dialog = new SaveFileDialog { Filter = Localization.Text("Индекс (*.smbcmpindex.json)|*.smbcmpindex.json|JSON (*.json)|*.json", "Index (*.smbcmpindex.json)|*.smbcmpindex.json|JSON (*.json)|*.json"), FileName = $"{name}_{DateTime.Now:yyyyMMdd_HHmmss}.smbcmpindex.json" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        PathSafety.EnsureOutputOutsideRoots(dialog.FileName, path, _sourceBox.Text.Trim(), _targetBox.Text.Trim());
        SetRunning(true);
        _cts = new CancellationTokenSource();
        try
        {
            var options = GetOptions();
            // Capture UI settings and synchronization context on the UI thread.
            var progress = new Progress<ProgressInfo>(p => _statusLabel.Text = "● " + Localization.Display(p.Status));
            var token = _cts.Token;
            var sessionPath = dialog.FileName + "." + Guid.NewGuid().ToString("N") + ".session.json";
            var index = await Task.Run(() => FolderScanner.Scan(new Endpoint { Name = name, Path = path, Role = role }, options, progress, token, sessionPath, resume: false));
            IndexStore.Save(dialog.FileName, index);
            MessageBox.Show(this, Localization.Text("Индекс сохранен."), Localization.Text("Готово"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        finally
        {
            _cts?.Dispose();
            _cts = null;
            SetRunning(false);
        }
    }

    private void CompareIndexes()
    {
        using var sourceDialog = new OpenFileDialog { Filter = Localization.Text("Индекс (*.smbcmpindex.json;*.json)|*.smbcmpindex.json;*.json", "Index (*.smbcmpindex.json;*.json)|*.smbcmpindex.json;*.json") };
        using var targetDialog = new OpenFileDialog { Filter = Localization.Text("Индекс (*.smbcmpindex.json;*.json)|*.smbcmpindex.json;*.json", "Index (*.smbcmpindex.json;*.json)|*.smbcmpindex.json;*.json") };
        if (sourceDialog.ShowDialog(this) != DialogResult.OK || targetDialog.ShowDialog(this) != DialogResult.OK) return;
        var src = IndexStore.Load(sourceDialog.FileName);
        var tgt = IndexStore.Load(targetDialog.FileName);
        _lastResult = FolderComparer.CompareOneToOne(src, tgt, GetOptions(), "Сравнение индексов");
        _allRows.Clear();
        _allRows.AddRange(_lastResult.Rows);
        ApplyResultToUi();
        _statusLabel.Text = _lastResult.Summary.Incomplete ? Localization.Text("● Проверка неполная", "● Check incomplete") : Localization.Text("● Проверка завершена");
        GenerateReports(silent: true);
        _tabs.SelectedIndex = 0;
    }

    private void ExportScheduler()
    {
        using var dialog = new SaveFileDialog { Filter = "PowerShell (*.ps1)|*.ps1", FileName = "create_axl_validator_task.ps1" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        PathSafety.EnsureOutputOutsideRoots(dialog.FileName, _sourceBox.Text.Trim(), _targetBox.Text.Trim());
        if (MessageBox.Show(this, Localization.Text("Будет создан только PowerShell-скрипт планировщика для сравнения. Проверьте его вручную перед запуском. Задача сейчас не регистрируется.", "Only a comparison scheduler PowerShell script will be exported. Review manually before use. No task is registered now."), Localization.Text("Подтверждение"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        SchedulerTools.ExportScheduledTaskScript(dialog.FileName, Application.ExecutablePath, _sourceBox.Text.Trim(), _targetBox.Text.Trim(), GetReportFolder(), "axl_validator Daily Check", "23:00");
        MessageBox.Show(this, Localization.Text("Скрипт планировщика создан."), Localization.Text("Готово"), MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void CreateDiagPackage()
    {
        var path = Reports.CreateDiagnosticPackage(GetReportFolder(), _lastResult, _lastReports, _logBox.Text, maskPaths: true);
        MessageBox.Show(this, Localization.Text("Диагностический пакет создан:\n") + path, Localization.Text("Готово"), MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void CheckLongPaths()
    {
        MessageBox.Show(this, "LongPathsEnabled: " + (LongPathUtil.IsLongPathsEnabled() ? Localization.Text("включено") : Localization.Text("выключено")), "Long Paths", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void EnableLongPaths()
    {
        if (MessageBox.Show(this, Localization.Text("Изменить реестр и включить LongPathsEnabled=1?\nМожет потребоваться перезагрузка."), Localization.Text("Подтверждение"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        var ok = LongPathUtil.TryEnableLongPaths(out var message);
        MessageBox.Show(this, Localization.Display(message), ok ? Localization.Text("Готово") : Localization.Text("Ошибка"));
    }

    private void SaveSettingsWithMessage()
    {
        SaveSettings();
        MessageBox.Show(this, Localization.Text("Настройки сохранены."), Localization.Text("Готово"), MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void SaveSettings()
    {
        _db.SetSetting("source", _sourceBox.Text.Trim());
        _db.SetSetting("target", _targetBox.Text.Trim());
        _db.SetSetting("report", _reportBox.Text.Trim());
        _db.SetJsonSetting("options", GetOptions());
        _db.SetJsonSetting("reportSettings", GetReportSettings());
    }

    private void LoadSettings()
    {
        _sourceBox.Text = _db.GetSetting("source", @"\\OLD-NAS\Share");
        _targetBox.Text = _db.GetSetting("target", @"\\NEW-NAS\Share");
        _reportBox.Text = _db.GetSetting("report", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "axl_validator_reports"));
        var options = _db.GetJsonSetting("options", Defaults.Options());
        _modeBox.SelectedIndex = options.Mode switch { CheckMode.StructureOnly => 1, CheckMode.Deep => 2, _ => 0 };
        _hashBox.Checked = options.CheckHash;
        _dateBox.Checked = options.CheckDate;
        _aclBox.Checked = options.CheckAcl;
        _lockedBox.Checked = options.CheckLockedFiles;
        _duplicatesBox.Checked = options.DetectDuplicates;
        _movedBox.Checked = options.DetectRenamedOrMoved;
        _compatBox.Checked = options.CheckFilenameCompatibility;
        _longPathsBox.Checked = options.UseLongPathPrefix;
        _attributesBox.Checked = options.CompareAttributes;
        _dateToleranceBox.Minimum = 0;
        _dateToleranceBox.Maximum = 3600;
        _longPathLimitBox.Minimum = 120;
        _longPathLimitBox.Maximum = 32000;
        _dateToleranceBox.Value = Math.Clamp(options.DateToleranceSeconds, 0, 3600);
        _longPathLimitBox.Value = Math.Clamp(options.LongPathWarningLimit, 120, 32000);
        _exclusionsBox.Text = string.Join(Environment.NewLine, options.Exclusions.Count > 0 ? options.Exclusions : Defaults.Exclusions());
        _includeOnlyBox.Text = string.Join(Environment.NewLine, options.IncludeOnlyRelativeRoots);
        _importantExtBox.Text = string.Join(Environment.NewLine, options.ImportantExtensions.Count > 0 ? options.ImportantExtensions : Defaults.ImportantExtensions());
    }

    private CompareOptions GetOptions()
    {
        var options = Defaults.Options();
        options.Mode = _modeBox.SelectedIndex switch { 1 => CheckMode.StructureOnly, 2 => CheckMode.Deep, _ => CheckMode.Standard };
        options.CheckSize = options.Mode != CheckMode.StructureOnly;
        options.CheckHash = _hashBox.Checked || options.Mode == CheckMode.Deep;
        options.CheckDate = _dateBox.Checked || options.Mode == CheckMode.Deep;
        options.CheckAcl = _aclBox.Checked;
        options.CheckLockedFiles = _lockedBox.Checked;
        options.DetectDuplicates = _duplicatesBox.Checked;
        options.DetectRenamedOrMoved = _movedBox.Checked;
        options.CheckFilenameCompatibility = _compatBox.Checked;
        options.UseLongPathPrefix = _longPathsBox.Checked;
        options.DetectLongPaths = true;
        options.CompareAttributes = _attributesBox.Checked;
        options.DateToleranceSeconds = (int)_dateToleranceBox.Value;
        options.LongPathWarningLimit = (int)_longPathLimitBox.Value;
        options.Exclusions = Lines(_exclusionsBox.Text);
        options.IncludeOnlyRelativeRoots = Lines(_includeOnlyBox.Text);
        options.ImportantExtensions = Lines(_importantExtBox.Text).Select(x => x.StartsWith(".") ? x : "." + x).ToList();
        return options;
    }

    private void ApplyModePreset()
    {
        if (_modeBox.SelectedIndex == 1)
        {
            _hashBox.Checked = false;
            _dateBox.Checked = false;
        }
        else if (_modeBox.SelectedIndex == 2)
        {
            _hashBox.Checked = true;
            _dateBox.Checked = true;
        }
    }

    private void RefreshHistory()
    {
        _historyBox.Items.Clear();
        foreach (var item in _db.GetHistory()) _historyBox.Items.Add($"{item.DateLocal.ToString("g", Localization.Culture)} | {Localization.Display(item.Scenario)} | {Localization.Text("готовность", "readiness")} {item.Readiness:0.##}% | {Localization.Text("проблем", "issues")} {item.Problems:n0}");
    }

    private void SetRunning(bool running)
    {
        _operationRunning = running;
        _progress.Style = running ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous;
        if (running)
        {
            _disabledDuringOperation.Clear();
            foreach (var control in Descendants(this))
            {
                if (control == _stopButton || !control.Enabled) continue;
                if (control is Button or TextBox or ComboBox or NumericUpDown or CheckBox or CheckedListBox)
                {
                    _disabledDuringOperation.Add(control);
                    control.Enabled = false;
                }
            }
            if (_stopButton != null) _stopButton.Enabled = true;
        }
        else
        {
            foreach (var control in _disabledDuringOperation) control.Enabled = true;
            _disabledDuringOperation.Clear();
            if (_stopButton != null) _stopButton.Enabled = false;
            _progress.Value = Math.Min(_progress.Value, 100);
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

    private void SafeUi(Action action)
    {
        try { action(); }
        catch (OperationCanceledException) { _statusLabel.Text = Localization.Text("● Остановлено"); }
        catch (Exception ex)
        {
            Log(ex.ToString());
            MessageBox.Show(this, Localization.Display(ex.Message), Localization.Text("Ошибка"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private GroupBox Group(string text) => new()
    {
        Text = text,
        Dock = DockStyle.Fill,
        Font = _fontSemi,
        Padding = new Padding(7, 7, 7, 7),
        Margin = new Padding(3)
    };

    private GroupBox AutoGroup(string text)
    {
        var group = Group(text);
        group.AutoSize = true;
        group.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        group.Dock = DockStyle.Top;
        return group;
    }

    private Label TextLabel(string text) => new() { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, TextAlign = ContentAlignment.MiddleLeft, Font = _fontSemi, Margin = new Padding(3, 6, 6, 4) };

    private void AddPathRow(TableLayoutPanel grid, int row, string label, TextBox box, string placeholder)
    {
        grid.Controls.Add(TextLabel(label), 0, row);
        SetupBox(box, placeholder);
        box.AccessibleName = label;
        grid.Controls.Add(box, 1, row);
        var browse = MainButton(Localization.Text("Обзор"), () => Browse(box), 72);
        browse.AccessibleName = label + ": " + Localization.Text("Обзор");
        browse.Anchor = AnchorStyles.Left;
        grid.Controls.Add(browse, 2, row);
    }

    private void AddCheck(FlowLayoutPanel flow, CheckBox box, string text)
    {
        box.Text = text;
        box.AutoSize = true;
        box.Font = _font;
        box.AutoEllipsis = false;
        box.Margin = new Padding(3, 4, 10, 4);
        flow.Controls.Add(box);
    }

    private void SetupBox(TextBox box, string placeholder)
    {
        box.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        box.PlaceholderText = placeholder;
        box.Font = _font;
        box.Margin = new Padding(2, 4, 4, 4);
    }

    private void SetupMulti(TextBox box)
    {
        box.Multiline = true;
        box.ScrollBars = ScrollBars.Both;
        box.Font = new Font("Consolas", 10);
        box.BorderStyle = BorderStyle.FixedSingle;
    }

    private Button MainButton(string text, Action action, int width)
    {
        var button = new Button { Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(Math.Min(width, 92), 30), Padding = new Padding(7, 3, 7, 3), Margin = new Padding(3), Font = _font };
        button.Click += (_, _) => SafeUi(action);
        return button;
    }

    private Button MainButton(string text, Func<Task> action, int width)
    {
        var button = new Button { Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(Math.Min(width, 92), 30), Padding = new Padding(7, 3, 7, 3), Margin = new Padding(3), Font = _font };
        button.Click += async (_, _) =>
        {
            try { await action(); }
            catch (OperationCanceledException) { _statusLabel.Text = Localization.Text("● Остановлено"); }
            catch (Exception ex) { SafeUi(() => throw ex); }
        };
        return button;
    }

    private Button PrimaryButton(string text, Action action, int width)
    {
        var button = MainButton(text, action, width);
        button.BackColor = _accent;
        button.ForeColor = Color.White;
        button.FlatStyle = FlatStyle.Flat;
        return button;
    }

    private Button PrimaryButton(string text, Func<Task> action, int width)
    {
        var button = MainButton(text, action, width);
        button.BackColor = _accent;
        button.ForeColor = Color.White;
        button.FlatStyle = FlatStyle.Flat;
        return button;
    }

    private Button GreenButton(string text, Func<Task> action, int width)
    {
        var button = MainButton(text, action, width);
        button.BackColor = _green;
        button.ForeColor = Color.White;
        button.FlatStyle = FlatStyle.Flat;
        return button;
    }

    private void FillCombo(ComboBox combo, IEnumerable<string> values, string allText, Func<string, string>? display = null)
    {
        combo.Items.Clear();
        combo.Items.Add(new DisplayOption("", allText));
        display ??= Localization.Display;
        foreach (var value in values.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().OrderBy(x => display(x)))
            combo.Items.Add(new DisplayOption(value, display(value)));
        combo.SelectedIndex = 0;
        var longest = combo.Items.Cast<object>().Select(item => TextRenderer.MeasureText(item.ToString() ?? "", combo.Font).Width).DefaultIfEmpty(combo.Width).Max();
        combo.DropDownWidth = Math.Max(combo.Width, Math.Min(Screen.FromControl(this).WorkingArea.Width - 20, longest + UiLayout.Px(combo, 28)));
    }

    private string GetReportFolder()
    {
        var folder = _reportBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(folder)) folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "axl_validator_reports");
        var roots = new List<string> { _sourceBox.Text.Trim(), _targetBox.Text.Trim() };
        if (_lastResult != null)
            roots.AddRange(_lastResult.SourceIndexes.Concat(_lastResult.TargetIndexes).Select(index => index.RootPath));
        PathSafety.EnsureOutputOutsideRoots(folder, roots.ToArray());
        Directory.CreateDirectory(folder);
        return folder;
    }

    private static List<string> Lines(string text)
    {
        return text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None).Select(x => x.Trim()).Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
    }

    private void Browse(TextBox target)
    {
        using var dialog = new FolderBrowserDialog { UseDescriptionForTitle = true, Description = Localization.Text("Выберите папку или вставьте UNC-путь вручную") };
        if (!string.IsNullOrWhiteSpace(target.Text) && Directory.Exists(target.Text)) dialog.SelectedPath = target.Text;
        if (dialog.ShowDialog(this) == DialogResult.OK) target.Text = dialog.SelectedPath;
    }

    private void Open(string? path)
    {
        if (!string.IsNullOrWhiteSpace(path) && (File.Exists(path) || Directory.Exists(path))) Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
    }

    private void Log(string text)
    {
        _logBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {text}{Environment.NewLine}");
        _logBox.ScrollToCaret();
    }
}
