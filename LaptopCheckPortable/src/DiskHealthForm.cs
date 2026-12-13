using LaptopCheck.Services;

namespace LaptopCheck;

public sealed class DiskHealthForm : Form
{
    private readonly FlowLayoutPanel _list = new();
    private readonly Label _summary = new();
    private readonly DiskHealthService _service = new();
    private readonly Func<IReadOnlyList<TemperatureService.TemperatureReading>> _temperatureReadings;

    public DiskHealthForm(Func<IReadOnlyList<TemperatureService.TemperatureReading>> temperatureReadings)
    {
        _temperatureReadings = temperatureReadings;
        Text = "SMART накопителей";
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(860, 380);
        Size = new Size(1000, 430);
        BackColor = AppTheme.WindowBackground;
        ForeColor = AppTheme.PrimaryText;
        Font = new Font("Segoe UI", 9.5f);
        AppTheme.ApplyWindowChrome(this);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(16),
            BackColor = AppTheme.WindowBackground
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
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

        _list.Dock = DockStyle.Fill;
        _list.FlowDirection = FlowDirection.TopDown;
        _list.WrapContents = false;
        _list.AutoScroll = true;
        _list.BackColor = AppTheme.WindowBackground;
        _list.Padding = new Padding(0);
        _list.SizeChanged += (_, _) => ResizeCards();
        AppTheme.ApplyDarkScrollBars(_list);
        root.Controls.Add(_list, 0, 2);

        Shown += (_, _) => LoadDisks();
    }

