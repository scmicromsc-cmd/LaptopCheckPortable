using System.Management;
using System.Windows.Forms;

namespace LaptopCheck.Services;

public sealed class BatteryInfoService
{
    public BatteryInfo Read()
    {
        var scope = new ManagementScope(@"\\.\root\wmi");
        scope.Connect();

        using var staticData = ReadFirst(scope, "SELECT * FROM BatteryStaticData");
        using var fullData = ReadFirst(scope, "SELECT * FROM BatteryFullChargedCapacity");
        using var statusData = ReadFirst(scope, "SELECT * FROM BatteryStatus");
        using var cycleData = ReadFirst(scope, "SELECT * FROM BatteryCycleCount");
        using var temperatureData = ReadFirst(scope, "SELECT * FROM BatteryTemperature");
        using var winBattery = ReadFirst(new ManagementScope(@"\\.\root\cimv2"),
            "SELECT * FROM Win32_Battery");

        var design = Number(staticData, "DesignedCapacity");
        var full = Number(fullData, "FullChargedCapacity");
        var remaining = Number(statusData, "RemainingCapacity");
        var voltage = Number(statusData, "Voltage");
        var cycles = Number(cycleData, "CycleCount");
        var chargeRate = Number(statusData, "ChargeRate");
        var dischargeRate = Number(statusData, "DischargeRate");
        var percent = Number(winBattery, "EstimatedChargeRemaining");

        if (percent < 0 && full > 0 && remaining >= 0)
            percent = (long)Math.Clamp(Math.Round(remaining * 100d / full), 0d, 100d);

        var charging = Boolean(statusData, "Charging");
        var discharging = Boolean(statusData, "Discharging");
        var online = Boolean(statusData, "PowerOnline");
        var powerLine = SystemInformation.PowerStatus.PowerLineStatus;

        var state = BatteryState(winBattery, charging, discharging, online);
        var source = online || powerLine == PowerLineStatus.Online
            ? "От сети"
            : discharging || powerLine == PowerLineStatus.Offline
                ? "От аккумулятора"
                : "Не определён";

        var remainingMinutes = Number(winBattery, "EstimatedRunTime");
        if (remainingMinutes <= 0 || remainingMinutes >= 71582788)
        {
            remainingMinutes = discharging && dischargeRate > 0 && remaining > 0
                ? (long)Math.Round(remaining * 60d / dischargeRate)
                : -1;
        }

        var fullRuntimeMinutes = discharging && dischargeRate > 0 && full > 0
            ? (long)Math.Round(full * 60d / dischargeRate)
            : -1;

        var fullChargeMinutes = charging && chargeRate > 0 && full > remaining && remaining >= 0
            ? (long)Math.Round((full - remaining) * 60d / chargeRate)
            : -1;

        var wear = design > 0 && full > 0
            ? Math.Clamp(100d - full * 100d / design, 0d, 100d)
            : (double?)null;

        var batteryTemperature = Number(temperatureData, "Temperature");
        var temperatureText = batteryTemperature > 0
            ? $"{batteryTemperature / 10d - 273.15d:0.0} °C"
            : "Нет данных";

        return new BatteryInfo(
            source,
            state,
            TimeText(fullRuntimeMinutes),
            TimeText(remainingMinutes),
            String(staticData, "DeviceName"),
            String(staticData, "ManufactureName"),
            Chemistry(staticData, winBattery),
            CapacityText(design),
            CapacityText(full),
            CapacityText(remaining),
            voltage > 0 ? $"{voltage / 1000d:0.00} В" : "Нет данных",
            wear.HasValue ? $"{wear.Value:0.0}%" : "Нет данных",
            wear.HasValue ? HealthText(wear.Value) : "Нет данных",
            cycles > 0 ? $"{cycles:N0}" : null,
            percent >= 0 ? $"{percent}%" : "Нет данных",
            charging && chargeRate > 0 ? $"{chargeRate / 1000d:0.0} Вт" : "Нет данных",
            discharging && dischargeRate > 0 ? $"{dischargeRate / 1000d:0.0} Вт" : "Нет данных",
            TimeText(fullChargeMinutes),
            temperatureText);
    }

