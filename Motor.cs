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
    static readonly Dictionary<string, string> exeCache = new Dictionary<string, string>();
    static string Exe(string cmd) {
        string found;
        if (!exeCache.TryGetValue(cmd ?? "", out found)) exeCache[cmd ?? ""] = found = FindExe(cmd);
        return found;
    }
    static string FindExe(string cmd) {
        cmd = Environment.ExpandEnvironmentVariables(cmd ?? "").Trim().Replace(@"\??\", "");
        if (cmd.StartsWith("\"")) { int q = cmd.IndexOf('"', 1); return q > 0 ? cmd.Substring(1, q - 1) : ""; }
        string first = "";
        foreach (Match m in Regex.Matches(cmd, @"\.(exe|com|bat|cmd|sys|dll|ocx)(?=$|\s|,)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) {
            string part = cmd.Substring(0, m.Index + m.Length);
            if (File.Exists(part)) return part;
            if (first == "") first = part;
        }
        return first;
    }
    static long Number(string s) { long v; return long.TryParse(s, out v) ? v : 0; }
    // Birçok programın paylaşabileceği adlar: tek başına kanıt sayılmaz
    static readonly string[] Generic = ("microsoft windows google intel nvidia amd python java adobe mozilla common update setup driver drivers tools classes policies clients " +
        "wow6432node packages data games apps programs portable downloads install software launcher client temp program application app bin").Split(' ');
    // Klasör adı programa ait mi? Yayıncının ya da genel bir adın klasörü programın sayılmaz
    static bool Related(string leaf, string name, string publisher) {
        if (leaf.Length < 3) return false;
        if (leaf == name || (name.Length >= 4 && leaf.Contains(name))) return true;
        return name.Contains(leaf) && !Generic.Contains(leaf) && !publisher.Contains(leaf);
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
            if (Regex.IsMatch(d, @"\\(Common Files|Package Cache|WindowsApps|InstallShield Installation Information)(\\|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) return false;
            string user = Folder(Environment.SpecialFolder.UserProfile);
            if (string.Equals(Path.GetDirectoryName(d), Path.GetDirectoryName(user), StringComparison.OrdinalIgnoreCase)) return false;
            if (Regex.IsMatch(d, @"\\Program Files( \(x86\))?\\(Windows[^\\]*|Internet Explorer|ModifiableWindowsApps)(\\|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) return false;
            string local = Folder(Environment.SpecialFolder.LocalApplicationData);
            if (new[] { local + @"\Programs", local + @"\Packages", local + @"\Temp", local + @"\Microsoft",
                Folder(Environment.SpecialFolder.ApplicationData) + @"\Microsoft", Folder(Environment.SpecialFolder.CommonApplicationData) + @"\Microsoft" }
                .Contains(d, StringComparer.OrdinalIgnoreCase)) return false;
            var keep = Enum.GetValues(typeof(Environment.SpecialFolder)).Cast<Environment.SpecialFolder>().Select(Folder)
                .Concat(new[] { user + @"\Downloads", user + @"\AppData\LocalLow", user + @"\AppData", Environment.GetEnvironmentVariable("ProgramW6432") });
            return !keep.Any(p => !string.IsNullOrEmpty(p) && Under(p, d));
        } catch { return false; }
    }

    // ---------- liste ----------
    void LoadList() {
        exeCache.Clear();
        progs.Clear();
        foreach (var r in Roots())
            using (var k = Base(r.Item1, r.Item2).OpenSubKey(UN)) {
                if (k == null) continue;
                foreach (var n in k.GetSubKeyNames())
                    using (var s = k.OpenSubKey(n)) {
                        if (s == null || n == "GicirGicir" || Str(s, "DisplayName") == "" || Str(s, "ParentKeyName") != "") continue;
                        var p = new Prog { Name = Str(s, "DisplayName"), Publisher = Str(s, "Publisher"), Location = Str(s, "InstallLocation").Trim('"'),
                            Uninstall = Str(s, "UninstallString"), Icon = Str(s, "DisplayIcon"), Version = Str(s, "DisplayVersion"), Date = Str(s, "InstallDate"), Kb = Number(Str(s, "EstimatedSize")), IsSystem = Str(s, "SystemComponent") == "1", Key = n, Hive = r.Item1, View = r.Item2 };
                        if (!progs.Any(x => x.Name == p.Name && x.Uninstall == p.Uninstall && x.IsSystem == p.IsSystem)) progs.Add(p);
                    }
            }
        progs = progs.OrderBy(p => p.Name).ToList();
        Remember();
        Fill();
    }
    // ---------- kaldırma ----------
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
            Clean(p, d);
        }
    }

    // chosen: kullanıcının seçip onayladığı klasör, adı ne olursa olsun silinir
    // Başka bir programın kurulum yeri, kaldırıcısı ya da simgesi bu klasördeyse klasör paylaşılıyordur
    static bool Uses(Prog x, string dir) { return Under(x.Location, dir) || Under(Exe(x.Uninstall), dir) || Under(Exe(x.Icon), dir); }

    // Kesin olmayan adaylar: adı benzemeyen kurulum klasörü ve Firma\Ürün düzenindeki klasörler. Silmeden önce sorulur.
    List<string> Extra(Prog p, string name, bool byName, out string vendorKey) {
        var found = new List<string>(); vendorKey = null;
        string loc = p.Location.TrimEnd('\\'), pub = p.Publisher;
        if (loc != "" && Safe(loc)) {
            string leaf = Norm(Path.GetFileName(loc));
            if (leaf.Length >= 3 && !Generic.Contains(leaf) && !Norm(pub).Contains(leaf)) found.Add(loc);
        }
        int space = name.IndexOf(' ');
        if (byName && space > 2) {
            string vendor = name.Substring(0, space), product = name.Substring(space + 1).Trim();
            // yayıncının ilk kelimesiyle aynı olmalı; birkaç ürünün paylaştığı adlar alınmaz
            if (Norm(vendor) == Norm(pub.Split(' ', ',')[0]) && !Generic.Contains(Norm(product)) && !"office net visual sql edge".Split(' ').Contains(Norm(product))
                && product.IndexOfAny(Path.GetInvalidFileNameChars()) < 0) {
                vendorKey = vendor + "\\" + product;
                foreach (var f in new[] { Environment.SpecialFolder.ApplicationData, Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.CommonApplicationData,
                    Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 }) {
                    string d = Path.Combine(Path.Combine(Folder(f), vendor), product);
                    if (Safe(d)) found.Add(d);
                }
            }
        }
        return found.Where(Directory.Exists).ToList(); // benzer adlılar Similar() ile eklenir
    }

    bool deep = true;
    List<string> found; // kaldırıcı çalışmadan önce görülen exe adları
    void Clean(Prog p, string chosen = null, bool auto = false) {
        count = 0; fails = 0;
        exeCache.Clear();
        Status(p.Name, L("Kalıntılar taranıyor...", "Scanning for leftovers..."));
        Group(p);
        var exes = found ?? new List<string>();
        found = null;
        string name = Clean(p.Name), n = Norm(name), pub = p.Publisher;
        var others = progs.Where(x => !x.IsSystem && x != p && !(x.Key == p.Key && x.Hive == p.Hive)).ToList();
        // Ada göre eşleşme yalnızca ad benzersiz ve genel bir kelime değilse
        bool byName = n.Length >= 4 && !name.Contains("\\") && !Generic.Contains(n)
            && !others.Any(x => Norm(Clean(x.Name)).StartsWith(n) || Norm(x.Publisher) == n);

        var dirs = new List<string>();
        foreach (var c in new[] { p.Location, Path.GetDirectoryName(Exe(p.Uninstall) == "" ? "x" : Exe(p.Uninstall)), Path.GetDirectoryName(Exe(p.Icon) == "" ? "x" : Exe(p.Icon)) }) {
            if (string.IsNullOrEmpty(c) || !Safe(c)) continue;
            string leaf = Norm(Path.GetFileName(c.TrimEnd('\\')));
            bool related = Related(leaf, n, Norm(pub));
            if (related && !others.Any(x => Under(x.Location, c) || Under(c, x.Location))) dirs.Add(c.TrimEnd('\\'));
        }
        if (chosen != null) dirs.Add(chosen.TrimEnd('\\'));
        if (byName) {
            var roots = new[] { Environment.SpecialFolder.ApplicationData, Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.CommonApplicationData,
                Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms }
                .Select(Folder).Concat(new[] { Folder(Environment.SpecialFolder.UserProfile) + @"\AppData\LocalLow", Folder(Environment.SpecialFolder.LocalApplicationData) + @"\Programs" });
            foreach (var root in roots.Distinct())
                foreach (var parent in new[] { root, pub == "" || pub.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ? root : Path.Combine(root, pub) })
                    try { dirs.AddRange(Directory.GetDirectories(parent).Where(d => Norm(Path.GetFileName(d)) == n && Safe(d))); } catch { }
        }
        // Başka programın kurulu olduğu ya da Gıcır Gıcır'ın bulunduğu klasör silinmez
        dirs = dirs.Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(d => !others.Any(x => Uses(x, d)) && !Under(AppDomain.CurrentDomain.BaseDirectory, d)).ToList();

        string vendorKey;
        var match = Matcher(p, name, others);
        var extra = Extra(p, name, byName, out vendorKey).Concat(Similar(p, match))
            .Where(d => !dirs.Contains(d, StringComparer.OrdinalIgnoreCase) && !others.Any(x => Uses(x, d)) && !Under(AppDomain.CurrentDomain.BaseDirectory, d))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var found2 = SimilarKeys(p, match, vendorKey);
        var shown = extra.Concat(found2.Select(k => (k.Item1 == RegistryHive.CurrentUser ? "HKCU\\" : "HKLM\\") + k.Item3 + (k.Item2 == RegistryView.Registry32 ? " (32 bit)" : ""))).ToArray();
        bool approved = shown.Length > 0 && Ask(L("Bunlar da " + p.Name + " programına ait görünüyor. İçlerinde ayarlar, yer imleri veya kayıtlı şifreler olabilir. Silinsin mi?\n\n",
            "These also seem to belong to " + p.Name + ". They may contain settings, bookmarks or saved passwords. Delete them?\n\n") + string.Join("\n", shown));
        if (approved) foreach (var k in found2) DeleteKey(k.Item1, k.Item2, k.Item3);
        if (approved) dirs.AddRange(extra);

        // otomatik temizlikte klasöründen bir program çalışıyorsa kaldırılmamış demektir
        if (auto && Process.GetProcesses().Any(pr => { try { return dirs.Any(d => Under(pr.MainModule.FileName, d)); } catch { return false; } })) {
            Log(L("Atlandı, hâlâ çalışıyor: ", "Skipped, still running: ") + p.Name); return;
        }
        if (chosen != null && !dirs.Contains(chosen.TrimEnd('\\'), StringComparer.OrdinalIgnoreCase))
            Log(L("Hiçbir şey silinmedi, seçilen klasörü başka bir program da kullanıyor: ", "Nothing was deleted, another program also uses the selected folder: ") + chosen);
        if (chosen != null && !dirs.Contains(chosen.TrimEnd('\\'), StringComparer.OrdinalIgnoreCase)) return;

        foreach (var pr in Process.GetProcesses())
            try { if (dirs.Any(d => Under(pr.MainModule.FileName, d))) { pr.Kill(); pr.WaitForExit(3000); Log(L("Kapatıldı: ", "Closed: ") + pr.ProcessName); } } catch { }

        if (dirs.Count > 0) { Sweep(path => dirs.Any(d => Under(path, d))); Traces(p, dirs, exes.Concat(ExeNames(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToList()); }
        foreach (var d in dirs.Where(Directory.Exists)) Try(L("Klasör: ", "Folder: ") + d, () => DeleteDir(d));

        foreach (var r in Roots()) {
            if (byName) {
                DeleteKey(r.Item1, r.Item2, @"SOFTWARE\" + name);
                if (r.Item1 == RegistryHive.CurrentUser)
                    foreach (var store in new[] { @"SOFTWARE\Classes\VirtualStore\MACHINE\SOFTWARE\", @"SOFTWARE\Classes\VirtualStore\MACHINE\SOFTWARE\WOW6432Node\" }) {
                        DeleteKey(r.Item1, r.Item2, store + name);
                        if (pub != "" && !pub.Contains("\\")) DeleteKey(r.Item1, r.Item2, store + pub + "\\" + name);
                    }
                if (pub != "" && !pub.Contains("\\")) DeleteKey(r.Item1, r.Item2, @"SOFTWARE\" + pub + "\\" + name);
            }
        }
        if (p.Key != null) DeleteKey(p.Hive, p.View, UN + "\\" + p.Key);
        Log(L("Bitti. ", "Done. ") + p.Name + ": " + count + L(" öğe silindi.", " items deleted."));
        if (deep && dirs.Count > 0) Deep(p, dirs);
        UseTrace(p, dirs, others);
        if (fails == 0) Forget(p.Name);
        LoadList();
    }

    void Orphans() {
        if (!Ask(L("Kaldırılmış programların klasörleri ve kayıtları ile hedefi kaybolmuş kısayol, hizmet ve görevler otomatik ve kalıcı olarak silinecek. Devam?",
                   "Folders and entries of removed programs, plus shortcuts, services and tasks whose target is gone, will be permanently deleted. Continue?"))) return;
        Status(L("Eski kalıntılar temizleniyor", "Cleaning old leftovers"), L("Taranıyor...", "Scanning..."));
        LoadList();
        int total = 0;
        foreach (var p in Removed()) { Clean(p, null, true); total += count; }
        count = 0;
        Group(null);
        Sweep(Missing, false);
        total += count;
        Log(L("Bitti. ", "Done. ") + total + L(" eski kalıntı silindi.", " old leftovers deleted."));
        LoadList();
    }

    static bool Missing(string path) {
        try {
            if (!Regex.IsMatch(path, @"^[A-Za-z]:\\") || path.Contains(@"\WindowsApps\") || Under(path, Folder(Environment.SpecialFolder.Windows))) return false;
            var drive = new DriveInfo(path.Substring(0, 1));
            string big = Environment.GetEnvironmentVariable("ProgramW6432"), small = Environment.GetEnvironmentVariable("ProgramFiles(x86)");
            if (!string.IsNullOrEmpty(big) && !string.IsNullOrEmpty(small) && Under(path, big)) {
                string other = small + path.Substring(big.TrimEnd('\\').Length);
                if (File.Exists(other) || Directory.Exists(other)) return false;
            }
            if (drive.DriveType != DriveType.Fixed || !drive.IsReady) return false;
            try { File.GetAttributes(path); return false; } // erişim engeli dış catch'e düşer: silinmez
            catch (FileNotFoundException) { return true; }
            catch (DirectoryNotFoundException) { return true; }
        } catch { return false; }
    }

    // Hedefi 'dead' koşuluna uyan başlangıç, App Paths, güvenlik duvarı, hizmet, görev ve kısayollar
    void Sweep(Func<string, bool> dead, bool paths = true) {
        foreach (var r in Roots()) {
            foreach (var run in new[] { RUN, RUN + "Once" })
            using (var k = Base(r.Item1, r.Item2).OpenSubKey(run, true))
                if (k != null) foreach (var v in k.GetValueNames())
                    if (dead(Exe(Str(k, v)))) Try(L("Başlangıç: ", "Startup: ") + v, () => k.DeleteValue(v));
            using (var k = Base(r.Item1, r.Item2).OpenSubKey(APPS))
                if (k != null) foreach (var s in k.GetSubKeyNames()) {
                    string target; using (var a = k.OpenSubKey(s)) target = a == null ? "" : Str(a, "").Trim('"');
                    if (dead(target)) DeleteKey(r.Item1, r.Item2, APPS + "\\" + s);
                }
        }
        Classes(dead);
        if (paths) {
        Paths(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Session Manager\Environment", dead);
        Paths(RegistryHive.CurrentUser, "Environment", dead);
        }
        var lm = Base(RegistryHive.LocalMachine, RegistryView.Registry64);
        using (var k = lm.OpenSubKey(FW, true))
            if (k != null) foreach (var v in k.GetValueNames()) {
                var m = Regex.Match(Str(k, v), @"\|App=([^|]+)");
                if (m.Success && dead(Environment.ExpandEnvironmentVariables(m.Groups[1].Value))) Try(L("Güvenlik duvarı kuralı: ", "Firewall rule: ") + m.Groups[1].Value, () => k.DeleteValue(v));
            }
        using (var k = lm.OpenSubKey(SVC))
            foreach (var s in k.GetSubKeyNames()) {
                Pump();
                string img = ""; try { using (var a = k.OpenSubKey(s)) img = Exe(Str(a, "ImagePath")); } catch { }
                if (dead(img)) Try(L("Hizmet: ", "Service: ") + s, () => { Cmd("sc.exe", "stop \"" + s + "\""); System.Threading.Thread.Sleep(2000); if (Cmd("sc.exe", "delete \"" + s + "\"") != 0) throw new Exception(L("silinemedi", "could not delete")); });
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
                        if (++i % 100 == 0) Pump();
                        if (parent == "" && (name.StartsWith(".") || ("* CLSID Directory Folder Drive Applications exefile txtfile inifile inffile htmlfile xmlfile batfile cmdfile comfile piffile lnkfile regfile " +
                            "jpegfile pngfile giffile mp3file http https ftp mailto Unknown SystemFileAssociations").Split(' ').Contains(name, StringComparer.OrdinalIgnoreCase))) continue;
                        string key = parent == "" ? name : parent + "\\" + name;
                        var targets = subs.Select(x => Command(c, key + "\\" + x)).Where(t => t != "").ToList();
                        if (targets.Count > 0 && targets.All(dead)) DeleteKey(r.Item1, r.Item2, @"SOFTWARE\Classes\" + key);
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
                string t;
                try { t = ((dynamic)shell).CreateShortcut(f).TargetPath; } catch { continue; }
                if (dead(t)) Try(L("Kısayol: ", "Shortcut: ") + f, () => File.Delete(f));
            }
            foreach (var d in Directory.GetDirectories(dir)) {
                if ((File.GetAttributes(d) & FileAttributes.ReparsePoint) != 0) continue;
                int before = count; Links(d, shell, dead);
                if (count > before && Safe(d) && !Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d);
            }
        } catch { }
    }

    void Tasks(string dir, string prefix, Func<string, bool> dead) {
        try {
            foreach (var f in Directory.GetFiles(dir)) {
                Pump(); string xml; try { xml = File.ReadAllText(f); } catch { continue; }
                var m = Regex.Match(xml, "<Command>(.*?)</Command>");
                if (!m.Success) continue;
                string c = Exe(System.Net.WebUtility.HtmlDecode(m.Groups[1].Value));
                string tn = prefix + "\\" + Path.GetFileName(f);
                if (!tn.StartsWith(@"\Microsoft\") && dead(c)) Try(L("Görev: ", "Task: ") + tn, () => { if (Cmd("schtasks.exe", "/delete /tn \"" + tn + "\" /f") != 0) throw new Exception(L("silinemedi", "could not delete")); });
            }
            foreach (var d in Directory.GetDirectories(dir)) Tasks(d, prefix + "\\" + Path.GetFileName(d), dead);
        } catch { }
    }

    static int Cmd(string exe, string args) {
        using (var p = Process.Start(new ProcessStartInfo(exe, args) { CreateNoWindow = true, UseShellExecute = false })) { p.WaitForExit(15000); return p.HasExited ? p.ExitCode : -1; }
    }
    int fails;
    void Try(string what, Action a) {
        try { a(); count++; Record(what, null); } catch (Exception x) { fails++; Record(what, x.Message); }
    }
    void DeleteKey(RegistryHive h, RegistryView v, string path) {
        var b = Base(h, v);
        using (var k = b.OpenSubKey(path)) if (k == null) return;
        Try(L("Kayıt: ", "Registry: ") + h + "\\" + path, () => b.DeleteSubKeyTree(path, false));
    }
    static void DeleteDir(string d) {
        if (!Directory.Exists(d)) return;
        if ((File.GetAttributes(d) & FileAttributes.ReparsePoint) != 0) { Directory.Delete(d); return; }
        // kilitli bir dosya diğerlerinin silinmesini durdurmaz; kalan varsa sondaki Delete hata verir
        foreach (var f in Directory.GetFiles(d)) try { File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); } catch { }
        foreach (var s in Directory.GetDirectories(d)) try { DeleteDir(s); } catch { }
        Directory.Delete(d);
    }
}
