using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.KernelDriver;

namespace LaptopCheck.Services;

public sealed class TemperatureService : IDisposable
{
    public sealed record TemperatureReading(string Name, float Value, string Kind, string HardwareName, string SensorName);
    public sealed record FanReading(string Id, string Name, float? Rpm, bool CanControl, float MinControlValue, float MaxControlValue);
    private readonly Computer _computer = new()
    {
        IsCpuEnabled = true,
        IsGpuEnabled = true,
        IsStorageEnabled = true,
        IsBatteryEnabled = true,
        IsMotherboardEnabled = true,
        IsControllerEnabled = true
    };

    private bool _opened;
    private bool _disposed;
    private string _openError = "";
    private string _lastReadError = "";

    public bool IsAvailable => _opened;

    public string DiagnosticSummary
    {
        get
        {
            if (!_opened)
                return "LibreHardwareMonitor не открыл доступ к датчикам. " + _openError;

            var lines = new List<string>();
            foreach (var hardware in _computer.Hardware)
                AppendHardwareDiagnostic(hardware, lines, 0);

            if (!string.IsNullOrWhiteSpace(_lastReadError))
                lines.Add("Ошибка чтения: " + _lastReadError);

            return lines.Count == 0
                ? "Устройства не перечислены."
                : string.Join(" || ", lines);
        }
    }

    public string FanDiagnosticSummary
    {
        get
        {
            if (!_opened)
                return "Служба датчиков не запущена: " + _openError;

            int hardwareCount = 0;
            int fanCount = 0;
            var devices = new List<string>();
            foreach (var hardware in _computer.Hardware)
                CountFanDiagnostics(hardware, devices, ref hardwareCount, ref fanCount);

            string names = devices.Count == 0
                ? "Устройства мониторинга не перечислены."
                : "Устройства: " + string.Join(", ", devices.Take(6));
            return $"Проверено узлов: {hardwareCount}; датчиков оборотов: {fanCount}. {names}";
        }
    }

    private static void CountFanDiagnostics(
        IHardware hardware, List<string> devices, ref int hardwareCount, ref int fanCount)
    {
        hardwareCount++;
        try
        {
            if (devices.Count < 8)
                devices.Add(hardware.Name + " (" + hardware.HardwareType + ")");
            fanCount += hardware.Sensors.Count(sensor => sensor.SensorType == SensorType.Fan);
            foreach (var child in hardware.SubHardware)
                CountFanDiagnostics(child, devices, ref hardwareCount, ref fanCount);
        }
        catch { /* One inaccessible controller must not hide the remaining diagnostic. */ }
    }

    public TemperatureService()
    {
        try
        {
            // Use the HAWK backend. The previous 0.9.4 package loaded vulnerable WinRing0.
            // HAWK is embedded in the managed package and its temporary service/file are
            // cleaned up by LibreHardwareMonitor when the computer session is closed.
            HardwareDriver.Kind = HardwareDriverKind.Hawk;
            _computer.Open();
            _opened = true;
        }
        catch (Exception ex)
        {
            _openError = ex.ToString();
            _opened = false;
        }
    }

    public IReadOnlyList<TemperatureReading> ReadTemperatures()
    {
        var result = new List<TemperatureReading>();
        if (_disposed || !_opened) return result;

        _lastReadError = "";
        foreach (var hardware in _computer.Hardware)
            ReadHardwareTree(hardware, result);

        return result
            .Where(x => float.IsFinite(x.Value) && x.Value > -20 && x.Value < 150)
            .GroupBy(x => (x.HardwareName, x.SensorName, x.Kind))
            .Select(x => x.OrderByDescending(v => v.Value).First())
            .ToList();
    }

    private void ReadHardwareTree(
        IHardware hardware,
        List<TemperatureReading> result)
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

