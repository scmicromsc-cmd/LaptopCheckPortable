
using LibreHardwareMonitor.Hardware;

namespace LaptopCheck.Services;

public sealed class TemperatureService : IDisposable
{
    private readonly Computer _computer = new()
    {
        IsCpuEnabled = true,
        IsGpuEnabled = true,
        IsStorageEnabled = true,
        IsBatteryEnabled = true
    };

    private bool _opened;
    private bool _disposed;

    public TemperatureService()
    {
        try
        {
            _computer.Open();
            _opened = true;
        }
        catch
        {
            _opened = false;
        }
    }

    public IReadOnlyList<(string Name, float Value, string Kind)> ReadTemperatures()
    {
        var result = new List<(string Name, float Value, string Kind)>();

        if (_disposed || !_opened)
            return result;

        foreach (var hardware in _computer.Hardware)
        {
            try
            {
                hardware.Update();
                Add(hardware, result);
            }
            catch
            {
                // Ошибка одного устройства не должна останавливать остальные.
            }

            IReadOnlyList<IHardware> subHardware;

            try
            {
                subHardware = hardware.SubHardware.ToArray();
            }
            catch
            {
                continue;
            }

            foreach (var sub in subHardware)
            {
                try
                {
                    sub.Update();
                    Add(sub, result);
                }
                catch
                {
                    // Продолжаем опрос остальных дочерних устройств.
                }
            }
        }

        return result
            .Where(x => float.IsFinite(x.Value) && x.Value > -20 && x.Value < 150)
            .GroupBy(x => (x.Name, x.Kind))
            .Select(x => x.OrderByDescending(v => v.Value).First())
            .ToList();
    }

    private static void Add(
        IHardware hardware,
        List<(string Name, float Value, string Kind)> result)
    {
        IEnumerable<ISensor> sensors;

        try
        {
            sensors = hardware.Sensors.ToArray();
        }
        catch
        {
            return;
        }

        foreach (var sensor in sensors)
        {
            try
            {
                if (sensor.SensorType != SensorType.Temperature ||
                    sensor.Value is not float value ||
                    !float.IsFinite(value))
                    continue;

                result.Add((
                    $"{hardware.Name} · {sensor.Name}",
                    value,
                    hardware.HardwareType.ToString()
                ));
            }
            catch
            {
                // Пропускаем только проблемный датчик.
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;

        if (_opened)
        {
            try
            {
                _computer.Close();
            }
            catch
            {
                // Освобождение ресурсов не должно завершать приложение с ошибкой.
            }
        }
    }
}
