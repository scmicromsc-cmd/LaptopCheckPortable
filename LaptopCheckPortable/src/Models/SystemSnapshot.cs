namespace LaptopCheck.Models;

public sealed record SystemSnapshot(
    string DeviceName,
    string OperatingSystem,
    string Processor,
    string Memory,
    string MemoryModules,
    string MemorySlots,
    string Graphics,
    string Drives,
    string Display,
    string Battery,
    string BatteryWear,
    DateTime CapturedAt);
