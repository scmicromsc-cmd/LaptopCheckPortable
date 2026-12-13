using System.Management;

namespace LaptopCheck.Services;

public sealed record DiskHealthInfo(
    string Name,
    string Model,
    string MediaType,
    string BusType,
    string Capacity,
    string Health,
    int? Temperature,
    int? TemperatureMax,
    int? Wear,
    ulong? PowerOnHours,
    ulong? PowerCycles,
    string Details,
    ulong? ReallocatedSectors,
    ulong? PendingSectors,
    ulong? UncorrectableSectors,
    ulong? UdmaCrcErrors);

public sealed class DiskHealthService
{
    private const string StorageNamespace = @"\\.\root\Microsoft\Windows\Storage";

    public IReadOnlyList<DiskHealthInfo> ReadInternalDisks(IReadOnlyList<TemperatureService.TemperatureReading> temperatureReadings)
    {
        var result = new List<DiskHealthInfo>();
        var scope = new ManagementScope(StorageNamespace);
        scope.Connect();

        using var searcher = new ManagementObjectSearcher(
            scope,
            new ObjectQuery("SELECT * FROM MSFT_PhysicalDisk"));

        foreach (ManagementObject disk in searcher.Get())
        {
            using (disk)
            {
                int bus = ReadInt(disk["BusType"], -1);

                // USB-накопители в первой версии не включаем.
                if (bus == 7)
                    continue;

                var counters = ReadCounters(disk);
                int physicalDriveNumber = ReadInt(disk["DeviceId"], -1);
                var nvme = bus == 17
                    ? NvmeSmartReader.Read(physicalDriveNumber)
                    : null;
                var ata = bus is 3 or 11
                    ? AtaSmartReader.Read(physicalDriveNumber)
                    : null;
                int? smartTemperature = bus == 17
                    ? nvme?.Temperature
                    : bus is 3 or 11 ? ata?.Temperature : null;
                int? diskTemperature = smartTemperature ?? counters.Temperature ??
                    FindTemperature(temperatureReadings, ReadText(disk["FriendlyName"], ""), ReadText(disk["Model"], ""));
                ulong size = ReadUlong(disk["Size"]) ?? 0;
                string details = BuildDetails(counters.Details, nvme, ata);

                result.Add(new DiskHealthInfo(
                    ReadText(disk["FriendlyName"], ReadText(disk["Model"], "Накопитель")),
                    ReadText(disk["Model"], "Нет данных"),
                    MediaTypeText(ReadInt(disk["MediaType"], 0)),
                    BusTypeText(bus),
                    size > 0 ? FormatBytes(size) : "Нет данных",
                    HealthText(ReadInt(disk["HealthStatus"], 5)),
                    diskTemperature,
                    counters.TemperatureMax,
                    nvme?.Wear ?? counters.Wear,
                    nvme?.PowerOnHours ?? counters.PowerOnHours,
                    nvme?.PowerCycles ?? ata?.PowerCycles,
                    details,
                    ata?.ReallocatedSectors,
                    ata?.PendingSectors,
                    ata?.UncorrectableSectors,
                    ata?.UdmaCrcErrors));
            }
        }

        return result;
    }

    // Main-window temperatures come only from the drive's own SMART data.
    // LHM may expose several controller/NAND sensors; taking their maximum can
    // display a secondary sensor as the drive temperature.
    public IReadOnlyList<(string Name, int Temperature)> ReadSmartTemperatures()
    {
        var result = new List<(string Name, int Temperature)>();
        var scope = new ManagementScope(StorageNamespace);
        scope.Connect();

        using var searcher = new ManagementObjectSearcher(
            scope,
            new ObjectQuery("SELECT * FROM MSFT_PhysicalDisk"));

        foreach (ManagementObject disk in searcher.Get())
        {
            using (disk)
            {
                int bus = ReadInt(disk["BusType"], -1);
                if (bus == 7) continue; // USB is intentionally excluded.

                int number = ReadInt(disk["DeviceId"], -1);
                int? temperature = bus == 17
                    ? NvmeSmartReader.Read(number)?.Temperature
                    : bus is 3 or 11 ? AtaSmartReader.Read(number)?.Temperature : null;

                if (temperature is not int value || value < 0 || value > 120)
                    continue;

                string name = ReadText(
                    disk["FriendlyName"],
                    ReadText(disk["Model"], $"Накопитель {number + 1}"));
                result.Add((name, value));
            }
        }

        return result;
    }

