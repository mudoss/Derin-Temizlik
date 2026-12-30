using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

// Sıralı kaldırma, bitişi otomatik algılama ve ilerleme ekranı
partial class App {
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Entry { public uint Size, Usage, Id; public IntPtr Heap; public uint Module, Threads, Parent; public int Priority; public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Exe; }
    [DllImport("kernel32.dll")] static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint id);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32FirstW(IntPtr snapshot, ref Entry e);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32NextW(IntPtr snapshot, ref Entry e);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    bool skip, finished;

    void Status(string title, string text) {
        Get<TextBlock>("BusyTitle").Text = title;
        Get<TextBlock>("BusyText").Text = text;
        Get<Border>("Overlay").Visibility = Visibility.Visible;
        Pump(true); // ilerleme ekranı uzun işten önce mutlaka çizilsin
    }

    // Kaldırıcının başlattığı alt işlemler de izlenir (bazıları kendini Temp'e kopyalayıp kapanır)
    static bool Running(HashSet<uint> tracked) {
        var all = new List<Entry>();
        IntPtr snapshot = CreateToolhelp32Snapshot(2, 0);
        var e = new Entry { Size = (uint)Marshal.SizeOf(typeof(Entry)) };
        for (bool ok = Process32FirstW(snapshot, ref e); ok; ok = Process32NextW(snapshot, ref e)) all.Add(e);
        CloseHandle(snapshot);
        for (bool added = true; added; ) {
            added = false;
            foreach (var x in all) if (tracked.Contains(x.Parent) && tracked.Add(x.Id)) added = true;
        }
        return all.Any(x => tracked.Contains(x.Id));
    }

    // 0: bekle, 1: kaldırıldı, 2: kaldırılmadı
    static int Decide(bool registered, bool running, bool launcher, double step, ref double gone, ref double idle) {
        if (!registered) {
            idle = 0; gone += step;
            return !running || gone > 20 ? 1 : 0; // kayıt silindi ama açık kalan uygulama varsa 20 sn
        }
        gone = 0;
        idle = running || launcher ? 0 : idle + step;
        return idle > 10 ? 2 : 0; // kaldırıcı kapandı, program hâlâ kayıtlı
    }

    bool Registered(Prog p) {
        using (var k = Base(p.Hive, p.View).OpenSubKey(UN + "\\" + p.Key)) return k != null;
    }

    bool Uninstall(Prog p) {
        found = ExeNames(p);
        string exe = Exe(p.Uninstall), args = "";
        var msi = Regex.Match(p.Uninstall, @"msiexec.*?(\{[0-9A-F\-]+\})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (msi.Success) { exe = "msiexec.exe"; args = "/X" + msi.Groups[1].Value; }
        else if (exe != "") {
            string full = Environment.ExpandEnvironmentVariables(p.Uninstall).Trim();
            args = full.Substring(full.IndexOf(exe, StringComparison.OrdinalIgnoreCase) + exe.Length);
            if (full.StartsWith("\"") && args.StartsWith("\"")) args = args.Substring(1);
            args = args.Trim();
        }
        bool url = Regex.IsMatch(p.Uninstall, "://");
        if (exe == "" && url) exe = p.Uninstall;
        var tracked = new HashSet<uint>();
        try { using (var pr = Process.Start(exe, args)) if (pr != null) tracked.Add((uint)pr.Id); }
        catch (Exception x) { Log(p.Name + L(" — kaldırıcı çalışmadı: ", " — the uninstaller did not run: ") + x.Message); return false; }
        bool launcher = url || exe.EndsWith("steam.exe", StringComparison.OrdinalIgnoreCase);
        Status(p.Name, L("Kaldırıcı çalışıyor, bitmesi bekleniyor...", "Waiting for the uninstaller to finish..."));
        skip = finished = false;
        Get<StackPanel>("BusyButtons").Visibility = Visibility.Visible;
        Pointer(null);
        double gone = 0, idle = 0; int result = 0;
        while (result == 0 && !skip && !finished) {
            for (int i = 0; i < 4; i++) { Thread.Sleep(50); Pump(); }
            result = Decide(Registered(p), Running(tracked), launcher, 0.2, ref gone, ref idle);
        }
        Get<StackPanel>("BusyButtons").Visibility = Visibility.Collapsed;
        Pointer(System.Windows.Input.Cursors.Wait);
        bool removed = !skip && !Registered(p);
        if (!removed) Log(p.Name + L(" — program hâlâ kayıtlı (iptal edilmiş olabilir), hiçbir şey silinmedi.", " — still registered (maybe cancelled), nothing was deleted."));
        return removed;
    }
    static void Pointer(System.Windows.Input.Cursor c) { System.Windows.Input.Mouse.OverrideCursor = c; }

    void Remove(bool force) {
        var all = list.SelectedItems.Cast<Row>().Select(r => r.P).ToList();
        if (all.Count == 0) return;
        string names = string.Join("\n", all.Select(p => (p.IsSystem ? "⚠ " : "") + p.Name).ToArray());
        string warning = all.Any(p => p.IsSystem) ? Warning(all.First(p => p.IsSystem)) : "";
        if (!Ask(warning + names + L("\n\nKaldırılacak ve kalıntıları kalıcı olarak silinecek. Devam?", "\n\nThese will be removed and their leftovers permanently deleted. Continue?"))) return;
        if (all[0].Package != null) {
            foreach (var p in all) { Status(p.Name, L("Kaldırılıyor...", "Removing...")); Group(p); RemoveUwp(p, false); }
            return;
        }
        int done = 0, number = 0;
        foreach (var p in all) {
            number++;
            Status(p.Name, number + " / " + all.Count);
            Group(p); // simge dosyalar silinmeden alınır
            if (!force && !Uninstall(p)) continue;
            Clean(p);
            done++;
        }
        section = null;
        if (all.Count > 1) Log(done + " / " + all.Count + L(" program kaldırıldı.", " programs removed."));
    }
}
