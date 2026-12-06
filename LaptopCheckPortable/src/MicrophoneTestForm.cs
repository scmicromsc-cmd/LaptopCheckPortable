using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace LaptopCheck;

public sealed class MicrophoneTestForm : Form
{
    private static readonly Color Back = Color.FromArgb(17, 24, 39);
    private static readonly Color Panel = Color.FromArgb(27, 36, 51);
    private static readonly Color TextColor = Color.FromArgb(235, 241, 249);
    private static readonly Color Muted = Color.FromArgb(153, 167, 187);
    private readonly Label _status = new();
    private readonly Label _levelText = new();
    private readonly ProgressBar _level = new() { Minimum = 0, Maximum = 100, Height = 24 };
    private WasapiCapture? _capture;
    private MMDeviceEnumerator? _enumerator;

    public MicrophoneTestForm()
    {
        Text = "LaptopCheck — проверка микрофона";
        Size = new Size(620, 390);
        MinimumSize = new Size(520, 320);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Back;
        ForeColor = TextColor;
        Font = new Font("Segoe UI", 9.5f);
        BuildLayout();
        FormClosed += (_, _) => StopCapture();
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(24),
            ColumnCount = 1,
            RowCount = 5,
            BackColor = Back
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        Controls.Add(root);

        root.Controls.Add(new Label
        {
            Text = "Проверка входящего звука",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI Semibold", 17),
            ForeColor = TextColor,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

        _status.Text = "Нажмите «Начать проверку» и произнесите несколько слов.";
        _status.Dock = DockStyle.Fill;
        _status.ForeColor = Muted;
        _status.TextAlign = ContentAlignment.MiddleLeft;
        root.Controls.Add(_status, 0, 1);

        _levelText.Text = "Уровень сигнала";
        _levelText.Dock = DockStyle.Fill;
        _levelText.ForeColor = TextColor;
        _levelText.TextAlign = ContentAlignment.MiddleLeft;
        root.Controls.Add(_levelText, 0, 2);

        _level.Dock = DockStyle.Top;
        root.Controls.Add(_level, 0, 3);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Back
        };
        var start = MakeButton("Начать проверку");
        start.Click += (_, _) => StartCapture();
        var stop = MakeButton("Остановить");
        stop.Click += (_, _) => StopCapture();
        buttons.Controls.Add(start);
        buttons.Controls.Add(stop);
        root.Controls.Add(buttons, 0, 4);
    }

    private static Button MakeButton(string caption)
    {
        var b = new Button
        {
            TextColor = caption,
            Size = new Size(160, 38),
            FlatStyle = FlatStyle.Flat,
            BackColor = Panel,
            ForeColor = TextColor,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 5, 10, 0)
        };
        b.FlatAppearance.BorderColor = Color.FromArgb(48, 62, 82);
        return b;
    }

    private void StartCapture()
    {
        StopCapture();
        try
        {
            _enumerator = new MMDeviceEnumerator();
            var device = _enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Multimedia);
            _capture = new WasapiCapture(device);
            _capture.DataAvailable += CaptureOnDataAvailable;
            _capture.RecordingStopped += (_, e) =>
            {
                if (!IsDisposed && IsHandleCreated)
                    BeginInvoke(() => _status.Text = e.Exception == null
                        ? "Запись остановлена."
                        : "Ошибка микрофона: " + e.Exception.Message);
            };
            _capture.StartRecording();
            _status.Text = "Микрофон активен. Говорите — индикатор должен реагировать.";
        }
        catch (Exception ex)
        {
            StopCapture();
            _status.Text = "Не удалось запустить микрофон: " + ex.Message;
        }
    }

    private void CaptureOnDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (_capture == null || IsDisposed || !IsHandleCreated) return;

        double sum = 0;
        long samples = 0;
        var format = _capture.WaveFormat;

        if (format.Encoding == WaveFormatEncoding.IeeeFloat && format.BitsPerSample == 32)
        {
            for (int i = 0; i + 3 < e.BytesRecorded; i += 4)
            {
                float value = BitConverter.ToSingle(e.Buffer, i);
                if (!float.IsFinite(value)) continue;
                sum += value * value;
                samples++;
            }
        }
        else if (format.Encoding == WaveFormatEncoding.Pcm && format.BitsPerSample == 16)
        {
            for (int i = 0; i + 1 < e.BytesRecorded; i += 2)
            {
                short value = BitConverter.ToInt16(e.Buffer, i);
                double normalized = value / 32768d;
                sum += normalized * normalized;
                samples++;
            }
        }

        double rms = samples > 0 ? Math.Sqrt(sum / samples) : 0;
        int percent = Math.Clamp((int)(rms * 320), 0, 100);

        try
        {
            BeginInvoke(() =>
            {
                if (!IsDisposed)
                {
                    _level.Value = percent;
                    _levelText.Text = $"Уровень сигнала: {percent}%";
                }
            });
        }
        catch { }
    }

    private void StopCapture()
    {
        if (_capture != null)
        {
            try { _capture.StopRecording(); } catch { }
            _capture.Dispose();
            _capture = null;
        }
        _enumerator?.Dispose();
        _enumerator = null;
        if (!IsDisposed && _level != null) _level.Value = 0;
    }
}
