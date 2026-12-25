using System.Security.Cryptography;
using System.Text;

namespace HDDRepairTool.Core;

public static class SmartCatalog
{
    private static readonly Dictionary<byte, string> Names = new()
    {
        [0x01] = "Raw Read Error Rate",
        [0x02] = "Throughput Performance",
        [0x03] = "Spin-Up Time",
        [0x04] = "Start/Stop Count",
        [0x05] = "Reallocated Sectors Count",
        [0x06] = "Read Channel Margin",
        [0x07] = "Seek Error Rate",
        [0x08] = "Seek Time Performance",
        [0x09] = "Power-On Hours (POH)",
        [0x0A] = "Spin Retry Count",
        [0x0B] = "Calibration Retry Count",
        [0x0C] = "Power Cycle Count",
        [0x0D] = "Soft Read Error Rate",
        [0xB7] = "SATA Downshift Error Count",
        [0xB8] = "End-to-End Error",
        [0xBB] = "Reported Uncorrectable Errors",
        [0xBC] = "Command Timeout",
        [0xBD] = "High Fly Writes",
        [0xBE] = "Airflow Temperature",
        [0xBF] = "G-Sense Error Rate (Shock)",
        [0xC0] = "Power-Off Retract Count",
        [0xC1] = "Load/Unload Cycle Count",
        [0xC2] = "Temperature (°C)",
        [0xC3] = "Hardware ECC Recovered",
        [0xC4] = "Reallocation Event Count",
        [0xC5] = "Current Pending Sector Count",
        [0xC6] = "Offline Uncorrectable Sector Count",
        [0xC7] = "UltraDMA CRC Error Count",
        [0xC8] = "Multi-Zone Error Rate (Write)",
        [0xC9] = "Soft Read Error Rate",
        [0xCA] = "Data Address Mark Errors",
        [0xDC] = "Disk Shift",
        [0xDD] = "G-Sense Error Rate",
        [0xDE] = "Loaded Hours",
        [0xDF] = "Load/Unload Retry Count",
        [0xE0] = "Load Friction",
        [0xE1] = "Load/Unload Cycle Count",
        [0xE2] = "Load-In Time",
        [0xE7] = "SSD Life Left / Temperature",
        [0xF0] = "Head Flying Hours",
        [0xF1] = "Total LBAs Written",
        [0xF2] = "Total LBAs Read",
        [0xFE] = "Free Fall Protection"
    };

    public static string GetName(byte id) => Names.TryGetValue(id, out var n) ? n : $"Vendor Attribute 0x{id:X2}";
}

