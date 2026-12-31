using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Web.Script.Serialization;

namespace X3Control
{
    // Updates from GitHub Releases: https://github.com/hackerbones/x3-control/releases
    // A release carries X3Control.exe and X3Control.exe.sha256. The new exe is downloaded next to
    // the running one, checked against its SHA-256, then swapped in (Windows lets a running exe be renamed).
    static class Updater
    {
        public const string Repo = "hackerbones/x3-control";
        public static readonly Version Current = Assembly.GetExecutingAssembly().GetName().Version;
        public static string CurrentText { get { return Current.ToString(3); } }

        public static Version Ready { get; private set; }   // downloaded and verified, waiting to be applied
        static string NewPath { get { return Paths.Exe + ".new"; } }

        public class Result { public Version Latest; public string Error; public bool Downloaded; }

        // Runs on a background thread.
        public static Result Check(bool download)
        {
            var res = new Result();
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                string json = Get("https://api.github.com/repos/" + Repo + "/releases/latest");
                var rel = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(json);
                string tag = ((string)rel["tag_name"]).TrimStart('v', 'V');
                res.Latest = new Version(tag);
                if (res.Latest.ToString(3) == CurrentText || res.Latest <= Current) return res;
                if (!download) return res;
                if (Ready != null && Ready >= res.Latest) { res.Downloaded = true; return res; }

                var assets = ((object[])rel["assets"]).Cast<Dictionary<string, object>>().ToList();
                Func<string, string> url = name =>
                {
                    var a = assets.FirstOrDefault(x => string.Equals((string)x["name"], name, StringComparison.OrdinalIgnoreCase));
                    return a == null ? null : (string)a["browser_download_url"];
                };
                string exeUrl = url("X3Control.exe"), shaUrl = url("X3Control.exe.sha256");
                if (exeUrl == null || shaUrl == null) { res.Error = "The latest release is missing its files."; return res; }

                string expected = Get(shaUrl).Trim().Split(' ', '\t')[0].ToLowerInvariant();
                using (var wc = Client()) wc.DownloadFile(exeUrl, NewPath);
                string actual;
                using (var sha = SHA256.Create()) using (var f = File.OpenRead(NewPath))
                    actual = BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
                if (actual != expected)
                {
                    File.Delete(NewPath);
                    res.Error = "The download didn't match its checksum, so it was thrown away.";
                    Log.W("Update checksum mismatch: " + actual + " vs " + expected);
                    return res;
                }
                Ready = res.Latest;
                res.Downloaded = true;
                Log.W("Update " + res.Latest + " downloaded and verified");
            }
            catch (UnauthorizedAccessException) { res.Error = "X3 Control can't write to its folder, so it can't update itself. Move it to a folder like D:\\x3control."; }
            catch (WebException ex)
            {
                var hr = ex.Response as HttpWebResponse;
                res.Error = "Couldn't reach GitHub (" + (hr != null ? "HTTP " + (int)hr.StatusCode : ex.Status.ToString()) + "). It'll try again later.";
                Log.W("Update check: " + res.Error);
            }
            catch (Exception ex) { res.Error = "Update check failed: " + ex.Message; Log.W("Update check: " + ex); }
            return res;
        }

        // Swap the exe and start the new version. Returns false if it couldn't.
        public static bool Apply(bool hidden, string extraArgs = "")
        {
            if (Ready == null || !File.Exists(NewPath)) return false;
            string exe = Paths.Exe, old = exe + ".old";
            try
            {
                if (File.Exists(old)) File.Delete(old);
                File.Move(exe, old);
                File.Move(NewPath, exe);
                Process.Start(new ProcessStartInfo(exe, "--updated" + (hidden ? " --hidden" : "") + (extraArgs.Length > 0 ? " " + extraArgs : "")) { UseShellExecute = false });
                Log.W("Updated to " + Ready + ", restarting");
                return true;
            }
            catch (Exception ex)
            {
                Log.W("Update apply failed: " + ex.Message);
                try { if (!File.Exists(exe) && File.Exists(old)) File.Move(old, exe); } catch { }
                return false;
            }
        }

        // Called at startup: remove what a previous update left behind.
        public static void Cleanup()
        {
            foreach (string p in new[] { Paths.Exe + ".old", NewPath })
                for (int i = 0; i < 10 && File.Exists(p); i++)
                {
                    try { File.Delete(p); } catch { System.Threading.Thread.Sleep(300); }
                }
        }

        static WebClient Client()
        {
            var wc = new WebClient();
            wc.Headers[HttpRequestHeader.UserAgent] = "X3Control/" + CurrentText;
            return wc;
        }

        static string Get(string url) { using (var wc = Client()) return wc.DownloadString(url); }
    }
}
