using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

class Section { public string Name; public ImageSource Icon; }
class Item { public Section Group; public string Kind = "", Text, Error; }

partial class App {
    readonly List<Item> report = new List<Item>();
    Section section;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct StockInfo { public uint Size; public IntPtr Icon; public int SysIndex, IconIndex; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Path; }
    [DllImport("shell32.dll")] static extern int SHGetStockIconInfo(int id, uint flags, ref StockInfo info);

    static ImageSource FromHandle(IntPtr h) {
        if (h == IntPtr.Zero) return null;
        var img = Imaging.CreateBitmapSourceFromHIcon(h, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        img.Freeze(); DestroyIcon(h);
        return img;
    }
    // Windows'un kendi simgeleri
    static ImageSource Stock(int id) {
        var info = new StockInfo { Size = (uint)Marshal.SizeOf(typeof(StockInfo)) };
        return SHGetStockIconInfo(id, 0x100, ref info) == 0 ? FromHandle(info.Icon) : null;
    }
    static ImageSource FileIcon(string file, int fallback) {
        IntPtr large, small;
        if (SHDefExtractIcon(Path.Combine(Environment.SystemDirectory, file), 0, 0, out large, out small, 96 | (16 << 16)) != 0 || large == IntPtr.Zero) return Stock(fallback);
        if (small != IntPtr.Zero) DestroyIcon(small);
        return FromHandle(large);
    }
    static ImageSource KindIcon(string kind) {
        string k = kind.StartsWith("Windows", StringComparison.Ordinal) ? "kayıt" : kind.ToLowerInvariant();
        Func<string, string, bool> has = (tr, en) => k.StartsWith(tr) || k.StartsWith(en);
        if (has("klasör", "folder") || has("virtualstore", "uygulama verisi") || has("app data", "wer")) return Stock(3);
        if (has("kayıt", "registry") || has("i̇z", "trace") || has("iz", "path")) return FileIcon(@"..\regedit.exe", 1);
        if (has("hizmet", "service")) return Stock(106);
        if (has("görev", "task")) return FileIcon("taskschd.dll", 106);
        if (has("güvenlik", "firewall")) return Stock(77);
        if (has("prefetch", "prefetch")) return Stock(0);
        return Stock(2); // kısayol, başlangıç, kapatılan uygulama
    }

    void Group(Prog p) {
        string name = p == null ? L("Eski kalıntılar", "Old leftovers") : p.Name;
        if (section != null && section.Name == name) return;
        section = new Section { Name = name, Icon = p == null ? Stock(31) : p.Package != null ? LogoOf(p) : IconOf(p) };
        if (section.Icon == null) section.Icon = Stock(2);
    }

    // "Tür: ayrıntı" biçimindeki satırı kayda ekler
    void Add(string what, string error, bool record) {
        int at = what.IndexOf(": ");
        // yalnızca silme kayıtları (ve "Kapatıldı") tür ve yol diye ayrılır; diğer iletiler bütün kalır
        bool split = at > 0 && at < 30 && (record || what.StartsWith(L("Kapatıldı", "Closed")));
        report.Add(new Item { Group = section, Error = error, Kind = split ? what.Substring(0, at) : record && what.StartsWith("PATH") ? "PATH" : "",
            Text = split ? what.Substring(at + 2) : what });
    }

    // Uzun yol yerine üstte ad, altında soluk renkte konum
    FrameworkElement Detail(Item i) {
        string t = i.Text.TrimEnd('\\'), main = t, where = "";
        var inner = Regex.Match(t, @"(?<=\\)[A-Za-z]:\\.*$"); // kayıt değerinin adı bir dosya yolu olabilir
        string path = inner.Success ? inner.Value : t;
        int cut = path.LastIndexOf('\\');
        if (cut > 0) { main = path.Substring(cut + 1); where = path.Substring(0, cut); }
        if (inner.Success) {
            var keys = t.Substring(0, inner.Index).TrimEnd('\\').Split('\\');
            where += "   •   " + keys[keys.Length - 1];
        }
        if (i.Error != null) where = i.Error;
        var box = new StackPanel { VerticalAlignment = VerticalAlignment.Center, ToolTip = i.Text };
        box.Children.Add(Label(main, 12.5, "Fg"));
        if (where != "") {
            var sub = Label(where, 11, "Sub");
            sub.TextWrapping = TextWrapping.NoWrap; sub.TextTrimming = TextTrimming.CharacterEllipsis;
            box.Children.Add(sub);
        }
        return box;
    }

    TextBlock Label(string text, double size, string colour) {
        var t = new TextBlock { Text = text, FontSize = size, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 8, 2) };
        t.SetResourceReference(TextBlock.ForegroundProperty, colour);
        return t;
    }
    static Grid Row(ImageSource icon, double iconSize, params UIElement[] cells) {
        var g = new Grid { MinHeight = 26 };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(iconSize + 10) });
        for (int i = 0; i < cells.Length; i++)
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = cells.Length == 2 && i == 0 ? new GridLength(120) : new GridLength(1, GridUnitType.Star) });
        g.Children.Add(new Image { Source = icon, Width = iconSize, Height = iconSize, HorizontalAlignment = HorizontalAlignment.Left });
        for (int i = 0; i < cells.Length; i++) { Grid.SetColumn(cells[i], i + 1); g.Children.Add(cells[i]); }
        return g;
    }

    // İşlem bitince yapılanları program program gösterir
    void ShowReport() {
        section = null;
        if (report.Count == 0) return;
        var items = report.ToList();
        report.Clear();
        string done = L("Bitti. ", "Done. ");
        int deleted = items.Count(i => i.Kind != "" && i.Error == null && !i.Kind.StartsWith(L("Kapatıldı", "Closed"))), failed = items.Count(i => i.Error != null);
        var last = items.LastOrDefault(i => i.Kind == "" || i.Text.StartsWith(done)) ?? items.Last();
        string title = last.Text.Replace(done, "");

        var d = Child(760);
        var panel = new DockPanel { Margin = new Thickness(22) };
        var ok = new Button { Content = L("Tamam", "OK"), IsDefault = true, IsCancel = true, HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 16, 0, 0), MinWidth = 120, Style = (Style)win.Resources[typeof(Button)] };
        DockPanel.SetDock(ok, Dock.Bottom);
        var heading = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var big = Label(title, 17, "Fg"); big.FontWeight = FontWeights.SemiBold; big.TextWrapping = TextWrapping.Wrap;
        heading.Children.Add(big);
        heading.Children.Add(Label(deleted + L(" öğe silindi", " items deleted") + (failed > 0 ? "  •  " + failed + L(" silinemedi", " failed") : ""), 12, "Sub"));
        var head = Row(Stock(failed > 0 ? 78 : 31), 40, heading);
        head.Margin = new Thickness(0, 0, 0, 16);
        DockPanel.SetDock(head, Dock.Top);
        panel.Children.Add(ok);
        panel.Children.Add(head);

        var cards = new StackPanel();
        foreach (var group in items.GroupBy(i => i.Group)) {
            var rows = group.Where(i => !i.Text.StartsWith(done) && (i != last || i.Kind != "")).ToList();
            if (group.Key == null && rows.Count == 0) continue;
            var body = new StackPanel();
            if (group.Key != null) {
                var name = Label(group.Key.Name, 14, "Fg"); name.FontWeight = FontWeights.SemiBold;
                var top = Row(group.Key.Icon, 24, name);
                top.Margin = new Thickness(0, 0, 0, rows.Count > 0 ? 8 : 0);
                body.Children.Add(top);
            }
            foreach (var i in rows) {
                var icon = i.Error != null ? Stock(78) : i.Kind == "" ? Stock(79) : KindIcon(i.Kind);
                var row = i.Kind == "" ? Row(icon, 16, Label(i.Text, 12.5, "Fg")) : Row(icon, 16, Label(i.Kind, 12, "Sub"), Detail(i));
                var line = new Border { Child = row, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 5, 0, 5) };
                line.SetResourceReference(Border.BorderBrushProperty, "Line");
                body.Children.Add(line);
            }
            var card = new Border { Child = body, Padding = new Thickness(12), Margin = new Thickness(0, 0, 0, 8) };
            card.SetResourceReference(Border.BackgroundProperty, "Card");
            card.SetResourceReference(Border.CornerRadiusProperty, "R");
            cards.Children.Add(card);
        }
        panel.Children.Add(new ScrollViewer { Content = cards, MaxHeight = 440, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
        d.Content = panel;
        d.ShowDialog();
    }
}
