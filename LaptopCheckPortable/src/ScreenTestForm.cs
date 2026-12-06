namespace LaptopCheck;

public sealed class ScreenTestForm : Form
{
    private readonly Color[] _colors = { Color.Black, Color.White, Color.Red, Color.Lime, Color.Blue, Color.Gray, Color.Magenta, Color.Cyan, Color.Yellow };
    private readonly string[] _names = { "Чёрный", "Белый", "Красный", "Зелёный", "Синий", "Серый", "Пурпурный", "Голубой", "Жёлтый" };
    private int _index;
    private readonly Label _hint = new() { Dock = DockStyle.Bottom, Height = 42, TextAlign = ContentAlignment.MiddleCenter, BackColor = Color.FromArgb(25, 25, 25), ForeColor = Color.White, Font = new Font("Segoe UI", 10) };

    public ScreenTestForm()
    {
        Text = "Проверка экрана"; FormBorderStyle = FormBorderStyle.None; WindowState = FormWindowState.Maximized; TopMost = true; KeyPreview = true;
        Controls.Add(_hint); UpdateColor();
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); else if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Right) Next(); else if (e.KeyCode == Keys.Left) Previous(); };
        MouseClick += (_, _) => Next();
    }

    private void Next() { _index = (_index + 1) % _colors.Length; UpdateColor(); }
    private void Previous() { _index = (_index - 1 + _colors.Length) % _colors.Length; UpdateColor(); }
    private void UpdateColor() { BackColor = _colors[_index]; _hint.Text = $"{_names[_index]} · {_index + 1}/{_colors.Length}     Пробел / клик — дальше · ← назад · Esc — выход"; }
}
