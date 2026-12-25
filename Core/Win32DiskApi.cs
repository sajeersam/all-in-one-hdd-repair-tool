using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace HDDRepairTool.Core;

/// <summary>
/// Direct Win32 kernel32.dll hardware I/O layer:
/// - PhysicalDrive enumeration via IOCTL_STORAGE_QUERY_PROPERTY &amp; IOCTL_DISK_GET_DRIVE_GEOMETRY_EX
/// - OS / Boot drive protection via IOCTL_VOLUME_GET_VOLUME_DISK_EXTENTS
/// - ATA Pass-Through (IOCTL_ATA_PASS_THROUGH) + USB-SATA SAT-16 (IOCTL_SCSI_PASS_THROUGH_DIRECT) fallback
/// - Legacy SMART_RCV_DRIVE_DATA fallback
/// - Raw LBA sector Read/Write with high-precision latency measurement
/// </summary>
public static class Win32DiskApi
{
    private const uint GENERIC_READ = 0x80000000;
    private const uint GENERIC_WRITE = 0x40000000;
    private const uint FILE_SHARE_READ = 0x00000001;
    private const uint FILE_SHARE_WRITE = 0x00000002;
    private const uint OPEN_EXISTING = 3;
    private const uint FILE_FLAG_NO_BUFFERING = 0x20000000;
    private const uint FILE_FLAG_WRITE_THROUGH = 0x80000000;

    private const uint IOCTL_STORAGE_QUERY_PROPERTY = 0x002D1400;
    private const uint IOCTL_DISK_GET_DRIVE_GEOMETRY_EX = 0x000700A0;
    private const uint IOCTL_DISK_GET_LENGTH_INFO = 0x0007405C;
    private const uint IOCTL_VOLUME_GET_VOLUME_DISK_EXTENTS = 0x00560000;
    private const uint IOCTL_ATA_PASS_THROUGH = 0x0004D02C;
    private const uint IOCTL_SCSI_PASS_THROUGH_DIRECT = 0x0004D014;
    private const uint SMART_RCV_DRIVE_DATA = 0x0007C088;

    private const ushort ATA_FLAGS_DATA_IN = 0x02;
    private const ushort ATA_FLAGS_DATA_OUT = 0x04;
    private const ushort ATA_FLAGS_DRDY_REQUIRED = 0x01;

