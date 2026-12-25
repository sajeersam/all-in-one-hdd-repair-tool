using System.Diagnostics;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using HDDRepairTool.Core;

namespace HDDRepairTool.UI;

public partial class MainForm : Form
{
    private readonly List<DriveInfoModel> _drives = new();
    private DriveInfoModel? _currentDrive;
    private BrandProfile _selectedBrand = BrandProfile.Auto;
    private CancellationTokenSource? _activeOpCts;
    private readonly Stopwatch _taskTimer = new();
    private readonly System.Windows.Forms.Timer _uiTimer = new() { Interval = 250 };
    private string _activeTaskName = "Idle";
    private long _activeCurrentLba = 0;
    private int _activeErrorCount = 0;

    // Top controls
    private ComboBox _cmbDrives = null!;
    private ComboBox _cmbBrand = null!;
    private CheckBox _chkDemoMode = null!;
    private Label _lblAdminBadge = null!;

    // Main center tabs
    private TabControl _tabMain = null!;
    private RichTextBox _rtbLog = null!;

    // Bottom info panel
    private Label _lblInfoVendor = null!;
    private Label _lblInfoCodeName = null!;
    private Label _lblInfoModel = null!;
    private Label _lblInfoFirmware = null!;
    private Label _lblInfoSerial = null!;
    private Label _lblInfoCapacity = null!;
    private Label _lblTaskName = null!;
    private Label _lblTaskElapsed = null!;
    private Label _lblTaskLba = null!;
    private Label _lblTaskErrors = null!;
    private ProgressBar _prgGlobal = null!;
    private Label _lblStatusHealth = null!;
    private Label _lblStatusTemp = null!;
    private Label _lblStatusPoh = null!;
    private Label _lblStatusMode = null!;
    private AtaRegisterBar _ataBar = null!;

    public MainForm()
    {
        Text = "All-In-One Manual HDD Repair Tool v1.0 — Professional Hard Disk Diagnostics, Imaging & Recovery Suite";
        Size = new Size(1340, 840);
        MinimumSize = new Size(1120, 720);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(236, 240, 246);
        Font = new Font("Segoe UI", 8.8f);

        try
        {
            string icoPath = Path.Combine(AppContext.BaseDirectory, "app.ico");
            if (File.Exists(icoPath)) Icon = new Icon(icoPath);
        }
        catch { }

        BuildShellLayout();
        BuildAllFeatureTabs();

        _uiTimer.Tick += (_, _) => UpdateTaskStatusTick();
        _uiTimer.Start();

        Load += (_, _) => InitializeDrivesOnStartup();
        FormClosing += (_, _) =>
        {
            CancelActiveOperation();
            _serialPort?.Dispose();
        };
    }

