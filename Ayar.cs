using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

partial class App {
    static bool turkish; string lang = "auto", accent = "auto";
    static readonly string[] Colours = { "auto", "#0078D4", "#4F46E5", "#8E44AD", "#D13462", "#E81123", "#F7630C", "#107C10", "#00B7C3" };

    static string L(string tr, string en) { return turkish ? tr : en; }
    static string AppName { get { return L("Gıcır Gıcır", "Squeaky Clean"); } }
    static string FilePath(string name) { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name); }
    static string Read(string name, string fallback) {
        try { return File.Exists(FilePath(name)) ? File.ReadAllText(FilePath(name)).Trim() : fallback; } catch { return fallback; }
    }
    void Save(string name, string value) {
        try { File.WriteAllText(FilePath(name), value); } catch (Exception x) { Dialog(L("Ayar kaydedilemedi: ", "Could not save setting: ") + x.Message, false); }
    }

    Color Accent() {
        if (accent != "auto") try { return Hex(accent); } catch { }
        object v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\DWM", "AccentColor", null);
        if (v is int) { int c = (int)v; return Color.FromRgb((byte)c, (byte)(c >> 8), (byte)(c >> 16)); }
        return Hex("#0078D4");
    }

    static string Warning(Prog p) {
        return !p.IsSystem ? "" : L("DİKKAT: Bu bir sistem bileşeni. Kaldırmak Windows'u veya başka programları bozabilir.\n\n",
            "WARNING: This is a system component. Removing it may break Windows or other programs.\n\n");
    }

    void Settings() {
        lang = Read("dil.txt", "auto"); accent = Read("renk.txt", "auto");
        var panel = Get<WrapPanel>("Swatches");
        foreach (var colour in Colours) {
            var b = new Button { Tag = colour, Width = 30, Height = 30, Padding = new Thickness(0), Margin = new Thickness(0, 0, 8, 8) };
            if (colour == "auto") b.Content = "A"; else b.Background = new SolidColorBrush(Hex(colour));
            b.Click += (s, e) => { accent = (string)b.Tag; Save("renk.txt", accent); Theme(win); Mark(); };
            panel.Children.Add(b);
        }
        foreach (var pair in new[] { new[] { "LangAuto", "auto" }, new[] { "LangTr", "tr" }, new[] { "LangEn", "en" } }) {
            string value = pair[1];
            Get<Button>(pair[0]).Tag = value;
            Get<Button>(pair[0]).Click += (s, e) => { lang = value; Save("dil.txt", value); Language(); Busy(Fill); };
        }
        var host = Get<ContentControl>("SettingsHost");
        var body = (UIElement)host.Content;
        host.Content = null;
        Get<Button>("GearBtn").Click += (s, e) => {
            var d = Child(268);
            d.Title = L("Ayarlar", "Settings"); d.Width = double.NaN; d.SizeToContent = SizeToContent.WidthAndHeight;
            d.PreviewKeyDown += (o, k) => { if (k.Key == System.Windows.Input.Key.Escape) d.Close(); };
            d.Content = body; settings = d;
            d.ShowDialog();
            d.Content = null; settings = null;
        };
        showSystem = Read("sistem.txt", "0") == "1";
        Get<Button>("SystemBtn").Click += (s, e) => { showSystem = !showSystem; Save("sistem.txt", showSystem ? "1" : "0"); Language(); Busy(Fill); };
        deep = Read("derin.txt", "1") == "1";
        Get<Button>("DeepBtn").Click += (s, e) => { deep = !deep; Save("derin.txt", deep ? "1" : "0"); Language(); };
        auto = Read("otomatik.txt", "1") == "1";
        win.ContentRendered += (s, e) => Autostart(auto);
        Get<Button>("AutoBtn").Click += (s, e) => { auto = !auto; Save("otomatik.txt", auto ? "1" : "0"); Autostart(auto); Language(); };
        Views();
        Language();
    }

    void Language() {
        turkish = lang == "tr" || (lang == "auto" && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr");
        win.Title = AppName;
        Get<TextBlock>("AppTitle").Text = AppName;
        Get<TextBlock>("Slogan").Text = L("İz bırakmadan kaldır", "Uninstall without a trace");
        Get<Button>("FolderBtn").Content = L("Klasörden zorla kaldır", "Force remove a folder");
        Get<Button>("OrphanBtn").Content = L("Eski kalıntıları temizle", "Clean old leftovers");
        Get<Button>("RefreshBtn").Content = L("Listeyi yenile", "Refresh list");
        Get<TextBlock>("Hint").Text = L("Program ara...", "Search programs...");
        Get<Button>("UninstallBtn").Content = L("Kaldır", "Uninstall");
        Get<Button>("SkipBtn").Content = L("Vazgeç, sıradakine geç", "Skip");
        Get<Button>("DoneBtn").Content = L("Kaldırma bitti", "It has finished");
        Get<Button>("ForceBtn").Content = L("Zorla kaldır", "Force remove");
        Get<TextBlock>("AccentLabel").Text = L("Vurgu rengi (A: sistem)", "Accent colour (A: system)");
        Get<TextBlock>("LangLabel").Text = L("Dil", "Language");
        Get<Button>("LangAuto").Content = L("Sistem", "System");
        Get<Button>("StyleBtn").Content = L("Stil: ", "Style: ") + "Windows " + (win11 ? "11" : "10");
        Get<Button>("GearBtn").ToolTip = L("Ayarlar", "Settings");
        Get<TextBlock>("ViewLabel").Text = L("Görünüm", "View");
        foreach (var pair in new[] { new[] { "ViewCards", L("Kartlar", "Cards") },
            new[] { "ViewDetails", L("Ayrıntılar", "Details") } })
            Get<Button>(pair[0]).Content = pair[1];
        Get<Button>("SystemBtn").Content = L("Sistem bileşenleri: ", "System components: ") + (showSystem ? L("Açık", "On") : L("Kapalı", "Off"));
        Get<Button>("MonitorBtn").Content = L("Kurulumu izle", "Monitor an install");
        Get<Button>("DeepBtn").Content = L("Derin tarama: ", "Deep scan: ") + (deep ? L("Açık", "On") : L("Kapalı", "Off"));
        Get<Button>("AutoBtn").Content = L("Otomatik izleme: ", "Auto monitor: ") + (auto ? L("Açık", "On") : L("Kapalı", "Off"));
        Headers();
        if (settings != null) settings.Title = L("Ayarlar", "Settings");
        Mark();
    }

    // Seçili renk ve dili kalın çerçeveyle gösterir
    void Mark() {
        foreach (var panel in new[] { "Swatches", "Langs", "Views" })
            foreach (Button b in Get<Panel>(panel).Children) {
                bool on = (string)b.Tag == (panel == "Swatches" ? accent : panel == "Views" ? view : lang);
                if (on) { b.BorderThickness = new Thickness(3); b.SetResourceReference(Control.BorderBrushProperty, "Fg"); }
                else { b.ClearValue(Control.BorderThicknessProperty); b.ClearValue(Control.BorderBrushProperty); }
            }
    }
}
