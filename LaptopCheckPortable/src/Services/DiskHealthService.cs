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
    ulong? ReadErrorsUncorrected,
    ulong? WriteErrorsUncorrected,
    string Details);

public sealed class DiskHealthService
{
    private const string StorageNamespace = @"\\.\root\Microsoft\Windows\Storage";

    public IReadOnlyList<DiskHealthInfo> ReadInternalDisks()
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
                ulong size = ReadUlong(disk["Size"]) ?? 0;

                result.Add(new DiskHealthInfo(
                    ReadText(disk["FriendlyName"], ReadText(disk["Model"], "Накопитель")),
                    ReadText(disk["Model"], "Нет данных"),
                    MediaTypeText(ReadInt(disk["MediaType"], 0)),
                    BusTypeText(bus),
                    size > 0 ? FormatBytes(size) : "Нет данных",
                    HealthText(ReadInt(disk["HealthStatus"], 5)),
                    counters.Temperature,
                    counters.TemperatureMax,
                    counters.Wear,
                    counters.PowerOnHours,
                    counters.ReadErrorsUncorrected,
                    counters.WriteErrorsUncorrected,
                    counters.Details));
            }
        }

        return result;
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
                        ReadUlong(counter["ReadErrorsUncorrected"]),
                        ReadUlong(counter["WriteErrorsUncorrected"]),
                        "Показатели получены от накопителя");
                }
            }
        }
        catch
        {
            // Некоторые контроллеры и драйверы не предоставляют этот набор данных.
        }

        return new CounterValues(null, null, null, null, null, null,
            "Windows не получила SMART-показатели от этого накопителя");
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
        ulong? ReadErrorsUncorrected,
        ulong? WriteErrorsUncorrected,
        string Details);
}
