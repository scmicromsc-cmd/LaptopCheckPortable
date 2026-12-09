using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.PawnIo;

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
            var lines = new List<string> { GetPawnIoStatus() };

            if (!_opened)
            {
                lines.Add("LibreHardwareMonitor не открыл доступ к датчикам. " + _openError);
                return string.Join(" || ", lines);
            }
            foreach (var hardware in _computer.Hardware)
                AppendHardwareDiagnostic(hardware, lines, 0);

            if (!string.IsNullOrWhiteSpace(_lastReadError))
                lines.Add("Ошибка чтения: " + _lastReadError);

            return lines.Count == 0
                ? "Устройства не перечислены."
                : string.Join(" || ", lines);
        }
    }

    private static string GetPawnIoStatus()
    {
        try
        {
            return PawnIo.IsInstalled
                ? $"PawnIO: зарегистрирован в Windows, версия {PawnIo.Version}"
                : "PawnIO: не зарегистрирован в Windows. Низкоуровневое чтение температур CPU может быть недоступно.";
        }
        catch (Exception ex)
        {
            return "PawnIO: не удалось проверить состояние — " + ex.GetType().Name + ": " + ex.Message;
        }
    }

    public TemperatureService()
    {
        try
        {
            // В LibreHardwareMonitor 0.9.6 выбор драйверного backend управляется библиотекой.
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

    private static void AppendHardwareDiagnostic(IHardware hardware, List<string> lines, int depth)
    {
        try
        {
            var sensors = hardware.Sensors.ToArray();
            var temperatures = sensors
                .Where(s => s.SensorType == SensorType.Temperature)
                .Select(s => $"{s.Name}={(s.Value.HasValue ? s.Value.Value.ToString("0.0") + "°C" : "нет значения")}")
                .ToArray();

            var otherTypes = sensors
                .Where(s => s.SensorType != SensorType.Temperature)
                .Select(s => s.SensorType.ToString())
                .Distinct()
                .ToArray();

            var indent = depth == 0 ? "" : "↳ ";
            var line = $"{indent}{hardware.Name} [{hardware.HardwareType}]: датчиков {sensors.Length}, температурных {temperatures.Length}";
            if (temperatures.Length > 0)
                line += " (" + string.Join(", ", temperatures.Take(8)) + ")";
            if (otherTypes.Length > 0)
                line += "; прочие типы: " + string.Join(", ", otherTypes.Take(6));
            lines.Add(line);
        }
        catch (Exception ex)
        {
            lines.Add($"{hardware.Name} [{hardware.HardwareType}]: ошибка списка датчиков — {ex.Message}");
        }

        try
        {
            foreach (var child in hardware.SubHardware)
                AppendHardwareDiagnostic(child, lines, depth + 1);
        }
        catch (Exception ex)
        {
            lines.Add($"{hardware.Name}: ошибка дочерних устройств — {ex.Message}");
        }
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