    private void BuildShellLayout()
    {
        // 1. Menu Strip (matching classic PC-3000 / WDR workstation style)
        var menu = new MenuStrip
        {
            BackColor = Color.FromArgb(245, 247, 251),
            Font = new Font("Segoe UI", 8.8f)
        };

        var mFile = new ToolStripMenuItem("File");
        mFile.DropDownItems.Add("Refresh Physical Drives", null, (_, _) => RefreshDriveList());
        mFile.DropDownItems.Add("Export Console Log...", null, (_, _) => ExportLogToFile());
        mFile.DropDownItems.Add(new ToolStripSeparator());
        mFile.DropDownItems.Add("Exit", null, (_, _) => Close());

        var mDrive = new ToolStripMenuItem("Drive");
        mDrive.DropDownItems.Add("ATA IDENTIFY DEVICE (0xEC)", null, (_, _) => RunIdentify());
        mDrive.DropDownItems.Add("Read S.M.A.R.T. Attributes", null, (_, _) => { _tabMain.SelectedIndex = 1; LoadSmartData(); });
        mDrive.DropDownItems.Add("Standby Immediate / Park Heads (0xE0)", null, (_, _) => RunStandby());
        mDrive.DropDownItems.Add(new ToolStripSeparator());
        mDrive.DropDownItems.Add("LBA ↔ CHS Calculator...", null, (_, _) => ShowLbaChsDialog());

        var mDiag = new ToolStripMenuItem("Diagnostics");
        mDiag.DropDownItems.Add("Surface Scan & Bad Sector Map", null, (_, _) => _tabMain.SelectedIndex = 2);
        mDiag.DropDownItems.Add("Run SMART Short Self-Test", null, (_, _) => RunSelfTest(0x01));
        mDiag.DropDownItems.Add("Run SMART Extended Self-Test", null, (_, _) => RunSelfTest(0x02));
        mDiag.DropDownItems.Add("Abort SMART Self-Test", null, (_, _) => RunSelfTest(0x7F));

        var mSa = new ToolStripMenuItem("SA & Firmware");
        mSa.DropDownItems.Add("Open PCB ROM / BIOS Dump (.bin)...", null, (_, _) => { _tabMain.SelectedIndex = 6; OpenRomDumpDialog(); });
        mSa.DropDownItems.Add("Load Sample WD ROYL ROM Dump", null, (_, _) => { _tabMain.SelectedIndex = 6; LoadSampleRomDump(); });
        mSa.DropDownItems.Add("Open TTL Serial Terminal (COM)", null, (_, _) => _tabMain.SelectedIndex = 7);

        var mTools = new ToolStripMenuItem("Tools");
        mTools.DropDownItems.Add("Hex Editor / Raw Sector Viewer", null, (_, _) => _tabMain.SelectedIndex = 3);
        mTools.DropDownItems.Add("HDD Image / Clone / Backup", null, (_, _) => _tabMain.SelectedIndex = 4);
        mTools.DropDownItems.Add("Data Recovery (File Carver)", null, (_, _) => _tabMain.SelectedIndex = 5);
        mTools.DropDownItems.Add("Format & Low-Level Wipe", null, (_, _) => _tabMain.SelectedIndex = 8);

        var mHelp = new ToolStripMenuItem("Help");
        mHelp.DropDownItems.Add("Hardware Capabilities & Safety Guide", null, (_, _) => ShowAboutDialog());

        menu.Items.AddRange(new ToolStripItem[] { mFile, mDrive, mDiag, mSa, mTools, mHelp });
        MainMenuStrip = menu;

        // 2. Top Dual-Row Hardware Control Bar
        var topContainer = new Panel
        {
            Dock = DockStyle.Top,
            Height = 76,
            BackColor = Color.FromArgb(224, 231, 241),
            BorderStyle = BorderStyle.FixedSingle,
            Padding = new Padding(6, 4, 6, 4)
        };

        // Row 1: Drive Selector + Brand Selector + Demo Mode + Admin Status
        var row1 = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 32,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false
        };

        row1.Controls.Add(new Label { Text = "Target Drive:", AutoSize = true, Font = new Font("Segoe UI", 8.8f, FontStyle.Bold), Padding = new Padding(0, 5, 4, 0) });

        _cmbDrives = new ComboBox
        {
            Width = 450,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = new Font("Consolas", 8.8f)
        };
        _cmbDrives.SelectedIndexChanged += (_, _) => OnSelectedDriveChanged();
        row1.Controls.Add(_cmbDrives);

        var btnRefresh = MakeActionBtn("Refresh", Color.FromArgb(30, 64, 175), Color.White, 74);
        btnRefresh.Click += (_, _) => RefreshDriveList();
        row1.Controls.Add(btnRefresh);

