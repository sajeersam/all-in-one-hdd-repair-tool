using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace HDDRepairTool.Core;

/// <summary>
/// Pure Win32 API Serial / USB-TTL Terminal driver (no external NuGet dependency).
/// Supports COM1..COM64 at standard HDD diagnostic baud rates (38400, 115200, etc.).
/// </summary>
public sealed class Win32SerialPort : IDisposable
{
    private const uint GENERIC_READ = 0x80000000;
    private const uint GENERIC_WRITE = 0x40000000;
    private const uint OPEN_EXISTING = 3;
    private const uint PURGE_TXABORT = 0x0001;
    private const uint PURGE_RXABORT = 0x0002;
    private const uint PURGE_TXCLEAR = 0x0004;
    private const uint PURGE_RXCLEAR = 0x0008;

    [StructLayout(LayoutKind.Sequential)]
    private struct DCB
    {
        public uint DCBlength;
        public uint BaudRate;
        public uint Flags;
        public ushort wReserved;
        public ushort XonLim;
        public ushort XoffLim;
        public byte ByteSize;
        public byte Parity;
        public byte StopBits;
        public byte XonChar;
        public byte XoffChar;
        public byte ErrorChar;
        public byte EofChar;
        public byte EvtChar;
        public ushort wReserved1;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct COMMTIMEOUTS
    {
        public uint ReadIntervalTimeout;
        public uint ReadTotalTimeoutMultiplier;
        public uint ReadTotalTimeoutConstant;
        public uint WriteTotalTimeoutMultiplier;
        public uint WriteTotalTimeoutConstant;
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle CreateFileW(
        string lpFileName, uint dwDesiredAccess, uint dwShareMode,
        IntPtr lpSecurityAttributes, uint dwCreationDisposition,
        uint dwFlagsAndAttributes, IntPtr hTemplateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetCommState(SafeFileHandle hFile, ref DCB lpDCB);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetCommState(SafeFileHandle hFile, ref DCB lpDCB);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetCommTimeouts(SafeFileHandle hFile, ref COMMTIMEOUTS lpCommTimeouts);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool PurgeComm(SafeFileHandle hFile, uint dwFlags);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool ReadFile(SafeFileHandle hFile, [Out] byte[] lpBuffer, int nNumberOfBytesToRead, out int lpNumberOfBytesRead, IntPtr lpOverlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool WriteFile(SafeFileHandle hFile, [In] byte[] lpBuffer, int nNumberOfBytesToWrite, out int lpNumberOfBytesWritten, IntPtr lpOverlapped);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern uint QueryDosDeviceW(string lpDeviceName, StringBuilder lpTargetPath, uint ucchMax);

    private SafeFileHandle? _handle;
    private CancellationTokenSource? _cts;
    private Task? _readTask;

    public bool IsOpen => _handle != null && !_handle.IsInvalid && !_handle.IsClosed;
    public string PortName { get; private set; } = "";
    public int BaudRate { get; private set; } = 38400;

    public event Action<string>? DataReceived;
    public event Action<string>? ErrorOccurred;

    public static List<string> EnumerateComPorts()
    {
        var ports = new List<string>();
        if (!Win32DiskApi.IsRunningOnWindows) return ports;

        var sb = new StringBuilder(1024);
        for (int i = 1; i <= 64; i++)
        {
            string name = $"COM{i}";
            sb.Clear();
            if (QueryDosDeviceW(name, sb, (uint)sb.Capacity) > 0)
            {
                ports.Add(name);
            }
        }
        return ports;
    }

    public bool Open(string portName, int baudRate, out string error)
    {
        Close();
        error = "";
        if (!Win32DiskApi.IsRunningOnWindows)
        {
            error = "Serial COM ports require Windows.";
            return false;
        }

        string path = $@"\\.\{portName}";
        var handle = CreateFileW(path, GENERIC_READ | GENERIC_WRITE, 0, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            error = $"Cannot open {portName} (Win32 Error {Marshal.GetLastWin32Error()}). Check USB-TTL adapter & port availability.";
            handle.Dispose();
            return false;
        }

        var dcb = new DCB { DCBlength = (uint)Marshal.SizeOf<DCB>() };
        if (!GetCommState(handle, ref dcb))
        {
            error = $"GetCommState failed on {portName} (Error {Marshal.GetLastWin32Error()}).";
            handle.Dispose();
            return false;
        }

        dcb.BaudRate = (uint)baudRate;
        dcb.ByteSize = 8;
        dcb.Parity = 0;   // NOPARITY
        dcb.StopBits = 0; // ONESTOPBIT
        dcb.Flags = 0x0001; // fBinary = 1

        if (!SetCommState(handle, ref dcb))
        {
            error = $"SetCommState failed on {portName} at {baudRate} baud (Error {Marshal.GetLastWin32Error()}).";
            handle.Dispose();
            return false;
        }

        var timeouts = new COMMTIMEOUTS
        {
            ReadIntervalTimeout = 30,
            ReadTotalTimeoutMultiplier = 0,
            ReadTotalTimeoutConstant = 80,
            WriteTotalTimeoutMultiplier = 10,
            WriteTotalTimeoutConstant = 500
        };
        SetCommTimeouts(handle, ref timeouts);
        PurgeComm(handle, PURGE_RXCLEAR | PURGE_TXCLEAR);

        _handle = handle;
        PortName = portName;
        BaudRate = baudRate;

        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _readTask = Task.Run(() => ReadLoop(token), token);
        return true;
    }

    private void ReadLoop(CancellationToken token)
    {
        byte[] buf = new byte[1024];
        while (!token.IsCancellationRequested && IsOpen)
        {
            try
            {
                if (_handle != null && ReadFile(_handle, buf, buf.Length, out int read, IntPtr.Zero))
                {
                    if (read > 0)
                    {
                        string text = Encoding.ASCII.GetString(buf, 0, read);
                        DataReceived?.Invoke(text);
                    }
                }
                else
                {
                    int err = Marshal.GetLastWin32Error();
                    if (err != 0 && !token.IsCancellationRequested)
                    {
                        ErrorOccurred?.Invoke($"COM Read Error {err}");
                        Thread.Sleep(250);
                    }
                }
            }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                    ErrorOccurred?.Invoke(ex.Message);
                break;
            }
        }
    }

    public bool WriteBytes(byte[] data, out string error)
    {
        error = "";
        if (!IsOpen || _handle == null)
        {
            error = "COM port is not connected.";
            return false;
        }
        if (!WriteFile(_handle, data, data.Length, out int written, IntPtr.Zero) || written != data.Length)
        {
            error = $"COM Write failed (Win32 Error {Marshal.GetLastWin32Error()}).";
            return false;
        }
        return true;
    }

    public bool WriteLine(string line, out string error)
    {
        return WriteBytes(Encoding.ASCII.GetBytes(line + "\r\n"), out error);
    }

    public void Close()
    {
        try
        {
            _cts?.Cancel();
            if (_handle != null && !_handle.IsInvalid)
            {
                PurgeComm(_handle, PURGE_RXABORT | PURGE_TXABORT | PURGE_RXCLEAR | PURGE_TXCLEAR);
                _handle.Dispose();
            }
        }
        catch { }
        finally
        {
            _handle = null;
            _cts?.Dispose();
            _cts = null;
            _readTask = null;
        }
    }

    public void Dispose() => Close();
}
