using System.Drawing;
using System.Windows.Forms;
using HDDRepairTool.Core;

namespace HDDRepairTool.UI;

public sealed class LbaChsDialog : Form
{
    private readonly TextBox _txtLba = new() { Text = "2048", Width = 180 };
    private readonly TextBox _txtC = new() { Text = "0", Width = 80 };
    private readonly TextBox _txtH = new() { Text = "32", Width = 60 };
    private readonly TextBox _txtS = new() { Text = "33", Width = 60 };
    private readonly TextBox _txtHeadsGeo = new() { Text = "255", Width = 60 };
    private readonly TextBox _txtSptGeo = new() { Text = "63", Width = 60 };
    private readonly Label _lblSummary = new() { AutoSize = true, Font = new Font("Consolas", 9.5f), ForeColor = Color.Navy };

    public LbaChsDialog(int heads = 255, int spt = 63)
    {
        Text = "LBA ↔ CHS & Byte Offset Calculator";
        Size = new Size(460, 290);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;

        _txtHeadsGeo.Text = heads.ToString();
        _txtSptGeo.Text = spt.ToString();

        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(14),
            ColumnCount = 2,
            RowCount = 6
        };

        panel.Controls.Add(new Label { Text = "Geometry (Heads / SPT):", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        var geoFlow = new FlowLayoutPanel { AutoSize = true };
        geoFlow.Controls.Add(new Label { Text = "H:", AutoSize = true, Padding = new Padding(0, 5, 0, 0) });
        geoFlow.Controls.Add(_txtHeadsGeo);
        geoFlow.Controls.Add(new Label { Text = "SPT:", AutoSize = true, Padding = new Padding(8, 5, 0, 0) });
        geoFlow.Controls.Add(_txtSptGeo);
        panel.Controls.Add(geoFlow, 1, 0);

        panel.Controls.Add(new Label { Text = "LBA Sector (Decimal):", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
        panel.Controls.Add(_txtLba, 1, 1);

        panel.Controls.Add(new Label { Text = "CHS (Cyl / Head / Sec):", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 2);
        var chsFlow = new FlowLayoutPanel { AutoSize = true };
        chsFlow.Controls.Add(_txtC);
        chsFlow.Controls.Add(_txtH);
        chsFlow.Controls.Add(_txtS);
        panel.Controls.Add(chsFlow, 1, 2);

        var btnFlow = new FlowLayoutPanel { AutoSize = true };
        var btnLbaToChs = new Button { Text = "LBA → CHS", Width = 110, Height = 28 };
        var btnChsToLba = new Button { Text = "CHS → LBA", Width = 110, Height = 28 };
        btnLbaToChs.Click += (_, _) => ConvertLbaToChs();
        btnChsToLba.Click += (_, _) => ConvertChsToLba();
        btnFlow.Controls.Add(btnLbaToChs);
        btnFlow.Controls.Add(btnChsToLba);
        panel.Controls.Add(new Label(), 0, 3);
        panel.Controls.Add(btnFlow, 1, 3);

        panel.Controls.Add(_lblSummary, 0, 4);
        panel.SetColumnSpan(_lblSummary, 2);

        Controls.Add(panel);
        ConvertLbaToChs();
    }

    private void ConvertLbaToChs()
    {
        if (!long.TryParse(_txtLba.Text.Trim(), out long lba) || lba < 0) return;
        int hGeo = int.TryParse(_txtHeadsGeo.Text, out int h) && h > 0 ? h : 255;
        int sGeo = int.TryParse(_txtSptGeo.Text, out int s) && s > 0 ? s : 63;
        var (c, head, sec) = LbaChsConverter.LbaToChs(lba, hGeo, sGeo);
        _txtC.Text = c.ToString();
        _txtH.Text = head.ToString();
        _txtS.Text = sec.ToString();
        _lblSummary.Text = $"LBA: {lba:N0} (0x{lba:X})\nByte Offset (512B): 0x{lba * 512L:X} ({PartitionDecoder.FormatBytes(lba * 512L)})\nCHS: C={c}, H={head}, S={sec}";
    }

    private void ConvertChsToLba()
    {
        if (!long.TryParse(_txtC.Text.Trim(), out long c) ||
            !int.TryParse(_txtH.Text.Trim(), out int head) ||
            !int.TryParse(_txtS.Text.Trim(), out int sec)) return;
        int hGeo = int.TryParse(_txtHeadsGeo.Text, out int h) && h > 0 ? h : 255;
        int sGeo = int.TryParse(_txtSptGeo.Text, out int s) && s > 0 ? s : 63;
        long lba = LbaChsConverter.ChsToLba(c, head, sec, hGeo, sGeo);
        _txtLba.Text = lba.ToString();
        _lblSummary.Text = $"LBA: {lba:N0} (0x{lba:X})\nByte Offset (512B): 0x{lba * 512L:X} ({PartitionDecoder.FormatBytes(lba * 512L)})\nCHS: C={c}, H={head}, S={sec}";
    }
}
