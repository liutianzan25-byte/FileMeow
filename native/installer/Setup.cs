using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class FileMeowNativeSetup
{
    private const string AppName = "FileMeow";
    private const string DisplayVersion = "2.0.0";
    private const string Publisher = "FileMeow";
    private const string UninstallKey =
        @"Software\Microsoft\Windows\CurrentVersion\Uninstall\FileMeow2";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    private static string setupDir;
    private static string installDir;
    private static string logFile;

    private static string ExePath { get { return Path.Combine(installDir, "filemeow.exe"); } }
    private static string UninstallExe { get { return Path.Combine(installDir, "Uninstall.exe"); } }

    [STAThread]
    private static void Main(string[] args)
    {
        setupDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        installDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs", "FileMeow2");
        logFile = Path.Combine(setupDir, "filemeow2-setup.log");
        bool silent = false;
        bool noLaunch = false;
        bool noShortcuts = false;
        bool noRegister = false;
        bool uninstall = false;
        bool explicitDir = false;
        string extractOnly = null;

        foreach (string raw in args)
        {
            string a = raw.Trim();
            if (a.Equals("--silent", StringComparison.OrdinalIgnoreCase)) silent = true;
            else if (a.Equals("--no-launch", StringComparison.OrdinalIgnoreCase)) noLaunch = true;
            else if (a.Equals("--no-shortcuts", StringComparison.OrdinalIgnoreCase)) noShortcuts = true;
            else if (a.Equals("--no-register", StringComparison.OrdinalIgnoreCase)) noRegister = true;
            else if (a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase)
                || a.Equals("/uninstall", StringComparison.OrdinalIgnoreCase)) uninstall = true;
            else if (a.StartsWith("--extract-only=", StringComparison.OrdinalIgnoreCase))
                extractOnly = a.Substring("--extract-only=".Length).Trim('"');
            else if (a.StartsWith("--dir=", StringComparison.OrdinalIgnoreCase))
            {
                installDir = a.Substring("--dir=".Length).Trim('"');
                explicitDir = true;
            }
        }

        if (uninstall)
        {
            setupDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            if (!explicitDir) installDir = setupDir;
        }
        else
            setupDir = ResolveSetupDir();
        Log("args=" + string.Join("|", args) + " installDir=" + installDir);

        try
        {
            if (!string.IsNullOrEmpty(extractOnly)) ExtractOnly(extractOnly);
            else if (uninstall) RunUninstall(silent);
            else RunInstall(silent, noLaunch, noShortcuts, noRegister);
        }
        catch (Exception ex)
        {
            Log("ERROR " + ex);
            if (!silent) MessageBox.Show(ex.Message, "FileMeow 安装/卸载失败",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            Environment.Exit(1);
        }
    }

    private static string ResolveSetupDir()
    {
        if (File.Exists(Path.Combine(setupDir, "payload.zip"))
            || Directory.Exists(Path.Combine(setupDir, "payload")))
            return setupDir;
        try
        {
            Assembly assembly = Assembly.GetExecutingAssembly();
            string[] names = assembly.GetManifestResourceNames();
            Log("resources: " + string.Join(",", names));
            Stream resource = assembly.GetManifestResourceStream("payload.zip");
            if (resource == null) return setupDir;
            string temp = Path.Combine(
                Path.GetTempPath(),
                "FileMeowSetup-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(temp);
            }
            catch
            {
                temp = Path.Combine(
                    setupDir,
                    "payload-embedded-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(temp);
            }
            string target = Path.Combine(temp, "payload.zip");
            using (resource)
            using (FileStream file = File.Create(target))
                resource.CopyTo(file);
            Log("embedded payload extracted to " + temp);
            return temp;
        }
        catch (Exception ex)
        {
            Log("embedded payload extraction failed: " + ex.Message);
            return setupDir;
        }
    }

    private static void ExtractOnly(string target)
    {
        Log("extract-only " + target);
        Directory.CreateDirectory(target);
        ExtractPayload(target);
        Log("extract-only done");
    }

    private static void RunInstall(bool silent, bool noLaunch, bool noShortcuts, bool noRegister)
    {
        Log("install begin dir=" + installDir);
        if (!silent)
        {
            DialogResult answer = MessageBox.Show(
                "将把 FileMeow 2.0.0 安装到：\r\n\r\n" + installDir +
                "\r\n\r\n安装程序会关闭正在运行的 FileMeow 2.0，然后写入程序文件、开始菜单快捷方式，并在“已安装的应用”里注册卸载项。\r\n\r\n不会修改已安装的 FileMeow 1.1.0。",
                "安装 FileMeow 2.0.0", MessageBoxButtons.OKCancel, MessageBoxIcon.Information);
            if (answer != DialogResult.OK) return;
        }

        string payloadZip = Path.Combine(setupDir, "payload.zip");
        string payloadDir = Path.Combine(setupDir, "payload");
        if (!File.Exists(payloadZip) && !Directory.Exists(payloadDir))
            throw new FileNotFoundException("安装包缺少 payload.zip / payload 目录。");

        KillRunningApp();

        string savedUserData = installDir + ".userdata-save";
        try
        {
            if (Directory.Exists(savedUserData)) Directory.Delete(savedUserData, true);
            string oldUserData = Path.Combine(installDir, "userdata");
            if (Directory.Exists(oldUserData))
            {
                Log("preserving userdata");
                Directory.Move(oldUserData, savedUserData);
            }
        }
        catch (Exception ex) { Log("userdata preserve skipped: " + ex.Message); }

        DeleteDirectoryWithRetry(installDir);
        Directory.CreateDirectory(installDir);
        if (File.Exists(payloadZip)) ZipFile.ExtractToDirectory(payloadZip, installDir);
        else CopyDirectory(payloadDir, installDir);
        foreach (string f in Directory.GetFiles(installDir))
            Log("extracted " + Path.GetFileName(f) + " " + new FileInfo(f).Length);

        if (!File.Exists(ExePath))
            throw new InvalidDataException("安装包内容不完整：未找到 filemeow.exe。");

        try
        {
            if (Directory.Exists(savedUserData))
            {
                string restored = Path.Combine(installDir, "userdata");
                if (!Directory.Exists(restored)) Directory.Move(savedUserData, restored);
            }
        }
        catch (Exception ex) { Log("userdata restore skipped: " + ex.Message); }

        try
        {
            Stream uninstaller = Assembly.GetExecutingAssembly()
                .GetManifestResourceStream("Uninstall.exe");
            if (uninstaller != null)
            {
                using (uninstaller)
                using (FileStream file = File.Create(UninstallExe))
                    uninstaller.CopyTo(file);
            }
            else
            {
                string self = Assembly.GetExecutingAssembly().Location;
                if (!string.Equals(Path.GetFullPath(self), Path.GetFullPath(UninstallExe),
                    StringComparison.OrdinalIgnoreCase))
                    File.Copy(self, UninstallExe, true);
            }
        }
        catch (Exception ex) { Log("uninstall copy failed: " + ex.Message); }

        if (!noShortcuts) CreateShortcuts();
        if (!noRegister) RegisterUninstaller();
        Log("done");

        if (!noLaunch) StartApp();
    }

    private static void RunUninstall(bool silent)
    {
        Log("uninstall begin");
        if (!silent)
        {
            DialogResult answer = MessageBox.Show(
                "确定卸载 FileMeow 2.0.0 吗？\r\n\r\n程序文件会被删除；%APPDATA%\\FileMeow2 下的设置/收藏会保留。",
                "卸载 FileMeow 2.0", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return;
        }

        KillRunningApp();
        DeleteShortcuts();
        try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); }
        catch (Exception ex) { Log("registry delete failed: " + ex.Message); }
        try { DeleteDirectoryWithRetry(installDir); }
        catch (Exception ex) { Log("delete partial: " + ex.Message); }
        if (Directory.Exists(installDir)) ScheduleSelfDelete();
        Log("uninstalled");
        if (!silent)
            MessageBox.Show("FileMeow 2.0.0 已卸载。", "FileMeow",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private static void ScheduleSelfDelete()
    {
        try
        {
            ProcessStartInfo info = new ProcessStartInfo(
                "cmd.exe",
                "/c timeout /t 2 >nul & rmdir /s /q \"" + installDir + "\"");
            info.CreateNoWindow = true;
            info.UseShellExecute = false;
            info.WindowStyle = ProcessWindowStyle.Hidden;
            Process.Start(info);
        }
        catch (Exception ex) { Log("self delete failed: " + ex.Message); }
    }

    private static void ExtractPayload(string target)
    {
        string payloadZip = Path.Combine(setupDir, "payload.zip");
        string payloadDir = Path.Combine(setupDir, "payload");
        if (File.Exists(payloadZip)) ZipFile.ExtractToDirectory(payloadZip, target);
        else if (Directory.Exists(payloadDir)) CopyDirectory(payloadDir, target);
        else throw new FileNotFoundException("安装包缺少 payload.zip / payload 目录。");
    }

    private static void StartApp()
    {
        try
        {
            ProcessStartInfo info = new ProcessStartInfo(ExePath);
            info.WorkingDirectory = installDir;
            info.UseShellExecute = true;
            Process.Start(info);
        }
        catch (Exception ex) { Log("launch failed: " + ex.Message); }
    }

    private static void KillRunningApp()
    {
        string prefix = Path.GetFullPath(installDir).TrimEnd('\\') + "\\";
        foreach (Process p in Process.GetProcessesByName("filemeow"))
        {
            try
            {
                string exe = Path.GetFullPath(p.MainModule.FileName);
                if (!exe.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    continue;
                p.Kill();
                p.WaitForExit(3000);
            }
            catch { }
        }
    }

    private static void CreateShortcuts()
    {
        try
        {
            string startMenu = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Programs), "FileMeow 2.0.lnk");
            string desktop = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "FileMeow 2.0.lnk");
            CreateShortcut(startMenu);
            CreateShortcut(desktop);
        }
        catch (Exception ex) { Log("shortcut failed: " + ex.Message); }
    }

    private static void CreateShortcut(string path)
    {
        Type shellType = Type.GetTypeFromProgID("WScript.Shell");
        object shell = Activator.CreateInstance(shellType);
        object shortcut = shellType.InvokeMember("CreateShortcut",
            BindingFlags.InvokeMethod, null, shell, new object[] { path });
        Type shortcutType = shortcut.GetType();
        shortcutType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut,
            new object[] { ExePath });
        shortcutType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut,
            new object[] { installDir });
        shortcutType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut,
            new object[] { ExePath + ",0" });
        shortcutType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut,
            new object[] { "FileMeow 2.0 文件工作台" });
        shortcutType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
    }

    private static void DeleteShortcuts()
    {
        try
        {
            File.Delete(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Programs), "FileMeow 2.0.lnk"));
            File.Delete(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "FileMeow 2.0.lnk"));
        }
        catch { }
    }

    private static void RegisterUninstaller()
    {
        try
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(UninstallKey))
            {
                key.SetValue("DisplayName", "FileMeow 2.0.0");
                key.SetValue("DisplayVersion", DisplayVersion);
                key.SetValue("Publisher", Publisher);
                key.SetValue("InstallLocation", installDir);
                key.SetValue("DisplayIcon", ExePath + ",0");
                key.SetValue("UninstallString", "\"" + UninstallExe + "\" --uninstall");
                key.SetValue("QuietUninstallString", "\"" + UninstallExe + "\" --uninstall --silent");
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                key.SetValue("EstimatedSize", 0, RegistryValueKind.DWord);
            }
            Log("registered");
        }
        catch (Exception ex) { Log("register failed: " + ex.Message); }
    }

    private static void DeleteDirectoryWithRetry(string dir)
    {
        if (!Directory.Exists(dir)) return;
        for (int i = 0; i < 8; i++)
        {
            try { Directory.Delete(dir, true); return; }
            catch { Thread.Sleep(250); }
        }
        throw new IOException("无法删除目录（可能仍有进程占用）：" + dir);
    }

    private static void CopyDirectory(string source, string target)
    {
        foreach (string dir in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(dir.Replace(source, target));
        foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            File.Copy(file, file.Replace(source, target), true);
    }

    private static void Log(string line)
    {
        try
        {
            File.AppendAllText(logFile,
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + line + "\r\n");
        }
        catch { }
    }
}
