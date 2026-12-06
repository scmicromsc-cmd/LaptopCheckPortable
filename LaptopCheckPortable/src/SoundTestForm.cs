using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace LaptopCheck;

public sealed class SoundTestForm : Form
{
    private static readonly Color Back = AppTheme.WindowBackground;
    private static readonly Color Panel = AppTheme.Surface;
    private static readonly Color TextColor = AppTheme.PrimaryText;
    private static readonly Color Muted = AppTheme.SecondaryText;
    private static readonly Color Green = Color.FromArgb(34, 197, 94);

    private readonly MMDeviceEnumerator _enumerator = new();
    private readonly ComboBox _devices = new();
    private readonly TableLayoutPanel _channels = new();
    private readonly Label _status = new();
    private readonly Label _details = new();
    private readonly System.Windows.Forms.Timer _stopTimer = new() { Interval = 1600 };
    private readonly List<MMDevice> _endpoints = new();
    private WasapiOut? _output;
    private int _channelCount;
    private int _sampleRate = 48000;

    public SoundTestForm()
    {
        Text = "Проверка динамиков";
        Size = new Size(760, 560);
        MinimumSize = new Size(620, 440);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Back;
        ForeColor = TextColor;
        Font = new Font("Segoe UI", 9.5f);

        BuildLayout();
        LoadDevices();
        _stopTimer.Tick += (_, _) => StopPlayback();
        FormClosed += (_, _) => Cleanup();
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(22),
            ColumnCount = 1,
            RowCount = 5,
            BackColor = Back
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        Controls.Add(root);

        root.Controls.Add(new Label
        {
            Text = "Проверка подключённых динамиков",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI Semibold", 17),
            ForeColor = TextColor,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

        var deviceRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            BackColor = Back
        };
        deviceRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        deviceRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        deviceRow.Controls.Add(MakeLabel("Устройство вывода"), 0, 0);
        _devices.Dock = DockStyle.Fill;
        _devices.DropDownStyle = ComboBoxStyle.DropDownList;
        _devices.BackColor = Panel;
        _devices.ForeColor = TextColor;
        _devices.SelectedIndexChanged += (_, _) => BuildChannelButtons();
        deviceRow.Controls.Add(_devices, 1, 0);
        root.Controls.Add(deviceRow, 0, 1);

        _details.Dock = DockStyle.Fill;
        _details.ForeColor = Muted;
        _details.TextAlign = ContentAlignment.MiddleLeft;
        root.Controls.Add(_details, 0, 2);

        var channelCard = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Panel,
            Padding = new Padding(16),
            AutoScroll = true
        };
        var channelTitle = new Label
        {
            Text = "Нажмите на канал, чтобы проверить соответствующий динамик",
            Dock = DockStyle.Top,
            Height = 34,
            ForeColor = TextColor,
            Font = new Font("Segoe UI Semibold", 10)
        };
        _channels.Dock = DockStyle.Fill;
        _channels.BackColor = Panel;
        _channels.Padding = new Padding(8);
        _channels.Margin = Padding.Empty;
        _channels.GrowStyle = TableLayoutPanelGrowStyle.FixedSize;
        channelCard.Controls.Add(_channels);
        channelCard.Controls.Add(channelTitle);
        root.Controls.Add(channelCard, 0, 3);

        var footer = new Panel { Dock = DockStyle.Fill, BackColor = Back };
        _status.Dock = DockStyle.Fill;
        _status.ForeColor = Muted;
        _status.TextAlign = ContentAlignment.MiddleLeft;
        var stop = new Button
        {
            Text = "Остановить звук",
            Dock = DockStyle.Right,
            Width = 150,
            FlatStyle = FlatStyle.Flat,
            BackColor = Panel,
            ForeColor = TextColor,
            Cursor = Cursors.Hand
        };
        AppTheme.StyleButton(stop);
        stop.Click += (_, _) => StopPlayback();
        footer.Controls.Add(_status);
        footer.Controls.Add(stop);
        root.Controls.Add(footer, 0, 4);
    }