public static class DemoLabProvider
{
    public static List<DriveInfoModel> GetDemoDrives() => new()
    {
        new DriveInfoModel
        {
            DriveIndex = 90,
            DevicePath = @"DEMO:\WD10EALX",
            Vendor = "Western Digital",
            Brand = BrandProfile.WesternDigital,
            CodeName = "TAHOE2D (Marvell ROYL)",
            Model = "WDC WD10EALX-229BA1",
            Firmware = "17.01H17",
            Serial = "WD-WCATR9087061",
            InterfaceType = "SATA/600 (DEMO)",
            CapacityBytes = 1_000_204_886_016L,
            TotalSectors = 1_953_525_168L,
            BytesPerSector = 512,
            PhysicalSectorSize = 512,
            Cylinders = 121601,
            Heads = 255,
            SectorsPerTrack = 63,
            IsSystemDrive = false,
            IsDemoDrive = true,
            AtaPassThroughSupported = true,
            SmartSupported = true,
            SmartEnabled = true,
            SecuritySupported = true,
            NativeMaxLba = 1_953_525_168L,
            CurrentMaxLba = 1_953_525_168L,
            TemperatureC = 36,
            PowerOnHours = 14820,
            HealthSummary = "CAUTION (3 Pending Sectors)",
            DriveLetters = "DEMO"
        },
        new DriveInfoModel
        {
            DriveIndex = 91,
            DevicePath = @"DEMO:\ST2000DM008",
            Vendor = "Seagate",
            Brand = BrandProfile.Seagate,
            CodeName = "F3 Rosewood / Grenada",
            Model = "ST2000DM008-2FR102",
            Firmware = "0001",
            Serial = "ZFL39K82",
            InterfaceType = "SATA/600 (DEMO)",
            CapacityBytes = 2_000_398_934_016L,
            TotalSectors = 3_907_029_168L,
            BytesPerSector = 512,
            PhysicalSectorSize = 4096,
            Cylinders = 243201,
            Heads = 255,
            SectorsPerTrack = 63,
            IsSystemDrive = false,
            IsDemoDrive = true,
            AtaPassThroughSupported = true,
            SmartSupported = true,
            SmartEnabled = true,
            SecuritySupported = true,
            NativeMaxLba = 3_907_029_168L,
            CurrentMaxLba = 3_907_029_168L,
            TemperatureC = 39,
            PowerOnHours = 8412,
            HealthSummary = "GOOD (Healthy)",
            DriveLetters = "DEMO"
        },
        new DriveInfoModel
        {
            DriveIndex = 92,
            DevicePath = @"DEMO:\DT01ABA100V",
            Vendor = "Toshiba",
            Brand = BrandProfile.Toshiba,
            CodeName = "Toshiba Surveillance DT01",
            Model = "TOSHIBA DT01ABA100V",
            Firmware = "MZ2OABB0",
            Serial = "96L4K29AS",
            InterfaceType = "SATA/600 (DEMO)",
            CapacityBytes = 1_000_204_886_016L,
            TotalSectors = 1_953_525_168L,
            BytesPerSector = 512,
            PhysicalSectorSize = 4096,
            Cylinders = 121601,
            Heads = 255,
            SectorsPerTrack = 63,
            IsSystemDrive = false,
            IsDemoDrive = true,
            AtaPassThroughSupported = true,
            SmartSupported = true,
            SmartEnabled = true,
            SecuritySupported = true,
            NativeMaxLba = 1_953_525_168L,
            CurrentMaxLba = 1_953_525_168L,
            TemperatureC = 34,
            PowerOnHours = 21044,
            HealthSummary = "GOOD (Healthy)",
            DriveLetters = "DEMO"
        }
    };

    public static List<SmartAttribute> GetDemoSmartAttributes(DriveInfoModel drive)
    {
        bool hasBad = drive.Brand == BrandProfile.WesternDigital;
        return new List<SmartAttribute>
        {
            Make(0x01, 200, 200, 51, hasBad ? 14UL : 0UL),
            Make(0x03, 178, 175, 21, 3925),
            Make(0x04, 98, 98, 0, 2410),
            Make(0x05, hasBad ? (byte)198 : (byte)200, hasBad ? (byte)198 : (byte)200, 140, hasBad ? 8UL : 0UL, hasBad ? "WARNING" : "OK"),
            Make(0x07, 200, 200, 0, 0),
            Make(0x09, 81, 81, 0, (ulong)(drive.PowerOnHours ?? 12000)),
            Make(0x0A, 100, 100, 0, 0),
            Make(0x0B, 100, 100, 0, 0),
            Make(0x0C, 99, 99, 0, 1185),
            Make(0xC0, 200, 200, 0, 92),
            Make(0xC1, 197, 197, 0, 11240),
            Make(0xC2, 114, 101, 0, (ulong)(drive.TemperatureC ?? 36)),
            Make(0xC4, hasBad ? (byte)196 : (byte)200, hasBad ? (byte)196 : (byte)200, 0, hasBad ? 4UL : 0UL, hasBad ? "WARNING" : "OK"),
            Make(0xC5, hasBad ? (byte)199 : (byte)200, hasBad ? (byte)199 : (byte)200, 0, hasBad ? 3UL : 0UL, hasBad ? "WARNING" : "OK"),
            Make(0xC6, 200, 200, 0, 0),
            Make(0xC7, 200, 200, 0, 1),
            Make(0xC8, 200, 200, 0, 0)
        };
    }

    private static SmartAttribute Make(byte id, byte cur, byte worst, byte thresh, ulong raw, string status = "OK") => new()
    {
        Id = id,
        Name = SmartCatalog.GetName(id),
        Flags = 0x002F,
        Current = cur,
        Worst = worst,
        Threshold = thresh,
        RawValue = raw,
        Status = status
    };

