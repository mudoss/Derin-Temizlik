using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;

// Program klasörünün dışında Windows'un tuttuğu izler ve adı tam tutmayan klasör adayları
partial class App {
    const string MS = @"SOFTWARE\Microsoft\", CV = MS + @"Windows\CurrentVersion\", NT = MS + @"Windows NT\CurrentVersion\";

    // Çalıştırılabilir adları kaldırmadan ÖNCE toplanır; ortak adlar kanıt sayılmaz
    static List<string> ExeNames(Prog p) {
        var names = new List<string>();
        try {
            string loc = p.Location.TrimEnd('\\');
            if (loc != "" && Safe(loc) && Directory.Exists(loc) && Related(Norm(Path.GetFileName(loc)), Norm(Clean(p.Name)), Norm(p.Publisher)))
                names.AddRange(Directory.GetFiles(loc, "*.exe", SearchOption.AllDirectories).Select(f => Path.GetFileNameWithoutExtension(f)));
        } catch { }
        var common = "setup update updater uninstall uninst unins000 launcher helper install installer crashpadhandler python pythonw node java javaw app main service".Split(' ');
        return names.Where(n => Norm(n).Length >= 4 && !common.Contains(Norm(n))).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    static bool Near(string a, string b) { // en çok tek harf farkı
        if (Math.Abs(a.Length - b.Length) > 1) return false;
        int i = 0; while (i < a.Length && i < b.Length && a[i] == b[i]) i++;
        return a.Substring(Math.Min(a.Length, i + (a.Length >= b.Length ? 1 : 0))) == b.Substring(Math.Min(b.Length, i + (b.Length >= a.Length ? 1 : 0)));
    }

    // Benzer adlı klasörler: kesin kanıt değildir, yalnızca sorulacak adaylardır
    static Func<string, bool> Matcher(Prog p, string name, List<Prog> others) {
        string n = Norm(name), pub = Norm(p.Publisher), vendor = Norm(p.Publisher.Split(' ', ',')[0]);
        string rest = vendor != "" && n.StartsWith(vendor) ? n.Substring(vendor.Length) : n;
        var taken = others.Select(x => Norm(Clean(x.Name))).Where(t => t.Length > 3).ToList();
        return leaf => {
            string f = Norm(leaf);
            if (f.Length < 5 || n.Length < 5 || Generic.Contains(f) || pub.Contains(f) || taken.Any(t => t.Contains(f) || f.Contains(t))) return false;
            return Near(f, n) || (rest.Length >= 5 && f == rest) || ((n.Contains(f) || f.Contains(n)) && Math.Min(f.Length, n.Length) * 2 >= Math.Max(f.Length, n.Length));
        };
    }

    static IEnumerable<string> Similar(Prog p, Func<string, bool> matches) {
        string vendor = Norm(p.Publisher.Split(' ', ',')[0]);
        Func<string, bool> match = dir => matches(Path.GetFileName(dir));
        var found = new List<string>();
        foreach (var f in new[] { Environment.SpecialFolder.ApplicationData, Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.CommonApplicationData,
            Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms }) {
            try {
                foreach (var dir in Directory.GetDirectories(Folder(f))) {
                    if (match(dir) && Safe(dir)) found.Add(dir);
                    if (vendor.Length > 2 && Norm(Path.GetFileName(dir)) == vendor)
                        found.AddRange(Directory.GetDirectories(dir).Where(d => match(d) && Safe(d)));
                }
            } catch { }
        }
        return found;
    }

    // Benzer adlı ve Firma\Ürün düzenindeki Software anahtarları (yalnızca sorularak silinir)
    List<Tuple<RegistryHive, RegistryView, string>> SimilarKeys(Prog p, Func<string, bool> match, string vendorKey) {
        var found = new List<Tuple<RegistryHive, RegistryView, string>>();
        string vendor = Norm(p.Publisher.Split(' ', ',')[0]);
        foreach (var r in Roots()) {
            var paths = new List<string>();
            foreach (var n in Names(r.Item1, r.Item2, "SOFTWARE")) {
                if (match(n)) paths.Add(@"SOFTWARE\" + n);
                if (vendor.Length > 2 && Norm(n) == vendor)
                    paths.AddRange(Names(r.Item1, r.Item2, @"SOFTWARE\" + n).Where(match).Select(c => @"SOFTWARE\" + n + "\\" + c));
            }
            if (vendorKey != null) paths.Add(@"SOFTWARE\" + vendorKey);
            foreach (var path in paths.Distinct(StringComparer.OrdinalIgnoreCase))
                using (var k = Base(r.Item1, r.Item2).OpenSubKey(path))
                    if (k != null) found.Add(Tuple.Create(r.Item1, r.Item2, path));
        }
        return found;
    }

    static string Rot13(string s) {
        return new string(s.Select(c => c >= 'a' && c <= 'z' ? (char)('a' + (c - 'a' + 13) % 26) : c >= 'A' && c <= 'Z' ? (char)('A' + (c - 'A' + 13) % 26) : c).ToArray());
    }

    void Traces(Prog p, List<string> dirs, List<string> exes) {
        Func<string, bool> inside = t => dirs.Any(d => Under(t, d));
        foreach (var r in Roots()) {
            // değer adı ya da içeriği program klasörünü gösteren listeler
            Values(r.Item1, r.Item2, NT + @"AppCompatFlags\Layers", (n, v) => inside(n));
            Values(r.Item1, r.Item2, NT + @"AppCompatFlags\Compatibility Assistant\Store", (n, v) => inside(n));
            Values(r.Item1, r.Item2, @"SOFTWARE\Classes\Local Settings\Software\Microsoft\Windows\Shell\MuiCache", (n, v) => inside(n));
            Values(r.Item1, r.Item2, CV + @"Installer\Folders", (n, v) => inside(n));
            foreach (var guid in Names(r.Item1, r.Item2, CV + @"Explorer\UserAssist"))
                Values(r.Item1, r.Item2, CV + @"Explorer\UserAssist\" + guid + @"\Count", (n, v) => inside(Rot13(n)
                    .Replace("{6D809377-6AF0-444B-8957-A3773F02200E}", Folder(Environment.SpecialFolder.ProgramFiles))
                    .Replace("{7C5A40EF-A0FB-4BFC-874A-C0F2E0B9FA8E}", Folder(Environment.SpecialFolder.ProgramFilesX86))));
            // ses ayarları: değer sürücü harfsiz aygıt yolu içerir
            string audio = MS + @"Internet Explorer\LowRegistry\Audio\PolicyConfig\PropertyStore";
            foreach (var s in Names(r.Item1, r.Item2, audio))
                using (var k = Base(r.Item1, r.Item2).OpenSubKey(audio + "\\" + s))
                    if (k != null && dirs.Any(d => d.Length > 8 && Str(k, "").IndexOf(d.Substring(2) + "\\", StringComparison.OrdinalIgnoreCase) >= 0))
                        DeleteKey(r.Item1, r.Item2, audio + "\\" + s);
            string events = @"SYSTEM\CurrentControlSet\Services\EventLog\Application";
            foreach (var s in Names(r.Item1, r.Item2, events)) {
                string file; using (var k = Base(r.Item1, r.Item2).OpenSubKey(events + "\\" + s)) file = k == null ? "" : Str(k, "EventMessageFile");
                if (inside(file.Trim('"'))) DeleteKey(r.Item1, r.Item2, events + "\\" + s);
            }
            foreach (var exe in exes) {
                DeleteKey(r.Item1, r.Item2, MS + @"Tracing\" + exe + "_RASAPI32");
                DeleteKey(r.Item1, r.Item2, MS + @"Tracing\" + exe + "_RASMANCS");
                DeleteKey(r.Item1, r.Item2, MS + @"RADAR\HeapLeakDetection\DiagnosedApplications\" + exe + ".exe");
            }
            // MSI kaydı (zorla kaldırmada msiexec çalışmadığı için kalır)
            Guid id;
            if (p.Key != null && p.Uninstall.IndexOf("msiexec", StringComparison.OrdinalIgnoreCase) >= 0 && Guid.TryParse(p.Key, out id)) {
                string packed = Packed(id);
                foreach (var path in new[] { @"SOFTWARE\Classes\Installer\Products\", @"SOFTWARE\Classes\Installer\Features\", CV + @"Installer\UserData\S-1-5-18\Products\" })
                    DeleteKey(r.Item1, r.Item2, path + packed);
            }
        }
        // VirtualStore: yönetici izni olmayan yazmaların Windows'un ayırdığı kopyası
        string store = Path.Combine(Folder(Environment.SpecialFolder.LocalApplicationData), "VirtualStore");
        foreach (var d in dirs.Where(d => Under(d, Folder(Environment.SpecialFolder.ProgramFiles)) || Under(d, Folder(Environment.SpecialFolder.ProgramFilesX86))
            || Under(d, Folder(Environment.SpecialFolder.CommonApplicationData)))) {
            string copy = Path.Combine(store, d.Substring(Path.GetPathRoot(d).Length));
            if (Directory.Exists(copy)) Try("VirtualStore: " + copy, () => DeleteDir(copy));
        }
        // Prefetch ve hata raporları
        string windows = Folder(Environment.SpecialFolder.Windows), wer = Path.Combine(Folder(Environment.SpecialFolder.CommonApplicationData), "Microsoft", "Windows", "WER");
        foreach (var exe in exes) {
            try { foreach (var f in Directory.GetFiles(Path.Combine(windows, "Prefetch"), exe + ".exe-*.pf")) Try("Prefetch: " + f, () => File.Delete(f)); } catch { }
            foreach (var queue in new[] { "ReportArchive", "ReportQueue" })
                try { foreach (var d in Directory.GetDirectories(Path.Combine(wer, queue), "*_" + exe + ".exe_*")) Try("WER: " + d, () => DeleteDir(d)); } catch { }
        }
    }

    // Windows Installer'ın GUID'i ters çevrilmiş 32 karakterlik anahtar adı
    static string Packed(Guid id) {
        string s = id.ToString("N").ToUpperInvariant();
        Func<int, int, string> rev = (at, len) => new string(s.Substring(at, len).Reverse().ToArray());
        return rev(0, 8) + rev(8, 4) + rev(12, 4) + string.Concat(Enumerable.Range(0, 8).Select(i => rev(16 + i * 2, 2)).ToArray());
    }

    static string[] Names(RegistryHive h, RegistryView v, string path) {
        try { using (var k = Base(h, v).OpenSubKey(path)) return k == null ? new string[0] : k.GetSubKeyNames(); } catch { return new string[0]; }
    }
    void Values(RegistryHive h, RegistryView v, string path, Func<string, string, bool> match) {
        try {
            using (var k = Base(h, v).OpenSubKey(path, true))
                if (k != null) foreach (var n in k.GetValueNames())
                    if (match(n, Str(k, n))) Try(L("Windows izi: ", "Windows trace: ") + path + "\\" + n, () => k.DeleteValue(n));
        } catch { }
    }
}
