# All-In-One Manual HDD Repair Tool v1.0 (Windows x64)

Professional Windows desktop application for hard disk diagnostics, S.M.A.R.T. monitoring, Victoria/MHDD-style surface scanning, raw LBA hex inspection, bad-sector resilient imaging, file signature recovery, PCB ROM/BIOS inspection, USB-TTL COM terminal communication, and safe low-level wiping.

## Download Windows Installer
- **[Download AllInOne-HDD-Repair-Tool-Setup-v1.0.exe (63 MB)](https://github.com/sajeersam/all-in-one-hdd-repair-tool/raw/main/releases/AllInOne-HDD-Repair-Tool-Setup-v1.0.exe)** (`releases/AllInOne-HDD-Repair-Tool-Setup-v1.0.exe`)
  - SHA-256: `67b01517063c030ce5f1b83d115bb548c9ef8f16e566a06d9bc7dc8f18aba600`
  - Self-contained 64-bit Windows installer (no separate .NET runtime download required)
  - Installs to `C:\Program Files\All-In-One Manual HDD Repair Tool\`
  - Creates Start Menu & Desktop shortcuts and registers cleanly in Windows Add/Remove Programs with `Uninstall.exe`
  - Automatically requests Administrator privileges via embedded UAC manifest for raw `\\.\PhysicalDriveN` and ATA/SAT Pass-Through I/O

## Key Modules
1. **Log / Console & ATA Identity (`0xEC`)** — Multi-brand auto-detection (Western Digital, Seagate, Toshiba, Hitachi/HGST) with live ATA Status/Error register LED bar (`BSY`, `DRDY`, `DF/SE`, `DSC`, `DRQ`, `ERR`, `BBK`, `IDNF`, `ABRT`, `TONF`, `ANMF`).
2. **S.M.A.R.T. & Self-Test** — Reads attributes via `IOCTL_ATA_PASS_THROUGH`, SAT-16 USB-SATA bridge pass-through, and legacy `SMART_RCV_DRIVE_DATA`; executes Short/Extended/Abort Self-Tests and exports CSV reports.
3. **Surface Scan & Bad Sectors** — Custom-painted Victoria/MHDD-style real-time latency color grid (`<5ms` to `>500ms` & `UNC/ERR`) with defect list export.
4. **Hex Editor / Sector Viewer** — Direct raw LBA reader, ASCII search, `.bin` export, and interactive MBR/GPT/NTFS Partition Table decoder.
5. **HDD Image / Clone / Backup** — Bad-sector resilient raw disk imager (`ddrescue`-style chunk copy with per-sector retry and alignment-preserving zero-fill).
6. **Data Recovery (File Carver)** — Raw drive and `.img` signature carver for JPEG, PNG, PDF, ZIP/Office, GIF, MP4, and SQLite.
7. **SA / Firmware / ROM & BIOS** — Binary PCB SPI ROM & WD ROYL SA module analyzer (SHA-256, CRC32, 16/32-bit checksums, ROYL module validator, ASCII string extractor, multi-brand SA module reference guide).
8. **TTL Serial Terminal (COM)** — Pure Win32 COM1–COM64 terminal for USB-TTL diagnostic adapters (Seagate F3 / Toshiba / WD quick commands with confirmation prompts).
9. **Format & Low-Level Wipe** — Zero-Fill, Pattern-Fill, and Quick MBR/GPT wipe with automatic Windows OS boot-drive protection.

## Rebuild from Source (Linux or Windows)
```bash
dotnet publish HDDRepairTool.csproj -c Release -r win-x64 --self-contained true -o publish/win-x64
mkdir -p dist
makensis installer/setup.nsi
```
