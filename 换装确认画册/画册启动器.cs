using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

internal static class ReviewBookLauncher
{
    [STAThread]
    private static void Main()
    {
        string folder = AppDomain.CurrentDomain.BaseDirectory;
        string python = Path.GetFullPath(Path.Combine(folder, @"..\runtime\python.exe"));
        try
        {
            Process.Start(new ProcessStartInfo(python, "-B \"画册服务.py\" --open") {
                WorkingDirectory = folder, UseShellExecute = false, CreateNoWindow = true
            });
        }
        catch (Exception error)
        {
            MessageBox.Show("无法打开换装画册。\n" + error.Message, "换装画册");
        }
    }
}
