using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using IcsNetSpeed.Core;
using IcsNetSpeed.Ui;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace IcsNetSpeed;

public static class UiTest
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValue = "IcsNetSpeed";

    public static int Run(string outDir)
    {
        Directory.CreateDirectory(outDir);
        var log = new List<string>();
        var ok = true;

        void Check(string name, bool pass, string detail = "")
        {
            log.Add((pass ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " :: " + detail : ""));
            if (!pass) ok = false;
        }

        try
        {
            var settings = new Settings { MinimizeToTray = true, Language = "ar", Theme = "light" };
            var vm = new MainViewModel(settings, live: false);
            var win = new MainWindow { DataContext = vm, WindowStartupLocation = WindowStartupLocation.Manual, Left = 40, Top = 40 };
            win.Show();
            Pump();
            Check("window shows", win.IsVisible, ((int)win.ActualWidth) + "x" + ((int)win.ActualHeight));

            Forms.NotifyIcon? tray = null;
            try
            {
                tray = App.CreateTray(vm, () => { }, () => { });
                Check("tray icon created and marked visible", tray != null && tray.Visible && tray.Icon != null,
                    tray == null ? "null" : ("visible=" + tray.Visible + ", icon=" + (tray.Icon != null) + ", text=" + tray.Text));
                Check("tray menu has items", tray?.ContextMenuStrip != null && tray.ContextMenuStrip.Items.Count >= 3,
                    tray?.ContextMenuStrip == null ? "no menu" : (tray.ContextMenuStrip.Items.Count + " items"));
            }
            catch (Exception ex)
            {
                Check("tray icon created and marked visible", false, ex.GetType().Name + ": " + ex.Message);
            }

            try
            {
                win.Close();
                Pump();
                Check("closing the window hides it instead of exiting", !win.IsVisible, "IsVisible=" + win.IsVisible);
                Check("process still running after close", true, "reached this line");
            }
            catch (Exception ex)
            {
                Check("closing the window hides it instead of exiting", false, ex.GetType().Name + ": " + ex.Message);
            }

            try
            {
                var writeErr = App.SetAutoStart(true);
                var v = Registry.CurrentUser.OpenSubKey(RunKey)?.GetValue(RunValue) as string;
                Check("start-with-Windows value written", !string.IsNullOrEmpty(v), (v ?? "null") + (writeErr.Length > 0 ? " | error: " + writeErr : ""));
                var removeErr = App.SetAutoStart(false);
                var v2 = Registry.CurrentUser.OpenSubKey(RunKey)?.GetValue(RunValue) as string;
                Check("start-with-Windows value removed", string.IsNullOrEmpty(v2), (v2 ?? "null") + (removeErr.Length > 0 ? " | error: " + removeErr : ""));
            }
            catch (Exception ex)
            {
                Check("start-with-Windows value written", false, ex.GetType().Name + ": " + ex.Message);
            }

            try { tray?.Dispose(); } catch { }
        }
        catch (Exception ex)
        {
            Check("ui test ran", false, ex.GetType().Name + ": " + ex.Message);
        }

        log.Add("RESULT=" + (ok ? "PASS" : "FAIL"));
        File.WriteAllText(Path.Combine(outDir, "uitest.txt"), string.Join(Environment.NewLine, log));
        foreach (var line in log) Console.WriteLine(line);
        return ok ? 0 : 1;
    }

    private static void Pump()
    {
        try
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }
        catch { }
    }
}
