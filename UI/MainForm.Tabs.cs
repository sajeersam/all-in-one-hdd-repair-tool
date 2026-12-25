using System.Diagnostics;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using HDDRepairTool.Core;

namespace HDDRepairTool.UI;

public partial class MainForm
{
    // Tab 2: SMART
    private DataGridView _dgvSmart = null!;
    private Label _lblSmartBanner = null!;

    // Tab 3: Surface Scan
    private SurfaceMapControl _surfaceMap = null!;
    private DataGridView _dgvDefects = null!;
    private NumericUpDown _numScanStart = null!;
    private NumericUpDown _numScanEnd = null!;
    private ComboBox _cmbScanBlock = null!;
    private Label _lblScanStats = null!;
    private readonly List<BadSectorEntry> _defectList = new();

    // Tab 4: Hex Editor & Partition Decoder
    private NumericUpDown _numHexLba = null!;
    private RichTextBox _rtbHex = null!;
    private DataGridView _dgvPartitions = null!;
    private byte[] _lastHexBuffer = Array.Empty<byte>();
    private TextBox _txtHexSearch = null!;

    // Tab 5: Disk Imager / Cloner
    private TextBox _txtImgPath = null!;
    private NumericUpDown _numImgStart = null!;
    private NumericUpDown _numImgEnd = null!;
    private NumericUpDown _numImgRetries = null!;
    private Label _lblImgStatus = null!;
    private ProgressBar _prgImg = null!;
    private ListBox _lstImgLog = null!;

    // Tab 6: Data Recovery (File Carver)
    private DataGridView _dgvCarved = null!;
    private NumericUpDown _numCarveMaxMb = null!;
    private Label _lblCarveStatus = null!;
    private readonly List<CarvedFileEntry> _carvedFiles = new();
    private string? _carveImageFilePath;

    // Tab 7: SA / Firmware / ROM & BIOS
    private Label _lblRomSummary = null!;
    private DataGridView _dgvRomModules = null!;
    private DataGridView _dgvSaGuide = null!;
    private ListBox _lstRomStrings = null!;
    private RomAnalysisResult? _currentRom;

    // Tab 8: TTL Serial Terminal
    private Win32SerialPort? _serialPort;
    private ComboBox _cmbComPort = null!;
    private ComboBox _cmbBaud = null!;
    private Button _btnComConnect = null!;
    private RichTextBox _rtbTerminal = null!;
    private TextBox _txtTerminalCmd = null!;

    // Tab 9: Format & Low-Level Wipe
    private ComboBox _cmbWipeMode = null!;
    private NumericUpDown _numWipeStart = null!;
    private NumericUpDown _numWipeCount = null!;
    private Label _lblWipeWarning = null!;
    private ProgressBar _prgWipe = null!;
    private Label _lblWipeStatus = null!;

    private void BuildAllFeatureTabs()
    {
        BuildTab1_ConsoleLog();
        BuildTab2_SmartDiagnostics();
        BuildTab3_SurfaceScan();
        BuildTab4_HexEditor();
        BuildTab5_DiskImager();
        BuildTab6_DataRecovery();
        BuildTab7_RomAndSa();
        BuildTab8_TtlTerminal();
        BuildTab9_LowLevelWipe();
    }

    // ==================== TAB 1: LOG / CONSOLE ====================
    private void BuildTab1_ConsoleLog()
    {
        var tab = new TabPage("Log / Console");
        var topBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 32, BackColor = Color.FromArgb(241, 245, 249), Padding = new Padding(4, 3, 4, 3) };

        var btnId = MakeActionBtn("Run IDENTIFY (0xEC)", Color.FromArgb(29, 78, 216), Color.White, 145);
        btnId.Click += (_, _) => RunIdentify();
        var btnClear = MakeActionBtn("Clear Log", Color.FromArgb(100, 116, 139), Color.White, 86);
        btnClear.Click += (_, _) => _rtbLog.Clear();
        var btnExport = MakeActionBtn("Export Log...", Color.FromArgb(15, 118, 110), Color.White, 102);
        btnExport.Click += (_, _) => ExportLogToFile();

        topBar.Controls.AddRange(new Control[] { btnId, btnClear, btnExport });

