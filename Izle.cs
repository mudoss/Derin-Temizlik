using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

// Kurulumu izleme ekranı
partial class App {
    void Monitor() {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = L("Kurulum dosyası", "Installer") + "|*.exe;*.msi" };
        if (dialog.ShowDialog() != true) return;
        string title = Path.GetFileName(dialog.FileName);
        Status(title, L("Kurulumdan önceki durum kaydediliyor...", "Recording the state before installation..."));
        var before = Baseline();
        var tracked = new HashSet<uint>();
        using (var pr = Process.Start(dialog.FileName)) if (pr != null) tracked.Add((uint)pr.Id);
        Status(title, L("Kurulumu tamamla. Bitince otomatik algılanır.", "Finish the installation. The end is detected automatically."));
        Get<Button>("SkipBtn").Content = L("İzlemeyi iptal et", "Cancel monitoring");
        Get<Button>("DoneBtn").Content = L("Kurulum bitti", "Installation finished");
        Get<StackPanel>("BusyButtons").Visibility = Visibility.Visible;
        Pointer(null);
        skip = finished = false;
        double idle = 0;
        while (!skip && !finished && idle < 10) {
            for (int i = 0; i < 4; i++) { Thread.Sleep(50); Pump(); }
            idle = Running(tracked) ? 0 : idle + 0.2;
        }
        Get<StackPanel>("BusyButtons").Visibility = Visibility.Collapsed;
        Pointer(System.Windows.Input.Cursors.Wait);
        Language();
        if (skip) return;
        Status(title, L("Kurulumdan sonraki durum karşılaştırılıyor...", "Comparing the state after installation..."));
        HashSet<ulong> ignored;
        var added = Added(before, out ignored);
        var known = progs.Select(p => p.Name).ToList();
        LoadList();
        var fresh = progs.Where(p => !known.Contains(p.Name)).Select(p => p.Name).FirstOrDefault() ?? Path.GetFileNameWithoutExtension(dialog.FileName);
        Directory.CreateDirectory(TraceFolder());
        File.WriteAllLines(TraceFile(fresh), added.ToArray());
        Log(fresh + L(" için kurulum izi kaydedildi: ", ": installation trace saved: ") + added.Count + L(" yeni öğe.", " new items."));
    }
}
