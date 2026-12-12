using LaptopCheck.Services;
using System.Diagnostics;

namespace LaptopCheck;

public sealed class BatteryTestForm : Form
{
    private static readonly Color Back = AppTheme.WindowBackground;
    private static readonly Color Panel = AppTheme.Surface;
    private static readonly Color TextColor = AppTheme.PrimaryText;
    private static readonly Color Muted = AppTheme.SecondaryText;
    private readonly SystemInfoService _system = new();
    private readonly Label _battery = new();
    private readonly Label _wear = new();
    private readonly Label _note = new();

    public BatteryTestForm()
    {
        Text = "сц micro — проверка аккумулятора";
        Size = new Size(600, 360);
        MinimumSize = new Size(520, 300);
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
            RowCount = 5,
            BackColor = Back
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        Controls.Add(root);

        root.Controls.Add(new Label
        {
            Text = "Состояние аккумулятора",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI Semibold", 15),
            ForeColor = TextColor,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

        StyleValue(_battery);
        StyleValue(_wear);
        root.Controls.Add(_battery, 0, 1);
        root.Controls.Add(_wear, 0, 2);

        _note.Text = "Показатели считываются из интерфейсов Windows. Некоторые производители не предоставляют скорость или ёмкость батареи.";
        _note.Dock = DockStyle.Fill;
        _note.ForeColor = Muted;
        root.Controls.Add(_note, 0, 3);

        var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = Back };
        var refresh = MakeButton("Обновить");
        refresh.Click += (_, _) => RefreshData();
        var report = MakeButton("Отчёт Windows");
        report.Click += (_, _) => CreateReport();
        footer.Controls.Add(refresh);
        footer.Controls.Add(report);
        root.Controls.Add(footer, 0, 4);
    }

    private static void StyleValue(Label label)
    {
        label.Dock = DockStyle.Fill;
        label.BackColor = Panel;
        label.ForeColor = TextColor;
        label.Font = new Font("Segoe UI Semibold", 10.5f);
        label.TextAlign = ContentAlignment.MiddleLeft;
        label.Padding = new Padding(12, 0, 8, 0);
    }

    private static Button MakeButton(string caption)
    {
        var b = new Button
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
            Margin = new Padding(0, 5, 10, 0)
        };
        AppTheme.StyleButton(b);
        b.AutoSize = true;
        b.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        b.MinimumSize = new Size(0, 36);
        b.Padding = new Padding(12, 1, 12, 1);
        return b;
    }

    private void RefreshData()
    {
        try
        {
            var snapshot = _system.Read();
            _battery.Text = "Аккумулятор: " + snapshot.Battery;
            _wear.Text = "Состояние / износ: " + snapshot.BatteryWear;
        }
        catch (Exception ex)
        {
            _battery.Text = "Не удалось получить данные аккумулятора.";
            _wear.Text = ex.Message;
        }
    }

    private void CreateReport()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Reports", "Отчёт-батареи.html");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var process = Process.Start(new ProcessStartInfo("powercfg", $"/batteryreport /output \"{path}\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true
            });
            process?.WaitForExit(15000);
            if (File.Exists(path))
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            else
                MessageBox.Show(this, "Windows не смогла сформировать отчёт батареи.", "Аккумулятор");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Ошибка отчёта батареи");
        }
    }
}
