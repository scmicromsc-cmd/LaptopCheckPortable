using LaptopCheck.Services;

namespace LaptopCheck;

public sealed class BatteryTestForm : Form
{
    private static readonly Color Back = AppTheme.WindowBackground;
    private static readonly Color Panel = AppTheme.Surface;
    private static readonly Color TextColor = AppTheme.PrimaryText;
    private static readonly Color Muted = AppTheme.SecondaryText;
    private readonly BatteryInfoService _batteryService = new();
    private readonly TableLayoutPanel _leftColumn = CreateMetricColumn();
    private readonly TableLayoutPanel _rightColumn = CreateMetricColumn();

    public BatteryTestForm()
    {
        Text = "сц micro — проверка аккумулятора";
        ClientSize = new Size(1000, 520);
        MinimumSize = new Size(900, 400);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Back;
        ForeColor = TextColor;
        Font = new Font("Segoe UI", 9.5f);
        AppTheme.ApplyWindowChrome(this);
        BuildLayout();
        RefreshData();
    }

    private static TableLayoutPanel CreateMetricColumn()
    {
        var column = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 0,
            BackColor = Back,
            Margin = new Padding(0)
        };
        column.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56));
        column.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
        return column;
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(10, 8, 10, 8),
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Back
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(root);

        var header = new Panel { Dock = DockStyle.Fill, BackColor = Back, Margin = Padding.Empty };
        var title = new Label
        {
            Text = "Информация об аккумуляторе",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI Semibold", 15),
            ForeColor = TextColor,
            TextAlign = ContentAlignment.MiddleLeft
        };
        var refresh = MakeButton("Обновить");
        refresh.Location = new Point(0, 3);
        refresh.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        refresh.Click += (_, _) => RefreshData();
        header.Controls.Add(refresh);
        header.Controls.Add(title);
        header.Resize += (_, _) => refresh.Location = new Point(Math.Max(0, header.ClientSize.Width - refresh.Width), 3);
        root.Controls.Add(header, 0, 0);

        var columns = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Back,
            Margin = new Padding(0)
        };
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        _leftColumn.Margin = new Padding(0, 0, 8, 0);
        _rightColumn.Margin = new Padding(8, 0, 0, 0);
        columns.Controls.Add(_leftColumn, 0, 0);
        columns.Controls.Add(_rightColumn, 1, 0);
        root.Controls.Add(columns, 0, 1);

    }

    private static Button MakeButton(string caption)
    {
        var button = new Button
        {
            Text = caption,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Height = 38,
            MinimumSize = new Size(0, 38),
            FlatStyle = FlatStyle.Flat,
            BackColor = Panel,
            ForeColor = TextColor,
            Cursor = Cursors.Hand,
            Margin = Padding.Empty,
            Padding = new Padding(12, 1, 12, 1)
        };
        AppTheme.StyleButton(button);
        button.AutoSize = true;
        button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        button.MinimumSize = new Size(0, 38);
        button.Height = 38;
        button.Padding = new Padding(12, 4, 12, 4);
        return button;
    }

    private static void AddMetric(TableLayoutPanel column, string caption, string value, bool emphasize = false)
    {
        var row = column.RowCount++;
        column.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        column.Controls.Add(new Label
        {
            Text = caption,
            Dock = DockStyle.Fill,
            ForeColor = Muted,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(10, 0, 4, 0),
            BackColor = Panel,
            AutoEllipsis = true,
            Margin = new Padding(0, 0, 0, 2)
        }, 0, row);
        column.Controls.Add(new Label
        {
            Text = value,
            Dock = DockStyle.Fill,
            ForeColor = emphasize ? Color.FromArgb(105, 190, 135) : TextColor,
            Font = new Font("Segoe UI Semibold", 9.5f),
            TextAlign = ContentAlignment.MiddleRight,
            Padding = new Padding(4, 0, 10, 0),
            BackColor = Panel,
            AutoEllipsis = true,
            Margin = new Padding(0, 0, 0, 2)
        }, 1, row);
    }

    private void RefreshData()
    {
        _leftColumn.SuspendLayout();
        _rightColumn.SuspendLayout();
        _leftColumn.Controls.Clear();
        _rightColumn.Controls.Clear();
        _leftColumn.RowStyles.Clear();
        _rightColumn.RowStyles.Clear();
        _leftColumn.RowCount = 0;
        _rightColumn.RowCount = 0;

        try
        {
            var info = _batteryService.Read();

            // Слева — источник питания, состояние и характеристики батареи.
            AddMetric(_leftColumn, "Источник питания", info.PowerSource);
            AddMetric(_leftColumn, "Состояние батареи", info.State);
            AddMetric(_leftColumn, "Уровень заряда", info.ChargePercent);
            AddMetric(_leftColumn, "Тип батареи", info.Chemistry);
            AddMetric(_leftColumn, "Паспортная ёмкость", info.DesignCapacity);
            AddMetric(_leftColumn, "Ёмкость полной зарядки", info.FullChargeCapacity);
            AddMetric(_leftColumn, "Текущая ёмкость", info.CurrentCapacity);
            AddMetric(_leftColumn, "Напряжение", info.Voltage);
            if (!string.IsNullOrWhiteSpace(info.CycleCount))
                AddMetric(_leftColumn, "Циклы зарядки", info.CycleCount);

            // Справа — время работы, заряд/разряд, техническое состояние и паспортные сведения.
            AddMetric(_rightColumn, "Полное время работы", info.FullRuntime);
            AddMetric(_rightColumn, "Оставшееся время", info.RemainingRuntime);
            AddMetric(_rightColumn, "Скорость зарядки", info.ChargeRate);
            AddMetric(_rightColumn, "Скорость разрядки", info.DischargeRate);
            AddMetric(_rightColumn, "Время до полного заряда", info.TimeToFullCharge);
            AddMetric(_rightColumn, "Температура аккумулятора", info.Temperature);
            AddMetric(_rightColumn, "Степень износа", info.Wear, info.Wear != "Нет данных");
            AddMetric(_rightColumn, "Состояние здоровья", info.Health,
                info.Health == "Отличное" || info.Health == "Хорошее");
            if (!string.IsNullOrWhiteSpace(info.Manufacturer))
                AddMetric(_leftColumn, "Производитель", info.Manufacturer);
            if (!string.IsNullOrWhiteSpace(info.DeviceName))
                AddMetric(_rightColumn, "Имя устройства", info.DeviceName);
        }
        catch
        {
            _leftColumn.Controls.Clear();
            _rightColumn.Controls.Clear();
            _leftColumn.RowStyles.Clear();
            _rightColumn.RowStyles.Clear();
            _leftColumn.RowCount = 0;
            _rightColumn.RowCount = 0;
            AddMetric(_leftColumn, "Состояние", "Не удалось получить данные");
            AddMetric(_rightColumn, "Подробности", "Интерфейс батареи недоступен");
        }
        finally
        {
            _leftColumn.ResumeLayout(true);
            _rightColumn.ResumeLayout(true);
            PerformLayout();
            int contentHeight = Math.Max(_leftColumn.PreferredSize.Height, _rightColumn.PreferredSize.Height);
            ClientSize = new Size(ClientSize.Width, 38 + contentHeight + 16);
        }
    }
}
