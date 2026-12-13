using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace LaptopCheck;

/// <summary>
/// Компактный тёмный список выбора. Не использует системную рамку ComboBox,
/// которая на некоторых версиях Windows выглядит устаревшей и выбивается из темы.
/// </summary>
internal sealed class DarkPicker : Control
{
    private readonly List<string> _items = new();
    private int _selectedIndex = -1;

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public List<string> Items => _items;

    public event EventHandler? SelectedIndexChanged;

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            int next = value >= 0 && value < _items.Count ? value : -1;
            if (_selectedIndex == next) return;
            _selectedIndex = next;
            Invalidate();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public DarkPicker()
    {
        SetStyle(ControlStyles.UserPaint |
                 ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw |
                 ControlStyles.Selectable, true);

        Size = new Size(220, 30);
        MinimumSize = new Size(0, 30);
        Font = new Font("Segoe UI", 9f);
        ForeColor = AppTheme.PrimaryText;
        BackColor = AppTheme.Surface;
        Cursor = Cursors.Hand;
        TabStop = true;
        AccessibleRole = AccessibleRole.ComboBox;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        var bounds = new RectangleF(0.8f, 0.8f,
            Math.Max(1, ClientSize.Width - 1.6f),
            Math.Max(1, ClientSize.Height - 1.6f));

        using var path = CreateRoundedPath(bounds, 6f);
        using var fill = new SolidBrush(Enabled ? AppTheme.Surface : Color.FromArgb(34, 43, 56));
        using var border = new Pen(Focused ? Color.FromArgb(112, 178, 255) : AppTheme.ButtonBorder, Focused ? 1.25f : 0.9f);
        g.FillPath(fill, path);
        g.DrawPath(border, path);

        string caption = _selectedIndex >= 0 && _selectedIndex < _items.Count
            ? _items[_selectedIndex]
            : "Выберите устройство";

        var textBounds = new Rectangle(10, 1, Math.Max(1, Width - 36), Height - 2);
        TextRenderer.DrawText(
            g,
            caption,
            Font,
            textBounds,
            Enabled ? ForeColor : AppTheme.SecondaryText,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
            TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        using var arrowPen = new Pen(Enabled ? AppTheme.SecondaryText : Color.FromArgb(90, 103, 120), 1.8f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };
        float x = Width - 18;
        float y = Height / 2f - 2f;
        g.DrawLine(arrowPen, x - 4, y, x, y + 4);
        g.DrawLine(arrowPen, x, y + 4, x + 4, y);
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        ShowPopup();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        if (e.KeyCode is Keys.Enter or Keys.F4 || (e.Alt && e.KeyCode == Keys.Down))
        {
            ShowPopup();
            e.Handled = true;
            return;
        }

        if (_items.Count == 0) return;

        if (e.KeyCode == Keys.Down)
            SelectedIndex = Math.Min(_items.Count - 1, _selectedIndex + 1);
        else if (e.KeyCode == Keys.Up)
            SelectedIndex = _selectedIndex < 0 ? 0 : Math.Max(0, _selectedIndex - 1);
    }

    private void ShowPopup()
    {
        if (!Enabled || IsDisposed || _items.Count == 0) return;

        var popup = new Form
        {
            FormBorderStyle = FormBorderStyle.None,
            ShowInTaskbar = false,
            StartPosition = FormStartPosition.Manual,
            BackColor = AppTheme.ButtonBorder,
            Padding = new Padding(1),
            AutoScaleMode = AutoScaleMode.None,
            Size = new Size(Math.Max(160, Width), Math.Min(212, _items.Count * 28 + 2))
        };

        var list = new ListBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 28,
            IntegralHeight = false,
            BackColor = AppTheme.Surface,
            ForeColor = AppTheme.PrimaryText,
            Font = Font,
            SelectionMode = SelectionMode.One,
            HorizontalScrollbar = false
        };
        list.Items.AddRange(_items.Cast<object>().ToArray());
        if (_selectedIndex >= 0) list.SelectedIndex = _selectedIndex;

        list.DrawItem += (_, args) =>
        {
            if (args.Index < 0 || args.Index >= list.Items.Count) return;

            bool selected = (args.State & DrawItemState.Selected) == DrawItemState.Selected;
            Color background = selected ? AppTheme.ButtonActive : AppTheme.Surface;
            using var brush = new SolidBrush(background);
            args.Graphics.FillRectangle(brush, args.Bounds);

            string text = Convert.ToString(list.Items[args.Index]) ?? string.Empty;
            TextRenderer.DrawText(
                args.Graphics,
                text,
                list.Font,
                Rectangle.Inflate(args.Bounds, -10, 0),
                AppTheme.PrimaryText,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        };

        void ChooseCurrent()
        {
            if (list.SelectedIndex >= 0)
                SelectedIndex = list.SelectedIndex;
            if (!popup.IsDisposed) popup.Close();
        }

        list.MouseUp += (_, args) =>
        {
            int index = list.IndexFromPoint(args.Location);
            if (index >= 0)
            {
                list.SelectedIndex = index;
                ChooseCurrent();
            }
        };
        list.KeyDown += (_, args) =>
        {
            if (args.KeyCode == Keys.Enter)
            {
                ChooseCurrent();
                args.Handled = true;
            }
            else if (args.KeyCode == Keys.Escape)
            {
                popup.Close();
                args.Handled = true;
            }
        };

        popup.Controls.Add(list);
        popup.Deactivate += (_, _) =>
        {
            if (!popup.IsDisposed) popup.Close();
        };
        popup.FormClosed += (_, _) => popup.Dispose();

        Point location = PointToScreen(new Point(0, Height));
        Rectangle workingArea = Screen.FromControl(this).WorkingArea;
        if (location.Y + popup.Height > workingArea.Bottom)
            location.Y = PointToScreen(Point.Empty).Y - popup.Height;
        location.X = Math.Max(workingArea.Left,
            Math.Min(location.X, workingArea.Right - popup.Width));
        location.Y = Math.Max(workingArea.Top,
            Math.Min(location.Y, workingArea.Bottom - popup.Height));
        popup.Location = location;

        Form? ownerForm = FindForm();
        if (ownerForm != null) popup.Show(ownerForm);
        else popup.Show();
        list.Focus();
    }

    private static GraphicsPath CreateRoundedPath(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        float diameter = Math.Min(radius * 2f, Math.Min(bounds.Width, bounds.Height));
        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }
}