    private void LoadDisks()
    {
        _list.SuspendLayout();
        _list.Controls.Clear();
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
            foreach (var disk in disks)
                _list.Controls.Add(CreateDiskCard(disk));
        }
        catch (Exception ex)
        {
            _summary.Text = "Не удалось получить сведения о накопителях.";
            _list.Controls.Add(CreateMessageCard(
                "Проверка SMART недоступна",
                "Windows не предоставила данные подсистемы хранения.\r\n" +
                "Причина: " + ex.Message));
        }
        finally
        {
            _list.ResumeLayout();
        }
    }

    private Control CreateDiskCard(DiskHealthInfo disk)
    {
        var card = new Panel
        {
            Width = GetCardWidth(),
            Height = disk.BusType is "SATA" or "ATA" ? (disk.MediaType == "SSD" ? 390 : 360) : (disk.MediaType == "SSD" ? 300 : 280),
            BackColor = AppTheme.Surface,
            Margin = new Padding(6, 0, 6, 12),
            Padding = new Padding(14)
        };

        var name = new Label
        {
            Text = disk.Name,
            Location = new Point(14, 12),
            Size = new Size(card.Width - 220, 28),
            Font = new Font("Segoe UI Semibold", 11),
            ForeColor = AppTheme.PrimaryText,
            AutoEllipsis = true
        };
        int? healthPercent = disk.Wear.HasValue
            ? Math.Clamp(100 - disk.Wear.Value, 0, 100)
            : null;
        string healthText = healthPercent.HasValue
            ? $"Здоровье: {healthPercent.Value}%"
            : "Здоровье: " + disk.Health;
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
        var health = new Label
        {
            Text = healthText,
            Location = new Point(card.Width - 202, 12),
            Size = new Size(184, 28),
            TextAlign = ContentAlignment.MiddleRight,
            Font = new Font("Segoe UI Semibold", 9),
            ForeColor = healthColor
        };
        card.Controls.Add(name);
        card.Controls.Add(health);

        AddRow(card, 48, "Модель", disk.Model, "Тип", disk.MediaType);
        AddRow(card, 78, "Объём", disk.Capacity, "Подключение", disk.BusType);
        AddRow(card, 108, "Температура", Format(disk.Temperature, " °C"),
            "Макс. рабочая", Format(disk.TemperatureMax, " °C"));
        AddRow(card, 138, "Износ ресурса", Format(disk.Wear, "%"),
            "Время работы", FormatDuration(disk.PowerOnHours));

        int noteY = 174;
        if (disk.BusType is "SATA" or "ATA")
        {
            AddRow(card, 168, "Bad Blocks", GetBadBlocksStatus(disk),
                "Reallocated", FormatSmartCount(disk.ReallocatedSectors));
            AddRow(card, 198, "Pending", FormatSmartCount(disk.PendingSectors),
                "Uncorrectable", FormatSmartCount(disk.UncorrectableSectors));
            AddRow(card, 228, "UDMA CRC", FormatSmartCount(disk.UdmaCrcErrors), "", "");
            noteY = 258;
            if (disk.MediaType == "SSD")
            {
                AddRow(card, 258, "Циклы питания", FormatSmartCount(disk.PowerCycles), "", "");
                noteY = 288;
            }
        }
        else if (disk.MediaType == "SSD")
        {
            AddRow(card, 168, "Циклы питания", FormatSmartCount(disk.PowerCycles), "", "");
            noteY = 198;
        }

        var note = new Label
        {
            Text = disk.Details,
            Location = new Point(14, noteY),
            Size = new Size(card.Width - 28, 68),
            MaximumSize = new Size(card.Width - 28, 68),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            AutoEllipsis = false,
            ForeColor = AppTheme.SecondaryText,
            Font = new Font("Segoe UI", 8.5f)
        };
        card.Controls.Add(note);
        return card;
    }

    private static void AddRow(Panel card, int y, string leftName, string leftValue,
        string rightName, string rightValue)
    {
        int innerWidth = Math.Max(300, card.ClientSize.Width - 28);
        int gap = 22;
        int columnWidth = (innerWidth - gap) / 2;
        int labelWidth = Math.Min(112, columnWidth / 3);
        int leftValueX = 14 + labelWidth + 4;
        int rightX = 14 + columnWidth + gap;
        int rightValueX = rightX + labelWidth + 4;
        AddText(card, leftName, 14, y, labelWidth, true);
        AddText(card, leftValue, leftValueX, y, Math.Max(80, columnWidth - labelWidth - 4), false);
        AddText(card, rightName, rightX, y, labelWidth, true);
        AddText(card, rightValue, rightValueX, y, Math.Max(80, columnWidth - labelWidth - 4), false);
    }

    private static void AddText(Panel card, string text, int x, int y, int width, bool secondary)
    {
        card.Controls.Add(new Label
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(width, 22),
            ForeColor = secondary ? AppTheme.SecondaryText : AppTheme.PrimaryText,
            AutoEllipsis = true
        });
    }

    private Control CreateMessageCard(string titleText, string messageText)
    {
        var panel = new Panel
        {
            Width = GetCardWidth(),
            Height = 104,
            Margin = new Padding(6, 0, 6, 12),
            BackColor = AppTheme.Surface,
            Padding = new Padding(14)
        };
        panel.Controls.Add(new Label
        {
            Text = titleText,
            Dock = DockStyle.Top,
            Height = 26,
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

    private int GetCardWidth()
    {
        int available = _list.ClientSize.Width;
        if (_list.VerticalScroll.Visible)
            available -= SystemInformation.VerticalScrollBarWidth;
        return Math.Max(1, available - 12);
    }

    private void ResizeCards()
    {
        int width = GetCardWidth();
        foreach (Control control in _list.Controls)
            control.Width = width;
    }

    private static string Format(int? value, string suffix = "") =>
        value.HasValue ? value.Value.ToString() + suffix : "Нет данных";

    private static string FormatSmartCount(ulong? value) =>
        value.HasValue ? value.Value.ToString("N0") : "Нет данных";

    private static string GetBadBlocksStatus(DiskHealthInfo disk)
    {
        ulong?[] values =
        {
            disk.ReallocatedSectors,
            disk.PendingSectors,
            disk.UncorrectableSectors
        };

        if (values.Any(x => x.HasValue && x.Value > 0))
            return "Обнаружены";
        if (values.All(x => x.HasValue))
            return "Не обнаружены";
        return "Нет данных";
    }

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
