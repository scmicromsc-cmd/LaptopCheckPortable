namespace LaptopCheck;

public sealed class KeyboardTestForm : Form
{
    private readonly Label _last = new() { Dock = DockStyle.Top, Height = 90, TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI Semibold", 22), ForeColor = Color.FromArgb(31, 41, 55) };
    private readonly ListBox _history = new() { Dock = DockStyle.Fill, Font = new Font("Consolas", 11), IntegralHeight = false };
    private readonly HashSet<Keys> _seen = new();

    public KeyboardTestForm()
    {
        Text = "Проверка клавиатуры"; Size = new Size(620, 520); MinimumSize = new Size(480, 360);
        StartPosition = FormStartPosition.CenterParent; BackColor = Color.FromArgb(245, 247, 250); KeyPreview = true;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), RowCount = 3, ColumnCount = 1 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 100)); layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.Controls.Add(_last, 0, 0); layout.Controls.Add(_history, 0, 1);
        var bottom = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
        var count = new Label { Text = "Нажато клавиш: 0", AutoSize = true, Padding = new Padding(0, 12, 20, 0), ForeColor = Color.FromArgb(75, 85, 99) };
        var clear = new Button { Text = "Очистить", Width = 100, Height = 32, FlatStyle = FlatStyle.Flat };
        clear.Click += (_, _) => { _seen.Clear(); _history.Items.Clear(); count.Text = "Нажато клавиш: 0"; _last.Text = "Нажмите любую клавишу"; Focus(); };
        bottom.Controls.Add(count); bottom.Controls.Add(clear); layout.Controls.Add(bottom, 0, 2); Controls.Add(layout);
        _last.Text = "Нажмите любую клавишу";
        KeyDown += (_, e) => { e.SuppressKeyPress = true; _last.Text = KeyName(e); _seen.Add(e.KeyCode); _history.Items.Insert(0, $"{DateTime.Now:HH:mm:ss}  {KeyName(e)}  ({e.KeyCode})"); if (_history.Items.Count > 300) _history.Items.RemoveAt(300); count.Text = $"Нажато клавиш: {_seen.Count}"; };
        Shown += (_, _) => Focus();
    }

    private static string KeyName(KeyEventArgs e)
    {
        var modifiers = new List<string>();
        if (e.Control) modifiers.Add("Ctrl"); if (e.Alt) modifiers.Add("Alt"); if (e.Shift) modifiers.Add("Shift");
        modifiers.Add(e.KeyCode.ToString()); return string.Join(" + ", modifiers);
    }
}
