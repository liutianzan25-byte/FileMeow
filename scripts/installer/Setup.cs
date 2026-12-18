using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class FileMeowSetup
{
    private const string AppName = "FileMeow";
    private const string DisplayVersion = "1.1.2";
    private const string Publisher = "FileMeow";
    private const string ProgId = "FileMeow.Document";
    private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\FileMeow";

    private static readonly string[] Extensions = new string[]
    {
        ".md", ".markdown", ".mdx", ".txt", ".log", ".json", ".jsonc", ".csv", ".tsv",
        ".xlsx", ".xlsm", ".docx", ".pptx", ".pdf", ".html", ".htm", ".css", ".scss", ".less",
        ".js", ".mjs", ".cjs", ".jsx", ".ts", ".tsx", ".py", ".java", ".c", ".h", ".cpp", ".hpp",
        ".cs", ".go", ".rs", ".rb", ".php", ".sh", ".bash", ".ps1", ".bat", ".cmd", ".sql",
        ".xml", ".yaml", ".yml", ".toml", ".ini", ".cfg", ".conf", ".env", ".diff", ".patch",
        ".ipynb", ".zip", ".tar", ".gz", ".tgz"
    };

    /** Script formats Windows (or an installed shell) executes instead of
     *  treating as documents. FileMeow stays selectable in "Open with" for
     *  these types, but is never registered as their default handler and does
     *  not replace their icons: a double click keeps Windows' own behaviour. */
    private static readonly string[] RunExtensions = new string[]
    {
        ".bat", ".cmd", ".ps1", ".sh", ".bash"
    };

    private static bool IsRunExtension(string ext)
    {
        foreach (string candidate in RunExtensions)
        {
            if (string.Equals(candidate, ext, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private static bool Silent
    {
        get
        {
            foreach (string a in Environment.GetCommandLineArgs())
            {
                if (string.Equals(a, "/S", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a, "--silent", StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }
    }

    private static string InstallDir
    {
        get
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs", "FileMeow");
        }
    }

    private static string LauncherPath { get { return Path.Combine(InstallDir, "FileMeow.exe"); } }
    private static string UninstallExePath { get { return Path.Combine(InstallDir, "Uninstall.exe"); } }

    [STAThread]
    private static void Main(string[] args)
    {
        Log("start args=" + string.Join(" ", args) + " silent=" + Silent);
        try
        {
            bool uninstall = false;
            foreach (string a in args)
            {
                if (string.Equals(a, "--uninstall", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a, "/uninstall", StringComparison.OrdinalIgnoreCase)) uninstall = true;
            }
            if (uninstall) RunUninstall();
            else RunInstall();
            Log("done");
        }
        catch (Exception ex)
        {
            Log("ERROR " + ex);
            if (!Silent)
                MessageBox.Show(ex.Message, "FileMeow 安装/卸载失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static void Log(string message)
    {
        string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + message + "\r\n";
        try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "filemeow-setup.log"), line); } catch { }
    }

    /* ------------------------------------------------------------ install */
    private static void RunInstall()
    {
        Log("install begin");
        if (!Silent)
        {
            DialogResult answer = MessageBox.Show(
                "将把 FileMeow 安装到当前用户目录：\r\n\r\n" + InstallDir + "\r\n\r\n" +
                "并让资源管理器为支持的文件类型显示不同的彩色图标；被系统关联到 FileMeow 的文件类型，双击时也会用 FileMeow 打开；" +
                "Windows 用来运行脚本的格式（.bat / .cmd / .ps1 / .sh / .bash）不会被设为默认打开方式，仍可通过右键「打开方式」用 FileMeow 以文字查看；" +
                "右键菜单的「新建」中会加入空白 Word / Excel / PowerPoint / Markdown / 文本文件。\r\n\r\n继续安装？",
                "安装 FileMeow", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return;
        }

        string setupDir = AppDomain.CurrentDomain.BaseDirectory;
        string payload = Path.Combine(setupDir, "payload.zip");
        string payloadDir = Path.Combine(setupDir, "payload");
        Log("payload=" + payload + " exists=" + File.Exists(payload));
        if (!File.Exists(payload) && !Directory.Exists(payloadDir))
            throw new FileNotFoundException("安装包缺少 payload.zip / payload 目录，请重新下载。" );

        Log("closing apps");
        CloseRunningApps();

        // An upgrade must not throw the user's settings, favorites, recents and
        // window state away with the old binaries: the launcher keeps them in
        // <install>\userdata, so move that folder aside while the install
        // directory is rebuilt and put it back afterwards.
        string userData = Path.Combine(InstallDir, "userdata");
        string savedUserData = InstallDir + ".userdata-save";
        bool userDataSaved = false;
        if (Directory.Exists(savedUserData) && !Directory.Exists(userData))
        {
            // a previous install was interrupted after the move: recover it
            try { Directory.Move(savedUserData, userData); Log("recovered leftover userdata"); }
            catch (Exception ex) { Log("userdata recover failed: " + ex.Message); }
        }
        if (Directory.Exists(userData))
        {
            try
            {
                if (Directory.Exists(savedUserData)) Directory.Delete(savedUserData, true);
                Log("preserving userdata -> " + savedUserData);
                Directory.Move(userData, savedUserData);
                userDataSaved = true;
            }
            catch (Exception ex)
            {
                Log("userdata preserve failed: " + ex.Message);
            }
        }

        // fresh install
        Log("cleaning install dir " + InstallDir);
        for (int attempt = 0; attempt < 8; attempt++)
        {
            try
            {
                if (Directory.Exists(InstallDir)) Directory.Delete(InstallDir, true);
                break;
            }
            catch
            {
                Thread.Sleep(400);
            }
        }
        Directory.CreateDirectory(InstallDir);

        Log("extracting payload");
        if (File.Exists(payload)) ZipFile.ExtractToDirectory(payload, InstallDir);
        else CopyDirectory(payloadDir, InstallDir);
        Log("extracted");

        if (!File.Exists(Path.Combine(InstallDir, "FileMeowApp.exe")))
            throw new InvalidDataException("安装包内容不完整：未找到 FileMeowApp.exe。");

        if (userDataSaved && Directory.Exists(savedUserData))
        {
            try
            {
                if (Directory.Exists(userData)) Directory.Delete(userData, true);
                Directory.Move(savedUserData, userData);
                Log("userdata restored");
            }
            catch (Exception ex)
            {
                Log("userdata restore failed: " + ex.Message);
            }
        }

        string self = Process.GetCurrentProcess().MainModule.FileName;
        Log("copy uninstaller from " + self);
        if (!string.Equals(Path.GetFullPath(self), Path.GetFullPath(UninstallExePath), StringComparison.OrdinalIgnoreCase))
            File.Copy(self, UninstallExePath, true);

        Log("creating shortcuts");
        CreateShortcuts();
        Log("registering");
        RegisterApp();
        NotifyShell();
        Log("registered");

        if (!Silent)
        {
            MessageBox.Show(
                "FileMeow 安装完成。\r\n\r\n" +
                "已创建开始菜单快捷方式，并在「打开方式」中注册了 FileMeow。\r\n" +
                "资源管理器里不同文件类型会显示不同的彩色图标；已被系统关联到 FileMeow 的类型双击即可打开；" +
                "脚本类文件（.bat / .cmd / .ps1 / .sh / .bash）保持系统默认的打开方式，仍可在右键「打开方式」里选择 FileMeow 以文字查看；\r\n" +
                "桌面/文件夹右键「新建」可以直接创建空白 Word、Excel、PowerPoint、Markdown 和文本文件。\r\n" +
                "可以在 Windows 设置 → 应用 → 已安装的应用 中找到并卸载它。",
                "安装完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
            try { Process.Start(new ProcessStartInfo(LauncherPath) { WorkingDirectory = InstallDir, UseShellExecute = true }); }
            catch { /* launching is optional */ }
        }
    }

    /* ------------------------------------------------------------ uninstall */
    private static void RunUninstall()
    {
        Log("uninstall begin");
        if (!Silent)
        {
            DialogResult answer = MessageBox.Show(
                "确定要卸载 FileMeow 吗？\r\n\r\n安装目录：" + InstallDir,
                "卸载 FileMeow", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (answer != DialogResult.Yes) return;
        }

        CloseRunningApps();
        DeleteShortcuts();
        UnregisterApp();
        NotifyShell();

        // Delete the directory after this process exits (it lives inside it).
        string cmd = "/c ping 127.0.0.1 -n 3 >nul & rmdir /s /q \"" + InstallDir + "\"";
        try
        {
            ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", cmd);
            psi.WindowStyle = ProcessWindowStyle.Hidden;
            psi.CreateNoWindow = true;
            Process.Start(psi);
        }
        catch { /* best effort */ }

        if (!Silent)
            MessageBox.Show("FileMeow 已卸载。", "卸载完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    /* ------------------------------------------------------------ shortcuts */
    private static void CreateShortcuts()
    {
        string programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        Directory.CreateDirectory(programs);
        CreateShortcut(Path.Combine(programs, "FileMeow.lnk"), LauncherPath, InstallDir, "FileMeow 文件预览器");

        string startMenu = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs");
        if (!string.Equals(programs, startMenu, StringComparison.OrdinalIgnoreCase))
            CreateShortcut(Path.Combine(startMenu, "FileMeow.lnk"), LauncherPath, InstallDir, "FileMeow 文件预览器");
    }

    private static void DeleteShortcuts()
    {
        string[] links = new string[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "FileMeow.lnk"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs", "FileMeow.lnk")
        };
        foreach (string link in links)
        {
            try { if (File.Exists(link)) File.Delete(link); } catch { /* ignore */ }
        }
    }

    private static void CreateShortcut(string linkPath, string target, string workDir, string description)
    {
        try
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return;
            object shell = Activator.CreateInstance(shellType);
            dynamic sc = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { linkPath });
            sc.TargetPath = target;
            sc.WorkingDirectory = workDir;
            sc.Description = description;
            sc.IconLocation = target + ",0";
            sc.Save();
        }
        catch { /* shortcut creation is best-effort */ }
    }

    /* ------------------------------------------------------------ registry */

    private sealed class TypeFamily
    {
        public readonly string ProgId;
        public readonly string TypeName;
        public readonly string Icon;
        public readonly string[] Exts;
        public TypeFamily(string progId, string typeName, string icon, string[] exts)
        {
            ProgId = progId;
            TypeName = typeName;
            Icon = icon;
            Exts = exts;
        }
    }

    private static readonly TypeFamily[] Families = new TypeFamily[]
    {
        new TypeFamily("FileMeow.Word", "FileMeow Word 文档", "word.ico", new string[] { ".docx" }),
        new TypeFamily("FileMeow.Sheet", "FileMeow 表格", "sheet.ico", new string[] { ".xlsx", ".xlsm", ".csv", ".tsv" }),
        new TypeFamily("FileMeow.Slides", "FileMeow 演示文稿", "slides.ico", new string[] { ".pptx" }),
        new TypeFamily("FileMeow.Pdf", "FileMeow PDF 文档", "pdf.ico", new string[] { ".pdf" }),
        new TypeFamily("FileMeow.Markdown", "FileMeow Markdown 文档", "markdown.ico", new string[] { ".md", ".markdown", ".mdx" }),
        new TypeFamily("FileMeow.Text", "FileMeow 文本文件", "text.ico", new string[] { ".txt", ".log" }),
        new TypeFamily("FileMeow.Web", "FileMeow 网页文件", "web.ico", new string[] { ".html", ".htm", ".css", ".scss", ".less" }),
        new TypeFamily("FileMeow.Data", "FileMeow 数据/配置文件", "data.ico", new string[] { ".json", ".jsonc", ".xml", ".yaml", ".yml", ".toml", ".ini", ".cfg", ".conf", ".env", ".diff", ".patch" }),
        new TypeFamily("FileMeow.Code", "FileMeow 源代码", "code.ico", new string[] { ".js", ".mjs", ".cjs", ".jsx", ".ts", ".tsx", ".py", ".java", ".c", ".h", ".cpp", ".hpp", ".cs", ".go", ".rs", ".rb", ".php", ".sh", ".bash", ".ps1", ".bat", ".cmd", ".sql" }),
        new TypeFamily("FileMeow.Notebook", "FileMeow Notebook", "notebook.ico", new string[] { ".ipynb" }),
        new TypeFamily("FileMeow.Archive", "FileMeow 压缩包", "archive.ico", new string[] { ".zip", ".tar", ".gz", ".tgz" })
    };

    private static TypeFamily FamilyOf(string ext)
    {
        foreach (TypeFamily family in Families)
        {
            foreach (string candidate in family.Exts)
            {
                if (string.Equals(candidate, ext, StringComparison.OrdinalIgnoreCase)) return family;
            }
        }
        return null;
    }

    /** Files offered by Explorer's right-click "New" submenu. Office formats
     *  copy a real blank document; Markdown/text are created empty. */
    private sealed class NewFileEntry
    {
        public readonly string Ext;
        public readonly string Template;
        public readonly string ItemName;
        public NewFileEntry(string ext, string template, string itemName)
        {
            Ext = ext;
            Template = template;
            ItemName = itemName;
        }
    }

    private static readonly NewFileEntry[] NewFileEntries = new NewFileEntry[]
    {
        new NewFileEntry(".docx", "blank.docx", "FileMeow Word 文档"),
        new NewFileEntry(".xlsx", "blank.xlsx", "FileMeow Excel 表格"),
        new NewFileEntry(".pptx", "blank.pptx", "FileMeow PowerPoint 演示文稿"),
        new NewFileEntry(".md", null, "FileMeow Markdown 文档"),
        new NewFileEntry(".txt", null, "FileMeow 文本文档"),
    };

    private static string TemplateDir { get { return Path.Combine(InstallDir, "resources", "app", "templates"); } }

    private static string TypeIconPath(string file)
    {
        return Path.Combine(Path.Combine(InstallDir, "icons"), file);
    }

    /** Windows 10/11 stores the previous default app in a protected UserChoice
     *  key; clearing this user's FileExts entry lets HKCU\\Software\\Classes\\<ext>
     *  (set below) drive both the default handler and the Explorer icon. */
    private static void ClearUserChoice(string ext)
    {
        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(
                @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\" + ext, false);
        }
        catch (Exception ex)
        {
            Log("FileExts clear failed " + ext + ": " + ex.Message);
        }
    }
    /** Explorer shows an extension's icon through the ProgID its associated app
     *  registered (often an installed Office/ElyOffice icon handler), so the plain
     *  per-extension DefaultIcon is not enough.  For every supported extension we
     *  walk the ProgIDs Windows may use for its icon (extension default, UserChoice,
     *  OpenWithProgids) and override those ProgIDs' per-user DefaultIcon, backing up
     *  the previous value so uninstall can restore it. */
    private static void OverrideTypeIcons()
    {
        System.Collections.Generic.Dictionary<string, string> seen =
            new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        RegistryKey backup = null;
        try { backup = Registry.CurrentUser.CreateSubKey(@"Software\FileMeow\IconBackup"); } catch { }

        foreach (string ext in Extensions)
        {
            if (IsRunExtension(ext)) continue;
            TypeFamily family = FamilyOf(ext);
            if (family == null) continue;
            string wanted = TypeIconPath(family.Icon) + ",0";
            System.Collections.Generic.List<string> progIds = new System.Collections.Generic.List<string>();
            try
            {
                using (RegistryKey k = Registry.ClassesRoot.OpenSubKey(ext))
                    if (k != null) progIds.Add(Convert.ToString(k.GetValue("")));
            }
            catch { }
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\" + ext + @"\UserChoice"))
                    if (k != null) progIds.Add(Convert.ToString(k.GetValue("ProgId")));
            }
            catch { }
            try
            {
                using (RegistryKey k = Registry.ClassesRoot.OpenSubKey(ext + @"\OpenWithProgids"))
                    if (k != null) foreach (string name in k.GetValueNames()) progIds.Add(name);
            }
            catch { }

            foreach (string progId in progIds)
            {
                if (string.IsNullOrEmpty(progId)) continue;
                if (progId.StartsWith("FileMeow.", StringComparison.OrdinalIgnoreCase)) continue;
                if (seen.ContainsKey(progId)) continue;
                string current;
                try
                {
                    using (RegistryKey k = Registry.ClassesRoot.OpenSubKey(progId + @"\DefaultIcon"))
                        current = k == null ? null : Convert.ToString(k.GetValue(""));
                }
                catch { continue; }
                if (string.IsNullOrEmpty(current)) continue;
                // A previous FileMeow install already overrode this ProgID, so the
                // merged value is our own icon: recover the real original from the
                // machine-wide registration before recording the backup, otherwise an
                // uninstall would "restore" a FileMeow icon onto a third-party app.
                if (current.StartsWith(InstallDir, StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        using (RegistryKey k = Registry.LocalMachine.OpenSubKey(progId + @"\DefaultIcon"))
                        {
                            string hklm = k == null ? null : Convert.ToString(k.GetValue(""));
                            if (!string.IsNullOrEmpty(hklm)) current = hklm;
                        }
                    }
                    catch { }
                }
                try
                {
                    if (backup != null && (backup.GetValue(progId) == null ||
                        Convert.ToString(backup.GetValue(progId)).StartsWith(InstallDir, StringComparison.OrdinalIgnoreCase)))
                        backup.SetValue(progId, current, RegistryValueKind.String);
                }
                catch { }
                try
                {
                    using (RegistryKey icon = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + progId + @"\DefaultIcon"))
                        icon.SetValue("", wanted, RegistryValueKind.String);
                    seen[progId] = wanted;
                }
                catch (Exception ex) { Log("icon override failed " + progId + ": " + ex.Message); }
            }
        }
        if (backup != null) backup.Close();
    }

    private static void RestoreTypeIcons()
    {
        try
        {
            using (RegistryKey backup = Registry.CurrentUser.OpenSubKey(@"Software\FileMeow\IconBackup"))
            {
                if (backup == null) return;
                foreach (string progId in backup.GetValueNames())
                {
                    string original = Convert.ToString(backup.GetValue(progId));
                    // Never restore a value that still points at FileMeow's own icons
                    // (left behind by a very old install that recorded ours as original).
                    if (!string.IsNullOrEmpty(original) &&
                        original.StartsWith(InstallDir, StringComparison.OrdinalIgnoreCase)) continue;
                    try
                    {
                        using (RegistryKey icon = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + progId + @"\DefaultIcon"))
                        {
                            if (string.IsNullOrEmpty(original)) icon.DeleteValue("", false);
                            else icon.SetValue("", original, RegistryValueKind.String);
                        }
                    }
                    catch { }
                }
            }
        }
        catch { }
    }

    /** Registers the extension "ShellNew" hook so Explorer's New submenu offers
     *  FileMeow blank documents. Office formats point at the shipped blank
     *  templates; Markdown/text use NullFile (a zero-byte file). Existing
     *  third-party entries (e.g. WPS/ElyOffice "new.docx") are backed up and
     *  restored on uninstall instead of being destroyed. */
    private static void RegisterShellNew()
    {
        RegistryKey backup = null;
        try { backup = Registry.CurrentUser.CreateSubKey(@"Software\FileMeow\ShellNewBackup"); } catch { }
        foreach (NewFileEntry entry in NewFileEntries)
        {
            try
            {
                string keyPath = @"Software\Classes\" + entry.Ext + @"\ShellNew";
                using (RegistryKey existing = Registry.CurrentUser.OpenSubKey(keyPath, false))
                {
                    string prevFile = existing == null ? null : Convert.ToString(existing.GetValue("FileName"));
                    bool prevNull = existing != null && existing.GetValue("NullFile") != null;
                    string prevItem = existing == null ? null : Convert.ToString(existing.GetValue("ItemName"));
                    bool ours = (!string.IsNullOrEmpty(prevFile) && prevFile.StartsWith(InstallDir, StringComparison.OrdinalIgnoreCase))
                        || (!string.IsNullOrEmpty(prevItem) && prevItem.StartsWith("FileMeow", StringComparison.OrdinalIgnoreCase));
                    // Back up the true original only on the first install; an upgrade
                    // must not record our own values as the original.
                    if (backup != null && !ours && backup.GetValue(entry.Ext + ".FileName") == null)
                    {
                        backup.SetValue(entry.Ext + ".FileName", prevFile ?? "", RegistryValueKind.String);
                        backup.SetValue(entry.Ext + ".NullFile", prevNull ? "1" : "0", RegistryValueKind.String);
                        backup.SetValue(entry.Ext + ".ItemName", prevItem ?? "", RegistryValueKind.String);
                    }
                }
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(keyPath))
                {
                    k.SetValue("ItemName", entry.ItemName, RegistryValueKind.String);
                    if (entry.Template != null)
                    {
                        string template = Path.Combine(TemplateDir, entry.Template);
                        if (!File.Exists(template))
                        {
                            Log("ShellNew template missing: " + template);
                            continue;
                        }
                        k.SetValue("FileName", template, RegistryValueKind.String);
                        try { k.DeleteValue("NullFile", false); } catch { }
                    }
                    else
                    {
                        k.SetValue("NullFile", "", RegistryValueKind.String);
                        try { k.DeleteValue("FileName", false); } catch { }
                    }
                }
            }
            catch (Exception ex)
            {
                Log("ShellNew registration failed " + entry.Ext + ": " + ex.Message);
            }
        }
        if (backup != null) backup.Close();
    }

    private static void UnregisterShellNew()
    {
        RegistryKey backup = null;
        try { backup = Registry.CurrentUser.OpenSubKey(@"Software\FileMeow\ShellNewBackup"); } catch { }
        foreach (NewFileEntry entry in NewFileEntries)
        {
            try
            {
                string keyPath = @"Software\Classes\" + entry.Ext + @"\ShellNew";
                bool ours = false;
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(keyPath, false))
                {
                    if (k != null)
                    {
                        string template = Convert.ToString(k.GetValue("FileName"));
                        string itemName = Convert.ToString(k.GetValue("ItemName"));
                        ours = (!string.IsNullOrEmpty(template) && template.StartsWith(InstallDir, StringComparison.OrdinalIgnoreCase))
                            || (!string.IsNullOrEmpty(itemName) && itemName.StartsWith("FileMeow", StringComparison.OrdinalIgnoreCase));
                    }
                }
                if (!ours) continue;
                using (RegistryKey extKey = Registry.CurrentUser.OpenSubKey(@"Software\Classes\" + entry.Ext, true))
                {
                    if (extKey != null) extKey.DeleteSubKeyTree("ShellNew", false);
                }
                string prevFile = backup == null ? null : Convert.ToString(backup.GetValue(entry.Ext + ".FileName"));
                string prevNull = backup == null ? null : Convert.ToString(backup.GetValue(entry.Ext + ".NullFile"));
                string prevItem = backup == null ? null : Convert.ToString(backup.GetValue(entry.Ext + ".ItemName"));
                bool hasOriginal = !string.IsNullOrEmpty(prevFile) || prevNull == "1" || !string.IsNullOrEmpty(prevItem);
                if (hasOriginal)
                {
                    using (RegistryKey k = Registry.CurrentUser.CreateSubKey(keyPath))
                    {
                        if (!string.IsNullOrEmpty(prevFile)) k.SetValue("FileName", prevFile, RegistryValueKind.String);
                        if (prevNull == "1") k.SetValue("NullFile", "", RegistryValueKind.String);
                        if (!string.IsNullOrEmpty(prevItem)) k.SetValue("ItemName", prevItem, RegistryValueKind.String);
                    }
                }
            }
            catch { /* best effort */ }
        }
        if (backup != null) backup.Close();
    }

    private static void RegisterApp()
    {
        string command = "\"" + LauncherPath + "\" \"%1\"";

        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(UninstallKey))
        {
            k.SetValue("DisplayName", AppName, RegistryValueKind.String);
            k.SetValue("DisplayVersion", DisplayVersion, RegistryValueKind.String);
            k.SetValue("Publisher", Publisher, RegistryValueKind.String);
            k.SetValue("InstallLocation", InstallDir, RegistryValueKind.String);
            k.SetValue("DisplayIcon", LauncherPath + ",0", RegistryValueKind.String);
            k.SetValue("UninstallString", "\"" + UninstallExePath + "\" --uninstall", RegistryValueKind.String);
            k.SetValue("QuietUninstallString", "\"" + UninstallExePath + "\" --uninstall --silent", RegistryValueKind.String);
            k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"), RegistryValueKind.String);
            k.SetValue("NoModify", 1, RegistryValueKind.DWord);
            k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            k.SetValue("EstimatedSize", DirectorySizeKb(InstallDir), RegistryValueKind.DWord);
        }

        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\Applications\FileMeow.exe"))
        {
            k.SetValue("FriendlyAppName", AppName, RegistryValueKind.String);
            k.SetValue("ApplicationCompany", Publisher, RegistryValueKind.String);
            k.SetValue("ApplicationName", AppName, RegistryValueKind.String);
            k.SetValue("DefaultIcon", LauncherPath + ",0", RegistryValueKind.String);
            using (RegistryKey icon = k.CreateSubKey("DefaultIcon"))
                icon.SetValue("", LauncherPath + ",0", RegistryValueKind.String);
            using (RegistryKey cmd = k.CreateSubKey(@"shell\open\command"))
                cmd.SetValue("", command, RegistryValueKind.String);
        }

        // One ProgID per type family, each with its own colorful icon, so Explorer
        // can tell Word/PPT/Excel/PDF/code/... apart without reading the suffix.
        // The icon MUST live in a DefaultIcon *subkey*: Windows ignores a value named
        // "DefaultIcon" on the ProgID key and falls back to the app's executable icon,
        // which is exactly why every file type showed the FileMeow logo instead of its
        // type icon (UserChoiceLatest/fallback resolves through these ProgIDs).
        foreach (TypeFamily family in Families)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + family.ProgId))
            {
                k.SetValue("", family.TypeName, RegistryValueKind.String);
                k.SetValue("FriendlyTypeName", family.TypeName, RegistryValueKind.String);
                try { k.DeleteValue("DefaultIcon", false); } catch { }
                using (RegistryKey icon = k.CreateSubKey("DefaultIcon"))
                    icon.SetValue("", TypeIconPath(family.Icon) + ",0", RegistryValueKind.String);
                using (RegistryKey cmd = k.CreateSubKey(@"shell\open\command"))
                    cmd.SetValue("", command, RegistryValueKind.String);
            }
        }

        // Keep the generic ProgID as a fallback for older registrations/shortcuts.
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + ProgId))
        {
            k.SetValue("", "FileMeow 文档", RegistryValueKind.String);
            k.SetValue("FriendlyTypeName", "FileMeow 文档", RegistryValueKind.String);
            try { k.DeleteValue("DefaultIcon", false); } catch { }
            using (RegistryKey icon = k.CreateSubKey("DefaultIcon"))
                icon.SetValue("", LauncherPath + ",0", RegistryValueKind.String);
            using (RegistryKey cmd = k.CreateSubKey(@"shell\open\command"))
                cmd.SetValue("", command, RegistryValueKind.String);
        }

        using (RegistryKey supported = Registry.CurrentUser.CreateSubKey(@"Software\Classes\Applications\FileMeow.exe\SupportedTypes"))
        {
            foreach (string ext in Extensions) supported.SetValue(ext, "", RegistryValueKind.String);
        }

        foreach (string ext in Extensions)
        {
            TypeFamily family = FamilyOf(ext);
            string progId = family == null ? ProgId : family.ProgId;
            // Every supported type stays listed under "Open with" (and in the
            // Windows default-apps picker), including the script types below.
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + ext + @"\OpenWithProgids"))
                k.SetValue(progId, "", RegistryValueKind.String);

            // Scripts Windows runs (.bat/.cmd/.ps1/...) must keep their own
            // handler on double click. Do not claim the extension: only the
            // explicit "Open with → FileMeow" path (OpenWithProgids above,
            // Capabilities and SupportedTypes) is registered. This call also
            // undoes the takeover left behind by older FileMeow versions.
            if (IsRunExtension(ext))
            {
                ReleaseRunExtension(ext, progId);
                continue;
            }

            // Explorer resolves a file's icon from the extension's own DefaultIcon
            // (a per-user override is enough and does not change the chosen app). Point
            // it at the type icon so the small/large view shows Word/PPT/Excel/PDF/...
            using (RegistryKey icon = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + ext + @"\DefaultIcon"))
                icon.SetValue("", TypeIconPath(family == null ? "text.ico" : family.Icon) + ",0", RegistryValueKind.String);
            // Windows also resolves the *displayed icon* through the extension's
            // ProgID when UserChoice is missing/broken (e.g. .pptx pointed at an
            // uninstalled Office ProgID); without this, Explorer fell back to the
            // generic FileMeow.Document ProgID and showed the app logo for every type.
            // A real UserChoice still wins for opening, so this only decides the
            // fallback handler/icon.
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\" + ext, true))
                {
                    if (k != null) k.SetValue("", progId, RegistryValueKind.String);
                }
            }
            catch (Exception ex) { Log("extension default failed " + ext + ": " + ex.Message); }
        }

        OverrideTypeIcons();
        RegisterShellNew();

        using (RegistryKey caps = Registry.CurrentUser.CreateSubKey(@"Software\FileMeow\Capabilities"))
        {
            caps.SetValue("ApplicationName", AppName, RegistryValueKind.String);
            caps.SetValue("ApplicationDescription", "FileMeow 文件预览器", RegistryValueKind.String);
            caps.SetValue("ApplicationIcon", LauncherPath + ",0", RegistryValueKind.String);
            using (RegistryKey fa = caps.CreateSubKey("FileAssociations"))
            {
                foreach (string ext in Extensions)
                {
                    TypeFamily family = FamilyOf(ext);
                    fa.SetValue(ext, family == null ? ProgId : family.ProgId, RegistryValueKind.String);
                }
            }
        }

        using (RegistryKey reg = Registry.CurrentUser.CreateSubKey(@"Software\RegisteredApplications"))
            reg.SetValue(AppName, @"Software\FileMeow\Capabilities", RegistryValueKind.String);
    }

    private static bool IsFileMeowProgId(string value)
    {
        if (string.IsNullOrEmpty(value)) return false;
        return string.Equals(value, ProgId, StringComparison.OrdinalIgnoreCase)
            || value.StartsWith("FileMeow.", StringComparison.OrdinalIgnoreCase);
    }

    /** Gives a script extension back to Windows. Older FileMeow releases set
     *  HKCU\Software\Classes\<ext> (default) to FileMeow.Code, published a
     *  FileMeow icon for the extension and could even be the user's chosen
     *  handler. All three are undone when they point at FileMeow; the
     *  "Open with" registrations are intentionally left alone. */
    private static void ReleaseRunExtension(string ext, string progId)
    {
        try
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\" + ext, true))
            {
                if (k != null)
                {
                    string current = Convert.ToString(k.GetValue(""));
                    if (IsFileMeowProgId(current)) k.DeleteValue("", false);
                }
            }
        }
        catch (Exception ex) { Log("script default cleanup failed " + ext + ": " + ex.Message); }

        try
        {
            using (RegistryKey icon = Registry.CurrentUser.OpenSubKey(@"Software\Classes\" + ext + @"\DefaultIcon", true))
            {
                if (icon != null)
                {
                    string current = Convert.ToString(icon.GetValue(""));
                    if (!string.IsNullOrEmpty(current) &&
                        current.StartsWith(InstallDir, StringComparison.OrdinalIgnoreCase))
                    {
                        Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\" + ext + @"\DefaultIcon", false);
                    }
                }
            }
        }
        catch (Exception ex) { Log("script icon cleanup failed " + ext + ": " + ex.Message); }

        // FileExts\<ext>\UserChoice (value "ProgId") on Windows 10/11 and
        // FileExts\<ext>\UserChoiceLatest\ProgId (a subkey value) on newer
        // builds. Only a FileMeow choice is ours to remove: a third-party
        // selection is the user's and must stay untouched.
        foreach (string choiceName in new string[] { "UserChoice", "UserChoiceLatest" })
        {
            try
            {
                string keyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\" + ext + @"\" + choiceName;
                bool ours = false;
                using (RegistryKey choice = Registry.CurrentUser.OpenSubKey(keyPath))
                {
                    if (choice == null) continue;
                    string chosen = Convert.ToString(choice.GetValue("ProgId"));
                    if (string.IsNullOrEmpty(chosen))
                    {
                        using (RegistryKey chosenKey = choice.OpenSubKey("ProgId"))
                            if (chosenKey != null) chosen = Convert.ToString(chosenKey.GetValue("ProgId"));
                    }
                    ours = IsFileMeowProgId(chosen);
                }
                if (!ours) continue;
                Registry.CurrentUser.DeleteSubKeyTree(keyPath, false);
                Log("removed FileMeow " + choiceName + " for " + ext);
            }
            catch (Exception ex) { Log("script " + choiceName + " cleanup failed " + ext + ": " + ex.Message); }
        }

        RestoreRunExtensionIcons(ext);
    }

    /** OverrideTypeIcons() used to repaint the original handler's icon (for
     *  example VSCode.ps1) with a FileMeow type icon. Restore those recorded
     *  originals for a script extension, now that we no longer own it. */
    private static void RestoreRunExtensionIcons(string ext)
    {
        HashSet<string> progIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\" + ext + @"\OpenWithProgids"))
                if (k != null) foreach (string name in k.GetValueNames()) progIds.Add(name);
        }
        catch { }
        try
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"Software\Classes\" + ext + @"\OpenWithProgids"))
                if (k != null) foreach (string name in k.GetValueNames()) progIds.Add(name);
        }
        catch { }
        try
        {
            using (RegistryKey k = Registry.ClassesRoot.OpenSubKey(ext))
                if (k != null) { string p = Convert.ToString(k.GetValue("")); if (!string.IsNullOrEmpty(p)) progIds.Add(p); }
        }
        catch { }
        try
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"Software\Classes\" + ext))
                if (k != null) { string p = Convert.ToString(k.GetValue("")); if (!string.IsNullOrEmpty(p)) progIds.Add(p); }
        }
        catch { }

        RegistryKey backup = null;
        try { backup = Registry.CurrentUser.OpenSubKey(@"Software\FileMeow\IconBackup"); } catch { }
        if (backup == null) return;
        try
        {
            foreach (string progId in progIds)
            {
                if (string.IsNullOrEmpty(progId) || IsFileMeowProgId(progId)) continue;
                string original = Convert.ToString(backup.GetValue(progId));
                if (original == null) continue;
                if (original.StartsWith(InstallDir, StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    using (RegistryKey icon = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + progId + @"\DefaultIcon"))
                    {
                        if (original.Length == 0) icon.DeleteValue("", false);
                        else icon.SetValue("", original, RegistryValueKind.String);
                    }
                    Log("restored script icon for " + progId);
                }
                catch { }
            }
        }
        finally { backup.Close(); }
    }

    private static void UnregisterApp()
    {
        RestoreTypeIcons();
        UnregisterShellNew();
        try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } catch { }
        try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\Applications\FileMeow.exe", false); } catch { }
        try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\" + ProgId, false); } catch { }
        foreach (TypeFamily family in Families)
        {
            try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\" + family.ProgId, false); } catch { }
        }
        try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\FileMeow", false); } catch { }
        try
        {
            using (RegistryKey reg = Registry.CurrentUser.OpenSubKey(@"Software\RegisteredApplications", true))
                if (reg != null) reg.DeleteValue(AppName, false);
        }
        catch { }

        foreach (string ext in Extensions)
        {
            TypeFamily family = FamilyOf(ext);
            string progId = family == null ? ProgId : family.ProgId;
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\" + ext, true))
                {
                    if (k != null)
                    {
                        object current = k.GetValue("");
                        if (current != null && string.Equals(Convert.ToString(current), progId, StringComparison.OrdinalIgnoreCase))
                            k.DeleteValue("", false);
                    }
                }
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\" + ext + @"\OpenWithProgids", true))
                    if (k != null) k.DeleteValue(progId, false);
                using (RegistryKey icon = Registry.CurrentUser.OpenSubKey(@"Software\Classes\" + ext + @"\DefaultIcon", true))
                {
                    if (icon != null)
                    {
                        object current = icon.GetValue("");
                        string wanted = TypeIconPath(family == null ? "text.ico" : family.Icon) + ",0";
                        if (current != null && string.Equals(Convert.ToString(current), wanted, StringComparison.OrdinalIgnoreCase))
                            Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\" + ext + @"\DefaultIcon", false);
                    }
                }
            }
            catch { }
        }
    }

    /* ------------------------------------------------------------ helpers */
    private static void CloseRunningApps()
    {
        string[] names = new string[] { "FileMeowApp", "FileMeow" };
        foreach (string name in names)
        {
            foreach (Process p in Process.GetProcessesByName(name))
            {
                try
                {
                    p.Kill();
                    p.WaitForExit(4000);
                }
                catch { /* ignore */ }
            }
        }
        Thread.Sleep(500);
    }

    private static void CopyDirectory(string source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (string dir in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(dir.Replace(source, target));
        foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            File.Copy(file, file.Replace(source, target), true);
    }

    private static int DirectorySizeKb(string dir)
    {
        long total = 0;
        try
        {
            foreach (string file in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
            {
                try { total += new FileInfo(file).Length; } catch { }
            }
        }
        catch { }
        long kb = total / 1024;
        return kb > int.MaxValue ? int.MaxValue : (int)kb;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Auto)]
    private static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);

    private static void NotifyShell()
    {
        try { SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero); } catch { }
    }
}