        _rtbLog = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BackColor = Color.White,
            ForeColor = Color.FromArgb(10, 36, 114),
            Font = new Font("Consolas", 9.5f),
            BorderStyle = BorderStyle.FixedSingle,
            WordWrap = false
        };

        tab.Controls.Add(_rtbLog);
        tab.Controls.Add(topBar);
        _tabMain.TabPages.Add(tab);
    }

    // ==================== TAB 2: S.M.A.R.T. & SELF-TEST ====================
    private void BuildTab2_SmartDiagnostics()
    {
        var tab = new TabPage("S.M.A.R.T. & Diagnostics");
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 36, BackColor = Color.FromArgb(241, 245, 249), Padding = new Padding(4) };

        var btnRead = MakeActionBtn("Read S.M.A.R.T.", Color.FromArgb(15, 118, 110), Color.White, 120);
        btnRead.Click += (_, _) => LoadSmartData();
        var btnShort = MakeActionBtn("Short Self-Test", Color.FromArgb(29, 78, 216), Color.White, 115);
        btnShort.Click += (_, _) => RunSelfTest(0x01);
        var btnExt = MakeActionBtn("Extended Self-Test", Color.FromArgb(30, 64, 175), Color.White, 132);
        btnExt.Click += (_, _) => RunSelfTest(0x02);
        var btnAbort = MakeActionBtn("Abort Test", Color.FromArgb(185, 28, 28), Color.White, 92);
        btnAbort.Click += (_, _) => RunSelfTest(0x7F);
        var btnExport = MakeActionBtn("Export Report", Color.FromArgb(71, 85, 105), Color.White, 106);
        btnExport.Click += (_, _) => ExportSmartReport();

        _lblSmartBanner = new Label { AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold), ForeColor = Color.Navy, Padding = new Padding(12, 6, 4, 0), Text = "Click 'Read S.M.A.R.T.' to inspect live drive health attributes." };

        bar.Controls.AddRange(new Control[] { btnRead, btnShort, btnExt, btnAbort, btnExport, _lblSmartBanner });

        _dgvSmart = CreateStyledGrid();
        _dgvSmart.Columns.Add("Id", "ID");
        _dgvSmart.Columns.Add("Name", "Attribute Name");
        _dgvSmart.Columns.Add("Cur", "Current");
        _dgvSmart.Columns.Add("Worst", "Worst");
        _dgvSmart.Columns.Add("Thresh", "Threshold");
        _dgvSmart.Columns.Add("RawDec", "Raw (Decimal)");
        _dgvSmart.Columns.Add("RawHex", "Raw (Hex)");
        _dgvSmart.Columns.Add("Status", "Status");

        _dgvSmart.Columns[0].Width = 55;
        _dgvSmart.Columns[1].Width = 260;
        _dgvSmart.Columns[2].Width = 70;
        _dgvSmart.Columns[3].Width = 70;
        _dgvSmart.Columns[4].Width = 80;
        _dgvSmart.Columns[5].Width = 130;
        _dgvSmart.Columns[6].Width = 120;
        _dgvSmart.Columns[7].Width = 95;

        tab.Controls.Add(_dgvSmart);
        tab.Controls.Add(bar);
        _tabMain.TabPages.Add(tab);
    }

    private void LoadSmartData()
    {
        if (_currentDrive == null) return;
        _ataBar.UpdateRegisters(AtaRegisters.Busy());
        var attrs = Win32DiskApi.ReadSmartAttributes(_currentDrive, out var regs, out string msg);
        _ataBar.UpdateRegisters(regs);
        UpdateDriveInfoPanel(_currentDrive);

        _dgvSmart.Rows.Clear();
        foreach (var a in attrs)
        {
            int idx = _dgvSmart.Rows.Add(a.IdHex, a.Name, a.Current, a.Worst, a.Threshold, a.RawValue.ToString("N0"), a.RawHex, a.Status);
            var row = _dgvSmart.Rows[idx];
            if (a.Status == "CRITICAL") { row.DefaultCellStyle.BackColor = Color.FromArgb(254, 226, 226); row.DefaultCellStyle.ForeColor = Color.DarkRed; }
            else if (a.Status == "WARNING") { row.DefaultCellStyle.BackColor = Color.FromArgb(254, 243, 199); row.DefaultCellStyle.ForeColor = Color.FromArgb(146, 64, 14); }
        }

        _lblSmartBanner.Text = $"{_currentDrive.Model} — Health: {_currentDrive.HealthSummary}";
        Log(msg, attrs.Count > 0 ? Color.DarkGreen : Color.DarkOrange);
    }

    private void ExportSmartReport()
    {
        if (_dgvSmart.Rows.Count == 0) return;
        using var sfd = new SaveFileDialog { Filter = "CSV Report (*.csv)|*.csv", FileName = $"SMART_{_currentDrive?.Serial ?? "drive"}.csv" };
        if (sfd.ShowDialog(this) != DialogResult.OK) return;
        var sb = new StringBuilder();
        sb.AppendLine("ID,Attribute,Current,Worst,Threshold,RawDecimal,RawHex,Status");
        foreach (DataGridViewRow r in _dgvSmart.Rows)
            sb.AppendLine($"{r.Cells[0].Value},\"{r.Cells[1].Value}\",{r.Cells[2].Value},{r.Cells[3].Value},{r.Cells[4].Value},\"{r.Cells[5].Value}\",{r.Cells[6].Value},{r.Cells[7].Value}");
        File.WriteAllText(sfd.FileName, sb.ToString());
        Log($"S.M.A.R.T. report exported to {sfd.FileName}", Color.DarkGreen);
    }

    // ==================== TAB 3: SURFACE SCAN & BAD SECTORS ====================
    private void BuildTab3_SurfaceScan()
    {
        var tab = new TabPage("Surface Scan & Bad Sectors");

        var ctrlBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 38, BackColor = Color.FromArgb(241, 245, 249), Padding = new Padding(4) };
        ctrlBar.Controls.Add(new Label { Text = "Start LBA:", AutoSize = true, Padding = new Padding(0, 6, 2, 0) });
        _numScanStart = new NumericUpDown { Maximum = 100_000_000_000, Width = 115, Value = 0 };
        ctrlBar.Controls.Add(_numScanStart);

        ctrlBar.Controls.Add(new Label { Text = "End LBA:", AutoSize = true, Padding = new Padding(6, 6, 2, 0) });
        _numScanEnd = new NumericUpDown { Maximum = 100_000_000_000, Width = 115, Value = 262144 };
        ctrlBar.Controls.Add(_numScanEnd);

        ctrlBar.Controls.Add(new Label { Text = "Block (sec):", AutoSize = true, Padding = new Padding(6, 6, 2, 0) });
        _cmbScanBlock = new ComboBox { Width = 72, DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbScanBlock.Items.AddRange(new object[] { "64", "128", "256", "512", "1024" });
        _cmbScanBlock.SelectedIndex = 2;
        ctrlBar.Controls.Add(_cmbScanBlock);

        var btnStart = MakeActionBtn("▶ Start Scan", Color.FromArgb(21, 128, 61), Color.White, 102);
        btnStart.Click += async (_, _) => await RunSurfaceScanAsync();
        var btnStop = MakeActionBtn("■ Stop", Color.FromArgb(185, 28, 28), Color.White, 74);
        btnStop.Click += (_, _) => CancelActiveOperation();
        var btnExportBad = MakeActionBtn("Export Defects", Color.FromArgb(71, 85, 105), Color.White, 106);
        btnExportBad.Click += (_, _) => ExportDefectList();

        ctrlBar.Controls.AddRange(new Control[] { btnStart, btnStop, btnExportBad });

        _lblScanStats = new Label
        {
            Dock = DockStyle.Top,
            Height = 24,
            BackColor = Color.FromArgb(15, 23, 42),
            ForeColor = Color.FromArgb(186, 230, 253),
            Font = new Font("Consolas", 8.8f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(8, 0, 8, 0),
            Text = "Legend: [Light <5ms] [Gray <20ms] [Dark <50ms] [Green <200ms] [Amber <500ms] [Red >500ms] [X UNC/ERR] | Speed: 0 MB/s"
        };

        var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 260 };
        _surfaceMap = new SurfaceMapControl { Dock = DockStyle.Fill };

        _dgvDefects = CreateStyledGrid();
        _dgvDefects.Columns.Add("Lba", "Start LBA");
        _dgvDefects.Columns.Add("Block", "Sectors");
        _dgvDefects.Columns.Add("Ms", "Latency (ms)");
        _dgvDefects.Columns.Add("Sev", "Severity");
        _dgvDefects.Columns.Add("Detail", "Details");
        _dgvDefects.Columns.Add("Time", "Time");
        _dgvDefects.Columns[0].Width = 130;
        _dgvDefects.Columns[1].Width = 75;
        _dgvDefects.Columns[2].Width = 100;
        _dgvDefects.Columns[3].Width = 120;
        _dgvDefects.Columns[4].Width = 280;
        _dgvDefects.Columns[5].Width = 85;

        split.Panel1.Controls.Add(_surfaceMap);
        split.Panel2.Controls.Add(_dgvDefects);

        tab.Controls.Add(split);
        tab.Controls.Add(_lblScanStats);
        tab.Controls.Add(ctrlBar);
        _tabMain.TabPages.Add(tab);
    }

    private async Task RunSurfaceScanAsync()
    {
        if (_currentDrive == null) return;
        var drive = _currentDrive;
        long startLba = (long)_numScanStart.Value;
        long endLba = (long)_numScanEnd.Value;
        if (endLba <= startLba) endLba = Math.Min(drive.TotalSectors, startLba + 262144);
        int blockSectors = int.Parse(_cmbScanBlock.SelectedItem?.ToString() ?? "256");

        _surfaceMap.ClearBlocks();
        _defectList.Clear();
        _dgvDefects.Rows.Clear();

        StartTrackedTask($"Surface Scan ({drive.Model})");
        var token = _activeOpCts!.Token;
        Log($"Starting Surface Scan on {drive.Model}: LBA {startLba:N0} → {endLba:N0} (Block={blockSectors} sectors)", Color.DarkBlue);

        int c5 = 0, c20 = 0, c50 = 0, c200 = 0, c500 = 0, cCrit = 0, cErr = 0;
        long totalBytes = 0;
        var swTotal = Stopwatch.StartNew();

        await Task.Run(() =>
        {
            int bps = drive.BytesPerSector > 0 ? drive.BytesPerSector : 512;
            byte[] buf = new byte[blockSectors * bps];
            int openErr = 0;
            using var rawHandle = drive.IsDemoDrive ? null : Win32DiskApi.OpenRawHandleForBulkRead(drive, out openErr);
            if (!drive.IsDemoDrive && rawHandle == null)
            {
                Log($"Cannot open {drive.DevicePath} for raw scan (Win32 Error {openErr}). Ensure app runs as Administrator.", Color.DarkRed);
                return;
            }

            long totalSpan = Math.Max(1, endLba - startLba);
            long lba = startLba;
            int stepCounter = 0;

            while (lba < endLba && !token.IsCancellationRequested)
            {
                double ms;
                int err = 0;
                bool ok;

                if (drive.IsDemoDrive || rawHandle == null)
                {
                    DemoLabProvider.ReadDemoSectors(drive, lba, blockSectors, out ms, out err);
                    ok = err == 0;
                    if (stepCounter % 6 == 0) Thread.Sleep(4); // Keep UI animated in demo mode
                }
                else
                {
                    ok = Win32DiskApi.ReadFromHandle(rawHandle, lba * bps, buf, out _, out ms, out err);
                }

                totalBytes += (long)blockSectors * bps;
                _activeCurrentLba = lba;

                SectorBlockState state;
                if (!ok || err != 0)
                {
                    state = SectorBlockState.BadError;
                    cErr++;
                    _activeErrorCount++;
                    AddDefectRow(new BadSectorEntry { Lba = lba, BlockSectors = blockSectors, LatencyMs = ms, Severity = "BAD / UNC", Details = $"Read Error (Code {err})" });
                }
                else if (ms >= 500)
                {
                    state = SectorBlockState.Critical;
                    cCrit++;
                    _activeErrorCount++;
                    AddDefectRow(new BadSectorEntry { Lba = lba, BlockSectors = blockSectors, LatencyMs = ms, Severity = "CRITICAL >500ms", Details = "Severe read delay (weak sector)" });
                }
                else if (ms >= 200)
                {
                    state = SectorBlockState.Warn500ms;
                    c500++;
                    AddDefectRow(new BadSectorEntry { Lba = lba, BlockSectors = blockSectors, LatencyMs = ms, Severity = "WARNING >200ms", Details = "Degraded response latency" });
                }
                else if (ms >= 50) { state = SectorBlockState.Slow200ms; c200++; }
                else if (ms >= 20) { state = SectorBlockState.Normal50ms; c50++; }
                else if (ms >= 5) { state = SectorBlockState.Good20ms; c20++; }
                else { state = SectorBlockState.Fast5ms; c5++; }

                _surfaceMap.AddBlock(state);
                lba += blockSectors;
                stepCounter++;

                if (stepCounter % 8 == 0)
                {
                    int pct = (int)Math.Clamp(((lba - startLba) * 100L) / totalSpan, 0, 100);
                    double mbps = totalBytes / (1024.0 * 1024.0) / Math.Max(0.05, swTotal.Elapsed.TotalSeconds);
                    BeginInvoke(() =>
                    {
                        _prgGlobal.Value = pct;
                        _lblScanStats.Text = $"<5ms:{c5} | <20ms:{c20} | <50ms:{c50} | <200ms:{c200} | >200ms:{c500} | >500ms:{cCrit} | ERR:{cErr} | Speed: {mbps:0.0} MB/s ({pct}%)";
                    });
                }
            }
        }, token);

        FinishTrackedTask(token.IsCancellationRequested ? "Scan Stopped" : "Surface Scan Complete", cErr > 0 || cCrit > 0);
        Log($"Surface Scan finished. Bad/UNC: {cErr}, Critical >500ms: {cCrit}, Warning >200ms: {c500}.", cErr > 0 ? Color.DarkRed : Color.DarkGreen);
    }

    private void AddDefectRow(BadSectorEntry entry)
    {
        _defectList.Add(entry);
        BeginInvoke(() =>
        {
            int r = _dgvDefects.Rows.Add(entry.Lba.ToString("N0"), entry.BlockSectors, $"{entry.LatencyMs:0.0}", entry.Severity, entry.Details, entry.Timestamp);
            if (entry.Severity.Contains("BAD")) _dgvDefects.Rows[r].DefaultCellStyle.BackColor = Color.FromArgb(254, 226, 226);
            else if (entry.Severity.Contains("CRIT")) _dgvDefects.Rows[r].DefaultCellStyle.BackColor = Color.FromArgb(255, 237, 213);
        });
    }

    private void ExportDefectList()
    {
        if (_defectList.Count == 0) { MessageBox.Show("No defects recorded yet.", "Export Defects"); return; }
        using var sfd = new SaveFileDialog { Filter = "CSV Defect Map (*.csv)|*.csv", FileName = $"Defects_{_currentDrive?.Serial ?? "drive"}.csv" };
        if (sfd.ShowDialog(this) != DialogResult.OK) return;
        var sb = new StringBuilder("StartLBA,Sectors,LatencyMs,Severity,Details,Timestamp\n");
        foreach (var d in _defectList) sb.AppendLine($"{d.Lba},{d.BlockSectors},{d.LatencyMs:0.0},\"{d.Severity}\",\"{d.Details}\",{d.Timestamp}");
        File.WriteAllText(sfd.FileName, sb.ToString());
        Log($"Defect map saved to {sfd.FileName}", Color.DarkGreen);
    }

    // ==================== TAB 4: HEX EDITOR & PARTITION DECODER ====================
    private void BuildTab4_HexEditor()
    {
        var tab = new TabPage("Hex Editor / Sector Viewer");
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 36, BackColor = Color.FromArgb(241, 245, 249), Padding = new Padding(4) };

        bar.Controls.Add(new Label { Text = "LBA:", AutoSize = true, Padding = new Padding(0, 6, 2, 0) });
        _numHexLba = new NumericUpDown { Maximum = 100_000_000_000, Width = 120, Value = 0 };
        bar.Controls.Add(_numHexLba);

        var btnRead = MakeActionBtn("Read Sector", Color.FromArgb(29, 78, 216), Color.White, 98);
        btnRead.Click += (_, _) => LoadHexSector((long)_numHexLba.Value);
        var btnPrev = MakeActionBtn("◀ Prev", Color.FromArgb(71, 85, 105), Color.White, 68);
        btnPrev.Click += (_, _) => { if (_numHexLba.Value > 0) _numHexLba.Value--; LoadHexSector((long)_numHexLba.Value); };
        var btnNext = MakeActionBtn("Next ▶", Color.FromArgb(71, 85, 105), Color.White, 68);
        btnNext.Click += (_, _) => { _numHexLba.Value++; LoadHexSector((long)_numHexLba.Value); };
        var btnMbr = MakeActionBtn("LBA 0 (MBR)", Color.FromArgb(15, 118, 110), Color.White, 96);
        btnMbr.Click += (_, _) => { _numHexLba.Value = 0; LoadHexSector(0); };

        _txtHexSearch = new TextBox { Width = 130, PlaceholderText = "ASCII search..." };
        var btnFind = MakeActionBtn("Find", Color.FromArgb(51, 65, 85), Color.White, 54);
        btnFind.Click += (_, _) => SearchInCurrentHex();
        var btnSaveBin = MakeActionBtn("Export .bin", Color.FromArgb(180, 83, 9), Color.White, 88);
        btnSaveBin.Click += (_, _) => ExportHexSector();

        bar.Controls.AddRange(new Control[] { btnRead, btnPrev, btnNext, btnMbr, _txtHexSearch, btnFind, btnSaveBin });

        var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 320 };
        _rtbHex = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BackColor = Color.FromArgb(15, 23, 42),
            ForeColor = Color.FromArgb(226, 232, 240),
            Font = new Font("Consolas", 9.8f),
            WordWrap = false
        };

        _dgvPartitions = CreateStyledGrid();
        _dgvPartitions.Columns.Add("Idx", "#");
        _dgvPartitions.Columns.Add("Scheme", "Scheme");
        _dgvPartitions.Columns.Add("Boot", "Boot");
        _dgvPartitions.Columns.Add("Type", "Partition Type");
        _dgvPartitions.Columns.Add("Start", "Start LBA");
        _dgvPartitions.Columns.Add("Count", "Sectors");
        _dgvPartitions.Columns.Add("Size", "Size");
        _dgvPartitions.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && long.TryParse(_dgvPartitions.Rows[e.RowIndex].Cells[4].Value?.ToString()?.Replace(",", ""), out long pLba))
            {
                _numHexLba.Value = pLba;
                LoadHexSector(pLba);
            }
        };

        split.Panel1.Controls.Add(_rtbHex);
        split.Panel2.Controls.Add(_dgvPartitions);
        tab.Controls.Add(split);
        tab.Controls.Add(bar);
        _tabMain.TabPages.Add(tab);
    }

    private void LoadHexSector(long lba)
    {
        if (_currentDrive == null) return;
        byte[]? data = Win32DiskApi.ReadRawSectors(_currentDrive, lba, 1, out double ms, out int err);
        if (data == null)
        {
            _rtbHex.Text = $"ERROR reading LBA {lba} from {_currentDrive.DevicePath} (Win32 Error {err}). Ensure Administrator mode.";
            _ataBar.UpdateRegisters(AtaRegisters.CommandError(0x40));
            return;
        }

        _lastHexBuffer = data;
        _ataBar.UpdateRegisters(AtaRegisters.ReadyIdle(_currentDrive.SmartEnabled, _currentDrive.SecurityLocked));
        _rtbHex.Text = FormatHexDump(data, lba * _currentDrive.BytesPerSector);
        Log($"Hex Viewer read LBA {lba:N0} ({data.Length} bytes) in {ms:0.2} ms.", Color.DarkBlue);

        if (lba == 0)
        {
            byte[]? sec1 = Win32DiskApi.ReadRawSectors(_currentDrive, 1, 1, out _, out _);
            var parts = PartitionDecoder.DecodeMbrOrGpt(data, sec1);
            _dgvPartitions.Rows.Clear();
            foreach (var p in parts)
                _dgvPartitions.Rows.Add(p.Index, p.Scheme, p.Bootable ? "Active" : "-", p.TypeName, p.StartLba.ToString("N0"), p.SectorCount.ToString("N0"), p.SizeFormatted);
        }
    }

    private static string FormatHexDump(byte[] data, long baseOffset)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Offset (Hex)      00 01 02 03 04 05 06 07  08 09 0A 0B 0C 0D 0E 0F   ASCII");
        sb.AppendLine(new string('-', 86));
        for (int i = 0; i < data.Length; i += 16)
        {
            sb.Append($"{baseOffset + i:X16}  ");
            for (int j = 0; j < 16; j++)
            {
                if (j == 8) sb.Append(' ');
                if (i + j < data.Length) sb.Append($"{data[i + j]:X2} ");
                else sb.Append("   ");
            }
            sb.Append("  ");
            for (int j = 0; j < 16 && i + j < data.Length; j++)
            {
                byte b = data[i + j];
                sb.Append(b >= 32 && b <= 126 ? (char)b : '.');
            }
            sb.AppendLine();
        }
        return sb.ToString();
    }

    private void SearchInCurrentHex()
    {
        string term = _txtHexSearch.Text;
        if (string.IsNullOrEmpty(term)) return;
        int idx = _rtbHex.Text.IndexOf(term, StringComparison.OrdinalIgnoreCase);
        if (idx >= 0)
        {
            _rtbHex.Select(idx, term.Length);
            _rtbHex.ScrollToCaret();
            _rtbHex.Focus();
        }
        else MessageBox.Show($"'{term}' not found in current sector.", "Hex Search");
    }

    private void ExportHexSector()
    {
        if (_lastHexBuffer.Length == 0) return;
        using var sfd = new SaveFileDialog { Filter = "Binary Sector (*.bin)|*.bin", FileName = $"LBA_{_numHexLba.Value}.bin" };
        if (sfd.ShowDialog(this) == DialogResult.OK)
        {
            File.WriteAllBytes(sfd.FileName, _lastHexBuffer);
            Log($"Exported {_lastHexBuffer.Length} bytes to {sfd.FileName}", Color.DarkGreen);
        }
    }

    // ==================== TAB 5: HDD IMAGE / CLONE / BACKUP ====================
    private void BuildTab5_DiskImager()
    {
        var tab = new TabPage("HDD Image / Clone / Backup");
        var pnl = new Panel { Dock = DockStyle.Top, Height = 135, BackColor = Color.FromArgb(241, 245, 249), Padding = new Padding(10) };

        var lbl1 = new Label { Text = "Output Image File (.img / .dd):", Location = new Point(10, 14), AutoSize = true, Font = new Font("Segoe UI", 8.8f, FontStyle.Bold) };
        _txtImgPath = new TextBox { Location = new Point(210, 11), Width = 480, Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "hdd_backup.img") };
        var btnBrowse = MakeActionBtn("Browse...", Color.FromArgb(71, 85, 105), Color.White, 84);
        btnBrowse.Location = new Point(698, 9);
        btnBrowse.Click += (_, _) =>
        {
            using var sfd = new SaveFileDialog { Filter = "Raw Disk Image (*.img;*.dd)|*.img;*.dd|All Files|*.*", FileName = "hdd_backup.img" };
            if (sfd.ShowDialog(this) == DialogResult.OK) _txtImgPath.Text = sfd.FileName;
        };

        var lbl2 = new Label { Text = "Start LBA:", Location = new Point(10, 48), AutoSize = true };
        _numImgStart = new NumericUpDown { Location = new Point(80, 45), Width = 120, Maximum = 100_000_000_000, Value = 0 };
        var lbl3 = new Label { Text = "End LBA:", Location = new Point(215, 48), AutoSize = true };
        _numImgEnd = new NumericUpDown { Location = new Point(280, 45), Width = 120, Maximum = 100_000_000_000, Value = 131072 };
        var lbl4 = new Label { Text = "Bad Sector Retries:", Location = new Point(415, 48), AutoSize = true };
        _numImgRetries = new NumericUpDown { Location = new Point(535, 45), Width = 60, Minimum = 0, Maximum = 10, Value = 2 };

        var btnBackup = MakeActionBtn("▶ Start Raw Image Backup", Color.FromArgb(29, 78, 216), Color.White, 175);
        btnBackup.Location = new Point(10, 82);
        btnBackup.Click += async (_, _) => await RunDiskImageBackupAsync();

        var btnStop = MakeActionBtn("■ Stop", Color.FromArgb(185, 28, 28), Color.White, 80);
        btnStop.Location = new Point(195, 82);
        btnStop.Click += (_, _) => CancelActiveOperation();

        _lblImgStatus = new Label { Location = new Point(290, 87), AutoSize = true, Font = new Font("Consolas", 9f, FontStyle.Bold), ForeColor = Color.Navy, Text = "Ready (Bad-sector resilient raw ddrescue-style imaging)." };
        _prgImg = new ProgressBar { Dock = DockStyle.Top, Height = 18 };
        _lstImgLog = new ListBox { Dock = DockStyle.Fill, Font = new Font("Consolas", 8.8f), BackColor = Color.White };

        pnl.Controls.AddRange(new Control[] { lbl1, _txtImgPath, btnBrowse, lbl2, _numImgStart, lbl3, _numImgEnd, lbl4, _numImgRetries, btnBackup, btnStop, _lblImgStatus });

        tab.Controls.Add(_lstImgLog);
        tab.Controls.Add(_prgImg);
        tab.Controls.Add(pnl);
        _tabMain.TabPages.Add(tab);
    }

    private async Task RunDiskImageBackupAsync()
    {
        if (_currentDrive == null) return;
        string outPath = _txtImgPath.Text.Trim();
        if (string.IsNullOrWhiteSpace(outPath)) return;

        var drive = _currentDrive;
        long startLba = (long)_numImgStart.Value;
        long endLba = (long)_numImgEnd.Value;
        int retries = (int)_numImgRetries.Value;
        if (endLba <= startLba) { MessageBox.Show("End LBA must be greater than Start LBA."); return; }

        _lstImgLog.Items.Clear();
        _prgImg.Value = 0;
        StartTrackedTask($"Disk Imaging ({drive.Model})");
        var token = _activeOpCts!.Token;
        var sw = Stopwatch.StartNew();

        int bps = drive.BytesPerSector > 0 ? drive.BytesPerSector : 512;
        const int chunkSectors = 256; // 128 KB chunks
        long badSectors = 0;
        long copiedSectors = 0;

        await Task.Run(() =>
        {
            using var fs = new FileStream(outPath, FileMode.Create, FileAccess.Write, FileShare.None, 262144);
            int openErr = 0;
            using var rawHandle = drive.IsDemoDrive ? null : Win32DiskApi.OpenRawHandleForBulkRead(drive, out openErr);
            if (!drive.IsDemoDrive && rawHandle == null)
            {
                BeginInvoke(() => _lstImgLog.Items.Add($"ERROR: Cannot open {drive.DevicePath} (Win32 Error {openErr})."));
                return;
            }

            byte[] buf = new byte[chunkSectors * bps];
            byte[] zeroSec = new byte[bps];
            long totalSectors = endLba - startLba;
            long lba = startLba;

            while (lba < endLba && !token.IsCancellationRequested)
            {
                int secToRead = (int)Math.Min(chunkSectors, endLba - lba);
                byte[] chunkBuf = secToRead == chunkSectors ? buf : new byte[secToRead * bps];

                bool ok;
                if (drive.IsDemoDrive || rawHandle == null)
                {
                    chunkBuf = DemoLabProvider.ReadDemoSectors(drive, lba, secToRead, out _, out int simErr);
                    ok = simErr == 0;
                }
                else
                {
                    ok = Win32DiskApi.ReadFromHandle(rawHandle, lba * bps, chunkBuf, out _, out _, out _);
                }

                if (ok)
                {
                    fs.Write(chunkBuf, 0, chunkBuf.Length);
                    copiedSectors += secToRead;
                }
                else
                {
                    // Sector-by-sector fallback with retries (ddrescue style)
                    for (int s = 0; s < secToRead && !token.IsCancellationRequested; s++)
                    {
                        long singleLba = lba + s;
                        byte[] singleBuf = new byte[bps];
                        bool sOk = false;
                        for (int r = 0; r <= retries; r++)
                        {
                            if (drive.IsDemoDrive || rawHandle == null)
                            {
                                singleBuf = DemoLabProvider.ReadDemoSectors(drive, singleLba, 1, out _, out int se);
                                sOk = se == 0;
                            }
                            else
                            {
                                sOk = Win32DiskApi.ReadFromHandle(rawHandle, singleLba * bps, singleBuf, out _, out _, out _);
                            }
                            if (sOk) break;
                        }
                        if (sOk)
                        {
                            fs.Write(singleBuf, 0, bps);
                            copiedSectors++;
                        }
                        else
                        {
                            fs.Write(zeroSec, 0, bps); // Preserve alignment
                            badSectors++;
                            _activeErrorCount++;
                            long badAt = singleLba;
                            BeginInvoke(() => _lstImgLog.Items.Add($"[BAD SECTOR] LBA {badAt:N0} unreadable after {retries} retries — zero-filled to preserve image alignment."));
                        }
                    }
                }

                lba += secToRead;
                _activeCurrentLba = lba;

                int pct = (int)Math.Clamp(((lba - startLba) * 100L) / Math.Max(1, totalSectors), 0, 100);
                double mbps = (copiedSectors * (double)bps) / (1024.0 * 1024.0) / Math.Max(0.05, sw.Elapsed.TotalSeconds);
                BeginInvoke(() =>
                {
                    _prgImg.Value = pct;
                    _prgGlobal.Value = pct;
                    _lblImgStatus.Text = $"Imaged: {copiedSectors:N0} sec | Bad/Zeroed: {badSectors:N0} | Speed: {mbps:0.0} MB/s ({pct}%)";
                });
            }
            fs.Flush();
        }, token);

        FinishTrackedTask(token.IsCancellationRequested ? "Imaging Stopped" : "Image Backup Complete", badSectors > 0);
        Log($"Raw Disk Image complete: {outPath} ({copiedSectors:N0} sectors copied, {badSectors:N0} bad sectors zero-filled).", Color.DarkGreen);
    }

    // ==================== TAB 6: DATA RECOVERY (FILE CARVER) ====================
    private void BuildTab6_DataRecovery()
    {
        var tab = new TabPage("Data Recovery (File Carver)");
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 38, BackColor = Color.FromArgb(241, 245, 249), Padding = new Padding(4) };

        bar.Controls.Add(new Label { Text = "Scan Limit (MB):", AutoSize = true, Padding = new Padding(0, 6, 2, 0) });
        _numCarveMaxMb = new NumericUpDown { Minimum = 4, Maximum = 102400, Value = 64, Width = 78 };
        bar.Controls.Add(_numCarveMaxMb);

        var btnScanDrive = MakeActionBtn("▶ Scan Selected Drive", Color.FromArgb(109, 40, 217), Color.White, 150);
        btnScanDrive.Click += async (_, _) => { _carveImageFilePath = null; await RunFileCarvingAsync(); };

        var btnScanImg = MakeActionBtn("Scan .img File...", Color.FromArgb(30, 64, 175), Color.White, 125);
        btnScanImg.Click += async (_, _) =>
        {
            using var ofd = new OpenFileDialog { Filter = "Disk Images (*.img;*.dd;*.bin)|*.img;*.dd;*.bin|All Files|*.*" };
            if (ofd.ShowDialog(this) == DialogResult.OK)
            {
                _carveImageFilePath = ofd.FileName;
                await RunFileCarvingAsync();
            }
        };

        var btnRecover = MakeActionBtn("Recover Checked Files...", Color.FromArgb(21, 128, 61), Color.White, 165);
        btnRecover.Click += (_, _) => RecoverSelectedFiles();

        _lblCarveStatus = new Label { AutoSize = true, Font = new Font("Consolas", 8.8f, FontStyle.Bold), ForeColor = Color.Navy, Padding = new Padding(10, 6, 0, 0), Text = "Supports JPG, PNG, PDF, ZIP/Office, GIF, MP4, SQLite signature carving." };
        bar.Controls.AddRange(new Control[] { btnScanDrive, btnScanImg, btnRecover, _lblCarveStatus });

        _dgvCarved = CreateStyledGrid();
        var chkCol = new DataGridViewCheckBoxColumn { HeaderText = "Recover", Width = 62 };
        _dgvCarved.Columns.Add(chkCol);
        _dgvCarved.Columns.Add("Id", "#");
        _dgvCarved.Columns.Add("Type", "Detected File Type");
        _dgvCarved.Columns.Add("Lba", "Start LBA");
        _dgvCarved.Columns.Add("Offset", "Byte Offset");
        _dgvCarved.Columns.Add("Size", "Est. Size");
        _dgvCarved.Columns.Add("Hdr", "Signature Header");
        _dgvCarved.ReadOnly = false;
        for (int i = 1; i < _dgvCarved.Columns.Count; i++) _dgvCarved.Columns[i].ReadOnly = true;

        tab.Controls.Add(_dgvCarved);
        tab.Controls.Add(bar);
        _tabMain.TabPages.Add(tab);
    }

    private async Task RunFileCarvingAsync()
    {
        if (_carveImageFilePath == null && _currentDrive == null) return;
        _carvedFiles.Clear();
        _dgvCarved.Rows.Clear();

        long maxBytes = (long)_numCarveMaxMb.Value * 1024L * 1024L;
        string sourceLabel = _carveImageFilePath ?? _currentDrive!.Model;
        StartTrackedTask($"Data Recovery Carving ({sourceLabel})");
        var token = _activeOpCts!.Token;

        await Task.Run(() =>
        {
            const int chunkSize = 256 * 1024; // 256 KB
            byte[] buf = new byte[chunkSize];
            long offset = 0;
            int foundId = 0;

            if (_carveImageFilePath != null)
            {
                using var fs = new FileStream(_carveImageFilePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                long limit = Math.Min(fs.Length, maxBytes);
                while (offset < limit && !token.IsCancellationRequested)
                {
                    int read = fs.Read(buf, 0, (int)Math.Min(chunkSize, limit - offset));
                    if (read <= 0) break;
                    ScanBufferForSignatures(buf, read, offset, ref foundId);
                    offset += read;
                    _activeCurrentLba = offset / 512;
                    int pct = (int)Math.Clamp((offset * 100L) / Math.Max(1, limit), 0, 100);
                    BeginInvoke(() => { _prgGlobal.Value = pct; _lblCarveStatus.Text = $"Scanned {PartitionDecoder.FormatBytes(offset)} — Found {_carvedFiles.Count} file(s)"; });
                }
            }
            else
            {
                var drive = _currentDrive!;
                int bps = drive.BytesPerSector > 0 ? drive.BytesPerSector : 512;
                using var rawHandle = drive.IsDemoDrive ? null : Win32DiskApi.OpenRawHandleForBulkRead(drive, out _);
                long limit = Math.Min(drive.CapacityBytes, maxBytes);
                int secPerChunk = chunkSize / bps;

                while (offset < limit && !token.IsCancellationRequested)
                {
                    long lba = offset / bps;
                    int readBytes;
                    if (drive.IsDemoDrive || rawHandle == null)
                    {
                        buf = DemoLabProvider.ReadDemoSectors(drive, lba, secPerChunk, out _, out _);
                        readBytes = buf.Length;
                    }
                    else
                    {
                        if (!Win32DiskApi.ReadFromHandle(rawHandle, offset, buf, out readBytes, out _, out _))
                        {
                            offset += chunkSize;
                            continue;
                        }
                    }

                    ScanBufferForSignatures(buf, readBytes, offset, ref foundId);
                    offset += readBytes;
                    _activeCurrentLba = offset / bps;
                    int pct = (int)Math.Clamp((offset * 100L) / Math.Max(1, limit), 0, 100);
                    BeginInvoke(() => { _prgGlobal.Value = pct; _lblCarveStatus.Text = $"Scanned {PartitionDecoder.FormatBytes(offset)} — Found {_carvedFiles.Count} file(s)"; });
                }
            }
        }, token);

        FinishTrackedTask("Data Recovery Scan Complete");
        Log($"Data Recovery scan complete on {sourceLabel}: {_carvedFiles.Count} recoverable file signature(s) found.", Color.DarkGreen);
    }

    private void ScanBufferForSignatures(byte[] buf, int length, long baseOffset, ref int foundId)
    {
        // Check sector-aligned boundaries (every 512 bytes) for speed & accuracy
        for (int i = 0; i <= length - 16 && _carvedFiles.Count < 500; i += 512)
        {
            foreach (var sig in FileCarverEngine.Signatures)
            {
                if (FileCarverEngine.MatchAt(buf, i, sig.Header))
                {
                    int est = 65536;
                    if (sig.Footer != null)
                    {
                        int footerEnd = FileCarverEngine.FindFooter(buf, i + sig.Header.Length, sig.Footer);
                        if (footerEnd > i) est = footerEnd - i;
                    }
                    foundId++;
                    var entry = new CarvedFileEntry
                    {
                        Id = foundId,
                        FileType = sig.Name,
                        Extension = sig.Ext,
                        OffsetBytes = baseOffset + i,
                        StartLba = (baseOffset + i) / 512,
                        EstimatedSize = est,
                        HeaderPreview = BitConverter.ToString(buf, i, Math.Min(12, length - i)),
                        Selected = true
                    };
                    _carvedFiles.Add(entry);
                    BeginInvoke(() => _dgvCarved.Rows.Add(true, entry.Id, entry.FileType, entry.StartLba.ToString("N0"), $"0x{entry.OffsetBytes:X}", PartitionDecoder.FormatBytes(entry.EstimatedSize), entry.HeaderPreview));
                    break;
                }
            }
        }
    }

    private void RecoverSelectedFiles()
    {
        if (_carvedFiles.Count == 0) { MessageBox.Show("No files found to recover yet."); return; }
        using var fbd = new FolderBrowserDialog { Description = "Select destination folder (choose a DIFFERENT drive than the damaged source!)" };
        if (fbd.ShowDialog(this) != DialogResult.OK) return;

        int saved = 0;
        for (int i = 0; i < _dgvCarved.Rows.Count && i < _carvedFiles.Count; i++)
        {
            bool isChecked = Convert.ToBoolean(_dgvCarved.Rows[i].Cells[0].Value ?? false);
            if (!isChecked) continue;
            var item = _carvedFiles[i];
            int secCount = Math.Clamp((int)((item.EstimatedSize + 511) / 512), 1, 2048);
            byte[]? raw = null;

            if (_carveImageFilePath != null)
            {
                using var fs = new FileStream(_carveImageFilePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                fs.Seek(item.OffsetBytes, SeekOrigin.Begin);
                raw = new byte[Math.Min(item.EstimatedSize, fs.Length - item.OffsetBytes)];
                fs.ReadExactly(raw, 0, raw.Length);
            }
            else if (_currentDrive != null)
            {
                raw = Win32DiskApi.ReadRawSectors(_currentDrive, item.StartLba, secCount, out _, out _);
            }

            if (raw != null && raw.Length > 0)
            {
                string outFile = Path.Combine(fbd.SelectedPath, $"Recovered_{item.Id:D4}_LBA{item.StartLba}{item.Extension}");
                File.WriteAllBytes(outFile, raw);
                saved++;
            }
        }

        Log($"Recovered {saved} file(s) to {fbd.SelectedPath}", Color.DarkGreen);
        MessageBox.Show($"Successfully recovered {saved} file(s) to:\n{fbd.SelectedPath}", "Data Recovery Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    // ==================== TAB 7: SA / FIRMWARE / ROM & BIOS ====================
    private void BuildTab7_RomAndSa()
    {
        var tab = new TabPage("SA / Firmware / ROM & BIOS");
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 38, BackColor = Color.FromArgb(241, 245, 249), Padding = new Padding(4) };

        var btnOpen = MakeActionBtn("Open PCB ROM / BIOS (.bin)", Color.FromArgb(180, 83, 9), Color.White, 175);
        btnOpen.Click += (_, _) => OpenRomDumpDialog();
        var btnSample = MakeActionBtn("Load Sample WD ROYL ROM", Color.FromArgb(29, 78, 216), Color.White, 170);
        btnSample.Click += (_, _) => LoadSampleRomDump();
        var btnSave = MakeActionBtn("Save Verified Copy...", Color.FromArgb(21, 128, 61), Color.White, 145);
        btnSave.Click += (_, _) => SaveCurrentRomCopy();

        bar.Controls.AddRange(new Control[] { btnOpen, btnSample, btnSave });

        _lblRomSummary = new Label
        {
            Dock = DockStyle.Top,
            Height = 46,
            BackColor = Color.FromArgb(254, 249, 195),
            ForeColor = Color.FromArgb(113, 63, 18),
            Font = new Font("Consolas", 8.6f, FontStyle.Bold),
            Padding = new Padding(8, 4, 8, 4),
            Text = "Open a PCB SPI ROM dump (.bin) or SA module file to inspect headers, checksums, ROYL modules & firmware strings.\nNote: Direct platter SA write requires hardware controllers (PC-3000/MRT) or external SPI/TTL programmers."
        };

        var splitMain = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical, SplitterDistance = 680 };
        var splitLeft = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 210 };

        _dgvRomModules = CreateStyledGrid();
        _dgvRomModules.Columns.Add("ModId", "Module ID");
        _dgvRomModules.Columns.Add("Name", "Module Name");
        _dgvRomModules.Columns.Add("Off", "Offset");
        _dgvRomModules.Columns.Add("Size", "Size (B)");
        _dgvRomModules.Columns.Add("Chk", "Checksum");
        _dgvRomModules.Columns.Add("Crit", "Criticality");

        _dgvSaGuide = CreateStyledGrid();
        _dgvSaGuide.Columns.Add("Id", "SA Reference ID");
        _dgvSaGuide.Columns.Add("Name", "Critical Module / SysFile");
        _dgvSaGuide.Columns.Add("Crit", "Priority");
        _dgvSaGuide.Columns.Add("Desc", "Technician Repair Notes");
        _dgvSaGuide.Columns[3].Width = 360;

        splitLeft.Panel1.Controls.Add(_dgvRomModules);
        splitLeft.Panel2.Controls.Add(_dgvSaGuide);

        var grpStrings = new GroupBox { Text = "Extracted Firmware Strings (ROM ASCII)", Dock = DockStyle.Fill };
        _lstRomStrings = new ListBox { Dock = DockStyle.Fill, Font = new Font("Consolas", 8.5f) };
        grpStrings.Controls.Add(_lstRomStrings);

        splitMain.Panel1.Controls.Add(splitLeft);
        splitMain.Panel2.Controls.Add(grpStrings);

        tab.Controls.Add(splitMain);
        tab.Controls.Add(_lblRomSummary);
        tab.Controls.Add(bar);
        _tabMain.TabPages.Add(tab);

        RefreshSaGuideForCurrentBrand();
    }

    private void OpenRomDumpDialog()
    {
        using var ofd = new OpenFileDialog { Filter = "ROM / BIOS / SA Dump (*.bin;*.rom;*.rpm;*.mod)|*.bin;*.rom;*.rpm;*.mod|All Files|*.*" };
        if (ofd.ShowDialog(this) != DialogResult.OK) return;
        byte[] bytes = File.ReadAllBytes(ofd.FileName);
        DisplayRomAnalysis(RomAndSaAnalyzer.AnalyzeBytes(bytes, ofd.FileName));
    }

    private void LoadSampleRomDump()
    {
        byte[] rom = DemoLabProvider.BuildSampleWdRomDump();
        DisplayRomAnalysis(RomAndSaAnalyzer.AnalyzeBytes(rom, "Sample_WDC_TAHOE2D_256KB.bin"));
    }

    private void DisplayRomAnalysis(RomAnalysisResult res)
    {
        _currentRom = res;
        _lblRomSummary.Text =
            $"File: {Path.GetFileName(res.FilePath)} ({PartitionDecoder.FormatBytes(res.FileSize)}) | Brand: {res.DetectedBrand} | CRC32: {res.Crc32} | Sum16: {res.Checksum16}\n" +
            $"SHA-256: {res.Sha256[..32]}... | FW Hint: {res.FirmwareHint}";

        _dgvRomModules.Rows.Clear();
        foreach (var m in res.Modules)
        {
            int idx = _dgvRomModules.Rows.Add(m.ModuleId, m.Name, $"0x{m.Offset:X6}", m.SizeBytes.ToString("N0"), m.ChecksumStatus, m.Criticality);
            if (m.ChecksumStatus.StartsWith("VALID")) _dgvRomModules.Rows[idx].DefaultCellStyle.BackColor = Color.FromArgb(220, 252, 231);
            else if (m.ChecksumStatus.StartsWith("MISMATCH")) _dgvRomModules.Rows[idx].DefaultCellStyle.BackColor = Color.FromArgb(254, 226, 226);
        }

        _lstRomStrings.Items.Clear();
        foreach (var s in res.ExtractedStrings) _lstRomStrings.Items.Add(s);

        Log($"ROM/BIOS analyzed: {Path.GetFileName(res.FilePath)} ({res.Modules.Count} module entries, CRC32={res.Crc32}).", Color.DarkBlue);
    }

    private void SaveCurrentRomCopy()
    {
        if (_currentRom == null || _currentRom.RawBytes.Length == 0) { MessageBox.Show("Load a ROM dump first."); return; }
        using var sfd = new SaveFileDialog { Filter = "ROM Binary (*.bin)|*.bin", FileName = "ROM_Backup_Verified.bin" };
        if (sfd.ShowDialog(this) == DialogResult.OK)
        {
            File.WriteAllBytes(sfd.FileName, _currentRom.RawBytes);
            Log($"Saved ROM binary copy to {sfd.FileName}", Color.DarkGreen);
        }
    }

    private void RefreshSaGuideForCurrentBrand()
    {
        if (_dgvSaGuide == null) return;
        BrandProfile active = _selectedBrand == BrandProfile.Auto ? (_currentDrive?.Brand ?? BrandProfile.WesternDigital) : _selectedBrand;
        var guide = RomAndSaAnalyzer.GetBrandReferenceGuide(active);
        _dgvSaGuide.Rows.Clear();
        foreach (var g in guide)
            _dgvSaGuide.Rows.Add(g.ModuleId, g.Name, g.Criticality, g.Description);
    }

    // ==================== TAB 8: TTL SERIAL TERMINAL (COM) ====================
    private void BuildTab8_TtlTerminal()
    {
        var tab = new TabPage("TTL Serial Terminal (COM)");
        _serialPort = new Win32SerialPort();
        _serialPort.DataReceived += text => BeginInvoke(() => { _rtbTerminal.AppendText(text); _rtbTerminal.ScrollToCaret(); });
        _serialPort.ErrorOccurred += err => BeginInvoke(() => { _rtbTerminal.AppendText($"\n[COM ERROR] {err}\n"); });

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 38, BackColor = Color.FromArgb(241, 245, 249), Padding = new Padding(4) };
        top.Controls.Add(new Label { Text = "COM Port:", AutoSize = true, Padding = new Padding(0, 6, 2, 0) });
        _cmbComPort = new ComboBox { Width = 90, DropDownStyle = ComboBoxStyle.DropDownList };
        RefreshComPorts();
        top.Controls.Add(_cmbComPort);

        var btnScanCom = MakeActionBtn("Scan", Color.FromArgb(71, 85, 105), Color.White, 55);
        btnScanCom.Click += (_, _) => RefreshComPorts();
        top.Controls.Add(btnScanCom);

        top.Controls.Add(new Label { Text = "Baud:", AutoSize = true, Padding = new Padding(6, 6, 2, 0) });
        _cmbBaud = new ComboBox { Width = 86, DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbBaud.Items.AddRange(new object[] { "9600", "38400", "57600", "115200", "230400", "460800" });
        _cmbBaud.SelectedIndex = 1; // 38400 standard Seagate F3
        top.Controls.Add(_cmbBaud);

        _btnComConnect = MakeActionBtn("Connect COM", Color.FromArgb(21, 128, 61), Color.White, 105);
        _btnComConnect.Click += (_, _) => ToggleComConnection();
        top.Controls.Add(_btnComConnect);

        // Quick Seagate F3 / Diagnostic TTL command buttons
        var cmdBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 34, BackColor = Color.FromArgb(226, 232, 240), Padding = new Padding(4, 3, 4, 3) };
        cmdBar.Controls.Add(new Label { Text = "F3 / TTL Presets:", AutoSize = true, Font = new Font("Segoe UI", 8f, FontStyle.Bold), Padding = new Padding(0, 5, 4, 0) });
        AddTtlPreset(cmdBar, "Ctrl+Z (Prompt)", new byte[] { 0x1A }, false);
        AddTtlPreset(cmdBar, "/T (Level T)", Encoding.ASCII.GetBytes("/T\r\n"), false);
        AddTtlPreset(cmdBar, "/1 (Memory)", Encoding.ASCII.GetBytes("/1\r\n"), false);
        AddTtlPreset(cmdBar, "/2 (Diag)", Encoding.ASCII.GetBytes("/2\r\n"), false);
        AddTtlPreset(cmdBar, "V4 (View G-List)", Encoding.ASCII.GetBytes("V4\r\n"), false);
        AddTtlPreset(cmdBar, "V1 (View P-List)", Encoding.ASCII.GetBytes("V1\r\n"), false);
        AddTtlPreset(cmdBar, "N1 (Clear SMART)", Encoding.ASCII.GetBytes("N1\r\n"), true);
        AddTtlPreset(cmdBar, "m0,2,2,,,,,22 (Regen)", Encoding.ASCII.GetBytes("m0,2,2,,,,,22\r\n"), true);

        _rtbTerminal = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BackColor = Color.FromArgb(10, 15, 24),
            ForeColor = Color.FromArgb(74, 222, 128),
            Font = new Font("Consolas", 10f),
            Text = "=== HDD USB-TTL Serial Diagnostic Terminal (38400 / 115200 8N1) ===\nConnect your USB-TTL adapter (TX/RX/GND) to the drive's diagnostic pins, select COM port, and click Connect.\n\n"
        };

        var sendPanel = new Panel { Dock = DockStyle.Bottom, Height = 34, Padding = new Padding(4) };
        _txtTerminalCmd = new TextBox { Dock = DockStyle.Fill, Font = new Font("Consolas", 9.8f), PlaceholderText = "Enter TTL terminal command (e.g. /T, V4, Ctrl+L) and press Enter..." };
        _txtTerminalCmd.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; SendTerminalInput(); } };
        var btnSend = MakeActionBtn("Send", Color.FromArgb(29, 78, 216), Color.White, 80);
        btnSend.Dock = DockStyle.Right;
        btnSend.Click += (_, _) => SendTerminalInput();
        sendPanel.Controls.Add(_txtTerminalCmd);
        sendPanel.Controls.Add(btnSend);

        tab.Controls.Add(_rtbTerminal);
        tab.Controls.Add(cmdBar);
        tab.Controls.Add(top);
        tab.Controls.Add(sendPanel);
        _tabMain.TabPages.Add(tab);
    }

    private void RefreshComPorts()
    {
        _cmbComPort.Items.Clear();
        var ports = Win32SerialPort.EnumerateComPorts();
        if (ports.Count == 0) _cmbComPort.Items.Add("COM1");
        else foreach (var p in ports) _cmbComPort.Items.Add(p);
        _cmbComPort.SelectedIndex = 0;
    }

    private void ToggleComConnection()
    {
        if (_serialPort == null) return;
        if (_serialPort.IsOpen)
        {
            _serialPort.Close();
            _btnComConnect.Text = "Connect COM";
            _btnComConnect.BackColor = Color.FromArgb(21, 128, 61);
            _rtbTerminal.AppendText("\n[DISCONNECTED]\n");
            return;
        }

        string port = _cmbComPort.SelectedItem?.ToString() ?? "COM1";
        int baud = int.Parse(_cmbBaud.SelectedItem?.ToString() ?? "38400");
        if (_serialPort.Open(port, baud, out string err))
        {
            _btnComConnect.Text = "Disconnect";
            _btnComConnect.BackColor = Color.FromArgb(185, 28, 28);
            _rtbTerminal.AppendText($"\n[CONNECTED to {port} @ {baud} 8N1]\n");
            Log($"TTL Serial Terminal connected to {port} @ {baud} baud.", Color.DarkGreen);
        }
        else
        {
            _rtbTerminal.AppendText($"\n[CONNECT FAILED] {err}\n");
            Log(err, Color.DarkRed);
        }
    }

    private void AddTtlPreset(FlowLayoutPanel panel, string label, byte[] payload, bool dangerous)
    {
        var btn = MakeActionBtn(label, dangerous ? Color.FromArgb(185, 28, 28) : Color.FromArgb(30, 41, 59), Color.White, Math.Max(78, label.Length * 7 + 16));
        btn.Click += (_, _) =>
        {
            if (dangerous && MessageBox.Show($"Send service command '{label}' over TTL terminal?\nEnsure drive firmware/ROM is backed up first.", "Confirm Service Command", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;

            if (_serialPort != null && _serialPort.IsOpen)
            {
                if (_serialPort.WriteBytes(payload, out string err))
                    _rtbTerminal.AppendText($"> {label}\n");
                else
                    _rtbTerminal.AppendText($"[TX ERR] {err}\n");
            }
            else
            {
                _rtbTerminal.AppendText($"[OFFLINE PREVIEW] Would transmit: {label} ({BitConverter.ToString(payload)})\n");
            }
        };
        panel.Controls.Add(btn);
    }

    private void SendTerminalInput()
    {
        string cmd = _txtTerminalCmd.Text;
        if (string.IsNullOrEmpty(cmd)) return;
        _txtTerminalCmd.Clear();
        if (_serialPort != null && _serialPort.IsOpen)
        {
            _serialPort.WriteLine(cmd, out string err);
            _rtbTerminal.AppendText($"> {cmd}\n");
            if (!string.IsNullOrEmpty(err)) _rtbTerminal.AppendText($"[TX ERR] {err}\n");
        }
        else
        {
            _rtbTerminal.AppendText($"[NOT CONNECTED] Connect a COM port before sending '{cmd}'.\n");
        }
    }

    // ==================== TAB 9: FORMAT & LOW-LEVEL WIPE ====================
    private void BuildTab9_LowLevelWipe()
    {
        var tab = new TabPage("Format & Low-Level Wipe");
        var pnl = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16), BackColor = Color.FromArgb(248, 250, 252) };

        _lblWipeWarning = new Label
        {
            Location = new Point(16, 14),
            Size = new Size(880, 48),
            BackColor = Color.FromArgb(254, 226, 226),
            ForeColor = Color.FromArgb(153, 27, 27),
            Font = new Font("Segoe UI", 9.2f, FontStyle.Bold),
            Padding = new Padding(10, 6, 10, 6),
            Text = "WARNING: Low-Level Zero-Fill / Pattern Wipe permanently destroys all data in the chosen LBA range.\nSafety Lock: The active Windows OS boot drive is automatically blocked from destructive writes."
        };

        var lblMode = new Label { Text = "Wipe Operation Mode:", Location = new Point(16, 82), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
        _cmbWipeMode = new ComboBox { Location = new Point(190, 78), Width = 340, DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbWipeMode.Items.AddRange(new object[]
        {
            "Zero-Fill (0x00) — Standard Low-Level Wipe",
            "Pattern-Fill (0x55 / 0xAA) — Sector Refresh Test",
            "Quick MBR / GPT Header Clear (First 2048 Sectors)"
        });
        _cmbWipeMode.SelectedIndex = 0;

        var lblS = new Label { Text = "Start LBA:", Location = new Point(16, 120), AutoSize = true };
        _numWipeStart = new NumericUpDown { Location = new Point(190, 117), Width = 150, Maximum = 100_000_000_000, Value = 0 };
        var lblC = new Label { Text = "Sector Count:", Location = new Point(360, 120), AutoSize = true };
        _numWipeCount = new NumericUpDown { Location = new Point(460, 117), Width = 150, Maximum = 100_000_000_000, Value = 2048 };

        var btnExec = MakeActionBtn("Execute Low-Level Wipe", Color.FromArgb(185, 28, 28), Color.White, 190);
        btnExec.Height = 34;
        btnExec.Location = new Point(16, 165);
        btnExec.Click += async (_, _) => await RunLowLevelWipeAsync();

        var btnStop = MakeActionBtn("■ Abort Wipe", Color.FromArgb(51, 65, 85), Color.White, 120);
        btnStop.Height = 34;
        btnStop.Location = new Point(220, 165);
        btnStop.Click += (_, _) => CancelActiveOperation();

        _prgWipe = new ProgressBar { Location = new Point(16, 215), Size = new Size(760, 22) };
        _lblWipeStatus = new Label { Location = new Point(16, 248), AutoSize = true, Font = new Font("Consolas", 9.5f, FontStyle.Bold), ForeColor = Color.Navy, Text = "Status: Idle" };

        pnl.Controls.AddRange(new Control[] { _lblWipeWarning, lblMode, _cmbWipeMode, lblS, _numWipeStart, lblC, _numWipeCount, btnExec, btnStop, _prgWipe, _lblWipeStatus });
        tab.Controls.Add(pnl);
        _tabMain.TabPages.Add(tab);
    }

    private async Task RunLowLevelWipeAsync()
    {
        if (_currentDrive == null) return;
        var drive = _currentDrive;

        if (drive.IsSystemDrive)
        {
            MessageBox.Show($"SAFETY BLOCKED:\n{drive.Model} ({drive.DriveLetters}) hosts your active Windows operating system and cannot be wiped.", "OS Drive Protected", MessageBoxButtons.OK, MessageBoxIcon.Stop);
            return;
        }

        long startLba = (long)_numWipeStart.Value;
        long secCount = _cmbWipeMode.SelectedIndex == 2 ? 2048 : (long)_numWipeCount.Value;
        byte pattern = _cmbWipeMode.SelectedIndex == 1 ? (byte)0x55 : (byte)0x00;

        var confirm = MessageBox.Show(
            $"PERMANENT DATA ERASURE CONFIRMATION\n\nTarget: {drive.DisplayName}\nMode: {_cmbWipeMode.SelectedItem}\nRange: LBA {startLba:N0} ({secCount:N0} sectors)\n\nProceed?",
            "Confirm Low-Level Wipe",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2);

        if (confirm != DialogResult.Yes) return;

        StartTrackedTask($"Low-Level Wipe ({drive.Model})");
        var token = _activeOpCts!.Token;
        int bps = drive.BytesPerSector > 0 ? drive.BytesPerSector : 512;
        const int chunkSec = 128;
        byte[] writeBuf = new byte[chunkSec * bps];
        if (pattern != 0) Array.Fill(writeBuf, pattern);

        long writtenSec = 0;
        await Task.Run(() =>
        {
            int openErr = 0;
            using var handle = drive.IsDemoDrive ? null : Win32DiskApi.OpenRawHandleForBulkWrite(drive, out openErr);
            if (!drive.IsDemoDrive && handle == null)
            {
                BeginInvoke(() => _lblWipeStatus.Text = $"ERROR: Cannot open {drive.DevicePath} for raw write (Win32 Error {openErr}). Dismount volumes / run as Admin.");
                return;
            }

            long remaining = secCount;
            long curLba = startLba;
            while (remaining > 0 && !token.IsCancellationRequested)
            {
                int batch = (int)Math.Min(chunkSec, remaining);
                byte[] buf = batch == chunkSec ? writeBuf : new byte[batch * bps];
                if (pattern != 0 && batch != chunkSec) Array.Fill(buf, pattern);

                if (drive.IsDemoDrive || handle == null)
                {
                    Thread.Sleep(5);
                }
                else
                {
                    if (!Win32DiskApi.WriteToHandle(handle, curLba * bps, buf, out _, out int wErr))
                    {
                        _activeErrorCount++;
                        Log($"Write error at LBA {curLba:N0} (Win32 Error {wErr})", Color.DarkRed);
                        break;
                    }
                }

                curLba += batch;
                remaining -= batch;
                writtenSec += batch;
                _activeCurrentLba = curLba;

                int pct = (int)Math.Clamp((writtenSec * 100L) / Math.Max(1, secCount), 0, 100);
                BeginInvoke(() =>
                {
                    _prgWipe.Value = pct;
                    _prgGlobal.Value = pct;
                    _lblWipeStatus.Text = $"Wiped {writtenSec:N0} / {secCount:N0} sectors ({pct}%) {(drive.IsDemoDrive ? "[DEMO]" : "")}";
                });
            }
            if (handle != null) Win32DiskApi.FlushHandle(handle);
        }, token);

        FinishTrackedTask(token.IsCancellationRequested ? "Wipe Aborted" : "Low-Level Wipe Complete", _activeErrorCount > 0);
        Log($"Low-Level Wipe finished on {drive.Model}: {writtenSec:N0} sectors written.", Color.DarkGreen);
    }

    private void UpdateScanAndWipeBounds()
    {
        if (_currentDrive == null) return;
        long cap = Math.Max(2048, _currentDrive.TotalSectors);
        if (_numScanEnd != null) _numScanEnd.Value = Math.Min(cap, 262144);
        if (_numImgEnd != null) _numImgEnd.Value = Math.Min(cap, 131072);
    }

    private static DataGridView CreateStyledGrid() => new()
    {
        Dock = DockStyle.Fill,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        ReadOnly = true,
        RowHeadersVisible = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells,
        BackgroundColor = Color.White,
        BorderStyle = BorderStyle.FixedSingle,
        Font = new Font("Consolas", 8.8f),
        AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle { BackColor = Color.FromArgb(245, 248, 252) }
    };
}
