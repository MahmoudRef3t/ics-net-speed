using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using IcsNetSpeed.Core;
using IcsNetSpeed.Ui;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace IcsNetSpeed;

public partial class App : Application
{
    private Mutex? _mutex;
    private Forms.NotifyIcon? _tray;
    private MainWindow? _window;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var args = e.Args;
        var home = Arg(args, "--home");
        if (!string.IsNullOrWhiteSpace(home)) Settings.Home = home!;
        var lang = Arg(args, "--lang");
        var theme = Arg(args, "--theme");

        if (args.Contains("--selftest"))
        {
            var code = SelfTest(args);
            Environment.Exit(code);
            return;
        }
        if (args.Contains("--uitest"))
        {
            try { NativeMethods.AttachConsole(-1); } catch { }
            var dir = Arg(args, "--uitest") ?? "uitest";
            var code = UiTest.Run(string.IsNullOrWhiteSpace(dir) ? "uitest" : dir);
            Environment.Exit(code);
            return;
        }
        if (args.Contains("--shots"))
        {
            var dir = Arg(args, "--shots") ?? "screenshots";
            var code = ShotRenderer.RunAll(dir);
            Environment.Exit(code);
            return;
        }

        DispatcherUnhandledException += (_, ev) => { Log(ev.Exception); ev.Handled = true; };
        AppDomain.CurrentDomain.UnhandledException += (_, ev) => Log(ev.ExceptionObject as Exception);

        bool created;
        _mutex = new Mutex(true, "IcsNetSpeed_single_instance", out created);
        if (!created) { Shutdown(0); return; }