    private static string BuildDetails(string windowsDetails, NvmeSmartData? nvme, AtaSmartData? ata)
    {
        if (nvme is null && ata is null)
            return windowsDetails;
        if (nvme is null && ata is not null)
        {
            return "ATA SMART напрямую; атрибуты поверхности и интерфейса прочитаны";
        }
        if (nvme is null)
            return windowsDetails;

        static string FormatTerabytes(ulong? units)
        {
            if (!units.HasValue)
                return "нет данных";

            double terabytes = units.Value * 512_000d / 1_000_000_000_000d;
            return $"{terabytes:0.##} ТБ";
        }

        var parts = new List<string>
        {
            "NVMe SMART напрямую",
            $"прочитано {FormatTerabytes(nvme.DataUnitsRead)}",
            $"записано {FormatTerabytes(nvme.DataUnitsWritten)}",
            $"ошибки носителя {nvme.MediaErrors?.ToString("N0") ?? "нет данных"}",
            $"записи журнала ошибок {nvme.ErrorLogEntries?.ToString("N0") ?? "нет данных"}",
            $"аварийные отключения {nvme.UnsafeShutdowns?.ToString("N0") ?? "нет данных"}"
        };

        if (nvme.CriticalWarning != 0)
            parts.Add($"критическое предупреждение 0x{nvme.CriticalWarning:X2}");

        return string.Join("; ", parts);
    }

    private static CounterValues ReadCounters(ManagementObject disk)
    {
        try
        {
            using var related = disk.GetRelated(
                "MSFT_StorageReliabilityCounter",
                "MSFT_PhysicalDiskToStorageReliabilityCounter",
                null, null,
                "StorageReliabilityCounter",
                "PhysicalDisk",
                false,
                null);

            foreach (ManagementObject counter in related)
            {
                using (counter)
                {
                    return new CounterValues(
                        ReadIntNullable(counter["Temperature"]),
                        ReadIntNullable(counter["TemperatureMax"]),
                        ReadIntNullable(counter["Wear"]),
                        ReadUlong(counter["PowerOnHours"]),
                        "Счётчики получены из Windows Storage");
                }
            }
        }
        catch
        {
            // Некоторые контроллеры и драйверы не предоставляют этот набор данных.
        }

        return new CounterValues(null, null, null, null,
            "Windows не предоставила SMART-счётчики; температура проверена через LibreHardwareMonitor");
    }

    private static int? FindTemperature(
        IReadOnlyList<TemperatureService.TemperatureReading> readings,
        string friendlyName,
        string model)
    {
        var candidates = new[] { friendlyName, model }
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        foreach (var candidate in candidates)
        {
            var match = readings
                .Where(x =>
                    (x.Kind.Contains("Storage", StringComparison.OrdinalIgnoreCase) ||
                     x.Kind.Contains("Nvme", StringComparison.OrdinalIgnoreCase)) &&
                    (x.HardwareName.Contains(candidate, StringComparison.OrdinalIgnoreCase) ||
                     candidate.Contains(x.HardwareName, StringComparison.OrdinalIgnoreCase)))
                .Select(x => (int?)Math.Round(x.Value))
                .FirstOrDefault();

            if (match.HasValue)
                return match;
        }

        return null;
    }

    private static string ReadText(object? value, string fallback)
    {
        var text = Convert.ToString(value)?.Trim();
        return string.IsNullOrWhiteSpace(text) ? fallback : text;
    }

    private static int ReadInt(object? value, int fallback)
    {
        try { return value == null ? fallback : Convert.ToInt32(value); }
        catch { return fallback; }
    }

    private static int? ReadIntNullable(object? value)
    {
        try { return value == null ? null : Convert.ToInt32(value); }
        catch { return null; }
    }

    private static ulong? ReadUlong(object? value)
    {
        try { return value == null ? null : Convert.ToUInt64(value); }
        catch { return null; }
    }

    private static string FormatBytes(ulong bytes)
    {
        string[] units = { "Б", "КБ", "МБ", "ГБ", "ТБ" };
        double value = bytes;
        int unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }
        return $"{value:0.##} {units[unit]}";
    }

    private static string MediaTypeText(int value) => value switch
    {
        3 => "HDD",
        4 => "SSD",
        5 => "SCM",
        _ => "Не определён"
    };

    private static string BusTypeText(int value) => value switch
    {
        3 => "ATA",
        8 => "RAID",
        11 => "SATA",
        13 => "SAS",
        17 => "NVMe",
        18 => "Storage Spaces",
        -1 => "Не определён",
        _ => $"Интерфейс {value}"
    };

    private static string HealthText(int value) => value switch
    {
        0 => "Исправен",
        1 => "Предупреждение",
        2 => "Неисправен",
        _ => "Неизвестно"
    };

    private sealed record CounterValues(
        int? Temperature,
        int? TemperatureMax,
        int? Wear,
        ulong? PowerOnHours,
        string Details);
}
