using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;

// Kurulum izi (öncesi/sonrası farkı) ve derin kayıt taraması
partial class App {
    static readonly string[] Noise = "temp tmp cache caches logs microsoft packages crashdumps wow6432node policies".Split(' ');
    int walked;

    // Bellekte yollar değil yalnızca 8 baytlık özetleri tutulur
    static ulong Hash(string s) {
        ulong h = 14695981039346656037UL;
        foreach (var c in s) h = unchecked((h ^ char.ToUpperInvariant(c)) * 1099511628211UL);
        return h;
    }
    HashSet<ulong> Baseline() {
        var set = new HashSet<ulong>();
        Snapshot(x => set.Add(Hash(x)));
        return set;
    }
    // Öncesinde olmayan öğeler; "now" bir sonraki karşılaştırmanın başlangıcı olur
    List<string> Added(HashSet<ulong> before, out HashSet<ulong> now) {
        var set = new HashSet<ulong>(); var fresh = new List<string>();
        Snapshot(x => { ulong h = Hash(x); set.Add(h); if (!before.Contains(h)) fresh.Add(x); });
        now = set;
        return Top(fresh);
    }

    void Snapshot(Action<string> add) {
        foreach (var f in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.CommonApplicationData,
            Environment.SpecialFolder.ApplicationData, Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.Programs,
            Environment.SpecialFolder.CommonPrograms, Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory })
            if (Folder(f) != "") Files(Folder(f), add);
        Files(Path.Combine(Folder(Environment.SpecialFolder.Windows), "System32", "drivers"), add);
        foreach (var r in Roots()) Keys(r.Item1, r.Item2, "SOFTWARE", add);
        Keys(RegistryHive.LocalMachine, RegistryView.Registry64, @"SYSTEM\CurrentControlSet\Services", add);
    }
    void Files(string dir, Action<string> add) {
        try {
            if (++walked % 200 == 0) Pump();
            foreach (var item in new DirectoryInfo(dir).EnumerateFileSystemInfos()) {
                if ((item.Attributes & FileAttributes.Directory) == 0) { add("F|" + item.FullName); continue; }
                if (Noise.Contains(item.Name.ToLowerInvariant()) || (item.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                add("D|" + item.FullName);
                Files(item.FullName, add);
            }
        } catch { }
    }
    void Keys(RegistryHive h, RegistryView v, string path, Action<string> add) {
        try { using (var k = Base(h, v).OpenSubKey(path)) if (k != null) Keys(k, "K|" + (int)h + "|" + (int)v + "|" + path, add); } catch { }
    }
    void Keys(RegistryKey k, string prefix, Action<string> add) {
        if (++walked % 500 == 0) Pump();
        foreach (var n in k.GetSubKeyNames()) {
            if (Noise.Contains(n.ToLowerInvariant())) continue;
            string sub = prefix + "\\" + n;
            add(sub);
            try { using (var c = k.OpenSubKey(n)) if (c != null) Keys(c, sub, add); } catch { }
        }
    }
    // Yalnızca en üstteki yeni öğeler: yeni klasörün içindekiler ayrıca yazılmaz
    static List<string> Top(List<string> fresh) {
        var added = new HashSet<string>(fresh, StringComparer.OrdinalIgnoreCase);
        return added.Where(x => {
            int cut = x.LastIndexOf('\\');
            string parent = cut < 0 ? "" : x.Substring(0, cut);
            return !added.Contains(x.StartsWith("F|") ? "D|" + parent.Substring(Math.Min(2, parent.Length)) : parent);
        }).OrderBy(x => x).ToList();
    }

    static string TraceFolder() { return FilePath("izler"); }
    static string TraceFile(string name) { return Path.Combine(TraceFolder(), string.Join("_", name.Split(Path.GetInvalidFileNameChars())) + ".txt"); }

    // Kayıtlı izi uygular: yolu programla bağlantılı olanlar silinir, diğerleri sorulur
    void UseTrace(Prog p, List<string> dirs, List<Prog> others) {
        string n = Norm(Clean(p.Name));
        if (n.Length < 4 || !Directory.Exists(TraceFolder())) return;
        foreach (var file in Directory.GetFiles(TraceFolder(), "*.txt").Where(f => Norm(Clean(Path.GetFileNameWithoutExtension(f))) == n)) {
            var sure = new List<string>(); var maybe = new List<string>();
            foreach (var line in File.ReadAllLines(file)) {
                var x = line.Split('|');
                string path = x[x.Length - 1];
                if (x[0] != "K" && others.Any(o => Uses(o, path))) continue;
                if (x[0] == "D" && (!Directory.Exists(path) || !Safe(path))) continue;
                if (x[0] == "F" && !File.Exists(path)) continue;
                if (x[0] == "K" && (x.Length != 4 || !KeyExists(x))) continue;
                (dirs.Any(d => Under(path, d)) || Norm(path).Contains(n) ? sure : maybe).Add(line);
            }
            if (maybe.Count > 0 && Ask(L("Bunlar " + p.Name + " kurulurken eklenmiş ama adı ona benzemiyor. Silinsin mi?\n\n",
                    "These were added while " + p.Name + " was installed but do not carry its name. Delete them?\n\n")
                    + string.Join("\n", maybe.Take(20).Select(l => l.Substring(l.LastIndexOf('|') + 1)).ToArray()) + (maybe.Count > 20 ? "\n… +" + (maybe.Count - 20) : "")))
                sure.AddRange(maybe);
            int before = fails;
            foreach (var line in sure) {
                var x = line.Split('|');
                string path = x[x.Length - 1];
                if (x[0] == "K") DeleteKey((RegistryHive)int.Parse(x[1]), (RegistryView)int.Parse(x[2]), path);
                else if (x[0] == "D") { if (Directory.Exists(path)) Try(L("Klasör: ", "Folder: ") + path, () => DeleteDir(path)); }
                else if (File.Exists(path)) Try(L("Dosya: ", "File: ") + path, () => File.Delete(path));
            }
            if (fails == before) File.Delete(file);
        }
    }
    static bool KeyExists(string[] x) {
        using (var k = Base((RegistryHive)int.Parse(x[1]), (RegistryView)int.Parse(x[2])).OpenSubKey(x[3])) return k != null;
    }

    // Derin tarama: bütün kayıt defterinde program klasörünü gösteren değerler ve programın adını taşıyan anahtarlar.
    // Okuma bütün çekirdeklerde yapılır, silme ve sorma sonradan ana iş parçacığında.
    class Found_ { public readonly List<Tuple<RegistryHive, RegistryView, string, string>> Values = new List<Tuple<RegistryHive, RegistryView, string, string>>();
        public readonly List<Tuple<RegistryHive, RegistryView, string>> Named = new List<Tuple<RegistryHive, RegistryView, string>>(); }

    void Deep(Prog p, List<string> dirs) {
        string n = Norm(Clean(p.Name));
        if (n.Length < 5 || Generic.Contains(n)) n = null; // ada göre arama yapılmaz
        Status(p.Name, L("Kayıt defteri derinlemesine taranıyor...", "Deep scanning the registry..."));
        var found = new Found_();
        var roots = Roots().Select(r => Tuple.Create(r.Item1, r.Item2, "SOFTWARE"))
            .Concat(new[] { Tuple.Create(RegistryHive.LocalMachine, RegistryView.Registry64, @"SYSTEM\CurrentControlSet") }).ToList();
        var work = System.Threading.Tasks.Task.Factory.StartNew(() => {
            // iki düzey açılır ki büyük dallar çekirdeklere dengeli dağılsın
            var jobs = roots;
            for (int level = 0; level < 2; level++) {
                var next = new List<Tuple<RegistryHive, RegistryView, string>>();
                foreach (var job in jobs) Look(job, dirs, n, found, next);
                jobs = next;
            }
            System.Threading.Tasks.Parallel.ForEach(System.Collections.Concurrent.Partitioner.Create(jobs, true), job => {
                try { using (var k = Base(job.Item1, job.Item2).OpenSubKey(job.Item3)) if (k != null) Walk(k, job, dirs, n, found); } catch { }
            });
        });
        while (!work.Wait(50)) Pump();
        foreach (var key in found.Values.GroupBy(x => Tuple.Create(x.Item1, x.Item2, x.Item3))) {
            var names = new HashSet<string>(key.Select(x => x.Item4));
            Values(key.Key.Item1, key.Key.Item2, key.Key.Item3, (name, data) => names.Contains(name));
        }
        var named = found.Named.OrderBy(k => k.Item3).ToList();
        if (named.Count > 0 && Ask(L("Kayıt defterinde " + p.Name + " adını taşıyan başka anahtarlar bulundu. Silinsin mi?\n\n", "Other registry keys named like " + p.Name + " were found. Delete them?\n\n")
                + string.Join("\n", named.Take(20).Select(k => (k.Item1 == RegistryHive.CurrentUser ? "HKCU\\" : "HKLM\\") + k.Item3).ToArray())))
            foreach (var k in named) DeleteKey(k.Item1, k.Item2, k.Item3);
    }

    // Bir anahtarın değerlerine bakar, alt anahtarlarını listeye ekler
    static void Look(Tuple<RegistryHive, RegistryView, string> job, List<string> dirs, string n, Found_ found, List<Tuple<RegistryHive, RegistryView, string>> next) {
        try {
            using (var k = Base(job.Item1, job.Item2).OpenSubKey(job.Item3)) {
                if (k == null) return;
                Match(k, job, dirs, found);
                foreach (var s in Children(k, job, n, found)) next.Add(Tuple.Create(job.Item1, job.Item2, job.Item3 + "\\" + s));
            }
        } catch { }
    }
    static void Walk(RegistryKey k, Tuple<RegistryHive, RegistryView, string> job, List<string> dirs, string n, Found_ found) {
        Match(k, job, dirs, found);
        foreach (var s in Children(k, job, n, found))
            try { using (var c = k.OpenSubKey(s)) if (c != null) Walk(c, Tuple.Create(job.Item1, job.Item2, job.Item3 + "\\" + s), dirs, n, found); } catch { }
    }
    static void Match(RegistryKey k, Tuple<RegistryHive, RegistryView, string> job, List<string> dirs, Found_ found) {
        if (job.Item3.EndsWith(@"CurrentVersion\Uninstall", StringComparison.OrdinalIgnoreCase) || job.Item3.IndexOf(@"CurrentVersion\Uninstall\", StringComparison.OrdinalIgnoreCase) >= 0) return;
        foreach (var name in k.GetValueNames()) {
            string data = (k.GetValue(name) as string ?? "").Trim().TrimStart('"');
            if (data.Length > 3 && !data.Contains(";") && dirs.Any(d => data.StartsWith(d, StringComparison.OrdinalIgnoreCase) && Under(data, d)))
                lock (found) found.Values.Add(Tuple.Create(job.Item1, job.Item2, job.Item3, name));
        }
    }
    static List<string> Children(RegistryKey k, Tuple<RegistryHive, RegistryView, string> job, string n, Found_ found) {
        var list = new List<string>();
        if (job.Item3.EndsWith(@"CurrentVersion\Uninstall", StringComparison.OrdinalIgnoreCase)) return list; // diğer programların kayıtları
        // HKLM'nin 32 bit dalı kendi görünümüyle ayrıca taranır: iki kez gezilmez
        bool skip32 = job.Item1 == RegistryHive.LocalMachine && job.Item2 == RegistryView.Registry64 && job.Item3 == "SOFTWARE";
        foreach (var s in k.GetSubKeyNames()) {
            if (skip32 && s.Equals("WOW6432Node", StringComparison.OrdinalIgnoreCase)) continue;
            if (n != null && s.Length >= n.Length && SameName(s, n)) lock (found) found.Named.Add(Tuple.Create(job.Item1, job.Item2, job.Item3 + "\\" + s));
            else list.Add(s);
        }
        return list;
    }
    // Norm(s) == n ile aynı sonuç, ama her anahtar için yeni metin üretmeden
    static bool SameName(string s, string n) {
        int j = 0;
        foreach (var c in s)
            if (char.IsLetterOrDigit(c)) { if (j >= n.Length || char.ToLowerInvariant(c) != n[j]) return false; j++; }
        return j == n.Length;
    }
}
