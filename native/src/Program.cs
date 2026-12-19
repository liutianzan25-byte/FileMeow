using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using FileMeow.Core;

namespace FileMeow.Native
{
    internal static class Program
    {
        private static Thread pipeThread;
        private static string PipeName()
        {
            return "FileMeow.Native.Open." + Process.GetCurrentProcess().SessionId;
        }

        [STAThread]
        private static int Main(string[] args)
        {
            if (args != null && args.Length > 0 && args[0] == "--self-test")
            {
                string report = args.Length > 1 ? args[1] : "filemeow-selftest.txt";
                string root = args.Length > 2 ? args[2] : Environment.CurrentDirectory;
                return SelfTests.Run(report, root);
            }
            if (args != null && args.Length > 2 && args[0] == "--ui-test")
            {
                return UiTestRunner.Run(args[1], args[2]);
            }
            if (args != null && args.Length > 2 && args[0] == "--align-test")
            {
                return MarkdownAlignmentRunner.Run(args[1], args[2]);
            }
            if (args != null && args.Length > 2 && args[0] == "--office-test")
            {
                return OfficeWebTestRunner.Run(args[1], args[2]);
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { ShowCrash(e.Exception); };
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) { ShowCrash(e.ExceptionObject as Exception); };

            bool createdNew;
            Mutex mutex = new Mutex(true, "Local\\FileMeow.Native.3." + Process.GetCurrentProcess().SessionId, out createdNew);
            if (!createdNew)
            {
                if (SendPathsToRunning(args)) return 0;
                MessageBox.Show("FileMeow 已经在运行，但无法联系到现有窗口。请稍后重试。", "FileMeow", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 0;
            }
            try
            {
                MainForm form = new MainForm(args ?? new string[0]);
                StartPipeServer(form);
                Application.Run(form);
            }
            finally { try { mutex.ReleaseMutex(); } catch { } mutex.Dispose(); }
            return 0;
        }

        private static void ShowCrash(Exception ex)
        {
            try
            {
                string dir = AppStore.DefaultHome(); Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "native-error.log"), DateTime.Now.ToString("s") + " " + (ex == null ? "unknown" : ex.ToString()) + "\r\n\r\n");
            }
            catch { }
            try { MessageBox.Show("FileMeow 遇到一个未处理的错误：\n" + (ex == null ? "未知错误" : ex.Message) + "\n\n已记录到 native-error.log。", "FileMeow", MessageBoxButtons.OK, MessageBoxIcon.Error); } catch { }
        }

        private static bool SendPathsToRunning(string[] args)
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    using (NamedPipeClientStream client = new NamedPipeClientStream(".", PipeName(), PipeDirection.Out))
                    {
                        client.Connect(1500);
                        using (StreamWriter sw = new StreamWriter(client, new UTF8Encoding(false)))
                        {
                            if (args != null) foreach (string a in args)
                            {
                                if (string.IsNullOrWhiteSpace(a) || a.StartsWith("--")) continue;
                                try { if (File.Exists(a) || Directory.Exists(a)) sw.WriteLine(Path.GetFullPath(a)); } catch { }
                            }
                            sw.Flush();
                        }
                    }
                    return true;
                }
                catch { Thread.Sleep(180); }
            }
            return false;
        }

        private static void StartPipeServer(MainForm form)
        {
            pipeThread = new Thread(delegate()
            {
                while (true)
                {
                    try
                    {
                        using (NamedPipeServerStream server = new NamedPipeServerStream(PipeName(), PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.None))
                        {
                            server.WaitForConnection();
                            List<string> paths = new List<string>();
                            using (StreamReader sr = new StreamReader(server, Encoding.UTF8))
                            {
                                string line;
                                while ((line = sr.ReadLine()) != null) if (line.Length > 0) paths.Add(line);
                            }
                            try
                            {
                                if (!form.IsDisposed) form.BeginInvoke((Action)(delegate { form.ActivateFromPipe(paths.ToArray()); }));
                            }
                            catch { }
                        }
                    }
                    catch { Thread.Sleep(250); }
                }
            });
            pipeThread.IsBackground = true; pipeThread.Name = "FileMeow handoff listener"; pipeThread.Start();
        }
    }
}
