using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace FileMeow.Installer
{
    internal static class Program
    {
        internal const string Version = "2.1.1";
        internal const string PayloadResource = "FileMeow.Payload.zip";
        internal static string[] Args;
        internal static string LogPath = Path.Combine(Path.GetTempPath(), "FileMeow-setup.log");
        internal static string TargetDir = "";
        internal static bool Silent, NoRegistry, NoShortcuts, Purge;

        [STAThread]
        private static int Main(string[] args)
        {
            Args = args ?? new string[0];
            string logOpt = Option("--log");
            if (!string.IsNullOrEmpty(logOpt)) LogPath = Path.GetFullPath(logOpt);
            Silent = Has("--silent"); NoRegistry = Has("--no-registry"); NoShortcuts = Has("--no-shortcuts"); Purge = Has("--purge");
            TargetDir = ResolveTarget();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (Has("--cleanup")) return CleanupMode();
            if (Has("--uninstall") || IsUninstallerName()) return StartUninstall();

            if (Silent)
            {
                string error;
                bool ok = SetupEngine.Install(delegate(string s) { Log("progress: " + s); }, out error);
                if (!ok) { Log("INSTALL FAILED: " + error); return 1; }
                Log("INSTALL OK -> " + TargetDir);
                return 0;
            }
            Application.Run(new SetupForm());
            return 0;
        }

        private static bool IsUninstallerName()
        {
            try { return Path.GetFileNameWithoutExtension(Application.ExecutablePath).IndexOf("uninstall", StringComparison.OrdinalIgnoreCase) >= 0; }
            catch { return false; }
        }

        internal static void Log(string message)
        {
            try { File.AppendAllText(LogPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message + "\r\n", new UTF8Encoding(false)); } catch { }
        }

        internal static bool Has(string opt) { return Args.Any(delegate(string a) { return string.Equals(a, opt, StringComparison.OrdinalIgnoreCase); }); }
        internal static string Option(string opt)
        {
            for (int i = 0; i < Args.Length; i++)
            {
                if (string.Equals(Args[i], opt, StringComparison.OrdinalIgnoreCase) && i + 1 < Args.Length) return Args[i + 1];
                if (Args[i].StartsWith(opt + "=", StringComparison.OrdinalIgnoreCase)) return Args[i].Substring(opt.Length + 1);
            }
            return null;
        }

        private static string ResolveTarget()
        {
            string dir = Option("--dir");
            if (string.IsNullOrWhiteSpace(dir)) dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "FileMeow");
            return Path.GetFullPath(dir);
        }

        private static int StartUninstall()
        {
            try
            {
                if (SetupEngine.HasRunningFileMeow()) { Fail("FileMeow 正在运行，请先保存文件并关闭所有 FileMeow 窗口后再卸载。"); return 1; }
                // Keep the helper beside the install directory (same volume, always writable by the
                // user who installed it). Some locked-down profiles deny writes to %TEMP% for exes.
                string temp = Path.Combine(Path.GetDirectoryName(TargetDir), "FileMeow-Uninstall-" + Guid.NewGuid().ToString("N") + ".exe");
                try { File.Copy(Application.ExecutablePath, temp, true); }
                catch
                {
                    temp = Path.Combine(Path.GetTempPath(), "FileMeow-Uninstall-" + Guid.NewGuid().ToString("N") + ".exe");
                    File.Copy(Application.ExecutablePath, temp, true);
                }
                List<string> a = new List<string>();
                a.Add("--cleanup"); a.Add("--dir"); a.Add(TargetDir); a.Add("--wait-pid"); a.Add(Process.GetCurrentProcess().Id.ToString());
                if (Silent) a.Add("--silent"); if (NoRegistry) a.Add("--no-registry"); if (NoShortcuts) a.Add("--no-shortcuts"); if (Purge) a.Add("--purge");
                if (LogPath.Length > 0) { a.Add("--log"); a.Add(LogPath); }
                ProcessStartInfo psi = new ProcessStartInfo(temp, JoinArgs(a));
                psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.WorkingDirectory = Path.GetDirectoryName(temp);
                Process.Start(psi);
                return 0;
            }
            catch (Exception ex) { Fail("无法启动卸载：" + ex.Message); return 1; }
        }

        private static int CleanupMode()
        {
            string parent = Option("--wait-pid"); int pid = 0;
            if (!string.IsNullOrEmpty(parent)) int.TryParse(parent, out pid);
            if (pid > 0) { try { Process.GetProcessById(pid).WaitForExit(5000); } catch { } }
            string error;
            bool ok = SetupEngine.Cleanup(out error);
            Log(ok ? "UNINSTALL OK" : "UNINSTALL FAILED: " + error);
            try
            {
                if (!Silent)
                {
                    if (ok) MessageBox.Show("FileMeow 已从本机卸载。\r\n\r\n你的设置、收藏与最近记录仍保留在 ~/.qoder-file-meow。", "FileMeow", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    else MessageBox.Show("卸载未完全完成：\r\n" + error, "FileMeow", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            catch { }
            try
            {
                ProcessStartInfo del = new ProcessStartInfo("cmd.exe", "/c ping 127.0.0.1 -n 2 >nul & del \"" + Application.ExecutablePath + "\"");
                del.UseShellExecute = false; del.CreateNoWindow = true; Process.Start(del);
            }
            catch { }
            return ok ? 0 : 1;
        }

        internal static string JoinArgs(IEnumerable<string> a)
        {
            StringBuilder sb = new StringBuilder();
            foreach (string s in a) { if (sb.Length > 0) sb.Append(' '); sb.Append('"').Append(s.Replace("\"", "\\\"")).Append('"'); }
            return sb.ToString();
        }

        private static void Fail(string message)
        {
            Log(message);
            if (!Silent) MessageBox.Show(message, "FileMeow", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    internal static class SetupEngine
    {
        internal static readonly string[] Extensions = new string[] {
            "md","markdown","mdx","mdown","txt","log","csv","tsv","json","jsonc","json5","xml","svg","html","htm","xhtml","css","scss","less",
            "js","mjs","cjs","jsx","ts","tsx","vue","svelte","py","pyw","rb","php","java","kt","kts","scala","groovy","gradle","c","h","cc","cpp","cxx","hpp","hh",
            "cs","fs","vb","go","rs","swift","m","mm","lua","pl","pm","r","dart","zig","sql","yaml","yml","toml","ini","cfg","conf","properties","diff","patch",
            "ipynb","tex","rst","adoc","srt","vtt","graphql","gql","bat","cmd","ps1","sh","bash","zsh","fish",
            "pdf","docx","docm","dotx","xlsx","xlsm","xltx","ods","pptx","pptm","potx","zip","jar","war","ear","nupkg","apk","tar","gz","tgz",
            "png","jpg","jpeg","gif","bmp","tif","tiff","ico","webp","mp3","wav","ogg","flac","m4a","aac","wma","opus","mp4","mkv","mov","avi","webm","wmv","flv","m4v","mpg","mpeg"
        };
        internal const string ProgId = "FileMeow.Native";
        internal const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\FileMeow";
        private static readonly string[] LegacyCategoryProgIds = new string[] { "FileMeow.Archive", "FileMeow.Code", "FileMeow.Data", "FileMeow.Document", "FileMeow.Markdown", "FileMeow.Notebook", "FileMeow.Pdf", "FileMeow.Sheet", "FileMeow.Slides", "FileMeow.Text", "FileMeow.Web", "FileMeow.Word", "FileMeow.exe" };
        private static readonly string[] RunExtensions = new string[] { "bat", "cmd", "ps1", "sh", "bash", "zsh", "fish" };
        private static readonly string[] LegacyTypeIconHandlers = new string[] { "{5E3E8B8C-6D6F-4C06-9B7A-2A8E1B1D7A01}", "{5E3E8B8C-6D6F-4C06-9B7A-2A8E1B1D7A02}" };

        [DllImport("shell32.dll")]
        private static extern void SHChangeNotify(uint eventId, uint flags, IntPtr item1, IntPtr item2);

        private sealed class TypeFamily
        {
            public readonly string ProgId;
            public readonly string TypeName;
            public readonly string Icon;
            public readonly string[] Exts;
            public TypeFamily(string progId, string typeName, string icon, string[] exts)
            {
                ProgId = progId; TypeName = typeName; Icon = icon; Exts = exts;
            }
        }

        // Original 1.1.2 per-type icons (icons/*.ico). The native installer
        // registers a distinct ProgID / DefaultIcon for each family instead of
        // painting every supported file with the generic FileMeow app icon.
        private static readonly TypeFamily[] Families = new TypeFamily[]
        {
            new TypeFamily("FileMeow.Word", "FileMeow Word 文档", "word.ico", new string[] { "docx", "docm", "dotx" }),
            new TypeFamily("FileMeow.Sheet", "FileMeow 表格", "sheet.ico", new string[] { "xlsx", "xlsm", "xltx", "ods", "csv", "tsv" }),
            new TypeFamily("FileMeow.Slides", "FileMeow 演示文稿", "slides.ico", new string[] { "pptx", "pptm", "potx" }),
            new TypeFamily("FileMeow.Pdf", "FileMeow PDF 文档", "pdf.ico", new string[] { "pdf" }),
            new TypeFamily("FileMeow.Markdown", "FileMeow Markdown 文档", "markdown.ico", new string[] { "md", "markdown", "mdx", "mdown" }),
            new TypeFamily("FileMeow.Text", "FileMeow 文本文件", "text.ico", new string[] { "txt", "log" }),
            new TypeFamily("FileMeow.Web", "FileMeow 网页文件", "web.ico", new string[] { "html", "htm", "xhtml", "css", "scss", "less", "svg" }),
            new TypeFamily("FileMeow.Data", "FileMeow 数据/配置文件", "data.ico", new string[] { "json", "jsonc", "json5", "xml", "yaml", "yml", "toml", "ini", "cfg", "conf", "properties", "diff", "patch", "graphql", "gql" }),
            new TypeFamily("FileMeow.Code", "FileMeow 源代码", "code.ico", new string[] { "js", "mjs", "cjs", "jsx", "ts", "tsx", "vue", "svelte", "py", "pyw", "java", "kt", "kts", "scala", "groovy", "gradle", "c", "h", "cc", "cpp", "cxx", "hpp", "hh", "cs", "fs", "vb", "go", "rs", "swift", "m", "mm", "lua", "pl", "pm", "r", "dart", "zig", "sql", "sh", "bash", "zsh", "fish", "ps1", "bat", "cmd" }),
            new TypeFamily("FileMeow.Notebook", "FileMeow Notebook", "notebook.ico", new string[] { "ipynb" }),
            new TypeFamily("FileMeow.Archive", "FileMeow 压缩包", "archive.ico", new string[] { "zip", "jar", "war", "ear", "nupkg", "apk", "tar", "gz", "tgz" })
        };

        private static bool IsRunExtension(string ext)
        {
            foreach (string candidate in RunExtensions) if (string.Equals(candidate, ext, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static TypeFamily FamilyOf(string ext)
        {
            foreach (TypeFamily family in Families)
                foreach (string candidate in family.Exts)
                    if (string.Equals(candidate, ext, StringComparison.OrdinalIgnoreCase)) return family;
            return null;
        }

        private static string TypeIconPath(string target, string iconFile)
        {
            return Path.Combine(Path.Combine(target, "icons"), iconFile);
        }

        internal static bool HasRunningFileMeow()
        {
            string[] names = new string[] { "FileMeow", "FileMeowApp" };
            foreach (string n in names)
            {
                try { if (Process.GetProcessesByName(n).Length > 0) return true; } catch { }
            }
            return false;
        }

        internal static bool Install(Action<string> progress, out string error)
        {
            error = null;
            string staging = null;
            try
            {
                string target = Program.TargetDir;
                if (IsUnsafeTarget(target)) throw new InvalidOperationException("安装路径不安全或包含需要保留的内容：" + target);
                if (HasRunningFileMeow()) throw new InvalidOperationException("检测到 FileMeow 正在运行。请先保存未保存的文档并退出 FileMeow，再重新运行安装程序。");
                if (progress != null) progress("检查安装包…");
                using (Stream resource = Assembly.GetExecutingAssembly().GetManifestResourceStream(Program.PayloadResource))
                {
                    if (resource == null) throw new InvalidOperationException("安装包缺少应用负载资源。请重新下载完整的安装程序。");
                    string parent = Path.GetDirectoryName(target);
                    Directory.CreateDirectory(parent);
                    staging = target + ".installing-" + Guid.NewGuid().ToString("N");
                    Directory.CreateDirectory(staging);
                    if (progress != null) progress("解压原生程序与 Office 模块…");
                    using (ZipArchive zip = new ZipArchive(resource, ZipArchiveMode.Read))
                    {
                        long total = zip.Entries.Sum(delegate(ZipArchiveEntry e) { return e.Length; });
                        long done = 0; int lastPct = -1;
                        foreach (ZipArchiveEntry e in zip.Entries)
                        {
                            string rel = e.FullName.Replace('/', Path.DirectorySeparatorChar);
                            if (rel.EndsWith(Path.DirectorySeparatorChar.ToString())) continue;
                            string full = Path.GetFullPath(Path.Combine(staging, rel));
                            if (!full.StartsWith(Path.GetFullPath(staging) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("安装包包含非法路径：" + e.FullName);
                            Directory.CreateDirectory(Path.GetDirectoryName(full));
                            using (Stream input = e.Open()) using (FileStream output = new FileStream(full, FileMode.CreateNew, FileAccess.Write)) input.CopyTo(output, 65536);
                            done += e.Length;
                            int pct = total <= 0 ? 100 : (int)(done * 100 / total);
                            if (progress != null && pct != lastPct) { lastPct = pct; progress("写入文件 " + pct + "%"); }
                        }
                    }
                    if (progress != null) progress("替换现有安装…");
                    if (Directory.Exists(target)) Directory.Delete(target, true);
                    Directory.Move(staging, target); staging = null;
                }
                string uninstall = Path.Combine(target, "Uninstall.exe");
                if (!File.Exists(uninstall)) throw new InvalidOperationException("安装包缺少 Uninstall.exe。");
                try
                {
                    if (File.Exists(uninstall) && new FileInfo(uninstall).Length != new FileInfo(Application.ExecutablePath).Length)
                    { /* the payload's own compact uninstaller is used; nothing to copy */ }
                }
                catch { }

                if (!Program.NoShortcuts)
                {
                    if (progress != null) progress("创建开始菜单快捷方式…");
                    CreateShortcut(Path.Combine(target, "FileMeow.exe"), target);
                }
                if (!Program.NoRegistry)
                {
                    if (progress != null) progress("注册「打开方式」与卸载信息…");
                    RegisterAssociations(target);
                }
                Program.Log("installed to " + target);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message; Program.Log("install exception: " + ex);
                try { if (staging != null && Directory.Exists(staging)) Directory.Delete(staging, true); } catch { }
                return false;
            }
        }

        private static bool IsUnsafeTarget(string target)
        {
            if (string.IsNullOrEmpty(target)) return true;
            string full = Path.GetFullPath(target).TrimEnd('\\', '/');
            string root = Path.GetPathRoot(full).TrimEnd('\\', '/');
            if (string.Equals(full, root, StringComparison.OrdinalIgnoreCase)) return true;
            string leaf = Path.GetFileName(full);
            if (!string.Equals(leaf, "FileMeow", StringComparison.OrdinalIgnoreCase) && leaf.IndexOf("FileMeow", StringComparison.OrdinalIgnoreCase) < 0) return true;
            if (full.Length < 8) return true;
            return false;
        }

        private static void CreateShortcut(string exe, string target)
        {
            string startMenu = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs");
            Directory.CreateDirectory(startMenu);
            string lnk = Path.Combine(startMenu, "FileMeow.lnk");
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) throw new InvalidOperationException("WScript.Shell 不可用，无法创建快捷方式。");
            object shell = Activator.CreateInstance(shellType);
            try
            {
                object shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
                Type st = shortcut.GetType();
                st.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { exe });
                st.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { target });
                st.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { exe + ",0" });
                st.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { "FileMeow · 原生文件工作台" });
                st.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
            }
            finally { try { System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell); } catch { } }
        }

        internal static void RegisterAssociations(string target)
        {
            string exe = Path.Combine(target, "FileMeow.exe");
            using (RegistryKey hkcu = Registry.CurrentUser)
            {
                // Clean up associations created by FileMeow 1.x (FileMeow.<Type> ProgIDs and HKCU
                // defaults that would point at the removed Electron launcher).
                CleanLegacyAssociations(hkcu, target);
                RemoveLegacyTypeIconHandlers(hkcu);
                using (RegistryKey classes = hkcu.CreateSubKey(@"Software\Classes"))
                {
                    using (RegistryKey app = classes.CreateSubKey(@"Applications\FileMeow.exe"))
                    {
                        app.SetValue("FriendlyAppName", "FileMeow", RegistryValueKind.String);
                        using (RegistryKey icon = app.CreateSubKey("DefaultIcon")) icon.SetValue("", exe + ",0", RegistryValueKind.String);
                        using (RegistryKey cmd = app.CreateSubKey(@"shell\open\command")) cmd.SetValue("", "\"" + exe + "\" \"%1\"", RegistryValueKind.String);
                        using (RegistryKey types = app.CreateSubKey("SupportedTypes"))
                            foreach (string ext in Extensions) types.SetValue("." + ext, "", RegistryValueKind.String);
                    }
                    using (RegistryKey prog = classes.CreateSubKey(ProgId))
                    {
                        prog.SetValue("", "FileMeow 文档", RegistryValueKind.String);
                        prog.SetValue("FriendlyTypeName", "FileMeow 文档", RegistryValueKind.String);
                        using (RegistryKey icon = prog.CreateSubKey("DefaultIcon")) icon.SetValue("", exe + ",0", RegistryValueKind.String);
                        using (RegistryKey cmd = prog.CreateSubKey(@"shell\open\command")) cmd.SetValue("", "\"" + exe + "\" \"%1\"", RegistryValueKind.String);
                    }
                    foreach (TypeFamily family in Families)
                    {
                        using (RegistryKey prog = classes.CreateSubKey(family.ProgId))
                        {
                            prog.SetValue("", family.TypeName, RegistryValueKind.String);
                            prog.SetValue("FriendlyTypeName", family.TypeName, RegistryValueKind.String);
                            using (RegistryKey icon = prog.CreateSubKey("DefaultIcon")) icon.SetValue("", TypeIconPath(target, family.Icon) + ",0", RegistryValueKind.String);
                            using (RegistryKey cmd = prog.CreateSubKey(@"shell\open\command")) cmd.SetValue("", "\"" + exe + "\" \"%1\"", RegistryValueKind.String);
                        }
                    }
                    foreach (string ext in Extensions)
                    {
                        using (RegistryKey key = classes.CreateSubKey("." + ext + @"\OpenWithProgids"))
                            key.SetValue(ProgId, new byte[0], RegistryValueKind.None);
                        TypeFamily family = FamilyOf(ext);
                        if (family == null) continue;
                        if (IsRunExtension(ext))
                        {
                            // An upgrade must also repair the defaults left
                            // behind by early FileMeow builds: they registered
                            // scripts as documents, so double-clicking a .bat
                            // opened the editor instead of running it.
                            ReleaseRunExtension(ext, target);
                            continue;
                        }
                        try
                        {
                            using (RegistryKey extKey = classes.CreateSubKey("." + ext))
                            {
                                extKey.SetValue("", family.ProgId, RegistryValueKind.String);
                                using (RegistryKey icon = extKey.CreateSubKey("DefaultIcon"))
                                    icon.SetValue("", TypeIconPath(target, family.Icon) + ",0", RegistryValueKind.String);
                                using (RegistryKey ow = extKey.CreateSubKey("OpenWithProgids"))
                                    ow.SetValue(family.ProgId, new byte[0], RegistryValueKind.None);
                            }
                        }
                        catch (Exception ex) { Program.Log("type icon " + ext + " failed: " + ex.Message); }
                    }
                }
                OverrideTypeIcons(hkcu, target);
                using (RegistryKey capRoot = hkcu.CreateSubKey(@"Software\FileMeow\Capabilities"))
                {
                    capRoot.SetValue("ApplicationName", "FileMeow", RegistryValueKind.String);
                    capRoot.SetValue("ApplicationDescription", "FileMeow 原生文件工作台，按需使用 WebView2 Office 模块", RegistryValueKind.String);
                    using (RegistryKey fa = capRoot.CreateSubKey("FileAssociations"))
                        foreach (string ext in Extensions)
                        {
                            TypeFamily family = FamilyOf(ext);
                            fa.SetValue("." + ext, family != null && !IsRunExtension(ext) ? family.ProgId : ProgId, RegistryValueKind.String);
                        }
                }
                using (RegistryKey reg = hkcu.CreateSubKey(@"Software\RegisteredApplications")) reg.SetValue("FileMeow", @"Software\FileMeow\Capabilities", RegistryValueKind.String);
                using (RegistryKey un = hkcu.CreateSubKey(UninstallKey))
                {
                    long bytes = 0; try { bytes = new DirectoryInfo(target).EnumerateFiles("*", SearchOption.AllDirectories).Sum(delegate(FileInfo f) { return f.Length; }); } catch { }
                    un.SetValue("DisplayName", "FileMeow", RegistryValueKind.String);
                    un.SetValue("DisplayVersion", Program.Version, RegistryValueKind.String);
                    un.SetValue("Publisher", "FileMeow", RegistryValueKind.String);
                    un.SetValue("InstallLocation", target, RegistryValueKind.String);
                    un.SetValue("DisplayIcon", exe + ",0", RegistryValueKind.String);
                    un.SetValue("UninstallString", "\"" + Path.Combine(target, "Uninstall.exe") + "\" --uninstall", RegistryValueKind.String);
                    un.SetValue("QuietUninstallString", "\"" + Path.Combine(target, "Uninstall.exe") + "\" --uninstall --silent", RegistryValueKind.String);
                    un.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    un.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                    un.SetValue("EstimatedSize", (int)(bytes / 1024), RegistryValueKind.DWord);
                }
                try { SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero); } catch { }
            }
        }

        private static bool IsFileMeowProgId(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            return string.Equals(value, ProgId, StringComparison.OrdinalIgnoreCase)
                || value.StartsWith("FileMeow.", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Gives an executable script extension back to Windows. Older versions
        /// registered it as a FileMeow document (HKCU Classes default, icon and
        /// sometimes the protected Explorer UserChoice). Remove only values
        /// that point at FileMeow; the explicit "Open with" registrations are
        /// deliberately kept so the script can still be edited in FileMeow.
        /// </summary>
        private static void ReleaseRunExtension(string ext, string target)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Classes\." + ext, true))
                {
                    if (key != null && IsFileMeowProgId(Convert.ToString(key.GetValue(""))))
                        key.DeleteValue("", false);
                }
            }
            catch (Exception ex) { Program.Log("script default cleanup failed " + ext + ": " + ex.Message); }

            try
            {
                string iconPath = @"Software\Classes\." + ext + @"\DefaultIcon";
                string currentIcon = null;
                using (RegistryKey icon = Registry.CurrentUser.OpenSubKey(iconPath))
                    if (icon != null) currentIcon = Convert.ToString(icon.GetValue(""));
                if (!string.IsNullOrEmpty(currentIcon) && currentIcon.StartsWith(target, StringComparison.OrdinalIgnoreCase))
                {
                    Registry.CurrentUser.DeleteSubKeyTree(iconPath, false);
                    Program.Log("removed FileMeow script icon for " + ext);
                }
            }
            catch (Exception ex) { Program.Log("script icon cleanup failed " + ext + ": " + ex.Message); }

            // Windows 10/11 stores the chosen handler in UserChoice (named
            // value "ProgId"); newer builds also mirror it in UserChoiceLatest
            // (subkey "ProgId" named value "ProgId"). Neither is the user's
            // real preference while it still points at FileMeow.
            foreach (string choiceName in new string[] { "UserChoice", "UserChoiceLatest" })
            {
                try
                {
                    string keyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\." + ext + @"\" + choiceName;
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
                    Program.Log("removed FileMeow " + choiceName + " for ." + ext);
                }
                catch (Exception ex) { Program.Log("script " + choiceName + " cleanup failed " + ext + ": " + ex.Message); }
            }

            RestoreRunExtensionIcons(ext, target);
        }

        /// <summary>Old installs repainted the real script handler's per-user
        /// icon (for example VSCode.ps1) with a FileMeow icon. Put back the
        /// original value saved in IconBackup now that the handler is restored.</summary>
        private static void RestoreRunExtensionIcons(string ext, string target)
        {
            HashSet<string> progIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Classes\." + ext + @"\OpenWithProgids"))
                    if (key != null) foreach (string name in key.GetValueNames()) progIds.Add(name);
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"Software\Classes\." + ext + @"\OpenWithProgids"))
                    if (key != null) foreach (string name in key.GetValueNames()) progIds.Add(name);
                using (RegistryKey key = Registry.ClassesRoot.OpenSubKey("." + ext))
                    if (key != null) { string p = Convert.ToString(key.GetValue("")); if (!string.IsNullOrEmpty(p)) progIds.Add(p); }
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"Software\Classes\." + ext))
                    if (key != null) { string p = Convert.ToString(key.GetValue("")); if (!string.IsNullOrEmpty(p)) progIds.Add(p); }
            }
            catch { }
            using (RegistryKey backup = Registry.CurrentUser.OpenSubKey(@"Software\FileMeow\IconBackup"))
            {
                if (backup == null) return;
                foreach (string progId in progIds)
                {
                    if (string.IsNullOrEmpty(progId) || IsFileMeowProgId(progId)) continue;
                    try
                    {
                        string original = Convert.ToString(backup.GetValue(progId));
                        if (original == null || original.StartsWith(target, StringComparison.OrdinalIgnoreCase)) continue;
                        using (RegistryKey icon = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + progId + @"\DefaultIcon"))
                        {
                            if (original.Length == 0) icon.DeleteValue("", false);
                            else icon.SetValue("", original, RegistryValueKind.String);
                        }
                        Program.Log("restored script icon for " + progId);
                    }
                    catch { }
                }
            }
        }

        private static void CleanLegacyAssociations(RegistryKey hkcu, string target)
        {
            try
            {
                using (RegistryKey classes = hkcu.OpenSubKey(@"Software\Classes", true))
                {
                    if (classes == null) return;
                    foreach (string name in LegacyCategoryProgIds) { try { classes.DeleteSubKeyTree(name, false); } catch { } }
                    try { classes.DeleteSubKeyTree(@"Applications\FileMeowApp.exe", false); } catch { }
                    foreach (string ext in Extensions)
                    {
                        try
                        {
                            using (RegistryKey k = classes.OpenSubKey("." + ext, true))
                            {
                                if (k == null) continue;
                                object def = k.GetValue("");
                                string defs = def as string;
                                if (defs != null && defs.StartsWith("FileMeow.", StringComparison.OrdinalIgnoreCase) && !string.Equals(defs, ProgId, StringComparison.OrdinalIgnoreCase)) k.DeleteValue("", false);
                                try
                                {
                                    bool iconIsFileMeow = false;
                                    using (RegistryKey icon = k.OpenSubKey("DefaultIcon", false))
                                    {
                                        if (icon != null) { string iv = Convert.ToString(icon.GetValue("")) ?? ""; iconIsFileMeow = iv.IndexOf("FileMeow", StringComparison.OrdinalIgnoreCase) >= 0; }
                                    }
                                    if (iconIsFileMeow) k.DeleteSubKeyTree("DefaultIcon", false);
                                }
                                catch { }
                                try
                                {
                                    using (RegistryKey sn = k.OpenSubKey("ShellNew", true))
                                    {
                                        if (sn != null)
                                        {
                                            string itemName = Convert.ToString(sn.GetValue("ItemName")) ?? "";
                                            string fileName = Convert.ToString(sn.GetValue("FileName")) ?? "";
                                            if (itemName.StartsWith("FileMeow", StringComparison.OrdinalIgnoreCase) || fileName.IndexOf("FileMeow", StringComparison.OrdinalIgnoreCase) >= 0) k.DeleteSubKeyTree("ShellNew", false);
                                        }
                                    }
                                }
                                catch { }
                                try
                                {
                                    using (RegistryKey ow = k.OpenSubKey("OpenWithProgids", true))
                                    {
                                        if (ow != null) foreach (string n in ow.GetValueNames()) if (n.StartsWith("FileMeow.", StringComparison.OrdinalIgnoreCase) && !string.Equals(n, ProgId, StringComparison.OrdinalIgnoreCase)) { try { ow.DeleteValue(n, false); } catch { } }
                                    }
                                }
                                catch { }
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        /// <summary>The old native experiment left orphaned ShellEx icon handlers
        /// that repainted every extension with the app logo. Remove only those
        /// known GUIDs; the restored per-type icons live in DefaultIcon.</summary>
        private static void RemoveLegacyTypeIconHandlers(RegistryKey hkcu)
        {
            try
            {
                using (RegistryKey classes = hkcu.OpenSubKey(@"Software\Classes", true))
                {
                    if (classes == null) return;
                    foreach (string extName in classes.GetSubKeyNames())
                    {
                        if (!extName.StartsWith(".", StringComparison.Ordinal)) continue;
                        try
                        {
                            using (RegistryKey se = classes.OpenSubKey(extName + @"\ShellEx", true))
                            {
                                if (se == null) continue;
                                foreach (string interfaceId in se.GetSubKeyNames())
                                {
                                    try
                                    {
                                        string val;
                                        using (RegistryKey handler = se.OpenSubKey(interfaceId, false))
                                        {
                                            if (handler == null) continue;
                                            val = (Convert.ToString(handler.GetValue("")) ?? "").Trim();
                                        }
                                        bool legacy = false;
                                        foreach (string guid in LegacyTypeIconHandlers)
                                            if (string.Equals(val, guid, StringComparison.OrdinalIgnoreCase)) legacy = true;
                                        if (!legacy) continue;
                                        se.DeleteSubKeyTree(interfaceId, false);
                                        Program.Log("removed stale type icon handler " + extName + @"\ShellEx\" + interfaceId);
                                    }
                                    catch { }
                                }
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        private static string ReadClassesDefault(string subKeyPath)
        {
            try
            {
                using (RegistryKey k = Registry.ClassesRoot.OpenSubKey(subKeyPath))
                    return k == null ? null : Convert.ToString(k.GetValue(""));
            }
            catch { return null; }
        }

        /// <summary>Original 1.1.2 OverrideTypeIcons(): Explorer resolves an
        /// associated file's icon through the selected ProgID (for example
        /// ASC.Show.12 for .pptx), so paint that per-user ProgID DefaultIcon
        /// with the FileMeow type family icon too. The original value is backed
        /// up under HKCU\Software\FileMeow\IconBackup and restored by uninstall.</summary>
        private static void OverrideTypeIcons(RegistryKey hkcu, string target)
        {
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            RegistryKey backup = null;
            try { backup = hkcu.CreateSubKey(@"Software\FileMeow\IconBackup"); } catch { }
            foreach (string ext in Extensions)
            {
                if (IsRunExtension(ext)) continue;
                TypeFamily family = FamilyOf(ext);
                if (family == null) continue;
                string wanted = TypeIconPath(target, family.Icon) + ",0";
                List<string> progIds = new List<string>();
                try
                {
                    using (RegistryKey k = hkcu.OpenSubKey(@"Software\Classes\." + ext))
                        if (k != null) progIds.Add(Convert.ToString(k.GetValue("")));
                }
                catch { }
                try
                {
                    using (RegistryKey k = hkcu.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\." + ext + @"\UserChoice"))
                        if (k != null) progIds.Add(Convert.ToString(k.GetValue("ProgId")));
                }
                catch { }
                try
                {
                    using (RegistryKey k = Registry.ClassesRoot.OpenSubKey("." + ext + @"\OpenWithProgids"))
                        if (k != null) foreach (string name in k.GetValueNames()) progIds.Add(name);
                }
                catch { }
                foreach (string progId in progIds)
                {
                    if (string.IsNullOrEmpty(progId)) continue;
                    if (progId.StartsWith("FileMeow.", StringComparison.OrdinalIgnoreCase)) continue;
                    if (seen.Contains(progId)) continue;
                    seen.Add(progId);
                    string current = ReadClassesDefault(progId + @"\DefaultIcon");
                    if (string.IsNullOrEmpty(current)) continue;
                    bool ours = current.StartsWith(target, StringComparison.OrdinalIgnoreCase)
                        || current.IndexOf(@"\Programs\FileMeow\icons\", StringComparison.OrdinalIgnoreCase) >= 0
                        || current.IndexOf("/Programs/FileMeow/icons/", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (ours)
                    {
                        string hklm = null;
                        try
                        {
                            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Classes\" + progId + @"\DefaultIcon"))
                                if (k != null) hklm = Convert.ToString(k.GetValue(""));
                        }
                        catch { }
                        if (!string.IsNullOrEmpty(hklm) && hklm.IndexOf("FileMeow\\icons", StringComparison.OrdinalIgnoreCase) < 0) current = hklm;
                        else
                        {
                            string saved = backup == null ? null : Convert.ToString(backup.GetValue(progId));
                            if (!string.IsNullOrEmpty(saved) && saved.IndexOf("FileMeow\\icons", StringComparison.OrdinalIgnoreCase) < 0) current = saved;
                        }
                    }
                    try
                    {
                        string savedNow = backup == null ? null : Convert.ToString(backup.GetValue(progId));
                        bool saveSafe = !string.IsNullOrEmpty(current) && current.IndexOf("FileMeow\\icons", StringComparison.OrdinalIgnoreCase) < 0;
                        if (backup != null && saveSafe && (string.IsNullOrEmpty(savedNow) || savedNow.StartsWith(target, StringComparison.OrdinalIgnoreCase) || savedNow.IndexOf(@"\Programs\FileMeow\icons\", StringComparison.OrdinalIgnoreCase) >= 0))
                            backup.SetValue(progId, current, RegistryValueKind.String);
                        using (RegistryKey icon = hkcu.CreateSubKey(@"Software\Classes\" + progId + @"\DefaultIcon"))
                            icon.SetValue("", wanted, RegistryValueKind.String);
                    }
                    catch (Exception ex) { Program.Log("type icon override " + progId + " failed: " + ex.Message); }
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
                        try
                        {
                            string original = Convert.ToString(backup.GetValue(progId));
                            if (string.IsNullOrEmpty(original) || original.IndexOf("FileMeow\\icons", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                            using (RegistryKey icon = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + progId + @"\DefaultIcon"))
                                icon.SetValue("", original, RegistryValueKind.String);
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        internal static bool Cleanup(out string error)
        {
            error = null;
            try
            {
                string target = Program.TargetDir;
                if (Program.NoShortcuts == false)
                {
                    try
                    {
                        string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs", "FileMeow.lnk");
                        if (File.Exists(lnk)) File.Delete(lnk);
                    }
                    catch { }
                }
                if (!Program.NoRegistry)
                {
                    using (RegistryKey hkcu = Registry.CurrentUser)
                    {
                        RestoreTypeIcons();
                        CleanLegacyAssociations(hkcu, target);
                        try { hkcu.DeleteSubKeyTree(@"Software\Classes\FileMeow.Native", false); } catch { }
                        try { hkcu.DeleteSubKeyTree(@"Software\Classes\Applications\FileMeow.exe", false); } catch { }
                        try { hkcu.DeleteSubKeyTree(@"Software\FileMeow", false); } catch { }
                        try { hkcu.DeleteSubKeyTree(UninstallKey, false); } catch { }
                        try { using (RegistryKey reg = hkcu.OpenSubKey(@"Software\RegisteredApplications", true)) if (reg != null) reg.DeleteValue("FileMeow", false); } catch { }
                        try
                        {
                            using (RegistryKey classes = hkcu.OpenSubKey(@"Software\Classes", true))
                            {
                                if (classes != null) foreach (string ext in Extensions)
                                {
                                    try
                                    {
                                        using (RegistryKey ow = classes.OpenSubKey("." + ext + @"\OpenWithProgids", true))
                                            if (ow != null) ow.DeleteValue(ProgId, false);
                                    }
                                    catch { }
                                }
                            }
                        }
                        catch { }
                    }
                }
                if (Directory.Exists(target))
                {
                    if (IsUnsafeTarget(target)) throw new InvalidOperationException("拒绝删除不安全的路径：" + target);
                    Exception last = null;
                    for (int attempt = 0; attempt < 6; attempt++)
                    {
                        try { Directory.Delete(target, true); last = null; break; }
                        catch (Exception ex) { last = ex; Thread.Sleep(350); }
                    }
                    if (last != null) throw last;
                }
                if (Program.Purge)
                {
                    try
                    {
                        string cfg = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".qoder-file-meow");
                        if (Directory.Exists(cfg)) Directory.Delete(cfg, true);
                    }
                    catch { }
                }
                return true;
            }
            catch (Exception ex) { error = ex.Message; Program.Log("cleanup exception: " + ex); return false; }
        }
    }

    internal sealed class SetupForm : Form
    {
        private readonly Label heading = new Label();
        private readonly Label body = new Label();
        private readonly Label status = new Label();
        private readonly Button install = new Button();
        private readonly Button cancel = new Button();
        private readonly CheckBox launch = new CheckBox();
        private readonly ProgressBar progress = new ProgressBar();

        public SetupForm()
        {
            Text = "FileMeow " + Program.Version + " 安装程序";
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen; ClientSize = new Size(560, 336);
            BackColor = Color.FromArgb(15, 19, 26); ForeColor = Color.FromArgb(229, 235, 243);
            Font = new Font("Microsoft YaHei UI", 9F);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            heading.Text = "FileMeow " + Program.Version + "  ·  Native"; heading.Font = new Font("Microsoft YaHei UI", 19F, FontStyle.Bold); heading.ForeColor = Color.FromArgb(230, 236, 244);
            heading.Bounds = new Rectangle(30, 26, 500, 42); Controls.Add(heading);
            Label accent = new Label(); accent.Text = "原生文件工作台  ·  不再内置 Electron / Chromium"; accent.ForeColor = Color.FromArgb(42, 205, 180); accent.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold); accent.Bounds = new Rectangle(32, 74, 500, 22); Controls.Add(accent);
            body.Text = "安装到：\r\n" + Program.TargetDir + "\r\n\r\n主程序保持原生；另附按需加载的 WebView2 Office 资源与编辑宿主，仅在打开 Word / Excel / PowerPoint 标签时使用系统运行时，不捆绑 Chromium。\r\n安装会替换旧版 Electron 文件；你的设置、收藏与最近记录会保留。";
            body.Bounds = new Rectangle(32, 108, 496, 106); body.ForeColor = Color.FromArgb(166, 180, 196); Controls.Add(body);
            progress.Bounds = new Rectangle(32, 222, 496, 8); progress.Style = ProgressBarStyle.Continuous; progress.Minimum = 0; progress.Maximum = 100; Controls.Add(progress);
            status.Text = "准备就绪 · 点击「安装」开始"; status.Bounds = new Rectangle(32, 236, 496, 20); status.ForeColor = Color.FromArgb(126, 144, 162); status.Font = new Font("Microsoft YaHei UI", 8F); Controls.Add(status);
            launch.Text = "安装完成后启动 FileMeow"; launch.Checked = true; launch.AutoSize = true; launch.ForeColor = Color.FromArgb(203, 215, 228); launch.BackColor = BackColor; launch.Bounds = new Rectangle(32, 270, 240, 24); Controls.Add(launch);
            install.Text = "安装"; install.Bounds = new Rectangle(346, 264, 88, 34); install.FlatStyle = FlatStyle.Flat; install.BackColor = Color.FromArgb(42, 205, 180); install.ForeColor = Color.FromArgb(7, 24, 22); install.FlatAppearance.BorderSize = 0; install.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold); install.Click += InstallClick; Controls.Add(install);
            cancel.Text = "取消"; cancel.Bounds = new Rectangle(442, 264, 86, 34); cancel.FlatStyle = FlatStyle.Flat; cancel.BackColor = Color.FromArgb(24, 32, 42); cancel.ForeColor = Color.FromArgb(210, 221, 232); cancel.FlatAppearance.BorderColor = Color.FromArgb(52, 66, 82); cancel.Click += delegate { Close(); }; Controls.Add(cancel);
            AcceptButton = install; CancelButton = cancel;
            FormClosing += delegate(object s, FormClosingEventArgs e) { if (!install.Enabled && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; };
        }

        private void InstallClick(object sender, EventArgs e)
        {
            install.Enabled = false; cancel.Enabled = false; launch.Enabled = false; status.Text = "正在安装…"; progress.Value = 3;
            string error;
            bool ok = SetupEngine.Install(delegate(string s) { status.Text = s; try { progress.Value = Math.Min(95, progress.Value + 7); } catch { } Application.DoEvents(); }, out error);
            if (!ok)
            {
                status.Text = "安装失败：" + error; status.ForeColor = Color.FromArgb(243, 101, 101); install.Enabled = true; cancel.Enabled = true; launch.Enabled = true;
                MessageBox.Show(this, "安装失败：\r\n" + error, "FileMeow", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            progress.Value = 100; status.Text = "安装完成"; status.ForeColor = Color.FromArgb(62, 205, 135); install.Enabled = true;
            MessageBox.Show(this, "FileMeow " + Program.Version + " 已安装。\r\n\r\n设置与历史保存在 ~/.qoder-file-meow；右键「打开方式」可选择 FileMeow，脚本格式仍由 Windows 直接运行。", "FileMeow", MessageBoxButtons.OK, MessageBoxIcon.Information);
            if (launch.Checked)
            {
                try { Process.Start(new ProcessStartInfo(Path.Combine(Program.TargetDir, "FileMeow.exe")) { WorkingDirectory = Program.TargetDir, UseShellExecute = false }); } catch { }
            }
            Close();
        }
    }
}
