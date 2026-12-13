
using System.Management;
using LaptopCheck.Models;

namespace LaptopCheck.Services;

public sealed class SystemInfoService
{
    public SystemSnapshot Read()
    {
        var cpu = First(
            "SELECT Name FROM Win32_Processor",
            "Name");

        var gpu = Join(
            "SELECT Name FROM Win32_VideoController",
            "Name");

        var model = First(
            "SELECT Manufacturer, Model FROM Win32_ComputerSystem",
            "Manufacturer", "Model");

        var ramBytes = ReadUInt64(
            "SELECT TotalPhysicalMemory FROM Win32_ComputerSystem",
            "TotalPhysicalMemory");
        var memoryModules = ReadMemoryModuleCount();
        var memorySlots = ReadMemorySlotInfo();

        var os = First(
            "SELECT Caption, Version, OSArchitecture FROM Win32_OperatingSystem",
            "Caption", "Version", "OSArchitecture");

        var drives = Join(
            "SELECT Model, Size, Status FROM Win32_DiskDrive",
            "Model", "Size", "Status");

        var display = Join(
            "SELECT Name, CurrentHorizontalResolution, CurrentVerticalResolution, CurrentRefreshRate FROM Win32_VideoController",
            "Name", "CurrentHorizontalResolution",
            "CurrentVerticalResolution", "CurrentRefreshRate");

        var battery = ReadBattery();
        var wear = ReadBatteryWear();

        return new SystemSnapshot(
            string.IsNullOrWhiteSpace(model) ? Environment.MachineName : model,
            os,
            cpu,
            ramBytes > 0
                ? $"{ramBytes / 1024d / 1024 / 1024:0.0} ГБ"
                : "Нет данных",
            memoryModules,
            memorySlots,
            string.IsNullOrWhiteSpace(gpu) ? "Нет данных" : gpu,
            string.IsNullOrWhiteSpace(drives) ? "Нет данных" : drives,
            string.IsNullOrWhiteSpace(display) ? "Нет данных" : display,
            battery,
            wear,
            DateTime.Now);
    }

