using System;
using FileMeow.Core;

namespace FileMeow.Native
{
    internal static class TestMain
    {
        [STAThread]
        private static int Main(string[] args)
        {
            string report = args.Length > 1 ? args[1] : "selftest-report.txt";
            string root = args.Length > 2 ? args[2] : Environment.CurrentDirectory;
            return SelfTests.Run(report, root);
        }
    }
}
