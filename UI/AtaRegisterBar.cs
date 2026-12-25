using System.Drawing;
using System.Windows.Forms;
using HDDRepairTool.Core;

namespace HDDRepairTool.UI;

/// <summary>
/// Classic PC-3000 / WDR / MRT style ATA Status &amp; Error Register LED strip.
/// </summary>
public sealed class AtaRegisterBar : Panel
{
    private readonly Dictionary<string, Label> _leds = new();

    public AtaRegisterBar()
    {
        Height = 28;
        Dock = DockStyle.Bottom;
        BackColor = Color.FromArgb(228, 232, 240);
        BorderStyle = BorderStyle.FixedSingle;
        Padding = new Padding(4, 3, 4, 3);

        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = Padding.Empty
        };

        AddGroup(flow, new[] { "BUF", "PWD", "SMART" });
        AddSpacer(flow, 18);
        AddGroup(flow, new[] { "BSY", "DRDY", "DF/SE", "DSC", "DRQ", "ERR", "BBK" });
        AddSpacer(flow, 18);
        AddGroup(flow, new[] { "IDNF", "ABRT", "TONF", "ANMF" });

        Controls.Add(flow);
        UpdateRegisters(AtaRegisters.ReadyIdle());
    }

    private void AddGroup(FlowLayoutPanel parent, string[] labels)
    {
        foreach (string text in labels)
        {
            var lbl = new Label
            {
                Text = text,
                Width = text.Length >= 5 ? 52 : 42,
                Height = 20,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
                BorderStyle = BorderStyle.FixedSingle,
                Margin = new Padding(1, 0, 1, 0),
                BackColor = Color.FromArgb(236, 240, 246),
                ForeColor = Color.FromArgb(75, 85, 100)
            };
            _leds[text] = lbl;
            parent.Controls.Add(lbl);
        }
    }

    private static void AddSpacer(FlowLayoutPanel parent, int width)
    {
        parent.Controls.Add(new Panel { Width = width, Height = 18, Margin = Padding.Empty });
    }

    public void UpdateRegisters(AtaRegisters regs)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => UpdateRegisters(regs));
            return;
        }

        SetLed("BUF", regs.BufferReady, Color.FromArgb(56, 189, 248), Color.Black);
        SetLed("PWD", regs.PasswordLocked, Color.FromArgb(245, 158, 11), Color.Black);
        SetLed("SMART", regs.SmartActive, Color.FromArgb(14, 165, 233), Color.White);

        SetLed("BSY", regs.BSY, Color.FromArgb(220, 38, 38), Color.White);
        SetLed("DRDY", regs.DRDY, Color.FromArgb(34, 197, 94), Color.Black);
        SetLed("DF/SE", regs.DF_SE, Color.FromArgb(239, 68, 68), Color.White);
        SetLed("DSC", regs.DSC, Color.FromArgb(34, 197, 94), Color.Black);
        SetLed("DRQ", regs.DRQ, Color.FromArgb(250, 204, 21), Color.Black);
        SetLed("ERR", regs.ERR, Color.FromArgb(220, 38, 38), Color.White);
        SetLed("BBK", regs.BBK, Color.FromArgb(185, 28, 28), Color.White);

        SetLed("IDNF", regs.IDNF, Color.FromArgb(220, 38, 38), Color.White);
        SetLed("ABRT", regs.ABRT, Color.FromArgb(220, 38, 38), Color.White);
        SetLed("TONF", regs.TONF, Color.FromArgb(220, 38, 38), Color.White);
        SetLed("ANMF", regs.ANMF, Color.FromArgb(220, 38, 38), Color.White);
    }

    private void SetLed(string key, bool active, Color activeBack, Color activeFore)
    {
        if (!_leds.TryGetValue(key, out var lbl)) return;
        lbl.BackColor = active ? activeBack : Color.FromArgb(236, 240, 246);
        lbl.ForeColor = active ? activeFore : Color.FromArgb(95, 108, 128);
    }
}
