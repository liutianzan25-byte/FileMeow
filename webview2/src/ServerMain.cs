// Console entry used to exercise the HTTP service without a GUI (CI / tests):
//   FileMeowServer.exe <appRoot> [port]
// Prints the URL on stdout, then "OPEN <path>" whenever /api/internal-open fires.
using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;

namespace FileMeow.WebView2
{
    internal static class ServerMain
    {
        [STAThread]
        private static void Main(string[] args)
        {
            string root = args.Length > 0 ? args[0] : Directory.GetCurrentDirectory();
            int port = args.Length > 1 ? int.Parse(args[1]) : 4788;
            var server = new HttpServer(root, VersionOf(root));
            server.OpenRequested += path => Console.WriteLine("OPEN " + path);
            int actual = server.Start(port);
            Console.WriteLine("http://127.0.0.1:" + actual + "/");
            Console.Out.Flush();
            Thread.Sleep(Timeout.Infinite);
        }

        private static string VersionOf(string root)
        {
            try
            {
                string pkg = Path.Combine(root, "package.json");
                if (File.Exists(pkg))
                {
                    var m = Regex.Match(File.ReadAllText(pkg), "\"version\"\\s*:\\s*\"([^\"]+)\"");
                    if (m.Success) return m.Groups[1].Value;
                }
            }
            catch { }
            return "";
        }
    }
}
