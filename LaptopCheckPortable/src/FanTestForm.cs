using LaptopCheck.Services;

namespace LaptopCheck;

public sealed class FanTestForm : Form
{
    private static readonly Color Back = AppTheme.WindowBackground;
    private static readonly Color Panel = AppTheme.Surface;
    private static readonly Color TextColor = AppTheme.PrimaryText;
    private static readonly Color Muted = AppTheme.SecondaryText;

    private readonly TemperatureService _service;
    private readonly DarkPicker _fans = new();
    private readonly List<TemperatureService.FanReading> _fanReadings = new();
    private readonly Label _rpm = new();
    private readonly Label _status = new();
    private readonly Button _fullSpeed = new();
    private readonly Button _auto = new();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };
    private readonly HashSet<string> _changedFans = new(StringComparer.Ordinal);
    private string? _manualFanId;
    private DateTime _manualUntil;
    private bool _updatingList;
    private bool _refreshing;

    public FanTestForm(TemperatureService service)
    {
        _service = service;
        Text = "сц micro — проверка вентиляторов";
        Size = new Size(650, 390);
        MinimumSize = new Size(560, 340);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Back;
        ForeColor = TextColor;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        UpdateStyles();
        Font = new Font("Segoe UI", 9.5f);
        AppTheme.ApplyWindowChrome(this);
        BuildLayout();

        _fans.SelectedIndexChanged += (_, _) =>
        {
            if (_updatingList) return;
            string? selectedId = SelectedFan?.Id;
            if (_manualFanId is not null && _manualFanId != selectedId)
                RestoreFan(_manualFanId, "");
            UpdateSelectedFan();
        };
        _timer.Tick += async (_, _) => await RefreshFansAsync();
        Shown += (_, _) =>
        {
            _rpm.Text = "Поиск вентиляторов…";
            _status.Text = "Получаем показания датчиков. Окно уже готово к работе.";
            _fullSpeed.Enabled = false;
            _auto.Enabled = false;
            _timer.Start();
            BeginInvoke(new Action(async () => await RefreshFansAsync()));
        };
        FormClosing += (_, e) =>
        {
            _timer.Stop();
            if (!RestoreAllFans())
            {
                e.Cancel = true;
                _timer.Start();
            }
        };
        FormClosed += (_, _) =>
        {
            _timer.Stop();
            _timer.Dispose();
        };
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(16),
            ColumnCount = 1, RowCount = 6, BackColor = Back
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        Controls.Add(root);

        root.Controls.Add(new Label
        {
            Text = "Выберите вентилятор для отдельной проверки",
            Dock = DockStyle.Fill, Font = new Font("Segoe UI Semibold", 14),
            ForeColor = TextColor, TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

        _fans.Dock = DockStyle.Fill;
        root.Controls.Add(_fans, 0, 1);

        var rpmPanel = new Panel { Dock = DockStyle.Fill, BackColor = Panel, Padding = new Padding(14) };
        _rpm.Dock = DockStyle.Fill;
        _rpm.Font = new Font("Segoe UI Semibold", 27);
        _rpm.ForeColor = TextColor;
        _rpm.TextAlign = ContentAlignment.MiddleCenter;
        rpmPanel.Controls.Add(_rpm);
        root.Controls.Add(rpmPanel, 0, 2);

        var controls = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, BackColor = Back,
            FlowDirection = FlowDirection.LeftToRight, WrapContents = false
        };
        _fullSpeed.Text = "100% на 10 секунд";
        _fullSpeed.Width = 170; _fullSpeed.Height = 36;
        AppTheme.StyleButton(_fullSpeed);
        _fullSpeed.Click += (_, _) => SetFullSpeed();
        _auto.Text = "Автоматический режим";
        _auto.Width = 180; _auto.Height = 36;
        AppTheme.StyleButton(_auto);
        _auto.Click += (_, _) => RestoreSelectedFan();
        controls.Controls.Add(_fullSpeed);
        controls.Controls.Add(_auto);
        root.Controls.Add(controls, 0, 3);

        _status.Dock = DockStyle.Fill;
        _status.ForeColor = Muted;
        _status.TextAlign = ContentAlignment.TopLeft;
        _status.Padding = new Padding(2, 8, 2, 0);
        root.Controls.Add(_status, 0, 4);

        var footer = new Panel { Dock = DockStyle.Fill, BackColor = Back };
        var close = new Button { Text = "Закрыть", Width = 110, Height = 36, Dock = DockStyle.Right };
        AppTheme.StyleButton(close);
        close.Click += (_, _) => Close();
        footer.Controls.Add(close);
        root.Controls.Add(footer, 0, 5);
    }

    private async Task RefreshFansAsync()
    {
        if (_refreshing || IsDisposed || !IsHandleCreated) return;
        _refreshing = true;
        try
        {
            var readings = await Task.Run(() => _service.ReadFanSensors());
            if (IsDisposed || !IsHandleCreated) return;
            string? selectedId = SelectedFan?.Id;
            _updatingList = true;
            try
            {
                _fans.SelectedIndex = -1;
                _fans.Items.Clear();
                _fanReadings.Clear();
                foreach (var fan in readings)
                {
                    _fanReadings.Add(fan);
                    _fans.Items.Add(fan.Name);
                }
                if (selectedId is not null)
                {
                    int index = _fanReadings.FindIndex(item => item.Id == selectedId);
                    if (index >= 0) _fans.SelectedIndex = index;
                }
                if (_fans.SelectedIndex < 0 && _fans.Items.Count > 0) _fans.SelectedIndex = 0;
            }
            finally { _updatingList = false; }

            if (readings.Count == 0)
            {
                _rpm.Text = "Нет данных об оборотах";
                _status.Text = "Датчики оборотов не обнаружены. Вентиляторы могут работать, но производитель не предоставляет их показания через доступный интерфейс.";
                _fullSpeed.Enabled = false; _auto.Enabled = false;
                return;
            }

            if (_manualFanId is not null && DateTime.Now >= _manualUntil)
                RestoreFan(_manualFanId, "Проверка завершена: автоматический режим восстановлен.");
            UpdateSelectedFan();
        }
        catch (Exception ex)
        {
            if (IsDisposed || !IsHandleCreated) return;
            _rpm.Text = "Не удалось прочитать обороты";
            _status.Text = ex.Message;
            _fullSpeed.Enabled = false; _auto.Enabled = false;
        }
        finally
        {
            _refreshing = false;
        }
    }

    private TemperatureService.FanReading? SelectedFan =>
        _fans.SelectedIndex >= 0 && _fans.SelectedIndex < _fanReadings.Count
            ? _fanReadings[_fans.SelectedIndex]
            : null;

    private void UpdateSelectedFan()
    {
        if (SelectedFan is not TemperatureService.FanReading fan)
        {
            _rpm.Text = "Нет выбранного вентилятора";
            _status.Text = "Выберите обнаруженный вентилятор.";
            _fullSpeed.Enabled = false; _auto.Enabled = false;
            return;
        }

        _rpm.Text = fan.Rpm.HasValue ? $"{fan.Rpm.Value:0} об/мин" : "Нет данных об оборотах";
        bool manual = _manualFanId == fan.Id;
        _fullSpeed.Enabled = fan.CanControl && !manual;
        _auto.Enabled = fan.CanControl && manual;
        if (manual)
        {
            int seconds = Math.Max(0, (int)Math.Ceiling((_manualUntil - DateTime.Now).TotalSeconds));
            _status.Text = $"Выбран: {fan.Name}. Установлено 100%; возврат в автоматический режим через {seconds} сек.";
        }
        else if (fan.CanControl)
            _status.Text = $"Выбран: {fan.Name}. Управление поддерживается. 100% включается на 10 секунд, затем автоматически восстанавливается режим BIOS.";
        else
            _status.Text = $"Выбран: {fan.Name}. Обороты доступны для наблюдения, но оборудование не предоставляет безопасное управление этим вентилятором.";
    }

    private void SetFullSpeed()
    {
        if (SelectedFan is not TemperatureService.FanReading fan || !fan.CanControl) return;
        if (_manualFanId is not null && _manualFanId != fan.Id) RestoreFan(_manualFanId, "");
        _changedFans.Add(fan.Id);
        try
        {
            _service.SetFanSpeed(fan.Id, 100);
            _manualFanId = fan.Id;
            _manualUntil = DateTime.Now.AddSeconds(10);
            UpdateSelectedFan();
        }
        catch (Exception ex)
        {
            bool restored = RestoreFan(fan.Id, "");
            _status.Text = "Не удалось изменить скорость: " + ex.Message +
                (restored ? " Автоматический режим сохранён." : " Не удалось подтвердить автоматический режим; не закрывайте окно до восстановления.");
        }
    }

    private void RestoreSelectedFan()
    {
        if (SelectedFan is TemperatureService.FanReading fan)
            RestoreFan(fan.Id, "Автоматический режим восстановлен.");
        UpdateSelectedFan();
    }

    private bool RestoreFan(string fanId, string message)
    {
        try
        {
            _service.SetFanAuto(fanId);
            _changedFans.Remove(fanId);
            if (_manualFanId == fanId) _manualFanId = null;
            if (!string.IsNullOrWhiteSpace(message)) _status.Text = message;
            return true;
        }
        catch (Exception ex)
        {
            _status.Text = "Не удалось вернуть автоматический режим: " + ex.Message +
                ". Проверьте режим охлаждения в BIOS или фирменной утилите производителя.";
            return false;
        }
    }

    private bool RestoreAllFans()
    {
        var errors = new List<string>();
        foreach (string fanId in _changedFans.ToArray())
            if (!RestoreFan(fanId, ""))
                errors.Add(fanId);

        if (errors.Count == 0) return true;

        MessageBox.Show(this,
            "Не удалось подтвердить возврат вентиляторов в автоматический режим. " +
            "Окно оставлено открытым, чтобы можно было повторить возврат. " +
            "Если ошибка повторяется, переключите охлаждение в автоматический режим " +
            "через BIOS или фирменную утилиту производителя.\n\n" +
            "Количество вентиляторов: " + errors.Count,
            "Проверка вентиляторов",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);
        return false;
    }
}