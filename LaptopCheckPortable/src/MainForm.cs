
using LaptopCheck.Models;
using LaptopCheck.Services;
using System.Diagnostics;

namespace LaptopCheck;

public sealed class MainForm : Form
{
    private static readonly Color BackgroundColor = AppTheme.WindowBackground;
    private static readonly Color PanelColor = AppTheme.Surface;
    private static readonly Color MainText = AppTheme.PrimaryText;
    private static readonly Color SecondaryText = AppTheme.SecondaryText;

    private readonly SystemInfoService _system = new();
    private readonly TemperatureService _temperatures = new();

    private readonly Label _device = ValueLabel();
    private readonly Label _os = ValueLabel();
    private readonly Label _cpu = ValueLabel();
    private readonly Label _ram = ValueLabel();
    private readonly Label _gpu = ValueLabel();
    private readonly Label _drives = ValueLabel();
    private readonly Label _display = ValueLabel();
    private readonly Label _battery = ValueLabel();
    private readonly Label _wear = ValueLabel();

    private readonly Label _cpuTemp = ValueLabel("Нет данных");
    private readonly Label _gpuTemp = ValueLabel("Нет данных");
    private readonly Label _diskTemp = ValueLabel("Нет данных");
    private readonly Label _tempNote = ValueLabel("Опрос...");
    private string _lastCpuDiagnostic = "";

    private readonly TextBox _log = new()
    {
        Multiline = true,
        ReadOnly = true,
        ScrollBars = ScrollBars.None,
        Dock = DockStyle.Fill,
        BorderStyle = BorderStyle.None,
        BackColor = PanelColor,
        ForeColor = SecondaryText,
        Font = new Font("Consolas", 9),
        WordWrap = true
    };

    private readonly VScrollBar _logScroll = new()
    {
        Dock = DockStyle.Right, Width = 8, Visible = false,
        Minimum = 0, Maximum = 0, SmallChange = 1, LargeChange = 1,
        TabStop = false
    };

    private bool _syncingLogScroll;

    private readonly System.Windows.Forms.Timer _timer = new()
    {
        Interval = 4000
    };