    public static byte[] ReadDemoSectors(DriveInfoModel drive, long startLba, int count, out double simMs, out int simErr)
    {
        simErr = 0;
        var rnd = new Random((int)(startLba & 0x7FFFFFFF) ^ drive.DriveIndex);
        simMs = 1.8 + rnd.NextDouble() * 6.5;

        // Inject deterministic weak / bad sectors for realistic demo testing
        if (drive.Brand == BrandProfile.WesternDigital)
        {
            if (startLba % 40960 == 20480) { simMs = 680.0; simErr = 23; } // CRC / UNC
            else if (startLba % 20480 == 10240) { simMs = 265.0; }
            else if (startLba % 10240 == 5120) { simMs = 82.0; }
        }

        int bps = drive.BytesPerSector > 0 ? drive.BytesPerSector : 512;
        byte[] buf = new byte[count * bps];

        if (startLba == 0)
        {
            // Realistic MBR with NTFS partition at LBA 2048
            Encoding.ASCII.GetBytes("HDD REPAIR LAB MBR DEMO BOOTSTRAP").CopyTo(buf, 3);
            // Partition 1 entry at offset 446 (0x1BE)
            buf[446] = 0x80; // Bootable
            buf[450] = 0x07; // NTFS
            BitConverter.GetBytes((uint)2048).CopyTo(buf, 454);
            BitConverter.GetBytes((uint)1_953_520_065).CopyTo(buf, 458);
            // MBR Signature 0x55AA
            buf[510] = 0x55;
            buf[511] = 0xAA;
        }
        else if (startLba == 2048)
        {
            // Realistic NTFS VBR
            buf[0] = 0xEB; buf[1] = 0x52; buf[2] = 0x90;
            Encoding.ASCII.GetBytes("NTFS    ").CopyTo(buf, 3);
            BitConverter.GetBytes((ushort)512).CopyTo(buf, 11);
            buf[13] = 8; // Sectors per cluster
            buf[510] = 0x55;
            buf[511] = 0xAA;
        }
        else
        {
            // Fill deterministic diagnostic pattern + embed sample file signatures for Data Recovery demo
            for (int i = 0; i < buf.Length; i++)
                buf[i] = (byte)((startLba + i * 17) & 0xFF);

            if (startLba == 4096)
            {
                // Embedded sample JPEG header
                byte[] jpg = { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01 };
                jpg.CopyTo(buf, 0);
                if (buf.Length > 400) { buf[398] = 0xFF; buf[399] = 0xD9; }
            }
            else if (startLba == 4352)
            {
                // Embedded sample PDF header
                Encoding.ASCII.GetBytes("%PDF-1.7\n%Demo Recovered Document\n%%EOF\n").CopyTo(buf, 0);
            }
            else if (startLba == 4608)
            {
                // Embedded sample PNG header
                byte[] png = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
                png.CopyTo(buf, 0);
            }
        }
        return buf;
    }

    public static byte[] BuildSampleWdRomDump()
    {
        byte[] rom = new byte[256 * 1024]; // 256 KB SPI Flash ROM
        Encoding.ASCII.GetBytes("WDC ROM FLASH DUMP - TAHOE2D 17.01H17 - 2026-03-10").CopyTo(rom, 0x20);
        // Embed realistic ROYL module headers inside ROM
        WriteRoylMod(rom, 0x1000, 0x000A, 4, "ROM Head Map & Preamp Table");
        WriteRoylMod(rom, 0x2000, 0x000B, 8, "ROM Directory Table (0B)");
        WriteRoylMod(rom, 0x4000, 0x000D, 4, "ROM Model & Serial Identity (0D)");
        WriteRoylMod(rom, 0x6000, 0x0030, 16, "SA Translator Adaptives (30)");
        WriteRoylMod(rom, 0xA000, 0x0047, 12, "DCM / Adaptive Calibration (47)");
        WriteRoylMod(rom, 0xE000, 0x004F, 8, "Spin / Servo Microcode Table (4F)");
        return rom;
    }

