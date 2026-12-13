using System.Runtime.InteropServices;

namespace LaptopCheck;

public sealed class KeyboardTestForm : Form
{
    private static readonly Color BackgroundColor = Color.FromArgb(18, 24, 35);
    private static readonly Color ChassisColor = Color.FromArgb(30, 42, 59);
    private static readonly Color KeyColor = Color.FromArgb(49, 64, 84);
    private static readonly Color KeyBorderColor = Color.FromArgb(103, 123, 148);
    private static readonly Color TextColor = Color.FromArgb(235, 241, 249);
    private static readonly Color MutedColor = Color.FromArgb(153, 167, 187);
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
        Text = "Проверка клавиатуры";
        var workArea = Screen.FromPoint(Cursor.Position).WorkingArea;
        Size = new Size(Math.Min(1160, workArea.Width - 40), Math.Min(460, workArea.Height - 60));
        MinimumSize = new Size(900, 440);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = BackgroundColor;
        ForeColor = TextColor;
        Font = new Font("Segoe UI", 9);
        KeyPreview = true;

        AppTheme.ApplyWindowChrome(this);
        BuildLayout();
        KeyDown += HandleKeyDown;
        KeyUp += HandleKeyUp;
        Activated += (_, _) => InstallKeyboardHook();
        Deactivate += (_, _) =>
        {
            UninstallKeyboardHook();
            _pressed.Clear();
            UpdateKeyColors();
        };
        Shown += (_, _) =>
        {
            Focus();
            InstallKeyboardHook();
        };
        FormClosed += (_, _) => UninstallKeyboardHook();
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(6, 8, 6, 8),
            ColumnCount = 1,
            RowCount = 3,
            BackColor = BackgroundColor
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        Controls.Add(root);

        root.Controls.Add(_last, 0, 0);

