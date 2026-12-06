using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace LaptopCheck;

internal static class AppTheme
{
    public static readonly Color WindowBackground = Color.FromArgb(17, 24, 39);
    public static readonly Color Surface = Color.FromArgb(27, 36, 51);
    public static readonly Color ButtonFace = Color.FromArgb(35, 47, 65);
    public static readonly Color ButtonBorder = Color.FromArgb(67, 85, 106);
    public static readonly Color ButtonHover = Color.FromArgb(48, 65, 86);
    public static readonly Color ButtonPressed = Color.FromArgb(43, 74, 109);
    public static readonly Color ButtonActive = Color.FromArgb(43, 61, 82);
    public static readonly Color PrimaryText = Color.FromArgb(235, 241, 249);
    public static readonly Color SecondaryText = Color.FromArgb(153, 167, 187);
    private static readonly Color SubtleShadow = Color.FromArgb(42, 0, 0, 0);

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

    public static void StyleComboBox(ComboBox combo)
    {
        combo.DropDownStyle = ComboBoxStyle.DropDownList;
        combo.DrawMode = DrawMode.OwnerDrawFixed;
        combo.FlatStyle = FlatStyle.Flat;
        combo.BackColor = Surface;
        combo.ForeColor = PrimaryText;
        combo.Font = new Font("Segoe UI", 9.5f);
        combo.ItemHeight = 25;
        combo.Height = 32;
        combo.MinimumSize = new Size(0, 32);
        combo.Margin = new Padding(0, 6, 0, 6);
        combo.IntegralHeight = false;
        combo.DropDownHeight = 240;
        combo.DrawItem += (_, e) =>
        {
            if (e.Bounds.Width <= 0 || e.Bounds.Height <= 0) return;

            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            Color back = selected ? ButtonActive : Surface;
            using (var brush = new SolidBrush(back))
                e.Graphics.FillRectangle(brush, e.Bounds);

            string text = e.Index >= 0 && e.Index < combo.Items.Count
                ? Convert.ToString(combo.Items[e.Index]) ?? string.Empty
                : combo.Text;
            TextRenderer.DrawText(
                e.Graphics,
                text,
                combo.Font,
                Rectangle.Inflate(e.Bounds, -8, 0),
                combo.Enabled ? PrimaryText : SecondaryText,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        };

        ApplyDarkScrollBars(combo);
    }

    public static void StyleButton(Button button)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.UseVisualStyleBackColor = false;
        button.BackColor = ButtonFace;
        button.ForeColor = PrimaryText;
        button.Font = new Font("Segoe UI Semibold", 9.25f, FontStyle.Regular, GraphicsUnit.Point);
        button.Padding = new Padding(8, 1, 8, 1);
        button.Cursor = Cursors.Hand;
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = ButtonHover;
        button.FlatAppearance.MouseDownBackColor = ButtonPressed;

        bool hovered = false;
        bool pressed = false;
        button.MouseEnter += (_, _) => { hovered = true; button.Invalidate(); };
        button.MouseLeave += (_, _) => { hovered = false; pressed = false; button.Invalidate(); };
        button.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) { pressed = true; button.Invalidate(); } };
        button.MouseUp += (_, _) => { pressed = false; button.Invalidate(); };

        // Единая собственная отрисовка вместо плоской системной рамки и Region,
        // которые давали заметные полосы по краям на некоторых масштабах DPI.
        button.Paint += (_, e) =>
        {
            var graphics = e.Graphics;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.Clear(button.Parent?.BackColor ?? WindowBackground);

            var bounds = new RectangleF(1.0f, 1.0f,
                Math.Max(1, button.ClientSize.Width - 2.0f),
                Math.Max(1, button.ClientSize.Height - 4.0f));
            float radius = Math.Min(7f, Math.Max(3f, bounds.Height / 4.5f));

            var shadowBounds = bounds;
            shadowBounds.Offset(0, 2);
            using (var shadowPath = CreateRoundedPath(shadowBounds, radius))
            using (var shadowBrush = new SolidBrush(SubtleShadow))
                graphics.FillPath(shadowBrush, shadowPath);

            Color face = pressed ? ButtonPressed : hovered ? ButtonHover : button.BackColor;
            if (!button.Enabled) face = Color.FromArgb(40, 49, 62);

            using (var facePath = CreateRoundedPath(bounds, radius))
            using (var faceBrush = new SolidBrush(face))
            using (var borderPen = new Pen(button.Enabled ? ButtonBorder : Color.FromArgb(65, 73, 84), 0.8f))
            {
                graphics.FillPath(faceBrush, facePath);
                graphics.DrawPath(borderPen, facePath);
            }

            if (!string.IsNullOrEmpty(button.Text))
            {
                var textBounds = Rectangle.Inflate(button.ClientRectangle, -7, -2);
                TextRenderer.DrawText(
                    graphics,
                    button.Text,
                    button.Font,
                    textBounds,
                    button.Enabled ? button.ForeColor : SecondaryText,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        };
    }

    private static GraphicsPath CreateRoundedPath(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        float diameter = Math.Min(radius * 2f, Math.Min(bounds.Width, bounds.Height));
        if (diameter < 2f)
        {
            path.AddRectangle(bounds);
            return path;
        }

        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(
        IntPtr window, int attribute, ref int value, int valueSize);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(
        IntPtr window, string? applicationName, string? idList);
}
