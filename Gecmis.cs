using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// Görülen kurulu programların geçmişi: sonradan kaybolan bir programın klasörlerini ona bağlamanın kanıtı
partial class App {
    static Dictionary<string, Prog> History() {
        var map = new Dictionary<string, Prog>(StringComparer.OrdinalIgnoreCase);
        try {
            foreach (var line in File.ReadAllLines(FilePath("programlar.txt"))) {
                var f = line.Split('\t');
                if (f.Length == 5) map[f[0]] = new Prog { Name = f[0], Publisher = f[1], Location = f[2], Uninstall = f[3], Icon = f[4] };
            }
        } catch { }
        return map;
    }
    static void Keep(Dictionary<string, Prog> map) {
        try {
            File.WriteAllLines(FilePath("programlar.txt"), map.Values.Select(p => string.Join("\t",
                new[] { p.Name, p.Publisher, p.Location, p.Uninstall, p.Icon }.Select(v => v.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ')).ToArray())).ToArray());
        } catch { }
    }
    void Remember() {
        var map = History();
        foreach (var p in progs.Where(x => !x.IsSystem)) map[p.Name] = p;
        Keep(map);
    }
    static void Forget(string name) {
        var map = History();
        if (map.Remove(name)) Keep(map);
    }

    // Çalıştırılabilir dosyası hâlâ duran program kaldırılmış sayılmaz (kaldırıcı artıkları hariç)
    static bool Alive(Prog p) {
        try {
            Func<string, bool> real = f => !Path.GetFileName(f).StartsWith("unins", StringComparison.OrdinalIgnoreCase);
            string icon = Exe(p.Icon);
            if (icon != "" && File.Exists(icon) && real(icon)) return true;
            // kaldırıcısı silinmiş olsa da klasöründe programın exe'si duruyorsa program kuruludur
            string un = Exe(p.Uninstall);
            return new[] { p.Location, un == "" ? "" : Path.GetDirectoryName(un), icon == "" ? "" : Path.GetDirectoryName(icon) }
                .Any(d => !string.IsNullOrEmpty(d) && Directory.Exists(d) && Directory.EnumerateFiles(d, "*.exe", SearchOption.AllDirectories).Any(real));
        } catch { return true; }
    }

    // Kaydı duran ama dosyaları olmayan + geçmişte görülüp artık listede olmayan programlar
    List<Prog> Removed() {
        var gone = progs.Where(p => !p.IsSystem && p.Uninstall.IndexOf("msiexec", StringComparison.OrdinalIgnoreCase) < 0 && Missing(Exe(p.Uninstall)) && !Alive(p)).ToList();
        gone.AddRange(History().Values.Where(h => !progs.Any(x => Norm(Clean(x.Name)) == Norm(Clean(h.Name))
            || (h.Location != "" && x.Location.TrimEnd('\\').Equals(h.Location.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))) && !Alive(h)));
        return gone;
    }
}
