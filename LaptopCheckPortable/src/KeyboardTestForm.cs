namespace LaptopCheck;

public sealed class KeyboardTestForm : Form
{
    private static readonly Color BackgroundColor = Color.FromArgb(18, 24, 35);
    private static readonly Color PanelColor = Color.FromArgb(27, 36, 50);
    private static readonly Color KeyColor = Color.FromArgb(43, 54, 70);
    private static readonly Color KeyBorderColor = Color.FromArgb(67, 82, 103);
    private static readonly Color TextColor = Color.FromArgb(226, 232, 240);
    private static readonly Color MutedColor = Color.FromArgb(148, 163, 184);
    private static readonly Color PressedColor = Color.FromArgb(37, 99, 235);
    private static readonly Color TestedColor = Color.FromArgb(22, 163, 74);

    private readonly Label _last = new()
    {
        Text = "Нажмите клавишу на клавиатуре",
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleLeft,
        Font = new Font("Segoe UI Semibold", 13),
        ForeColor = TextColor
    };

    private readonly Label _count = new()
    {
        AutoSize = true,
        Text = "Проверено клавиш: 0",
        ForeColor = MutedColor,
        Font = new Font("Segoe UI", 9.5f)
    };

    private readonly Dictionary<Keys, List<Button>> _keyButtons = new();
    private readonly HashSet<Keys> _seen = new();
    private readonly HashSet<Keys> _pressed = new();

    public KeyboardTestForm()
    {
        Text = "LaptopCheck — проверка клавиатуры";
        Size = new Size(1240, 720);
        MinimumSize = new Size(980, 620);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = BackgroundColor;
        ForeColor = TextColor;
        Font = new Font("Segoe UI", 9);
        KeyPreview = true;

        BuildLayout();

        KeyDown += HandleKeyDown;
        KeyUp += HandleKeyUp;

        Deactivate += (_, _) =>
        {
            _pressed.Clear();
            UpdateKeyColors();
        };

        Shown += (_, _) => Focus();
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(18),
            ColumnCount = 1,
            RowCount = 3,
            BackColor = BackgroundColor
        };

        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

        Controls.Add(root);