        var s = Settings.Load();
        if (!string.IsNullOrWhiteSpace(lang)) s.Language = lang!;
        if (!string.IsNullOrWhiteSpace(theme)) s.Theme = theme!;
        var vm = new MainViewModel(s);
        var win = new MainWindow { DataContext = vm };
        _window = win;
        MainWindow = win;
        vm.AutoStartChanged += on => { var err = SetAutoStart(on); if (err.Length > 0) Log(new Exception("autostart: " + err)); };
        SetupTray(vm);
        win.Show();
        vm.Start();
    }

    private static string? Arg(string[] args, string name)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (!string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) continue;
            if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal)) return args[i + 1];
            return "";
        }
        return null;
    }

    private int SelfTest(string[] args)
    {
        try { NativeMethods.AttachConsole(-1); } catch { }
        var dataMb = int.TryParse(Arg(args, "--data-mb"), out var d) ? d : 2;
        var endpoint = Arg(args, "--endpoint");
        var expectFail = args.Contains("--expect-fail");
        var noFallback = args.Contains("--no-fallback");

        var engine = new SpeedTestEngine();
        if (!string.IsNullOrWhiteSpace(endpoint)) engine.PrimaryBase = endpoint!;
        engine.UseFallback = !noFallback;

        var watch = System.Diagnostics.Stopwatch.StartNew();
        Reading r;
        try
        {
            r = engine.RunAsync(dataMb, stage => Console.WriteLine("stage: " + stage), CancellationToken.None).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            r = new Reading { Timestamp = DateTime.Now, Failed = true, Error = ex.GetType().Name + ": " + ex.Message, DataMB = dataMb };
        }
        watch.Stop();
        LogStore.Append(r);

        var all = LogStore.Load();
        try
        {
            Directory.CreateDirectory(Settings.Home);
            File.WriteAllText(Settings.ReportPath, Report.Build(all, DateTime.Now));
        }
        catch { }

        var csvLines = 0;
        try { if (File.Exists(Settings.LogPath)) csvLines = File.ReadAllLines(Settings.LogPath).Length; } catch { }
        var csvOk = csvLines >= 2;

        var lines = new List<string>
        {
            "selftest",
            "endpoint=" + engine.PrimaryBase,
            "data_mb=" + dataMb,
            "failed=" + r.Failed,
            "download_mbps=" + r.DownloadMbps.ToString("0.00"),
            "upload_mbps=" + r.UploadMbps.ToString("0.00"),
            "ping_ms=" + r.PingMs.ToString("0.0"),
            "jitter_ms=" + r.JitterMs.ToString("0.0"),
            "elapsed_ms=" + watch.ElapsedMilliseconds,
            "error=" + r.Error,
            "csv_lines=" + csvLines,
            "csv_path=" + Settings.LogPath,
            "report_path=" + Settings.ReportPath,
        };
        var ok = csvOk && (expectFail ? r.Failed : !r.Failed);
        lines.Add("RESULT=" + (ok ? "PASS" : "FAIL"));
        try
        {
            Directory.CreateDirectory(Settings.Home);
            File.WriteAllText(Path.Combine(Settings.Home, "selftest.txt"), string.Join(Environment.NewLine, lines));
        }
        catch { }
        foreach (var l in lines) Console.WriteLine(l);
        return ok ? 0 : 1;
    }

    internal static Forms.NotifyIcon CreateTray(MainViewModel vm, Action testNow, Action exit)
    {
        var icon = new Forms.NotifyIcon();
        var exe = Environment.ProcessPath;
        icon.Icon = (exe != null ? Drawing.Icon.ExtractAssociatedIcon(exe) : null) ?? Drawing.SystemIcons.Application;
        icon.Text = "ICS NET SPEED";
        var menu = new Forms.ContextMenuStrip();
        var testItem = new Forms.ToolStripMenuItem(vm["TestNow"]);
        testItem.Click += (_, __) => testNow();
        menu.Items.Add(testItem);
        var showItem = new Forms.ToolStripMenuItem("ICS NET SPEED");
        showItem.Click += (_, __) => testNow();
        menu.Items.Add(showItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        var exitItem = new Forms.ToolStripMenuItem(vm["Exit"]);
        exitItem.Click += (_, __) => exit();
        menu.Items.Add(exitItem);
        icon.ContextMenuStrip = menu;
        icon.Visible = true;
        return icon;
    }

    private void SetupTray(MainViewModel vm)
    {
        try
        {
            _tray = CreateTray(vm, () => { ShowWindow(); _ = vm.RunTestAsync(); }, ExitApp);
            _tray.DoubleClick += (_, __) => ShowWindow();
        }
        catch (Exception ex) { Log(ex); }
    }

    private void ShowWindow()
    {
        if (_window == null) return;
        _window.Show();
        _window.WindowState = WindowState.Normal;
        _window.Activate();
    }

    public void ExitApp()
    {
        if (_tray != null) { try { _tray.Visible = false; _tray.Dispose(); } catch { } }
        if (_window != null) _window.ForceClose = true;
        Shutdown(0);
    }

    internal static string SetAutoStart(bool on)
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
            if (key == null) return "cannot open the Run key";
            if (on)
            {
                var exe = Environment.ProcessPath;
                if (string.IsNullOrEmpty(exe)) return "no process path";
                key.SetValue("IcsNetSpeed", "\"" + exe + "\"", Microsoft.Win32.RegistryValueKind.String);
            }
            else
            {
                key.DeleteValue("IcsNetSpeed", false);
            }
            return "";
        }
        catch (Exception ex)
        {
            return ex.GetType().Name + ": " + ex.Message;
        }
    }

    private static void Log(Exception? ex)
    {
        try
        {
            Directory.CreateDirectory(Settings.Home);
            File.AppendAllText(Path.Combine(Settings.Home, "error.log"),
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + ex + Environment.NewLine);
        }
        catch { }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_tray != null) { try { _tray.Visible = false; _tray.Dispose(); } catch { } }
        try { _mutex?.ReleaseMutex(); } catch { }
        base.OnExit(e);
    }
}

internal static class NativeMethods
{
    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    internal static extern bool AttachConsole(int processId);
}
