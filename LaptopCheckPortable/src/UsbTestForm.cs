using System.Management;

namespace LaptopCheck;

public sealed class UsbTestForm : Form
{
    private sealed record UsbDevice(string Id, string Name, string Category, string Manufacturer, string Status, int ErrorCode);
    private sealed record UsbController(string Name, string Status);

    private readonly FlowLayoutPanel _devices = new()
    {
        Dock = DockStyle.Fill,
        FlowDirection = FlowDirection.TopDown,
        WrapContents = false,
        AutoScroll = true,
        BackColor = AppTheme.WindowBackground,
        Padding = new Padding(2)
    };

    private readonly Label _deviceCount = ValueLabel();
    private readonly Label _controllerCount = ValueLabel();
    private readonly Label _overall = ValueLabel();
    private readonly Label _controllerInfo = ValueLabel();
    private readonly ListBox _events = new()
    {
        Dock = DockStyle.Fill,
        BackColor = AppTheme.Surface,
        ForeColor = AppTheme.PrimaryText,
        BorderStyle = BorderStyle.None,
        IntegralHeight = false,
        Font = new Font("Segoe UI", 9)
    };
    private readonly Label _monitoring = ValueLabel("Мониторинг активен");
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 4000 };
    private readonly HashSet<string> _previousIds = new(StringComparer.OrdinalIgnoreCase);
    private int _refreshing;
    private bool _firstLoad;

    public UsbTestForm()
    {
        Text = "сц micro — USB";
        Size = new Size(980, 720);
        MinimumSize = new Size(760, 560);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = AppTheme.WindowBackground;
        ForeColor = AppTheme.PrimaryText;
        Font = new Font("Segoe UI", 9.5f);
        AutoScaleMode = AutoScaleMode.Dpi;
        AppTheme.ApplyWindowChrome(this);

        BuildLayout();
        Shown += async (_, _) => await RefreshDevicesAsync();
        _timer.Tick += async (_, _) => await RefreshDevicesAsync();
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
            BackColor = AppTheme.WindowBackground
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 88));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 156));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        Controls.Add(root);

        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            BackColor = AppTheme.WindowBackground,
            Margin = Padding.Empty
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.Controls.Add(new Label
        {
            Text = "USB — проверка портов и устройств",
            Dock = DockStyle.Fill,
            ForeColor = AppTheme.PrimaryText,
            Font = new Font("Segoe UI Semibold", 17),
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);
        header.Controls.Add(_monitoring, 1, 0);
        header.SetRowSpan(_monitoring, 2);
        header.Controls.Add(new Label
        {
            Text = "Обнаружение подключённых устройств и контроль их состояния",
            Dock = DockStyle.Fill,
            ForeColor = AppTheme.SecondaryText,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 1);
        root.Controls.Add(header, 0, 0);

        var metrics = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = AppTheme.Surface,
            Padding = new Padding(10),
            Margin = new Padding(0, 4, 0, 8)
        };
        for (int i = 0; i < 3; i++)
            metrics.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333f));
        metrics.Controls.Add(Metric("USB-устройства", _deviceCount, 0), 0, 0);
        metrics.Controls.Add(Metric("USB-контроллеры", _controllerCount, 1), 1, 0);
        metrics.Controls.Add(Metric("Общее состояние", _overall, 2), 2, 0);
        root.Controls.Add(metrics, 0, 1);

        var devicePanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Surface,
            Padding = new Padding(12),
            Margin = new Padding(0, 0, 0, 8)
        };
        var deviceTitle = new Label
        {
            Text = "Подключённые устройства",
            Dock = DockStyle.Top,
            Height = 34,
            ForeColor = AppTheme.PrimaryText,
            Font = new Font("Segoe UI Semibold", 12),
            TextAlign = ContentAlignment.MiddleLeft
        };
        devicePanel.Controls.Add(_devices);
        devicePanel.Controls.Add(deviceTitle);
        root.Controls.Add(devicePanel, 0, 2);

        var details = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppTheme.WindowBackground,
            Margin = Padding.Empty
        };
        details.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56));
        details.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
        details.Controls.Add(InfoPanel("События подключения", _events), 0, 0);
        details.Controls.Add(InfoPanel("Информация о контроллерах", _controllerInfo), 1, 0);
        root.Controls.Add(details, 0, 3);

        var footer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppTheme.WindowBackground
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var refresh = new Button
        {
            Text = "Обновить список устройств",
            Size = new Size(230, 38),
            Anchor = AnchorStyles.Left
        };
        AppTheme.StyleButton(refresh);
        refresh.Click += async (_, _) => await RefreshDevicesAsync();
        footer.Controls.Add(refresh, 0, 0);
        footer.Controls.Add(new Label
        {
            Text = "Подключите или отключите USB-устройство — список обновится автоматически.",
            Dock = DockStyle.Fill,
            ForeColor = AppTheme.SecondaryText,
            TextAlign = ContentAlignment.MiddleCenter,
            Padding = new Padding(12, 0, 0, 0)
        }, 1, 0);
        root.Controls.Add(footer, 0, 4);
    }

    private static Label ValueLabel(string text = "") => new()
    {
        Text = text,
        Dock = DockStyle.Fill,
        ForeColor = AppTheme.PrimaryText,
        TextAlign = ContentAlignment.MiddleCenter,
        AutoEllipsis = true
    };

    private static Control Metric(string caption, Label value, int index)
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.Surface, Padding = new Padding(4) };
        panel.Controls.Add(value);
        panel.Controls.Add(new Label
        {
            Text = caption,
            Dock = DockStyle.Top,
            Height = 24,
            ForeColor = AppTheme.SecondaryText,
            TextAlign = ContentAlignment.MiddleCenter
        });
        value.Font = new Font("Segoe UI Semibold", 17);
        return panel;
    }

    private static Control InfoPanel(string title, Control content)
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Surface,
            Padding = new Padding(12),
            Margin = new Padding(3)
        };
        panel.Controls.Add(content);
        panel.Controls.Add(new Label
        {
            Text = title,
            Dock = DockStyle.Top,
            Height = 30,
            ForeColor = AppTheme.PrimaryText,
            Font = new Font("Segoe UI Semibold", 11),
            TextAlign = ContentAlignment.MiddleLeft
        });
        return panel;
    }

    private async Task RefreshDevicesAsync()
    {
        if (IsDisposed || Interlocked.Exchange(ref _refreshing, 1) != 0)
            return;

        try
        {
            var snapshot = await Task.Run(ReadSnapshot);
            if (IsDisposed || !IsHandleCreated)
                return;

            var currentIds = snapshot.Devices.Select(x => x.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (_firstLoad)
            {
                foreach (var id in currentIds.Except(_previousIds, StringComparer.OrdinalIgnoreCase))
                {
                    var device = snapshot.Devices.First(x => x.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
                    AddEvent($"Подключено: {device.Name}");
                }
                foreach (var id in _previousIds.Except(currentIds, StringComparer.OrdinalIgnoreCase))
                    AddEvent($"Устройство отключено: {id}");
            }
            else
            {
                AddEvent("Список USB-устройств получен.");
                _firstLoad = true;
            }

            _previousIds.Clear();
            _previousIds.UnionWith(currentIds);
            RenderDevices(snapshot.Devices);
            _deviceCount.Text = snapshot.Devices.Count.ToString();
            _controllerCount.Text = snapshot.Controllers.Count.ToString();
            bool hasErrors = snapshot.Devices.Any(x => x.ErrorCode != 0) ||
                             snapshot.Controllers.Any(x => !x.Status.Equals("OK", StringComparison.OrdinalIgnoreCase));
            _overall.Text = hasErrors ? "Есть замечания" : "Всё в порядке";
            _overall.ForeColor = hasErrors ? Color.FromArgb(248, 113, 113) : Color.FromArgb(74, 222, 128);
            _controllerInfo.Text = snapshot.Controllers.Count == 0
                ? "Сведения о контроллерах недоступны."
                : string.Join(Environment.NewLine, snapshot.Controllers.Select(x => $"{x.Name} — {StatusText(x.Status)}"));
            _monitoring.Text = "● Мониторинг активен";
        }
        catch (Exception ex)
        {
            _monitoring.Text = "Мониторинг: ошибка опроса";
            AddEvent("Ошибка чтения USB: " + ex.Message);
        }
        finally
        {
            Interlocked.Exchange(ref _refreshing, 0);
        }
    }

    private static (List<UsbDevice> Devices, List<UsbController> Controllers) ReadSnapshot()
    {
        var devices = new List<UsbDevice>();
        using (var searcher = new ManagementObjectSearcher(
            "SELECT Name, PNPClass, PNPDeviceID, Manufacturer, Status, ConfigManagerErrorCode FROM Win32_PnPEntity"))
        using (var results = searcher.Get())
        {
            foreach (ManagementObject item in results)
            {
                using (item)
                {
                    var id = Convert.ToString(item["PNPDeviceID"]) ?? "";
                    if (!(id.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase) ||
                          id.StartsWith("USBSTOR\\", StringComparison.OrdinalIgnoreCase)))
                        continue;

                    var name = Convert.ToString(item["Name"])?.Trim();
                    if (string.IsNullOrWhiteSpace(name))
                        name = "USB-устройство";
                    if (name.Contains("Root Hub", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("Host Controller", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var deviceClass = Convert.ToString(item["PNPClass"]) ?? "";
                    if (deviceClass.Equals("USB", StringComparison.OrdinalIgnoreCase) &&
                        name.Contains("Composite", StringComparison.OrdinalIgnoreCase))
                        continue;

                    int errorCode = 0;
                    try { errorCode = Convert.ToInt32(item["ConfigManagerErrorCode"] ?? 0); } catch { }
                    devices.Add(new UsbDevice(
                        id,
                        name,
                        string.IsNullOrWhiteSpace(deviceClass) ? "USB-устройство" : deviceClass,
                        Convert.ToString(item["Manufacturer"])?.Trim() ?? "",
                        Convert.ToString(item["Status"]) ?? "Unknown",
                        errorCode));
                }
            }
        }

        var controllers = new List<UsbController>();
        using (var searcher = new ManagementObjectSearcher(
            "SELECT Name, Status FROM Win32_USBController"))
        using (var results = searcher.Get())
        {
            foreach (ManagementObject item in results)
            {
                using (item)
                    controllers.Add(new UsbController(
                        Convert.ToString(item["Name"]) ?? "USB-контроллер",
                        Convert.ToString(item["Status"]) ?? "Unknown"));
            }
        }

        var uniqueDevices = devices
            .GroupBy(x => x.Id, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.First())
            .OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        return (uniqueDevices, controllers);
    }

    private void RenderDevices(IReadOnlyList<UsbDevice> devices)
    {
        _devices.SuspendLayout();
        try
        {
            _devices.Controls.Clear();
            if (devices.Count == 0)
            {
                _devices.Controls.Add(new Label
                {
                    Text = "USB-устройства не обнаружены.",
                    AutoSize = true,
                    ForeColor = AppTheme.SecondaryText,
                    Margin = new Padding(8, 18, 8, 8)
                });
                return;
            }

            foreach (var device in devices)
            {
                bool ok = device.ErrorCode == 0 &&
                          device.Status.Equals("OK", StringComparison.OrdinalIgnoreCase);
                var row = new Panel
                {
                    Width = Math.Max(300, _devices.ClientSize.Width - 28),
                    Height = 64,
                    BackColor = AppTheme.ButtonFace,
                    Margin = new Padding(2, 3, 2, 3),
                    Padding = new Padding(10)
                };
                var name = new Label
                {
                    Text = device.Name,
                    Location = new Point(12, 7),
                    Size = new Size(Math.Max(180, row.Width - 190), 24),
                    ForeColor = AppTheme.PrimaryText,
                    Font = new Font("Segoe UI Semibold", 10),
                    AutoEllipsis = true
                };
                var description = new Label
                {
                    Text = string.Join(" · ", new[] { device.Category, device.Manufacturer }.Where(x => !string.IsNullOrWhiteSpace(x))),
                    Location = new Point(12, 32),
                    Size = new Size(Math.Max(180, row.Width - 190), 20),
                    ForeColor = AppTheme.SecondaryText,
                    AutoEllipsis = true
                };
                var status = new Label
                {
                    Text = ok ? "✓ Работает" : $"⚠ {StatusText(device.Status)} (код {device.ErrorCode})",
                    Size = new Size(160, 32),
                    Location = new Point(row.Width - 174, 15),
                    ForeColor = ok ? Color.FromArgb(74, 222, 128) : Color.FromArgb(248, 113, 113),
                    TextAlign = ContentAlignment.MiddleRight,
                    Font = new Font("Segoe UI Semibold", 9)
                };
                row.Controls.Add(name);
                row.Controls.Add(description);
                row.Controls.Add(status);
                _devices.Controls.Add(row);
            }
        }
        finally
        {
            _devices.ResumeLayout();
        }
    }

    private static string StatusText(string? status) =>
        string.Equals(status, "OK", StringComparison.OrdinalIgnoreCase) ? "Работает" :
        string.IsNullOrWhiteSpace(status) ? "Состояние неизвестно" : status;

    private void AddEvent(string message)
    {
        _events.Items.Insert(0, $"[{DateTime.Now:HH:mm:ss}] {message}");
        while (_events.Items.Count > 40)
            _events.Items.RemoveAt(_events.Items.Count - 1);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _timer.Stop();
        _timer.Dispose();
        base.OnFormClosed(e);
    }
}
