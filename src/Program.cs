using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Sim Mode for SteamVR")]
[assembly: AssemblyDescription("On-demand dashboard dismissal for selected VR simulators")]
[assembly: AssemblyProduct("Sim Mode for SteamVR")]
[assembly: AssemblyVersion("0.1.0.0")]
[assembly: AssemblyFileVersion("0.1.0.0")]

namespace SteamVRSimMode
{
    internal static class Program
    {
        private const string Title = "Sim Mode for SteamVR";
        private const string EventName = @"Local\SteamVRSimMode.Session.v1";
        private static readonly string LogDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SteamVRSimMode");
        private static string lastMessage;

        // Log only status transitions. Do not record command lines, process lists, paths or user IDs.
        private static void Log(string message)
        {
            if (message == lastMessage) return;
            lastMessage = message;
            try
            {
                Directory.CreateDirectory(LogDirectory);
                string path = Path.Combine(LogDirectory, "session.log");
                if (File.Exists(path) && new FileInfo(path).Length > 65536)
                    File.WriteAllText(path, "");
                File.AppendAllText(path, DateTime.Now.ToString("s") + "  " + message + Environment.NewLine);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        [STAThread]
        private static int Main(string[] args)
        {
            // The test switch never touches the session event, a live simulator or the SteamVR service.
            if (args.Length == 1 && args[0] == "--self-test")
            {
                try
                {
                    SimRuntime.SelfTest();
                    using (var icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath))
                        if (icon == null || icon.Width < 16) return 2;
                    bool created, duplicate;
                    string key = @"Local\SteamVRSimMode.Test." + Guid.NewGuid().ToString("N");
                    using (var a = new EventWaitHandle(false, EventResetMode.ManualReset, key, out created))
                    using (var b = new EventWaitHandle(false, EventResetMode.ManualReset, key, out duplicate))
                    {
                        if (!created || duplicate || a.WaitOne(0)) return 3;
                        b.Set();
                        if (!a.WaitOne(500)) return 4;
                    }
                    return 0;
                }
                catch (Exception e) { Console.Error.WriteLine(e); return 1; }
            }
            if (args.Length != 0) return 64;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                bool first;
                using (var stop = new EventWaitHandle(false, EventResetMode.ManualReset, EventName, out first))
                {
                    if (!first)
                    {
                        if (MessageBox.Show("Sim mode is already on. Turn it off now?", Title,
                            MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2)
                            == DialogResult.Yes) stop.Set();
                        return 0;
                    }
                    RunSession(stop);
                }
                return 0;
            }
            catch (Exception ex)
            {
                Log("Stopped after " + ex.GetType().Name);
                MessageBox.Show("Sim mode could not continue. Reopen the shortcut to try again.", Title,
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }

        private static void RunSession(EventWaitHandle stop)
        {
            using (var menu = new ContextMenuStrip())
            using (var tray = new NotifyIcon())
            using (var icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath))
            using (var timer = new System.Windows.Forms.Timer())
            {
                tray.Icon = icon;
                tray.Text = "Sim mode is on. Right-click to turn off.";
                var status = menu.Items.Add("Sim mode is on");
                status.Enabled = false;
                menu.Items.Add("Turn off sim mode", null, delegate { stop.Set(); });
                tray.ContextMenuStrip = menu;
                timer.Interval = 300;
                timer.Tick += delegate { if (stop.WaitOne(0)) Application.ExitThread(); };
                var worker = new Thread(new ThreadStart(delegate
                {
                    try { SimRuntime.Run(stop, Log); }
                    catch (Exception ex) { Log("Runtime stopped after " + ex.GetType().Name); }
                    finally { stop.Set(); }
                }));
                worker.IsBackground = true;
                Log("Sim mode on.");
                worker.Start();
                try
                {
                    tray.Visible = true;
                    timer.Start();
                    Application.Run();
                }
                finally
                {
                    stop.Set();
                    tray.Visible = false;
                    timer.Stop();
                    worker.Join(7000);
                    Log("Sim mode off.");
                }
            }
        }
    }
}