    public MainForm()
    {
        Text = "сц micro";
        MinimumSize = new Size(980, 700);
        Size = new Size(1180, 820);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = BackgroundColor;
        ForeColor = MainText;
        Font = new Font("Segoe UI", 9.5f);

        Directory.CreateDirectory(
            Path.Combine(AppContext.BaseDirectory, "Reports"));

        AppTheme.ApplyWindowChrome(this);
        AppTheme.ApplyDarkScrollBars(_log);
        BuildLayout();
        RefreshAll();

        _timer.Tick += (_, _) => RefreshTemperatures();
        _timer.Start();
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Padding = new Padding(18),
            BackColor = BackgroundColor
        };

        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 112));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 152));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));

        Controls.Add(root);

        // Верхняя строка
        var header = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = BackgroundColor
        };

        var brand = new FlowLayoutPanel
        {
            AutoSize = true,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = BackgroundColor,
            Anchor = AnchorStyles.Left,
            Margin = Padding.Empty,
            Location = new Point(0, 0)
        };
        brand.Controls.Add(new Label
        {
            Text = "сц",
            AutoSize = true,
            ForeColor = MainText,
            Font = new Font("Segoe UI Semibold", 22),
            Margin = Padding.Empty,
            TextAlign = ContentAlignment.MiddleCenter
        });
        brand.Controls.Add(new Label
        {
            Text = "micro",
            AutoSize = true,
            ForeColor = Color.FromArgb(239, 68, 68),
            Font = new Font("Segoe UI Semibold", 22),
            Margin = new Padding(-7, 0, 0, 0),
            TextAlign = ContentAlignment.MiddleCenter
        });
        var headerActions = new FlowLayoutPanel
        {
            Dock = DockStyle.Right, AutoSize = true, WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = BackgroundColor, Padding = new Padding(0, 9, 0, 0),
            Margin = Padding.Empty
        };

        var deviceManager = HeaderActionButton("Диспетчер устройств", 150);
        deviceManager.Click += (_, _) => LaunchWindowsTool("devmgmt.msc", "Диспетчер устройств");
        var diskManagement = HeaderActionButton("Управление дисками", 150);
        diskManagement.Click += (_, _) => LaunchWindowsTool("diskmgmt.msc", "Управление дисками");
        var refresh = HeaderActionButton("Обновить сведения", 158);
        refresh.Click += (_, _) => RefreshAll();

        headerActions.Controls.Add(deviceManager);
        headerActions.Controls.Add(diskManagement);
        headerActions.Controls.Add(refresh);
        header.Controls.Add(headerActions);
        header.Controls.Add(brand);
        void AlignBrand()
        {
            brand.Location = new Point(
                0,
                Math.Max(0, (header.ClientSize.Height - brand.Height) / 2));
        }
        brand.SizeChanged += (_, _) => AlignBrand();
        header.Resize += (_, _) => AlignBrand();
        AlignBrand();

        root.Controls.Add(header, 0, 0);

        // Температуры
        var temps = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            BackColor = BackgroundColor,
            Padding = new Padding(0, 5, 0, 5)
        };

        for (int i = 0; i < 4; i++)
            temps.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 25));

        temps.Controls.Add(MetricCard("Процессор", _cpuTemp), 0, 0);
        temps.Controls.Add(MetricCard("Видеокарта", _gpuTemp), 1, 0);
        temps.Controls.Add(MetricCard("Накопитель", _diskTemp), 2, 0);
        temps.Controls.Add(MetricCard("Датчики", _tempNote), 3, 0);

        root.Controls.Add(temps, 0, 1);

        // Быстрые тесты
        var testsCard = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = PanelColor,
            Padding = new Padding(12),
            Margin = new Padding(0, 5, 0, 5)
        };

        var testsLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 3,
            BackColor = PanelColor,
            Padding = new Padding(2, 0, 2, 0),
            Margin = Padding.Empty
        };

        for (int i = 0; i < 3; i++)
            testsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333f));

        testsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        testsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        testsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));

        var testsTitle = SectionTitle("Быстрые тесты");
        testsLayout.Controls.Add(testsTitle, 0, 0);
        testsLayout.SetColumnSpan(testsTitle, 3);

        testsLayout.Controls.Add(TestButton("keyboard", "Клавиатура", () =>
        {
            using var form = new KeyboardTestForm();
            form.ShowDialog(this);
        }), 0, 1);

        testsLayout.Controls.Add(TestButton("display", "Экран", () =>
        {
            using var form = new ScreenTestForm();
            form.ShowDialog(this);
        }), 1, 1);

        testsLayout.Controls.Add(TestButton("audio", "Аудио", () =>
        {
            using var form = new SoundTestForm();
            form.ShowDialog(this);
        }), 2, 1);

        var bottomTests = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = PanelColor,
            Margin = Padding.Empty
        };
        var cameraTest = TestButton("camera", "Камера", () =>
        {
            using var form = new CameraTestForm();
            form.ShowDialog(this);
        });
        var batteryTest = TestButton("battery", "Аккумулятор", () =>
        {
            using var form = new BatteryTestForm();
            form.ShowDialog(this);
        });
        bottomTests.Controls.Add(cameraTest);
        bottomTests.Controls.Add(batteryTest);

        void AlignBottomTests()
        {
            int gap = 18;
            int totalWidth = cameraTest.Width + batteryTest.Width + gap;
            int startX = Math.Max(0, (bottomTests.ClientSize.Width - totalWidth) / 2);
            int y = Math.Max(0, (bottomTests.ClientSize.Height - cameraTest.Height) / 2);
            cameraTest.Location = new Point(startX, y);
            batteryTest.Location = new Point(startX + cameraTest.Width + gap, y);
        }
        bottomTests.Resize += (_, _) => AlignBottomTests();
        AlignBottomTests();

        testsLayout.Controls.Add(bottomTests, 0, 2);
        testsLayout.SetColumnSpan(bottomTests, 3);

        // Динамики и микрофон объединены в одном окне «Аудио».

        testsCard.Controls.Add(testsLayout);
        root.Controls.Add(testsCard, 0, 2);

        // Нижняя часть: три одинаковые по геометрии карточки
        var bottom = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1,
            BackColor = BackgroundColor, Padding = new Padding(0, 5, 0, 0)
        };
        for (int i = 0; i < 3; i++)
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333f));

        bottom.Controls.Add(InfoCard("Сведения о системе",
            ("Компьютер", _device), ("Windows", _os),
            ("Процессор", _cpu), ("Оперативная память", _ram)), 0, 0);

        bottom.Controls.Add(InfoCard("Оборудование",
            ("Видеокарта", _gpu), ("Накопители", _drives),
            ("Экран", _display), ("Аккумулятор", _battery),
            ("Износ батареи", _wear)), 1, 0);

        var logCard = CreateBottomCard();
        var logTitle = new Label
        {
            Text = "Состояние диагностики", Dock = DockStyle.Top, Height = 30,
            Font = new Font("Segoe UI Semibold", 10), ForeColor = MainText,
            TextAlign = ContentAlignment.MiddleLeft
        };

        _log.Margin = Padding.Empty;
        _log.TextChanged += (_, _) => SyncLogScroll();
        _log.Resize += (_, _) => SyncLogScroll();
        _log.MouseWheel += (_, _) => BeginInvoke(new Action(() => SyncLogScroll()));
        _logScroll.ValueChanged += (_, _) => ScrollLogTo(_logScroll.Value);
        logCard.Controls.Add(_log);
        logCard.Controls.Add(_logScroll);
        logCard.Controls.Add(logTitle);
        AppTheme.ApplyDarkScrollBars(_logScroll);

        bottom.Controls.Add(logCard, 2, 0);
        root.Controls.Add(bottom, 0, 3);

        var footer = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = BackgroundColor,
            Margin = Padding.Empty
        };
        var assemblyVersion = typeof(MainForm).Assembly.GetName().Version;
        var shortVersion = assemblyVersion is null
            ? "v0.1.0 · x64"
            : $"v{assemblyVersion.Major}.{assemblyVersion.Minor}.{Math.Max(0, assemblyVersion.Build)} · x64";
        var versionLabel = new Label
        {
            Text = shortVersion,
            Dock = DockStyle.Right,
            Width = 120,
            ForeColor = SecondaryText,
            Font = new Font("Segoe UI", 8.5f),
            TextAlign = ContentAlignment.MiddleRight
        };
        footer.Controls.Add(versionLabel);
        root.Controls.Add(footer, 0, 4);
    }

    private static Panel MetricCard(string name, Label value)
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = PanelColor,
            Margin = new Padding(0, 0, 8, 0),
            Padding = new Padding(12)
        };

        var heading = new Label
        {
            Text = name,
            Dock = DockStyle.Top,
            Height = 23,
            ForeColor = SecondaryText,
            Font = new Font("Segoe UI", 9)
        };

        value.Dock = DockStyle.Fill;
        value.Font = new Font("Segoe UI Semibold", 17);
        value.ForeColor = MainText;
        value.TextAlign = ContentAlignment.MiddleLeft;
        value.AutoEllipsis = true;

        panel.Controls.Add(value);
        panel.Controls.Add(heading);

        return panel;
    }

    private static Panel CreateBottomCard()
    {
        return new Panel
        {
            Dock = DockStyle.Fill, BackColor = PanelColor,
            Margin = new Padding(6), Padding = new Padding(14),
            BorderStyle = BorderStyle.FixedSingle
        };
    }

    private static Panel InfoCard(
        string title,
        params (string Name, Label Value)[] rows)
    {
        var panel = CreateBottomCard();
        panel.AutoScroll = true;

        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = rows.Length + 1,
            BackColor = PanelColor,
            Margin = Padding.Empty
        };

        table.ColumnStyles.Add(
            new ColumnStyle(SizeType.Absolute, 100));
        table.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 100));

        table.RowStyles.Add(
            new RowStyle(SizeType.Absolute, 30));

        var heading = new Label
        {
            Text = title,
            Font = new Font("Segoe UI Semibold", 10),
            ForeColor = MainText,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };

        table.Controls.Add(heading, 0, 0);
        table.SetColumnSpan(heading, 2);

        for (int i = 0; i < rows.Length; i++)
        {
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var name = new Label
            {
                Text = rows[i].Name,
                ForeColor = SecondaryText,
                AutoSize = true,
                MaximumSize = new Size(96, 0),
                Margin = new Padding(0, 5, 5, 7),
                TextAlign = ContentAlignment.TopLeft
            };

            var value = rows[i].Value;
            value.Dock = DockStyle.None;
            value.AutoSize = true;
            value.AutoEllipsis = false;
            value.MaximumSize = new Size(175, 0);
            value.Font = new Font("Segoe UI", 8.5f);
            value.ForeColor = MainText;
            value.Margin = new Padding(0, 5, 0, 7);
            value.TextAlign = ContentAlignment.TopLeft;

            table.Controls.Add(name, 0, i + 1);
            table.Controls.Add(value, 1, i + 1);
        }

        AppTheme.ApplyDarkScrollBars(panel);
        panel.Controls.Add(table);
        return panel;
    }

    private static Label SectionTitle(string text)
    {
        return new Label
        {
            Text = text,
            Font = new Font("Segoe UI Semibold", 11),
            ForeColor = MainText,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 5)
        };
    }

    private static Label ValueLabel(string text = "")
    {
        return new Label
        {
            Text = text,
            AutoSize = false,
            ForeColor = MainText,
            TextAlign = ContentAlignment.MiddleLeft
        };
    }

    private static Button HeaderActionButton(string title, int width)
    {
        var button = new Button
        {
            Text = title, Width = width, Height = 36,
            Margin = new Padding(0, 0, 8, 0), TabStop = false
        };
        AppTheme.StyleButton(button);
        button.Font = new Font("Segoe UI Semibold", 8.5f);
        return button;
    }

    private void LaunchWindowsTool(string command, string displayName)
    {
        try
        {
            Process.Start(new ProcessStartInfo(command) { UseShellExecute = true });
            Log($"Открыт инструмент Windows: {displayName}.");
        }
        catch (Exception ex)
        {
            Log($"Не удалось открыть «{displayName}»: {ex.Message}");
            ShowInfo(displayName, "Не удалось запустить инструмент Windows. Подробности записаны в журнале.");
        }
    }

    private static Button TestButton(
        string iconName,
        string title,
        Action action)
    {
        var button = new Button
        {
            Size = new Size(176, 42),
            Anchor = AnchorStyles.None,
            Margin = new Padding(2),
            TabStop = false
        };

        AppTheme.StyleQuickTestButton(button, title, iconName);
        button.Click += (_, _) => action();
        return button;
    }

    private void RefreshAll()
    {
        try
        {
            var s = _system.Read();

            _device.Text = s.DeviceName;
            _os.Text = s.OperatingSystem;
            _cpu.Text = s.Processor;
            _ram.Text = s.Memory;
            _gpu.Text = s.Graphics;
            _drives.Text = s.Drives;
            _display.Text = s.Display;
            _battery.Text = s.Battery;
            _wear.Text = s.BatteryWear;

            Log("Сведения о системе обновлены.");
        }
        catch (Exception ex)
        {
            Log("Не удалось прочитать сведения: " + ex.Message);
        }

        RefreshTemperatures();
    }

    private void RefreshTemperatures()
    {
        try
        {
            var values = _temperatures.ReadTemperatures();

            var cpu = values
                .Where(x => x.Kind.Contains(
                    "Cpu", StringComparison.OrdinalIgnoreCase))
                .Select(x => x.Value)
                .ToArray();

            var gpu = values
                .Where(x => x.Kind.Contains(
                    "Gpu", StringComparison.OrdinalIgnoreCase))
                .Select(x => x.Value)
                .ToArray();

            var disk = values
                .Where(x =>
                    x.Kind.Contains("Storage", StringComparison.OrdinalIgnoreCase) ||
                    x.Kind.Contains("Nvme", StringComparison.OrdinalIgnoreCase))
                .Select(x => x.Value)
                .ToArray();

            _cpuTemp.Text = cpu.Length > 0
                ? $"{cpu.Max():0} °C"
                : "Нет данных";

            _gpuTemp.Text = gpu.Length > 0
                ? $"{gpu.Max():0} °C"
                : "Нет данных";

            _diskTemp.Text = disk.Length > 0
                ? $"{disk.Max():0} °C"
                : "Нет данных";

            _tempNote.Text = values.Count > 0
                ? $"Доступно: {values.Count}"
                : "Не обнаружены";

            if (cpu.Length == 0)
            {
                var diagnostic = _temperatures.DiagnosticSummary;
                if (!string.IsNullOrWhiteSpace(diagnostic) &&
                    !string.Equals(diagnostic, _lastCpuDiagnostic, StringComparison.Ordinal))
                {
                    Log("Диагностика датчиков: " + diagnostic);
                    _lastCpuDiagnostic = diagnostic;
                }
            }
            else
            {
                _lastCpuDiagnostic = "";
            }

        }
        catch (Exception ex)
        {
            _tempNote.Text = "Ошибка опроса";
            Log("Ошибка чтения датчиков: " + ex.Message);
        }
    }

    private void RunBatteryReport()
    {
        try
        {
            var path = Path.Combine(
                AppContext.BaseDirectory,
                "Reports",
                "Отчёт-батареи.html");

            var psi = new ProcessStartInfo(
                "powercfg",
                $"/batteryreport /output \"{path}\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = Process.Start(psi);
            process?.WaitForExit(10000);

            if (File.Exists(path))
            {
                Log("Создан отчёт батареи: " + path);

                Process.Start(new ProcessStartInfo(path)
                {
                    UseShellExecute = true
                });
            }
            else
            {
                Log("Windows не смогла сформировать отчёт батареи.");
            }
        }
        catch (Exception ex)
        {
            Log("Ошибка отчёта батареи: " + ex.Message);
        }
    }

    private void ShowInfo(string title, string message)
    {
        MessageBox.Show(
            this,
            message,
            title,
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    private void Log(string message)
    {
        _log.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
        SyncLogScroll(scrollToEnd: true);
    }

    private void SyncLogScroll(bool scrollToEnd = false)
    {
        if (_log.IsDisposed || _logScroll.IsDisposed || !_log.IsHandleCreated) return;
        int lineCount = Math.Max(1, _log.GetLineFromCharIndex(_log.TextLength) + 1);
        int visibleLines = Math.Max(1, _log.ClientSize.Height / Math.Max(1, _log.Font.Height));
        int maxFirstLine = Math.Max(0, lineCount - visibleLines);
        int firstChar = _log.GetCharIndexFromPosition(new Point(1, 1));
        int currentFirstLine = firstChar >= 0 ? _log.GetLineFromCharIndex(firstChar) : maxFirstLine;

        _syncingLogScroll = true;
        try
        {
            _logScroll.Visible = maxFirstLine > 0;
            _logScroll.Minimum = 0;
            _logScroll.SmallChange = 1;
            _logScroll.LargeChange = Math.Min(visibleLines, Math.Max(1, lineCount));
            _logScroll.Maximum = Math.Max(0, lineCount - 1);
            int effectiveMax = Math.Max(0, _logScroll.Maximum - _logScroll.LargeChange + 1);
            int target = scrollToEnd ? maxFirstLine : Math.Clamp(currentFirstLine, 0, maxFirstLine);
            _logScroll.Value = Math.Clamp(target, 0, effectiveMax);
        }
        finally { _syncingLogScroll = false; }
    }

    private void ScrollLogTo(int firstLine)
    {
        if (_syncingLogScroll || _log.IsDisposed) return;
        int lastVisualLine = Math.Max(0, _log.GetLineFromCharIndex(_log.TextLength));
        int line = Math.Clamp(firstLine, 0, lastVisualLine);
        int charIndex = _log.GetFirstCharIndexFromLine(line);
        if (charIndex < 0) return;
        _log.SelectionStart = charIndex;
        _log.SelectionLength = 0;
        _log.ScrollToCaret();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _timer.Stop();
        _timer.Dispose();
        _temperatures.Dispose();

        base.OnFormClosed(e);
    }
}
