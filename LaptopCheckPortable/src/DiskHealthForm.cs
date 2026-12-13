using LaptopCheck.Services;

namespace LaptopCheck;

public sealed class DiskHealthForm : Form
{
    private readonly Label _summary = new();
    private readonly FlowLayoutPanel _diskButtons = new();
    private readonly Panel _diskContent = new();
    private readonly DiskHealthService _service = new();
    private readonly Func<IReadOnlyList<TemperatureService.TemperatureReading>> _temperatureReadings;
    private readonly List<(Button Button, DiskHealthInfo Disk)> _diskItems = new();

    public DiskHealthForm(Func<IReadOnlyList<TemperatureService.TemperatureReading>> temperatureReadings)
    {
        _temperatureReadings = temperatureReadings;
        Text = "Состояние накопителей";
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(900, 520);
        Size = new Size(1080, 590);
        BackColor = AppTheme.WindowBackground;
        ForeColor = AppTheme.PrimaryText;
        Font = new Font("Segoe UI", 9.5f);
        AppTheme.ApplyWindowChrome(this);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(16),
            BackColor = AppTheme.WindowBackground
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(root);

        var header = new Panel { Dock = DockStyle.Fill, BackColor = AppTheme.WindowBackground };
        var title = new Label
        {
            Text = "Состояние накопителей",
            Dock = DockStyle.Left,
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 15),
            ForeColor = AppTheme.PrimaryText,
            TextAlign = ContentAlignment.MiddleLeft
        };
        var refresh = new Button
        {
            Text = "Обновить",
            Width = 112,
            Height = 32,
            Dock = DockStyle.Right
        };
        AppTheme.StyleButton(refresh);
        refresh.Click += (_, _) => LoadDisks();
        header.Controls.Add(refresh);
        header.Controls.Add(title);
        root.Controls.Add(header, 0, 0);

        _summary.Dock = DockStyle.Fill;
        _summary.ForeColor = AppTheme.SecondaryText;
        _summary.TextAlign = ContentAlignment.MiddleLeft;
        root.Controls.Add(_summary, 0, 1);

        _diskButtons.Dock = DockStyle.Fill;
        _diskButtons.FlowDirection = FlowDirection.LeftToRight;
        _diskButtons.WrapContents = false;
        _diskButtons.AutoScroll = false;
        _diskButtons.BackColor = AppTheme.WindowBackground;
        _diskButtons.Margin = Padding.Empty;
        root.Controls.Add(_diskButtons, 0, 2);

        _diskContent.Dock = DockStyle.Fill;
        _diskContent.BackColor = AppTheme.WindowBackground;
        _diskContent.Margin = Padding.Empty;
        root.Controls.Add(_diskContent, 0, 3);

