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
    ulong? ReadErrorsTotal,
    ulong? WriteErrorsTotal,
    string Details);

public sealed class DiskHealthService
{
    private const string StorageNamespace = @"\\.\root\Microsoft\Windows\Storage";

    public IReadOnlyList<DiskHealthInfo> ReadInternalDisks()
    {
        var result = new List<DiskHealthInfo>();
        var scope = new ManagementScope(StorageNamespace);
        scope.Connect();

        // Считываем счётчики напрямую и связываем их с MSFT_PhysicalDisk по DeviceId.
        // Так мы не зависим от WMI-ассоциации, которая у части контроллеров не возвращает объект.
        var countersByDevice = ReadAllCounters(scope);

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

                string deviceId = ReadText(disk["DeviceId"], "");
                countersByDevice.TryGetValue(deviceId, out var counters);
                ulong size = ReadUlong(disk["Size"]) ?? 0;

                result.Add(new DiskHealthInfo(
                    ReadText(disk["FriendlyName"], ReadText(disk["Model"], "Накопитель")),
                    ReadText(disk["Model"], "Нет данных"),
                    MediaTypeText(ReadInt(disk["MediaType"], 0)),
                    BusTypeText(bus),
                    size > 0 ? FormatBytes(size) : "Нет данных",
                    HealthText(ReadInt(disk["HealthStatus"], 5)),
                    counters?.Temperature,
                    counters?.TemperatureMax,
                    counters?.Wear,
                    counters?.PowerOnHours,
                    counters?.ReadErrorsTotal,
                    counters?.WriteErrorsTotal,
                    counters?.Details ?? "Windows не предоставила счётчики надёжности для этого накопителя"));
            }
        }

        return result;
    }

    private static Dictionary<string, CounterValues> ReadAllCounters(ManagementScope scope)
    {
        var result = new Dictionary<string, CounterValues>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var searcher = new ManagementObjectSearcher(
                scope,
                new ObjectQuery("SELECT * FROM MSFT_StorageReliabilityCounter"));

            foreach (ManagementObject counter in searcher.Get())
            {
                using (counter)
                {
                    string deviceId = ReadText(counter["DeviceId"], "");
                    if (string.IsNullOrWhiteSpace(deviceId))
                        continue;

                    // Total — общий счётчик ошибок; если драйвер его не отдаёт,
                    // используем доступный счётчик неисправленных ошибок.
                    var readErrors = ReadUlong(counter["ReadErrorsTotal"])
                        ?? ReadUlong(counter["ReadErrorsUncorrected"]);
                    var writeErrors = ReadUlong(counter["WriteErrorsTotal"])
                        ?? ReadUlong(counter["WriteErrorsUncorrected"]);

                    result[deviceId] = new CounterValues(
                        ReadIntNullable(counter["Temperature"]),
                        ReadIntNullable(counter["TemperatureMax"]),
                        ReadIntNullable(counter["Wear"]),
                        ReadUlong(counter["PowerOnHours"]),
                        readErrors,
                        writeErrors,
                        "Счётчики получены из Windows Storage");
                }
            }
        }
        catch (Exception ex)
        {
            // Ошибка провайдера не должна скрывать обнаруженные физические диски.
            return result;
        }

        return result;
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
        ulong? ReadErrorsTotal,
        ulong? WriteErrorsTotal,
        string Details);
}
