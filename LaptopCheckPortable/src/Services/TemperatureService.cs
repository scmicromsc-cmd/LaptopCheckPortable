using LibreHardwareMonitor.Hardware;

namespace LaptopCheck.Services;

public sealed class TemperatureService : IDisposable
{
    private readonly Computer _computer = new()
    {
        IsCpuEnabled = true,
        IsGpuEnabled = true,
        IsStorageEnabled = true,
        IsBatteryEnabled = true,
        IsMotherboardEnabled = true
    };

    private bool _opened;
    private bool _disposed;
    private string _openError = "";
    private string _lastReadError = "";

    public string DiagnosticSummary
    {
        get
        {
            if (!_opened)
                return "LibreHardwareMonitor не открыл доступ к датчикам. " + _openError;

            return string.Join(" · ", new[]
            {
                $"Обнаружено устройств: {_computer.Hardware.Length}",
                string.IsNullOrWhiteSpace(_lastReadError) ? "" : "Ошибка чтения: " + _lastReadError
            }.Where(x => !string.IsNullOrWhiteSpace(x)));
        }
    }

    public TemperatureService()
    {
        try
        {
            _computer.Open();
            _opened = true;
        }
        catch (Exception ex)
        {
            _openError = ex.GetType().Name + ": " + ex.Message;
            _opened = false;
        }
    }

    public IReadOnlyList<(string Name, float Value, string Kind)> ReadTemperatures()
    {
        var result = new List<(string Name, float Value, string Kind)>();
        if (_disposed || !_opened) return result;

        _lastReadError = "";
        foreach (var hardware in _computer.Hardware)
            ReadHardwareTree(hardware, result);

        return result
            .Where(x => float.IsFinite(x.Value) && x.Value > -20 && x.Value < 150)
            .GroupBy(x => (x.Name, x.Kind))
            .Select(x => x.OrderByDescending(v => v.Value).First())
            .ToList();
    }

    private void ReadHardwareTree(
        IHardware hardware,
        List<(string Name, float Value, string Kind)> result)
    {
        try
        {
            hardware.Update();
            Add(hardware, result);
        }
        catch (Exception ex)
        {
            if (string.IsNullOrWhiteSpace(_lastReadError))
                _lastReadError = hardware.Name + ": " + ex.GetType().Name + " — " + ex.Message;
        }

        IHardware[] children;
        try
        {
            children = hardware.SubHardware.ToArray();
        }
        catch (Exception ex)
        {
            if (string.IsNullOrWhiteSpace(_lastReadError))
                _lastReadError = hardware.Name + " / дочерние датчики: " + ex.Message;
            return;
        }

        foreach (var child in children)
            ReadHardwareTree(child, result);
    }

    private static void Add(
        IHardware hardware,
        List<(string Name, float Value, string Kind)> result)
    {
        foreach (var sensor in hardware.Sensors)
        {
            if (sensor.SensorType != SensorType.Temperature ||
                sensor.Value is not float value ||
                !float.IsFinite(value))
                continue;

            result.Add((
                $"{hardware.Name} · {sensor.Name}",
                value,
                hardware.HardwareType.ToString()));
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_opened)
        {
            try { _computer.Close(); }
            catch { }
        }
    }
}
