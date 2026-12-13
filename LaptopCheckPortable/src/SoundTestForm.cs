using NAudio.CoreAudioApi;
using NAudio.Wave;
using System.Threading;
using NAudio.Wave.SampleProviders;

namespace LaptopCheck;

public sealed class SoundTestForm : Form
{
    private static readonly Color Back = AppTheme.WindowBackground;
    private static readonly Color Panel = AppTheme.Surface;
    private static readonly Color TextColor = AppTheme.PrimaryText;
    private static readonly Color Muted = AppTheme.SecondaryText;

    private readonly MMDeviceEnumerator _enumerator = new();
    private readonly DarkPicker _devices = new();
    private readonly FlowLayoutPanel _channels = new();
    private readonly Label _status = new();
    private readonly Label _details = new();
    private readonly System.Windows.Forms.Timer _stopTimer = new() { Interval = 2350 };
    private readonly List<MMDevice> _endpoints = new();
    private readonly MMDeviceEnumerator _captureEnumerator = new();
    private readonly DarkPicker _captureDevices = new();
    private readonly List<MMDevice> _captureEndpoints = new();
    private readonly Label _micStatus = new();
    private readonly Label _micLevelText = new();
    private readonly Panel _micLevel = new();
    private int _micLevelPercent;
    private Panel? _speakerPage;
    private Panel? _microphonePage;
    private Button? _speakersTabButton;
    private Button? _microphoneTabButton;
    private Button? _micStart;
    private Button? _micStop;
    private WasapiCapture? _capture;
    private volatile bool _captureStopping;
    private bool _closing;
    private int _captureDevicesDisposed;
    private WasapiOut? _output;
    private int _channelCount;
    private int _sampleRate = 48000;

    public SoundTestForm()
    {
        Text = "сц micro — Аудио";
        Size = new Size(700, 480);
        MinimumSize = new Size(600, 400);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Back;
        ForeColor = TextColor;
        Font = new Font("Segoe UI", 9.5f);

        AppTheme.ApplyWindowChrome(this);
        BuildLayout();
        AppTheme.ApplyDarkScrollBars(_channels);
        LoadDevices();
        LoadCaptureDevices();
        _stopTimer.Tick += (_, _) => StopPlayback(true);
        FormClosed += (_, _) => Cleanup();
    }

    private void BuildLayout()
    {
        var host = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Back
        };

