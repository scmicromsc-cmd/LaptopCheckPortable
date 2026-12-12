using System.Runtime.InteropServices;

namespace LaptopCheck;

public sealed class ScreenOverviewForm : Form
{
    private const int EnumCurrentSettings = -1;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplaySettings(string? deviceName, int modeNum, ref DevMode devMode);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DevMode
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dmDeviceName;
        public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
        public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }

    public ScreenOverviewForm()
    {
        Text = "сц micro — Экран";
        Size = new Size(620, 500);
        MinimumSize = new Size(520, 420);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = AppTheme.WindowBackground;
        ForeColor = AppTheme.PrimaryText;
        Font = new Font("Segoe UI", 9.5f);
        AutoScaleMode = AutoScaleMode.Dpi;
        AppTheme.ApplyWindowChrome(this);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(22),
            ColumnCount = 1,
            RowCount = 5,
            BackColor = AppTheme.WindowBackground
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 112));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        Controls.Add(root);

        root.Controls.Add(new Label
        {
            Text = "Информация о дисплее",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI Semibold", 16),
            ForeColor = AppTheme.PrimaryText,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

        var current = ReadCurrentMode();
        var metrics = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppTheme.WindowBackground,
            Margin = Padding.Empty
        };
        metrics.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        metrics.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        metrics.Controls.Add(Metric("Разрешение", current is null ? "Нет данных" : $"{current.Value.Width} × {current.Value.Height}"), 0, 0);
        metrics.Controls.Add(Metric("Текущая частота", current is null ? "Нет данных" : $"{current.Value.Hz} Гц"), 1, 0);
        root.Controls.Add(metrics, 0, 1);

        var supported = current is null
            ? Array.Empty<int>()
            : ReadSupportedRates(current.Value.Width, current.Value.Height);
        root.Controls.Add(new Label
        {
            Text = supported.Length == 0
                ? "Поддерживаемые частоты для текущего разрешения не найдены."
                : "Поддерживаемые частоты:  " + string.Join("  ·  ", supported.Select(x => x + " Гц")),
            Dock = DockStyle.Fill,
            ForeColor = AppTheme.SecondaryText,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(2, 4, 2, 4)
        }, 0, 2);

        var testCard = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Surface,
            Padding = new Padding(18),
            Margin = new Padding(0, 4, 0, 4)
        };
        var testLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppTheme.Surface
        };
        testLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        testLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        testLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        testLayout.Controls.Add(new Label
        {
            Text = "Проверка битых пикселей",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI Semibold", 12),
            ForeColor = AppTheme.PrimaryText,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);
        testLayout.Controls.Add(new Label
        {
            Text = "Цветовые заливки помогут обнаружить битые и застрявшие пиксели, а также оценить равномерность изображения.",
            Dock = DockStyle.Fill,
            ForeColor = AppTheme.SecondaryText,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 1);
        var startTest = new Button
        {
            Text = "Начать проверку",
            Size = new Size(170, 36),
            Anchor = AnchorStyles.Right | AnchorStyles.Bottom
        };
        AppTheme.StyleButton(startTest);
        startTest.Click += (_, _) =>
        {
            using var form = new ScreenTestForm();
            form.ShowDialog(this);
        };
        testLayout.Controls.Add(startTest, 0, 2);
        testCard.Controls.Add(testLayout);
        root.Controls.Add(testCard, 0, 3);

        var close = new Button { Text = "Закрыть", Dock = DockStyle.Right, Width = 112 };
        AppTheme.StyleButton(close);
        close.Click += (_, _) => Close();
        root.Controls.Add(close, 0, 4);
    }

    private static Panel Metric(string caption, string value)
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = AppTheme.Surface,
            Padding = new Padding(14),
            Margin = new Padding(4)
        };
        panel.Controls.Add(new Label
        {
            Text = caption,
            Dock = DockStyle.Top,
            Height = 28,
            ForeColor = AppTheme.SecondaryText,
            TextAlign = ContentAlignment.MiddleLeft
        });
        panel.Controls.Add(new Label
        {
            Text = value,
            Dock = DockStyle.Fill,
            ForeColor = AppTheme.PrimaryText,
            Font = new Font("Segoe UI Semibold", 20),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        });
        return panel;
    }

    private static (int Width, int Height, int Hz)? ReadCurrentMode()
    {
        var mode = CreateMode();
        if (!EnumDisplaySettings(null, EnumCurrentSettings, ref mode))
            return null;
        return (mode.dmPelsWidth, mode.dmPelsHeight, mode.dmDisplayFrequency);
    }

    private static int[] ReadSupportedRates(int width, int height)
    {
        var rates = new SortedSet<int>();
        for (int i = 0; i < 512; i++)
        {
            var mode = CreateMode();
            if (!EnumDisplaySettings(null, i, ref mode))
                break;
            if (mode.dmPelsWidth == width && mode.dmPelsHeight == height && mode.dmDisplayFrequency > 1)
                rates.Add(mode.dmDisplayFrequency);
        }
        return rates.ToArray();
    }

    private static DevMode CreateMode() => new()
    {
        dmDeviceName = new string('\0', 32),
        dmFormName = new string('\0', 32),
        dmSize = (short)Marshal.SizeOf<DevMode>()
    };
}