        Shown += (_, _) => LoadDisks();
    }

    private void LoadDisks()
    {
        ClearControls(_diskButtons);
        ClearControls(_diskContent);
        _diskItems.Clear();
        _summary.Text = "Получение данных накопителей…";

        try
        {
            var disks = _service.ReadInternalDisks(_temperatureReadings());
            if (disks.Count == 0)
            {
                _summary.Text = "Внутренние накопители не обнаружены.";
                return;
            }

            _summary.Text = $"Найдено накопителей: {disks.Count}. Данные только считываются; тест записи не выполняется.";
            int ssd = 0, hdd = 0, other = 0;
            foreach (var disk in disks)
            {
                string caption = disk.MediaType switch
                {
                    "SSD" => $"SSD {++ssd}",
                    "HDD" => $"HDD {++hdd}",
                    _ => $"Диск {++other}"
                };
                var button = new Button
                {
                    Text = caption,
                    Size = new Size(104, 34),
                    Margin = new Padding(0, 2, 8, 2),
                    TabStop = false,
                    Tag = false
                };
                AppTheme.StyleSegmentButton(button);
                button.Click += (_, _) => SelectDisk(disk);
                _diskButtons.Controls.Add(button);
                _diskItems.Add((button, disk));
            }

            SelectDisk(disks[0]);
        }
        catch (Exception ex)
        {
            _summary.Text = "Не удалось получить сведения о накопителях.";
            _diskContent.Controls.Add(CreateMessageCard(
                "Проверка SMART недоступна",
                "Windows не предоставила данные подсистемы хранения.\r\nПричина: " + ex.Message));
        }
    }

    private void SelectDisk(DiskHealthInfo disk)
    {
        foreach (var item in _diskItems)
            AppTheme.SetSegmentButtonActive(item.Button, ReferenceEquals(item.Disk, disk));
        ClearControls(_diskContent);
        _diskContent.Controls.Add(CreateDiskView(disk));
    }

    private static void ClearControls(Control parent)
    {
        while (parent.Controls.Count > 0)
            parent.Controls[0].Dispose();
    }

    private Control CreateDiskView(DiskHealthInfo disk)
    {
        var surface = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Surface,
            Padding = new Padding(14)
        };

        int? healthPercent = disk.Wear.HasValue
            ? Math.Clamp(100 - disk.Wear.Value, 0, 100)
            : null;
        string healthText = healthPercent.HasValue
            ? $"Здоровье: {healthPercent.Value}%"
            : "Состояние: " + disk.Health;
        Color healthColor = healthPercent.HasValue
            ? healthPercent.Value >= 80 ? Color.FromArgb(74, 190, 130)
                : healthPercent.Value >= 50 ? Color.FromArgb(235, 174, 75)
                : Color.FromArgb(240, 90, 90)
            : disk.Health switch
            {
                "Исправен" => Color.FromArgb(74, 190, 130),
                "Неисправен" => Color.FromArgb(240, 90, 90),
                "Предупреждение" => Color.FromArgb(235, 174, 75),
                _ => AppTheme.SecondaryText
            };

        var name = new Label
        {
            Text = disk.Name,
            Location = new Point(14, 10),
            AutoSize = true,
            MaximumSize = new Size(Math.Max(220, surface.ClientSize.Width - 260), 30),
            Font = new Font("Segoe UI Semibold", 12),
            ForeColor = AppTheme.PrimaryText,
            AutoEllipsis = true
        };
        var health = new Label
        {
            Text = healthPercent.HasValue ? $"Здоровье {healthPercent.Value}%" : "Состояние " + disk.Health,
            Location = new Point(name.Right + 12, 10),
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 10),
            ForeColor = healthColor,
            TextAlign = ContentAlignment.MiddleLeft
        };
        surface.Controls.Add(name);
        surface.Controls.Add(health);

        var rowLabels = new List<(Label[] Labels, int Y)>();
        int y = 52;
        rowLabels.Add((AddRow(surface, y, "Тип", disk.MediaType, "Интерфейс", disk.BusType), y)); y += 31;
        rowLabels.Add((AddRow(surface, y, "Объём", disk.Capacity, "Модель", disk.Model), y)); y += 31;
        rowLabels.Add((AddRow(surface, y, "Температура", Format(disk.Temperature, " °C"),
            "Макс. рабочая", Format(disk.TemperatureMax, " °C")), y)); y += 31;
        rowLabels.Add((AddRow(surface, y, "Время работы", FormatDuration(disk.PowerOnHours),
            "Кол-во вкл./выкл.", FormatSmartCount(disk.PowerCycles)), y)); y += 31;

        if (disk.MediaType == "SSD")
        {
            rowLabels.Add((AddRow(surface, y, "Износ ресурса", Format(disk.Wear, "%"),
                "Остаток ресурса", disk.Wear.HasValue ? $"{Math.Clamp(100 - disk.Wear.Value, 0, 100)}%" : "Нет данных"), y)); y += 31;
        }

        if (disk.BusType is "SATA" or "ATA")
        {
            rowLabels.Add((AddRow(surface, y, "Переназначенные", FormatSmartCount(disk.ReallocatedSectors),
                "Ожидающие", FormatSmartCount(disk.PendingSectors)), y)); y += 31;
            rowLabels.Add((AddRow(surface, y, "Неисправимые", FormatSmartCount(disk.UncorrectableSectors),
                "Ошибки интерфейса", FormatSmartCount(disk.UdmaCrcErrors)), y)); y += 31;
        }
        else if (disk.MediaType != "SSD")
        {
            rowLabels.Add((AddRow(surface, y, "Износ ресурса", Format(disk.Wear, "%"),
                "Состояние", disk.Health), y)); y += 31;
        }

        var separator = new Panel
        {
            BackColor = AppTheme.ButtonBorder,
            Location = new Point(14, y + 3),
            Size = new Size(300, 1),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        surface.Controls.Add(separator);
        var note = new Label
        {
            Text = disk.Details,
            Location = new Point(14, y + 12),
            Size = new Size(700, Math.Max(44, surface.ClientSize.Height - y - 24)),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom,
            ForeColor = AppTheme.SecondaryText,
            Font = new Font("Segoe UI", 8.5f),
            AutoEllipsis = false
        };
        surface.Controls.Add(note);

        void LayoutContent()
        {
            name.MaximumSize = new Size(Math.Max(220, surface.ClientSize.Width - 260), 30);
            health.Left = Math.Min(surface.ClientSize.Width - health.Width - 14, name.Right + 12);
            separator.Width = Math.Max(100, surface.ClientSize.Width - 28);
            note.Width = Math.Max(100, surface.ClientSize.Width - 28);
            note.Height = Math.Max(36, surface.ClientSize.Height - y - 24);
            foreach (var row in rowLabels)
                LayoutRow(surface, row.Labels, row.Y);
        }
        surface.Resize += (_, _) => LayoutContent();
        LayoutContent();
        return surface;
    }

    private static Label[] AddRow(Panel surface, int y, string leftName, string leftValue,
        string rightName, string rightValue)
    {
        var labels = new[]
        {
            AddText(surface, leftName, true),
            AddText(surface, leftValue, false),
            AddText(surface, rightName, true),
            AddText(surface, rightValue, false)
        };
        LayoutRow(surface, labels, y);
        return labels;
    }

    private static void LayoutRow(Panel surface, Label[] labels, int y)
    {
        int innerWidth = Math.Max(400, surface.ClientSize.Width - 28);
        int half = (innerWidth - 24) / 2;
        int labelWidth = Math.Min(150, Math.Max(112, half / 3));
        int rightX = 14 + half + 24;
        labels[0].SetBounds(14, y, labelWidth, 23);
        labels[1].SetBounds(14 + labelWidth + 6, y, Math.Max(80, half - labelWidth - 6), 23);
        labels[2].SetBounds(rightX, y, labelWidth, 23);
        labels[3].SetBounds(rightX + labelWidth + 6, y, Math.Max(80, half - labelWidth - 6), 23);
    }

    private static Label AddText(Panel surface, string text, bool secondary)
    {
        var label = new Label
        {
            Text = text,
            ForeColor = secondary ? AppTheme.SecondaryText : AppTheme.PrimaryText,
            AutoEllipsis = true
        };
        surface.Controls.Add(label);
        return label;
    }

    private static Control CreateMessageCard(string titleText, string messageText)
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Surface,
            Padding = new Padding(14)
        };
        panel.Controls.Add(new Label
        {
            Text = titleText,
            Dock = DockStyle.Top,
            Height = 28,
            ForeColor = AppTheme.PrimaryText,
            Font = new Font("Segoe UI Semibold", 10)
        });
        panel.Controls.Add(new Label
        {
            Text = messageText,
            Dock = DockStyle.Fill,
            ForeColor = AppTheme.SecondaryText
        });
        return panel;
    }

    private static string Format(int? value, string suffix = "") =>
        value.HasValue ? value.Value.ToString() + suffix : "Нет данных";

    private static string FormatSmartCount(ulong? value) =>
        value.HasValue ? value.Value.ToString("N0") : "Нет данных";

    private static string FormatDuration(ulong? hours)
    {
        if (!hours.HasValue)
            return "Нет данных";

        ulong days = hours.Value / 24;
        ulong remainingHours = hours.Value % 24;
        if (days == 0)
            return $"{remainingHours} ч.";
        if (remainingHours == 0)
            return $"{days} дн.";
        return $"{days} дн., {remainingHours} ч.";
    }
}