    private static string ReadMemoryModuleCount()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT Capacity FROM Win32_PhysicalMemory");
            int count = 0;
            foreach (ManagementObject item in searcher.Get())
            {
                using (item)
                {
                    if (TryReadPositiveCapacity(item["Capacity"]))
                        count++;
                }
            }
            if (count == 0)
                return "Нет данных";
            int lastTwo = count % 100;
            string suffix = lastTwo is >= 11 and <= 14 ? " модулей"
                : count % 10 == 1 ? " модуль"
                : count % 10 is >= 2 and <= 4 ? " модуля"
                : " модулей";
            return count.ToString() + suffix;
        }
        catch
        {
            return "Нет данных";
        }
    }

    private static string ReadMemorySlotInfo()
    {
        try
        {
            int totalSlots = 0;
            using (var searcher = new ManagementObjectSearcher(
                "SELECT MemoryDevices FROM Win32_PhysicalMemoryArray"))
            {
                foreach (ManagementObject item in searcher.Get())
                {
                    using (item)
                    {
                        if (item["MemoryDevices"] is not null)
                        {
                            int slots = Convert.ToInt32(item["MemoryDevices"]);
                            if (slots > 0 && slots <= 64)
                                totalSlots += slots;
                        }
                    }
                }
            }

            int installed = 0;
            using (var searcher = new ManagementObjectSearcher(
                "SELECT Capacity FROM Win32_PhysicalMemory"))
            {
                foreach (ManagementObject item in searcher.Get())
                {
                    using (item)
                    {
                        if (TryReadPositiveCapacity(item["Capacity"]))
                            installed++;
                    }
                }
            }

            // Win32_PhysicalMemoryArray reports the number of memory devices
            // supported by the firmware. Treat it as advisory SMBIOS data.
            if (totalSlots <= 0 || installed <= 0 || installed > totalSlots)
                return "Нет данных";

            int free = totalSlots - installed;
            return $"Всего: {totalSlots} · свободно: {free} (по BIOS)";
        }
        catch
        {
            return "Нет данных";
        }
    }

    private static bool TryReadPositiveCapacity(object? value)
    {
        try { return value != null && Convert.ToUInt64(value) > 0; }
        catch { return false; }
    }

    private static string First(string query, params string[] fields)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(query);

            foreach (ManagementObject item in searcher.Get())
            {
                using (item)
                {
                    return JoinFields(item, fields);
                }
            }
        }
        catch
        {
        }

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
                using (item)
                {
                    var value = JoinFields(item, fields);

                    if (!string.IsNullOrWhiteSpace(value))
                        rows.Add(value);
                }
            }

            return rows.Count == 0
                ? "Нет данных"
                : string.Join(Environment.NewLine, rows);
        }
        catch
        {
            return "Нет данных";
        }
    }

    private static string JoinFields(
        ManagementBaseObject item,
        IEnumerable<string> fields)
    {
        var parts = new List<string>();

        foreach (var field in fields)
        {
            try
            {
                var value = Convert.ToString(item[field])?.Trim();

                if (!string.IsNullOrWhiteSpace(value) && value != "0")
                    parts.Add(value);
            }
            catch
            {
            }
        }

        return string.Join(" · ", parts);
    }

    private static ulong ReadUInt64(string query, string field)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(query);

            foreach (ManagementObject item in searcher.Get())
            {
                using (item)
                {
                    var value = item[field];

                    if (value != null)
                        return Convert.ToUInt64(value);
                }
            }
        }
        catch
        {
        }

        return 0;
    }

    private static string ReadBattery()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT EstimatedChargeRemaining, BatteryStatus FROM Win32_Battery");

            foreach (ManagementObject item in searcher.Get())
            {
                using (item)
                {
                    var charge = item["EstimatedChargeRemaining"];
                    var status = item["BatteryStatus"];

                    var parts = new List<string>();

                    if (charge != null)
                        parts.Add($"Заряд: {Convert.ToInt32(charge)}%");
                    else
                        parts.Add("Заряд: нет данных");

                    parts.Add(BatteryStatusText(Convert.ToString(status)));

                    var rate = ReadBatteryRate();

                    if (!string.IsNullOrWhiteSpace(rate))
                        parts.Add(rate);

                    return string.Join(" · ", parts);
                }
            }
        }
        catch
        {
        }

        return "Нет данных / батарея не обнаружена";
    }

    private static string ReadBatteryRate()
    {
        try
        {
            // ManagementScope не реализует IDisposable.
            var scope = new ManagementScope(@"\\.\root\wmi");
            scope.Connect();

            using var searcher = new ManagementObjectSearcher(
                scope,
                new ObjectQuery(
                    "SELECT ChargeRate, DischargeRate, Charging, Discharging FROM BatteryStatus"));

            foreach (ManagementObject item in searcher.Get())
            {
                using (item)
                {
                    var charging = ReadBool(item["Charging"]);
                    var discharging = ReadBool(item["Discharging"]);

                    if (charging &&
                        TryReadNumber(item["ChargeRate"], out var chargeRate) &&
                        chargeRate > 0)
                    {
                        return $"Скорость зарядки: {chargeRate / 1000d:0.0} Вт";
                    }

                    if (discharging &&
                        TryReadNumber(item["DischargeRate"], out var dischargeRate) &&
                        dischargeRate > 0)
                    {
                        return $"Потребление батареи: {dischargeRate / 1000d:0.0} Вт";
                    }
                }
            }
        }
        catch
        {
        }

        return "";
    }

    private static string ReadBatteryWear()
    {
        try
        {
            // ManagementScope не реализует IDisposable.
            var scope = new ManagementScope(@"\\.\root\wmi");
            scope.Connect();

            ulong designCapacity = 0;
            ulong fullCapacity = 0;

            using (var designSearcher = new ManagementObjectSearcher(
                scope,
                new ObjectQuery("SELECT DesignedCapacity FROM BatteryStaticData")))
            {
                foreach (ManagementObject item in designSearcher.Get())
                {
                    using (item)
                    {
                        if (TryReadNumber(item["DesignedCapacity"], out var value))
                        {
                            designCapacity = value;
                            break;
                        }
                    }
                }
            }

            using (var fullSearcher = new ManagementObjectSearcher(
                scope,
                new ObjectQuery("SELECT FullChargedCapacity FROM BatteryFullChargedCapacity")))
            {
                foreach (ManagementObject item in fullSearcher.Get())
                {
                    using (item)
                    {
                        if (TryReadNumber(item["FullChargedCapacity"], out var value))
                        {
                            fullCapacity = value;
                            break;
                        }
                    }
                }
            }

            if (designCapacity == 0 || fullCapacity == 0)
                return "Износ: нет достоверных данных";

            var health = Math.Clamp(
                fullCapacity * 100d / designCapacity,
                0d,
                100d);

            var wear = 100d - health;

            return $"Износ: {wear:0.0}% · ёмкость: {fullCapacity} из {designCapacity} мВт·ч";
        }
        catch
        {
            return "Износ: нет достоверных данных";
        }
    }

    private static bool TryReadNumber(object? value, out ulong result)
    {
        try
        {
            if (value != null)
            {
                result = Convert.ToUInt64(value);
                return true;
            }
        }
        catch
        {
        }

        result = 0;
        return false;
    }

    private static bool ReadBool(object? value)
    {
        try
        {
            return value != null && Convert.ToBoolean(value);
        }
        catch
        {
            return false;
        }
    }

    private static string BatteryStatusText(string? status) => status switch
    {
        "1" => "разряжается",
        "2" => "подключена к питанию",
        "3" => "полностью заряжена",
        "4" => "низкий заряд",
        "5" => "критический заряд",
        "6" => "заряжается",
        "7" => "заряжается (высокий уровень)",
        _ => "статус не определён"
    };
}
