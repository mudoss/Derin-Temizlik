using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

partial class App {
    // Yayıncı, sürüm, boyut, tarih (Ad sütunu kalan alanı alır)
    readonly double[] widths = { 170, 90, 75, 85 };

    void Columns() {
        var parts = Read("sutunlar.txt", "").Split(';');
        double v;
        if (parts.Length == 4)
            for (int i = 0; i < 4; i++)
                if (double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v >= 50 && v <= 800) widths[i] = v;
        ApplyWidths();
        var header = Get<Grid>("Header");
        for (int i = 1; i <= 4; i++) {
            int column = i;
            var thumb = new Thumb { Width = 9, Margin = new Thickness(-4, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Left,
                Cursor = Cursors.SizeWE, Template = (ControlTemplate)win.FindResource("Splitter") };
            Grid.SetColumn(thumb, column);
            thumb.DragDelta += (s, e) => Resize(column, e.HorizontalChange);
            thumb.DragCompleted += (s, e) => Save("sutunlar.txt", string.Join(";", widths.Select(w => w.ToString(CultureInfo.InvariantCulture))));
            header.Children.Add(thumb);
        }
        list.LayoutUpdated += (s, e) => { FitRows(); AlignHeader(); };
    }

    // Başlığın sütunları, ekrandaki bir satırın sütunlarıyla birebir aynı yere ve genişliğe oturtulur
    void AlignHeader() {
        var row = Find<ListViewItem>(list);
        var cells = row == null ? null : Find<Grid>(row);
        if (cells == null || cells.ActualWidth <= 0) return;
        var frame = (Border)Get<Grid>("Header").Parent;
        double left = cells.TranslatePoint(new Point(0, 0), list).X;
        double right = list.ActualWidth - left - cells.ActualWidth;
        var margin = new Thickness(left - frame.BorderThickness.Left, 0, right - frame.BorderThickness.Right, 0);
        if (Math.Abs(frame.Margin.Left - margin.Left) > 0.01 || Math.Abs(frame.Margin.Right - margin.Right) > 0.01) frame.Margin = margin;
    }

    // Listeye yalnızca tam satırlar sığar: satır yüksekliği alana bölünür, yarım satır kalmaz
    void FitRows() {
        double space = ((FrameworkElement)list.Parent).ActualHeight - ((Border)Get<Grid>("Header").Parent).ActualHeight;
        if (space <= 0) return;
        double scale = VisualTreeHelper.GetDpi(win).DpiScaleY;
        int rows = Math.Max(1, (int)(space / (view == "cards" ? 48 : 29)));
        double height = Math.Floor(space * scale / rows) / scale; // tam piksele yuvarlanır
        var old = win.Resources["RowHeight"] as double?;
        if (old == null || Math.Abs(old.Value - height) > 0.01) win.Resources["RowHeight"] = height;
        if (double.IsNaN(list.Height) || Math.Abs(list.Height - rows * height) > 0.01) list.Height = rows * height;
    }

    static T Find<T>(DependencyObject parent) where T : DependencyObject {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++) {
            var child = VisualTreeHelper.GetChild(parent, i);
            var hit = child as T ?? Find<T>(child);
            if (hit != null) return hit;
        }
        return null;
    }

    // Sürüklenen çizginin solundaki sütun büyür, sağındaki küçülür
    void Resize(int column, double dx) {
        int right = column - 1;
        double min = column == 1 ? -Math.Max(0, Get<Grid>("Header").ActualWidth - widths.Sum() - 150) : 50 - widths[right - 1];
        dx = Math.Max(min, Math.Min(dx, widths[right] - 50));
        if (column > 1) widths[right - 1] += dx;
        widths[right] -= dx;
        ApplyWidths();
    }

    void ApplyWidths() {
        for (int i = 0; i < 4; i++) win.Resources["C" + (i + 1)] = new GridLength(widths[i]);
    }

    static string SizeText(long kb) {
        return kb <= 0 ? "" : kb < 1024 ? kb + " KB" : kb >= 1048576 ? (kb / 1048576.0).ToString("0.0") + " GB" : (kb / 1024.0).ToString("0") + " MB";
    }
}
