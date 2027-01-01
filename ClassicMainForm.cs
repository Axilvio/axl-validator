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
        Width = 1366;
        Height = 860;
        MinimumSize = new Size(1080, 720);
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = _font;
        BackColor = _bg;

        BuildUi();
        LoadSettings();
        LoadReportFields();
        RefreshHistory();
        ResetResultView();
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
            Padding = new Padding(8),
            BackColor = _bg
        };

        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        Controls.Add(root);

        root.Controls.Add(BuildHeader(), 0, 0);

        _tabs.Dock = DockStyle.Fill;
        _tabs.Font = _fontSemi;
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

    private Control BuildHeader()
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = _bg };
        var title = new Label
        {
            Text = Localization.Text("axl_validator — проверка SMB-копии 1 к 1"),
            Dock = DockStyle.Left,
            Width = 350,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = _fontTitle
        };
        var subtitle = new Label
        {
            Text = Localization.Text("Отсутствующие файлы, различия, SHA-256, ACL, Robocopy и отчеты"),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Color.DimGray
        };
        var help = new Button { Text = Localization.Text("Справка"), Dock = DockStyle.Right, Width = 100 };
        help.Click += (_, _) => MessageBox.Show(this,
            Localization.Text("1. Укажите источник и копию.\n2. Нажмите «Преддиагностика» или «Сравнить».\n3. Проверьте дерево и таблицу проблем.\n4. Сформируйте отчеты или .cmd для исправления."),
            "axl_validator", MessageBoxButtons.OK, MessageBoxIcon.Information);
        var openReports = new Button { Text = Localization.Text("Папка отчетов"), Dock = DockStyle.Right, Width = 130 };
        openReports.Click += (_, _) => SafeUi(() => Open(GetReportFolder()));

        _languageBox.Dock = DockStyle.Right;
        _languageBox.Width = 105;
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

        panel.Controls.Add(subtitle);
        panel.Controls.Add(_languageBox);
        panel.Controls.Add(openReports);
        panel.Controls.Add(help);
        panel.Controls.Add(title);
        return panel;
    }

    private Control BuildStatusBar()
    {
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, BackColor = Color.White, Padding = new Padding(6, 3, 6, 3) };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 15));

        _statusLabel.Text = Localization.Text("● Готово");
        _statusLabel.ForeColor = _green;
        _statusLabel.Dock = DockStyle.Fill;
        _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
        _lastCompareLabel.Text = Localization.Text("Последняя проверка: —");
        _lastCompareLabel.Dock = DockStyle.Fill;
        _lastCompareLabel.TextAlign = ContentAlignment.MiddleLeft;
        _fileCountLabel.Text = Localization.Text("Файлов: 0");
        _fileCountLabel.Dock = DockStyle.Fill;
        _fileCountLabel.TextAlign = ContentAlignment.MiddleLeft;
        _progress.Dock = DockStyle.Fill;

        grid.Controls.Add(_statusLabel, 0, 0);
        grid.Controls.Add(_lastCompareLabel, 1, 0);
        grid.Controls.Add(_fileCountLabel, 2, 0);
        grid.Controls.Add(_progress, 3, 0);
        return grid;
    }

    private void BuildMasterTab()
    {
        var tab = new TabPage(Localization.Text("Мастер проверки"));
        _tabs.TabPages.Add(tab);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 4, ColumnCount = 1, Padding = new Padding(8) };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 220));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 78));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 104));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        tab.Controls.Add(root);
        root.Controls.Add(BuildMainSettingsRow(), 0, 0);
        root.Controls.Add(BuildActionRow(), 0, 1);
        root.Controls.Add(BuildMetricsRow(), 0, 2);
        root.Controls.Add(BuildResultSplit(), 0, 3);
    }

    private Control BuildMainSettingsRow()
    {
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3 };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 17));
        grid.Controls.Add(BuildPathsGroup(), 0, 0);
        grid.Controls.Add(BuildChecksGroup(), 1, 0);
        grid.Controls.Add(BuildParamsGroup(), 2, 0);
        return grid;
    }

    private Control BuildPathsGroup()
    {
        var group = Group(Localization.Text("Пути и режим"));
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 4, Padding = new Padding(2) };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80));
        for (var i = 0; i < 4; i++) grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 37));
        group.Controls.Add(grid);
        AddPathRow(grid, 0, Localization.Text("Источник"), _sourceBox, @"\\OLD-NAS\Share");
        AddPathRow(grid, 1, Localization.Text("Копия"), _targetBox, @"\\NEW-NAS\Share");
        AddPathRow(grid, 2, Localization.Text("Отчеты"), _reportBox, @"C:\Reports");
        grid.Controls.Add(TextLabel(Localization.Text("Режим")), 0, 3);
        _modeBox.Dock = DockStyle.Fill;
        _modeBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _modeBox.Items.AddRange(new object[] { Localization.Text("Стандарт"), Localization.Text("Только структура"), Localization.Text("Глубокий SHA-256") });
        _modeBox.SelectedIndex = 0;
        _modeBox.SelectedIndexChanged += (_, _) => ApplyModePreset();
        grid.Controls.Add(_modeBox, 1, 3);
        grid.SetColumnSpan(_modeBox, 2);
        return group;
    }

    private Control BuildChecksGroup()
    {
        var group = Group(Localization.Text("Опции проверки"));
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 3, Padding = new Padding(2) };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
        for (var i = 0; i < 3; i++) grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        group.Controls.Add(grid);
        AddCheck(grid, _hashBox, "SHA-256", 0, 0);
        AddCheck(grid, _dateBox, Localization.Text("Дата"), 0, 1);
        AddCheck(grid, _aclBox, Localization.Text("ACL/права"), 0, 2);
        AddCheck(grid, _lockedBox, Localization.Text("Занятые"), 1, 0);
        AddCheck(grid, _duplicatesBox, Localization.Text("Дубли"), 1, 1);
        AddCheck(grid, _movedBox, Localization.Text("Перемещ."), 1, 2);
        AddCheck(grid, _compatBox, Localization.Text("Имена"), 2, 0);
        AddCheck(grid, _longPathsBox, Localization.Text("Длинные пути", "Long paths"), 2, 1);
        AddCheck(grid, _attributesBox, Localization.Text("Атрибуты"), 2, 2);
        return group;
    }

    private Control BuildParamsGroup()
    {
        var group = Group(Localization.Text("Параметры"));
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, Padding = new Padding(2) };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
        for (var i = 0; i < 3; i++) grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        group.Controls.Add(grid);
        grid.Controls.Add(TextLabel(Localization.Text("Допуск даты, с", "Date tolerance, s")), 0, 0);
        _dateToleranceBox.Minimum = 0;
        _dateToleranceBox.Maximum = 3600;
        _dateToleranceBox.Value = 2;
        _dateToleranceBox.Dock = DockStyle.Fill;
        grid.Controls.Add(_dateToleranceBox, 1, 0);
        grid.Controls.Add(TextLabel(Localization.Text("Длина пути", "Path limit")), 0, 1);
        _longPathLimitBox.Minimum = 120;
        _longPathLimitBox.Maximum = 32000;
        _longPathLimitBox.Value = 240;
        _longPathLimitBox.Dock = DockStyle.Fill;
        grid.Controls.Add(_longPathLimitBox, 1, 1);
        return group;
    }

    private Control BuildActionRow()
    {
        var group = Group(Localization.Text("Действия"));

        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(8, 6, 8, 6),
            AutoScroll = true
        };

        group.Controls.Add(panel);

        panel.Controls.Add(MainButton(Localization.Text("Преддиагностика"), async () => await StartCompareAsync(false), 145));
        panel.Controls.Add(PrimaryButton(Localization.Text("Сравнить"), async () => await StartCompareAsync(true), 120));
        panel.Controls.Add(MainButton(Localization.Text("Пробный Robocopy"), async () => await RunRobocopyAsync(RobocopyMode.DryRun), 175));
        panel.Controls.Add(GreenButton(Localization.Text("Копировать отсутствующие", "Copy missing files"), async () => await RunRobocopyAsync(RobocopyMode.CopyMissing), 195));
        panel.Controls.Add(MainButton(Localization.Text("Экспорт .cmd (пробный)", "Export preview .cmd"), ExportRepairScript, 175));
        _stopButton = MainButton(Localization.Text("Остановить"), () => _cts?.Cancel(), 105);
        _stopButton.Enabled = false;
        panel.Controls.Add(_stopButton);

        return group;
    }

    private Control BuildMetricsRow()
    {
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 6 };
        for (var i = 0; i < 6; i++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 16.66f));
        grid.Controls.Add(MetricBox(Localization.Text("Готовность"), _readyValue, "0%", _green), 0, 0);
        grid.Controls.Add(MetricBox(Localization.Text("Проблем"), _problemValue, "0", _red), 1, 0);
        grid.Controls.Add(MetricBox(Localization.Text("Отсутствует"), _missingValue, "0", _orange), 2, 0);
        grid.Controls.Add(MetricBox("SHA-256", _hashValue, "0", _red), 3, 0);
        grid.Controls.Add(MetricBox(Localization.Text("Размер"), _sizeValue, "0", _orange), 4, 0);
        grid.Controls.Add(MetricBox(Localization.Text("Доступ"), _accessValue, "0", _red), 5, 0);
        return grid;
    }

    private Control MetricBox(string title, Label valueLabel, string value, Color color)
    {
        var group = Group(title);

        valueLabel.Text = value;
        valueLabel.Dock = DockStyle.Fill;
        valueLabel.TextAlign = ContentAlignment.MiddleCenter;
        valueLabel.Font = _fontMetric;
        valueLabel.ForeColor = color;
        valueLabel.Margin = new Padding(0);

        group.Controls.Add(valueLabel);
        return group;
    }

    private Control BuildResultSplit()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Padding = new Padding(0)
        };

        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22));

        layout.Controls.Add(BuildProblemTreeGroup(), 0, 0);
        layout.Controls.Add(BuildProblemGridGroup(), 1, 0);
        layout.Controls.Add(BuildRecommendationsGroup(), 2, 0);

        return layout;
    }

    private Control BuildProblemTreeGroup()
    {
        var group = Group(Localization.Text("Структура проблем"));
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, Padding = new Padding(8) };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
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
        _problemTree.Dock = DockStyle.Fill;
        _problemTree.BorderStyle = BorderStyle.FixedSingle;
        layout.Controls.Add(search, 0, 0);
        layout.Controls.Add(_problemTree, 0, 1);
        group.Controls.Add(layout);
        return group;
    }

    private Control BuildProblemGridGroup()
    {
        var group = Group(Localization.Text("Список проблем"));
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, Padding = new Padding(8) };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var filters = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4 };
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 31));
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 28));
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 16));
        _problemFilter.Dock = DockStyle.Fill;
        _problemFilter.DropDownStyle = ComboBoxStyle.DropDownList;
        _problemFilter.SelectedIndexChanged += (_, _) => ApplyTableFilters();
        _severityFilter.Dock = DockStyle.Fill;
        _severityFilter.DropDownStyle = ComboBoxStyle.DropDownList;
        _severityFilter.SelectedIndexChanged += (_, _) => ApplyTableFilters();
        _tableSearch.Dock = DockStyle.Fill;
        _tableSearch.PlaceholderText = Localization.Text("Поиск в таблице...");
        _tableSearch.TextChanged += (_, _) => ApplyTableFilters();
        var export = new Button { Text = Localization.Text("Экспорт"), Dock = DockStyle.Fill };
        export.Click += (_, _) => SafeUi(() => GenerateReports());
        filters.Controls.Add(_problemFilter, 0, 0);
        filters.Controls.Add(_severityFilter, 1, 0);
        filters.Controls.Add(_tableSearch, 2, 0);
        filters.Controls.Add(export, 3, 0);
        layout.Controls.Add(filters, 0, 0);
        SetupGrid();
        layout.Controls.Add(_grid, 0, 1);
        group.Controls.Add(layout);
        return group;
    }

    private Control BuildRecommendationsGroup()
    {
        var group = Group(Localization.Text("Рекомендации"));
        _recommendationsBox.Dock = DockStyle.Fill;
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
        var panel = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 70, Padding = new Padding(12), FlowDirection = FlowDirection.LeftToRight };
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
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        tab.Controls.Add(root);
        var fieldsGroup = Group(Localization.Text("Выбор колонок"));
        _reportFieldsList.Dock = DockStyle.Fill;
        _reportFieldsList.CheckOnClick = true;
        _reportFieldsList.Font = new Font("Segoe UI", 10);
        fieldsGroup.Controls.Add(_reportFieldsList);
        root.Controls.Add(fieldsGroup, 0, 0);
        var hintGroup = Group(Localization.Text("Подсказка"));
        var hint = new RichTextBox { Dock = DockStyle.Fill, ReadOnly = true, BorderStyle = BorderStyle.FixedSingle, Text = Localization.Text("Короткий отчет:\n• критичность\n• тип проблемы\n• источник\n• копия\n• путь\n• детали\n• рекомендация\n\nТехнический аудит:\n• SHA-256\n• ACL\n• даты\n• типы объектов\n\nДля руководства обычно не нужны SHA-256 и ACL.") };
        hintGroup.Controls.Add(hint);
        root.Controls.Add(hintGroup, 1, 0);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(4) };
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
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 2, Padding = new Padding(8) };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        tab.Controls.Add(root);
        SetupMulti(_exclusionsBox);
        SetupMulti(_includeOnlyBox);
        SetupMulti(_importantExtBox);
        root.Controls.Add(WrapTextBox(Localization.Text("Исключения"), _exclusionsBox), 0, 0);
        root.Controls.Add(WrapTextBox(Localization.Text("Проверять только папки"), _includeOnlyBox), 1, 0);
        root.Controls.Add(WrapTextBox(Localization.Text("Важные расширения"), _importantExtBox), 2, 0);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(4) };
        actions.Controls.Add(PrimaryButton(Localization.Text("Сохранить настройки"), SaveSettingsWithMessage, 180));
        actions.Controls.Add(MainButton(Localization.Text("Сбросить исключения"), () => _exclusionsBox.Text = string.Join(Environment.NewLine, Defaults.Exclusions()), 180));
        root.Controls.Add(actions, 0, 1);
        root.SetColumnSpan(actions, 3);
    }

    private Control WrapTextBox(string title, TextBox box)
    {
        var group = Group(title);
        box.Dock = DockStyle.Fill;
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
        var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), WrapContents = true };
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
            _grid.Rows.Add(Localization.Text(r.Severity switch { Severity.Critical => "Критично", Severity.Important => "Важно", Severity.Warning => "Предупреждение", _ => "Информация" }), Localization.Display(r.Problem), Localization.Display(r.SourceName), Localization.Display(r.TargetName), Localization.Display(r.Side), r.RelativePath, Localization.Display(r.Details));
        }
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
        _grid.Dock = DockStyle.Fill;
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.ReadOnly = true;
        _grid.RowHeadersVisible = false;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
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
        _grid.Columns["Path"].FillWeight = 180;
        _grid.Columns["Details"].FillWeight = 140;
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
        using var form = new Form
        {
            Text = Localization.Text("Пробный запуск: только отсутствующие файлы", "Preview: missing files only"),
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(850, 600),
            MinimumSize = new Size(600, 400),
            Font = _font,
            ShowInTaskbar = false
        };
        var body = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, Padding = new Padding(12) };
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 160));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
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
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, AutoScroll = true };
        var cancel = new Button { Text = confirmCopy ? Localization.Text("Отмена", "Cancel") : Localization.Text("Закрыть", "Close"), DialogResult = DialogResult.Cancel, AutoSize = true, Height = 36 };
        actions.Controls.Add(cancel);
        form.CancelButton = cancel;
        form.AcceptButton = cancel;
        if (confirmCopy)
        {
            var accept = new Button { Text = Localization.Text("Подтверждаю копирование", "Confirm copy missing files"), DialogResult = DialogResult.Yes, AutoSize = true, Height = 36, Enabled = false };
            var reviewed = new CheckBox { Text = Localization.Text("Проверил полный лог и пути", "Reviewed full log and paths"), AutoSize = true, Margin = new Padding(4, 12, 4, 4) };
            reviewed.CheckedChanged += (_, _) => accept.Enabled = reviewed.Checked;
            actions.Controls.Add(accept);
            actions.Controls.Add(reviewed);
        }
        var openLog = new Button { Text = Localization.Text("Открыть полный лог", "Open full log"), AutoSize = true, Height = 36 };
        openLog.Click += (_, _) => SafeUi(() => Open(logPath));
        actions.Controls.Add(openLog);
        body.Controls.Add(heading, 0, 0);
        body.Controls.Add(details, 0, 1);
        body.Controls.Add(actions, 0, 2);
        form.Controls.Add(body);
        form.Shown += (_, _) => cancel.Focus();
        return form.ShowDialog(this) == DialogResult.Yes;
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
        Padding = new Padding(10, 24, 10, 10),
        Margin = new Padding(4)
    };

    private Label TextLabel(string text) => new() { Text = text, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Font = _fontSemi };

    private void AddPathRow(TableLayoutPanel grid, int row, string label, TextBox box, string placeholder)
    {
        grid.Controls.Add(TextLabel(label), 0, row);
        SetupBox(box, placeholder);
        grid.Controls.Add(box, 1, row);
        var browse = new Button { Text = Localization.Text("Обзор"), Dock = DockStyle.Fill, Margin = new Padding(2, 4, 2, 4) };
        browse.Click += (_, _) => Browse(box);
        grid.Controls.Add(browse, 2, row);
    }

    private void AddCheck(TableLayoutPanel grid, CheckBox box, string text, int col, int row)
    {
        box.Text = text;
        box.Dock = DockStyle.Fill;
        box.Font = _font;
        box.AutoEllipsis = true;
        box.Margin = new Padding(2, 4, 2, 4);
        grid.Controls.Add(box, col, row);
    }

    private void SetupBox(TextBox box, string placeholder)
    {
        box.Dock = DockStyle.Fill;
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
        var button = new Button { Text = text, Width = width, Height = 36, Margin = new Padding(0, 0, 8, 0) };
        button.Click += (_, _) => SafeUi(action);
        return button;
    }

    private Button MainButton(string text, Func<Task> action, int width)
    {
        var button = new Button { Text = text, Width = width, Height = 36, Margin = new Padding(0, 0, 8, 0) };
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
