using System;
using System.Collections.Generic;
using System.Threading;

namespace X3Control
{
    // Owns the connection to the mouse on a background thread.
    // UI code queues jobs; results and status changes come back through events (raised on the worker thread).
    class MouseService : IDisposable
    {
        public event Action<bool> ConnectionChanged;      // connected?
        public event Action<MouseConfig> ConfigChanged;
        public event Action<int, bool> BatteryChanged;    // percent, charging

        public bool Connected { get { return yjx != null; } }
        public bool Cable { get; private set; }
        public string Note { get; private set; }
        public string Firmware { get; private set; }
        public MouseConfig Config { get; private set; }

        readonly Thread thread;
        readonly AutoResetEvent signal = new AutoResetEvent(false);
        readonly Queue<Action<Yjx>> jobs = new Queue<Action<Yjx>>();
        volatile bool stop;
        Yjx yjx;
        string lastLog;

        public MouseService()
        {
            Note = "Looking for your mouse...";
            Firmware = "";
            thread = new Thread(Loop) { IsBackground = true, Name = "Mouse" };
            thread.Start();
        }

        public void Run(Func<Yjx, string> job, Action<string> done)
        {
            lock (jobs) jobs.Enqueue(y =>
            {
                string res = y == null ? "Your mouse isn't connected." : job(y);
                if (done != null) done(res);
            });
            signal.Set();
        }

        public void Refresh() { signal.Set(); }

        void Loop()
        {
            DateTime nextDetect = DateTime.MinValue, nextPoll = DateTime.MinValue, nextBattery = DateTime.MinValue;
            int misses = 0;
            while (!stop)
            {
                try
                {
                    if (yjx == null && DateTime.UtcNow >= nextDetect)
                    {
                        string note;
                        Yjx y = Yjx.Detect(out note, s => { if (s != lastLog) { lastLog = s; Log.W(s); } });
                        nextDetect = DateTime.UtcNow.AddSeconds(4);
                        if (y != null)
                        {
                            yjx = y; Cable = y.Cable; Firmware = y.Firmware; Note = null; misses = 0;
                            Log.W("Connected (" + y.Format + "): " + y.Dev.Info + " firmware '" + y.Firmware + "'");
                            nextPoll = nextBattery = DateTime.MinValue;
                            Fire(ConnectionChanged, true);
                        }
                        else if (note != Note) { Note = note; Fire(ConnectionChanged, false); }
                    }

                    Action<Yjx> job = null;
                    lock (jobs) if (jobs.Count > 0) job = jobs.Dequeue();
                    if (job != null) { job(yjx); nextPoll = DateTime.MinValue; continue; }

                    if (yjx != null && DateTime.UtcNow >= nextPoll)
                    {
                        string err;
                        MouseConfig c = yjx.ReadConfig(out err);
                        nextPoll = DateTime.UtcNow.AddSeconds(2);
                        if (c == null)
                        {
                            if (++misses >= 3) Drop("Mouse stopped answering: " + err);
                        }
                        else
                        {
                            misses = 0;
                            if (!c.SameAs(Config)) { Config = c; var h = ConfigChanged; if (h != null) h(c); }
                        }
                    }
                    if (yjx != null && !Cable && DateTime.UtcNow >= nextBattery)
                    {
                        int[] b = yjx.Battery();
                        nextBattery = DateTime.UtcNow.AddSeconds(b == null ? 10 : 60);
                        if (b != null) { var h = BatteryChanged; if (h != null) h(b[0], b[1] == 1); }
                    }
                }
                catch (Exception ex) { Log.W("Mouse thread: " + ex.Message); Drop(null); }
                signal.WaitOne(yjx == null ? 1000 : 500);
            }
            if (yjx != null) yjx.Dispose();
        }

        void Drop(string why)
        {
            if (why != null) Log.W(why);
            if (yjx != null) { try { yjx.Dispose(); } catch { } yjx = null; }
            Config = null;
            Note = "Mouse not found";
            Fire(ConnectionChanged, false);
        }

        static void Fire(Action<bool> h, bool v) { if (h != null) h(v); }

        public void Dispose() { stop = true; signal.Set(); thread.Join(1500); }
    }
}