    private static void WriteRoylMod(byte[] rom, int offset, ushort modId, ushort sectors, string label)
    {
        Encoding.ASCII.GetBytes("ROYL").CopyTo(rom, offset);
        BitConverter.GetBytes(modId).CopyTo(rom, offset + 8);
        BitConverter.GetBytes(sectors).CopyTo(rom, offset + 10);
        Encoding.ASCII.GetBytes(label).CopyTo(rom, offset + 32);
        // Compute 32-bit additive checksum so verifier reports VALID
        uint sum = 0;
        int len = Math.Min(sectors * 512, rom.Length - offset);
        for (int i = 0; i < len; i += 4)
        {
            if (i == 12) continue;
            sum += BitConverter.ToUInt32(rom, offset + i);
        }
        uint fix = unchecked(0u - sum);
        BitConverter.GetBytes(fix).CopyTo(rom, offset + 12);
    }
}

public static class PartitionDecoder
{
    public static List<PartitionEntryInfo> DecodeMbrOrGpt(byte[] sector0, byte[]? sector1 = null)
    {
        var list = new List<PartitionEntryInfo>();
        if (sector0.Length < 512) return list;

        if (sector0[510] != 0x55 || sector0[511] != 0xAA)
            return list;

        bool isGpt = false;
        for (int i = 0; i < 4; i++)
        {
            int off = 446 + i * 16;
            byte boot = sector0[off];
            byte type = sector0[off + 4];
            uint startLba = BitConverter.ToUInt32(sector0, off + 8);
            uint count = BitConverter.ToUInt32(sector0, off + 12);
            if (type == 0 || count == 0) continue;
            if (type == 0xEE) isGpt = true;

            list.Add(new PartitionEntryInfo
            {
                Index = i + 1,
                Scheme = type == 0xEE ? "GPT Protective MBR" : "MBR",
                Bootable = boot == 0x80,
                TypeName = GetMbrTypeName(type),
                StartLba = startLba,
                SectorCount = count,
                SizeFormatted = FormatBytes((long)count * 512L)
            });
        }

        if (isGpt && sector1 != null && sector1.Length >= 512)
        {
            string sig = Encoding.ASCII.GetString(sector1, 0, 8);
            if (sig == "EFI PART")
            {
                long firstUsable = BitConverter.ToInt64(sector1, 40);
                long lastUsable = BitConverter.ToInt64(sector1, 48);
                list.Add(new PartitionEntryInfo
                {
                    Index = 0,
                    Scheme = "GPT Header",
                    Bootable = false,
                    TypeName = "EFI PART Valid Header",
                    StartLba = firstUsable,
                    SectorCount = Math.Max(0, lastUsable - firstUsable),
                    SizeFormatted = FormatBytes(Math.Max(0, lastUsable - firstUsable) * 512L)
                });
            }
        }

        return list;
    }

    private static string GetMbrTypeName(byte type) => type switch
    {
        0x07 => "NTFS / exFAT / HPFS (0x07)",
        0x0B => "FAT32 CHS (0x0B)",
        0x0C => "FAT32 LBA (0x0C)",
        0x0E => "FAT16 LBA (0x0E)",
        0x0F => "Extended LBA (0x0F)",
        0x27 => "Windows Recovery (0x27)",
        0x82 => "Linux Swap (0x82)",
        0x83 => "Linux Ext2/3/4 (0x83)",
        0xEE => "GPT Protective Partition (0xEE)",
        0xEF => "EFI System Partition (0xEF)",
        _ => $"Partition Type 0x{type:X2}"
    };

    public static string FormatBytes(long bytes)
    {
        string[] u = { "B", "KB", "MB", "GB", "TB" };
        double v = bytes;
        int idx = 0;
        while (v >= 1024 && idx < u.Length - 1) { v /= 1024; idx++; }
        return $"{v:0.##} {u[idx]}";
    }
}

