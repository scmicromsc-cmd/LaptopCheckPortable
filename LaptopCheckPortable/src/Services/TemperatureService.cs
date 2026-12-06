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

    public TemperatureService()
    {
        try { _computer.Open(); } catch { }
    }

    public IReadOnlyList<(string Name, float Value, string Kind)> ReadTemperatures()
    {
        var result = new List<(string, float, string)>();
        try
        {
            foreach (var hardware in _computer.Hardware)
            {
                hardware.Update();
                foreach (var sub in hardware.SubHardware) sub.Update();
                Add(hardware, result);
                foreach (var sub in hardware.SubHardware) Add(sub, result);
            }
        }
        catch { }
        return result;
    }

    private static void Add(IHardware hardware, List<(string, float, string)> result)
    {
        foreach (var sensor in hardware.Sensors)
            if (sensor.SensorType == SensorType.Temperature && sensor.Value is float value)
                result.Add(($"{hardware.Name} · {sensor.Name}", value, hardware.HardwareType.ToString()));
    }

    public void Dispose() { try { _computer.Close(); } catch { } }
}
