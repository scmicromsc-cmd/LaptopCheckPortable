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
    private static readonly Color QuickTileFace = Color.FromArgb(30, 42, 59);
    private static readonly Color QuickTileHover = Color.FromArgb(42, 57, 77);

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


    public static void StyleSegmentButton(Button button)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.UseVisualStyleBackColor = false;
        button.BackColor = Surface;
        button.ForeColor = PrimaryText;
        button.Font = new Font("Segoe UI Semibold", 9.25f);
        button.FlatAppearance.BorderSize = 0;
        button.Cursor = Cursors.Hand;
        button.Padding = new Padding(8, 1, 8, 1);
        button.Tag = false;

        bool hovered = false;
        button.MouseEnter += (_, _) => { hovered = true; button.Invalidate(); };
        button.MouseLeave += (_, _) => { hovered = false; button.Invalidate(); };

        button.Paint += (_, e) =>
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(button.Parent?.BackColor ?? WindowBackground);

            var bounds = new RectangleF(1f, 1f,
                Math.Max(1, button.ClientSize.Width - 2f),
                Math.Max(1, button.ClientSize.Height - 2f));
            bool active = button.Tag is bool value && value;
            Color face = active ? ButtonActive : hovered ? ButtonHover : Surface;

            using var path = CreateRoundedPath(bounds, 7f);
            using var brush = new SolidBrush(face);
            using var border = new Pen(active ? Color.FromArgb(91, 125, 164) : ButtonBorder, 0.8f);
            g.FillPath(brush, path);
            g.DrawPath(border, path);

            TextRenderer.DrawText(
                g, button.Text, button.Font,
                Rectangle.Inflate(button.ClientRectangle, -6, -2),
                button.Enabled ? PrimaryText : SecondaryText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        };
    }

    public static void SetSegmentButtonActive(Button button, bool active)
    {
        button.Tag = active;
        button.Invalidate();
    }

    public static void StyleQuickTestButton(Button button, string title, string iconName)
    {
        button.Text = string.Empty;
        button.AccessibleName = title;
        button.FlatStyle = FlatStyle.Flat;
        button.UseVisualStyleBackColor = false;
        button.BackColor = QuickTileFace;
        button.ForeColor = PrimaryText;
        button.Font = new Font("Segoe UI Semibold", 9.25f);
        button.FlatAppearance.BorderSize = 0;
        button.Cursor = Cursors.Hand;
        button.Padding = Padding.Empty;

        bool hovered = false;
        bool pressed = false;
        button.MouseEnter += (_, _) => { hovered = true; button.Invalidate(); };
        button.MouseLeave += (_, _) => { hovered = false; pressed = false; button.Invalidate(); };
        button.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) { pressed = true; button.Invalidate(); } };
        button.MouseUp += (_, _) => { pressed = false; button.Invalidate(); };

        button.Paint += (_, e) =>
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(button.Parent?.BackColor ?? WindowBackground);

            var bounds = new RectangleF(1f, 1f,
                Math.Max(1, button.ClientSize.Width - 2f),
                Math.Max(1, button.ClientSize.Height - 4f));
            using (var shadowPath = CreateRoundedPath(new RectangleF(bounds.X, bounds.Y + 2, bounds.Width, bounds.Height), 8f))
            using (var shadowBrush = new SolidBrush(SubtleShadow))
                g.FillPath(shadowBrush, shadowPath);

            Color face = pressed ? ButtonPressed : hovered ? QuickTileHover : QuickTileFace;
            if (!button.Enabled) face = Color.FromArgb(39, 48, 61);
            using (var facePath = CreateRoundedPath(bounds, 8f))
            using (var faceBrush = new SolidBrush(face))
            using (var borderPen = new Pen(hovered ? Color.FromArgb(101, 130, 164) : Color.FromArgb(56, 73, 94), 0.8f))
            {
                g.FillPath(faceBrush, facePath);
                g.DrawPath(borderPen, facePath);
            }

            Size textSize = TextRenderer.MeasureText(
                title, button.Font, Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            const int iconSize = 34;
            var iconBounds = new Rectangle(
                (button.ClientSize.Width - iconSize) / 2,
                3,
                iconSize,
                iconSize);
            var textBounds = new Rectangle(
                4,
                button.ClientSize.Height - textSize.Height - 5,
                button.ClientSize.Width - 8,
                textSize.Height + 2);
            TextRenderer.DrawText(
                g, title, button.Font, textBounds,
                button.Enabled ? PrimaryText : SecondaryText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            DrawIcon(g, iconName, iconBounds, PrimaryText, 1.45f);
        };
    }

    public static void DrawIcon(Graphics graphics, string name, Rectangle bounds, Color color, float strokeWidth = 2.2f)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0) return;

        GraphicsState state = graphics.Save();
        try
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TranslateTransform(bounds.X, bounds.Y);
            graphics.ScaleTransform(bounds.Width / 24f, bounds.Height / 24f);

            using var pen = new Pen(color, strokeWidth)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };

            switch (name)
            {
                case "keyboard":
                    // Individual keycaps make the silhouette read as a real keyboard.
                    DrawRoundedOutline(graphics, pen, 1.5f, 4f, 21f, 16f, 2.2f);
                    for (int row = 0; row < 3; row++)
                    {
                        for (int col = 0; col < 5; col++)
                        {
                            float x = 3.2f + col * 3.45f;
                            float y = 6.1f + row * 3.25f;
                            DrawRoundedOutline(graphics, pen, x, y, 2.55f, 2.25f, 0.55f);
                        }
                    }
                    DrawRoundedOutline(graphics, pen, 3.2f, 16.1f, 3.1f, 2.0f, 0.5f);
                    DrawRoundedOutline(graphics, pen, 7.1f, 16.1f, 9.8f, 2.0f, 0.6f);
                    DrawRoundedOutline(graphics, pen, 17.4f, 16.1f, 3.1f, 2.0f, 0.5f);
                    break;

                case "display":
                    DrawRoundedOutline(graphics, pen, 2.5f, 2.5f, 19f, 15f, 1.8f);
                    graphics.DrawLine(pen, 12f, 17.5f, 12f, 20f);
                    graphics.DrawLine(pen, 7f, 21f, 17f, 21f);
                    using (var accent = new Pen(Color.FromArgb(239, 68, 68), 1.5f))
                    {
                        accent.StartCap = LineCap.Round;
                        accent.EndCap = LineCap.Round;
                        graphics.DrawLine(accent, 8f, 12.5f, 11f, 9.5f);
                        graphics.DrawLine(accent, 11f, 9.5f, 14f, 12.5f);
                    }
                    break;

                case "camera":
                    DrawRoundedOutline(graphics, pen, 2.5f, 7f, 19f, 13f, 2.2f);
                    graphics.DrawLine(pen, 7f, 7f, 9f, 4.5f);
                    graphics.DrawLine(pen, 9f, 4.5f, 15f, 4.5f);
                    graphics.DrawLine(pen, 15f, 4.5f, 17f, 7f);
                    graphics.DrawEllipse(pen, 8f, 9.5f, 8f, 8f);
                    using (var accent = new SolidBrush(Color.FromArgb(239, 68, 68)))
                        graphics.FillEllipse(accent, 17f, 8.8f, 2.2f, 2.2f);
                    break;

                case "battery":
                    DrawRoundedOutline(graphics, pen, 2f, 6f, 18f, 12f, 2f);
                    graphics.DrawLine(pen, 20f, 10f, 22f, 10f);
                    graphics.DrawLine(pen, 22f, 10f, 22f, 14f);
                    graphics.DrawLine(pen, 22f, 14f, 20f, 14f);
                    using (var charge = new Pen(Color.FromArgb(34, 197, 94), 2f))
                    {
                        charge.StartCap = LineCap.Round;
                        charge.EndCap = LineCap.Round;
                        graphics.DrawLine(charge, 12.5f, 7.8f, 9.5f, 12f);
                        graphics.DrawLine(charge, 9.5f, 12f, 13f, 12f);
                        graphics.DrawLine(charge, 13f, 12f, 10.5f, 16.2f);
                    }
                    break;

                case "smart":
                    // A platter and spindle, with a separate green health check.
                    graphics.DrawEllipse(pen, 2.2f, 2.2f, 19.6f, 19.6f);
                    graphics.DrawEllipse(pen, 6.7f, 6.7f, 10.6f, 10.6f);
                    graphics.DrawEllipse(pen, 10.1f, 10.1f, 3.8f, 3.8f);
                    using (var accent = new Pen(Color.FromArgb(34, 197, 94), 2.1f))
                    {
                        accent.StartCap = LineCap.Round;
                        accent.EndCap = LineCap.Round;
                        accent.LineJoin = LineJoin.Round;
                        graphics.DrawLine(accent, 14.9f, 18.1f, 17.1f, 20.1f);
                        graphics.DrawLine(accent, 17.1f, 20.1f, 21.7f, 14.9f);
                    }
                    break;
                case "hard-drive":
                    DrawRoundedOutline(graphics, pen, 2f, 3f, 20f, 18f, 2f);
                    graphics.DrawLine(pen, 5f, 7f, 19f, 7f);
                    graphics.DrawLine(pen, 5f, 11f, 14f, 11f);
                    graphics.DrawLine(pen, 5f, 15f, 11f, 15f);
                    graphics.DrawEllipse(pen, 16.5f, 13.5f, 2.8f, 2.8f);
                    graphics.DrawLine(pen, 6f, 21f, 6f, 22f);
                    graphics.DrawLine(pen, 18f, 21f, 18f, 22f);
                    break;

                case "fan":
                    // Five broad swept blades around a clear central hub; no outer ring.
                    for (int i = 0; i < 5; i++)
                    {
                        GraphicsState bladeState = graphics.Save();
                        try
                        {
                            graphics.TranslateTransform(12f, 12f);
                            graphics.RotateTransform(i * 72f);
                            using var blade = new GraphicsPath();
                            blade.AddBezier(-1.2f, -1.8f, -3.2f, -3.8f, -4.7f, -7.4f, -2.4f, -9.4f);
                            blade.AddBezier(-2.4f, -9.4f, 1.2f, -10.0f, 2.8f, -6.4f, 2.0f, -3.5f);
                            blade.AddBezier(2.0f, -3.5f, 1.5f, -2.4f, 1.1f, -1.8f, 0.8f, -1.3f);
                            blade.CloseFigure();
                            using var bladeFill = new SolidBrush(Color.FromArgb(42, color));
                            graphics.FillPath(bladeFill, blade);
                            graphics.DrawPath(pen, blade);
                        }
                        finally
                        {
                            graphics.Restore(bladeState);
                        }
                    }
                    graphics.DrawEllipse(pen, 9.3f, 9.3f, 5.4f, 5.4f);
                    using (var hub = new SolidBrush(Color.FromArgb(239, 68, 68)))
                        graphics.FillEllipse(hub, 11.1f, 11.1f, 1.8f, 1.8f);
                    break;

                case "audio-lines":
                case "audio":
                case "speaker":
                    using (var speaker = new GraphicsPath())
                    {
                        speaker.AddLines(new[]
                        {
                            new PointF(2.5f, 9f), new PointF(7f, 9f),
                            new PointF(12.5f, 4.8f), new PointF(12.5f, 19.2f),
                            new PointF(7f, 15f), new PointF(2.5f, 15f)
                        });
                        speaker.CloseFigure();
                        graphics.DrawPath(pen, speaker);
                    }
                    graphics.DrawArc(pen, 9.5f, 6.5f, 9f, 11f, -58f, 116f);
                    using (var accent = new Pen(Color.FromArgb(239, 68, 68), 1.8f))
                    {
                        accent.StartCap = LineCap.Round;
                        accent.EndCap = LineCap.Round;
                        graphics.DrawArc(accent, 9.5f, 3.2f, 14f, 17.6f, -58f, 116f);
                    }
                    break;

                default:
                    graphics.DrawEllipse(pen, 5f, 5f, 14f, 14f);
                    graphics.DrawLine(pen, 12f, 8f, 12f, 12f);
                    graphics.DrawLine(pen, 12f, 12f, 15f, 15f);
                    break;
            }
        }
        finally
        {
            graphics.Restore(state);
        }
    }

    private static void DrawRoundedOutline(Graphics graphics, Pen pen, float x, float y, float width, float height, float radius)
    {
        using var path = CreateRoundedPath(new RectangleF(x, y, width, height), radius);
        graphics.DrawPath(pen, path);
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