public static class RomAndSaAnalyzer
{
    public static RomAnalysisResult AnalyzeBytes(byte[] bytes, string filePath)
    {
        var result = new RomAnalysisResult
        {
            FilePath = filePath,
            FileSize = bytes.Length,
            RawBytes = bytes
        };

        using (var sha = SHA256.Create())
            result.Sha256 = Convert.ToHexString(sha.ComputeHash(bytes));

        result.Crc32 = $"0x{ComputeCrc32(bytes):X8}";

        ushort sum16 = 0;
        uint sum32 = 0;
        for (int i = 0; i + 1 < bytes.Length; i += 2) sum16 = unchecked((ushort)(sum16 + BitConverter.ToUInt16(bytes, i)));
        for (int i = 0; i + 3 < bytes.Length; i += 4) sum32 = unchecked(sum32 + BitConverter.ToUInt32(bytes, i));
        result.Checksum16 = $"0x{sum16:X4}";
        result.Checksum32 = $"0x{sum32:X8}";

        // Extract printable ASCII strings >= 6 chars
        var strings = ExtractPrintableStrings(bytes, 6, 120);
        result.ExtractedStrings = strings;

        string joinedUpper = string.Join("\n", strings).ToUpperInvariant();
        if (joinedUpper.Contains("ROYL") || joinedUpper.Contains("WDC") || joinedUpper.Contains("MARVELL"))
            result.DetectedBrand = "Western Digital (Marvell / ROYL)";
        else if (joinedUpper.Contains("SEAGATE") || joinedUpper.Contains("SFW") || joinedUpper.Contains("F3"))
            result.DetectedBrand = "Seagate (F3 Architecture)";
        else if (joinedUpper.Contains("TOSHIBA"))
            result.DetectedBrand = "Toshiba";
        else if (joinedUpper.Contains("HGST") || joinedUpper.Contains("HITACHI") || joinedUpper.Contains("IBM"))
            result.DetectedBrand = "Hitachi / HGST";
        else
            result.DetectedBrand = "Generic / Raw SPI Flash ROM";

        foreach (var s in strings)
        {
            if (result.FirmwareHint == "Not detected" && (s.Contains("WDC") || s.Contains("FW") || s.Contains("REV") || s.Contains("17.") || s.Contains("SFW")))
                result.FirmwareHint = s.Length > 48 ? s[..48] : s;
            if (result.BuildDateHint == "Not detected" && (s.Contains("202") || s.Contains("201") || s.Contains("200")))
                result.BuildDateHint = s.Length > 48 ? s[..48] : s;
        }

        // Scan for WD ROYL module headers ("ROYL" = 0x52 0x4F 0x59 0x4C)
        for (int i = 0; i <= bytes.Length - 32; i += 4)
        {
            if (bytes[i] == (byte)'R' && bytes[i + 1] == (byte)'O' && bytes[i + 2] == (byte)'Y' && bytes[i + 3] == (byte)'L')
            {
                ushort modId = BitConverter.ToUInt16(bytes, i + 8);
                ushort secSize = BitConverter.ToUInt16(bytes, i + 10);
                int byteLen = secSize > 0 && secSize <= 2048 ? secSize * 512 : 512;

                string chkStatus = "Unverified";
                if (i + byteLen <= bytes.Length)
                {
                    uint modSum = 0;
                    for (int k = 0; k < byteLen; k += 4)
                        modSum = unchecked(modSum + BitConverter.ToUInt32(bytes, i + k));
                    chkStatus = modSum == 0 ? "VALID (0x00000000)" : $"MISMATCH (0x{modSum:X8})";
                }

                result.Markers.Add($"ROYL Module 0x{modId:X4} @ 0x{i:X6}");
                result.Modules.Add(new SaModuleEntry
                {
                    ModuleId = $"0x{modId:X4}",
                    Name = GetWdModuleName(modId),
                    Offset = i,
                    SizeBytes = byteLen,
                    ChecksumStatus = chkStatus,
                    Criticality = (modId == 0x0B || modId == 0x0D || modId == 0x30 || modId == 0x47) ? "CRITICAL" : "Standard",
                    Description = $"ROYL SA/ROM Module ({secSize} sectors)"
                });
            }
        }

        if (result.Modules.Count == 0)
        {
            result.Modules.Add(new SaModuleEntry
            {
                ModuleId = "RAW",
                Name = "Full Flash Image",
                Offset = 0,
                SizeBytes = bytes.Length,
                ChecksumStatus = $"CRC32 {result.Crc32}",
                Criticality = "Info",
                Description = "No WD ROYL markers found; inspect via Hex Editor or Strings list."
            });
        }

        return result;
    }

