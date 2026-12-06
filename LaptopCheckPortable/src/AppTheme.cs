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

    public static void StyleButton(Button button)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.UseVisualStyleBackColor = false;
        button.BackColor = ButtonFace;
        button.ForeColor = PrimaryText;
        button.Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Regular, GraphicsUnit.Point);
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

        const int radius = 10;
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
