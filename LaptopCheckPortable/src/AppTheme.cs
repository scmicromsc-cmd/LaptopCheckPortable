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
    }
}
