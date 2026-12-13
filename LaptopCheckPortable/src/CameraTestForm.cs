using System.Diagnostics;
using OpenCvSharp;

namespace LaptopCheck;

public sealed class CameraTestForm : Form
{
    private static readonly Color Back = AppTheme.WindowBackground;
    private static readonly Color Surface = AppTheme.Surface;
    private static readonly Color TextColor = AppTheme.PrimaryText;
    private static readonly Color Muted = AppTheme.SecondaryText;

    private readonly DarkPicker _devices = new();
    private readonly PictureBox _preview = new();
    private readonly Label _status = new();
    private readonly Label _resolution = new();
    private readonly Label _fps = new();
    private readonly Button _start = new();
    private readonly Button _stop = new();
    private readonly Button _snapshot = new();
    private readonly Button _refresh = new();

    private readonly List<CameraDevice> _availableDevices = new();
    private CancellationTokenSource? _captureCancellation;
    private Task? _captureTask;
    private Bitmap? _latestFrame;

    private sealed record CameraDevice(int Index, VideoCaptureAPIs Backend, string Name);

    public CameraTestForm()
    {
        Text = "сц micro — проверка камеры";
        Size = new System.Drawing.Size(940, 650);
        MinimumSize = new System.Drawing.Size(760, 540);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Back;
        ForeColor = TextColor;
        Font = new Font("Segoe UI", 9.5f);
        AppTheme.ApplyWindowChrome(this);
        BuildLayout();

        Shown += async (_, _) => await DetectCamerasAsync();
        FormClosed += (_, _) =>
        {
            _captureCancellation?.Cancel();
            _latestFrame?.Dispose();
            _preview.Image?.Dispose();
        };
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Back
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        Controls.Add(root);

        var header = new Panel { Dock = DockStyle.Fill, BackColor = Back };
        header.Controls.Add(new Label
        {
            Text = "Проверка веб-камеры",
            Dock = DockStyle.Top,
            Height = 30,
            Font = new Font("Segoe UI Semibold", 15),
            ForeColor = TextColor
        });
        header.Controls.Add(new Label
        {
            Text = "Проверка видеопотока, разрешения и частоты кадров",
            Dock = DockStyle.Bottom,
            Height = 23,
            ForeColor = Muted
        });
        root.Controls.Add(header, 0, 0);

        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Back,
            Margin = Padding.Empty
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68));
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32));
        root.Controls.Add(content, 0, 1);

        var previewPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(10, 14, 21),
            Padding = new Padding(2),
            Margin = new Padding(0, 0, 12, 0)
        };
        _preview.Dock = DockStyle.Fill;
        _preview.BackColor = Color.FromArgb(10, 14, 21);
        _preview.SizeMode = PictureBoxSizeMode.Zoom;
        previewPanel.Controls.Add(_preview);
        content.Controls.Add(previewPanel, 0, 0);

        var details = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 8,
            BackColor = Surface,
            Padding = new Padding(14),
            Margin = Padding.Empty
        };
        details.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        details.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        details.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        details.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        details.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        details.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        details.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        details.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        content.Controls.Add(details, 1, 0);

        details.Controls.Add(new Label
        {
            Text = "Устройство",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI Semibold", 10),
            ForeColor = TextColor,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

        _devices.Dock = DockStyle.Fill;
        _devices.Margin = new Padding(0, 3, 0, 3);
        details.Controls.Add(_devices, 0, 1);

        _status.Text = "Поиск камер…";
        ConfigureMetric(_status);
        details.Controls.Add(_status, 0, 2);

        _resolution.Text = "—";
        ConfigureMetric(_resolution);
        details.Controls.Add(_resolution, 0, 3);

        _fps.Text = "—";
        ConfigureMetric(_fps);
        details.Controls.Add(_fps, 0, 4);

        var hint = new Label
        {
            Text = "Выберите устройство и нажмите «Запустить». Изображение появится в окне слева. Снимок сохраняется только по вашему выбору.",
            Dock = DockStyle.Fill,
            ForeColor = Muted,
            TextAlign = ContentAlignment.TopLeft,
            Padding = new Padding(0, 6, 0, 0),
            Margin = Padding.Empty
        };
        details.Controls.Add(hint, 0, 5);

        _start.Text = "Запустить";
        _start.Dock = DockStyle.Fill;
        _start.Enabled = false;
        AppTheme.StyleButton(_start);
        _start.Click += async (_, _) => await StartCameraAsync();
        details.Controls.Add(_start, 0, 6);

        _stop.Text = "Остановить";
        _stop.Dock = DockStyle.Fill;
        _stop.Enabled = false;
        AppTheme.StyleButton(_stop);
        _stop.Click += async (_, _) => await StopCameraAsync();
        details.Controls.Add(_stop, 0, 7);

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Back,
            Padding = new Padding(0, 8, 0, 0)
        };

        _refresh.Text = "Обновить список";
        _refresh.Size = new System.Drawing.Size(174, 36);
        _refresh.AutoSize = false;
        _refresh.Margin = new Padding(0, 0, 8, 0);
        AppTheme.StyleButton(_refresh);
        _refresh.Click += async (_, _) => await DetectCamerasAsync();
        footer.Controls.Add(_refresh);

        _snapshot.Text = "Сделать снимок";
        _snapshot.Size = new System.Drawing.Size(174, 36);
        _snapshot.AutoSize = false;
        _snapshot.Enabled = false;
        _snapshot.Margin = new Padding(0, 0, 8, 0);
        AppTheme.StyleButton(_snapshot);
        _snapshot.Click += (_, _) => SaveSnapshot();
        footer.Controls.Add(_snapshot);

        root.Controls.Add(footer, 0, 2);
    }

    private static Label MetricLabel(string caption, string value) => new()
    {
        Text = caption + ": " + value,
        Dock = DockStyle.Fill,
        ForeColor = Muted,
        TextAlign = ContentAlignment.MiddleLeft
    };

    private static void ConfigureMetric(Label label)
    {
        label.Dock = DockStyle.Fill;
        label.ForeColor = TextColor;
        label.TextAlign = ContentAlignment.MiddleLeft;
        label.Font = new Font("Segoe UI Semibold", 9);
    }

    private async Task DetectCamerasAsync()
    {
        if (_captureCancellation is not null)
        {
            _status.Text = "Сначала остановите видеопоток";
            return;
        }

        _availableDevices.Clear();
        _devices.Items.Clear();
        _devices.Enabled = false;
        _refresh.Enabled = false;
        _start.Enabled = false;
        _status.Text = "Поиск доступных устройств…";
        _resolution.Text = "—";
        _fps.Text = "—";

        // Даем WinForms возможность сначала нарисовать окно и статус,
        // затем выполняем медленное обращение к драйверам вне UI-потока.
        await Task.Yield();

        try
        {
            var devices = await Task.Run(() =>
            {
                var found = new List<CameraDevice>();
                for (int index = 0; index < 8; index++)
                {
                    var backend = FindBackend(index);
                    if (backend is null)
                        continue;

                    found.Add(new CameraDevice(
                        index,
                        backend.Value,
                        $"Камера {found.Count + 1} (устройство {index})"));
                }

                return found;
            });

            if (IsDisposed || Disposing)
                return;

            _availableDevices.AddRange(devices);
            foreach (var device in _availableDevices)
                _devices.Items.Add(device.Name);

            if (_devices.Items.Count > 0)
            {
                _devices.SelectedIndex = 0;
                _status.Text = $"Найдено устройств: {_devices.Items.Count}";
            }
            else
            {
                _status.Text = "Камеры не обнаружены";
            }
        }
        catch (Exception ex)
        {
            if (!IsDisposed && !Disposing)
            {
                _status.Text = "Ошибка поиска устройств";
                MessageBox.Show(this, ex.Message, "Проверка камеры",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        finally
        {
            if (!IsDisposed && !Disposing)
            {
                _devices.Enabled = true;
                _refresh.Enabled = true;
                _start.Enabled = _availableDevices.Count > 0;
            }
        }
    }

    private static VideoCaptureAPIs? FindBackend(int index)
    {
        foreach (var backend in new[] { VideoCaptureAPIs.DSHOW, VideoCaptureAPIs.MSMF })
        {
            using var probe = new VideoCapture();
            try
            {
                if (probe.Open(index, backend) && probe.IsOpened())
                    return backend;
            }
            catch
            {
                // Некоторые драйверы не поддерживают выбранный backend.
            }
        }

        return null;
    }

    private async Task StartCameraAsync()
    {
        if (_captureCancellation is not null)
            return;

        if (_devices.SelectedIndex < 0 || _devices.SelectedIndex >= _availableDevices.Count)
        {
            _status.Text = "Сначала выберите камеру";
            return;
        }

        var device = _availableDevices[_devices.SelectedIndex];
        _devices.Enabled = false;
        _refresh.Enabled = false;
        _start.Enabled = false;
        _status.Text = "Подключение к камере…";

        VideoCapture? capture = null;
        try
        {
            // Открытие драйвера тоже может занимать несколько секунд.
            capture = await Task.Run(() =>
            {
                var candidate = new VideoCapture();
                try
                {
                    if (candidate.Open(device.Index, device.Backend) && candidate.IsOpened())
                        return candidate;
                }
                catch
                {
                    candidate.Dispose();
                    throw;
                }

                candidate.Dispose();
                return null;
            });

            if (IsDisposed || Disposing)
            {
                capture?.Dispose();
                return;
            }

            if (capture is null)
            {
                _status.Text = "Не удалось открыть камеру";
                _devices.Enabled = true;
                _refresh.Enabled = true;
                _start.Enabled = _availableDevices.Count > 0;
                return;
            }

            _captureCancellation = new CancellationTokenSource();
            var token = _captureCancellation.Token;
            _captureTask = Task.Run(() => CaptureLoop(capture, token));

            _stop.Enabled = true;
            _snapshot.Enabled = true;
            _status.Text = "Камера подключена, ожидание первого кадра…";
        }
        catch (Exception ex)
        {
            capture?.Dispose();
            _devices.Enabled = true;
            _refresh.Enabled = true;
            _start.Enabled = _availableDevices.Count > 0;
            _status.Text = "Ошибка запуска камеры";
            MessageBox.Show(this, ex.Message, "Проверка камеры",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void CaptureLoop(VideoCapture capture, CancellationToken token)
    {
        using (capture)
        using (var frame = new Mat())
        {
            var clock = Stopwatch.StartNew();
            long lastFpsUpdate = 0;
            int frameCount = 0;
            double measuredFps = 0;

            try
            {
                while (!token.IsCancellationRequested)
                {
                    if (!capture.Read(frame) || frame.Empty())
                    {
                        Thread.Sleep(15);
                        continue;
                    }

                    if (!Cv2.ImEncode(".bmp", frame, out var bytes))
                        continue;

                    Bitmap bitmap;
                    using (var stream = new MemoryStream(bytes))
                    using (var decoded = Image.FromStream(stream))
                        bitmap = new Bitmap(decoded);

                    frameCount++;
                    long elapsed = clock.ElapsedMilliseconds;
                    if (elapsed - lastFpsUpdate >= 1000)
                    {
                        measuredFps = frameCount * 1000d / Math.Max(1, elapsed - lastFpsUpdate);
                        frameCount = 0;
                        lastFpsUpdate = elapsed;
                    }

                    int width = frame.Width;
                    int height = frame.Height;
                    double fps = measuredFps;

                    try
                    {
                        BeginInvoke(new Action(() =>
                        {
                            if (IsDisposed || Disposing)
                            {
                                bitmap.Dispose();
                                return;
                            }

                            var oldImage = _preview.Image;
                            _preview.Image = bitmap;
                            oldImage?.Dispose();

                            _latestFrame?.Dispose();
                            _latestFrame = new Bitmap(bitmap);

                            _resolution.Text = $"Разрешение: {width} × {height}";
                            if (fps > 0)
                                _fps.Text = $"Частота: {fps:0.0} кадр/с";
                            _status.Text = "Видеопоток работает";
                        }));
                    }
                    catch (InvalidOperationException)
                    {
                        bitmap.Dispose();
                        break;
                    }

                    Thread.Sleep(1);
                }
            }
            catch (Exception ex)
            {
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        if (!IsDisposed)
                            _status.Text = "Ошибка видеопотока: " + ex.Message;
                    }));
                }
                catch
                {
                    // Окно уже закрывается.
                }
            }
        }
    }

    private async Task StopCameraAsync()
    {
        var cancellation = _captureCancellation;
        if (cancellation is null)
            return;

        _stop.Enabled = false;
        cancellation.Cancel();

        if (_captureTask is not null)
            await _captureTask;

        cancellation.Dispose();
        _captureCancellation = null;
        _captureTask = null;

        _devices.Enabled = true;
        _refresh.Enabled = true;
        _start.Enabled = _availableDevices.Count > 0;
        _stop.Enabled = false;
        _snapshot.Enabled = false;
        _status.Text = "Видеопоток остановлен";
        _fps.Text = "—";
    }

    private void SaveSnapshot()
    {
        if (_latestFrame is null)
        {
            _status.Text = "Нет кадра для сохранения";
            return;
        }

        using var dialog = new SaveFileDialog
        {
            Title = "Сохранить снимок с камеры",
            FileName = $"LaptopCheck-camera-{DateTime.Now:yyyyMMdd-HHmmss}.jpg",
            Filter = "Изображение JPEG (*.jpg)|*.jpg|Изображение PNG (*.png)|*.png",
            AddExtension = true,
            DefaultExt = "jpg"
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            var format = Path.GetExtension(dialog.FileName).Equals(".png", StringComparison.OrdinalIgnoreCase)
                ? System.Drawing.Imaging.ImageFormat.Png
                : System.Drawing.Imaging.ImageFormat.Jpeg;
            _latestFrame.Save(dialog.FileName, format);
            _status.Text = "Снимок сохранён";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Не удалось сохранить снимок.\n\n" + ex.Message,
                "Снимок камеры", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
