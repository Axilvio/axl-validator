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
