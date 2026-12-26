using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

class Prog {
    public string Name, Publisher = "", Location = "", Uninstall = "", Icon = "", Key;
    public string Date = "", Version = "", Package, Family, Logo; public long Kb; public bool IsSystem; public RegistryHive Hive; public RegistryView View;
}

partial class App {
    const string UN = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
    const string RUN = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    const string APPS = @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths";
    const string SVC = @"SYSTEM\CurrentControlSet\Services";
    const string FW = SVC + @"\SharedAccess\Parameters\FirewallPolicy\FirewallRules";

    // ---------- yardımcılar ----------
    static RegistryKey Base(RegistryHive h, RegistryView v) { return RegistryKey.OpenBaseKey(h, v); }
    static IEnumerable<Tuple<RegistryHive, RegistryView>> Roots() {
        yield return Tuple.Create(RegistryHive.LocalMachine, RegistryView.Registry64);
        yield return Tuple.Create(RegistryHive.LocalMachine, RegistryView.Registry32);
        yield return Tuple.Create(RegistryHive.CurrentUser, RegistryView.Registry64);
    }
    static string Str(RegistryKey k, string n) { return Convert.ToString(k.GetValue(n, "")); }
    static string Exe(string cmd) {
        cmd = Environment.ExpandEnvironmentVariables(cmd ?? "").Trim().Replace(@"\??\", "");
        if (cmd.StartsWith("\"")) { int q = cmd.IndexOf('"', 1); return q > 0 ? cmd.Substring(1, q - 1) : ""; }
        var m = Regex.Match(cmd, @"^.*?\.(exe|com|bat|cmd|sys|dll|ocx)(?=$|\s|,)", RegexOptions.IgnoreCase);
        return m.Success ? m.Value : "";
    }
    static bool Under(string path, string dir) {
        return dir != "" && path != "" && (path.TrimEnd('\\') + "\\").StartsWith(dir.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
    }
    static string Norm(string s) { return Regex.Replace((s ?? "").ToLowerInvariant(), @"[^\p{L}\p{Nd}]", ""); }
    static string Clean(string s) { return Regex.Replace(s, @"\(.*?\)|\bv?\d+(\.\d+)+.*$", "").Trim(); }
    static string Folder(Environment.SpecialFolder f) { return Environment.GetFolderPath(f); }

    static bool Safe(string d) {
        try {
            d = Path.GetFullPath(d).TrimEnd('\\');
            if (d.Length < 4 || d.StartsWith(@"\\")) return false;
            if (Under(d, Folder(Environment.SpecialFolder.Windows))) return false;
            if (Regex.IsMatch(d, @"\\(Common Files|Package Cache|WindowsApps|InstallShield Installation Information)(\\|$)", RegexOptions.IgnoreCase)) return false;
            string user = Folder(Environment.SpecialFolder.UserProfile);
            var keep = Enum.GetValues(typeof(Environment.SpecialFolder)).Cast<Environment.SpecialFolder>().Select(Folder)
                .Concat(new[] { user + @"\Downloads", user + @"\AppData\LocalLow", user + @"\AppData", Environment.GetEnvironmentVariable("ProgramW6432") });
            return !keep.Any(p => !string.IsNullOrEmpty(p) && Under(p, d));
        } catch { return false; }
    }

    // ---------- liste ----------
    void LoadList() {
        progs.Clear();
        foreach (var r in Roots())
            using (var k = Base(r.Item1, r.Item2).OpenSubKey(UN)) {
                if (k == null) continue;
                foreach (var n in k.GetSubKeyNames())
                    using (var s = k.OpenSubKey(n)) {
                        if (s == null || n == "DerinTemizlik" || Str(s, "DisplayName") == "" || Str(s, "ParentKeyName") != "") continue;
                        var p = new Prog { Name = Str(s, "DisplayName"), Publisher = Str(s, "Publisher"), Location = Str(s, "InstallLocation").Trim('"'),
                            Uninstall = Str(s, "UninstallString"), Icon = Str(s, "DisplayIcon"), Version = Str(s, "DisplayVersion"), Date = Str(s, "InstallDate"), Kb = Convert.ToInt64(s.GetValue("EstimatedSize", 0)), IsSystem = Str(s, "SystemComponent") == "1", Key = n, Hive = r.Item1, View = r.Item2 };
                        if (!progs.Any(x => x.Name == p.Name && x.Uninstall == p.Uninstall && x.IsSystem == p.IsSystem)) progs.Add(p);
                    }
            }
        progs = progs.OrderBy(p => p.Name).ToList();
        Fill();
    }
    // ---------- kaldırma ----------
    void Remove(bool force) {
        var p = Selected;
        if (p == null) return;
        if (!Ask(Warning(p) + p.Name + L(" kaldırılacak ve kalıntıları kalıcı olarak silinecek. Devam?", " and its leftovers will be permanently deleted. Continue?"))) return;
        if (!force) {
            string exe = Exe(p.Uninstall), args = "";
            var msi = Regex.Match(p.Uninstall, @"msiexec.*?(\{[0-9A-F\-]+\})", RegexOptions.IgnoreCase);
            if (msi.Success) { exe = "msiexec.exe"; args = "/X" + msi.Groups[1].Value; }
            else if (exe != "") {
                string full = Environment.ExpandEnvironmentVariables(p.Uninstall).Trim();
                args = full.Substring(full.IndexOf(exe, StringComparison.OrdinalIgnoreCase) + exe.Length);
                if (full.StartsWith("\"") && args.StartsWith("\"")) args = args.Substring(1);
                args = args.Trim();
            }
            try { using (var pr = Process.Start(exe, args)) if (pr != null) while (!pr.WaitForExit(200)) Pump(); }
            catch (Exception x) { Log(L("Kaldırıcı çalışmadı: ", "The uninstaller did not run: ") + x.Message + L(" — 'Zorla kaldır' kullanabilirsin.", " — you can use 'Force remove'.")); return; }
            Dialog(L("Programın kaldırma penceresi tamamen kapandıktan sonra Tamam'a bas.", "Press OK after the program's uninstall window has fully closed."), false);
            using (var k = Base(p.Hive, p.View).OpenSubKey(UN + "\\" + p.Key))
                if (k != null) { Log(L("Program hâlâ kayıtlı (iptal edilmiş olabilir), hiçbir şey silinmedi. Gerekirse 'Zorla kaldır'.", "The program is still registered (maybe cancelled), nothing was deleted. Use 'Force remove' if needed.")); return; }
        }
        Clean(p);
    }

    void RemoveFolder() {
        using (var f = new FolderBrowserDialog { Description = L("Kaldırılacak programın klasörünü seç", "Select the folder of the program to remove"), ShowNewFolderButton = false }) {
            if (f.ShowDialog() != DialogResult.OK) return;
            string d = f.SelectedPath;
            if (!Safe(d) || progs.Any(x => Under(x.Location, d) && !x.Location.TrimEnd('\\').Equals(d, StringComparison.OrdinalIgnoreCase))) {
                Log(L("Bu klasör korumalı ya da başka programlar içeriyor: ", "This folder is protected or contains other programs: ") + d); return;
            }
            if (!Ask(d + L("\n\nBu klasördeki HER ŞEY ve ilgili kayıtlar silinecek. Devam?", "\n\nEVERYTHING in this folder and related entries will be deleted. Continue?"))) return;
            var p = progs.FirstOrDefault(x => x.Location.TrimEnd('\\').Equals(d, StringComparison.OrdinalIgnoreCase))
                ?? new Prog { Name = Path.GetFileName(d), Location = d };
            Clean(p);
        }
    }

    void Clean(Prog p) {
        count = 0;
        string name = Clean(p.Name), n = Norm(name), pub = p.Publisher;
        var others = progs.Where(x => !x.IsSystem && x != p && !(x.Key == p.Key && x.Hive == p.Hive)).ToList();
        // Ada göre eşleşme yalnızca ad benzersiz ve genel bir kelime değilse
        bool byName = n.Length >= 4 && !name.Contains("\\") && !"microsoft windows google intel nvidia python java adobe mozilla common update setup driver tools classes policies clients".Split(' ').Contains(n)
            && !others.Any(x => Norm(Clean(x.Name)).StartsWith(n) || Norm(x.Publisher) == n);

        var dirs = new List<string>();
        foreach (var c in new[] { p.Location, Path.GetDirectoryName(Exe(p.Uninstall) == "" ? "x" : Exe(p.Uninstall)), Path.GetDirectoryName(Exe(p.Icon) == "" ? "x" : Exe(p.Icon)) }) {
            if (string.IsNullOrEmpty(c) || !Safe(c)) continue;
            string leaf = Norm(Path.GetFileName(c.TrimEnd('\\')));
            bool related = leaf.Length >= 3 && (n.Contains(leaf) || (n.Length >= 4 && leaf.Contains(n)));
            if (related && !others.Any(x => Under(x.Location, c) || Under(c, x.Location))) dirs.Add(c.TrimEnd('\\'));
        }
        if (byName) {
            var roots = new[] { Environment.SpecialFolder.ApplicationData, Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.CommonApplicationData,
                Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms }
                .Select(Folder).Concat(new[] { Folder(Environment.SpecialFolder.UserProfile) + @"\AppData\LocalLow" });
            foreach (var root in roots.Distinct())
                foreach (var parent in new[] { root, pub == "" || pub.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ? root : Path.Combine(root, pub) })
                    try { dirs.AddRange(Directory.GetDirectories(parent).Where(d => Norm(Path.GetFileName(d)) == n && Safe(d))); } catch { }
        }
        dirs = dirs.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        foreach (var pr in Process.GetProcesses())
            try { if (dirs.Any(d => Under(pr.MainModule.FileName, d))) { pr.Kill(); pr.WaitForExit(3000); Log(L("Kapatıldı: ", "Closed: ") + pr.ProcessName); } } catch { }

        if (dirs.Count > 0) Sweep(path => dirs.Any(d => Under(path, d)));
        foreach (var d in dirs.Where(Directory.Exists)) Try(L("Klasör: ", "Folder: ") + d, () => DeleteDir(d));

        foreach (var r in Roots()) {
            if (byName) {
                DeleteKey(r.Item1, r.Item2, @"SOFTWARE\" + name);
                if (pub != "" && !pub.Contains("\\")) DeleteKey(r.Item1, r.Item2, @"SOFTWARE\" + pub + "\\" + name);
            }
        }
        if (p.Key != null) DeleteKey(p.Hive, p.View, UN + "\\" + p.Key);
        Log(L("Bitti. ", "Done. ") + p.Name + ": " + count + L(" öğe silindi.", " items deleted."));
        LoadList();
    }

    void Orphans() {
        if (!Ask(L("Hedef dosyası artık bulunmayan kayıt, kısayol, hizmet ve görevler otomatik silinecek. Devam?", "Entries, shortcuts, services and tasks whose target file is gone will be deleted automatically. Continue?"))) return;
        count = 0;
        LoadList();
        foreach (var p in progs.Where(x => !x.IsSystem).ToList()) {
            string exe = Exe(p.Uninstall);
            if (!p.Uninstall.ToLower().Contains("msiexec") && Missing(exe) && (p.Location == "" || Missing(p.Location)))
                DeleteKey(p.Hive, p.View, UN + "\\" + p.Key);
        }
        Sweep(Missing);
        Log(L("Bitti. ", "Done. ") + count + L(" eski kalıntı silindi.", " old leftovers deleted."));
        LoadList();
    }

    static bool Missing(string path) {
        try {
            if (!Regex.IsMatch(path, @"^[A-Za-z]:\\") || path.Contains(@"\WindowsApps\") || Under(path, Folder(Environment.SpecialFolder.Windows))) return false;
            var drive = new DriveInfo(path.Substring(0, 1));
            return drive.DriveType == DriveType.Fixed && drive.IsReady && !File.Exists(path) && !Directory.Exists(path);
        } catch { return false; }
    }

    // Hedefi 'dead' koşuluna uyan başlangıç, App Paths, güvenlik duvarı, hizmet, görev ve kısayollar
    void Sweep(Func<string, bool> dead) {
        foreach (var r in Roots()) {
            using (var k = Base(r.Item1, r.Item2).OpenSubKey(RUN, true))
                if (k != null) foreach (var v in k.GetValueNames())
                    if (dead(Exe(Str(k, v)))) Try(L("Başlangıç: ", "Startup: ") + v, () => k.DeleteValue(v));
            using (var k = Base(r.Item1, r.Item2).OpenSubKey(APPS))
                if (k != null) foreach (var s in k.GetSubKeyNames()) {
                    string target; using (var a = k.OpenSubKey(s)) target = a == null ? "" : Str(a, "").Trim('"');
                    if (dead(target)) DeleteKey(r.Item1, r.Item2, APPS + "\\" + s);
                }
        }
        Classes(dead); Paths(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Session Manager\Environment", dead);
        Paths(RegistryHive.CurrentUser, "Environment", dead);
        var lm = Base(RegistryHive.LocalMachine, RegistryView.Registry64);
        using (var k = lm.OpenSubKey(FW, true))
            if (k != null) foreach (var v in k.GetValueNames()) {
                var m = Regex.Match(Str(k, v), @"\|App=([^|]+)");
                if (m.Success && dead(Environment.ExpandEnvironmentVariables(m.Groups[1].Value))) Try(L("Güvenlik duvarı kuralı: ", "Firewall rule: ") + m.Groups[1].Value, () => k.DeleteValue(v));
            }
        using (var k = lm.OpenSubKey(SVC))
            foreach (var s in k.GetSubKeyNames()) {
                string img = ""; try { using (var a = k.OpenSubKey(s)) img = Exe(Str(a, "ImagePath")); } catch { }
                if (dead(img)) Try(L("Hizmet: ", "Service: ") + s, () => { Cmd("sc.exe", "stop \"" + s + "\""); if (Cmd("sc.exe", "delete \"" + s + "\"") != 0) throw new Exception(L("silinemedi", "could not delete")); });
            }
        Tasks(Path.Combine(Environment.SystemDirectory, "Tasks"), "", dead);
        object shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        foreach (var f in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms, Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory })
            Links(Folder(f), shell, dead);
    }

    // Sağ tık menüsü, dosya ilişkilendirmesi ve COM kayıtları
    static string Command(RegistryKey root, string path) {
        try { using (var k = root.OpenSubKey(path)) return k == null ? "" : Exe(Str(k, "")); } catch { return ""; }
    }
    void Classes(Func<string, bool> dead) {
        foreach (var r in Roots())
            using (var c = Base(r.Item1, r.Item2).OpenSubKey(@"SOFTWARE\Classes")) {
                if (c == null) continue;
                Action<string, string[]> scan = (parent, subs) => {
                    string[] names; using (var k = c.OpenSubKey(parent)) { if (k == null) return; names = k.GetSubKeyNames(); }
                    int i = 0;
                    foreach (var name in names) {
                        if (++i % 500 == 0) Pump();
                        if (parent == "" && (name.StartsWith(".") || "* CLSID Directory Folder Drive Applications exefile".Split(' ').Contains(name, StringComparer.OrdinalIgnoreCase))) continue;
                        string key = parent == "" ? name : parent + "\\" + name;
                        if (subs.Any(x => dead(Command(c, key + "\\" + x)))) DeleteKey(r.Item1, r.Item2, @"SOFTWARE\Classes\" + key);
                    }
                };
                scan("CLSID", new[] { "InprocServer32", "LocalServer32" });
                foreach (var p in new[] { @"*\shell", @"Directory\shell", @"Directory\Background\shell", @"Drive\shell" }) scan(p, new[] { "command" });
                scan("Applications", new[] { @"shell\open\command" });
                scan("", new[] { @"shell\open\command" });
            }
    }
    void Paths(RegistryHive hive, string key, Func<string, bool> dead) {
        using (var k = Base(hive, RegistryView.Registry64).OpenSubKey(key, true)) {
            if (k == null) return;
            string old = Convert.ToString(k.GetValue("Path", "", RegistryValueOptions.DoNotExpandEnvironmentNames));
            var keep = old.Split(';').Where(e => e == "" || !dead(Environment.ExpandEnvironmentVariables(e.Trim('"')))).ToArray();
            string now = string.Join(";", keep);
            if (now != old) Try(L("PATH girdisi (", "PATH entry (") + hive + ")", () => k.SetValue("Path", now, k.GetValueKind("Path")));
        }
    }

    void Links(string dir, object shell, Func<string, bool> dead) {
        try {
            foreach (var f in Directory.GetFiles(dir, "*.lnk")) {
                string t = ((dynamic)shell).CreateShortcut(f).TargetPath;
                if (dead(t)) Try(L("Kısayol: ", "Shortcut: ") + f, () => File.Delete(f));
            }
            foreach (var d in Directory.GetDirectories(dir)) {
                if ((File.GetAttributes(d) & FileAttributes.ReparsePoint) != 0) continue;
                int before = count; Links(d, shell, dead);
                if (count > before && !Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d);
            }
        } catch { }
    }

    void Tasks(string dir, string prefix, Func<string, bool> dead) {
        try {
            foreach (var f in Directory.GetFiles(dir)) {
                var m = Regex.Match(File.ReadAllText(f), "<Command>(.*?)</Command>");
                if (!m.Success) continue;
                string c = Environment.ExpandEnvironmentVariables(System.Net.WebUtility.HtmlDecode(m.Groups[1].Value)).Trim('"');
                string tn = prefix + "\\" + Path.GetFileName(f);
                if (!tn.StartsWith(@"\Microsoft\") && dead(c)) Try(L("Görev: ", "Task: ") + tn, () => { if (Cmd("schtasks.exe", "/delete /tn \"" + tn + "\" /f") != 0) throw new Exception(L("silinemedi", "could not delete")); });
            }
            foreach (var d in Directory.GetDirectories(dir)) Tasks(d, prefix + "\\" + Path.GetFileName(d), dead);
        } catch { }
    }

    static int Cmd(string exe, string args) {
        using (var p = Process.Start(new ProcessStartInfo(exe, args) { CreateNoWindow = true, UseShellExecute = false })) { p.WaitForExit(15000); return p.HasExited ? p.ExitCode : -1; }
    }
    void Try(string what, Action a) {
        try { a(); count++; Log(L("Silindi - ", "Deleted - ") + what); } catch (Exception x) { Log(L("Silinemedi - ", "Failed - ") + what + " (" + x.Message + ")"); }
    }
    void DeleteKey(RegistryHive h, RegistryView v, string path) {
        var b = Base(h, v);
        using (var k = b.OpenSubKey(path)) if (k == null) return;
        Try(L("Kayıt: ", "Registry: ") + h + "\\" + path, () => b.DeleteSubKeyTree(path, false));
    }
    static void DeleteDir(string d) {
        if (!Directory.Exists(d)) return;
        if ((File.GetAttributes(d) & FileAttributes.ReparsePoint) != 0) { Directory.Delete(d); return; }
        foreach (var f in Directory.GetFiles(d)) { File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); }
        foreach (var s in Directory.GetDirectories(d)) DeleteDir(s);
        Directory.Delete(d);
    }
}