    private const byte SCSI_IOCTL_DATA_OUT = 0;
    private const byte SCSI_IOCTL_DATA_IN = 1;
    private const byte SCSI_IOCTL_DATA_UNSPECIFIED = 2;

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle CreateFileW(
        string lpFileName,
        uint dwDesiredAccess,
        uint dwShareMode,
        IntPtr lpSecurityAttributes,
        uint dwCreationDisposition,
        uint dwFlagsAndAttributes,
        IntPtr hTemplateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(
        SafeFileHandle hDevice,
        uint dwIoControlCode,
        IntPtr lpInBuffer,
        int nInBufferSize,
        IntPtr lpOutBuffer,
        int nOutBufferSize,
        out int lpBytesReturned,
        IntPtr lpOverlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetFilePointerEx(
        SafeFileHandle hFile,
        long liDistanceToMove,
        out long lpNewFilePointer,
        uint dwMoveMethod);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool ReadFile(
        SafeFileHandle hFile,
        [Out] byte[] lpBuffer,
        int nNumberOfBytesToRead,
        out int lpNumberOfBytesRead,
        IntPtr lpOverlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool WriteFile(
        SafeFileHandle hFile,
        [In] byte[] lpBuffer,
        int nNumberOfBytesToWrite,
        out int lpNumberOfBytesWritten,
        IntPtr lpOverlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool FlushFileBuffers(SafeFileHandle hFile);

    [StructLayout(LayoutKind.Sequential)]
    private struct STORAGE_PROPERTY_QUERY
    {
        public uint PropertyId;
        public uint QueryType;
        public uint AdditionalParameters;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct STORAGE_DEVICE_DESCRIPTOR
    {
        public uint Version;
        public uint Size;
        public byte DeviceType;
        public byte DeviceTypeModifier;
        [MarshalAs(UnmanagedType.U1)] public bool RemovableMedia;
        [MarshalAs(UnmanagedType.U1)] public bool CommandQueueing;
        public uint VendorIdOffset;
        public uint ProductIdOffset;
        public uint ProductRevisionOffset;
        public uint SerialNumberOffset;
        public uint BusType;
        public uint RawPropertiesLength;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISK_GEOMETRY
    {
        public long Cylinders;
        public uint MediaType;
        public uint TracksPerCylinder;
        public uint SectorsPerTrack;
        public uint BytesPerSector;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISK_GEOMETRY_EX
    {
        public DISK_GEOMETRY Geometry;
        public long DiskSize;
        public byte Data;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ATA_PASS_THROUGH_EX
    {
        public ushort Length;
        public ushort AtaFlags;
        public byte PathId;
        public byte TargetId;
        public byte Lun;
        public byte ReservedAsUchar;
        public uint DataTransferLength;
        public uint TimeOutValue;
        public uint ReservedAsUlong;
        public UIntPtr DataBufferOffset;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)]
        public byte[] PreviousTaskFile;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)]
        public byte[] CurrentTaskFile;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SCSI_PASS_THROUGH_DIRECT
    {
        public ushort Length;
        public byte ScsiStatus;
        public byte PathId;
        public byte TargetId;
        public byte Lun;
        public byte CdbLength;
        public byte SenseInfoLength;
        public byte DataIn;
        public uint DataTransferLength;
        public uint TimeOutValue;
        public IntPtr DataBuffer;
        public uint SenseInfoOffset;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
        public byte[] Cdb;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct IDEREGS
    {
        public byte bFeaturesReg;
        public byte bSectorCountReg;
        public byte bSectorNumberReg;
        public byte bCylLowReg;
        public byte bCylHighReg;
        public byte bDriveHeadReg;
        public byte bCommandReg;
        public byte bReserved;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct SENDCMDINPARAMS
    {
        public uint cBufferSize;
        public IDEREGS irDriveRegs;
        public byte bDriveNumber;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 3)]
        public byte[] bReserved;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 4)]
        public uint[] dwReserved;
        public byte bBuffer;
    }

    public static bool IsRunningOnWindows => RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

    public static bool IsAdministrator()
    {
        if (!IsRunningOnWindows) return false;
        try
        {
            using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
            var principal = new System.Security.Principal.WindowsPrincipal(identity);
            return principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    public static HashSet<int> GetSystemPhysicalDrives()
    {
        var result = new HashSet<int>();
        if (!IsRunningOnWindows) return result;

        string sysDrive = Environment.GetEnvironmentVariable("SystemDrive") ?? "C:";
        AddDriveExtents(sysDrive, result);
        AddDriveExtents("C:", result);
        return result;
    }

    public static Dictionary<int, List<string>> MapDriveLettersToPhysicalDisks()
    {
        var map = new Dictionary<int, List<string>>();
        if (!IsRunningOnWindows) return map;

        for (char c = 'A'; c <= 'Z'; c++)
        {
            string letter = $"{c}:";
            var disks = new HashSet<int>();
            AddDriveExtents(letter, disks);
            foreach (int d in disks)
            {
                if (!map.TryGetValue(d, out var list))
                {
                    list = new List<string>();
                    map[d] = list;
                }
                list.Add(letter);
            }
        }
        return map;
    }

    private static void AddDriveExtents(string driveLetter, HashSet<int> disks)
    {
        string path = $@"\\.\{driveLetter.TrimEnd('\\')}";
        using var handle = CreateFileW(path, 0, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
        if (handle.IsInvalid) return;

        int bufSize = 1024;
        IntPtr outBuf = Marshal.AllocHGlobal(bufSize);
        try
        {
            if (DeviceIoControl(handle, IOCTL_VOLUME_GET_VOLUME_DISK_EXTENTS, IntPtr.Zero, 0, outBuf, bufSize, out int returned, IntPtr.Zero) && returned >= 12)
            {
                int count = Marshal.ReadInt32(outBuf, 0);
                for (int i = 0; i < count && i < 16; i++)
                {
                    int diskNumber = Marshal.ReadInt32(outBuf, 8 + i * 24);
                    disks.Add(diskNumber);
                }
            }
        }
        finally
        {
            Marshal.FreeHGlobal(outBuf);
        }
    }

    public static List<DriveInfoModel> EnumeratePhysicalDrives()
    {
        var drives = new List<DriveInfoModel>();
        if (!IsRunningOnWindows) return drives;

        var sysDisks = GetSystemPhysicalDrives();
        var letterMap = MapDriveLettersToPhysicalDisks();

        for (int i = 0; i < 16; i++)
        {
            string devPath = $@"\\.\PhysicalDrive{i}";
            using var handle = CreateFileW(devPath, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
            SafeFileHandle activeHandle = handle;
            if (activeHandle.IsInvalid)
            {
                // Fallback to read-only / metadata query
                activeHandle = CreateFileW(devPath, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
                if (activeHandle.IsInvalid)
                {
                    activeHandle = CreateFileW(devPath, 0, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
                    if (activeHandle.IsInvalid) continue;
                }
            }

            using (activeHandle)
            {
                var model = new DriveInfoModel
                {
                    DriveIndex = i,
                    DevicePath = devPath,
                    IsSystemDrive = sysDisks.Contains(i),
                    DriveLetters = letterMap.TryGetValue(i, out var ls) ? string.Join(", ", ls) : ""
                };

                QueryStorageDescriptor(activeHandle, model);
                QueryDiskGeometry(activeHandle, model);

                // Attempt ATA IDENTIFY DEVICE (0xEC) for full low-level details
                if (TryIdentifyDevice(activeHandle, model, out _))
                {
                    model.AtaPassThroughSupported = true;
                }

                DetectVendorAndBrand(model);
                drives.Add(model);
            }
        }

        return drives;
    }

    private static void QueryStorageDescriptor(SafeFileHandle handle, DriveInfoModel model)
    {
        var query = new STORAGE_PROPERTY_QUERY { PropertyId = 0, QueryType = 0 };
        int inSize = Marshal.SizeOf<STORAGE_PROPERTY_QUERY>();
        int outSize = 4096;
        IntPtr inPtr = Marshal.AllocHGlobal(inSize);
        IntPtr outPtr = Marshal.AllocHGlobal(outSize);
        try
        {
            Marshal.StructureToPtr(query, inPtr, false);
            if (DeviceIoControl(handle, IOCTL_STORAGE_QUERY_PROPERTY, inPtr, inSize, outPtr, outSize, out int returned, IntPtr.Zero) &&
                returned >= Marshal.SizeOf<STORAGE_DEVICE_DESCRIPTOR>())
            {
                var desc = Marshal.PtrToStructure<STORAGE_DEVICE_DESCRIPTOR>(outPtr);
                string vendor = ReadAsciiZ(outPtr, desc.VendorIdOffset, returned);
                string product = ReadAsciiZ(outPtr, desc.ProductIdOffset, returned);
                string rev = ReadAsciiZ(outPtr, desc.ProductRevisionOffset, returned);
                string serial = ReadAsciiZ(outPtr, desc.SerialNumberOffset, returned);

                if (!string.IsNullOrWhiteSpace(vendor)) model.Vendor = vendor.Trim();
                if (!string.IsNullOrWhiteSpace(product)) model.Model = product.Trim();
                if (!string.IsNullOrWhiteSpace(rev)) model.Firmware = rev.Trim();
                if (!string.IsNullOrWhiteSpace(serial)) model.Serial = CleanSerial(serial);

                model.InterfaceType = desc.BusType switch
                {
                    1 => "SCSI",
                    2 => "ATAPI",
                    3 => "ATA / IDE",
                    7 => "USB",
                    8 => "RAID",
                    10 => "SAS",
                    11 => "SATA",
                    17 => "NVMe",
                    _ => $"Bus-{desc.BusType}"
                };
            }
        }
        finally
        {
            Marshal.FreeHGlobal(inPtr);
            Marshal.FreeHGlobal(outPtr);
        }
    }

    private static void QueryDiskGeometry(SafeFileHandle handle, DriveInfoModel model)
    {
        int outSize = 256;
        IntPtr outPtr = Marshal.AllocHGlobal(outSize);
        try
        {
            if (DeviceIoControl(handle, IOCTL_DISK_GET_DRIVE_GEOMETRY_EX, IntPtr.Zero, 0, outPtr, outSize, out int returned, IntPtr.Zero) &&
                returned >= Marshal.SizeOf<DISK_GEOMETRY_EX>())
            {
                var geo = Marshal.PtrToStructure<DISK_GEOMETRY_EX>(outPtr);
                model.CapacityBytes = geo.DiskSize;
                model.BytesPerSector = geo.Geometry.BytesPerSector > 0 ? (int)geo.Geometry.BytesPerSector : 512;
                model.PhysicalSectorSize = model.BytesPerSector;
                model.Cylinders = geo.Geometry.Cylinders;
                model.Heads = geo.Geometry.TracksPerCylinder > 0 ? (int)geo.Geometry.TracksPerCylinder : 16;
                model.SectorsPerTrack = geo.Geometry.SectorsPerTrack > 0 ? (int)geo.Geometry.SectorsPerTrack : 63;
                model.TotalSectors = model.BytesPerSector > 0 ? model.CapacityBytes / model.BytesPerSector : 0;
                model.CurrentMaxLba = model.TotalSectors;
                model.NativeMaxLba = model.TotalSectors;
            }
            else if (DeviceIoControl(handle, IOCTL_DISK_GET_LENGTH_INFO, IntPtr.Zero, 0, outPtr, 8, out int lenRet, IntPtr.Zero) && lenRet >= 8)
            {
                model.CapacityBytes = Marshal.ReadInt64(outPtr, 0);
                model.BytesPerSector = 512;
                model.TotalSectors = model.CapacityBytes / 512;
                model.CurrentMaxLba = model.TotalSectors;
                model.NativeMaxLba = model.TotalSectors;
            }
        }
        finally
        {
            Marshal.FreeHGlobal(outPtr);
        }
    }

    public static bool IdentifyDrive(DriveInfoModel drive, out AtaRegisters regs, out string logMessage)
    {
        regs = AtaRegisters.ReadyIdle(drive.SmartEnabled, drive.SecurityLocked);
        if (drive.IsDemoDrive || !IsRunningOnWindows)
        {
            logMessage = $"IDENTIFY DEVICE (0xEC) [DEMO]: Model={drive.Model}, FW={drive.Firmware}, SN={drive.Serial}, LBA={drive.TotalSectors:N0}";
            return true;
        }

        using var handle = CreateFileW(drive.DevicePath, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            int err = Marshal.GetLastWin32Error();
            regs = AtaRegisters.CommandError(0x04);
            logMessage = $"Unable to open {drive.DevicePath} for ATA IDENTIFY (Win32 Error {err}). Run as Administrator.";
            return false;
        }

        if (TryIdentifyDevice(handle, drive, out regs))
        {
            DetectVendorAndBrand(drive);
            logMessage = $"ATA IDENTIFY (0xEC) OK: Model={drive.Model}, FW={drive.Firmware}, SN={drive.Serial}, LBA={drive.TotalSectors:N0}, SMART={(drive.SmartEnabled ? "Enabled" : "Disabled")}";
            return true;
        }

        logMessage = $"ATA IDENTIFY pass-through not supported by controller ({drive.InterfaceType}); using Windows Storage Descriptor.";
        return false;
    }

    private static bool TryIdentifyDevice(SafeFileHandle handle, DriveInfoModel model, out AtaRegisters regs)
    {
        regs = AtaRegisters.ReadyIdle();
        byte[] data = new byte[512];
        // Try Direct ATA Pass-Through first, then SAT-16 (USB-SATA bridge)
        bool ok = SendAtaCommand(handle, feature: 0, count: 1, lbaLow: 0, lbaMid: 0, lbaHigh: 0, device: 0xA0, command: 0xEC, dataIn: true, data, out regs)
               || SendSat16Command(handle, feature: 0, count: 1, lbaLow: 0, lbaMid: 0, lbaHigh: 0, device: 0xA0, command: 0xEC, dataIn: true, data, out regs);

        if (!ok) return false;

        string ataModel = ReadAtaWordString(data, 27, 20);
        string ataSerial = ReadAtaWordString(data, 10, 10);
        string ataFw = ReadAtaWordString(data, 23, 4);

        if (!string.IsNullOrWhiteSpace(ataModel)) model.Model = ataModel;
        if (!string.IsNullOrWhiteSpace(ataSerial)) model.Serial = ataSerial;
        if (!string.IsNullOrWhiteSpace(ataFw)) model.Firmware = ataFw;

        ushort word82 = BitConverter.ToUInt16(data, 82 * 2);
        ushort word85 = BitConverter.ToUInt16(data, 85 * 2);
        ushort word128 = BitConverter.ToUInt16(data, 128 * 2);
        ushort word76 = BitConverter.ToUInt16(data, 76 * 2);
        ushort word106 = BitConverter.ToUInt16(data, 106 * 2);

        model.SmartSupported = (word82 & 0x0001) != 0;
        model.SmartEnabled = (word85 & 0x0001) != 0;
        model.SecuritySupported = (word128 & 0x0001) != 0;
        model.SecurityLocked = (word128 & 0x0004) != 0;
        model.SecurityFrozen = (word128 & 0x0008) != 0;

        ulong lba48 = BitConverter.ToUInt64(data, 100 * 2);
        if (lba48 > 0)
        {
            model.TotalSectors = (long)lba48;
            model.CurrentMaxLba = (long)lba48;
            model.NativeMaxLba = (long)lba48;
            model.CapacityBytes = model.TotalSectors * model.BytesPerSector;
        }

        if ((word106 & 0xC000) == 0x4000 && (word106 & 0x2000) != 0)
        {
            int shift = word106 & 0x0F;
            model.PhysicalSectorSize = model.BytesPerSector << Math.Clamp(shift, 0, 4);
        }

        if ((word76 & 0x0008) != 0) model.TransferMode = "SATA/600 (6.0 Gb/s)";
        else if ((word76 & 0x0004) != 0) model.TransferMode = "SATA/300 (3.0 Gb/s)";
        else if ((word76 & 0x0002) != 0) model.TransferMode = "SATA/150 (1.5 Gb/s)";

        regs.SmartActive = model.SmartEnabled;
        regs.PasswordLocked = model.SecurityLocked;
        return true;
    }

    public static List<SmartAttribute> ReadSmartAttributes(DriveInfoModel drive, out AtaRegisters regs, out string statusMsg)
    {
        regs = AtaRegisters.ReadyIdle(drive.SmartEnabled, drive.SecurityLocked);
        if (drive.IsDemoDrive || !IsRunningOnWindows)
        {
            var demoAttrs = DemoLabProvider.GetDemoSmartAttributes(drive);
            statusMsg = $"Loaded {demoAttrs.Count} S.M.A.R.T. attributes (Lab Demo Mode).";
            return demoAttrs;
        }

        using var handle = CreateFileW(drive.DevicePath, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            int err = Marshal.GetLastWin32Error();
            regs = AtaRegisters.CommandError(0x04);
            statusMsg = $"Cannot open {drive.DevicePath} for S.M.A.R.T. (Win32 Error {err}). Administrator privileges required.";
            return new List<SmartAttribute>();
        }

        byte[] smartData = new byte[512];
        byte[] smartThresh = new byte[512];

        bool okData = SendAtaCommand(handle, 0xD0, 1, 0, 0x4F, 0xC2, 0xA0, 0xB0, true, smartData, out regs)
                   || SendSat16Command(handle, 0xD0, 1, 0, 0x4F, 0xC2, 0xA0, 0xB0, true, smartData, out regs)
                   || TryLegacySmartRcv(handle, (byte)drive.DriveIndex, 0xD0, smartData);

        if (!okData)
        {
            regs = AtaRegisters.CommandError(0x04);
            statusMsg = $"S.M.A.R.T. read failed or unsupported on {drive.Model} ({drive.InterfaceType}).";
            return new List<SmartAttribute>();
        }

        bool okThresh = SendAtaCommand(handle, 0xD1, 1, 0, 0x4F, 0xC2, 0xA0, 0xB0, true, smartThresh, out _)
                     || SendSat16Command(handle, 0xD1, 1, 0, 0x4F, 0xC2, 0xA0, 0xB0, true, smartThresh, out _)
                     || TryLegacySmartRcv(handle, (byte)drive.DriveIndex, 0xD1, smartThresh);

        var thresholds = new Dictionary<byte, byte>();
        if (okThresh)
        {
            for (int i = 0; i < 30; i++)
            {
                int off = 2 + i * 12;
                byte id = smartThresh[off];
                if (id != 0) thresholds[id] = smartThresh[off + 1];
            }
        }

        var list = ParseSmartAttributes(smartData, thresholds, drive);
        regs.SmartActive = true;
        statusMsg = $"S.M.A.R.T. Read OK: {list.Count} attributes parsed from {drive.Model}.";
        return list;
    }

    public static bool ExecuteSmartSelfTest(DriveInfoModel drive, byte testSubCommand, out AtaRegisters regs, out string message)
    {
        string testName = testSubCommand switch
        {
            0x01 => "Short Self-Test",
            0x02 => "Extended Self-Test",
            0x03 => "Conveyance Self-Test",
            0x7F => "Abort Off-line Self-Test",
            _ => $"Off-line Subcommand 0x{testSubCommand:X2}"
        };

        if (drive.IsDemoDrive || !IsRunningOnWindows)
        {
            regs = AtaRegisters.ReadyIdle(true, false);
            message = $"[DEMO] Sent SMART EXECUTE OFF-LINE IMMEDIATE ({testName}) to {drive.Model}.";
            return true;
        }

        using var handle = CreateFileW(drive.DevicePath, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            regs = AtaRegisters.CommandError(0x04);
            message = $"Failed to open {drive.DevicePath} for SMART Self-Test (Win32 Error {Marshal.GetLastWin32Error()}).";
            return false;
        }

        byte[] empty = Array.Empty<byte>();
        bool ok = SendAtaCommand(handle, 0xD4, 0, testSubCommand, 0x4F, 0xC2, 0xA0, 0xB0, false, empty, out regs)
               || SendSat16Command(handle, 0xD4, 0, testSubCommand, 0x4F, 0xC2, 0xA0, 0xB0, false, empty, out regs);

        message = ok
            ? $"SMART {testName} started on {drive.Model}. Monitor progress via S.M.A.R.T. refresh."
            : $"Controller rejected SMART {testName} (command not supported over {drive.InterfaceType}).";
        return ok;
    }

    public static bool SendStandbyImmediate(DriveInfoModel drive, out AtaRegisters regs, out string message)
    {
        if (drive.IsDemoDrive || !IsRunningOnWindows)
        {
            regs = AtaRegisters.ReadyIdle(true, false);
            message = $"[DEMO] Sent ATA STANDBY IMMEDIATE (0xE0) — spindle motor parked on {drive.Model}.";
            return true;
        }

        if (drive.IsSystemDrive)
        {
            regs = AtaRegisters.CommandError(0x04);
            message = "Blocked: Cannot send STANDBY IMMEDIATE (motor stop) to the active Windows OS boot drive.";
            return false;
        }

        using var handle = CreateFileW(drive.DevicePath, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            regs = AtaRegisters.CommandError(0x04);
            message = $"Failed to open {drive.DevicePath} (Win32 Error {Marshal.GetLastWin32Error()}).";
            return false;
        }

        bool ok = SendAtaCommand(handle, 0, 0, 0, 0, 0, 0xA0, 0xE0, false, Array.Empty<byte>(), out regs)
               || SendSat16Command(handle, 0, 0, 0, 0, 0, 0xA0, 0xE0, false, Array.Empty<byte>(), out regs);

        message = ok
            ? $"ATA STANDBY IMMEDIATE (0xE0) executed on {drive.Model}."
            : $"STANDBY IMMEDIATE (0xE0) not accepted by controller ({drive.InterfaceType}).";
        return ok;
    }

    public static byte[]? ReadRawSectors(DriveInfoModel drive, long startLba, int sectorCount, out double elapsedMs, out int win32Error)
    {
        var sw = Stopwatch.StartNew();
        win32Error = 0;

        if (drive.IsDemoDrive || !IsRunningOnWindows)
        {
            var demo = DemoLabProvider.ReadDemoSectors(drive, startLba, sectorCount, out double simMs, out int simErr);
            sw.Stop();
            elapsedMs = simMs;
            win32Error = simErr;
            return demo;
        }

        int bytesPerSec = drive.BytesPerSector > 0 ? drive.BytesPerSector : 512;
        int byteCount = sectorCount * bytesPerSec;
        byte[] buffer = new byte[byteCount];

        using var handle = CreateFileW(drive.DevicePath, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, FILE_FLAG_NO_BUFFERING, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            sw.Stop();
            elapsedMs = sw.Elapsed.TotalMilliseconds;
            win32Error = Marshal.GetLastWin32Error();
            return null;
        }

        long offset = startLba * bytesPerSec;
        if (!SetFilePointerEx(handle, offset, out _, 0))
        {
            sw.Stop();
            elapsedMs = sw.Elapsed.TotalMilliseconds;
            win32Error = Marshal.GetLastWin32Error();
            return null;
        }

        if (!ReadFile(handle, buffer, byteCount, out int read, IntPtr.Zero) || read <= 0)
        {
            sw.Stop();
            elapsedMs = sw.Elapsed.TotalMilliseconds;
            win32Error = Marshal.GetLastWin32Error();
            return null;
        }

        sw.Stop();
        elapsedMs = sw.Elapsed.TotalMilliseconds;
        return buffer;
    }

    public static SafeFileHandle? OpenRawHandleForBulkRead(DriveInfoModel drive, out int win32Error)
    {
        win32Error = 0;
        if (drive.IsDemoDrive || !IsRunningOnWindows) return null;
        var handle = CreateFileW(drive.DevicePath, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, FILE_FLAG_NO_BUFFERING, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            win32Error = Marshal.GetLastWin32Error();
            handle.Dispose();
            return null;
        }
        return handle;
    }

    public static SafeFileHandle? OpenRawHandleForBulkWrite(DriveInfoModel drive, out int win32Error)
    {
        win32Error = 0;
        if (drive.IsDemoDrive || !IsRunningOnWindows) return null;
        if (drive.IsSystemDrive)
        {
            win32Error = 5; // ERROR_ACCESS_DENIED (safety lock)
            return null;
        }
        var handle = CreateFileW(drive.DevicePath, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, FILE_FLAG_NO_BUFFERING | FILE_FLAG_WRITE_THROUGH, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            win32Error = Marshal.GetLastWin32Error();
            handle.Dispose();
            return null;
        }
        return handle;
    }

    public static bool ReadFromHandle(SafeFileHandle handle, long byteOffset, byte[] buffer, out int bytesRead, out double elapsedMs, out int win32Error)
    {
        var sw = Stopwatch.StartNew();
        win32Error = 0;
        bytesRead = 0;
        if (!SetFilePointerEx(handle, byteOffset, out _, 0))
        {
            sw.Stop();
            elapsedMs = sw.Elapsed.TotalMilliseconds;
            win32Error = Marshal.GetLastWin32Error();
            return false;
        }
        bool ok = ReadFile(handle, buffer, buffer.Length, out bytesRead, IntPtr.Zero);
        sw.Stop();
        elapsedMs = sw.Elapsed.TotalMilliseconds;
        if (!ok) win32Error = Marshal.GetLastWin32Error();
        return ok && bytesRead > 0;
    }

    public static bool WriteToHandle(SafeFileHandle handle, long byteOffset, byte[] buffer, out int bytesWritten, out int win32Error)
    {
        win32Error = 0;
        bytesWritten = 0;
        if (!SetFilePointerEx(handle, byteOffset, out _, 0))
        {
            win32Error = Marshal.GetLastWin32Error();
            return false;
        }
        bool ok = WriteFile(handle, buffer, buffer.Length, out bytesWritten, IntPtr.Zero);
        if (!ok) win32Error = Marshal.GetLastWin32Error();
        return ok && bytesWritten == buffer.Length;
    }

    public static void FlushHandle(SafeFileHandle handle)
    {
        if (!handle.IsInvalid) FlushFileBuffers(handle);
    }

    private static bool SendAtaCommand(
        SafeFileHandle handle, byte feature, byte count, byte lbaLow, byte lbaMid, byte lbaHigh,
        byte device, byte command, bool dataIn, byte[] buffer, out AtaRegisters regs)
    {
        regs = AtaRegisters.ReadyIdle();
        int headerSize = Marshal.SizeOf<ATA_PASS_THROUGH_EX>();
        int dataLen = buffer.Length;
        int totalSize = headerSize + dataLen;
        IntPtr ptr = Marshal.AllocHGlobal(totalSize);
        try
        {
            // Zero memory
            for (int i = 0; i < totalSize; i++) Marshal.WriteByte(ptr, i, 0);

            var apt = new ATA_PASS_THROUGH_EX
            {
                Length = (ushort)headerSize,
                AtaFlags = (ushort)(ATA_FLAGS_DRDY_REQUIRED | (dataLen > 0 ? (dataIn ? ATA_FLAGS_DATA_IN : ATA_FLAGS_DATA_OUT) : 0)),
                DataTransferLength = (uint)dataLen,
                TimeOutValue = 10,
                DataBufferOffset = (UIntPtr)headerSize,
                PreviousTaskFile = new byte[8],
                CurrentTaskFile = new byte[] { feature, count, lbaLow, lbaMid, lbaHigh, device, command, 0 }
            };

            Marshal.StructureToPtr(apt, ptr, false);
            if (!dataIn && dataLen > 0)
            {
                Marshal.Copy(buffer, 0, IntPtr.Add(ptr, headerSize), dataLen);
            }

            bool ok = DeviceIoControl(handle, IOCTL_ATA_PASS_THROUGH, ptr, totalSize, ptr, totalSize, out int returned, IntPtr.Zero);
            if (!ok) return false;

            var res = Marshal.PtrToStructure<ATA_PASS_THROUGH_EX>(ptr);
            regs.Error = res.CurrentTaskFile[0];
            regs.Status = res.CurrentTaskFile[6];

            if (dataIn && dataLen > 0 && returned >= headerSize + dataLen)
            {
                Marshal.Copy(IntPtr.Add(ptr, headerSize), buffer, 0, dataLen);
            }

            return !regs.ERR;
        }
        finally
        {
            Marshal.FreeHGlobal(ptr);
        }
    }

    private static bool SendSat16Command(
        SafeFileHandle handle, byte feature, byte count, byte lbaLow, byte lbaMid, byte lbaHigh,
        byte device, byte command, bool dataIn, byte[] buffer, out AtaRegisters regs)
    {
        regs = AtaRegisters.ReadyIdle();
        int sptSize = Marshal.SizeOf<SCSI_PASS_THROUGH_DIRECT>();
        int senseSize = 32;
        int totalSize = sptSize + senseSize;
        IntPtr sptPtr = Marshal.AllocHGlobal(totalSize);
        IntPtr dataPtr = buffer.Length > 0 ? Marshal.AllocHGlobal(buffer.Length) : IntPtr.Zero;
        try
        {
            for (int i = 0; i < totalSize; i++) Marshal.WriteByte(sptPtr, i, 0);
            if (buffer.Length > 0 && !dataIn) Marshal.Copy(buffer, 0, dataPtr, buffer.Length);

            // SAT-16 ATA PASS-THROUGH (16) CDB (opcode 0x85)
            byte[] cdb = new byte[16];
            cdb[0] = 0x85;
            cdb[1] = buffer.Length == 0 ? (byte)(3 << 1) : (dataIn ? (byte)(4 << 1) : (byte)(5 << 1)); // Non-data / PIO Data-In / Out
            cdb[2] = buffer.Length == 0 ? (byte)0x20 : (dataIn ? (byte)0x0E : (byte)0x06); // t_dir, byt_blok, t_length=sector count
            cdb[4] = feature;
            cdb[6] = count;
            cdb[8] = lbaLow;
            cdb[10] = lbaMid;
            cdb[12] = lbaHigh;
            cdb[13] = device;
            cdb[14] = command;

            var spt = new SCSI_PASS_THROUGH_DIRECT
            {
                Length = (ushort)sptSize,
                CdbLength = 16,
                SenseInfoLength = (byte)senseSize,
                DataIn = buffer.Length == 0 ? SCSI_IOCTL_DATA_UNSPECIFIED : (dataIn ? SCSI_IOCTL_DATA_IN : SCSI_IOCTL_DATA_OUT),
                DataTransferLength = (uint)buffer.Length,
                TimeOutValue = 10,
                DataBuffer = dataPtr,
                SenseInfoOffset = (uint)sptSize,
                Cdb = cdb
            };

            Marshal.StructureToPtr(spt, sptPtr, false);
            bool ok = DeviceIoControl(handle, IOCTL_SCSI_PASS_THROUGH_DIRECT, sptPtr, totalSize, sptPtr, totalSize, out _, IntPtr.Zero);
            if (!ok) return false;

            if (dataIn && buffer.Length > 0)
            {
                Marshal.Copy(dataPtr, buffer, 0, buffer.Length);
            }
            regs.Status = 0x50; // DRDY | DSC
            regs.Error = 0x00;
            return true;
        }
        finally
        {
            Marshal.FreeHGlobal(sptPtr);
            if (dataPtr != IntPtr.Zero) Marshal.FreeHGlobal(dataPtr);
        }
    }

    private static bool TryLegacySmartRcv(SafeFileHandle handle, byte driveNumber, byte feature, byte[] out512)
    {
        int inSize = Marshal.SizeOf<SENDCMDINPARAMS>();
        int outSize = 16 + 512;
        IntPtr inPtr = Marshal.AllocHGlobal(inSize);
        IntPtr outPtr = Marshal.AllocHGlobal(outSize);
        try
        {
            var inp = new SENDCMDINPARAMS
            {
                cBufferSize = 512,
                bDriveNumber = driveNumber,
                bReserved = new byte[3],
                dwReserved = new uint[4],
                irDriveRegs = new IDEREGS
                {
                    bFeaturesReg = feature,
                    bSectorCountReg = 1,
                    bSectorNumberReg = 1,
                    bCylLowReg = 0x4F,
                    bCylHighReg = 0xC2,
                    bDriveHeadReg = 0xA0,
                    bCommandReg = 0xB0
                }
            };
            Marshal.StructureToPtr(inp, inPtr, false);
            if (!DeviceIoControl(handle, SMART_RCV_DRIVE_DATA, inPtr, inSize, outPtr, outSize, out int ret, IntPtr.Zero) || ret < 16 + 512)
                return false;

            Marshal.Copy(IntPtr.Add(outPtr, 16), out512, 0, 512);
            return true;
        }
        finally
        {
            Marshal.FreeHGlobal(inPtr);
            Marshal.FreeHGlobal(outPtr);
        }
    }

    private static List<SmartAttribute> ParseSmartAttributes(byte[] data, Dictionary<byte, byte> thresholds, DriveInfoModel drive)
    {
        var list = new List<SmartAttribute>();
        bool anyCritical = false;
        bool anyWarning = false;

        for (int i = 0; i < 30; i++)
        {
            int off = 2 + i * 12;
            byte id = data[off];
            if (id == 0) continue;

            ushort flags = BitConverter.ToUInt16(data, off + 1);
            byte current = data[off + 3];
            byte worst = data[off + 4];

            ulong raw = 0;
            for (int b = 0; b < 6; b++)
                raw |= ((ulong)data[off + 5 + b]) << (b * 8);

            thresholds.TryGetValue(id, out byte thresh);

            string status = "OK";
            if (thresh > 0 && current <= thresh)
            {
                status = "CRITICAL";
                anyCritical = true;
            }
            else if ((id == 0x05 || id == 0xC4 || id == 0xC5 || id == 0xC6) && raw > 0)
            {
                status = raw > 50 ? "CRITICAL" : "WARNING";
                if (raw > 50) anyCritical = true; else anyWarning = true;
            }

            if (id == 0xC2 || id == 0xBE) drive.TemperatureC = (int)(raw & 0xFF);
            if (id == 0x09) drive.PowerOnHours = (long)(raw & 0xFFFFFF);

            list.Add(new SmartAttribute
            {
                Id = id,
                Name = SmartCatalog.GetName(id),
                Flags = flags,
                Current = current,
                Worst = worst,
                Threshold = thresh,
                RawValue = raw,
                Status = status
            });
        }

        drive.HealthSummary = anyCritical ? "CRITICAL (Backup Immediately)"
                            : anyWarning ? "CAUTION (Bad/Pending Sectors)"
                            : "GOOD (Healthy)";
        return list;
    }

    private static void DetectVendorAndBrand(DriveInfoModel model)
    {
        string combined = $"{model.Vendor} {model.Model}".ToUpperInvariant();
        if (combined.Contains("WDC") || combined.Contains("WESTERN") || model.Model.StartsWith("WD", StringComparison.OrdinalIgnoreCase))
        {
            model.Vendor = "Western Digital";
            model.Brand = BrandProfile.WesternDigital;
            model.CodeName = model.Model.Contains("EALX") ? "TAHOE2D (Marvell)" : "WD ROYL / Marvell";
        }
        else if (combined.Contains("SEAGATE") || model.Model.StartsWith("ST", StringComparison.OrdinalIgnoreCase))
        {
            model.Vendor = "Seagate";
            model.Brand = BrandProfile.Seagate;
            model.CodeName = "Seagate F3 Architecture";
        }
        else if (combined.Contains("TOSHIBA") || model.Model.StartsWith("DT01") || model.Model.StartsWith("MQ0") || model.Model.StartsWith("HDW"))
        {
            model.Vendor = "Toshiba";
            model.Brand = BrandProfile.Toshiba;
            model.CodeName = "Toshiba G-Series";
        }
        else if (combined.Contains("HGST") || combined.Contains("HITACHI") || model.Model.StartsWith("HTS") || model.Model.StartsWith("HDS") || model.Model.StartsWith("HUS"))
        {
            model.Vendor = "Hitachi / HGST";
            model.Brand = BrandProfile.HitachiHGST;
            model.CodeName = "HGST ARM / Ultrastar";
        }
        else
        {
            model.Brand = BrandProfile.Generic;
            model.CodeName = model.InterfaceType;
        }
    }

    private static string ReadAtaWordString(byte[] data, int wordOffset, int wordCount)
    {
        var sb = new StringBuilder(wordCount * 2);
        for (int i = 0; i < wordCount; i++)
        {
            int idx = (wordOffset + i) * 2;
            byte hi = data[idx + 1];
            byte lo = data[idx];
            if (hi >= 32 && hi <= 126) sb.Append((char)hi);
            if (lo >= 32 && lo <= 126) sb.Append((char)lo);
        }
        return sb.ToString().Trim();
    }

    private static string ReadAsciiZ(IntPtr basePtr, uint offset, int maxLen)
    {
        if (offset == 0 || offset >= maxLen) return "";
        var sb = new StringBuilder();
        for (int i = (int)offset; i < maxLen; i++)
        {
            byte b = Marshal.ReadByte(basePtr, i);
            if (b == 0) break;
            if (b >= 32 && b <= 126) sb.Append((char)b);
        }
        return sb.ToString().Trim();
    }

    private static string CleanSerial(string raw)
    {
        string trimmed = raw.Trim();
        // Some Windows storage descriptors return hex-encoded ASCII serials
        if (trimmed.Length >= 16 && trimmed.Length % 2 == 0 && trimmed.All(c => Uri.IsHexDigit(c)))
        {
            try
            {
                var bytes = new byte[trimmed.Length / 2];
                for (int i = 0; i < bytes.Length; i++)
                    bytes[i] = Convert.ToByte(trimmed.Substring(i * 2, 2), 16);
                string decoded = Encoding.ASCII.GetString(bytes).Trim();
                if (decoded.All(c => c >= 32 && c <= 126))
                    return decoded;
            }
            catch { }
        }
        return trimmed;
    }
}
