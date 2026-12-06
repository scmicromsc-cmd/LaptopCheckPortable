using System.Runtime.InteropServices;

namespace LaptopCheck;

internal static class AppTheme
{
    public static readonly Color WindowBackground = Color.FromArgb(17, 24, 39);
    public static readonly Color Surface = Color.FromArgb(27, 36, 51);
    public static readonly Color ButtonFace = Color.FromArgb(38, 53, 72);
    public static readonly Color ButtonBorder = Color.FromArgb(91, 112, 139);
    public static readonly Color ButtonHover = Color.FromArgb(53, 75, 101);
    public static readonly Color ButtonPressed = Color.FromArgb(37, 99, 235);
    public static readonly Color PrimaryText = Color.FromArgb(235, 241, 249);
    public static readonly Color SecondaryText = Color.FromArgb(153, 167, 187);


    public static void ApplyWindowChrome(Form form)
    {
        void Apply()
        {
            if (!form.IsHandleCreated) return;
            try
            {
                int enabled = 1;
                int result = DwmSetWindowAttribute(form.Handle, 20, ref enabled, sizeof(int));
                if (result != 0)
                    DwmSetWindowAttribute(form.Handle, 19, ref enabled, sizeof(int));
            }
            catch { }
        }

        form.HandleCreated += (_, _) => Apply();
        if (form.IsHandleCreated) Apply();
    }

    public static void ApplyDarkScrollBars(Control control)
    {
        void Apply()
        {
            if (!control.IsHandleCreated) return;
            try { SetWindowTheme(control.Handle, "DarkMode_Explorer", null); }
            catch { }
        }

        control.HandleCreated += (_, _) => Apply();
        if (control.IsHandleCreated) Apply();
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(
        IntPtr window, int attribute, ref int value, int valueSize);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(
        IntPtr window, string? applicationName, string? idList);

    public static void StyleButton(Button button)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.UseVisualStyleBackColor = false;
        button.BackColor = ButtonFace;
        button.ForeColor = PrimaryText;
        button.Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Regular, GraphicsUnit.Point);
        button.Padding = new Padding(8, 2, 8, 2);
        button.Cursor = Cursors.Hand;
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.BorderColor = ButtonBorder;
        button.FlatAppearance.MouseOverBackColor = ButtonHover;
        button.FlatAppearance.MouseDownBackColor = ButtonPressed;
        ApplyRoundedRegion(button);
        button.Resize += (_, _) => ApplyRoundedRegion(button);
    }

    private static void ApplyRoundedRegion(Button button)
    {
        if (button.Width < 4 || button.Height < 4) return;

        int radius = Math.Min(8, Math.Max(2, Math.Min(button.Width, button.Height) / 4));
        int diameter = radius * 2;
        using var path = new System.Drawing.Drawing2D.GraphicsPath();
        path.AddArc(0, 0, diameter, diameter, 180, 90);
        path.AddArc(button.Width - diameter - 1, 0, diameter, diameter, 270, 90);
        path.AddArc(button.Width - diameter - 1, button.Height - diameter - 1, diameter, diameter, 0, 90);
        path.AddArc(0, button.Height - diameter - 1, diameter, diameter, 90, 90);
        path.CloseFigure();

        var oldRegion = button.Region;
        button.Region = new Region(path);
        oldRegion?.Dispose();
    }
}