        var content = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Back
        };
        _speakerPage = new Panel { Dock = DockStyle.Fill, BackColor = Back };
        _microphonePage = new Panel { Dock = DockStyle.Fill, BackColor = Back, Visible = false };
        content.Controls.Add(_speakerPage);
        content.Controls.Add(_microphonePage);

        var tabs = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 46,
            Padding = new Padding(14, 6, 0, 4),
            Margin = Padding.Empty,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Back
        };

        _speakersTabButton = MakeSegmentButton("Динамики", 112);
        _microphoneTabButton = MakeSegmentButton("Микрофон", 112);
        _speakersTabButton.Click += (_, _) => SwitchAudioPage(true);
        _microphoneTabButton.Click += (_, _) => SwitchAudioPage(false);
        tabs.Controls.Add(_speakersTabButton);
        tabs.Controls.Add(_microphoneTabButton);

        host.Controls.Add(content);
        host.Controls.Add(tabs);
        Controls.Add(host);

        BuildSpeakerPage(_speakerPage);
        BuildMicrophoneTab(_microphonePage);
        SwitchAudioPage(true);
    }

    private void BuildSpeakerPage(Panel page)
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(14, 6, 14, 10),
            ColumnCount = 1,
            RowCount = 5,
            BackColor = Back
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        page.Controls.Add(root);

        root.Controls.Add(new Label
        {
            Text = "Проверка подключённых динамиков",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI Semibold", 16),
            ForeColor = TextColor,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

        var deviceRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Back,
            Margin = Padding.Empty
        };
        deviceRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 132));
        deviceRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        deviceRow.Controls.Add(MakeLabel("Устройство вывода"), 0, 0);

        _devices.Dock = DockStyle.Fill;
        _devices.Margin = new Padding(0, 3, 0, 3);
        _devices.SelectedIndexChanged += (_, _) => BuildChannelButtons();
        deviceRow.Controls.Add(_devices, 1, 0);
        root.Controls.Add(deviceRow, 0, 1);

        _details.Dock = DockStyle.Fill;
        _details.ForeColor = Muted;
        _details.Font = new Font("Segoe UI", 8.75f);
        _details.TextAlign = ContentAlignment.MiddleLeft;
        root.Controls.Add(_details, 0, 2);

        var channelCard = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Panel,
            Padding = new Padding(8),
            Margin = new Padding(0, 2, 0, 2),
            AutoScroll = true
        };
        AppTheme.ApplyDarkScrollBars(channelCard);

        var channelTitle = new Label
        {
            Text = "Выберите динамик для короткого тестового сигнала",
            Dock = DockStyle.Top,
            Height = 26,
            ForeColor = TextColor,
            Font = new Font("Segoe UI Semibold", 9.25f),
            TextAlign = ContentAlignment.MiddleLeft
        };

        _channels.Dock = DockStyle.Fill;
        _channels.BackColor = Panel;
        _channels.Padding = new Padding(3, 5, 3, 3);
        _channels.Margin = Padding.Empty;
        _channels.AutoScroll = true;
        _channels.WrapContents = true;
        _channels.FlowDirection = FlowDirection.LeftToRight;
        AppTheme.ApplyDarkScrollBars(_channels);

        channelCard.Controls.Add(_channels);
        channelCard.Controls.Add(channelTitle);
        root.Controls.Add(channelCard, 0, 3);

        var footer = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Back
        };
        _status.Dock = DockStyle.Fill;
        _status.ForeColor = Muted;
        _status.Font = new Font("Segoe UI", 8.75f);
        _status.TextAlign = ContentAlignment.MiddleLeft;

        var stop = MakeAudioButton("Стоп", 82);
        stop.Dock = DockStyle.Right;
        stop.Height = 34;
        stop.Margin = new Padding(8, 3, 0, 3);
        stop.Click += (_, _) => StopPlayback(true);

        footer.Controls.Add(_status);
        footer.Controls.Add(stop);
        root.Controls.Add(footer, 0, 4);
    }

    private void SwitchAudioPage(bool showSpeakers)
    {
        if (_speakerPage == null || _microphonePage == null) return;
        _speakerPage.Visible = showSpeakers;
        _microphonePage.Visible = !showSpeakers;
        if (showSpeakers) _speakerPage.BringToFront();
        else _microphonePage.BringToFront();

        if (_speakersTabButton != null)
            AppTheme.SetSegmentButtonActive(_speakersTabButton, showSpeakers);
        if (_microphoneTabButton != null)
            AppTheme.SetSegmentButtonActive(_microphoneTabButton, !showSpeakers);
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

        if (_devices.SelectedIndex < 0 || _devices.SelectedIndex >= _endpoints.Count)
            return;

        try
        {
            var format = _endpoints[_devices.SelectedIndex].AudioClient.MixFormat;
            _channelCount = Math.Max(1, format.Channels);
            _sampleRate = format.SampleRate > 0 ? format.SampleRate : 48000;
            _details.Text = $"Каналов, предоставленных Windows: {_channelCount} · Частота микширования: {_sampleRate} Гц";

            var names = GetChannelNames(_channelCount);
            for (int i = 0; i < _channelCount; i++)
            {
                int channel = i;
                var button = new Button
                {
                    Text = string.Empty,
                    AccessibleName = names[channel],
                    Size = new Size(126, 108),
                    Margin = new Padding(5),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Panel,
                    ForeColor = TextColor,
                    Cursor = Cursors.Hand,
                    TabStop = false,
                    UseVisualStyleBackColor = false
                };

                AppTheme.StyleButton(button);
                button.BackColor = Panel;
                button.Paint += (_, e) =>
                {
                    var bounds = button.ClientRectangle;
                    using var labelFont = new Font("Segoe UI Semibold", 9.25f, FontStyle.Regular, GraphicsUnit.Point);

                    AppTheme.DrawIcon(
                        e.Graphics,
                        "speaker",
                        new Rectangle((bounds.Width - 30) / 2, 8, 30, 30),
                        Color.FromArgb(126, 183, 245));

                    TextRenderer.DrawText(
                        e.Graphics,
                        names[channel],
                        labelFont,
                        new Rectangle(6, 48, bounds.Width - 12, 50),
                        TextColor,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                        TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                };
                button.Click += (_, _) => PlayChannel(channel, names[channel]);
                _channels.Controls.Add(button);
            }

            _status.Text = "Нажмите на нужный динамик. Перед тестом установите комфортную громкость Windows.";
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

    private void StopPlayback(bool showStatus = false)
    {
        _stopTimer.Stop();
        try { _output?.Stop(); } catch { }
        _output?.Dispose();
        _output = null;
        if (showStatus && !IsDisposed)
            _status.Text = "Воспроизведение остановлено. Выберите следующий канал.";
    }

    private void BuildMicrophoneTab(Panel page)
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(14, 6, 14, 10),
            ColumnCount = 1,
            RowCount = 7,
            BackColor = Back
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 18));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        page.Controls.Add(layout);

        layout.Controls.Add(new Label
        {
            Text = "Проверка входящего звука",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI Semibold", 16),
            ForeColor = TextColor,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

        var deviceRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            BackColor = Back,
            Margin = Padding.Empty
        };
        deviceRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 132));
        deviceRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        deviceRow.Controls.Add(MakeLabel("Устройство ввода"), 0, 0);
        _captureDevices.Dock = DockStyle.Fill;
        _captureDevices.Margin = new Padding(0, 3, 0, 3);
        deviceRow.Controls.Add(_captureDevices, 1, 0);
        layout.Controls.Add(deviceRow, 0, 1);

        _micStatus.Dock = DockStyle.Fill;
        _micStatus.ForeColor = Muted;
        _micStatus.Font = new Font("Segoe UI", 9);
        _micStatus.TextAlign = ContentAlignment.MiddleLeft;
        _micStatus.Text = "Готово к проверке. Выберите микрофон и нажмите «Начать».";
        layout.Controls.Add(_micStatus, 0, 2);

        _micLevelText.Dock = DockStyle.Fill;
        _micLevelText.ForeColor = TextColor;
        _micLevelText.Font = new Font("Segoe UI Semibold", 9);
        _micLevelText.Text = "Уровень сигнала: 0%";
        _micLevelText.TextAlign = ContentAlignment.MiddleLeft;
        layout.Controls.Add(_micLevelText, 0, 3);

        _micLevel.Dock = DockStyle.Fill;
        _micLevel.BackColor = Panel;
        _micLevel.Margin = new Padding(0, 2, 0, 2);
        _micLevel.Paint += (_, e) =>
        {
            e.Graphics.Clear(Back);
            var track = new Rectangle(0, 3, Math.Max(1, _micLevel.Width - 1), Math.Max(8, _micLevel.Height - 7));
            using var trackBrush = new SolidBrush(Panel);
            e.Graphics.FillRectangle(trackBrush, track);
            int fillWidth = (int)((track.Width - 2) * (_micLevelPercent / 100d));
            if (fillWidth > 0)
            {
                var fill = new Rectangle(track.X + 1, track.Y + 1, fillWidth, track.Height - 2);
                using var fillBrush = new SolidBrush(Color.FromArgb(57, 155, 112));
                e.Graphics.FillRectangle(fillBrush, fill);
            }
            using var borderPen = new Pen(AppTheme.ButtonBorder);
            e.Graphics.DrawRectangle(borderPen, track);
        };
        layout.Controls.Add(_micLevel, 0, 4);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Back,
            Padding = new Padding(0, 4, 0, 2),
            Margin = Padding.Empty
        };
        _micStart = MakeAudioButton("Начать проверку", 172);
        _micStop = MakeAudioButton("Остановить", 132);
        _micStart.Click += (_, _) => StartMicrophoneCapture();
        _micStop.Click += (_, _) => StopMicrophoneCapture();
        _micStop.Enabled = false;
        buttons.Controls.Add(_micStart);
        buttons.Controls.Add(_micStop);
        layout.Controls.Add(buttons, 0, 5);

        var note = new Label
        {
            Text = "Уровень анализируется в реальном времени. Звук не записывается и не сохраняется.",
            Dock = DockStyle.Fill,
            ForeColor = Muted,
            Font = new Font("Segoe UI", 8.5f),
            TextAlign = ContentAlignment.MiddleLeft
        };
        layout.Controls.Add(note, 0, 6);
    }

    private static Button MakeAudioButton(string caption, int width = 142)
    {
        var button = new Button
        {
            Text = caption,
            Size = new Size(width, 34),
            Margin = new Padding(0, 2, 8, 2),
            TabStop = false
        };
        AppTheme.StyleButton(button);
        return button;
    }

    private static Button MakeSegmentButton(string caption, int width)
    {
        var button = new Button
        {
            Text = caption,
            Size = new Size(width, 34),
            Margin = new Padding(0, 2, 8, 2),
            TabStop = false
        };
        AppTheme.StyleSegmentButton(button);
        return button;
    }

    private void UpdateMicrophoneMeter(int percent)
    {
        _micLevelPercent = Math.Clamp(percent, 0, 100);
        if (!_micLevel.IsDisposed) _micLevel.Invalidate();
    }

    private void LoadCaptureDevices()
    {
        try
        {
            foreach (var device in _captureEnumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
            {
                _captureEndpoints.Add(device);
                _captureDevices.Items.Add(device.FriendlyName);
            }

            if (_captureDevices.Items.Count > 0)
            {
                _captureDevices.SelectedIndex = 0;
                try
                {
                    using var defaultDevice = _captureEnumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Multimedia);
                    int defaultIndex = _captureEndpoints.FindIndex(x => x.ID == defaultDevice.ID);
                    if (defaultIndex >= 0) _captureDevices.SelectedIndex = defaultIndex;
                }
                catch { }
            }
            else
            {
                _micStatus.Text = "Активные устройства ввода не обнаружены.";
            }
        }
        catch (Exception ex)
        {
            _micStatus.Text = "Не удалось получить список микрофонов: " + ex.Message;
        }
    }

    private void StartMicrophoneCapture()
    {
        if (_capture != null || _captureStopping || _closing) return;
        if (_captureDevices.SelectedIndex < 0 || _captureDevices.SelectedIndex >= _captureEndpoints.Count)
        {
            _micStatus.Text = "Выберите доступный микрофон.";
            return;
        }

        try
        {
            var device = _captureEndpoints[_captureDevices.SelectedIndex];
            var capture = new WasapiCapture(device);
            _capture = capture;
            _captureStopping = false;
            capture.DataAvailable += CaptureOnDataAvailable;
            capture.RecordingStopped += (_, e) =>
            {
                capture.Dispose();
                _captureStopping = false;
                if (_closing)
                {
                    DisposeCaptureDevices();
                    return;
                }
                if (IsDisposed || !IsHandleCreated) return;
                try
                {
                    BeginInvoke(() =>
                    {
                        if (IsDisposed) return;
                        if (ReferenceEquals(_capture, capture)) _capture = null;
                        if (_capture != null) return;
                        if (_micStart != null)
                        {
                            _micStart.Text = "Начать проверку";
                            _micStart.Enabled = true;
                        }
                        if (_micStop != null) _micStop.Enabled = false;
                        _captureDevices.Enabled = true;
                        _micStatus.Text = e.Exception == null
                            ? "Захват остановлен."
                            : "Ошибка микрофона: " + e.Exception.Message;
                    });
                }
                catch { }
            };

            capture.StartRecording();
            _captureDevices.Enabled = false;
            _micStart!.Text = "Идёт проверка";
            _micStart.Enabled = false;
            _micStop!.Enabled = true;
            _micStatus.Text = "Захват идёт. Говорите в микрофон — индикатор должен реагировать.";
        }
        catch (Exception ex)
        {
            StopMicrophoneCapture();
            _micStatus.Text = "Не удалось запустить микрофон: " + ex.Message;
        }
    }

    private void CaptureOnDataAvailable(object? sender, WaveInEventArgs e)
    {
        var capture = _capture;
        if (capture == null || IsDisposed || !IsHandleCreated) return;

        // Приводим WAVE_FORMAT_EXTENSIBLE к обычному PCM/IEEE Float,
        // чтобы корректно определить тип данных и не читать float как целые числа.
        var format = capture.WaveFormat.AsStandardWaveFormat();
        int bytesPerSample = Math.Max(1, format.BitsPerSample / 8);
        double sum = 0;
        long count = 0;
        bool isFloat = format.Encoding == WaveFormatEncoding.IeeeFloat;
        bool isPcm = format.Encoding == WaveFormatEncoding.Pcm;

        for (int offset = 0; offset + bytesPerSample <= e.BytesRecorded; offset += bytesPerSample)
        {
            double sample;
            if (isFloat && format.BitsPerSample == 32)
            {
                sample = BitConverter.ToSingle(e.Buffer, offset);
            }
            else if (isFloat && format.BitsPerSample == 64)
            {
                sample = BitConverter.ToDouble(e.Buffer, offset);
            }
            else if (isPcm)
            {
                sample = format.BitsPerSample switch
                {
                    8 => (e.Buffer[offset] - 128) / 128d,
                    16 => BitConverter.ToInt16(e.Buffer, offset) / 32768d,
                    24 => ReadPcm24(e.Buffer, offset) / 8388608d,
                    32 => BitConverter.ToInt32(e.Buffer, offset) / 2147483648d,
                    _ => 0d
                };
                if (format.BitsPerSample is not (8 or 16 or 24 or 32)) continue;
            }
            else
            {
                continue;
            }

            if (!double.IsFinite(sample)) continue;
            sample = Math.Clamp(sample, -1d, 1d);
            sum += sample * sample;
            count++;
        }

        int percent = count > 0
            ? Math.Clamp((int)(Math.Sqrt(sum / count) * 500d), 0, 100)
            : 0;

        try
        {
            BeginInvoke(() =>
            {
                if (!IsDisposed && ReferenceEquals(_capture, capture))
                {
                    UpdateMicrophoneMeter(percent);
                    _micLevelText.Text = $"Уровень сигнала: {percent}%";
                }
            });
        }
        catch { }
    }

    private static int ReadPcm24(byte[] buffer, int offset)
    {
        int value = buffer[offset] | (buffer[offset + 1] << 8) | (buffer[offset + 2] << 16);
        if ((value & 0x00800000) != 0) value |= unchecked((int)0xFF000000);
        return value;
    }

    private void StopMicrophoneCapture()
    {
        var capture = _capture;
        if (capture != null)
        {
            _capture = null;
            _captureStopping = true;
            try { capture.StopRecording(); }
            catch
            {
                capture.Dispose();
                _captureStopping = false;
                if (_closing) DisposeCaptureDevices();
            }
        }

        if (!IsDisposed)
        {
            UpdateMicrophoneMeter(0);
            _micLevelText.Text = "Уровень сигнала: 0%";
            if (_micStart != null)
            {
                if (!_captureStopping) _micStart.Text = "Начать проверку";
                _micStart.Enabled = !_captureStopping;
            }
            if (_micStop != null) _micStop.Enabled = false;
            _captureDevices.Enabled = !_captureStopping;
            if (_micStatus != null)
                _micStatus.Text = _captureStopping ? "Остановка захвата..." : "Остановлено.";
        }
    }

    private void DisposeCaptureDevices()
    {
        if (Interlocked.Exchange(ref _captureDevicesDisposed, 1) != 0) return;
        foreach (var endpoint in _captureEndpoints) endpoint.Dispose();
        _captureEndpoints.Clear();
        _captureEnumerator.Dispose();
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
        _closing = true;
        StopPlayback();
        StopMicrophoneCapture();
        if (!_captureStopping) DisposeCaptureDevices();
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
            _totalFrames = (int)(sampleRate * 2.05);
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

                    // Короткий оригинальный мотив с бодрым ритмом и мягкой атакой.
                    // Он звучит только в выбранном канале; громкость намеренно умеренная.
                    const double noteLength = 0.165d;
                    const double noteSpacing = 0.205d;
                    int noteIndex = (int)(time / noteSpacing);
                    double noteTime = time - noteIndex * noteSpacing;
                    double[] notes =
                    {
                        587.33d, 698.46d, 880.00d, 783.99d,
                        698.46d, 880.00d, 1046.50d, 880.00d
                    };
                    if (noteIndex < notes.Length && noteTime < noteLength)
                    {
                        double attack = Math.Min(1d, noteTime / 0.010d);
                        double release = Math.Min(1d, (noteLength - noteTime) / 0.045d);
                        double noteEnvelope = Math.Min(attack, release);
                        double phase = 2d * Math.PI * notes[noteIndex] * noteTime;
                        double chime =
                            Math.Sin(phase) * 0.84d +
                            Math.Sin(phase * 2d) * 0.12d +
                            Math.Sin(phase * 3d) * 0.04d;
                        sample = (float)(
                            chime * 0.135d * envelope * noteEnvelope);
                    }
                }

                buffer[offset + written] = sample;
                written++;
            }

            _frame += (written + _channels - 1) / _channels;
            return written;
        }
    }
}