    private static ManagementObject? ReadFirst(ManagementScope scope, string query)
    {
        try
        {
            scope.Connect();
            using var searcher = new ManagementObjectSearcher(scope, new ObjectQuery(query));
            foreach (ManagementObject item in searcher.Get())
                return item;
        }
        catch
        {
        }

        return null;
    }

    private static long Number(ManagementObject? item, string property)
    {
        try
        {
            var value = item?[property];
            return value == null ? -1 : Convert.ToInt64(value);
        }
        catch { return -1; }
    }

    private static bool Boolean(ManagementObject? item, string property)
    {
        try { return item?[property] != null && Convert.ToBoolean(item[property]); }
        catch { return false; }
    }

    private static string Value(ManagementObject? item, string property)
    {
        try { return Convert.ToString(item?[property])?.Trim() ?? ""; }
        catch { return ""; }
    }

    private static string? String(ManagementObject? item, string property)
    {
        var value = Value(item, property);
        return string.IsNullOrWhiteSpace(value) || value == "0" ? null : value;
    }

    private static string Chemistry(ManagementObject? data, ManagementObject? battery)
    {
        var raw = String(data, "Chemistry") ?? String(battery, "Chemistry");
        if (string.IsNullOrWhiteSpace(raw)) return "Нет данных";

        if (int.TryParse(raw, out var code))
            return code switch
            {
                3 => "Свинцово-кислотная",
                4 => "Ni-Cd",
                5 => "Ni-MH",
                6 => "Li-ion",
                8 => "Li-polymer",
                _ => "Другая"
            };

        if (raw.Contains("LION", StringComparison.OrdinalIgnoreCase) ||
            raw.Contains("Li-ion", StringComparison.OrdinalIgnoreCase)) return "Li-ion";
        if (raw.Contains("LiPo", StringComparison.OrdinalIgnoreCase) ||
            raw.Contains("Poly", StringComparison.OrdinalIgnoreCase)) return "Li-polymer";
        if (raw.Contains("NiCd", StringComparison.OrdinalIgnoreCase)) return "Ni-Cd";
        if (raw.Contains("NiMH", StringComparison.OrdinalIgnoreCase)) return "Ni-MH";
        if (raw.Contains("PbAc", StringComparison.OrdinalIgnoreCase)) return "Свинцово-кислотная";
        return raw;
    }

    private static string BatteryState(ManagementObject? battery, bool charging, bool discharging, bool online)
    {
        if (charging) return "Заряжается";
        if (discharging) return "Разряжается";
        var status = Number(battery, "BatteryStatus");
        return status switch
        {
            1 => "Разряжается",
            2 => "Подключена к питанию",
            3 => "Полностью заряжена",
            4 => "Низкий заряд",
            5 => "Критический заряд",
            6 or 7 => "Заряжается",
            _ when online => "От сети",
            _ => "Состояние не определено"
        };
    }

    private static string CapacityText(long value) =>
        value > 0 ? $"{value:N0} мВт·ч" : "Нет данных";

    private static string TimeText(long minutes)
    {
        if (minutes <= 0 || minutes >= 71582788) return "Нет данных";
        var span = TimeSpan.FromMinutes(minutes);
        return span.TotalHours >= 1
            ? $"{(int)span.TotalHours} ч {span.Minutes:00} мин"
            : $"{span.Minutes} мин";
    }

    private static string HealthText(double wear) => wear switch
    {
        <= 10 => "Отличное",
        <= 20 => "Хорошее",
        <= 40 => "Удовлетворительное",
        _ => "Изношена"
    };
}

public sealed record BatteryInfo(
    string PowerSource,
    string State,
    string FullRuntime,
    string RemainingRuntime,
    string? DeviceName,
    string? Manufacturer,
    string Chemistry,
    string DesignCapacity,
    string FullChargeCapacity,
    string CurrentCapacity,
    string Voltage,
    string Wear,
    string Health,
    string? CycleCount,
    string ChargePercent,
    string ChargeRate,
    string DischargeRate,
    string TimeToFullCharge,
    string Temperature);
