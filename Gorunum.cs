using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

partial class App {
    string view = "cards", sort = "name"; bool descending;

    void Views() {
        view = Read("gorunum.txt", "cards");
        if (view == "list") view = "details";
        if (!new[] { "cards", "details" }.Contains(view)) view = "cards";
        foreach (Button item in Get<Panel>("Views").Children) {
            var b = item;
            b.Click += (s, e) => { view = (string)b.Tag; Save("gorunum.txt", view); ApplyView(); Mark(); };
        }
        foreach (var item in Get<Panel>("Header").Children.OfType<Button>().ToList()) {
            var b = item;
            b.Click += (s, e) => {
                descending = sort == (string)b.Tag && !descending; sort = (string)b.Tag;
                Headers(); Busy(Fill);
            };
        }
        Columns();
        ApplyView();
    }

    void ApplyView() {
        list.ItemTemplate = (DataTemplate)win.FindResource(view == "cards" ? "View_cards" : "View_details");
    }

    void Headers() {
        var names = new Dictionary<string, string> { { "name", L("Ad", "Name") }, { "publisher", L("Yayıncı", "Publisher") },
            { "version", L("Sürüm", "Version") }, { "size", L("Boyut", "Size") }, { "date", L("Tarih", "Date") } };
        foreach (var b in Get<Panel>("Header").Children.OfType<Button>())
            b.Content = names[(string)b.Tag] + ((string)b.Tag == sort ? (descending ? "  ▼" : "  ▲") : "");
    }

    IEnumerable<Prog> Sorted(IEnumerable<Prog> items) {
        Func<Prog, IComparable> key = p =>
            sort == "publisher" ? p.Publisher :
            sort == "version" ? Regex.Replace(p.Version, @"\d+", m => m.Value.PadLeft(10, '0')) :
            sort == "size" ? (IComparable)p.Kb :
            sort == "date" ? p.Date : p.Name;
        return descending ? items.OrderByDescending(key) : items.OrderBy(key);
    }

    static string DateText(string raw) {
        DateTime d;
        return DateTime.TryParseExact(raw, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d.ToShortDateString() : "";
    }
}