        var keyboardHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = ChassisColor,
            Padding = new Padding(4, 8, 4, 8),
            AutoScroll = false
        };
        BuildKeyboard(keyboardHost);
        root.Controls.Add(keyboardHost, 0, 1);

        var footer = new Panel { Dock = DockStyle.Fill, BackColor = BackgroundColor };
        var legend = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            AutoSize = true,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = BackgroundColor,
            Padding = new Padding(0, 12, 0, 0)
        };
        legend.Controls.Add(CreateLegendItem(KeyColor, "Не проверена"));
        legend.Controls.Add(CreateLegendItem(PressedColor, "Нажата"));
        legend.Controls.Add(CreateLegendItem(TestedColor, "Проверена"));

        _count.Dock = DockStyle.Right;
        _count.TextAlign = ContentAlignment.MiddleRight;
        _count.Padding = new Padding(0, 14, 12, 0);

        var clear = new Button
        {
            Text = "Сбросить проверку",
            Dock = DockStyle.Right,
            Width = 176,
            Height = 36,
            TabStop = false
        };
        AppTheme.StyleButton(clear);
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
            Margin = new Padding(0, 0, 8, 0)
        };
        item.Controls.Add(new Panel
        {
            Size = new Size(15, 15),
            BackColor = color,
            Margin = new Padding(0, 2, 6, 0)
        });
        item.Controls.Add(new Label
        {
            Text = text,
            AutoSize = true,
            ForeColor = MutedColor,
            Font = new Font("Segoe UI", 8.5f)
        });
        return item;
    }

    private void BuildKeyboard(Control host)
    {
        var chassis = new TableLayoutPanel
        {
            Dock = DockStyle.None,
            Anchor = AnchorStyles.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = ChassisColor,
            Margin = Padding.Empty,
            Padding = new Padding(4)
        };
        chassis.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        chassis.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var function = new FlowLayoutPanel
        {
            Dock = DockStyle.None,
            Anchor = AnchorStyles.Top | AnchorStyles.Left,
            AutoSize = true,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = ChassisColor,
            Margin = new Padding(0, 0, 0, 8)
        };
        AddKeyRow(function, new (string, Keys, int)[]
        {
            ("Esc", Keys.Escape, 42), ("F1", Keys.F1, 38), ("F2", Keys.F2, 38),
            ("F3", Keys.F3, 38), ("F4", Keys.F4, 38), ("", Keys.None, 12), ("F5", Keys.F5, 38),
            ("F6", Keys.F6, 38), ("F7", Keys.F7, 38), ("F8", Keys.F8, 38),
            ("F9", Keys.F9, 38), ("F10", Keys.F10, 38), ("F11", Keys.F11, 38),
            ("F12", Keys.F12, 38), ("PrtSc", Keys.PrintScreen, 48),
            ("ScrLk", Keys.Scroll, 48), ("Pause", Keys.Pause, 48)
        });

        var body = new TableLayoutPanel
        {
            Dock = DockStyle.None,
            Anchor = AnchorStyles.Top | AnchorStyles.Left,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = ChassisColor,
            Margin = Padding.Empty
        };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var main = CreateKeySection(new Padding(0, 0, 6, 0));
        AddKeyRow(main, new (string, Keys, int)[]
        {
            ("Ё ~", Keys.Oemtilde, 38), ("1 !", Keys.D1, 38), ("2 \"", Keys.D2, 38),
            ("3 №", Keys.D3, 38), ("4 ;", Keys.D4, 38), ("5 %", Keys.D5, 38),
            ("6 :", Keys.D6, 38), ("7 ?", Keys.D7, 38), ("8 *", Keys.D8, 38),
            ("9 (", Keys.D9, 38), ("0 )", Keys.D0, 38), ("- _", Keys.OemMinus, 38),
            ("= +", Keys.Oemplus, 38), ("⌫", Keys.Back, 76)
        });
        AddKeyRow(main, new (string, Keys, int)[]
        {
            ("Tab", Keys.Tab, 54), ("Q Й", Keys.Q, 38), ("W Ц", Keys.W, 38),
            ("E У", Keys.E, 38), ("R К", Keys.R, 38), ("T Е", Keys.T, 38),
            ("Y Н", Keys.Y, 38), ("U Г", Keys.U, 38), ("I Ш", Keys.I, 38),
            ("O Щ", Keys.O, 38), ("P З", Keys.P, 38), ("[ Х", Keys.OemOpenBrackets, 38),
            ("] Ъ", Keys.Oem6, 38), ("\\", Keys.Oem5, 38)
        });
        AddKeyRow(main, new (string, Keys, int)[]
        {
            ("Caps", Keys.CapsLock, 66), ("A Ф", Keys.A, 38), ("S Ы", Keys.S, 38),
            ("D В", Keys.D, 38), ("F А", Keys.F, 38), ("G П", Keys.G, 38),
            ("H Р", Keys.H, 38), ("J О", Keys.J, 38), ("K Л", Keys.K, 38),
            ("L Д", Keys.L, 38), ("; Ж", Keys.Oem1, 38), ("' Э", Keys.Oem7, 38),
            ("Enter", Keys.Enter, 76)
        });
        AddKeyRow(main, new (string, Keys, int)[]
        {
            ("Shift", Keys.ShiftKey, 82), ("Z Я", Keys.Z, 38), ("X Ч", Keys.X, 38),
            ("C С", Keys.C, 38), ("V М", Keys.V, 38), ("B И", Keys.B, 38),
            ("N Т", Keys.N, 38), ("M Ь", Keys.M, 38), (", Б", Keys.Oemcomma, 38),
            (". Ю", Keys.OemPeriod, 38), ("/ ?", Keys.OemQuestion, 38),
            ("Shift", Keys.ShiftKey, 82)
        });
        AddKeyRow(main, new (string, Keys, int)[]
        {
            ("Ctrl", Keys.ControlKey, 50), ("Win", Keys.LWin, 42),
            ("Alt", Keys.Menu, 46), ("space-icon", Keys.Space, 180),
            ("Alt", Keys.Menu, 46), ("menu-icon", Keys.Apps, 42), ("Ctrl", Keys.ControlKey, 50)
        });

        var nav = CreateKeySection(new Padding(0, 0, 6, 0));
        AddKeyRow(nav, new (string, Keys, int)[]
        {
            ("Ins", Keys.Insert, 38), ("Home", Keys.Home, 38), ("PgUp", Keys.PageUp, 38)
        });
        AddKeyRow(nav, new (string, Keys, int)[]
        {
            ("Del", Keys.Delete, 38), ("End", Keys.End, 38), ("PgDn", Keys.PageDown, 38)
        });
        AddKeyRow(nav, new (string, Keys, int)[]
        {
            ("", Keys.None, 38), ("", Keys.None, 38), ("", Keys.None, 38)
        });
        AddKeyRow(nav, new (string, Keys, int)[] { ("", Keys.None, 42), ("↑", Keys.Up, 38), ("", Keys.None, 42) });
        AddKeyRow(nav, new (string, Keys, int)[]
        {
            ("←", Keys.Left, 38), ("↓", Keys.Down, 38), ("→", Keys.Right, 38)
        });

        var num = new TableLayoutPanel
        {
            Dock = DockStyle.None,
            Anchor = AnchorStyles.Top | AnchorStyles.Left,
            AutoSize = false,
            Size = new Size(160, 220),
            MinimumSize = new Size(160, 220),
            MaximumSize = new Size(160, 220),
            ColumnCount = 4,
            RowCount = 5,
            BackColor = ChassisColor,
            Margin = Padding.Empty
        };
        for (int column = 0; column < 4; column++)
            num.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 40));
        for (int row = 0; row < 5; row++)
            num.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

        AddGridKey(num, "Num", Keys.NumLock, 0, 0);
        AddGridKey(num, "/", Keys.Divide, 1, 0);
        AddGridKey(num, "*", Keys.Multiply, 2, 0);
        AddGridKey(num, "-", Keys.Subtract, 3, 0);
        AddGridKey(num, "7", Keys.NumPad7, 0, 1);
        AddGridKey(num, "8", Keys.NumPad8, 1, 1);
        AddGridKey(num, "9", Keys.NumPad9, 2, 1);
        AddGridKey(num, "+", Keys.Add, 3, 1, rowSpan: 2);
        AddGridKey(num, "4", Keys.NumPad4, 0, 2);
        AddGridKey(num, "5", Keys.NumPad5, 1, 2);
        AddGridKey(num, "6", Keys.NumPad6, 2, 2);
        AddGridKey(num, "1", Keys.NumPad1, 0, 3);
        AddGridKey(num, "2", Keys.NumPad2, 1, 3);
        AddGridKey(num, "3", Keys.NumPad3, 2, 3);
        AddGridKey(num, "Ent", Keys.Enter, 3, 3, rowSpan: 2);
        AddGridKey(num, "0", Keys.NumPad0, 0, 4, columnSpan: 2);
        AddGridKey(num, ".", Keys.Decimal, 2, 4);

        body.Controls.Add(main, 0, 0);
        body.Controls.Add(nav, 1, 0);
        body.Controls.Add(num, 2, 0);
        chassis.Controls.Add(function, 0, 0);
        chassis.Controls.Add(body, 0, 1);
        host.Controls.Add(chassis);

        void CenterKeyboard()
        {
            int availableWidth = Math.Max(0, host.ClientSize.Width - host.Padding.Horizontal);
            int availableHeight = Math.Max(0, host.ClientSize.Height - host.Padding.Vertical);
            int x = host.Padding.Left + Math.Max(0, (availableWidth - chassis.Width) / 2);
            int y = host.Padding.Top + Math.Max(0, (availableHeight - chassis.Height) / 2);
            chassis.Location = new Point(x, y);
        }

        chassis.SizeChanged += (_, _) => CenterKeyboard();
        host.Resize += (_, _) => CenterKeyboard();
        CenterKeyboard();
    }

    private static FlowLayoutPanel CreateKeySection(Padding margin) => new()
    {
        Dock = DockStyle.Fill,
        AutoSize = true,
        FlowDirection = FlowDirection.TopDown,
        WrapContents = false,
        BackColor = ChassisColor,
        Margin = margin
    };

    private void AddGridKey(
        TableLayoutPanel host,
        string text,
        Keys key,
        int column,
        int row,
        int columnSpan = 1,
        int rowSpan = 1)
    {
        var button = new Button
        {
            Text = text == "Num" ? string.Empty : text,
            Dock = DockStyle.Fill,
            Margin = new Padding(2),
            FlatStyle = FlatStyle.Flat,
            BackColor = KeyColor,
            ForeColor = TextColor,
            Font = new Font("Segoe UI Semibold", text == "Num" ? 6.5f : 8.5f),
            TextAlign = ContentAlignment.MiddleCenter,
            AutoEllipsis = false,
            TabStop = false,
            UseVisualStyleBackColor = false,
            Cursor = Cursors.Default
        };
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.BorderColor = KeyBorderColor;
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(61, 79, 103);
        button.FlatAppearance.MouseDownBackColor = PressedColor;
        if (text == "Num")
        {
            button.Paint += (_, e) => TextRenderer.DrawText(
                e.Graphics, "Num", button.Font, button.ClientRectangle, TextColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
        host.Controls.Add(button, column, row);
        if (columnSpan > 1) host.SetColumnSpan(button, columnSpan);
        if (rowSpan > 1) host.SetRowSpan(button, rowSpan);

        if (!_keyButtons.TryGetValue(key, out var list))
            _keyButtons[key] = list = new List<Button>();
        list.Add(button);
    }

    private void AddKeyRow(FlowLayoutPanel host, (string Text, Keys Key, int Width)[] specs)
    {
        var row = new FlowLayoutPanel
        {
            AutoSize = true,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = ChassisColor,
            Margin = new Padding(0, 0, 0, 4)
        };

        foreach (var spec in specs)
        {
            if (spec.Key == Keys.None)
            {
                row.Controls.Add(new Panel
                {
                    Width = spec.Width,
                    Height = 40,
                    BackColor = ChassisColor,
                    Margin = new Padding(2)
                });
                continue;
            }

            var button = new Button
            {
                Text = string.Empty,
                AccessibleName = spec.Text,
                Width = spec.Width,
                Height = 40,
                Margin = new Padding(2),
                FlatStyle = FlatStyle.Flat,
                BackColor = KeyColor,
                ForeColor = TextColor,
                Font = new Font("Segoe UI Semibold", 8.5f),
                TabStop = false,
                UseVisualStyleBackColor = false,
                Cursor = Cursors.Default
            };
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.BorderColor = KeyBorderColor;
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(61, 79, 103);
            button.FlatAppearance.MouseDownBackColor = PressedColor;
            button.Paint += (_, e) => DrawKeyCaption(e.Graphics, button.ClientRectangle, spec.Text, button.Font);
            row.Controls.Add(button);

            if (!_keyButtons.TryGetValue(spec.Key, out var list))
                _keyButtons[spec.Key] = list = new List<Button>();
            list.Add(button);
        }

        host.Controls.Add(row);
    }

    private static void DrawKeyCaption(Graphics graphics, Rectangle bounds, string caption, Font font)
    {
        if (caption == "space-icon")
        {
            using var pen = new Pen(MutedColor, 2.2f);
            int y = bounds.Height / 2 + 2;
            int left = bounds.Width / 2 - 24;
            int right = bounds.Width / 2 + 24;
            graphics.DrawLine(pen, left, y - 7, left, y);
            graphics.DrawLine(pen, left, y, right, y);
            graphics.DrawLine(pen, right, y - 7, right, y);
            return;
        }

        if (caption == "menu-icon")
        {
            using var pen = new Pen(TextColor, 2f);
            int centerX = bounds.Width / 2;
            int centerY = bounds.Height / 2;
            for (int offset = -6; offset <= 6; offset += 6)
                graphics.DrawLine(pen, centerX - 9, centerY + offset, centerX + 9, centerY + offset);
            return;
        }

        var parts = caption.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 2 && caption.Length <= 4)
        {
            using var secondaryFont = new Font(font.FontFamily, Math.Max(7f, font.Size - 1f), FontStyle.Regular, GraphicsUnit.Point);
            var upper = new Rectangle(6, 2, Math.Max(1, bounds.Width - 12), Math.Max(1, bounds.Height / 2));
            var lower = new Rectangle(6, bounds.Height / 2 - 1, Math.Max(1, bounds.Width - 12), Math.Max(1, bounds.Height / 2 - 1));
            TextRenderer.DrawText(graphics, parts[0], font, upper, TextColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(graphics, parts[1], secondaryFont, lower, MutedColor,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            return;
        }

        TextRenderer.DrawText(graphics, caption, font, bounds, TextColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
    }

    private void HandleKeyDown(object? sender, KeyEventArgs e)
    {
        RegisterKeyDown(e.KeyCode, KeyName(e));
        e.SuppressKeyPress = true;
    }

    private void HandleKeyUp(object? sender, KeyEventArgs e)
    {
        RegisterKeyUp(e.KeyCode);
    }

    private void RegisterKeyDown(Keys keyCode, string displayName)
    {
        var key = NormalizeKey(keyCode);
        _last.Text = $"Нажата клавиша: {displayName}";
        _seen.Add(key);
        _pressed.Add(key);
        _count.Text = $"Проверено клавиш: {_seen.Count}";
        UpdateKeyColors();
    }

    private void RegisterKeyUp(Keys keyCode)
    {
        _pressed.Remove(NormalizeKey(keyCode));
        UpdateKeyColors();
    }

    private void InstallKeyboardHook()
    {
        if (_keyboardHook != IntPtr.Zero || IsDisposed) return;
        _keyboardHookCallback ??= KeyboardHookCallback;
        _keyboardHook = SetWindowsHookEx(WhKeyboardLl, _keyboardHookCallback, GetModuleHandle(null), 0);
        if (_keyboardHook == IntPtr.Zero)
            _last.Text = "Не удалось перехватить Win/PrtSc — проверьте запуск приложения.";
    }

    private void UninstallKeyboardHook()
    {
        if (_keyboardHook == IntPtr.Zero) return;
        UnhookWindowsHookEx(_keyboardHook);
        _keyboardHook = IntPtr.Zero;
    }

    private IntPtr KeyboardHookCallback(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0)
        {
            int message = wParam.ToInt32();
            var data = Marshal.PtrToStructure<KeyboardHookData>(lParam);
            Keys? key = data.VirtualKey switch
            {
                VkLWin => Keys.LWin,
                VkRWin => Keys.RWin,
                VkSnapshot => Keys.PrintScreen,
                _ => null
            };

            if (key.HasValue &&
                message is WmKeyDown or WmSysKeyDown or WmKeyUp or WmSysKeyUp)
            {
                bool isDown = message is WmKeyDown or WmSysKeyDown;
                if (!IsDisposed && IsHandleCreated)
                {
                    try
                    {
                        BeginInvoke(() =>
                        {
                            if (isDown)
                            {
                                string name = key.Value is Keys.LWin or Keys.RWin ? "Win" : "PrtSc";
                                RegisterKeyDown(key.Value, name);
                            }
                            else
                            {
                                RegisterKeyUp(key.Value);
                            }
                        });
                    }
                    catch { }
                }

                // В тестовом окне Win не открывает меню «Пуск», PrtSc фиксируется как клавиша.
                return (IntPtr)1;
            }
        }

        return CallNextHookEx(_keyboardHook, code, wParam, lParam);
    }

    private const int WhKeyboardLl = 13;
    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;
    private const int WmSysKeyDown = 0x0104;
    private const int WmSysKeyUp = 0x0105;
    private const uint VkSnapshot = 0x2C;
    private const uint VkLWin = 0x5B;
    private const uint VkRWin = 0x5C;

    private IntPtr _keyboardHook = IntPtr.Zero;
    private LowLevelKeyboardProc? _keyboardHookCallback;

    private delegate IntPtr LowLevelKeyboardProc(int code, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardHookData
    {
        public uint VirtualKey;
        public uint ScanCode;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(
        int hookId, LowLevelKeyboardProc callback, IntPtr moduleHandle, uint threadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hook);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? moduleName);

    private void UpdateKeyColors()
    {
        foreach (var pair in _keyButtons)
        {
            var color = _pressed.Contains(pair.Key)
                ? PressedColor
                : _seen.Contains(pair.Key) ? TestedColor : KeyColor;
            foreach (var button in pair.Value) button.BackColor = color;
        }
    }

    private static Keys NormalizeKey(Keys key) => key switch
    {
        Keys.LShiftKey or Keys.RShiftKey => Keys.ShiftKey,
        Keys.LControlKey or Keys.RControlKey => Keys.ControlKey,
        Keys.LMenu or Keys.RMenu => Keys.Menu,
        Keys.RWin => Keys.LWin,
        _ => key
    };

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
