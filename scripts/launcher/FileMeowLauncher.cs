using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

internal static class FileMeowLauncher
{
    private static string Quote(string value)
    {
        return "\"" + (value ?? string.Empty).Replace("\"", "\\\"") + "\"";
    }

    [STAThread]
    private static void Main(string[] args)
    {
        try
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            string appExe = Path.Combine(dir, "FileMeowApp.exe");
            if (!File.Exists(appExe))
            {
                MessageBox.Show("FileMeowApp.exe 不存在，请确认整个 FileMeow 文件夹完整。", "FileMeow 启动失败",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            string userData = Path.Combine(dir, "userdata");
            string temp = Path.Combine(dir, "temp");
            Directory.CreateDirectory(userData);
            Directory.CreateDirectory(temp);

            string extra = string.Empty;
            if (args != null && args.Length > 0)
            {
                var sb = new System.Text.StringBuilder();
                foreach (string arg in args)
                {
                    if (string.IsNullOrEmpty(arg)) continue;
                    sb.Append(' ').Append(Quote(arg));
                }
                extra = sb.ToString();
            }

            var psi = new ProcessStartInfo(appExe)
            {
                WorkingDirectory = dir,
                UseShellExecute = false,
                Arguments = "--no-sandbox" + extra,
            };
            // Portable app: keep every cache/temp file next to the executable so
            // a locked-down TEMP or roaming profile cannot break the renderers.
            psi.EnvironmentVariables["PEEK_USER_DATA_DIR"] = userData;
            psi.EnvironmentVariables["TEMP"] = temp;
            psi.EnvironmentVariables["TMP"] = temp;
            Process.Start(psi);
        }
        catch (Exception ex)
        {
            try
            {
                File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "launcher-error.txt"), ex.ToString());
            }
            catch
            {
                // ignore
            }
            MessageBox.Show(ex.Message, "FileMeow 启动失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