    public static List<SaModuleEntry> GetBrandReferenceGuide(BrandProfile brand) => brand switch
    {
        BrandProfile.WesternDigital => new()
        {
            new() { ModuleId = "MOD 01", Name = "SA Directory (DIR)", Criticality = "CRITICAL", Description = "Maps all Service Area module IDs to physical tracks/sectors." },
            new() { ModuleId = "MOD 02", Name = "Drive Configuration", Criticality = "High", Description = "Model, Serial, HPA/DCO settings, security password & drive flags." },
            new() { ModuleId = "MOD 0B", Name = "ROM Module Directory", Criticality = "CRITICAL", Description = "Located in PCB SPI ROM; maps ROM-resident modules (0A, 0D, 30, 47, 4F)." },
            new() { ModuleId = "MOD 11", Name = "Overlay Firmware", Criticality = "CRITICAL", Description = "Main firmware code overlay loaded into RAM during spin-up." },
            new() { ModuleId = "MOD 31", Name = "Translator (Main)", Criticality = "CRITICAL", Description = "Maps logical LBA addresses to physical CHS/ABA locations." },
            new() { ModuleId = "MOD 32", Name = "Relo-List (G-List)", Criticality = "High", Description = "Grown defect list; corruption causes slow responding or 0 LBA." },
            new() { ModuleId = "MOD 33", Name = "P-List (Primary Defects)", Criticality = "CRITICAL", Description = "Factory defect list required for accurate translator regeneration." },
            new() { ModuleId = "MOD 40 / 47", Name = "Adaptive Parameters", Criticality = "CRITICAL", Description = "Unique head/preamp/channel adaptives per drive (never overwrite without backup!)." }
        },
        BrandProfile.Seagate => new()
        {
            new() { ModuleId = "SysFile 0x1B", Name = "P-List (Primary Defects)", Criticality = "CRITICAL", Description = "Factory media defects used during translator recalculation (m0,2,2,,,,,22)." },
            new() { ModuleId = "SysFile 0x28", Name = "Translator Table", Criticality = "CRITICAL", Description = "LBA-to-PBA mapping table; partial sector access indicates corruption." },
            new() { ModuleId = "SysFile 0x35", Name = "Non-Resident G-List (NRG)", Criticality = "High", Description = "Grown defects causing BSY/LED:000000CC or slow response." },
            new() { ModuleId = "SysFile 0x93", Name = "Media Cache / Mode Page", Criticality = "High", Description = "Controls background reallocation, media cache, and idle read look-ahead." },
            new() { ModuleId = "ROM RAP/CAP/SAP", Name = "PCB Flash Adaptives", Criticality = "CRITICAL", Description = "Read/Controller/Servo Adaptive Parameters stored on PCB SPI chip." }
        },
        BrandProfile.Toshiba => new()
        {
            new() { ModuleId = "CP 0001", Name = "SA Directory", Criticality = "CRITICAL", Description = "System Area codepage directory." },
            new() { ModuleId = "CP 0007", Name = "G-List (Grown Defects)", Criticality = "High", Description = "Reallocated sector table." },
            new() { ModuleId = "CP 0008", Name = "P-List (Primary Defects)", Criticality = "CRITICAL", Description = "Factory defect list." },
            new() { ModuleId = "CP 0023", Name = "S.M.A.R.T. Logs", Criticality = "Normal", Description = "Attribute values and error logs." }
        },
        _ => new()
        {
            new() { ModuleId = "NVRAM", Name = "PCB NVRAM / Flash", Criticality = "CRITICAL", Description = "Unique drive adaptives, head map, and calibration constants." },
            new() { ModuleId = "P-LIST", Name = "Primary Defect Map", Criticality = "CRITICAL", Description = "Factory-detected platter defects." },
            new() { ModuleId = "G-LIST", Name = "Grown Defect Map", Criticality = "High", Description = "Runtime bad sector reallocations." },
            new() { ModuleId = "SMART", Name = "S.M.A.R.T. Module", Criticality = "Normal", Description = "Self-Monitoring attribute counters & thresholds." }
        }
    };

