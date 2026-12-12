using System.Runtime.InteropServices;

namespace LaptopCheck;

public sealed class DisplayRefreshRateTestForm : Form
{
    private const int EnumCurrentSettings = -1;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplaySettings(string? deviceName, int modeNum, ref DevMode devMode);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DevMode
    {
        private const int CchDevName = 32;
        private const int CchFormName = 32;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = CchDevName)]
        public string dmDeviceName;
        public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
        public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = CchFormName)]
        public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }

    public DisplayRefreshRateTestForm()
    {
        Text = "сц micro — частота обновления экрана";
        Size = new Size(560, 420);
        MinimumSize = new Size(480, 340);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = AppTheme.WindowBackground;
        ForeColor = AppTheme.PrimaryText;
        Font = new Font("Segoe UI", 9.5f);
        AppTheme.ApplyWindowChrome(this);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(22),
            RowCount = 4,
            ColumnCount = 1,
            BackColor = AppTheme.WindowBackground
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 90));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        Controls.Add(root);

        root.Controls.Add(new Label
        {
            Text = "Проверка частоты обновления",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI Semibold", 16),
            ForeColor = AppTheme.PrimaryText,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

        var current = ReadCurrentMode();
        root.Controls.Add(new Label
        {
            Text = current is null
                ? "Не удалось получить текущий режим экрана."
                : $"{current.Value.Width} × {current.Value.Height}\nТекущая частота: {current.Value.Hz} Гц",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI Semibold", 18),
            ForeColor = AppTheme.PrimaryText,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 1);

        var supported = current is null ? Array.Empty<int>() : ReadSupportedRates(current.Value.Width, current.Value.Height);
        root.Controls.Add(new Label
        {
            Text = supported.Length == 0
                ? "Список поддерживаемых режимов недоступен."
                : "Доступные частоты для текущего разрешения:\n" + string.Join(" · ", supported.Select(x => x + " Гц")),
            Dock = DockStyle.Fill,
            ForeColor = AppTheme.SecondaryText,
            TextAlign = ContentAlignment.TopLeft,
            Padding = new Padding(0, 8, 0, 0)
        }, 0, 2);

        var close = new Button { Text = "Закрыть", Dock = DockStyle.Right, Width = 120 };
        AppTheme.StyleButton(close);
        close.Click += (_, _) => Close();
        root.Controls.Add(close, 0, 3);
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
