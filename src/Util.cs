using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Microsoft.Win32;

namespace X3Control
{
    static class Paths
    {
        public static readonly string Data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "X3Control");
        public static string Exe { get { return System.Windows.Forms.Application.ExecutablePath; } }
    }

    static class Log
    {
        static readonly object gate = new object();
        static string path;
        // Next to the exe when that folder is writable (easy to find), otherwise in %APPDATA%\X3Control.
        public static string FilePath
        {
            get
            {
                if (path != null) return path;
                try
                {
                    string dir = Path.GetDirectoryName(Paths.Exe), probe = Path.Combine(dir, ".x3write");
                    File.WriteAllText(probe, ""); File.Delete(probe);
                    path = Path.Combine(dir, "X3Control.log");
                }
                catch { path = Path.Combine(Paths.Data, "X3Control.log"); }
                return path;
            }
        }

        public static void W(string s)
        {
            lock (gate)
            {
                try
                {
                    Directory.CreateDirectory(Paths.Data);
                    var fi = new FileInfo(FilePath);
                    if (fi.Exists && fi.Length > 256 * 1024) File.Delete(FilePath);
                    File.AppendAllText(FilePath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + s + Environment.NewLine);
                }
                catch { }
            }
        }
    }

    // key=value settings in %APPDATA%\X3Control\settings3.ini
    static class Settings
    {
        static readonly Dictionary<string, string> map = new Dictionary<string, string>();
        static string FilePath { get { return Path.Combine(Paths.Data, "settings3.ini"); } }

        public static void Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return;
                foreach (string line in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0) map[line.Substring(0, eq).Trim()] = line.Substring(eq + 1);
                }
            }
            catch (Exception ex) { Log.W("Settings load failed: " + ex.Message); }
        }

        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Paths.Data);
                var sb = new StringBuilder();
                foreach (var kv in map) sb.Append(kv.Key).Append('=').Append(kv.Value.Replace("\r", " ").Replace("\n", " ")).AppendLine();
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, sb.ToString(), Encoding.UTF8);
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(tmp, FilePath);
            }
            catch (Exception ex) { Log.W("Settings save failed: " + ex.Message); }
        }

        public static string Get(string k, string def) { string v; return map.TryGetValue(k, out v) ? v : def; }
        public static bool Get(string k, bool def) { string v = Get(k, (string)null); return v == null ? def : v == "1"; }
        public static int Get(string k, int def) { int n; return int.TryParse(Get(k, (string)null), out n) ? n : def; }
        public static void Set(string k, string v) { map[k] = v ?? ""; Save(); }
        // Change without writing the file now (saved on exit or with the next Set).
        public static void SetQuiet(string k, int v) { map[k] = v.ToString(); }
        public static void SetQuiet(string k, bool v) { map[k] = v ? "1" : "0"; }
        public static void Set(string k, bool v) { Set(k, v ? "1" : "0"); }
        public static void Set(string k, int v) { Set(k, v.ToString()); }
    }

    static class Startup
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static bool Enabled
        {
            get
            {
                try { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("X3Control") != null; }
                catch { return false; }
            }
            set
            {
                try
                {
                    using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                    {
                        if (value) k.SetValue("X3Control", "\"" + Paths.Exe + "\" --hidden");
                        else k.DeleteValue("X3Control", false);
                    }
                }
                catch (Exception ex) { Log.W("Startup setting failed: " + ex.Message); }
            }
        }

        // Keep the Run entry pointing at this exe if the user moved it.
        public static void Repair() { if (Enabled) Enabled = true; }
    }
}
