using System.Drawing;
using System.Windows.Forms;

namespace HDDRepairTool.UI;

public enum SectorBlockState : byte
{
    Unscanned = 0,
    Fast5ms = 1,      // < 5ms
    Good20ms = 2,     // 5 - 20ms
    Normal50ms = 3,   // 20 - 50ms
    Slow200ms = 4,    // 50 - 200ms
    Warn500ms = 5,    // 200 - 500ms
    Critical = 6,     // > 500ms
    BadError = 7      // UNC / Read error
}

/// <summary>
/// Custom double-buffered Victoria/MHDD-style real-time sector surface scan grid.
/// </summary>
public sealed class SurfaceMapControl : Control
{
    private readonly List<SectorBlockState> _blocks = new(8192);
    private readonly object _lock = new();

    public SurfaceMapControl()
    {
        DoubleBuffered = true;
        BackColor = Color.FromArgb(18, 22, 30);
        ResizeRedraw = true;
    }

    public void ClearBlocks()
    {
        lock (_lock)
        {
            _blocks.Clear();
        }
        Invalidate();
    }

    public void AddBlock(SectorBlockState state)
    {
        lock (_lock)
        {
            if (_blocks.Count >= 20000)
                _blocks.RemoveAt(0);
            _blocks.Add(state);
        }
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.Clear(BackColor);

        const int cell = 10;
        const int pad = 2;
        int stride = cell + pad;
        int cols = Math.Max(1, (Width - 8) / stride);
        int maxRows = Math.Max(1, (Height - 8) / stride);
        int maxVisible = cols * maxRows;

        SectorBlockState[] snapshot;
        lock (_lock)
        {
            int start = Math.Max(0, _blocks.Count - maxVisible);
            int count = _blocks.Count - start;
            snapshot = new SectorBlockState[count];
            _blocks.CopyTo(start, snapshot, 0, count);
        }

        if (snapshot.Length == 0)
        {
            using var f = new Font("Consolas", 9.5f);
            using var b = new SolidBrush(Color.FromArgb(130, 148, 175));
            g.DrawString("Surface Scan Grid ready. Press 'Start Scan' to visualize real-time block response latency.", f, b, 12, 12);
            return;
        }

        using var b5 = new SolidBrush(Color.FromArgb(208, 214, 222));
        using var b20 = new SolidBrush(Color.FromArgb(154, 165, 180));
        using var b50 = new SolidBrush(Color.FromArgb(100, 114, 134));
        using var b200 = new SolidBrush(Color.FromArgb(34, 197, 94));
        using var b500 = new SolidBrush(Color.FromArgb(245, 158, 11));
        using var bCrit = new SolidBrush(Color.FromArgb(239, 68, 68));
        using var bErr = new SolidBrush(Color.FromArgb(153, 27, 27));
        using var xPen = new Pen(Color.White, 1.4f);

        for (int i = 0; i < snapshot.Length; i++)
        {
            int col = i % cols;
            int row = i / cols;
            int x = 4 + col * stride;
            int y = 4 + row * stride;

            var state = snapshot[i];
            Brush brush = state switch
            {
                SectorBlockState.Fast5ms => b5,
                SectorBlockState.Good20ms => b20,
                SectorBlockState.Normal50ms => b50,
                SectorBlockState.Slow200ms => b200,
                SectorBlockState.Warn500ms => b500,
                SectorBlockState.Critical => bCrit,
                SectorBlockState.BadError => bErr,
                _ => b50
            };

            g.FillRectangle(brush, x, y, cell, cell);
            if (state == SectorBlockState.BadError)
            {
                g.DrawLine(xPen, x + 2, y + 2, x + cell - 2, y + cell - 2);
                g.DrawLine(xPen, x + cell - 2, y + 2, x + 2, y + cell - 2);
            }
        }
    }
}
