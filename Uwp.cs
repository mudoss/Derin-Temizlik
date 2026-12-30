using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml;

partial class App {
    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] static extern int SHLoadIndirectString(string source, StringBuilder buffer, int size, IntPtr reserved);

    static string PowerShell(string script) {
        script = "$ProgressPreference='SilentlyContinue'; [Console]::OutputEncoding=[Text.Encoding]::UTF8; " + script;
        var info = new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(script)))
            { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8 };
        using (var p = Process.Start(info)) {
            var read = p.StandardOutput.ReadToEndAsync();
            while (!read.IsCompleted) { Pump(); Thread.Sleep(30); }
            return read.Result;
        }
    }

    // "ms-resource:" ile başlayan adları paketin kendi dil dosyasından çözer
    static string Resolve(string value, string name, string full) {
        if (!value.StartsWith("ms-resource:")) return value;
        string k = value.Substring(12);
        string uri = k.StartsWith("//") ? value : "ms-resource://" + name + (k.StartsWith("/") ? k : k.Contains("/") ? "/" + k : "/Resources/" + k);
        var b = new StringBuilder(512);
        return SHLoadIndirectString("@{" + full + "?" + uri + "}", b, b.Capacity, IntPtr.Zero) == 0 ? b.ToString() : "";
    }

    List<Prog> LoadStore() {
        var result = new List<Prog>();
        string text = PowerShell("Get-AppxPackage | Where-Object { -not $_.IsResourcePackage -and $_.InstallLocation } | ForEach-Object { $_.Name, $_.PackageFullName, $_.PackageFamilyName, $_.Version, $_.InstallLocation, [int]($_.IsFramework -or $_.NonRemovable -or $_.SignatureKind -eq 'System') -join '|' }");
        if (text.Trim() == "") throw new Exception(L("Windows uygulama listesi alınamadı.", "Could not get the Windows app list."));
        foreach (var line in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)) {
            var f = line.Split('|');
            if (f.Length != 6) continue;
            var p = new Prog { Name = f[0], Package = f[1], Family = f[2], Version = f[3], Location = f[4], IsSystem = f[5] == "1" };
            try {
                var x = new XmlDocument();
                x.Load(Path.Combine(f[4], "AppxManifest.xml"));
                Func<string, string> get = tag => { var n = x.SelectSingleNode("//*[local-name()='Properties']/*[local-name()='" + tag + "']"); return n == null ? "" : n.InnerText; };
                string title = Resolve(get("DisplayName"), f[0], f[1]);
                if (title != "") p.Name = title;
                p.Publisher = Resolve(get("PublisherDisplayName"), f[0], f[1]);
                p.Logo = Path.Combine(f[4], get("Logo"));
            } catch { }
            result.Add(p);
        }
        return result.OrderBy(p => p.Name).ToList();
    }

    ImageSource LogoOf(Prog p) {
        try {
            string file = Directory.GetFiles(Path.GetDirectoryName(p.Logo), Path.GetFileNameWithoutExtension(p.Logo) + "*.png")
                .Where(f => !f.Contains("contrast-")).OrderByDescending(f => new FileInfo(f).Length).First();
            var img = new BitmapImage();
            img.BeginInit(); img.CacheOption = BitmapCacheOption.OnLoad; img.DecodePixelWidth = 256; img.UriSource = new Uri(file); img.EndInit();
            // mağaza logolarında geniş boş kenar olur
            var trimmed = Trim(img);
            trimmed.Freeze();
            return trimmed;
        } catch { return null; }
    }

    void RemoveUwp(Prog p, bool ask = true) {
        if (ask && !Ask(Warning(p) + p.Name + L(" ve uygulama verileri kalıcı olarak silinecek. Devam?", " and its app data will be permanently deleted. Continue?"))) return;
        Log(L("Kaldırılıyor: ", "Removing: ") + p.Name);
        string output = PowerShell("try { Remove-AppxPackage -Package '" + p.Package + "' -ErrorAction Stop; if (-not (Get-AppxPackage -ErrorAction Stop | Where-Object PackageFamilyName -eq '" + p.Family + "')) { 'SILINDI' } } catch { $_.Exception.Message }").Trim();
        if (output != "SILINDI") { Log(L("Kaldırılamadı, veriler silinmedi. ", "Removal failed, data was kept. ") + output); return; }
        count = 0;
        string data = Path.Combine(Folder(Environment.SpecialFolder.LocalApplicationData), "Packages", p.Family);
        if (p.Family != "" && Directory.Exists(data)) Try(L("Uygulama verisi: ", "App data: ") + data, () => DeleteDir(data));
        Log(p.Name + L(" kaldırıldı.", " removed."));
        store = null;
        Fill();
    }
}
