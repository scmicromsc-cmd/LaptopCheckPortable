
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
    private TemperatureService? _temperatures;
    private Button? _refreshButton;

    private readonly Label _device = ValueLabel();
    private readonly Label _os = ValueLabel();
    private readonly Label _cpu = ValueLabel();
    private readonly Label _ram = ValueLabel();
    private readonly Label _ramModules = ValueLabel();
    private readonly Label _ramSlots = ValueLabel();
    private readonly Label _gpu = ValueLabel();
    private readonly Label _drives = ValueLabel();
    private readonly Label _display = ValueLabel();
    private readonly Label _battery = ValueLabel();
    private readonly Label _wear = ValueLabel();

    private readonly Label _cpuTemp = ValueLabel("Нет данных");
    private readonly Label _gpuTemp = ValueLabel("Нет данных");
    private readonly Label _pchTemp = ValueLabel("Нет данных");
    private readonly Label _diskTemp = ValueLabel("Нет данных");
    private string _lastCpuDiagnostic = "";
    private IReadOnlyList<TemperatureService.TemperatureReading> _lastTemperatureReadings = Array.Empty<TemperatureService.TemperatureReading>();
    private readonly DiskHealthService _diskHealth = new();
    private DateTime _lastDiskTemperatureRead;
    private string _cachedDiskTemperature = "Нет данных";
    private bool _updatingLogScrollBar;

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

    private readonly System.Windows.Forms.Timer _timer = new()
    {
        Interval = 4000
    };

    public MainForm()
    {
        Text = $"сц micro    |    Версия {Application.ProductVersion.Split('+')[0].Split('.')[0]}";
        MinimumSize = new Size(1120, 640);
        var workingArea = Screen.FromPoint(Cursor.Position).WorkingArea;
        Size = new Size(
            Math.Min(1500, Math.Max(1120, workingArea.Width - 32)),
            Math.Min(850, Math.Max(640, workingArea.Height - 32)));
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = BackgroundColor;
        ForeColor = MainText;
        Font = new Font("Segoe UI", 9.5f);

        AppTheme.ApplyWindowChrome(this);
        AppTheme.ApplyDarkScrollBars(_log);
        BuildLayout();

        Shown += async (_, _) => await InitializeAsync();

        _log.TextChanged += (_, _) => UpdateLogScrollBar();
        _log.Resize += (_, _) => UpdateLogScrollBar();

        _timer.Tick += (_, _) => RefreshTemperatures();
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(14),
            BackColor = BackgroundColor
        };

        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 174));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        Controls.Add(root);

        // Верхняя строка
        var header = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = BackgroundColor,
            Margin = new Padding(4)
        };

        var brandFont = new Font("Segoe UI Semibold", 22);
        var brand = new Panel
        {
            Size = new Size(190, 42),
            BackColor = BackgroundColor,
            Anchor = AnchorStyles.Left,
            Margin = Padding.Empty,
            Location = new Point(0, 0)
        };
        brand.Paint += (_, e) =>
        {
            e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            using var format = (StringFormat)StringFormat.GenericTypographic.Clone();
            format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
            using var whiteBrush = new SolidBrush(MainText);
            using var redBrush = new SolidBrush(Color.FromArgb(239, 68, 68));
            float gapPosition = e.Graphics.MeasureString("сц ", brandFont, PointF.Empty, format).Width;
            e.Graphics.DrawString("сц", brandFont, whiteBrush, 0f, 0f, format);
            e.Graphics.DrawString("micro", brandFont, redBrush, gapPosition, 0f, format);
        };

        var headerActions = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = BackgroundColor,
            Padding = Padding.Empty,
            Margin = Padding.Empty
        };

        Button HeaderButton(string caption, int width)
        {
            var button = new Button
            {
                Text = caption,
                Width = width,
                Height = 34,
                FlatStyle = FlatStyle.Flat,
                BackColor = PanelColor,
                ForeColor = MainText,
                Font = new Font("Segoe UI Semibold", 9),
                Cursor = Cursors.Hand,
                TabStop = false,
                Margin = new Padding(0, 0, 8, 0)
            };
            AppTheme.StyleButton(button);
            button.Font = new Font("Segoe UI Semibold", 9);
            return button;
        }

        var deviceManager = HeaderButton("Диспетчер устройств", 194);
        deviceManager.Click += (_, _) => RunWindowsTool("devmgmt.msc", "Диспетчер устройств");

        var diskManagement = HeaderButton("Управление дисками", 184);
        diskManagement.Click += (_, _) => RunWindowsTool("diskmgmt.msc", "Управление дисками");

        var refresh = HeaderButton("Обновить сведения", 184);
        refresh.Margin = Padding.Empty;
        _refreshButton = refresh;
        refresh.Click += async (_, _) => await RefreshSystemInfoAsync();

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
            Padding = Padding.Empty,
            Margin = new Padding(4)
        };

        for (int i = 0; i < 4; i++)
            temps.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 25));

        temps.Controls.Add(MetricCard("Процессор", _cpuTemp), 0, 0);
        temps.Controls.Add(MetricCard("Видеокарта", _gpuTemp), 1, 0);
        temps.Controls.Add(MetricCard("PCH / чипсет", _pchTemp), 2, 0);
        temps.Controls.Add(MetricCard("Накопители", _diskTemp), 3, 0);

        root.Controls.Add(temps, 0, 1);

        // Быстрые тесты
        var testsCard = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = PanelColor,
            Padding = new Padding(4),
            Margin = new Padding(4)
        };

        var testsLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 3,
            BackColor = PanelColor,
            Padding = new Padding(2, 0, 2, 0),
            Margin = Padding.Empty
        };

        for (int i = 0; i < 4; i++)
            testsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));

        // Укладываем заголовок и оба ряда в реальную высоту карточки с учётом DPI и отступов.
        testsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        testsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
        testsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));

        var testsTitle = SectionTitle("Быстрые тесты");
        testsLayout.Controls.Add(testsTitle, 0, 0);
        testsLayout.SetColumnSpan(testsTitle, 4);

        var topTests = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = PanelColor,
            Margin = Padding.Empty
        };
        var keyboardTest = TestButton("keyboard", "Клавиатура", () =>
        {
            using var form = new KeyboardTestForm();
            form.ShowDialog(this);
        });
        var screenTest = TestButton("display", "Экран", () =>
        {
            using var form = new ScreenOverviewForm();
            form.ShowDialog(this);
        });
        var audioTest = TestButton("speaker", "Аудио", () =>
        {
            using var form = new SoundTestForm();
            form.ShowDialog(this);
        });
        topTests.Controls.Add(keyboardTest);
        topTests.Controls.Add(screenTest);
        topTests.Controls.Add(audioTest);

        void AlignTopTests()
        {
            const int gap = 12;
            int available = Math.Max(0, topTests.ClientSize.Width);
            int buttonWidth = Math.Min(230, Math.Max(1, (available - gap * 2) / 3));
            keyboardTest.Width = buttonWidth;
            screenTest.Width = buttonWidth;
            audioTest.Width = buttonWidth;

            int totalWidth = buttonWidth * 3 + gap * 2;
            int startX = Math.Max(0, (available - totalWidth) / 2);
            int y = Math.Max(0, (topTests.ClientSize.Height - keyboardTest.Height) / 2);
            keyboardTest.Location = new Point(startX, y);
            screenTest.Location = new Point(startX + buttonWidth + gap, y);
            audioTest.Location = new Point(startX + (buttonWidth + gap) * 2, y);
        }
        topTests.Resize += (_, _) => AlignTopTests();
        AlignTopTests();

        testsLayout.Controls.Add(topTests, 0, 1);
        testsLayout.SetColumnSpan(topTests, 4);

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
        var smartTest = TestButton("smart", "SMART дисков", () =>
        {
            using var form = new DiskHealthForm(() => _lastTemperatureReadings);
            form.ShowDialog(this);
        });
        bottomTests.Controls.Add(cameraTest);
        bottomTests.Controls.Add(batteryTest);
        var fanTest = TestButton("fan", "Вентиляторы", () =>
        {
            _timer.Stop();
            try
            {
                if (_temperatures is null)
                {
                    ShowInfo("Вентиляторы", "Датчики ещё загружаются. Попробуйте немного позже.");
                    return;
                }
                using var form = new FanTestForm(_temperatures);
                form.ShowDialog(this);
            }
            finally
            {
                RefreshTemperatures();
                _timer.Start();
            }
        });
        bottomTests.Controls.Add(smartTest);
        bottomTests.Controls.Add(fanTest);

        void AlignBottomTests()
        {
            const int gap = 10;
            int available = Math.Max(0, bottomTests.ClientSize.Width);
            int buttonWidth = Math.Min(230, Math.Max(1, (available - gap * 3) / 4));
            cameraTest.Width = buttonWidth;
            batteryTest.Width = buttonWidth;
            smartTest.Width = buttonWidth;
            fanTest.Width = buttonWidth;
            int totalWidth = buttonWidth * 4 + gap * 3;
            int startX = Math.Max(0, (available - totalWidth) / 2);
            int y = Math.Max(0, (bottomTests.ClientSize.Height - cameraTest.Height) / 2);
            cameraTest.Location = new Point(startX, y);
            batteryTest.Location = new Point(startX + buttonWidth + gap, y);
            smartTest.Location = new Point(startX + (buttonWidth + gap) * 2, y);
            fanTest.Location = new Point(startX + (buttonWidth + gap) * 3, y);
        }
        bottomTests.Resize += (_, _) => AlignBottomTests();
        AlignBottomTests();

        testsLayout.Controls.Add(bottomTests, 0, 2);
        testsLayout.SetColumnSpan(bottomTests, 4);

        // Динамики и микрофон объединены в одном окне «Аудио».

        testsCard.Controls.Add(testsLayout);
        root.Controls.Add(testsCard, 0, 2);

        // Нижняя часть: три равных по ширине блока.
        var bottom = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = BackgroundColor,
            Padding = Padding.Empty,
            Margin = new Padding(4)
        };

        for (int i = 0; i < 3; i++)
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333f));

        bottom.Controls.Add(
            InfoCard("Сведения о системе",
                ("Компьютер", _device),
                ("Windows", _os),
                ("Процессор", _cpu),
                ("Оперативная память", _ram),
                ("Модули памяти", _ramModules),
                ("Слоты ОЗУ", _ramSlots)),
            0, 0);

        bottom.Controls.Add(
            InfoCard("Оборудование",
                ("Видеокарта", _gpu),
                ("Накопители", _drives),
                ("Экран", _display),
                ("Аккумулятор", _battery),
                ("Износ батареи", _wear)),
            1, 0);

        var logCard = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = PanelColor,
            Padding = new Padding(14),
            Margin = new Padding(4)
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

        bottom.Controls.Add(logCard, 2, 0);
        root.Controls.Add(bottom, 0, 3);
    }

    private Panel MetricCard(string name, Label value)
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = PanelColor,
            Margin = new Padding(3),
            Padding = new Padding(10)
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
        value.Font = value == _diskTemp
            ? new Font("Segoe UI Semibold", 9.5f)
            : new Font("Segoe UI Semibold", 17);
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
            Margin = new Padding(4),
            Padding = new Padding(10),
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
            value.MaximumSize = new Size(320, 0);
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
        string iconName,
        string title,
        Action action)
    {
        var button = new Button
        {
            Size = new Size(230, 60),
            Anchor = AnchorStyles.None,
            Margin = new Padding(2),
            TabStop = false
        };

        AppTheme.StyleQuickTestButton(button, title, iconName);
        button.Click += (_, _) => action();
        return button;
    }

    private void RunWindowsTool(string command, string title)
    {
        try
        {
            Process.Start(new ProcessStartInfo(command)
            {
                UseShellExecute = true
            });
            Log($"Открыта оснастка Windows: {title}.");
        }
        catch (Exception ex)
        {
            Log($"Не удалось открыть «{title}»: {ex.Message}");
            ShowInfo(title, $"Не удалось открыть оснастку Windows.\n\n{ex.Message}");
        }
    }

    private void UpdateLogScrollBar()
    {
        if (_updatingLogScrollBar || _log.IsDisposed || !_log.IsHandleCreated)
            return;

        _updatingLogScrollBar = true;
        try
        {
            var available = new Size(Math.Max(1, _log.ClientSize.Width - 4), 1000000);
            var measured = TextRenderer.MeasureText(
                _log.Text + " ",
                _log.Font,
                available,
                TextFormatFlags.TextBoxControl | TextFormatFlags.WordBreak);
            var required = measured.Height > _log.ClientSize.Height
                ? ScrollBars.Vertical
                : ScrollBars.None;

            if (_log.ScrollBars != required)
            {
                int selection = _log.SelectionStart;
                _log.ScrollBars = required;
                AppTheme.ApplyDarkScrollBars(_log);
                _log.SelectionStart = Math.Min(selection, _log.TextLength);
                _log.ScrollToCaret();
            }
        }
        finally
        {
            _updatingLogScrollBar = false;
        }
    }

    private async Task InitializeAsync()
    {
        Log("Запуск диагностики. Сведения загружаются в фоновом режиме...");
        var systemTask = Task.Run(() => _system.Read());
        var temperatureTask = Task.Run(() => new TemperatureService());

        var systemLoading = RefreshSystemInfoAsync(systemTask);
        var temperatureLoading = InitializeTemperaturesAsync(temperatureTask);
        await Task.WhenAll(systemLoading, temperatureLoading);
    }

    private async Task InitializeTemperaturesAsync(Task<TemperatureService> temperatureTask)
    {
        try
        {
            _temperatures = await temperatureTask;
            if (IsDisposed || Disposing)
            {
                _temperatures.Dispose();
                _temperatures = null;
                return;
            }

            RefreshTemperatures();
            if (_temperatures.IsAvailable)
            {
                _timer.Start();
                Log("Датчики оборудования готовы.");
            }
            else
            {
                _timer.Stop();
            }
        }
        catch (Exception ex)
        {
            if (!IsDisposed && !Disposing)
                Log("Не удалось запустить датчики: " + ex.Message);
        }
    }

    private async Task RefreshSystemInfoAsync(Task<SystemSnapshot>? existingTask = null)
    {
        if (_refreshButton is not null)
            _refreshButton.Enabled = false;

        try
        {
            var snapshot = await (existingTask ?? Task.Run(() => _system.Read()));
            _device.Text = snapshot.DeviceName;
            _os.Text = snapshot.OperatingSystem;
            _cpu.Text = snapshot.Processor;
            _ram.Text = snapshot.Memory;
            _ramModules.Text = $"{snapshot.MemoryModules} · распаяно: {snapshot.MemorySoldered}";
            _ramSlots.Text = snapshot.MemorySlots;
            _gpu.Text = snapshot.Graphics;
            _drives.Text = snapshot.Drives;
            _display.Text = snapshot.Display;
            _battery.Text = snapshot.Battery;
            _wear.Text = snapshot.BatteryWear;
            Log("Сведения о системе обновлены.");
        }
        catch (Exception ex)
        {
            Log("Не удалось прочитать сведения: " + ex.Message);
        }
        finally
        {
            if (_refreshButton is not null && !_refreshButton.IsDisposed)
                _refreshButton.Enabled = true;
        }
    }

    private void RefreshTemperatures()
    {
        if (_temperatures is null || IsDisposed || Disposing)
            return;

        try
        {
            var values = _temperatures.ReadTemperatures();
            _lastTemperatureReadings = values;

            var cpuSensors = values
                .Where(x => x.Kind.Contains("Cpu", StringComparison.OrdinalIgnoreCase))
                .ToArray();
            var cpuPreferred = cpuSensors.Where(x =>
                x.SensorName.Contains("package", StringComparison.OrdinalIgnoreCase) ||
                x.SensorName.Contains("tctl", StringComparison.OrdinalIgnoreCase) ||
                x.SensorName.Contains("tdie", StringComparison.OrdinalIgnoreCase) ||
                x.SensorName.Contains("die", StringComparison.OrdinalIgnoreCase)).ToArray();
            var cpuCoreMax = cpuSensors.Where(x =>
                x.SensorName.Contains("core max", StringComparison.OrdinalIgnoreCase)).ToArray();
            var cpuCores = cpuSensors.Where(x =>
                x.SensorName.StartsWith("core", StringComparison.OrdinalIgnoreCase)).ToArray();
            var cpu = cpuPreferred.Length > 0 ? cpuPreferred.Select(x => x.Value).ToArray()
                : cpuCoreMax.Length > 0 ? cpuCoreMax.Select(x => x.Value).ToArray()
                : cpuCores.Length > 0 ? cpuCores.Select(x => x.Value).ToArray()
                : cpuSensors.Select(x => x.Value).ToArray();

            var gpu = values
                .Where(x => x.Kind.Contains("Gpu", StringComparison.OrdinalIgnoreCase))
                .Select(x => x.Value).ToArray();

            // Название датчика PCH у разных плат отличается; ищем по всем типам
            // оборудования, но только по явным обозначениям чипсета.
            var pch = values.Where(x =>
                x.SensorName.Contains("PCH", StringComparison.OrdinalIgnoreCase) ||
                x.SensorName.Contains("Chipset", StringComparison.OrdinalIgnoreCase) ||
                x.SensorName.Contains("Southbridge", StringComparison.OrdinalIgnoreCase) ||
                x.SensorName.Contains("Platform Controller Hub", StringComparison.OrdinalIgnoreCase) ||
                x.HardwareName.Contains("PCH", StringComparison.OrdinalIgnoreCase) ||
                x.HardwareName.Contains("Chipset", StringComparison.OrdinalIgnoreCase))
                .Select(x => x.Value).ToArray();

            _cpuTemp.Text = cpu.Length > 0 ? $"{cpu.Max():0} °C" : "Нет данных";
            _gpuTemp.Text = gpu.Length > 0 ? $"{gpu.Max():0} °C" : "Нет данных";
            _pchTemp.Text = pch.Length > 0 ? $"{pch.Max():0} °C" : "Нет данных";
            // Read only the drive's own SMART composite temperature. Cache it for
            // 15 seconds so the four-second UI refresh does not repeatedly query disks.
            if (DateTime.UtcNow - _lastDiskTemperatureRead >= TimeSpan.FromSeconds(15))
            {
                try
                {
                    var disks = _diskHealth.ReadSmartTemperatures();
                    _cachedDiskTemperature = disks.Count > 0
                        ? string.Join(Environment.NewLine,
                            disks.Select((disk, index) => $"SSD {index + 1}: {disk.Temperature} °C"))
                        : "Нет данных";
                }
                catch
                {
                    _cachedDiskTemperature = "Нет данных";
                }
                _lastDiskTemperatureRead = DateTime.UtcNow;
            }
            _diskTemp.Text = _cachedDiskTemperature;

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
        UpdateLogScrollBar();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _timer.Stop();
        _timer.Dispose();
        _temperatures?.Dispose();

        base.OnFormClosed(e);
    }
}
