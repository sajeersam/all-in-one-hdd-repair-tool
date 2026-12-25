using System.Windows.Forms;
using HDDRepairTool.UI;

namespace HDDRepairTool;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.ThreadException += (_, e) =>
            MessageBox.Show($"Unexpected error:\n{e.Exception.Message}", "All-In-One Manual HDD Repair Tool", MessageBoxButtons.OK, MessageBoxIcon.Error);

        Application.Run(new MainForm());
    }
}
