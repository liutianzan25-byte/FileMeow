"""One-off: per-file-type ProgIDs + colorful type icons in the installer.

Replaces RegisterApp/UnregisterApp in Setup.cs with implementations that
register one ProgID per type family (each with its own .ico) and clear stale
per-user FileExts choices so the per-type icon/default handler takes effect.
"""
import io
import re

path = r"D:\deepseekharness\FileMeow\scripts\installer\Setup.cs"
text = io.open(path, "r", encoding="utf-8").read()
original = text

families = r'''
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
'''

anchor = "    /* ------------------------------------------------------------ registry */\n"
assert anchor in text
if "private sealed class TypeFamily" not in text:
    text = text.replace(anchor, anchor + families, 1)

start = text.index("    private static void RegisterApp()")
end = text.index("    /* ------------------------------------------------------------ helpers */")
new_block = r'''    private static void RegisterApp()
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
            using (RegistryKey cmd = k.CreateSubKey(@"shell\open\command"))
                cmd.SetValue("", command, RegistryValueKind.String);
        }

        // One ProgID per type family, each with its own colorful icon, so Explorer
        // can tell Word/PPT/Excel/PDF/code/... apart without reading the suffix.
        foreach (TypeFamily family in Families)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + family.ProgId))
            {
                k.SetValue("", family.TypeName, RegistryValueKind.String);
                k.SetValue("FriendlyTypeName", family.TypeName, RegistryValueKind.String);
                k.SetValue("DefaultIcon", TypeIconPath(family.Icon) + ",0", RegistryValueKind.String);
                using (RegistryKey cmd = k.CreateSubKey(@"shell\open\command"))
                    cmd.SetValue("", command, RegistryValueKind.String);
            }
        }

        // Keep the generic ProgID as a fallback for older registrations/shortcuts.
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + ProgId))
        {
            k.SetValue("", "FileMeow 文档", RegistryValueKind.String);
            k.SetValue("FriendlyTypeName", "FileMeow 文档", RegistryValueKind.String);
            k.SetValue("DefaultIcon", LauncherPath + ",0", RegistryValueKind.String);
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
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + ext))
                k.SetValue("", progId, RegistryValueKind.String);
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + ext + @"\OpenWithProgids"))
                k.SetValue(progId, "", RegistryValueKind.String);
            ClearUserChoice(ext);
        }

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

    private static void UnregisterApp()
    {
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
            }
            catch { }
        }
    }

'''
text = text[:start] + new_block + text[end:]
assert text != original
io.open(path, "w", encoding="utf-8", newline="\r\n").write(text)
print("patched Setup.cs for per-type icons/associations")
