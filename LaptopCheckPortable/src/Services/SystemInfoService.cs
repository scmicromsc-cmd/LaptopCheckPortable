using System.Management;
using LaptopCheck.Models;

namespace LaptopCheck.Services;

public sealed class SystemInfoService
{
    public SystemSnapshot Read()
    {
        var cpu = First("SELECT Name FROM Win32_Processor", "Name");
        var gpu = Join("SELECT Name FROM Win32_VideoController", "Name");
        var model = First("SELECT Manufacturer, Model FROM Win32_ComputerSystem", "Manufacturer", "Model");
        var ramBytes = ReadUInt64("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem", "TotalPhysicalMemory");
        var os = First("SELECT Caption, Version, OSArchitecture FROM Win32_OperatingSystem", "Caption", "Version", "OSArchitecture");
        var drives = Join("SELECT Model, Size, Status FROM Win32_DiskDrive", "Model", "Size", "Status");
        var display = Join("SELECT Name, CurrentHorizontalResolution, CurrentVerticalResolution, CurrentRefreshRate FROM Win32_VideoController", "CurrentHorizontalResolution", "CurrentVerticalResolution", "CurrentRefreshRate");
        var battery = ReadBattery();
        var wear = ReadBatteryWear();
        return new SystemSnapshot(
            string.IsNullOrWhiteSpace(model) ? Environment.MachineName : model,
            os,
            cpu,
            ramBytes > 0 ? $"{ramBytes / 1024d / 1024 / 1024:0.0} ГБ" : "Нет данных",
            string.IsNullOrWhiteSpace(gpu) ? "Нет данных" : gpu,
            string.IsNullOrWhiteSpace(drives) ? "Нет данных" : drives,
            string.IsNullOrWhiteSpace(display) ? "Нет данных" : display,
            battery,
            wear,
            DateTime.Now);
    }

    private static string First(string query, params string[] fields)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(query);
            foreach (ManagementObject item in searcher.Get())
                return string.Join(" ", fields.Select(f => Convert.ToString(item[f])).Where(v => !string.IsNullOrWhiteSpace(v)));
        }
        catch { }
        return "Нет данных";
    }

    private static string Join(string query, params string[] fields)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(query);
            var rows = new List<string>();
            foreach (ManagementObject item in searcher.Get())
            {
                var parts = fields.Select(f => Convert.ToString(item[f])).Where(v => !string.IsNullOrWhiteSpace(v) && v != "0").ToArray();
                if (parts.Length > 0) rows.Add(string.Join(" · ", parts));
            }
            return rows.Count == 0 ? "Нет данных" : string.Join(Environment.NewLine, rows);
        }
        catch { return "Нет данных"; }
    }

    private static ulong ReadUInt64(string query, string field)
    {
        try { using var s = new ManagementObjectSearcher(query); foreach (ManagementObject x in s.Get()) return Convert.ToUInt64(x[field]); }
        catch { }
        return 0;
    }

    private static string ReadBattery()
    {
        try
        {
            using var s = new ManagementObjectSearcher("SELECT EstimatedChargeRemaining, BatteryStatus FROM Win32_Battery");
            foreach (ManagementObject x in s.Get())
            {
                var charge = Convert.ToString(x["EstimatedChargeRemaining"]);
                var status = Convert.ToString(x["BatteryStatus"]);
                return $"Заряд: {charge ?? "?"}% · статус: {BatteryStatusText(status)}";
            }
        }
        catch { }
        return "Нет данных / батарея не обнаружена";
    }

    private static string BatteryStatusText(string? status) => status switch
    {
        "1" => "разряжается", "2" => "подключена к питанию", "3" => "полностью заряжена", "4" => "низкий заряд", "5" => "критический заряд", "6" => "заряжается", "7" => "заряжается (высокий уровень)", _ => "не определён"
    };

    private static string ReadBatteryWear()
    {
        // WMI does not expose design/full-charge capacity consistently. Never estimate wear from charge percentage.
        return "Пока нет достоверных данных о ёмкости";
    }
}
