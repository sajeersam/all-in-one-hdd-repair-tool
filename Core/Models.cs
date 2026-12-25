namespace HDDRepairTool.Core;

public enum BrandProfile
{
    Auto,
    WesternDigital,
    Seagate,
    Toshiba,
    HitachiHGST,
    Generic
}

public class DriveInfoModel
{
    public int DriveIndex { get; set; }
    public string DevicePath { get; set; } = string.Empty;
    public string Vendor { get; set; } = "Unknown";
    public BrandProfile Brand { get; set; } = BrandProfile.Generic;
    public string CodeName { get; set; } = "STANDARD";
    public string Model { get; set; } = "Unknown Drive";
    public string Firmware { get; set; } = "N/A";
    public string Serial { get; set; } = "N/A";
    public string InterfaceType { get; set; } = "SATA";
    public long CapacityBytes { get; set; }
    public long TotalSectors { get; set; }
    public int BytesPerSector { get; set; } = 512;
    public int PhysicalSectorSize { get; set; } = 512;
    public long Cylinders { get; set; }
    public int Heads { get; set; } = 16;
    public int SectorsPerTrack { get; set; } = 63;
    public bool IsSystemDrive { get; set; }
    public bool IsDemoDrive { get; set; }
    public bool AtaPassThroughSupported { get; set; }
    public bool SmartSupported { get; set; }
    public bool SmartEnabled { get; set; }
    public bool SecuritySupported { get; set; }
    public bool SecurityLocked { get; set; }
    public bool SecurityFrozen { get; set; }
    public long NativeMaxLba { get; set; }
    public long CurrentMaxLba { get; set; }
    public string TransferMode { get; set; } = "SATA/600 (UDMA6)";
    public int? TemperatureC { get; set; }
    public long? PowerOnHours { get; set; }
    public string HealthSummary { get; set; } = "Unknown";
    public string DriveLetters { get; set; } = "";

    public string CapacityFormatted
    {
        get
        {
            if (CapacityBytes <= 0) return "0 B";
            string[] units = { "B", "KB", "MB", "GB", "TB" };
            double val = CapacityBytes;
            int idx = 0;
            while (val >= 1000 && idx < units.Length - 1)
            {
                val /= 1000.0;
                idx++;
            }
            return $"{val:0.##} {units[idx]}";
        }
    }

    public string DisplayName
    {
        get
        {
            string tag = IsDemoDrive ? "[DEMO] " : (IsSystemDrive ? "[OS-LOCKED] " : "");
            string letters = string.IsNullOrWhiteSpace(DriveLetters) ? "" : $" ({DriveLetters})";
            return $"{tag}Disk {DriveIndex}: {Model} [{CapacityFormatted}] ({InterfaceType}){letters}";
        }
    }

    public override string ToString() => DisplayName;
}

public class AtaRegisters
{
    public byte Status { get; set; } = 0x50; // DRDY | DSC
    public byte Error { get; set; } = 0x00;
    public bool BufferReady { get; set; } = true;
    public bool PasswordLocked { get; set; } = false;
    public bool SmartActive { get; set; } = true;

    // Status Register bits (0x1F7)
    public bool BSY => (Status & 0x80) != 0;
    public bool DRDY => (Status & 0x40) != 0;
    public bool DF_SE => (Status & 0x20) != 0;
    public bool DSC => (Status & 0x10) != 0;
    public bool DRQ => (Status & 0x08) != 0;
    public bool ERR => (Status & 0x01) != 0;

    // Error Register bits (0x1F1)
    public bool BBK => (Error & 0x80) != 0;
    public bool UNC => (Error & 0x40) != 0;
    public bool IDNF => (Error & 0x10) != 0;
    public bool ABRT => (Error & 0x04) != 0;
    public bool TONF => (Error & 0x02) != 0;
    public bool ANMF => (Error & 0x01) != 0;

    public static AtaRegisters ReadyIdle(bool smart = true, bool pwd = false) => new()
    {
        Status = 0x50, // DRDY + DSC
        Error = 0x00,
        BufferReady = true,
        SmartActive = smart,
        PasswordLocked = pwd
    };

    public static AtaRegisters Busy() => new()
    {
        Status = 0x80,
        Error = 0x00,
        BufferReady = false
    };

    public static AtaRegisters CommandError(byte errByte = 0x04) => new()
    {
        Status = 0x51, // DRDY + DSC + ERR
        Error = errByte,
        BufferReady = true
    };
}

public class SmartAttribute
{
    public byte Id { get; set; }
    public string IdHex => $"0x{Id:X2}";
    public string Name { get; set; } = "Vendor Specific";
    public ushort Flags { get; set; }
    public byte Current { get; set; }
    public byte Worst { get; set; }
    public byte Threshold { get; set; }
    public ulong RawValue { get; set; }
    public string RawHex => $"{RawValue:X12}";
    public string Status { get; set; } = "OK";
}

public class BadSectorEntry
{
    public long Lba { get; set; }
    public int BlockSectors { get; set; }
    public double LatencyMs { get; set; }
    public string Severity { get; set; } = "Slow";
    public string Details { get; set; } = "";
    public string Timestamp { get; set; } = DateTime.Now.ToString("HH:mm:ss");
}

public class PartitionEntryInfo
{
    public int Index { get; set; }
    public string Scheme { get; set; } = "MBR";
    public string TypeName { get; set; } = "";
    public bool Bootable { get; set; }
    public long StartLba { get; set; }
    public long SectorCount { get; set; }
    public string SizeFormatted { get; set; } = "";
}

public class CarvedFileEntry
{
    public int Id { get; set; }
    public string FileType { get; set; } = "";
    public string Extension { get; set; } = "";
    public long OffsetBytes { get; set; }
    public long StartLba { get; set; }
    public long EstimatedSize { get; set; }
    public string HeaderPreview { get; set; } = "";
    public bool Selected { get; set; } = true;
}

public class SaModuleEntry
{
    public string ModuleId { get; set; } = "";
    public string Name { get; set; } = "";
    public long Offset { get; set; }
    public int SizeBytes { get; set; }
    public string ChecksumStatus { get; set; } = "OK";
    public string Criticality { get; set; } = "Normal";
    public string Description { get; set; } = "";
}

public class RomAnalysisResult
{
    public string FilePath { get; set; } = "";
    public long FileSize { get; set; }
    public string DetectedBrand { get; set; } = "Unknown";
    public string Sha256 { get; set; } = "";
    public string Crc32 { get; set; } = "";
    public string Checksum16 { get; set; } = "";
    public string Checksum32 { get; set; } = "";
    public string FirmwareHint { get; set; } = "Not detected";
    public string BuildDateHint { get; set; } = "Not detected";
    public List<string> Markers { get; set; } = new();
    public List<SaModuleEntry> Modules { get; set; } = new();
    public List<string> ExtractedStrings { get; set; } = new();
    public byte[] RawBytes { get; set; } = Array.Empty<byte>();
}
