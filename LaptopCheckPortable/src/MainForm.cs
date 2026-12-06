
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
        ScrollBars = ScrollBars.Vertical,
        Dock = DockStyle.Fill,
        BorderStyle = BorderStyle.None,
        BackColor = PanelColor,
        ForeColor = SecondaryText,
        Font = new Font("Consolas", 9),
        WordWrap = true
    };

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
            RowCount = 4,
            Padding = new Padding(22),
            BackColor = BackgroundColor
        };

        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 112));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 160));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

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
            Margin = new Padding(-4, 0, 0, 0),
            TextAlign = ContentAlignment.MiddleCenter
        });

        var refresh = new Button
        {
            Text = "Обновить сведения",
            Dock = DockStyle.Right,
            Width = 158,
            Height = 34,
            FlatStyle = FlatStyle.Flat,
            BackColor = PanelColor,
            ForeColor = MainText,
            Font = new Font("Segoe UI Semibold", 9),
            Cursor = Cursors.Hand,
            TabStop = false
        };

        AppTheme.StyleButton(refresh);
        refresh.Font = new Font("Segoe UI Semibold", 9);

        refresh.Click += (_, _) => RefreshAll();

        header.Controls.Add(refresh);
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
            Padding = new Padding(14),
            Margin = new Padding(0, 5, 0, 5)
        };

        var testsLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 3,
            BackColor = PanelColor,
            Padding = new Padding(2, 0, 2, 0)
        };

        for (int i = 0; i < 3; i++)
            testsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333f));

        testsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        testsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        testsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

        var testsTitle = SectionTitle("Быстрые тесты");
        testsLayout.Controls.Add(testsTitle, 0, 0);
        testsLayout.SetColumnSpan(testsTitle, 3);

        testsLayout.Controls.Add(TestButton("\uE765", "Клавиатура", () =>
        {
            using var form = new KeyboardTestForm();
            form.ShowDialog(this);
        }), 0, 1);

        testsLayout.Controls.Add(TestButton("\uE7F4", "Экран", () =>
        {
            using var form = new ScreenTestForm();
            form.ShowDialog(this);
        }), 1, 1);

        testsLayout.Controls.Add(TestButton("\uE767", "Аудио", () =>
        {
            using var form = new SoundTestForm();
            form.ShowDialog(this);
        }), 2, 1);

        testsLayout.Controls.Add(TestButton("\uE722", "Камера", () =>
        {
            using var form = new CameraTestForm();
            form.ShowDialog(this);
        }), 0, 2);

        testsLayout.Controls.Add(TestButton("\uE83F", "Аккумулятор", () =>
        {
            using var form = new BatteryTestForm();
            form.ShowDialog(this);
        }), 1, 2);

        // Динамики и микрофон объединены в одном окне «Аудио».

        testsCard.Controls.Add(testsLayout);
        root.Controls.Add(testsCard, 0, 2);

        // Нижняя часть: информация и журнал
        var bottom = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = BackgroundColor,
            Padding = new Padding(0, 5, 0, 0)
        };

        bottom.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 58));
        bottom.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 42));

        var info = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = BackgroundColor
        };

        info.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 50));
        info.ColumnStyles.Add(
            new ColumnStyle(SizeType.Percent, 50));

        info.Controls.Add(
            InfoCard("Сведения о системе",
                ("Компьютер", _device),
                ("Windows", _os),
                ("Процессор", _cpu),
                ("Оперативная память", _ram)),
            0, 0);

        info.Controls.Add(
            InfoCard("Оборудование",
                ("Видеокарта", _gpu),
                ("Накопители", _drives),
                ("Экран", _display),
                ("Аккумулятор", _battery),
                ("Износ батареи", _wear)),
            1, 0);

        bottom.Controls.Add(info, 0, 0);

        var logCard = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = PanelColor,
            Padding = new Padding(14),
            Margin = new Padding(8, 0, 0, 0)
        };

        var logTitle = new Label
        {
            Text = "Состояние диагностики",
            Dock = DockStyle.Top,
            Height = 30,
            Font = new Font("Segoe UI Semibold", 11),
            ForeColor = MainText,
            TextAlign = ContentAlignment.MiddleLeft
        };

        logCard.Controls.Add(_log);
        logCard.Controls.Add(logTitle);

        bottom.Controls.Add(logCard, 1, 0);
        root.Controls.Add(bottom, 0, 3);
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

    private static Panel InfoCard(
        string title,
        params (string Name, Label Value)[] rows)
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = PanelColor,
            Margin = new Padding(0, 0, 7, 0),
            Padding = new Padding(12),
            AutoScroll = true
        };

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
            new ColumnStyle(SizeType.Absolute, 112));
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
                MaximumSize = new Size(108, 0),
                Margin = new Padding(0, 5, 5, 7),
                TextAlign = ContentAlignment.TopLeft
            };

            var value = rows[i].Value;
            value.Dock = DockStyle.None;
            value.AutoSize = true;
            value.AutoEllipsis = false;
            value.MaximumSize = new Size(260, 0);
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

    private static Button TestButton(
        string glyph,
        string title,
        Action action)
    {
        var button = new Button
        {
            Text = "",
            AccessibleName = title,
            Size = new Size(168, 38),
            Anchor = AnchorStyles.None,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(35, 47, 65),
            ForeColor = MainText,
            Margin = new Padding(3, 3, 3, 3),
            Cursor = Cursors.Hand,
            TabStop = false,
            UseVisualStyleBackColor = false
        };

        AppTheme.StyleButton(button);
        button.FlatAppearance.BorderColor = Color.FromArgb(91, 112, 139);
        button.FlatAppearance.MouseDownBackColor = Color.FromArgb(37, 99, 235);

        button.Paint += (_, e) =>
        {
            var bounds = button.ClientRectangle;
            using var iconFont = new Font("Segoe MDL2 Assets", 13.5f, FontStyle.Regular, GraphicsUnit.Point);
            using var titleFont = new Font("Segoe UI Semibold", 9f, FontStyle.Regular, GraphicsUnit.Point);
            using var format = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            };
            var titleSize = e.Graphics.MeasureString(title, titleFont);
            const float iconWidth = 16f;
            const float spacing = 6f;
            var totalWidth = titleSize.Width + spacing + iconWidth;
            var startX = Math.Max(5f, (bounds.Width - totalWidth) / 2f);
            var centerY = bounds.Height / 2f;
            e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            using var iconBrush = new SolidBrush(Color.FromArgb(112, 178, 255));
            using var titleBrush = new SolidBrush(MainText);
            e.Graphics.DrawString(title, titleFont, titleBrush,
                new RectangleF(startX, centerY - titleSize.Height / 2f,
                    titleSize.Width + 4f, titleSize.Height + 2f), format);
            e.Graphics.DrawString(glyph, iconFont, iconBrush,
                new RectangleF(startX + titleSize.Width + spacing, centerY - 13f,
                    iconWidth, 26f), format);
        };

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
        _log.AppendText(
            $"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _timer.Stop();
        _timer.Dispose();
        _temperatures.Dispose();

        base.OnFormClosed(e);
    }
}
