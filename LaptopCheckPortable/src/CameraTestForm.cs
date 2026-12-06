using System.Diagnostics;
using System.Management;

namespace LaptopCheck;

public sealed class CameraTestForm : Form
{
    private static readonly Color Back = Color.FromArgb(17, 24, 39);
    private static readonly Color Panel = Color.FromArgb(27, 36, 51);
    private static readonly Color TextColor = Color.FromArgb(235, 241, 249);
    private static readonly Color Muted = Color.FromArgb(153, 167, 187);
    private readonly ListBox _cameras = new();

    public CameraTestForm()
    {
        Text = "LaptopCheck — проверка камеры";
        Size = new Size(640, 430);
        MinimumSize = new Size(540, 340);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Back;
        ForeColor = TextColor;
        Font = new Font("Segoe UI", 9.5f);
        BuildLayout();
        DetectCameras();
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(22),
            ColumnCount = 1,
            RowCount = 4,
            BackColor = Back
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        Controls.Add(root);

        root.Controls.Add(new Label
        {
            Text = "Обнаружение камер",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI Semibold", 17),
            ForeColor = TextColor,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

        root.Controls.Add(new Label
        {
            Text = "Список устройств, зарегистрированных в Windows:",
            Dock = DockStyle.Fill,
            ForeColor = Muted,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 1);

        _cameras.Dock = DockStyle.Fill;
        _cameras.BackColor = Panel;
        _cameras.ForeColor = TextColor;
        root.Controls.Add(_cameras, 0, 2);

        var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = Back };
        var refresh = MakeButton("Обновить список");
        refresh.Click += (_, _) => DetectCameras();
        var open = MakeButton("Открыть приложение Камера");
        open.Click += (_, _) => OpenCameraApp();
        footer.Controls.Add(refresh);
        footer.Controls.Add(open);
        root.Controls.Add(footer, 0, 3);
    }

    private static Button MakeButton(string caption)
    {
        var b = new Button
        {
            TextColor = caption,
            Size = new Size(190, 36),
            FlatStyle = FlatStyle.Flat,
            BackColor = Panel,
            ForeColor = TextColor,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 5, 10, 0)
        };
        b.FlatAppearance.BorderColor = Color.FromArgb(48, 62, 82);
        return b;
    }

    private void DetectCameras()
    {
        _cameras.Items.Clear();
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT Name, Status FROM Win32_PnPEntity WHERE PNPClass='Camera' OR PNPClass='Image'");
            foreach (ManagementObject item in searcher.Get())
            {
                using (item)
                {
                    var name = Convert.ToString(item["Name"]) ?? "Камера";
                    var status = Convert.ToString(item["Status"]) ?? "Состояние неизвестно";
                    _cameras.Items.Add($"{name} — {status}");
                }
            }
        }
        catch (Exception ex)
        {
            _cameras.Items.Add("Не удалось получить список камер: " + ex.Message);
        }

        if (_cameras.Items.Count == 0)
            _cameras.Items.Add("Windows не сообщила о подключённых камерах.");
    }

    private void OpenCameraApp()
    {
        try
        {
            Process.Start(new ProcessStartInfo("microsoft.windows.camera:") { UseShellExecute = true });
            MessageBox.Show(this,
                "В приложении Windows «Камера» проверьте, появляется ли изображение. Если камера занята другой программой, закройте её и повторите попытку.",
                "Проверка изображения",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this,
                "Не удалось открыть приложение «Камера». Проверьте, установлено ли оно в Windows.\n\n" + ex.Message,
                "Камера",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }
}
