using LaptopCheck.Models;
using LaptopCheck.Services;
using System.Diagnostics;
using System.Text;

namespace LaptopCheck;

public sealed class MainForm : Form
{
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
    private readonly Label _tempNote = ValueLabel("Датчики опрашиваются при запуске");
    private readonly TextBox _log = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, BackColor = Color.White, ForeColor = Color.FromArgb(55, 65, 81), Font = new Font("Segoe UI", 9) };
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 4000 };

    public MainForm()
    {
        Text = "LaptopCheck — диагностика ноутбука";
        MinimumSize = new Size(980, 700);
        Size = new Size(1180, 820);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(245, 247, 250);
        Font = new Font("Segoe UI", 9.5f);
        Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "Reports"));
        BuildLayout();
        RefreshAll();
        _timer.Tick += (_, _) => RefreshTemperatures();
        _timer.Start();
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(24), BackColor = BackColor };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 170));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 230));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(root);

        var header = new Panel { Dock = DockStyle.Fill };
        var title = new Label { Text = "LaptopCheck", Font = new Font("Segoe UI Semibold", 22), ForeColor = Color.FromArgb(31, 41, 55), AutoSize = true, Location = new Point(0, 0) };
        var subtitle = new Label { Text = "Проверка состояния и оборудования ноутбука", ForeColor = Color.FromArgb(107, 114, 128), AutoSize = true, Location = new Point(2, 38) };
        header.Controls.Add(title); header.Controls.Add(subtitle); root.Controls.Add(header, 0, 0);

        var temps = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Padding = new Padding(0, 8, 0, 8) };
        for (int i = 0; i < 4; i++) temps.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        temps.Controls.Add(MetricCard("Процессор", _cpuTemp), 0, 0);
        temps.Controls.Add(MetricCard("Видеокарта", _gpuTemp), 1, 0);
        temps.Controls.Add(MetricCard("Накопитель", _diskTemp), 2, 0);
        temps.Controls.Add(MetricCard("Датчики", _tempNote), 3, 0);
        root.Controls.Add(temps, 0, 1);

        var info = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(0, 8, 0, 8) };
        info.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); info.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        var left = InfoCard("Сведения о системе", ("Компьютер", _device), ("Windows", _os), ("Процессор", _cpu), ("Оперативная память", _ram));
        var right = InfoCard("Оборудование", ("Видеокарта", _gpu), ("Накопители", _drives), ("Экран", _display), ("Аккумулятор", _battery), ("Износ батареи", _wear));
        info.Controls.Add(left, 0, 0); info.Controls.Add(right, 1, 0); root.Controls.Add(info, 0, 2);

        var bottom = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(0, 8, 0, 0) };
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42)); bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        var tests = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(0, 0, 12, 0) };
        tests.Controls.Add(SectionTitle("Быстрые тесты"));
        tests.Controls.Add(TestButton("Клавиатура", "Откроется окно проверки клавиш", () => { using var form = new KeyboardTestForm(); form.ShowDialog(this); }));
        tests.Controls.Add(TestButton("Экран", "Цвета и проверка пикселей", () => { using var form = new ScreenTestForm(); form.ShowDialog(this); }));
        tests.Controls.Add(TestButton("Звук и микрофон", "Проверка устройств аудио", () => { try { Console.Beep(440, 700); Log("Воспроизведён тестовый тон 440 Гц."); } catch (Exception ex) { Log("Не удалось воспроизвести тестовый тон: " + ex.Message); } }));
        tests.Controls.Add(TestButton("Камера", "Проверка изображения с камеры", () => ShowInfo("Камера", "Проверка камеры будет добавлена следующим этапом.")));
        tests.Controls.Add(TestButton("Аккумулятор", "Сформировать отчёт Windows", RunBatteryReport));
        tests.Controls.Add(TestButton("Обновить сведения", "Повторно опросить оборудование", RefreshAll));
        bottom.Controls.Add(tests, 0, 0);
        var logCard = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(14) };
        logCard.Controls.Add(_log); logCard.Controls.Add(new Label { Text = "Состояние диагностики", Dock = DockStyle.Top, Height = 28, Font = new Font("Segoe UI Semibold", 11), ForeColor = Color.FromArgb(31, 41, 55) });
        bottom.Controls.Add(logCard, 1, 0); root.Controls.Add(bottom, 0, 3);
    }

    private static Panel MetricCard(string name, Label value)
    {
        var p = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = new Padding(0, 0, 10, 0), Padding = new Padding(14) };
        p.Controls.Add(value); value.Dock = DockStyle.Fill; value.Font = new Font("Segoe UI Semibold", 18); value.ForeColor = Color.FromArgb(31, 41, 55); value.TextAlign = ContentAlignment.MiddleLeft;
        p.Controls.Add(new Label { Text = name, Dock = DockStyle.Top, Height = 24, ForeColor = Color.FromArgb(107, 114, 128) }); return p;
    }

    private static Panel InfoCard(string title, params (string Name, Label Value)[] rows)
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Margin = new Padding(0, 0, 10, 0),
            Padding = new Padding(14),
            AutoScroll = true
        };

        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = rows.Length + 1,
            GrowStyle = TableLayoutPanelGrowStyle.FixedSize,
            BackColor = Color.White,
            Margin = Padding.Empty
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 138));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));

        var heading = new Label
        {
            Text = title,
            Font = new Font("Segoe UI Semibold", 11),
            ForeColor = Color.FromArgb(31, 41, 55),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoSize = false
        };
        table.Controls.Add(heading, 0, 0);
        table.SetColumnSpan(heading, 2);

        for (int i = 0; i < rows.Length; i++)
        {
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var name = new Label
            {
                Text = rows[i].Name,
                ForeColor = Color.FromArgb(107, 114, 128),
                AutoSize = true,
                MaximumSize = new Size(132, 0),
                Margin = new Padding(0, 4, 8, 7),
                TextAlign = ContentAlignment.TopLeft
            };

            var value = rows[i].Value;
            value.Dock = DockStyle.None;
            value.AutoSize = true;
            value.AutoEllipsis = false;
            value.MaximumSize = new Size(520, 0);
            value.Font = new Font("Segoe UI", 9);
            value.Margin = new Padding(0, 4, 0, 7);
            value.TextAlign = ContentAlignment.TopLeft;

            table.Controls.Add(name, 0, i + 1);
            table.Controls.Add(value, 1, i + 1);
        }

        panel.Controls.Add(table);
        return panel;
    }

    private static Label SectionTitle(string text) => new() { Text = text, Font = new Font("Segoe UI Semibold", 12), ForeColor = Color.FromArgb(31, 41, 55), AutoSize = true, Margin = new Padding(0, 0, 0, 8) };
    private static Label ValueLabel(string text = "") => new() { Text = text, AutoSize = false, ForeColor = Color.FromArgb(31, 41, 55), TextAlign = ContentAlignment.MiddleLeft };
    private static Button TestButton(string title, string hint, Action action)
    {
        var b = new Button { Text = title + "\r\n" + hint, Width = 360, Height = 54, TextAlign = ContentAlignment.MiddleLeft, FlatStyle = FlatStyle.Flat, BackColor = Color.White, ForeColor = Color.FromArgb(31, 41, 55), Font = new Font("Segoe UI", 9), Padding = new Padding(12, 0, 0, 0), Margin = new Padding(0, 0, 0, 7), Cursor = Cursors.Hand };
        b.FlatAppearance.BorderColor = Color.FromArgb(226, 232, 240); b.Click += (_, _) => action(); return b;
    }

    private void RefreshAll()
    {
        try
        {
            var s = _system.Read();
            _device.Text = s.DeviceName; _os.Text = s.OperatingSystem; _cpu.Text = s.Processor; _ram.Text = s.Memory; _gpu.Text = s.Graphics; _drives.Text = s.Drives; _display.Text = s.Display; _battery.Text = s.Battery; _wear.Text = s.BatteryWear;
            Log("Сведения о системе обновлены.");
        }
        catch (Exception ex) { Log("Не удалось прочитать часть сведений: " + ex.Message); }
        RefreshTemperatures();
    }

    private void RefreshTemperatures()
    {
        try
        {
            var values = _temperatures.ReadTemperatures();
            var cpu = values.Where(x => x.Kind.Contains("Cpu", StringComparison.OrdinalIgnoreCase)).Select(x => x.Value).ToArray();
            var gpu = values.Where(x => x.Kind.Contains("Gpu", StringComparison.OrdinalIgnoreCase)).Select(x => x.Value).ToArray();
            var disk = values.Where(x => x.Kind.Contains("Storage", StringComparison.OrdinalIgnoreCase) || x.Kind.Contains("Nvme", StringComparison.OrdinalIgnoreCase)).Select(x => x.Value).ToArray();
            _cpuTemp.Text = cpu.Length > 0 ? $"{cpu.Max():0} °C" : "Нет данных";
            _gpuTemp.Text = gpu.Length > 0 ? $"{gpu.Max():0} °C" : "Нет данных";
            _diskTemp.Text = disk.Length > 0 ? $"{disk.Max():0} °C" : "Нет данных";
            _tempNote.Text = values.Count > 0 ? $"Доступно датчиков: {values.Count}" : "Датчики не обнаружены";
        }
        catch { _tempNote.Text = "Ошибка чтения датчиков"; }
    }

    private void RunBatteryReport()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Reports", "Отчёт-батареи.html");
            var psi = new ProcessStartInfo("powercfg", $"/batteryreport /output \"{path}\"") { UseShellExecute = false, CreateNoWindow = true };
            using var process = Process.Start(psi); process?.WaitForExit(10000);
            if (File.Exists(path)) { Log("Создан отчёт батареи: " + path); Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
            else Log("Windows не смогла сформировать отчёт батареи. Возможно, устройство не поддерживает Battery Report.");
        }
        catch (Exception ex) { Log("Ошибка отчёта батареи: " + ex.Message); }
    }

    private void ShowInfo(string title, string message) => MessageBox.Show(message, title, MessageBoxButtons.OK, MessageBoxIcon.Information);
    private void Log(string message) { _log.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}"); }
    protected override void OnFormClosed(FormClosedEventArgs e) { _timer.Stop(); _temperatures.Dispose(); base.OnFormClosed(e); }
}
