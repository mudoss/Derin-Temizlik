using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

class Row {
    public string Name { get; set; } public string Size { get; set; } public string Letter { get; set; }
    public string Publisher { get; set; } public string Version { get; set; } public string Date { get; set; }
    public ImageSource Icon { get; set; } public Visibility LetterShow { get; set; } public Prog P;
}

partial class App {
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);
    List<Prog> progs = new List<Prog>(); int count; bool busy, win11, showSystem; Window settings; List<Prog> store;
    Window win; ListView list; TextBox search;
    Dictionary<string, ImageSource> icons = new Dictionary<string, ImageSource>();

    T Get<T>(string n) { return (T)win.FindName(n); }
    Prog Selected { get { var r = list.SelectedItem as Row; return r == null ? null : r.P; } }

    App() {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Ui.xaml")) win = (Window)XamlReader.Load(s);
        win11 = Read("stil.txt", Environment.OSVersion.Version.Build >= 22000 ? "11" : "10") == "11";
        Get<Button>("StyleBtn").Click += (s, e) => { win11 = !win11; Theme(win); Save("stil.txt", win11 ? "11" : "10"); };
        Get<RadioButton>("ProgTab").Checked += (s, e) => Busy(Fill);
        Get<RadioButton>("StoreTab").Checked += (s, e) => Busy(Fill);
        list = Get<ListView>("List"); search = Get<TextBox>("Search");
        Settings();
        Click("UninstallBtn", () => Remove(false));
        list.MouseDoubleClick += (s, e) => {
            // yalnızca bir program satırına sol çift tık; onay penceresi yine çıkar
            var source = e.OriginalSource as DependencyObject;
            if (e.ChangedButton == MouseButton.Left && source != null && ItemsControl.ContainerFromElement(list, source) is ListViewItem) Busy(() => Remove(false));
        };
        Get<Button>("SkipBtn").Click += (s, e) => skip = true;
        Get<Button>("DoneBtn").Click += (s, e) => finished = true; Click("ForceBtn", () => Remove(true));
        Click("FolderBtn", RemoveFolder); Click("OrphanBtn", Orphans); Click("MonitorBtn", Monitor); Click("RefreshBtn", () => { store = null; LoadList(); });
        search.TextChanged += (s, e) => { Get<TextBlock>("Hint").Visibility = search.Text == "" ? Visibility.Visible : Visibility.Hidden; Fill(); };
        list.SelectionChanged += (s, e) => Select();
        UserPreferenceChangedEventHandler pref = (s, e) => win.Dispatcher.BeginInvoke((Action)(() => Theme(win)));
        SystemEvents.UserPreferenceChanged += pref;
        win.Closed += (s, e) => SystemEvents.UserPreferenceChanged -= pref;
        win.Closing += (s, e) => e.Cancel = busy;
        win.PreviewKeyDown += (s, e) => { if (busy) e.Handled = true; };
        NoFlash(win);
        win.SourceInitialized += (s, e) => Theme(win);
        win.ContentRendered += (s, e) => Busy(LoadList);
    }
    void Click(string name, Action act) {
        Get<Button>(name).Click += (s, e) => Busy(act);
    }
    void Busy(Action act) {
            if (busy) return;
            busy = true; Get<Grid>("Root").IsHitTestVisible = false; Mouse.OverrideCursor = Cursors.Wait;
            try { act(); } catch (Exception x) { Log(L("Hata: ", "Error: ") + x.Message); }
            busy = false; Get<Grid>("Root").IsHitTestVisible = true; Mouse.OverrideCursor = null;
            Get<Border>("Overlay").Visibility = Visibility.Collapsed;
            ShowReport();
    }
    // İlk kare çizilene kadar pencereyi gizli tutar (DWMWA_CLOAK), beyaz parlama olmaz
    static void NoFlash(Window w) {
        Action<int> cloak = on => DwmSetWindowAttribute(new WindowInteropHelper(w).Handle, 13, ref on, 4);
        w.SourceInitialized += (s, e) => cloak(1);
        w.ContentRendered += (s, e) => cloak(0);
    }
    void Select() {
        var p = Selected;
        Get<TextBlock>("Chosen").Text = list.SelectedItems.Count > 1 ? list.SelectedItems.Count + L(" program seçildi", " programs selected") : p == null ? L("Listeden bir program seç", "Select a program from the list") : p.Name + (p.Location == "" ? "" : "  •  " + p.Location);
        Get<Button>("UninstallBtn").IsEnabled = Get<Button>("ForceBtn").IsEnabled = p != null;
    }
    static void Set(Window w, string key, Color c) { w.Resources[key] = new SolidColorBrush(c); }
    static Color Hex(string s) { return (Color)ColorConverter.ConvertFromString(s); }
    void Theme(Window w) {
        object v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
        bool dark = v is int && (int)v == 0;
        Set(w, "Bg", Hex(dark ? "#1B1C20" : "#F4F5F7")); Set(w, "Side", Hex(dark ? "#141519" : "#E9EBEF"));
        Set(w, "Card", Hex(dark ? "#25262C" : "#FFFFFF")); Set(w, "Line", Hex(dark ? "#3A3C45" : "#D5D8DF"));
        Set(w, "Fg", Hex(dark ? "#F2F2F4" : "#1A1B1F")); Set(w, "Sub", Hex(dark ? "#9A9DA8" : "#666A75"));
        Color a = Accent();
        Set(w, "Accent", a); Set(w, "Sel", Color.FromArgb(70, a.R, a.G, a.B)); Set(w, "OnAccent", a.R * 0.3 + a.G * 0.6 + a.B * 0.1 > 150 ? Colors.Black : Colors.White);
        w.Resources["R"] = new CornerRadius(win11 ? 10 : 0);
        w.Resources["Rs"] = new CornerRadius(win11 ? 6 : 0);
        Get<Button>("StyleBtn").Content = L("Stil: ", "Style: ") + "Windows " + (win11 ? "11" : "10");
        IntPtr h = new WindowInteropHelper(w).Handle;
        var source = h == IntPtr.Zero ? null : HwndSource.FromHwnd(h);
        if (source != null) source.CompositionTarget.BackgroundColor = ((SolidColorBrush)w.Resources["Bg"]).Color;
        int corner = win11 ? 2 : 1;
        if (h != IntPtr.Zero) DwmSetWindowAttribute(h, 33, ref corner, 4);
        if (w == win && settings != null) Theme(settings); int on = dark ? 1 : 0;
        if (h != IntPtr.Zero && DwmSetWindowAttribute(h, 20, ref on, 4) != 0) DwmSetWindowAttribute(h, 19, ref on, 4);
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHDefExtractIcon(string file, int index, uint flags, out IntPtr large, out IntPtr small, uint size);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    readonly Dictionary<string, ImageSource> programIcons = new Dictionary<string, ImageSource>();

    // Kayıttaki simge yoksa ya da okunamıyorsa sırayla diğer kaynaklar denenir; hiçbiri yoksa Windows'un uygulama simgesi
    ImageSource IconOf(Prog p) {
        string id = p.Key + "|" + p.Name + "|" + p.Icon;
        ImageSource img;
        if (programIcons.TryGetValue(id, out img)) return img;
        img = IconSources(p).Select(x => Extract(x.Item1, x.Item2)).FirstOrDefault(x => x != null)
            // hiç simgesi olmayan programlar Windows'un yükleyici simgesiyle görünür
            ?? FileIcon("msiexec.exe", 2);
        return programIcons[id] = img;
    }

    IEnumerable<Tuple<string, int>> IconSources(Prog p) {
        // 1) kayıttaki DisplayIcon
        var m = Regex.Match(p.Icon, @",\s*(-?\d+)\s*$");
        int index = 0;
        if (m.Success) int.TryParse(m.Groups[1].Value, out index);
        string icon = Environment.ExpandEnvironmentVariables(m.Success ? p.Icon.Substring(0, m.Index) : p.Icon).Trim().Trim('"');
        yield return Tuple.Create(icon, index);
        // 2) MSI paketinin kendi ürün simgesi
        Guid guid;
        if (p.Key != null && Guid.TryParse(p.Key, out guid))
            foreach (var r in Roots()) {
                string product = "";
                using (var k = Base(r.Item1, r.Item2).OpenSubKey(@"SOFTWARE\Classes\Installer\Products\" + Packed(guid)))
                    if (k != null) product = Str(k, "ProductIcon");
                if (product != "") yield return Tuple.Create(Environment.ExpandEnvironmentVariables(product.Split(',')[0].Trim('"')), 0);
            }
        // 3) program klasöründeki simge ve exe dosyaları (adı uyanlar önce)
        string name = Norm(Clean(p.Name)), un = Exe(p.Uninstall);
        foreach (var dir in new[] { p.Location.Trim('"'), DirOf(un), DirOf(icon) })
            foreach (var file in IconFiles(dir, name)) yield return Tuple.Create(file, 0);
        // 4) Başlat menüsündeki aynı adlı kısayolun hedefi
        foreach (var target in ShortcutTargets(name)) yield return Tuple.Create(target, 0);
        // 5) kaldırıcının kendi simgesi
        yield return Tuple.Create(un, 0);
    }

    // bozuk bir kayıt yolu listeyi düşürmesin
    static string DirOf(string path) {
        try { return path == "" ? "" : Path.GetDirectoryName(path); } catch { return ""; }
    }

    static string[] IconFiles(string dir, string name) {
        try {
            if (string.IsNullOrEmpty(dir) || !Safe(dir) || !Directory.Exists(dir)) return new string[0];
            var folders = new[] { dir }.Concat(Directory.GetDirectories(dir).Take(20));
            return folders.SelectMany(d => Directory.GetFiles(d, "*.ico").Concat(Directory.GetFiles(d, "*.exe")))
                .Where(f => !Path.GetFileName(f).StartsWith("unins", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(f => { string n = Norm(Path.GetFileNameWithoutExtension(f)); return n.Length > 2 && (name.Contains(n) || n.Contains(name)); })
                .Take(3).ToArray();
        } catch { return new string[0]; }
    }

    static List<string> ShortcutTargets(string name) {
        var found = new List<string>();
        if (name.Length < 3) return found;
        foreach (var folder in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms })
            try {
                object shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                foreach (var link in Directory.GetFiles(Folder(folder), "*.lnk", SearchOption.AllDirectories)) {
                    if (Norm(Path.GetFileNameWithoutExtension(link)) != name) continue;
                    string target = ((dynamic)shell).CreateShortcut(link).TargetPath;
                    found.Add(target);
                }
            } catch { }
        return found;
    }

    // Bazı dosyalar küçük simgeyi boş bir tuvalin ortasında verir: boş kenarlar kırpılır
    static BitmapSource Trim(BitmapSource source) {
        var bgra = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        int w = bgra.PixelWidth, h = bgra.PixelHeight, left = w, top = h, right = -1, bottom = -1;
        var px = new byte[w * h * 4];
        bgra.CopyPixels(px, w * 4, 0);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (px[(y * w + x) * 4 + 3] > 16) {
                    left = Math.Min(left, x); right = Math.Max(right, x); top = Math.Min(top, y); bottom = Math.Max(bottom, y);
                }
        int side = Math.Max(right - left + 1, bottom - top + 1);
        if (right < 0 || side > w * 0.7 || side > h) return source;
        int cx = Math.Max(0, Math.Min(w - side, (left + right + 1 - side) / 2)), cy = Math.Max(0, Math.Min(h - side, (top + bottom + 1 - side) / 2));
        return new CroppedBitmap(source, new Int32Rect(cx, cy, side, side));
    }

    ImageSource Extract(string path, int index) {
        if (string.IsNullOrEmpty(path) || !File.Exists(path) || path.EndsWith("msiexec.exe", StringComparison.OrdinalIgnoreCase)) return null;
        string key = path + "," + index;
        ImageSource img;
        if (icons.TryGetValue(key, out img)) return img;
        IntPtr large = IntPtr.Zero, small = IntPtr.Zero;
        try {
            // 256 px alınır: her ölçekte net kalır
            if (SHDefExtractIcon(path, index, 0, out large, out small, 256 | (16 << 16)) == 0 && large != IntPtr.Zero) {
                img = Imaging.CreateBitmapSourceFromHIcon(large, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                img = Trim((BitmapSource)img);
                img.Freeze();
            }
        } catch { img = null; }
        finally {
            if (large != IntPtr.Zero) DestroyIcon(large);
            if (small != IntPtr.Zero) DestroyIcon(small);
        }
        return icons[key] = img;
    }

    // Türkçede "inno" araması "Inno"yu, "indir" araması "İndir"i de bulmalı
    static bool Found(string text, string part) {
        return text.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0 || text.ToLower().Contains(part.ToLower());
    }
    void Fill() {
        bool uwp = Get<RadioButton>("StoreTab").IsChecked == true;
        Get<Button>("ForceBtn").Visibility = uwp ? Visibility.Collapsed : Visibility.Visible;
        if (uwp && store == null) {
            var loading = Get<TextBlock>("Loading");
            list.ItemsSource = null; loading.Text = L("Yükleniyor...", "Loading..."); loading.Visibility = Visibility.Visible;
            try { store = LoadStore(); } finally { loading.Visibility = Visibility.Collapsed; }
        }
        list.ItemsSource = Sorted(uwp ? store : progs).Where(q => (showSystem || !q.IsSystem) && Found(q.Name, search.Text)).Select(q => {
            var img = q.Package != null ? LogoOf(q) ?? Stock(2) : IconOf(q);
            return new Row { P = q, Publisher = q.Publisher, Version = q.Version, Date = DateText(q.Date), Name = q.Name, Size = SizeText(q.Kb),
                Icon = img, Letter = q.Name.Substring(0, 1), LetterShow = img == null ? Visibility.Visible : Visibility.Hidden };
        }).ToList();
        Get<RadioButton>("ProgTab").Content = L("Programlar (", "Programs (") + progs.Count(q => showSystem || !q.IsSystem) + ")";
        Get<RadioButton>("StoreTab").Content = L("Windows uygulamaları", "Windows apps") + (store == null ? "" : " (" + store.Count(q => showSystem || !q.IsSystem) + ")");
        Select();
    }
    static readonly System.Diagnostics.Stopwatch pumped = System.Diagnostics.Stopwatch.StartNew();
    static void Pump(bool now = false) {
        if (!now && pumped.ElapsedMilliseconds < 30) return;
        pumped.Restart();
        Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Background, new Action(() => { })); }
    void Log(string s) {
        Add(s, null, false);
        Write(s);
    }
    // silme sonucu: pencereye tür ve yol olarak, günlük dosyasına düz satır olarak
    void Record(string what, string error) {
        Add(what, error, true);
        Write((error == null ? L("Silindi - ", "Deleted - ") : L("Silinemedi - ", "Failed - ")) + what + (error == null ? "" : " (" + error + ")"));
    }
    void Write(string s) {
        Get<TextBlock>("BusyText").Text = s;
        try { File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Gıcır Gıcır.log"), DateTime.Now + "  " + s + "\r\n"); } catch { }
        Pump();
    }
    bool Ask(string text) { return Dialog(text, true); }
    Window Child(double width) {
        var d = new Window { Owner = win, Title = AppName, Width = width, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false, FontFamily = win.FontFamily };
        d.Resources.MergedDictionaries.Add(win.Resources);
        Theme(d);
        NoFlash(d);
        d.SourceInitialized += (s, e) => Theme(d);
        d.SetResourceReference(Control.BackgroundProperty, "Bg"); d.SetResourceReference(Control.ForegroundProperty, "Fg");
        return d;
    }
    bool Dialog(string text, bool yesNo) {
        var d = Child(440);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 22, 0, 0) };
        var ok = new Button { Content = yesNo ? L("Devam et", "Continue") : L("Tamam", "OK"), Style = (Style)win.Resources[typeof(Button)] };
        ok.Click += (s, e) => d.DialogResult = true;
        buttons.Children.Add(ok);
        if (yesNo) buttons.Children.Add(new Button { Content = L("Vazgeç", "Cancel"), IsCancel = true, Margin = new Thickness(10, 0, 0, 0), Style = (Style)win.Resources[typeof(Button)] });
        var panel = new StackPanel { Margin = new Thickness(24) };
        var tb = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
        tb.SetResourceReference(TextBlock.ForegroundProperty, "Fg");
        panel.Children.Add(tb); panel.Children.Add(buttons);
        d.Content = panel;
        Mouse.OverrideCursor = null;
        return d.ShowDialog() == true;
    }
    [STAThread] static void Main(string[] args) {
        if (args.Contains("/izle")) Watch(); else new Application().Run(new App().win);
    }
}
