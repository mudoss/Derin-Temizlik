using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using Microsoft.Win32;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

class Setup {
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);
    const string KEY = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\DerinTemizlik";
    // Kaldırırken yalnızca bu dosyalar silinir, klasördeki başka hiçbir şeye dokunulmaz
    static readonly string[] Files = { "DerinTemizlik.exe", "DerinTemizlik.exe.config", "derintemizlik.log", "stil.txt", "dil.txt", "renk.txt", "gorunum.txt", "sutunlar.txt", "sistem.txt" };

    Window w; bool tr, chosen, done, uninstall;
    string self = Assembly.GetExecutingAssembly().Location;

    T Get<T>(string n) { return (T)w.FindName(n); }
    string L(string t, string e) { return tr ? t : e; }
    static string Installed() {
        using (var k = Registry.LocalMachine.OpenSubKey(KEY)) return k == null ? null : k.GetValue("InstallLocation") as string;
    }

    Setup(bool remove) {
        uninstall = remove;
        tr = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr";
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Setup.xaml")) w = (Window)XamlReader.Load(s);
        w.SourceInitialized += (s, e) => { int on = 1; IntPtr h = new WindowInteropHelper(w).Handle;
            if (DwmSetWindowAttribute(h, 20, ref on, 4) != 0) DwmSetWindowAttribute(h, 19, ref on, 4); };
        // Varsayılan: Program Files (C:)
        Get<TextBox>("Folder").Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "DerinTemizlik");
        Get<Button>("Tr").Click += (s, e) => { tr = chosen = true; Texts(); };
        Get<Button>("En").Click += (s, e) => { tr = false; chosen = true; Texts(); };
        Get<Button>("Browse").Click += (s, e) => {
            using (var f = new System.Windows.Forms.FolderBrowserDialog())
                if (f.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    Get<TextBox>("Folder").Text = Path.GetFileName(f.SelectedPath).Equals("DerinTemizlik", StringComparison.OrdinalIgnoreCase) ? f.SelectedPath : Path.Combine(f.SelectedPath, "DerinTemizlik");
        };
        Get<Button>("Cancel").Click += (s, e) => w.Close();
        Get<Button>("Ok").Click += (s, e) => Next();
        if (uninstall) Get<StackPanel>("Options").Visibility = Visibility.Collapsed;
        Texts();
    }

    void Texts() {
        w.Title = L("Derin Temizlik Kurulumu", "Derin Temizlik Setup");
        Get<TextBlock>("Title").Text = uninstall ? L("Derin Temizlik'i kaldır", "Uninstall Derin Temizlik") : w.Title;
        Get<TextBlock>("Info").Text = done ? (uninstall ? L("Kaldırıldı.", "Uninstalled.") : L("Kurulum tamamlandı.", "Installation complete."))
            : uninstall ? L("Program ve ayarları silinecek.", "The program and its settings will be removed.")
            : L("Programları kalıntılarıyla birlikte kaldıran araç.", "Removes programs together with their leftovers.");
        Get<TextBlock>("FolderLabel").Text = L("Kurulum klasörü", "Install folder");
        Get<Button>("Browse").Content = L("Gözat", "Browse");
        Get<CheckBox>("Desktop").Content = L("Masaüstü kısayolu oluştur", "Create desktop shortcut");
        Get<CheckBox>("StartMenu").Content = L("Başlat menüsüne ekle", "Add to Start menu");
        Get<CheckBox>("Run").Content = L("Programı çalıştır", "Run the program");
        Get<Button>("Cancel").Content = L("Vazgeç", "Cancel");
        Get<Button>("Ok").Content = done ? L("Bitir", "Finish") : uninstall ? L("Kaldır", "Uninstall") : L("Kur", "Install");
    }

    void Next() {
        try {
            if (done) {
                if (!uninstall && Get<CheckBox>("Run").IsChecked == true) Process.Start(Path.Combine(Installed(), "DerinTemizlik.exe"));
                w.Close(); return;
            }
            if (Process.GetProcessesByName("DerinTemizlik").Length > 0) { Get<TextBlock>("Info").Text = L("Önce Derin Temizlik'i kapat.", "Close Derin Temizlik first."); return; }
            if (uninstall) Uninstall(); else Install();
            done = true;
            Get<StackPanel>("Options").Visibility = Get<Button>("Cancel").Visibility = Visibility.Collapsed;
            if (!uninstall) Get<CheckBox>("Run").Visibility = Visibility.Visible;
            Texts();
        } catch (Exception x) { Get<TextBlock>("Info").Text = L("Hata: ", "Error: ") + x.Message; }
    }

    static string Link(Environment.SpecialFolder f) { return Path.Combine(Environment.GetFolderPath(f), "Derin Temizlik.lnk"); }
    static void Shortcut(string link, string exe) {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic l = shell.CreateShortcut(link);
        l.TargetPath = exe; l.WorkingDirectory = Path.GetDirectoryName(exe); l.Save();
    }

    void Install() {
        string dir = Get<TextBox>("Folder").Text.Trim();
        if (!Path.IsPathRooted(dir) || Path.GetPathRoot(dir).TrimEnd('\\') == dir.TrimEnd('\\'))
            throw new Exception(L("Sürücü kökü olmayan tam bir klasör yolu gir.", "Enter a full folder path that is not a drive root."));
        Directory.CreateDirectory(dir);
        long bytes = 0;
        foreach (var name in new[] { "DerinTemizlik.exe", "DerinTemizlik.exe.config" })
            using (var from = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (var to = File.Create(Path.Combine(dir, name))) { from.CopyTo(to); bytes += from.Length; }
        string un = Path.Combine(dir, "uninstall.exe"), exe = Path.Combine(dir, "DerinTemizlik.exe");
        File.Copy(self, un, true);
        if (chosen) File.WriteAllText(Path.Combine(dir, "dil.txt"), tr ? "tr" : "en");
        using (var k = Registry.LocalMachine.CreateSubKey(KEY)) {
            k.SetValue("DisplayName", "Derin Temizlik"); k.SetValue("DisplayVersion", "1.0"); k.SetValue("DisplayIcon", exe);
            k.SetValue("InstallLocation", dir); k.SetValue("UninstallString", "\"" + un + "\" /uninstall");
            k.SetValue("EstimatedSize", (int)((bytes + new FileInfo(un).Length) / 1024), RegistryValueKind.DWord);
            k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1);
        }
        if (Get<CheckBox>("Desktop").IsChecked == true) Shortcut(Link(Environment.SpecialFolder.CommonDesktopDirectory), exe);
        if (Get<CheckBox>("StartMenu").IsChecked == true) Shortcut(Link(Environment.SpecialFolder.CommonPrograms), exe);
    }

    void Uninstall() {
        string dir = Path.GetDirectoryName(self);
        foreach (var name in Files) File.Delete(Path.Combine(dir, name));
        File.Delete(Link(Environment.SpecialFolder.CommonDesktopDirectory));
        File.Delete(Link(Environment.SpecialFolder.CommonPrograms));
        Registry.LocalMachine.DeleteSubKeyTree(KEY, false);
        // Çalışan exe kendini silemez: kapandıktan sonra cmd siler (klasör yalnızca boşsa kalkar)
        w.Closed += (s, e) => Process.Start(new ProcessStartInfo("cmd.exe", "/c ping 127.0.0.1 -n 3 >nul & del /f /q \"" + self + "\" & rmdir \"" + dir + "\"")
            { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
    }

    [STAThread] static void Main(string[] args) {
        new Application().Run(new Setup(args.Contains("/uninstall")).w);
    }
}
