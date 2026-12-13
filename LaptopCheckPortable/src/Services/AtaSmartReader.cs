using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace LaptopCheck.Services;

internal sealed record AtaSmartData(
    ulong? ReallocatedSectors,
    ulong? PendingSectors,
    ulong? UncorrectableSectors,
    ulong? UdmaCrcErrors,
    ulong? PowerCycles,
    int? Temperature);

internal static class AtaSmartReader
{
    private const uint IoctlSmartReceiveDriveData = 0x0007C088;
    private const uint GenericRead = 0x80000000;
    private const uint GenericWrite = 0x40000000;
    private const uint ShareRead = 0x00000001;
    private const uint ShareWrite = 0x00000002;
    private const uint OpenExisting = 3;
    private const byte SmartCommand = 0xB0;
    private const byte SmartReadData = 0xD0;

    public static AtaSmartData? Read(int physicalDriveNumber)
    {
        if (physicalDriveNumber < 0 || physicalDriveNumber > byte.MaxValue || !OperatingSystem.IsWindows())
            return null;

        // SMART_RCV_DRIVE_DATA requests FILE_READ_ACCESS | FILE_WRITE_ACCESS at the IOCTL level.
        // The command below only reads SMART attributes; no disk sectors are written.
        using var handle = CreateFile(
            $@"\\.\PhysicalDrive{physicalDriveNumber}",
            GenericRead | GenericWrite,
            ShareRead | ShareWrite,
            IntPtr.Zero,
            OpenExisting,
            0,
            IntPtr.Zero);

        if (handle.IsInvalid)
            return null;

        // SENDCMDINPARAMS: 32-byte header followed by no input payload.
        var input = new byte[32];
        WriteUInt32(input, 0, 512); // cBufferSize
        input[4] = SmartReadData; // bFeatures
        input[5] = 1;              // bSectorCount
        input[6] = 1;              // bSectorNumber
        input[7] = 0x4F;           // SMART cylinder low
        input[8] = 0xC2;           // SMART cylinder high
        input[9] = 0xA0;           // master device
        input[10] = SmartCommand;  // command
        input[12] = (byte)physicalDriveNumber; // physical drive number
        input[13] = 0;             // reserved

        // SENDCMDOUTPARAMS header (16 bytes) + one 512-byte SMART sector.
        var output = new byte[528];
        if (!DeviceIoControl(
                handle,
                IoctlSmartReceiveDriveData,
                input,
                (uint)input.Length,
                output,
                (uint)output.Length,
                out uint returned,
                IntPtr.Zero) ||
            returned < output.Length ||
            output[4] != 0)
            return null;

        var attributes = output.AsSpan(16, 512);
        ulong? reallocated = null;
        ulong? pending = null;
        ulong? uncorrectable = null;
        ulong? crc = null;
        ulong? powerCycles = null;
        int? temperature = null;

        // ATA SMART attribute table: 30 twelve-byte records, starting at byte 2.
        for (int offset = 2; offset + 12 <= 362; offset += 12)
        {
            byte id = attributes[offset];
            if (id == 0 || id == 0xFF)
                continue;

            ulong raw = ReadRaw48(attributes.Slice(offset + 5, 6));
            switch (id)
            {
                case 5:   reallocated = raw; break;
                case 12:  powerCycles = raw; break;
                case 197: pending = raw; break;
                case 198: uncorrectable = raw; break;
                case 199: crc = raw; break;
                case 190:
                    temperature ??= ReadTemperature(raw);
                    break;
                case 194:
                    temperature = ReadTemperature(raw);
                    break;
            }
        }

        if (!reallocated.HasValue && !pending.HasValue &&
            !uncorrectable.HasValue && !crc.HasValue &&
            !powerCycles.HasValue && !temperature.HasValue)
            return null;

        return new AtaSmartData(reallocated, pending, uncorrectable, crc, powerCycles, temperature);
    }

    private static int? ReadTemperature(ulong raw)
    {
        int value = (int)(raw & 0xFF);
        return value is >= 1 and <= 150 ? value : null;
    }

    private static ulong ReadRaw48(ReadOnlySpan<byte> bytes)
    {
        ulong value = 0;
        for (int i = 0; i < 6; i++)
            value |= (ulong)bytes[i] << (8 * i);
        return value;
    }

    private static void WriteUInt32(byte[] buffer, int offset, uint value) =>
        BitConverter.GetBytes(value).CopyTo(buffer, offset);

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