    private void LoadDevices()
    {
        try
        {
            _devices.Items.Clear();
            foreach (var device in _enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
            {
                _endpoints.Add(device);
                _devices.Items.Add(device.FriendlyName);
            }

            if (_devices.Items.Count > 0)
                _devices.SelectedIndex = 0;
            else
                _status.Text = "Активные устройства вывода не обнаружены.";
        }
        catch (Exception ex)
        {
            _status.Text = "Не удалось получить список аудиоустройств: " + ex.Message;
        }
    }

    private void BuildChannelButtons()
    {
        StopPlayback();
        _channels.Controls.Clear();
        _channels.ColumnStyles.Clear();
        _channels.RowStyles.Clear();

        if (_devices.SelectedIndex < 0 || _devices.SelectedIndex >= _endpoints.Count)
            return;

        try
        {
            var format = _endpoints[_devices.SelectedIndex].AudioClient.MixFormat;
            _channelCount = Math.Max(1, format.Channels);
            _sampleRate = format.SampleRate > 0 ? format.SampleRate : 48000;
            _details.Text = $"Каналов, предоставленных Windows: {_channelCount} · Частота микширования: {_sampleRate} Гц";

            int columns = Math.Min(_channelCount, 4);
            int rows = (int)Math.Ceiling((double)_channelCount / columns);
            _channels.ColumnCount = columns;
            _channels.RowCount = rows;
            for (int c = 0; c < columns; c++)
                _channels.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / columns));
            for (int r = 0; r < rows; r++)
                _channels.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / rows));

            var names = GetChannelNames(_channelCount);
            int lastRowCount = _channelCount - (rows - 1) * columns;
            int lastRowOffset = (columns - lastRowCount) / 2;

            for (int i = 0; i < _channelCount; i++)
            {
                int channel = i;
                int row = i / columns;
                int column = i % columns;
                if (row == rows - 1) column += lastRowOffset;

                var button = new Button
                {
                    Text = "",
                    AccessibleName = names[channel],
                    Size = new Size(156, 142),
                    Anchor = AnchorStyles.None,
                    Margin = new Padding(8),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Panel,
                    ForeColor = TextColor,
                    Cursor = Cursors.Hand,
                    TabStop = false
                };
                AppTheme.StyleButton(button);
                button.BackColor = Panel;
                button.FlatAppearance.BorderSize = 0;
                button.FlatAppearance.MouseOverBackColor = Color.FromArgb(38, 53, 72);
                button.FlatAppearance.MouseDownBackColor = Color.FromArgb(37, 99, 235);
                button.Paint += (_, e) =>
                {
                    var bounds = button.ClientRectangle;
                    using var speakerFont = new Font("Segoe MDL2 Assets", 44, FontStyle.Regular, GraphicsUnit.Point);
                    using var labelFont = new Font("Segoe UI Semibold", 9.5f, FontStyle.Regular, GraphicsUnit.Point);
                    using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    using var speakerBrush = new SolidBrush(Color.FromArgb(112, 178, 255));
                    using var labelBrush = new SolidBrush(TextColor);
                    e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                    e.Graphics.DrawString("\uE767", speakerFont, speakerBrush,
                        new RectangleF(0, 10, bounds.Width, 76), format);
                    e.Graphics.DrawString(names[channel], labelFont, labelBrush,
                        new RectangleF(5, 91, bounds.Width - 10, 34), format);
                };
                button.Click += (_, _) => PlayChannel(channel, names[channel]);
                _channels.Controls.Add(button, column, row);
            }

            _status.Text = "Нажмите на значок нужного динамика. Перед тестом установите комфортную громкость Windows.";
        }
        catch (Exception ex)
        {
            _details.Text = "Не удалось прочитать формат устройства.";
            _status.Text = ex.Message;
        }
    }

    private static string[] GetChannelNames(int count)
    {
        string[] standard = count switch
        {
            1 => new[] { "Моно" },
            2 => new[] { "Левый", "Правый" },
            3 => new[] { "Левый", "Правый", "Центральный" },
            4 => new[] { "Передний левый", "Передний правый", "Тыловой левый", "Тыловой правый" },
            5 => new[] { "Передний левый", "Передний правый", "Центральный", "Тыловой левый", "Тыловой правый" },
            6 => new[] { "Передний левый", "Передний правый", "Центральный", "Сабвуфер (LFE)", "Тыловой левый", "Тыловой правый" },
            7 => new[] { "Передний левый", "Передний правый", "Центральный", "Сабвуфер (LFE)", "Тыловой левый", "Тыловой правый", "Центральный тыловой" },
            _ => new[] { "Передний левый", "Передний правый", "Центральный", "Сабвуфер (LFE)", "Тыловой левый", "Тыловой правый", "Боковой левый", "Боковой правый" }
        };

        if (count <= standard.Length) return standard;
        return Enumerable.Range(0, count).Select(i => i < standard.Length ? standard[i] : $"Канал {i + 1}").ToArray();
    }

    private void PlayChannel(int channel, string name)
    {
        StopPlayback();
        if (_devices.SelectedIndex < 0) return;

        try
        {
            var device = _endpoints[_devices.SelectedIndex];
            var provider = new IsolatedChannelProvider(_sampleRate, _channelCount, channel);
            _output = new WasapiOut(device, AudioClientShareMode.Shared, true, 100);
            _output.Init(new SampleToWaveProvider(provider));
            _output.Play();
            _status.Text = $"Воспроизводится тестовый звук: {name}.";
            _stopTimer.Start();
        }
        catch (Exception ex)
        {
            StopPlayback();
            _status.Text = "Ошибка воспроизведения: " + ex.Message;
        }
    }

    private void StopPlayback()
    {
        _stopTimer.Stop();
        try { _output?.Stop(); } catch { }
        _output?.Dispose();
        _output = null;
    }

    private static Label MakeLabel(string text) => new()
    {
        Text = text,
        Dock = DockStyle.Fill,
        ForeColor = Muted,
        TextAlign = ContentAlignment.MiddleLeft
    };

    private void Cleanup()
    {
        StopPlayback();
        foreach (var endpoint in _endpoints) endpoint.Dispose();
        _endpoints.Clear();
        _enumerator.Dispose();
        _stopTimer.Dispose();
    }

    private sealed class IsolatedChannelProvider : ISampleProvider
    {
        private readonly int _channels;
        private readonly int _target;
        private readonly int _totalFrames;
        private int _frame;

        public WaveFormat WaveFormat { get; }

        public IsolatedChannelProvider(int sampleRate, int channels, int target)
        {
            _channels = channels;
            _target = target;
            _totalFrames = (int)(sampleRate * 1.35);
            WaveFormat = NAudio.Wave.WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, channels);
        }

        public int Read(float[] buffer, int offset, int count)
        {
            int written = 0;
            int startFrame = _frame;
            while (written < count)
            {
                int channel = written % _channels;
                int frame = startFrame + written / _channels;
                float sample = 0;

                if (frame < _totalFrames && channel == _target)
                {
                    double time = (double)frame / WaveFormat.SampleRate;
                    double fadeIn = Math.Min(1d, time / 0.055d);
                    double remaining = (double)(_totalFrames - frame) / WaveFormat.SampleRate;
                    double fadeOut = Math.Min(1d, remaining / 0.16d);
                    double envelope = Math.Min(fadeIn, fadeOut);

                    // Короткая двухнотная звуковая последовательность вместо однотонного писка.
                    double frequency = time < 0.48d ? 523.25d : 659.25d;
                    double phaseTime = time < 0.48d ? time : time - 0.48d;
                    double noteEnvelope = time < 0.48d
                        ? Math.Min(1d, (0.48d - time) / 0.045d)
                        : Math.Min(1d, phaseTime / 0.035d);
                    sample = (float)(
                        Math.Sin(2d * Math.PI * frequency * phaseTime) *
                        0.24d * envelope * noteEnvelope);
                }

                buffer[offset + written] = sample;
                written++;
            }

            _frame += (written + _channels - 1) / _channels;
            return written;
        }
    }
}
