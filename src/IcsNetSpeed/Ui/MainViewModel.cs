using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using IcsNetSpeed.Core;

namespace IcsNetSpeed.Ui;

public sealed class Option
{
    public string Value { get; set; } = "";
    public string Text { get; set; } = "";
    public override string ToString() => Text;
}

public sealed class MainViewModel : INotifyPropertyChanged
{
    public Settings S { get; }
    public ObservableCollection<Reading> Readings { get; } = new();
    private readonly SpeedTestEngine _engine = new();
    private DispatcherTimer? _ticker;
    private CancellationTokenSource? _cts;
    private bool _running;
    private string _progress = "";
    private string _reportText = "";
    private int _selectedTab;
    private string _savedFlag = "";

    public event PropertyChangedEventHandler? PropertyChanged;

    public MainViewModel(Settings s, bool live = true)
    {
        S = s;
        Strings.Set(s.Language);
        ThemeManager.Apply(s.Theme);
        if (live)
        {
            foreach (var r in LogStore.Load(500)) Readings.Add(r);
            _ticker = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(20) };
            _ticker.Tick += (_, __) => Tick();
            _ticker.Start();
        }
        RebuildReport();
    }

    public string this[string key] => Strings.Get(key);
    public bool IsArabic => Strings.IsArabic;
    public FlowDirection Flow => IsArabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
    public bool IsRunning => _running;
    public string ProgressText => _progress;
    public string RunButtonText => _running ? Strings.Get("Testing") : Strings.Get("TestNow");
    public string ReportText => _reportText;
    public string HomePath => Settings.Home;
    public string LogPath => Settings.LogPath;
    public string VersionText => Strings.Get("Version") + " 1.0.0";
    public string ThemeToggleText => S.Theme == "dark" ? "☀" : "☾";
    public string LangToggleText => IsArabic ? "EN" : "ع";
    public string SavedFlag => _savedFlag;
    public string CostNote => Strings.Format("CostNote", S.DataMB);
    public int SelectedTab
    {
        get => _selectedTab;
        set { _selectedTab = value; OnPropertyChanged(nameof(SelectedTab)); }
    }

    public Reading? Latest => Readings.Count > 0 ? Readings[Readings.Count - 1] : null;

    public string DownloadValue => Latest is { Failed: false } r ? F(r.DownloadMbps) : "—";
    public string UploadValue => Latest is { Failed: false } r ? F(r.UploadMbps) : "—";
    public string PingValue => Latest is { Failed: false } r ? r.PingMs.ToString("0", CultureInfo.InvariantCulture) : "—";
    public string JitterValue => Latest is { Failed: false } r ? F(r.JitterMs) : "—";
    public string DownloadSub => AvgText(24, r => r.DownloadMbps);
    public string UploadSub => AvgText(24, r => r.UploadMbps);
    public string PingSub => AvgText(24, r => r.PingMs);
    public string JitterSub => AvgText(24, r => r.JitterMs);
    public string StatusText
    {
        get
        {
            if (_running) return string.IsNullOrEmpty(_progress) ? Strings.Get("Running") : _progress;
            var l = Latest;
            if (l == null) return Strings.Get("LastTest") + ": " + Strings.Get("Never");
            if (l.Failed) return Strings.Get("FailedHint");
            return Strings.Get("LastTest") + ": " + Ltr(l.DateTimeText + " · " + F(l.DownloadMbps) + " Mbps");
        }
    }
    public bool LastFailed => Latest is { Failed: true };
    public string NextTestText
    {
        get
        {
            if (_running) return Strings.Get("Testing");
            var last = S.LastRunUtc;
            if (last == null) return Strings.Get("ReadyHint").Replace("{0}", Strings.Get("Now"));
            var due = last.Value.AddMinutes(Math.Max(5, S.IntervalMinutes));
            var left = due - DateTime.UtcNow;
            if (left <= TimeSpan.Zero) return Strings.Get("ReadyHint").Replace("{0}", Strings.Get("Now"));
            var txt = left.TotalHours >= 1
                ? ((int)left.TotalHours).ToString(CultureInfo.InvariantCulture) + " " + Strings.Get("Hours") + " " + left.Minutes.ToString(CultureInfo.InvariantCulture) + " " + Strings.Get("Minutes")
                : Math.Max(1, (int)left.TotalMinutes).ToString(CultureInfo.InvariantCulture) + " " + Strings.Get("Minutes");
            return Strings.Get("NextIn") + ": " + txt;
        }
    }
    public IList<Reading> ChartReadings => Readings.TakeLast(48).ToList();

    public List<Option> IntervalOptions { get; private set; } = new();
    public List<Option> SizeOptions { get; private set; } = new();
    public List<Option> ThemeOptions { get; private set; } = new();
    public List<Option> LanguageOptions { get; private set; } = new();

    public string IntervalValue
    {
        get => S.IntervalMinutes.ToString(CultureInfo.InvariantCulture);
        set
        {
            if (int.TryParse(value, out var v) && v >= 5)
            {
                S.IntervalMinutes = v; S.Save(); OnPropertyChanged(nameof(IntervalValue)); OnPropertyChanged(nameof(FooterText)); OnPropertyChanged(nameof(NextTestText));
            }
        }
    }
    public string SizeValue
    {
        get => S.DataMB.ToString(CultureInfo.InvariantCulture);
        set
        {
            if (int.TryParse(value, out var v) && v >= 1)
            {
                S.DataMB = v; S.Save(); OnPropertyChanged(nameof(SizeValue)); OnPropertyChanged(nameof(CostNote)); OnPropertyChanged(nameof(FooterText));
            }
        }
    }
    public string ThemeValue
    {
        get => S.Theme;
        set
        {
            S.Theme = value == "dark" ? "dark" : "light";
            ThemeManager.Apply(S.Theme);
            S.Save();
            OnPropertyChanged(nameof(ThemeValue));
        }
    }
    public string LangValue
    {
        get => S.Language;
        set
        {
            var lang = value == "en" ? "en" : "ar";
            if (lang == S.Language) return;
            S.Language = lang;
            Strings.Set(lang);
            S.Save();
            BuildOptions();
            RebuildReport();
            OnPropertyChanged("");
        }
    }
    public bool AutoStart
    {
        get => S.AutoStart;
        set { S.AutoStart = value; S.Save(); AutoStartChanged?.Invoke(value); OnPropertyChanged(nameof(AutoStart)); }
    }
    public bool KeepInTray
    {
        get => S.MinimizeToTray;
        set { S.MinimizeToTray = value; S.Save(); OnPropertyChanged(nameof(KeepInTray)); }
    }

    public event Action<bool>? AutoStartChanged;

    public string FooterText => Strings.Get("LastTest") + ": " + Ltr(Latest?.DateTimeText ?? Strings.Get("Never")) + "   ·   " + IntervalLabel(S.IntervalMinutes) + "   ·   " + Ltr(S.DataMB.ToString(CultureInfo.InvariantCulture) + " MB") + " " + Strings.Get("DataUsed");

    private static string F(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);

    internal static string Ltr(string s) => "\u200E" + s + "\u200E";

    private string AvgText(int hours, Func<Reading, double> pick)
    {
        var since = DateTime.Now.AddHours(-hours);
        var rows = Readings.Where(r => !r.Failed && r.Timestamp >= since).ToList();
        if (rows.Count == 0) return Strings.Get("Avg24") + ": —";
        return Strings.Get("Avg24") + ": " + F(rows.Average(pick));
    }

    private string IntervalLabel(int minutes)
    {
        if (minutes >= 60)
        {
            var h = minutes / 60.0;
            var txt = h == Math.Floor(h) ? ((int)h).ToString(CultureInfo.InvariantCulture) : h.ToString("0.#", CultureInfo.InvariantCulture);
            return txt + " " + Strings.Get("Hours");
        }
        return minutes.ToString(CultureInfo.InvariantCulture) + " " + Strings.Get("Minutes");
    }

    public void BuildOptions()
    {
        IntervalOptions = new List<Option>
        {
            new() { Value = "15", Text = "15 " + Strings.Get("Minutes") },
            new() { Value = "30", Text = "30 " + Strings.Get("Minutes") },
            new() { Value = "60", Text = "1 " + Strings.Get("Hours") },
            new() { Value = "120", Text = "2 " + Strings.Get("Hours") },
            new() { Value = "240", Text = "4 " + Strings.Get("Hours") },
            new() { Value = "480", Text = "8 " + Strings.Get("Hours") },
        };
        SizeOptions = new List<Option>
        {
            new() { Value = "2", Text = "2 MB" },
            new() { Value = "4", Text = "4 MB" },
            new() { Value = "8", Text = "8 MB" },
            new() { Value = "16", Text = "16 MB" },
            new() { Value = "32", Text = "32 MB" },
        };
        ThemeOptions = new List<Option>
        {
            new() { Value = "light", Text = Strings.Get("Light") },
            new() { Value = "dark", Text = Strings.Get("Dark") },
        };
        LanguageOptions = new List<Option>
        {
            new() { Value = "ar", Text = "العربية" },
            new() { Value = "en", Text = "English" },
        };
        OnPropertyChanged(nameof(IntervalOptions));
        OnPropertyChanged(nameof(SizeOptions));
        OnPropertyChanged(nameof(ThemeOptions));
        OnPropertyChanged(nameof(LanguageOptions));
    }

    public void Start()
    {
        BuildOptions();
        if (S.RunOnLaunch && (S.LastRunUtc == null || DateTime.UtcNow - S.LastRunUtc.Value >= TimeSpan.FromMinutes(Math.Max(5, S.IntervalMinutes))))
            _ = RunTestAsync();
    }

    private void Tick()
    {
        if (_running) return;
        var last = S.LastRunUtc ?? DateTime.MinValue;
        if (DateTime.UtcNow - last >= TimeSpan.FromMinutes(Math.Max(5, S.IntervalMinutes)))
            _ = RunTestAsync();
        OnPropertyChanged(nameof(NextTestText));
    }

    public void ToggleTheme() => ThemeValue = S.Theme == "dark" ? "light" : "dark";
    public void ToggleLanguage() => LangValue = S.Language == "ar" ? "en" : "ar";

    public async Task RunTestAsync()
    {
        if (_running) return;
        _running = true;
        _progress = Strings.Get("Testing");
        NotifyRun();
        _cts = new CancellationTokenSource();
        try
        {
            var r = await _engine.RunAsync(S.DataMB, p => ReportProgress(p), _cts.Token).ConfigureAwait(true);
            LogStore.Append(r);
            Readings.Add(r);
            while (Readings.Count > 2000) Readings.RemoveAt(0);
            S.LastRunUtc = DateTime.UtcNow;
            S.Save();
        }
        catch (Exception ex)
        {
            var r = new Reading { Timestamp = DateTime.Now, Failed = true, DataMB = S.DataMB, Error = ex.Message };
            LogStore.Append(r);
            Readings.Add(r);
        }
        finally
        {
            _running = false;
            _progress = "";
            _cts?.Dispose();
            _cts = null;
            RebuildReport();
            NotifyRun();
        }
    }

    public void StopTest()
    {
        try { _cts?.Cancel(); } catch { }
    }

    private void ReportProgress(string stage)
    {
        var text = stage switch
        {
            "ping" => Strings.Get("Ping") + " …",
            "download" => Strings.Get("Download") + " …",
            "upload" => Strings.Get("Upload") + " …",
            _ => Strings.Get("Running")
        };
        var app = Application.Current;
        if (app != null && !app.Dispatcher.CheckAccess())
            app.Dispatcher.BeginInvoke(new Action(() => { _progress = text; OnPropertyChanged(nameof(ProgressText)); OnPropertyChanged(nameof(StatusText)); }));
        else
        {
            _progress = text;
            OnPropertyChanged(nameof(ProgressText));
            OnPropertyChanged(nameof(StatusText));
        }
    }

    private void NotifyRun()
    {
        OnPropertyChanged(nameof(IsRunning));
        OnPropertyChanged(nameof(RunButtonText));
        OnPropertyChanged(nameof(ProgressText));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(NextTestText));
        OnPropertyChanged(nameof(DownloadValue));
        OnPropertyChanged(nameof(UploadValue));
        OnPropertyChanged(nameof(PingValue));
        OnPropertyChanged(nameof(JitterValue));
        OnPropertyChanged(nameof(DownloadSub));
        OnPropertyChanged(nameof(UploadSub));
        OnPropertyChanged(nameof(PingSub));
        OnPropertyChanged(nameof(JitterSub));
        OnPropertyChanged(nameof(ChartReadings));
        OnPropertyChanged(nameof(FooterText));
        OnPropertyChanged(nameof(LastFailed));
    }

    public void NotifyAllPublic()
    {
        NotifyRun();
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(ReportText));
    }

    public void RebuildReport()
    {
        _reportText = IcsNetSpeed.Core.Report.Build(Readings.ToList(), DateTime.Now);
        OnPropertyChanged(nameof(ReportText));
    }

    public void SaveSettings()
    {
        S.Save();
        _savedFlag = Strings.Get("Saved") + " ✓";
        OnPropertyChanged(nameof(SavedFlag));
    }

    private void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public static MainViewModel CreateDemo(string lang, string theme, string state)
    {
        var s = new Settings { Language = lang, Theme = theme, DataMB = 8, IntervalMinutes = 60 };
        var vm = new MainViewModel(s, live: false);
        vm.BuildOptions();
        var anchor = new DateTime(2026, 12, 27, 10, 42, 0);
        var rnd = new Random(11);
        for (var i = 47; i >= 0; i--)
        {
            var t = anchor.AddHours(-i);
            var evening = t.Hour >= 18 || t.Hour <= 1;
            var down = evening ? 2.2 + rnd.NextDouble() * 3.4 : 11.5 + rnd.NextDouble() * 6.5;
            var up = evening ? 0.4 + rnd.NextDouble() * 0.9 : 1.6 + rnd.NextDouble() * 1.9;
            var ping = evening ? 55 + rnd.NextDouble() * 60 : 22 + rnd.NextDouble() * 18;
            var jit = evening ? 8 + rnd.NextDouble() * 18 : 1.5 + rnd.NextDouble() * 4;
            var r = new Reading
            {
                Timestamp = t,
                DownloadMbps = Math.Round(down, 1),
                UploadMbps = Math.Round(up, 1),
                PingMs = Math.Round(ping, 0),
                JitterMs = Math.Round(jit, 1),
                DataMB = 8,
                Endpoint = SpeedTestEngine.Cloudflare
            };
            if (i == 11) { r.Failed = true; r.Error = "HttpRequestException: The operation timed out (the line was down)"; }
            vm.Readings.Add(r);
        }
        vm.S.LastRunUtc = anchor.ToUniversalTime();
        if (state == "running")
        {
            vm._running = true;
            vm._progress = (lang == "en" ? "Downloading" : "بيحمّل") + " … 4.8 MB / 8 MB";
        }
        if (state == "settings") vm.SelectedTab = 2;
        if (state == "report") vm.SelectedTab = 1;
        vm.RebuildReport();
        return vm;
    }
}
