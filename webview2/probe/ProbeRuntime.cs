// Console probe: can this machine discover the WebView2 runtime?
//   csc /out:probe.exe /r:Microsoft.Web.WebView2.Core.dll probe.cs
//   probe.exe
// Prints the discovered runtime version, or the exception the WinForms host hit.
using System;

internal static class Probe
{
    [STAThread]
    private static void Main()
    {
        try
        {
            string version = Microsoft.Web.WebView2.Core.CoreWebView2Environment.GetAvailableBrowserVersionString();
            Console.WriteLine("browserVersion=" + (version ?? "(null)"));
        }
        catch (Exception ex)
        {
            Console.WriteLine("GetAvailableBrowserVersionString failed: " + ex.GetType().FullName);
            Console.WriteLine("  hresult=0x" + ex.HResult.ToString("X8"));
            Console.WriteLine("  message=" + ex.Message);
            if (ex.InnerException != null) Console.WriteLine("  inner=" + ex.InnerException.Message);
        }

        try
        {
            var env = Microsoft.Web.WebView2.Core.CoreWebView2Environment
                .CreateAsync(null, System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FileMeowWebView2"))
                .GetAwaiter().GetResult();
            Console.WriteLine("CreateAsync OK, browserVersion=" + env.BrowserVersionString);
        }
        catch (Exception ex)
        {
            Console.WriteLine("CreateAsync failed: " + ex.GetType().FullName);
            Console.WriteLine("  hresult=0x" + ex.HResult.ToString("X8"));
            Console.WriteLine("  message=" + ex.Message);
            if (ex.InnerException != null) Console.WriteLine("  inner=" + ex.InnerException.Message);
        }

        Console.WriteLine("arch=" + (IntPtr.Size == 8 ? "x64" : "x86") + " os=" + Environment.OSVersion.VersionString);
    }
}
