using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class App {
    readonly List<string> report = new List<string>();

    // İşlem bitince yapılanları ayrı pencerede gösterir; son satır başlık olur
    void ShowReport() {
        if (report.Count == 0) return;
        var lines = report.ToList();
        report.Clear();
        var d = Child(640);
        var panel = new DockPanel { Margin = new Thickness(24) };
        var ok = new Button { Content = L("Tamam", "OK"), IsDefault = true, IsCancel = true, HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 16, 0, 0), MinWidth = 110, Style = (Style)win.Resources[typeof(Button)] };
        DockPanel.SetDock(ok, Dock.Bottom);
        var head = new TextBlock { Text = lines.Last(), FontSize = 16, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
        head.SetResourceReference(TextBlock.ForegroundProperty, "Fg");
        DockPanel.SetDock(head, Dock.Top);
        panel.Children.Add(ok);
        panel.Children.Add(head);
        if (lines.Count > 1) {
            var box = new TextBox { Text = string.Join("\r\n", lines.Take(lines.Count - 1)), IsReadOnly = true, BorderThickness = new Thickness(0),
                Padding = new Thickness(10), Margin = new Thickness(0, 14, 0, 0), MaxHeight = 360, FontFamily = new FontFamily("Consolas"), FontSize = 12,
                TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            box.SetResourceReference(Control.BackgroundProperty, "Card");
            box.SetResourceReference(Control.ForegroundProperty, "Fg");
            panel.Children.Add(box);
        }
        d.Content = panel;
        d.ShowDialog();
    }
}
