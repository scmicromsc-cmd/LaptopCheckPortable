using LaptopCheck.Services;

namespace LaptopCheck;

public sealed class BatteryTestForm : Form
{
    private static readonly Color Back = AppTheme.WindowBackground;
    private static readonly Color Panel = AppTheme.Surface;
    private static readonly Color TextColor = AppTheme.PrimaryText;
    private static readonly Color Muted = AppTheme.SecondaryText;
    private readonly BatteryInfoService _batteryService = new();
    private readonly TableLayoutPanel _rows = new();

    public BatteryTestForm()
    {
        Text = "сц micro — проверка аккумулятора";
        Size = new Size(620, 620);
        MinimumSize = new Size(540, 480);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Back;
        ForeColor = TextColor;
        Font = new Font("Segoe UI", 9.5f);
        AppTheme.ApplyWindowChrome(this);
        BuildLayout();
        RefreshData();
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(14),
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Back
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        Controls.Add(root);

        root.Controls.Add(new Label
        {
            Text = "Информация об аккумуляторе",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI Semibold", 15),
            ForeColor = TextColor,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

        var scroll = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = Back,
            Padding = new Padding(0, 2, 4, 2)
        };
        _rows.Dock = DockStyle.Top;
        _rows.AutoSize = true;
        _rows.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _rows.ColumnCount = 2;
        _rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
        _rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
        _rows.BackColor = Back;
        scroll.Controls.Add(_rows);
        root.Controls.Add(scroll, 0, 1);

        var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = Back };
        var refresh = MakeButton("Обновить");
        refresh.Click += (_, _) => RefreshData();
        footer.Controls.Add(refresh);
        root.Controls.Add(footer, 0, 2);
    }

    private static Button MakeButton(string caption)
    {
        var button = new Button
        {
            Text = caption,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Height = 36,
            MinimumSize = new Size(0, 36),
            FlatStyle = FlatStyle.Flat,
            BackColor = Panel,
            ForeColor = TextColor,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 5, 10, 0),
            Padding = new Padding(12, 1, 12, 1)
        };
        AppTheme.StyleButton(button);
        button.AutoSize = true;
        button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        button.MinimumSize = new Size(0, 36);
        return button;
    }

    private void AddRow(string caption, string value, bool emphasize = false)
    {
        var row = _rows.RowCount++;
        _rows.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));

        var name = new Label
        {
            Text = caption,
            Dock = DockStyle.Fill,
            ForeColor = Muted,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(10, 0, 4, 0),
            BackColor = Panel
        };
        var data = new Label
        {
            Text = value,
            Dock = DockStyle.Fill,
            ForeColor = emphasize ? Color.FromArgb(105, 190, 135) : TextColor,
            Font = new Font("Segoe UI Semibold", 9.5f),
            TextAlign = ContentAlignment.MiddleRight,
            Padding = new Padding(4, 0, 10, 0),
            BackColor = Panel,
            AutoEllipsis = true
        };

        _rows.Controls.Add(name, 0, row);
        _rows.Controls.Add(data, 1, row);
    }

    private void RefreshData()
    {
        _rows.SuspendLayout();
        _rows.Controls.Clear();
        _rows.RowStyles.Clear();
        _rows.RowCount = 0;

        try
        {
            var info = _batteryService.Read();

            AddRow("Текущий источник питания", info.PowerSource);
            AddRow("Состояние батареи", info.State);
            AddRow("Уровень заряда", info.ChargePercent);
            AddRow("Полное время работы", info.FullRuntime);
            AddRow("Оставшееся время работы", info.RemainingRuntime);
            AddRow("Скорость зарядки", info.ChargeRate);
            AddRow("Скорость разрядки", info.DischargeRate);
            AddRow("Время до полного заряда", info.TimeToFullCharge);
            AddRow("Температура аккумулятора", info.Temperature);

            if (!string.IsNullOrWhiteSpace(info.DeviceName))
                AddRow("Имя устройства", info.DeviceName);
            if (!string.IsNullOrWhiteSpace(info.Manufacturer))
                AddRow("Производитель", info.Manufacturer);

            AddRow("Тип батареи", info.Chemistry);
            AddRow("Паспортная ёмкость", info.DesignCapacity);
            AddRow("Ёмкость при полной зарядке", info.FullChargeCapacity);
            AddRow("Текущая ёмкость", info.CurrentCapacity);
            AddRow("Напряжение батареи", info.Voltage);
            AddRow("Степень износа", info.Wear, info.Wear != "Нет данных");
            if (!string.IsNullOrWhiteSpace(info.CycleCount))
                AddRow("Циклы зарядки", info.CycleCount);
            AddRow("Состояние", info.Health, info.Health == "Отличное" || info.Health == "Хорошее");
        }
        catch
        {
            AddRow("Состояние", "Не удалось получить данные");
            AddRow("Подробности", "Интерфейс батареи недоступен");
        }
        finally
        {
            _rows.ResumeLayout();
        }
    }
}
