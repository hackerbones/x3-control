using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace X3Control
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            bool hidden = args.Contains("--hidden");
            bool startFull = args.Contains("--full"), startMin = args.Contains("--minimized");
            int startPage = -1;
            foreach (string a in args) if (a.StartsWith("--page=")) int.TryParse(a.Substring(7), out startPage);
            bool updated = args.Contains("--updated");
            if (updated) Thread.Sleep(600); // let the old process finish exiting

            bool first;
            using (var mutex = new Mutex(true, "X3Control-3-single", out first))
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, "X3Control-3-show"))
            {
                if (!first && !updated) { show.Set(); return; }
                if (!first) { try { mutex.WaitOne(5000); } catch (AbandonedMutexException) { } }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += (s, e) => Log.W("UI error: " + e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.W("Crash: " + e.ExceptionObject);

                Settings.Load();
                Log.W("---- X3 Control " + Updater.CurrentText + " starting" + (updated ? " (just updated)" : "") + " | " + Environment.OSVersion);
                Updater.Cleanup();
                Startup.Repair();
                Remap.Load();

                var form = new MainForm(hidden, startFull, startPage, startMin);
                var waiter = new Thread(() =>
                {
                    while (true)
                    {
                        show.WaitOne();
                        try { form.BeginInvoke(new Action(form.ShowMain)); } catch { return; }
                    }
                }) { IsBackground = true };
                waiter.Start();
                Application.Run(form);
                Remap.StopHook();
                Log.W("Exit");
            }
        }
    }
}