    private static string GetWdModuleName(ushort id) => id switch
    {
        0x0001 => "SA Directory (DIR)",
        0x0002 => "Drive Config / Identity",
        0x000A => "ROM Head Map",
        0x000B => "ROM Module Table",
        0x000D => "ROM Identity / Serial",
        0x0011 => "Main Firmware Overlay",
        0x0030 => "ROM/SA Adaptives (30)",
        0x0031 => "Translator Module",
        0x0032 => "Relo-List (G-List)",
        0x0033 => "P-List",
        0x0047 => "Adaptive Table (47)",
        0x004F => "Servo / Microcode (4F)",
        _ => $"WD Module 0x{id:X4}"
    };

    private static List<string> ExtractPrintableStrings(byte[] data, int minLen, int maxCount)
    {
        var list = new List<string>();
        var sb = new StringBuilder();
        for (int i = 0; i < data.Length && list.Count < maxCount; i++)
        {
            byte b = data[i];
            if (b >= 32 && b <= 126)
            {
                sb.Append((char)b);
            }
            else
            {
                if (sb.Length >= minLen) list.Add(sb.ToString().Trim());
                sb.Clear();
            }
        }
        if (sb.Length >= minLen && list.Count < maxCount) list.Add(sb.ToString().Trim());
        return list;
    }

    private static uint ComputeCrc32(byte[] data)
    {
        uint crc = 0xFFFFFFFF;
        foreach (byte b in data)
        {
            crc ^= b;
            for (int i = 0; i < 8; i++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
        }
        return ~crc;
    }
}

public static class FileCarverEngine
{
    public sealed record FileSignature(string Name, string Ext, byte[] Header, byte[]? Footer, int DefaultMaxSize);

    public static readonly FileSignature[] Signatures =
    {
        new("JPEG Image", ".jpg", new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }, new byte[] { 0xFF, 0xD9 }, 4 * 1024 * 1024),
        new("JPEG EXIF Image", ".jpg", new byte[] { 0xFF, 0xD8, 0xFF, 0xE1 }, new byte[] { 0xFF, 0xD9 }, 6 * 1024 * 1024),
        new("PNG Image", ".png", new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, new byte[] { 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82 }, 4 * 1024 * 1024),
        new("PDF Document", ".pdf", Encoding.ASCII.GetBytes("%PDF-"), Encoding.ASCII.GetBytes("%%EOF"), 8 * 1024 * 1024),
        new("ZIP / DOCX / XLSX", ".zip", new byte[] { 0x50, 0x4B, 0x03, 0x04 }, null, 4 * 1024 * 1024),
        new("GIF Image", ".gif", Encoding.ASCII.GetBytes("GIF89a"), new byte[] { 0x00, 0x3B }, 2 * 1024 * 1024),
        new("SQLite Database", ".db", Encoding.ASCII.GetBytes("SQLite format 3\0"), null, 4 * 1024 * 1024),
        new("MP4 Video", ".mp4", new byte[] { 0x00, 0x00, 0x00, 0x18, 0x66, 0x74, 0x79, 0x70 }, null, 12 * 1024 * 1024)
    };

    public static bool MatchAt(byte[] buf, int offset, byte[] pattern)
    {
        if (offset + pattern.Length > buf.Length) return false;
        for (int i = 0; i < pattern.Length; i++)
            if (buf[offset + i] != pattern[i]) return false;
        return true;
    }

    public static int FindFooter(byte[] buf, int start, byte[] footer)
    {
        for (int i = start; i <= buf.Length - footer.Length; i++)
        {
            if (MatchAt(buf, i, footer))
                return i + footer.Length;
        }
        return -1;
    }
}

public static class LbaChsConverter
{
    public static (long C, int H, int S) LbaToChs(long lba, int heads = 255, int spt = 63)
    {
        if (heads <= 0) heads = 255;
        if (spt <= 0) spt = 63;
        long c = lba / (heads * spt);
        long rem = lba % (heads * spt);
        int h = (int)(rem / spt);
        int s = (int)(rem % spt) + 1;
        return (c, h, s);
    }

    public static long ChsToLba(long c, int h, int s, int heads = 255, int spt = 63)
    {
        if (s < 1) s = 1;
        return ((c * heads) + h) * spt + (s - 1);
    }
}
