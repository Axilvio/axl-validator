namespace axl_validator;

public static class UiTheme
{
    private static readonly Color Background = Color.FromArgb(245, 247, 251);
    private static readonly Color Surface = Color.White;
    private static readonly Color Border = Color.FromArgb(220, 225, 235);
    private static readonly Color Primary = Color.FromArgb(37, 99, 235);
    private static readonly Color Text = Color.FromArgb(31, 41, 55);
    private static readonly Font DefaultFont = new("Segoe UI", 9.5f);
    private static readonly Font HeaderFont = new("Segoe UI Semibold", 10.5f);

    public static void Apply(Form form)
    {
        form.BackColor = Background;
        form.Font = DefaultFont;
        ApplyToControl(form);
    }

    private static void ApplyToControl(Control control)
    {
        switch (control)
        {
            case TabControl tab:
                tab.Font = DefaultFont;
                tab.BackColor = Background;
                break;

            case TabPage page:
                page.BackColor = Background;
                page.Padding = new Padding(4);
                break;

            case TableLayoutPanel panel:
                panel.BackColor = Background;
                break;

            case FlowLayoutPanel panel:
                panel.BackColor = Background;
                break;

            case Label label:
                label.ForeColor = Text;
                label.Font = label.Text.EndsWith(":") ? HeaderFont : DefaultFont;
                break;

            case Button button:
                button.FlatStyle = FlatStyle.Flat;
                button.FlatAppearance.BorderColor = Primary;
                button.FlatAppearance.BorderSize = 1;
                button.BackColor = Surface;
                button.ForeColor = Text;
                button.Font = DefaultFont;
                button.Cursor = Cursors.Hand;
                break;

            case TextBox box:
                box.BorderStyle = BorderStyle.FixedSingle;
                box.BackColor = Surface;
                box.ForeColor = Text;
                break;

            case ComboBox combo:
                combo.FlatStyle = FlatStyle.Flat;
                combo.BackColor = Surface;
                combo.ForeColor = Text;
                break;

            case RichTextBox rich:
                rich.BorderStyle = BorderStyle.FixedSingle;
                rich.BackColor = Surface;
                rich.ForeColor = Text;
                break;

            case DataGridView grid:
                grid.BackgroundColor = Surface;
                grid.BorderStyle = BorderStyle.FixedSingle;
                grid.GridColor = Border;
                grid.EnableHeadersVisualStyles = false;
                grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(17, 24, 39);
                grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
                grid.ColumnHeadersDefaultCellStyle.Font = HeaderFont;
                grid.DefaultCellStyle.BackColor = Surface;
                grid.DefaultCellStyle.ForeColor = Text;
                grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
                grid.DefaultCellStyle.SelectionForeColor = Text;
                grid.RowHeadersVisible = false;
                break;

            case CheckedListBox list:
                list.BackColor = Surface;
                list.ForeColor = Text;
                list.BorderStyle = BorderStyle.FixedSingle;
                break;

            case ListBox list:
                list.BackColor = Surface;
                list.ForeColor = Text;
                list.BorderStyle = BorderStyle.FixedSingle;
                break;

            case TreeView tree:
                tree.BackColor = Surface;
                tree.ForeColor = Text;
                tree.BorderStyle = BorderStyle.FixedSingle;
                break;
        }

        foreach (Control child in control.Controls)
            ApplyToControl(child);
    }
}

/// <summary>Logical-unit sizing helpers. These preserve WinForms DPI scaling and make auto-sized rows width-aware.</summary>
internal static class UiLayout
{
    internal static int Px(Control control, int logical) =>
        (int)Math.Ceiling(logical * Math.Max(96, control.DeviceDpi) / 96.0);

    internal static TableLayoutPanel Stack(int rows)
    {
        var table = new TableLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Top, ColumnCount = 1, RowCount = rows,
            Padding = Padding.Empty, Margin = new Padding(0, 0, 0, 3)
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var i = 0; i < rows; i++) table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        return table;
    }

    internal static FlowLayoutPanel WrapRow() => new MeasuredFlowPanel
    {
        Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
        FlowDirection = FlowDirection.LeftToRight, WrapContents = true,
        Padding = new Padding(2), Margin = new Padding(0, 0, 0, 3)
    };

    internal static Control LabelledPair(string text, Control value)
    {
        var panel = new TableLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2, RowCount = 1, Margin = new Padding(3)
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.Controls.Add(new Label { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 5, 6, 3) }, 0, 0);
        value.Anchor = AnchorStyles.Left;
        panel.Controls.Add(value, 1, 0);
        return panel;
    }

    internal static void ClampDialog(Form form)
    {
        var area = Screen.FromControl(form).WorkingArea;
        form.MinimumSize = new Size(Math.Min(form.MinimumSize.Width, area.Width), Math.Min(form.MinimumSize.Height, area.Height));
        var width = Math.Min(form.Width, area.Width);
        var height = Math.Min(form.Height, area.Height);
        form.Bounds = new Rectangle(
            Math.Clamp(form.Left, area.Left, Math.Max(area.Left, area.Right - width)),
            Math.Clamp(form.Top, area.Top, Math.Max(area.Top, area.Bottom - height)),
            width, height);
    }

    // Stock flow layouts can calculate preferred size using an unconstrained
    // horizontal measure; a table may allocate just one row while the final
    // layout wraps. Measure the same proposed width using preferred child sizes.
    private sealed class MeasuredFlowPanel : FlowLayoutPanel
    {
        private int _previousWidth;
        private bool _remeasuring;

        public override Size GetPreferredSize(Size proposedSize)
        {
            var width = proposedSize.Width > 0 && proposedSize.Width < 100_000
                ? proposedSize.Width
                : ClientSize.Width > Px(this, 80) ? ClientSize.Width : Px(this, 600);
            var usable = Math.Max(1, width - Padding.Horizontal);
            var tallest = 0;
            var used = 0;
            var totalHeight = Padding.Vertical;
            var widest = 0;
            foreach (Control child in Controls)
            {
                var preferred = child.AutoSize ? child.GetPreferredSize(Size.Empty) : child.Size;
                var w = Math.Max(preferred.Width, child.MinimumSize.Width) + child.Margin.Horizontal;
                var h = Math.Max(preferred.Height, child.MinimumSize.Height) + child.Margin.Vertical;
                if (used > 0 && used + w > usable)
                {
                    widest = Math.Max(widest, used);
                    totalHeight += tallest;
                    used = tallest = 0;
                }
                used += w;
                tallest = Math.Max(tallest, h);
                if (GetFlowBreak(child))
                {
                    widest = Math.Max(widest, used);
                    totalHeight += tallest;
                    used = tallest = 0;
                }
            }
            widest = Math.Max(widest, used);
            totalHeight += tallest;
            return new Size(Math.Min(width, widest + Padding.Horizontal), Math.Max(totalHeight, Px(this, 16)));
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (_remeasuring || Width <= 0 || _previousWidth == Width) return;
            _previousWidth = Width;
            _remeasuring = true;
            try { Parent?.PerformLayout(this, nameof(PreferredSize)); }
            finally { _remeasuring = false; }
        }
    }
}
