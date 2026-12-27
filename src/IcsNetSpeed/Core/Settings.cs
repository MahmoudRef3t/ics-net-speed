using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace IcsNetSpeed.Core;

public sealed class Settings
{
    public int IntervalMinutes { get; set; } = 60;
    public int DataMB { get; set; } = 8;
    public string Language { get; set; } = "ar";
    public string Theme { get; set; } = "light";
    public bool AutoStart { get; set; }
    public bool MinimizeToTray { get; set; } = true;
    public bool RunOnLaunch { get; set; } = true;
    public DateTime? LastRunUtc { get; set; }

    [JsonIgnore] public static string Home { get; set; } = DefaultHome();
    [JsonIgnore] public static string SettingsPath => Path.Combine(Home, "settings.json");
    [JsonIgnore] public static string LogPath => Path.Combine(Home, "readings.csv");
    [JsonIgnore] public static string ReportPath => Path.Combine(Home, "report.txt");

    private static string DefaultHome()
    {
        var env = Environment.GetEnvironmentVariable("ICSNETSPEED_HOME");
        if (!string.IsNullOrWhiteSpace(env)) return env!;
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IcsNetSpeed");
    }

    public static Settings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(SettingsPath));
                if (s != null)
                {
                    if (s.IntervalMinutes < 5) s.IntervalMinutes = 60;
                    if (s.DataMB < 1) s.DataMB = 8;
                    return s;
                }
            }
        }
        catch { }
        return new Settings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Home);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }
}