        row1.Controls.Add(new Label { Text = "  Brand Profile:", AutoSize = true, Font = new Font("Segoe UI", 8.8f, FontStyle.Bold), Padding = new Padding(6, 5, 4, 0) });
        _cmbBrand = new ComboBox
        {
            Width = 150,
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        _cmbBrand.Items.AddRange(new object[] { "Auto-Detect", "Western Digital", "Seagate", "Toshiba", "Hitachi / HGST" });
        _cmbBrand.SelectedIndex = 0;
        _cmbBrand.SelectedIndexChanged += (_, _) =>
        {
            _selectedBrand = _cmbBrand.SelectedIndex switch
            {
                1 => BrandProfile.WesternDigital,
                2 => BrandProfile.Seagate,
                3 => BrandProfile.Toshiba,
                4 => BrandProfile.HitachiHGST,
                _ => BrandProfile.Auto
            };
            RefreshSaGuideForCurrentBrand();
        };
        row1.Controls.Add(_cmbBrand);

        _chkDemoMode = new CheckBox
        {
            Text = "Lab Demo Drives",
            AutoSize = true,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(146, 64, 14),
            Padding = new Padding(10, 4, 4, 0)
        };
        _chkDemoMode.CheckedChanged += (_, _) => RefreshDriveList();
        row1.Controls.Add(_chkDemoMode);

        bool isAdmin = Win32DiskApi.IsAdministrator();
        _lblAdminBadge = new Label
        {
            Text = isAdmin ? " ADMIN / RAW I/O READY " : " STANDARD USER (RUN AS ADMIN) ",
            AutoSize = true,
            BackColor = isAdmin ? Color.FromArgb(22, 163, 74) : Color.FromArgb(217, 119, 6),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 8f, FontStyle.Bold),
            Padding = new Padding(4, 3, 4, 3),
            Margin = new Padding(10, 3, 0, 0)
        };
        row1.Controls.Add(_lblAdminBadge);

