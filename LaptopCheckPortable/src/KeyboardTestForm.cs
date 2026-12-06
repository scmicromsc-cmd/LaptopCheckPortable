
namespace LaptopCheck;

public sealed class KeyboardTestForm : Form
{
    private readonly Label _last = new()
    {
        Dock = DockStyle.Top,
        Height = 42,
        Text = "Нажмите клавишу на клавиатуре ноутбука",
        TextAlign = ContentAlignment.MiddleLeft,
        Font = new Font("Segoe UI Semibold", 13),
        ForeColor = Color.FromArgb(31, 41, 55)
    };

    private readonly Label _count = new()
    {
        AutoSize = true,
        Text = "Проверено клавиш: 0",
        ForeColor = Color.FromArgb(75, 85, 99),
        Padding = new Padding(0, 8, 12, 0)
    };

    private readonly ListBox _history = new()
    {
        Dock = DockStyle.Fill,
        Font = new Font("Consolas", 9),
        IntegralHeight = false,
        BorderStyle = BorderStyle.FixedSingle
    };

    private readonly Dictionary<Keys, List<Button>> _keyButtons = new();
    private readonly HashSet<Keys> _seen = new();

    public KeyboardTestForm()
    {
        Text = "LaptopCheck — проверка клавиатуры";
        Size = new Size(1120, 650);
        MinimumSize = new Size(900, 540);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(245, 247, 250);
        Font = new Font("Segoe UI", 9);
        KeyPreview = true;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(18),
            ColumnCount = 2,
            RowCount = 2,
            BackColor = BackColor
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 78));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(root);

        root.Controls.Add(_last, 0, 0);
        root.SetColumnSpan(_last, 2);

        var keyboardHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(10),
            AutoScroll = true
        };
        BuildKeyboard(keyboardHost);
        root.Controls.Add(keyboardHost, 0, 1);

        var side = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(12, 0, 0, 0),
            RowCount = 3,
            ColumnCount = 1
        };
        side.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        side.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        side.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        side.Controls.Add(new Label
        {
            Text = "Журнал нажатий",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI Semibold", 10),
            ForeColor = Color.FromArgb(31, 41, 55),
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);
        side.Controls.Add(_history, 0, 1);

        var clear = new Button
        {
            Text = "Очистить",
            Dock = DockStyle.Right,
            Width = 105,
            Height = 32,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.White,
            Cursor = Cursors.Hand
        };
        clear.Click += (_, _) =>
        {
            _seen.Clear();
            _history.Items.Clear();
            _count.Text = "Проверено клавиш: 0";
            _last.Text = "Нажмите клавишу на клавиатуре ноутбука";
            ClearHighlights();
            Focus();
        };

        var footer = new Panel { Dock = DockStyle.Fill };
        _count.Dock = DockStyle.Left;
        footer.Controls.Add(clear);
        footer.Controls.Add(_count);
        side.Controls.Add(footer, 0, 2);
        root.Controls.Add(side, 1, 1);

        KeyDown += HandleKeyDown;
        KeyUp += HandleKeyUp;
        Deactivate += (_, _) => ClearHighlights();
        Shown += (_, _) => Focus();
    }

    private void BuildKeyboard(Control host)
    {
        var rows = new[]
        {
            new (string Text, Keys Key, int Width)[]
            {
                ("Esc", Keys.Escape, 48), ("F1", Keys.F1, 42), ("F2", Keys.F2, 42),
                ("F3", Keys.F3, 42), ("F4", Keys.F4, 42), ("F5", Keys.F5, 42),
                ("F6", Keys.F6, 42), ("F7", Keys.F7, 42), ("F8", Keys.F8, 42),
                ("F9", Keys.F9, 42), ("F10", Keys.F10, 42), ("F11", Keys.F11, 42), ("F12", Keys.F12, 42)
            },
            new (string, Keys, int)[]
            {
                ("Ё ~", Keys.Oemtilde, 42), ("1 !", Keys.D1, 42), ("2 @", Keys.D2, 42),
                ("3 №", Keys.D3, 42), ("4 $", Keys.D4, 42), ("5 %", Keys.D5, 42),
                ("6 ^", Keys.D6, 42), ("7 &", Keys.D7, 42), ("8 *", Keys.D8, 42),
                ("9 (", Keys.D9, 42), ("0 )", Keys.D0, 42), ("- _", Keys.OemMinus, 42),
                ("= +", Keys.Oemplus, 42), ("Backspace", Keys.Back, 92)
            },
            new (string, Keys, int)[]
            {
                ("Tab", Keys.Tab, 66), ("Q Й", Keys.Q, 42), ("W Ц", Keys.W, 42),
                ("E У", Keys.E, 42), ("R К", Keys.R, 42), ("T Е", Keys.T, 42),
                ("Y Н", Keys.Y, 42), ("U Г", Keys.U, 42), ("I Ш", Keys.I, 42),
                ("O Щ", Keys.O, 42), ("P З", Keys.P, 42), ("[ Х", Keys.OemOpenBrackets, 42),
                ("] Ъ", Keys.Oem6, 42), ("Enter", Keys.Enter, 82)
            },
            new (string, Keys, int)[]
            {
                ("Caps", Keys.CapsLock, 78), ("A Ф", Keys.A, 42), ("S Ы", Keys.S, 42),
                ("D В", Keys.D, 42), ("F А", Keys.F, 42), ("G П", Keys.G, 42),
                ("H Р", Keys.H, 42), ("J О", Keys.J, 42), ("K Л", Keys.K, 42),
                ("L Д", Keys.L, 42), ("; Ж", Keys.Oem1, 42), ("' Э", Keys.Oem7, 42),
                ("Enter", Keys.Enter, 72)
            },
            new (string, Keys, int)[]
            {
                ("Shift", Keys.ShiftKey, 92), ("Z Я", Keys.Z, 42), ("X Ч", Keys.X, 42),
                ("C С", Keys.C, 42), ("V М", Keys.V, 42), ("B И", Keys.B, 42),
                ("N Т", Keys.N, 42), ("M Ь", Keys.M, 42), (", Б", Keys.Oemcomma, 42),
                (". Ю", Keys.OemPeriod, 42), ("/ ?", Keys.OemQuestion, 42), ("Shift", Keys.ShiftKey, 92)
            },
            new (string, Keys, int)[]
            {
                ("Ctrl", Keys.ControlKey, 58), ("Win", Keys.LWin, 48), ("Alt", Keys.Menu, 52),
                ("Пробел", Keys.Space, 250), ("Alt", Keys.Menu, 52), ("Меню", Keys.Apps, 48), ("Ctrl", Keys.ControlKey, 58)
            }
        };

        var stack = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = Color.White
        };

        foreach (var row in rows)
        {
            var line = new FlowLayoutPanel
            {
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = Color.White,
                Margin = new Padding(0, 0, 0, 5)
            };

            foreach (var spec in row)
            {
                var button = new Button
                {
                    Text = spec.Item1,
                    Width = spec.Item3,
                    Height = 43,
                    Margin = new Padding(2),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Color.FromArgb(248, 250, 252),
                    ForeColor = Color.FromArgb(31, 41, 55),
                    Font = new Font("Segoe UI", 8.5f),
                    TabStop = false,
                    UseVisualStyleBackColor = false
                };
                button.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
                line.Controls.Add(button);

                if (!_keyButtons.TryGetValue(spec.Item2, out var list))
                    _keyButtons[spec.Item2] = list = new List<Button>();
                list.Add(button);
            }

            stack.Controls.Add(line);
        }

        host.Controls.Add(stack);
    }

    private void HandleKeyDown(object? sender, KeyEventArgs e)
    {
        var key = e.KeyCode;
        _last.Text = $"Нажата клавиша: {KeyName(e)}";
        if (_seen.Add(key))
            _count.Text = $"Проверено клавиш: {_seen.Count}";

        if (_history.Items.Count == 0 || !string.Equals(_history.Items[0]?.ToString(), $"{KeyName(e)}", StringComparison.Ordinal))
        {
            _history.Items.Insert(0, KeyName(e));
            if (_history.Items.Count > 250)
                _history.Items.RemoveAt(250);
        }

        if (_keyButtons.TryGetValue(key, out var buttons))
            foreach (var button in buttons)
                button.BackColor = Color.FromArgb(34, 197, 94);

        e.SuppressKeyPress = true;
    }

    private void HandleKeyUp(object? sender, KeyEventArgs e)
    {
        if (_keyButtons.TryGetValue(e.KeyCode, out var buttons))
            foreach (var button in buttons)
                button.BackColor = Color.FromArgb(248, 250, 252);
    }

    private void ClearHighlights()
    {
        foreach (var button in _keyButtons.Values.SelectMany(x => x))
            button.BackColor = Color.FromArgb(248, 250, 252);
    }

    private static string KeyName(KeyEventArgs e)
    {
        var modifiers = new List<string>();
        if (e.Control) modifiers.Add("Ctrl");
        if (e.Alt) modifiers.Add("Alt");
        if (e.Shift) modifiers.Add("Shift");
        modifiers.Add(e.KeyCode.ToString());
        return string.Join(" + ", modifiers);
    }
}
