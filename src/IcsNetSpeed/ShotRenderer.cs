using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using IcsNetSpeed.Core;
using IcsNetSpeed.Ui;

namespace IcsNetSpeed;

public static class ShotRenderer
{
    public const int Width = 1366;
    public const int Height = 660;

    public static readonly (string File, string Lang, string Theme, string State)[] Shots =
    {
        ("01-readings-ar-light.png", "ar", "light", "normal"),
        ("02-readings-ar-dark.png", "ar", "dark", "normal"),
        ("03-readings-en-light.png", "en", "light", "normal"),
        ("04-readings-en-dark.png", "en", "dark", "normal"),
        ("05-running-ar-light.png", "ar", "light", "running"),
        ("06-report-ar-light.png", "ar", "light", "report"),
        ("07-settings-ar-light.png", "ar", "light", "settings"),
        ("08-settings-ar-dark.png", "ar", "dark", "settings"),
        ("09-report-en-light.png", "en", "light", "report"),
        ("10-failed-ar-light.png", "ar", "light", "failed"),
    };

    public static int RunAll(string outDir)
    {
        Directory.CreateDirectory(outDir);
        var failed = 0;
        foreach (var shot in Shots)
        {
            try
            {
                Render(outDir, shot.File, shot.Lang, shot.Theme, shot.State);
                Console.WriteLine("shot ok: " + shot.File);
            }
            catch (Exception ex)
            {
                failed++;
                Console.WriteLine("shot FAILED: " + shot.File + " :: " + ex.GetType().Name + ": " + ex.Message);
            }
        }
        return failed == 0 ? 0 : 1;
    }

    public static void Render(string dir, string file, string lang, string theme, string state)
    {
        Strings.Set(lang);
        ThemeManager.Apply(theme);
        var vm = MainViewModel.CreateDemo(lang, theme, state == "failed" ? "normal" : state);
        if (state == "failed")
        {
            var last = vm.Readings[vm.Readings.Count - 1];
            last.Failed = true;
            last.Error = lang == "en" ? "HttpRequestException: connection timed out" : "HttpRequestException: انتهت مهلة الاتصال";
            vm.RebuildReport();
            vm.NotifyAllPublic();
        }

        var view = new MainView { DataContext = vm, Width = Width, Height = Height };
        var host = new Border { Child = view, Width = Width, Height = Height, Background = ThemeManager.Brush("BgBrush") };
        Layout(host);
        var bmp = new RenderTargetBitmap(Width, Height, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(host);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        var path = Path.Combine(dir, file);
        using var fs = File.Create(path);
        enc.Save(fs);
    }

    private static void Layout(FrameworkElement el)
    {
        var size = new Size(Width, Height);
        el.Measure(size);
        el.Arrange(new Rect(size));
        el.UpdateLayout();
        Pump();
        el.Measure(size);
        el.Arrange(new Rect(size));
        el.UpdateLayout();
        Pump();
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