        // Row 2: Classic Colored Action Toolbar (matching poster screenshot)
        var row2 = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 32,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false
        };

        AddToolbarBtn(row2, "OFF / Standby", Color.FromArgb(185, 28, 28), Color.White, (_, _) => RunStandby());
        AddToolbarBtn(row2, "Identify (0xEC)", Color.FromArgb(29, 78, 216), Color.White, (_, _) => RunIdentify());
        AddToolbarBtn(row2, "S.M.A.R.T.", Color.FromArgb(15, 118, 110), Color.White, (_, _) => { _tabMain.SelectedIndex = 1; LoadSmartData(); });
        AddToolbarBtn(row2, "Surface Scan", Color.FromArgb(21, 128, 61), Color.White, (_, _) => _tabMain.SelectedIndex = 2);
        AddToolbarBtn(row2, "HEX EDIT", Color.FromArgb(51, 65, 85), Color.FromArgb(254, 240, 138), (_, _) => { _tabMain.SelectedIndex = 3; LoadHexSector(0); });
        AddToolbarBtn(row2, "Disk Image", Color.FromArgb(30, 64, 175), Color.White, (_, _) => _tabMain.SelectedIndex = 4);
        AddToolbarBtn(row2, "Data Recovery", Color.FromArgb(109, 40, 217), Color.White, (_, _) => _tabMain.SelectedIndex = 5);
        AddToolbarBtn(row2, "ROM / SA", Color.FromArgb(180, 83, 9), Color.White, (_, _) => _tabMain.SelectedIndex = 6);
        AddToolbarBtn(row2, "TTL Terminal", Color.FromArgb(15, 23, 42), Color.FromArgb(74, 222, 128), (_, _) => _tabMain.SelectedIndex = 7);
        AddToolbarBtn(row2, "Low-Level Wipe", Color.FromArgb(153, 27, 27), Color.FromArgb(254, 226, 226), (_, _) => _tabMain.SelectedIndex = 8);
        AddToolbarBtn(row2, "LBA ↔ CHS", Color.FromArgb(71, 85, 105), Color.White, (_, _) => ShowLbaChsDialog());
        AddToolbarBtn(row2, "■ STOP", Color.FromArgb(220, 38, 38), Color.Yellow, (_, _) => CancelActiveOperation());

        topContainer.Controls.Add(row2);
        topContainer.Controls.Add(row1);

        // 3. Bottom Panel (General Info + Task Status + Health Box + ATA Register LED Strip)
        var bottomContainer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 148,
            BackColor = Color.FromArgb(230, 235, 243)
        };

        var bottomGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Padding = new Padding(4, 3, 4, 2)
        };
        bottomGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        bottomGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));
        bottomGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22));

        // Col 0: General Information
        var grpInfo = new GroupBox
        {
            Text = "General Information (ATA Identity)",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
            ForeColor = Color.FromArgb(15, 23, 42)
        };
        var infoTbl = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 6, Padding = new Padding(4, 0, 4, 0) };
        infoTbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 86));
        infoTbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _lblInfoVendor = AddInfoRow(infoTbl, 0, "Vendor:", "-");
        _lblInfoCodeName = AddInfoRow(infoTbl, 1, "Family/Code:", "-");
        _lblInfoModel = AddInfoRow(infoTbl, 2, "Model:", "-");
        _lblInfoFirmware = AddInfoRow(infoTbl, 3, "Firmware:", "-");
        _lblInfoSerial = AddInfoRow(infoTbl, 4, "Serial:", "-");
        _lblInfoCapacity = AddInfoRow(infoTbl, 5, "Capacity:", "-");
        grpInfo.Controls.Add(infoTbl);

        // Col 1: Active Task & Timer
        var grpTask = new GroupBox
        {
            Text = "Task Progress & Real-Time Telemetry",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
            ForeColor = Color.FromArgb(15, 23, 42)
        };
        var taskTbl = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 5, Padding = new Padding(6, 2, 6, 2) };
        taskTbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 88));
        taskTbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _lblTaskName = AddInfoRow(taskTbl, 0, "Operation:", "Idle");
        _lblTaskElapsed = AddInfoRow(taskTbl, 1, "Elapsed:", "00:00:00");
        _lblTaskLba = AddInfoRow(taskTbl, 2, "Current LBA:", "0");
        _lblTaskErrors = AddInfoRow(taskTbl, 3, "Errors/Bad:", "0");
        _prgGlobal = new ProgressBar { Dock = DockStyle.Fill, Height = 16, Style = ProgressBarStyle.Continuous };
        taskTbl.Controls.Add(_prgGlobal, 0, 4);
        taskTbl.SetColumnSpan(_prgGlobal, 2);
        grpTask.Controls.Add(taskTbl);

        // Col 2: Drive Status Box (green/amber/red lab panel like screenshot right-bottom)
        var grpStatus = new GroupBox
        {
            Text = "Drive Status",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
            ForeColor = Color.FromArgb(15, 23, 42)
        };
        var stTbl = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(4, 2, 4, 2) };
        _lblStatusHealth = MakeStatusPill("Health: Ready", Color.FromArgb(22, 163, 74), Color.White);
        _lblStatusTemp = MakeStatusPill("Temp: -- °C", Color.FromArgb(30, 64, 175), Color.White);
        _lblStatusPoh = MakeStatusPill("POH: -- hrs", Color.FromArgb(51, 65, 85), Color.White);
        _lblStatusMode = MakeStatusPill("Mode: SATA/ATA", Color.FromArgb(15, 118, 110), Color.White);
        stTbl.Controls.Add(_lblStatusHealth, 0, 0);
        stTbl.Controls.Add(_lblStatusTemp, 0, 1);
        stTbl.Controls.Add(_lblStatusPoh, 0, 2);
        stTbl.Controls.Add(_lblStatusMode, 0, 3);
        grpStatus.Controls.Add(stTbl);

        bottomGrid.Controls.Add(grpInfo, 0, 0);
        bottomGrid.Controls.Add(grpTask, 1, 0);
        bottomGrid.Controls.Add(grpStatus, 2, 0);

        _ataBar = new AtaRegisterBar();
        bottomContainer.Controls.Add(bottomGrid);
        bottomContainer.Controls.Add(_ataBar);

        // 4. Right Quick Operations Sidebar (matching the monitor screenshot's right column!)
        var rightSidebar = new Panel
        {
            Dock = DockStyle.Right,
            Width = 178,
            BackColor = Color.FromArgb(226, 232, 240),
            BorderStyle = BorderStyle.FixedSingle,
            Padding = new Padding(5)
        };

        var sideScroll = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true
        };

        var grpFlash = new GroupBox
        {
            Text = "Flash / PCB ROM",
            Width = 160,
            Height = 114,
            Font = new Font("Segoe UI", 8f, FontStyle.Bold),
            ForeColor = Color.FromArgb(124, 45, 18)
        };
        var flFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(3) };
        flFlow.Controls.Add(MakeSideBtn("Open ROM .bin", (_, _) => { _tabMain.SelectedIndex = 6; OpenRomDumpDialog(); }));
        flFlow.Controls.Add(MakeSideBtn("Sample WD ROM", (_, _) => { _tabMain.SelectedIndex = 6; LoadSampleRomDump(); }));
        flFlow.Controls.Add(MakeSideBtn("SA Module Guide", (_, _) => _tabMain.SelectedIndex = 6));
        grpFlash.Controls.Add(flFlow);
        sideScroll.Controls.Add(grpFlash);

        var grpOps = new GroupBox
        {
            Text = "Quick Lab Actions",
            Width = 160,
            Height = 365,
            Font = new Font("Segoe UI", 8f, FontStyle.Bold),
            ForeColor = Color.FromArgb(30, 58, 138)
        };
        var opsFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(3) };
        opsFlow.Controls.Add(MakeSideBtn("Identify Drive (EC)", (_, _) => RunIdentify()));
        opsFlow.Controls.Add(MakeSideBtn("Read S.M.A.R.T.", (_, _) => { _tabMain.SelectedIndex = 1; LoadSmartData(); }));
        opsFlow.Controls.Add(MakeSideBtn("Short Self-Test", (_, _) => RunSelfTest(0x01)));
        opsFlow.Controls.Add(MakeSideBtn("Extended Self-Test", (_, _) => RunSelfTest(0x02)));
        opsFlow.Controls.Add(MakeSideBtn("SCAN User Area", (_, _) => _tabMain.SelectedIndex = 2));
        opsFlow.Controls.Add(MakeSideBtn("Inspect Sector 0", (_, _) => { _tabMain.SelectedIndex = 3; LoadHexSector(0); }));
        opsFlow.Controls.Add(MakeSideBtn("Decode MBR / GPT", (_, _) => { _tabMain.SelectedIndex = 3; LoadHexSector(0); }));
        opsFlow.Controls.Add(MakeSideBtn("Disk Image / Clone", (_, _) => _tabMain.SelectedIndex = 4));
        opsFlow.Controls.Add(MakeSideBtn("File Carver Recovery", (_, _) => _tabMain.SelectedIndex = 5));
        opsFlow.Controls.Add(MakeSideBtn("TTL COM Terminal", (_, _) => _tabMain.SelectedIndex = 7));
        opsFlow.Controls.Add(MakeSideBtn("Low-Level Zero Fill", (_, _) => _tabMain.SelectedIndex = 8));
        opsFlow.Controls.Add(MakeSideBtn("LBA ↔ CHS Calc", (_, _) => ShowLbaChsDialog()));
        grpOps.Controls.Add(opsFlow);
        sideScroll.Controls.Add(grpOps);

        rightSidebar.Controls.Add(sideScroll);

        // 5. Center Tab Control
        _tabMain = new TabControl
        {
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
            Padding = new Point(10, 4)
        };

        // Add in reverse docking order for WinForms layout priority
        Controls.Add(_tabMain);
        Controls.Add(rightSidebar);
        Controls.Add(bottomContainer);
        Controls.Add(topContainer);
        Controls.Add(menu);
    }

    private Button MakeActionBtn(string text, Color back, Color fore, int width) => new()
    {
        Text = text,
        Width = width,
        Height = 25,
        FlatStyle = FlatStyle.Flat,
        BackColor = back,
        ForeColor = fore,
        Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
        Cursor = Cursors.Hand,
        Margin = new Padding(2, 2, 2, 2)
    };

    private void AddToolbarBtn(FlowLayoutPanel panel, string text, Color back, Color fore, EventHandler onClick)
    {
        var btn = MakeActionBtn(text, back, fore, Math.Max(78, text.Length * 7 + 22));
        btn.FlatAppearance.BorderColor = Color.FromArgb(30, 41, 59);
        btn.Click += onClick;
        panel.Controls.Add(btn);
    }

    private Button MakeSideBtn(string text, EventHandler onClick)
    {
        var btn = new Button
        {
            Text = text,
            Width = 144,
            Height = 24,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(248, 250, 252),
            ForeColor = Color.FromArgb(15, 23, 42),
            Font = new Font("Segoe UI", 8f, FontStyle.Regular),
            TextAlign = ContentAlignment.MiddleLeft,
            Cursor = Cursors.Hand,
            Margin = new Padding(1, 2, 1, 2)
        };
        btn.FlatAppearance.BorderColor = Color.FromArgb(148, 163, 184);
        btn.Click += onClick;
        return btn;
    }

    private static Label AddInfoRow(TableLayoutPanel tbl, int row, string caption, string initialValue)
    {
        tbl.Controls.Add(new Label
        {
            Text = caption,
            AutoSize = true,
            Font = new Font("Segoe UI", 8f, FontStyle.Bold),
            ForeColor = Color.FromArgb(51, 65, 85),
            Anchor = AnchorStyles.Left
        }, 0, row);

        var val = new Label
        {
            Text = initialValue,
            AutoSize = true,
            Font = new Font("Consolas", 8.6f, FontStyle.Bold),
            ForeColor = Color.FromArgb(15, 23, 42),
            Anchor = AnchorStyles.Left
        };
        tbl.Controls.Add(val, 1, row);
        return val;
    }

    private static Label MakeStatusPill(string text, Color back, Color fore) => new()
    {
        Text = text,
        Dock = DockStyle.Fill,
        BackColor = back,
        ForeColor = fore,
        Font = new Font("Consolas", 8.2f, FontStyle.Bold),
        TextAlign = ContentAlignment.MiddleLeft,
        Padding = new Padding(6, 0, 4, 0),
        Margin = new Padding(1, 1, 1, 1)
    };

    private void InitializeDrivesOnStartup()
    {
        Log("All-In-One Manual HDD Repair Tool v1.0 initialized.", Color.DarkBlue);
        Log($"OS: {Environment.OSVersion} | 64-bit: {Environment.Is64BitProcess} | Admin: {Win32DiskApi.IsAdministrator()}", Color.DarkSlateGray);
        RefreshDriveList();
    }

    private void RefreshDriveList()
    {
        _drives.Clear();
        _cmbDrives.Items.Clear();

        var physical = Win32DiskApi.EnumeratePhysicalDrives();
        _drives.AddRange(physical);

        if (_chkDemoMode.Checked || _drives.Count == 0)
        {
            if (_drives.Count == 0 && !_chkDemoMode.Checked)
            {
                Log("No accessible raw physical drives detected (or non-Admin). Enabling Lab Demo Drives for safe inspection.", Color.DarkOrange);
            }
            _drives.AddRange(DemoLabProvider.GetDemoDrives());
        }

        foreach (var d in _drives)
            _cmbDrives.Items.Add(d);

        if (_cmbDrives.Items.Count > 0)
            _cmbDrives.SelectedIndex = 0;

        Log($"Drive scan complete: {physical.Count} physical drive(s) detected, {_drives.Count} total selectable.", Color.DarkGreen);
    }

    private void OnSelectedDriveChanged()
    {
        _currentDrive = _cmbDrives.SelectedItem as DriveInfoModel;
        if (_currentDrive == null) return;

        UpdateDriveInfoPanel(_currentDrive);
        _ataBar.UpdateRegisters(AtaRegisters.ReadyIdle(_currentDrive.SmartEnabled, _currentDrive.SecurityLocked));
        Log($"Selected {_currentDrive.DisplayName} | FW: {_currentDrive.Firmware} | SN: {_currentDrive.Serial}", Color.DarkBlue);
        RefreshSaGuideForCurrentBrand();
        UpdateScanAndWipeBounds();
    }

    private void UpdateDriveInfoPanel(DriveInfoModel d)
    {
        _lblInfoVendor.Text = d.Vendor;
        _lblInfoCodeName.Text = d.CodeName;
        _lblInfoModel.Text = d.Model;
        _lblInfoFirmware.Text = d.Firmware;
        _lblInfoSerial.Text = d.Serial;
        _lblInfoCapacity.Text = $"{d.CapacityFormatted} ({d.TotalSectors:N0} LBAs × {d.BytesPerSector}B)";

        _lblStatusHealth.Text = $"Health: {d.HealthSummary}";
        _lblStatusHealth.BackColor = d.HealthSummary.Contains("CRITICAL") ? Color.FromArgb(185, 28, 28)
                                   : d.HealthSummary.Contains("CAUTION") ? Color.FromArgb(217, 119, 6)
                                   : Color.FromArgb(22, 163, 74);
        _lblStatusTemp.Text = d.TemperatureC.HasValue ? $"Temp: {d.TemperatureC} °C" : "Temp: -- °C";
        _lblStatusPoh.Text = d.PowerOnHours.HasValue ? $"POH: {d.PowerOnHours:N0} hrs" : "POH: -- hrs";
        _lblStatusMode.Text = d.IsDemoDrive ? "Mode: LAB DEMO" : (d.IsSystemDrive ? "Mode: OS-PROTECTED" : $"Mode: {d.TransferMode}");
        _lblStatusMode.BackColor = d.IsSystemDrive ? Color.FromArgb(180, 83, 9) : Color.FromArgb(15, 118, 110);
    }

    private void RunIdentify()
    {
        if (_currentDrive == null) return;
        _ataBar.UpdateRegisters(AtaRegisters.Busy());
        bool ok = Win32DiskApi.IdentifyDrive(_currentDrive, out var regs, out string msg);
        _ataBar.UpdateRegisters(regs);
        UpdateDriveInfoPanel(_currentDrive);
        Log(msg, ok ? Color.DarkBlue : Color.DarkOrange);
    }

    private void RunStandby()
    {
        if (_currentDrive == null) return;
        if (_currentDrive.IsSystemDrive)
        {
            MessageBox.Show("Standby Immediate is blocked on the Windows OS boot drive for safety.", "OS Drive Protection", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        bool ok = Win32DiskApi.SendStandbyImmediate(_currentDrive, out var regs, out string msg);
        _ataBar.UpdateRegisters(regs);
        Log(msg, ok ? Color.DarkGreen : Color.DarkRed);
    }

    private void RunSelfTest(byte subCmd)
    {
        if (_currentDrive == null) return;
        bool ok = Win32DiskApi.ExecuteSmartSelfTest(_currentDrive, subCmd, out var regs, out string msg);
        _ataBar.UpdateRegisters(regs);
        Log(msg, ok ? Color.DarkGreen : Color.DarkRed);
    }

    private void ShowLbaChsDialog()
    {
        using var dlg = new LbaChsDialog(_currentDrive?.Heads ?? 255, _currentDrive?.SectorsPerTrack ?? 63);
        dlg.ShowDialog(this);
    }

    private void StartTrackedTask(string taskName)
    {
        CancelActiveOperation();
        _activeOpCts = new CancellationTokenSource();
        _activeTaskName = taskName;
        _activeCurrentLba = 0;
        _activeErrorCount = 0;
        _taskTimer.Restart();
        _prgGlobal.Value = 0;
        _ataBar.UpdateRegisters(AtaRegisters.Busy());
    }

    private void FinishTrackedTask(string summary, bool hadErrors = false)
    {
        if (InvokeRequired) { BeginInvoke(() => FinishTrackedTask(summary, hadErrors)); return; }
        _taskTimer.Stop();
        _activeTaskName = summary;
        _ataBar.UpdateRegisters(hadErrors ? AtaRegisters.CommandError(0x40) : AtaRegisters.ReadyIdle(_currentDrive?.SmartEnabled ?? true, _currentDrive?.SecurityLocked ?? false));
        UpdateTaskStatusTick();
    }

    private void CancelActiveOperation()
    {
        if (_activeOpCts != null && !_activeOpCts.IsCancellationRequested)
        {
            _activeOpCts.Cancel();
            Log("STOP requested — halting active disk operation safely...", Color.DarkRed);
        }
    }

    private void UpdateTaskStatusTick()
    {
        _lblTaskName.Text = _activeTaskName;
        _lblTaskElapsed.Text = _taskTimer.Elapsed.ToString(@"hh\:mm\:ss");
        _lblTaskLba.Text = _activeCurrentLba.ToString("N0");
        _lblTaskErrors.Text = _activeErrorCount.ToString("N0");
    }

    public void Log(string message, Color? color = null)
    {
        if (_rtbLog == null) return;
        if (InvokeRequired)
        {
            BeginInvoke(() => Log(message, color));
            return;
        }
        _rtbLog.SelectionStart = _rtbLog.TextLength;
        _rtbLog.SelectionLength = 0;
        _rtbLog.SelectionColor = color ?? Color.FromArgb(15, 23, 120);
        _rtbLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
        _rtbLog.ScrollToCaret();
    }

    private void ExportLogToFile()
    {
        using var sfd = new SaveFileDialog { Filter = "Text Log (*.txt)|*.txt", FileName = $"HDDRepairLog_{DateTime.Now:yyyyMMdd_HHmmss}.txt" };
        if (sfd.ShowDialog(this) == DialogResult.OK)
        {
            File.WriteAllText(sfd.FileName, _rtbLog.Text, Encoding.UTF8);
            Log($"Console log saved to {sfd.FileName}", Color.DarkGreen);
        }
    }

    private void ShowAboutDialog()
    {
        MessageBox.Show(
            "All-In-One Manual HDD Repair Tool v1.0 (x64)\n\n" +
            "Real Windows Hardware Capabilities (Administrator Mode):\n" +
            "• Direct Win32 PhysicalDrive enumeration, ATA IDENTIFY (0xEC) & SAT-16 USB-SATA bridge support\n" +
            "• Live S.M.A.R.T. Attribute monitoring & Short/Extended Self-Test execution\n" +
            "• Victoria/MHDD-style Surface Scan with real latency grid & bad sector logging\n" +
            "• Raw LBA Hex Sector Viewer & MBR/GPT/NTFS Partition Decoder\n" +
            "• Sector-by-Sector Disk Imaging / Cloning with bad-sector retry/skip\n" +
            "• Raw Data Recovery File Signature Carver (JPG, PNG, PDF, ZIP, MP4, GIF, SQLite)\n" +
            "• PCB ROM / BIOS .bin Inspector, Checksum Verifier & WD ROYL SA Module Parser\n" +
            "• Real COM Port USB-TTL Serial Terminal (Seagate F3 / Toshiba / WD diagnostics)\n" +
            "• Safe Low-Level Zero-Fill / Pattern Wipe with Windows OS-Drive Lockout\n\n" +
            "Note on Vendor Service Area (SA) Modifications:\n" +
            "Direct platter-level SA firmware writing / head cutting / ARCO calibration requires\n" +
            "dedicated hardware controllers (e.g. PC-3000 / MRT) or external SPI/TTL programmers.\n" +
            "Use the TTL Terminal & ROM Analyzer tabs safely with proper backups.",
            "About All-In-One Manual HDD Repair Tool",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }
}