    public IReadOnlyList<FanReading> ReadFanSensors()
    {
        var result = new List<FanReading>();
        if (_disposed || !_opened) return result;

        foreach (var hardware in _computer.Hardware)
            ReadFanHardwareTree(hardware, result);

        return result
            .Where(x => x.Rpm is null || (float.IsFinite(x.Rpm.Value) && x.Rpm.Value >= 0 && x.Rpm.Value <= 100000))
            .GroupBy(x => x.Id, StringComparer.Ordinal)
            .Select(x => x.First())
            .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static void ReadFanHardwareTree(IHardware hardware, List<FanReading> result)
    {
        try
        {
            hardware.Update();
            foreach (var sensor in hardware.Sensors)
            {
                if (sensor.SensorType != SensorType.Fan) continue;
                float? rpm = sensor.Value is float value && float.IsFinite(value) ? value : null;
                bool canControl = false;
                float min = 0, max = 0;
                try
                {
                    var control = GetFanControl(sensor);
                    if (control is not null &&
                        float.IsFinite(control.MinSoftwareValue) && float.IsFinite(control.MaxSoftwareValue) &&
                        control.MaxSoftwareValue > control.MinSoftwareValue)
                    {
                        canControl = true;
                        min = control.MinSoftwareValue;
                        max = control.MaxSoftwareValue;
                    }
                }
                catch { /* RPM can be available without a supported control interface. */ }
                result.Add(new FanReading(sensor.Identifier.ToString(),
                    $"{hardware.Name} · {sensor.Name}", rpm, canControl, min, max));
            }
        }
        catch { /* One unavailable controller must not hide other fans. */ }
        try
        {
            foreach (var child in hardware.SubHardware)
                ReadFanHardwareTree(child, result);
        }
        catch { }
    }

    public void SetFanSpeed(string fanId, float percent)
    {
        if (!float.IsFinite(percent) || percent < 0 || percent > 100)
            throw new ArgumentOutOfRangeException(nameof(percent));
        var control = GetFanControl(FindFanSensor(fanId));
        if (control is null)
            throw new InvalidOperationException("Управление этим вентилятором не поддерживается.");
        float value = control.MinSoftwareValue +
            (control.MaxSoftwareValue - control.MinSoftwareValue) * (percent / 100f);
        control.SetSoftware(value);
    }

    public void SetFanAuto(string fanId)
    {
        var control = GetFanControl(FindFanSensor(fanId));
        if (control is null)
            throw new InvalidOperationException("Управление этим вентилятором не поддерживается.");
        control.SetDefault();
    }

    private static IControl? GetFanControl(ISensor fanSensor)
    {
        try
        {
            if (fanSensor.Control is not null)
                return fanSensor.Control;

            var sensors = fanSensor.Hardware.Sensors.ToArray();
            var controls = sensors
                .Where(x => x.SensorType == SensorType.Control && x.Control is not null)
                .ToArray();

            var exact = controls.FirstOrDefault(x =>
                string.Equals(x.Name, fanSensor.Name, StringComparison.OrdinalIgnoreCase));
            if (exact?.Control is not null)
                return exact.Control;

            var fans = sensors.Where(x => x.SensorType == SensorType.Fan).ToArray();
            if (fans.Length == 1 && controls.Length == 1)
                return controls[0].Control;
        }
        catch { }

        return null;
    }

    private ISensor FindFanSensor(string fanId)
    {
        if (_disposed || !_opened)
            throw new InvalidOperationException("Доступ к датчикам недоступен.");
        foreach (var hardware in _computer.Hardware)
        {
            var found = FindFanSensor(hardware, fanId);
            if (found is not null) return found;
        }
        throw new InvalidOperationException("Вентилятор больше не обнаружен.");
    }

    private static ISensor? FindFanSensor(IHardware hardware, string fanId)
    {
        foreach (var sensor in hardware.Sensors)
            if (sensor.SensorType == SensorType.Fan &&
                string.Equals(sensor.Identifier.ToString(), fanId, StringComparison.Ordinal))
                return sensor;
        foreach (var child in hardware.SubHardware)
        {
            var found = FindFanSensor(child, fanId);
            if (found is not null) return found;
        }
        return null;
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
        List<TemperatureReading> result)
    {
        foreach (var sensor in hardware.Sensors)
        {
            if (sensor.SensorType != SensorType.Temperature ||
                sensor.Value is not float value ||
                !float.IsFinite(value))
                continue;

            result.Add(new TemperatureReading(
                $"{hardware.Name} · {sensor.Name}",
                value,
                hardware.HardwareType.ToString(),
                hardware.Name,
                sensor.Name));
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