        var header = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = BackgroundColor
        };

        header.Controls.Add(_last);
        root.Controls.Add(header, 0, 0);

        var keyboardHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = PanelColor,
            Padding = new Padding(12),
            AutoScroll = true
        };

        BuildKeyboard(keyboardHost);
        root.Controls.Add(keyboardHost, 0, 1);

        var footer = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = BackgroundColor
        };

        var legend = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            AutoSize = true,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = BackgroundColor,
            Padding = new Padding(0, 10, 0, 0)
        };

        legend.Controls.Add(CreateLegendItem(KeyColor, "Не проверена"));
        legend.Controls.Add(CreateLegendItem(PressedColor, "Нажата"));
        legend.Controls.Add(CreateLegendItem(TestedColor, "Проверена"));

        _count.Dock = DockStyle.Right;
        _count.TextAlign = ContentAlignment.MiddleRight;
        _count.Padding = new Padding(0, 12, 4, 0);

        var clear = new Button
        {
            Text = "Сбросить проверку",
            Dock = DockStyle.Right,
            Width = 150,
            Height = 32,
            FlatStyle = FlatStyle.Flat,
            BackColor = PanelColor,
            ForeColor = TextColor,
            Font = new Font("Segoe UI", 9),
            Cursor = Cursors.Hand,
            Margin = new Padding(8, 5, 8, 5),
            TabStop = false
        };

        clear.FlatAppearance.BorderColor = KeyBorderColor;
        clear.Click += (_, _) =>
        {
            _seen.Clear();
            _pressed.Clear();
            _last.Text = "Нажмите клавишу на клавиатуре";
            _count.Text = "Проверено клавиш: 0";
            UpdateKeyColors();
            Focus();
        };

        footer.Controls.Add(_count);
        footer.Controls.Add(clear);
        footer.Controls.Add(legend);

        root.Controls.Add(footer, 0, 2);
    }

    private static Control CreateLegendItem(Color color, string text)
    {
        var item = new FlowLayoutPanel
        {
            AutoSize = true,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = BackgroundColor,
            Margin = new Padding(0, 0, 18, 0)
        };

        var swatch = new Panel
        {
            Size = new Size(15, 15),
            BackColor = color,
            Margin = new Padding(0, 2, 6, 0)
        };

        var label = new Label
        {
            Text = text,
            AutoSize = true,
            ForeColor = MutedColor,
            Font = new Font("Segoe UI", 8.5f)
        };

        item.Controls.Add(swatch);
        item.Controls.Add(label);
        return item;
    }

    private void BuildKeyboard(Control host)
    {
        var stack = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = PanelColor,
            Margin = Padding.Empty
        };

        AddSection(stack, "Функциональные клавиши", new[]
        {
            new (string, Keys, int)[]
            {
                ("Esc", Keys.Escape, 48),
                ("F1", Keys.F1, 42), ("F2", Keys.F2, 42),
                ("F3", Keys.F3, 42), ("F4", Keys.F4, 42),
                ("F5", Keys.F5, 42), ("F6", Keys.F6, 42),
                ("F7", Keys.F7, 42), ("F8", Keys.F8, 42),
                ("F9", Keys.F9, 42), ("F10", Keys.F10, 42),
                ("F11", Keys.F11, 42), ("F12", Keys.F12, 42),
                ("PrtSc", Keys.PrintScreen, 52),
                ("ScrLk", Keys.Scroll, 52),
                ("Pause", Keys.Pause, 52)
            }
        });

        AddSection(stack, "Основная клавиатура", new[]
        {
            new (string, Keys, int)[]
            {
                ("Ё ~", Keys.Oemtilde, 42),
                ("1 !", Keys.D1, 42), ("2 @", Keys.D2, 42),
                ("3 №", Keys.D3, 42), ("4 $", Keys.D4, 42),
                ("5 %", Keys.D5, 42), ("6 ^", Keys.D6, 42),
                ("7 &", Keys.D7, 42), ("8 *", Keys.D8, 42),
                ("9 (", Keys.D9, 42), ("0 )", Keys.D0, 42),
                ("- _", Keys.OemMinus, 42), ("= +", Keys.Oemplus, 42),
                ("Backspace", Keys.Back, 88)
            },
            new (string, Keys, int)[]
            {
                ("Tab", Keys.Tab, 62),
                ("Q Й", Keys.Q, 42), ("W Ц", Keys.W, 42),
                ("E У", Keys.E, 42), ("R К", Keys.R, 42),
                ("T Е", Keys.T, 42), ("Y Н", Keys.Y, 42),
                ("U Г", Keys.U, 42), ("I Ш", Keys.I, 42),
                ("O Щ", Keys.O, 42), ("P З", Keys.P, 42),
                ("[ Х", Keys.OemOpenBrackets, 42),
                ("] Ъ", Keys.Oem6, 42),
                ("Enter", Keys.Enter, 88)
            },
            new (string, Keys, int)[]
            {
                ("Caps", Keys.CapsLock, 76),
                ("A Ф", Keys.A, 42), ("S Ы", Keys.S, 42),
                ("D В", Keys.D, 42), ("F А", Keys.F, 42),
                ("G П", Keys.G, 42), ("H Р", Keys.H, 42),
                ("J О", Keys.J, 42), ("K Л", Keys.K, 42),
                ("L Д", Keys.L, 42), ("; Ж", Keys.Oem1, 42),
                ("' Э", Keys.Oem7, 42),
                ("Enter", Keys.Enter, 72)
            },
            new (string, Keys, int)[]
            {
                ("Shift", Keys.ShiftKey, 94),
                ("Z Я", Keys.Z, 42), ("X Ч", Keys.X, 42),
                ("C С", Keys.C, 42), ("V М", Keys.V, 42),
                ("B И", Keys.B, 42), ("N Т", Keys.N, 42),
                ("M Ь", Keys.M, 42), (", Б", Keys.Oemcomma, 42),
                (". Ю", Keys.OemPeriod, 42),
                ("/ ?", Keys.OemQuestion, 42),
                ("Shift", Keys.ShiftKey, 94)
            },
            new (string, Keys, int)[]
            {
                ("Ctrl", Keys.ControlKey, 58),
                ("Win", Keys.LWin, 48),
                ("Alt", Keys.Menu, 52),
                ("Пробел", Keys.Space, 220),
                ("Alt", Keys.Menu, 52),
                ("Меню", Keys.Apps, 48),
                ("Ctrl", Keys.ControlKey, 58)
            }
        });

        AddSection(stack, "Навигация", new[]
        {
            new (string, Keys, int)[]
            {
                ("Insert", Keys.Insert, 54),
                ("Home", Keys.Home, 54),
                ("Page Up", Keys.PageUp, 64)
            },
            new (string, Keys, int)[]
            {
                ("Delete", Keys.Delete, 54),
                ("End", Keys.End, 54),
                ("Page Down", Keys.PageDown, 64)
            },
            new (string, Keys, int)[]
            {
                ("↑", Keys.Up, 54)
            },
            new (string, Keys, int)[]
            {
                ("←", Keys.Left, 54),
                ("↓", Keys.Down, 54),
                ("→", Keys.Right, 54)
            }
        });

        AddSection(stack, "Цифровой блок NumPad", new[]
        {
            new (string, Keys, int)[]
            {
                ("Num Lock", Keys.NumLock, 58),
                ("/", Keys.Divide, 48),
                ("*", Keys.Multiply, 48),
                ("-", Keys.Subtract, 48)
            },
            new (string, Keys, int)[]
            {
                ("7", Keys.NumPad7, 48),
                ("8", Keys.NumPad8, 48),
                ("9", Keys.NumPad9, 48),
                ("+", Keys.Add, 48)
            },
            new (string, Keys, int)[]
            {
                ("4", Keys.NumPad4, 48),
                ("5", Keys.NumPad5, 48),
                ("6", Keys.NumPad6, 48)
            },
            new (string, Keys, int)[]
            {
                ("1", Keys.NumPad1, 48),
                ("2", Keys.NumPad2, 48),
                ("3", Keys.NumPad3, 48),
                ("Enter", Keys.Enter, 48)
            },
            new (string, Keys, int)[]
            {
                ("0", Keys.NumPad0, 98),
                (".", Keys.Decimal, 48)
            }
        });

        host.Controls.Add(stack);
    }

    private void AddSection(
        FlowLayoutPanel stack,
        string title,
        params (string Text, Keys Key, int Width)[][] rows)
    {
        var heading = new Label
        {
            Text = title,
            AutoSize = true,
            ForeColor = MutedColor,
            Font = new Font("Segoe UI Semibold", 9),
            Margin = new Padding(2, 12, 0, 6)
        };

        stack.Controls.Add(heading);

        foreach (var row in rows)
        {
            var line = new FlowLayoutPanel
            {
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = PanelColor,
                Margin = new Padding(0, 0, 0, 4)
            };

            foreach (var spec in row)
            {
                var button = new Button
                {
                    Text = spec.Text,
                    Width = spec.Width,
                    Height = 43,
                    Margin = new Padding(2),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = KeyColor,
                    ForeColor = TextColor,
                    Font = new Font("Segoe UI", 8.5f),
                    TabStop = false,
                    UseVisualStyleBackColor = false,
                    Cursor = Cursors.Default
                };

                button.FlatAppearance.BorderColor = KeyBorderColor;
                button.FlatAppearance.MouseOverBackColor = Color.FromArgb(53, 67, 87);
                button.FlatAppearance.MouseDownBackColor = PressedColor;

                line.Controls.Add(button);

                if (!_keyButtons.TryGetValue(spec.Key, out var list))
                {
                    list = new List<Button>();
                    _keyButtons[spec.Key] = list;
                }

                list.Add(button);
            }

            stack.Controls.Add(line);
        }
    }

    private void HandleKeyDown(object? sender, KeyEventArgs e)
    {
        var key = NormalizeKey(e.KeyCode);

        _last.Text = $"Нажата клавиша: {KeyName(e)}";

        _seen.Add(key);
        _pressed.Add(key);

        _count.Text = $"Проверено клавиш: {_seen.Count}";

        UpdateKeyColors();
        e.SuppressKeyPress = true;
    }

    private void HandleKeyUp(object? sender, KeyEventArgs e)
    {
        var key = NormalizeKey(e.KeyCode);
        _pressed.Remove(key);
        UpdateKeyColors();
    }

    private void UpdateKeyColors()
    {
        foreach (var pair in _keyButtons)
        {
            var color = _pressed.Contains(pair.Key)
                ? PressedColor
                : _seen.Contains(pair.Key)
                    ? TestedColor
                    : KeyColor;

            foreach (var button in pair.Value)
                button.BackColor = color;
        }
    }

    private static Keys NormalizeKey(Keys key)
    {
        return key switch
        {
            Keys.LShiftKey or Keys.RShiftKey => Keys.ShiftKey,
            Keys.LControlKey or Keys.RControlKey => Keys.ControlKey,
            Keys.LMenu or Keys.RMenu => Keys.Menu,
            _ => key
        };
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
