using System.Numerics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace LaptopCheck.Services;

internal sealed record NvmeSmartData(
    int? Temperature,
    int? Wear,
    ulong? PowerOnHours,
    ulong? DataUnitsRead,
    ulong? DataUnitsWritten,
    ulong? MediaErrors,
    ulong? ErrorLogEntries,
    ulong? PowerCycles,
    ulong? UnsafeShutdowns,
    byte CriticalWarning);

internal static class NvmeSmartReader
{
    private const uint IoctlStorageQueryProperty = 0x002D1400;
    private const uint GenericRead = 0x80000000;
    private const uint ShareRead = 0x00000001;
    private const uint ShareWrite = 0x00000002;
    private const uint OpenExisting = 3;
    private const int BufferHeaderSize = 48;
    private const int HealthLogSize = 512;

    public static NvmeSmartData? Read(int physicalDriveNumber)
    {
        if (physicalDriveNumber < 0 || !OperatingSystem.IsWindows())
            return null;

        using var handle = CreateFile(
            $@"\\.\PhysicalDrive{physicalDriveNumber}",
            GenericRead,
            ShareRead | ShareWrite,
            IntPtr.Zero,
            OpenExisting,
            0,
            IntPtr.Zero);

        if (handle.IsInvalid)
            return null;

        var input = new byte[BufferHeaderSize];
        WriteUInt32(input, 0, 50); // StorageDeviceProtocolSpecificProperty
        WriteUInt32(input, 4, 0);  // PropertyStandardQuery
        WriteUInt32(input, 8, 3);  // ProtocolTypeNvme
        WriteUInt32(input, 12, 2); // NVMeDataTypeLogPage
        WriteUInt32(input, 16, 0x02); // SMART / Health Information log page
        WriteUInt32(input, 20, 0);
        WriteUInt32(input, 24, 40); // Offset from STORAGE_PROTOCOL_SPECIFIC_DATA
        WriteUInt32(input, 28, HealthLogSize);

        var output = new byte[BufferHeaderSize + HealthLogSize];
        uint returned;

        if (!DeviceIoControl(
                handle,
                IoctlStorageQueryProperty,
                input,
                (uint)input.Length,
                output,
                (uint)output.Length,
                out returned,
                IntPtr.Zero) ||
            returned < output.Length)
            return null;

        uint dataOffset = ReadUInt32(output, 24);
        uint dataLength = ReadUInt32(output, 28);
        if (dataOffset < 40 || dataLength < HealthLogSize ||
            BufferHeaderSize - 40 + dataOffset + HealthLogSize > returned)
            return null;

        int dataStart = 8 + checked((int)dataOffset);
        var log = output.AsSpan(dataStart, HealthLogSize);

        int kelvin = log[2] << 8 | log[1];
        int? temperature = kelvin is >= 200 and <= 500 ? kelvin - 273 : null;
        int wear = log[5];

        return new NvmeSmartData(
            temperature,
            wear == 0xFF ? null : wear,
            ReadUInt128AsUInt64(log.Slice(128, 16)),
            ReadUInt128AsUInt64(log.Slice(32, 16)),
            ReadUInt128AsUInt64(log.Slice(48, 16)),
            ReadUInt128AsUInt64(log.Slice(160, 16)),
            ReadUInt128AsUInt64(log.Slice(176, 16)),
            ReadUInt128AsUInt64(log.Slice(112, 16)),
            ReadUInt128AsUInt64(log.Slice(144, 16)),
            log[0]);
    }

    private static ulong? ReadUInt128AsUInt64(ReadOnlySpan<byte> bytes)
    {
        var value = new BigInteger(bytes, isUnsigned: true, isBigEndian: false);
        return value <= ulong.MaxValue ? (ulong)value : null;
    }

    private static void WriteUInt32(byte[] buffer, int offset, uint value) =>
        BitConverter.GetBytes(value).CopyTo(buffer, offset);

    private static uint ReadUInt32(byte[] buffer, int offset) =>
        BitConverter.ToUInt32(buffer, offset);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(
        string fileName,
        uint desiredAccess,
        uint shareMode,
        IntPtr securityAttributes,
        uint creationDisposition,
        uint flagsAndAttributes,
        IntPtr templateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(
        SafeFileHandle device,
        uint controlCode,
        byte[] inputBuffer,
        uint inputBufferSize,
        byte[] outputBuffer,
        uint outputBufferSize,
        out uint bytesReturned,
        IntPtr overlapped);
}
