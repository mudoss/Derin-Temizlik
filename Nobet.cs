using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;

// Arka planda görünmeden otomatik kurulum izleme
partial class App {
    bool auto = true;
    App(bool background) { }
    static string Self { get { return Assembly.GetExecutingAssembly().Location; } }

    void Autostart(bool on) {
        new System.Threading.Thread(() => Schedule(on)).Start();
    }
    void Schedule(bool on) {
        if (on) {
            if (Cmd("schtasks.exe", "/create /tn GicirGicirIzleme /tr \"\\\"" + Self + "\\\" /izle\" /sc onlogon /rl highest /f") != 0)
                win.Dispatcher.BeginInvoke((Action)(() => Dialog(L("Açılışta izleme görevi oluşturulamadı.", "Could not create the startup monitoring task."), false)));
            Process.Start(Self, "/izle");
        } else {
            Cmd("schtasks.exe", "/delete /tn GicirGicirIzleme /f");
            try { using (var stop = EventWaitHandle.OpenExisting(@"Global\GicirGicirDur")) stop.Set(); } catch (WaitHandleCannotBeOpenedException) { }
        }
    }

    Dictionary<string, string> Installed() {
        var map = new Dictionary<string, string>();
        foreach (var r in Roots())
            foreach (var n in Names(r.Item1, r.Item2, UN))
                using (var k = Base(r.Item1, r.Item2).OpenSubKey(UN + "\\" + n))
                    if (k != null && Str(k, "DisplayName") != "" && Str(k, "SystemComponent") != "1") map[r.Item1 + "|" + r.Item2 + "|" + n] = Str(k, "DisplayName");
        return map;
    }
    static bool Installing() {
        return Process.GetProcesses().Any(p => { string n = p.ProcessName.ToLowerInvariant(); return n.Contains("setup") || n.Contains("install"); });
    }

    // Tarama sırasında ayrılan geçici bellek hemen geri verilir
    static void Release() { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); }

    static void Watch() {
        bool first;
        using (new Mutex(true, @"Global\GicirGicirIzle", out first)) {
            if (!first) return;
            var stop = new EventWaitHandle(false, EventResetMode.ManualReset, @"Global\GicirGicirDur");
            stop.Reset();
            var worker = new Thread(() => {
                var a = new App(true);
                var known = a.Installed(); var baseline = a.Baseline(); var taken = DateTime.Now;
                Release();
                while (!stop.WaitOne(15000)) {
                    try {
                        var now = a.Installed();
                        if (now.Keys.Except(known.Keys).Any()) {
                            // kurulum bitsin (en çok 10 dakika beklenir)
                            for (int i = 0; i < 20 && !stop.WaitOne(30000) && Installing(); i++) { }
                            now = a.Installed();
                            HashSet<ulong> after;
                            var added = a.Added(baseline, out after).ToArray();
                            Directory.CreateDirectory(TraceFolder());
                            foreach (var key in now.Keys.Except(known.Keys)) File.WriteAllLines(TraceFile(now[key]), added);
                            baseline = after; known = now; taken = DateTime.Now;
                            Release();
                        } else if ((DateTime.Now - taken).TotalMinutes > 30 && !Installing()) {
                            baseline = a.Baseline(); known = now; taken = DateTime.Now; // ilgisiz değişiklikler birikmesin
                            Release();
                        }
                    } catch { }
                }
            }) { IsBackground = true, Priority = ThreadPriority.Lowest };
            worker.Start();
            stop.WaitOne(); // ayardan kapatılınca ya da kurulum sırasında çıkar
        }
    }
}
