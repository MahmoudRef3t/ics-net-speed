using System;
using System.Windows;
using System.Windows.Media;

namespace IcsNetSpeed.Ui;

public static class ThemeManager
{
    public static string Current { get; private set; } = "light";
    public static event Action? Changed;

    public static void Apply(string theme, ResourceDictionary? target = null)
    {
        Current = string.Equals(theme, "dark", StringComparison.OrdinalIgnoreCase) ? "dark" : "light";
        var d = target ?? Application.Current.Resources;
        var dark = Current == "dark";
        Set(d, "BgBrush", dark ? "#14171B" : "#F4F6F8");
        Set(d, "CardBrush", dark ? "#1C2026" : "#FFFFFF");
        Set(d, "CardAltBrush", dark ? "#20252B" : "#FAFBFC");
        Set(d, "BorderBrush", dark ? "#2A3037" : "#E1E5EA");
        Set(d, "TextBrush", dark ? "#E8ECF1" : "#17202B");
        Set(d, "MutedBrush", dark ? "#98A2AE" : "#66707C");
        Set(d, "AccentBrush", dark ? "#4C8DFF" : "#2F6FED");
        Set(d, "AccentSoftBrush", dark ? "#1B2A45" : "#E8EFFD");
        Set(d, "AccentTextBrush", dark ? "#0E1420" : "#FFFFFF");
        Set(d, "GridBrush", dark ? "#262C33" : "#EDF0F3");
        Set(d, "ChartDownloadBrush", dark ? "#4C8DFF" : "#2F6FED");
        Set(d, "ChartPingBrush", dark ? "#F0A05A" : "#E8833A");
        Set(d, "OkBrush", dark ? "#35C08A" : "#1E9E6A");
        Set(d, "FailBrush", dark ? "#FF6B6B" : "#D64545");
        Set(d, "FailSoftBrush", dark ? "#3A2020" : "#FDEDED");
        Set(d, "OkSoftBrush", dark ? "#173229" : "#E8F6F0");
        Changed?.Invoke();
    }

    private static void Set(ResourceDictionary d, string key, string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        d[key] = brush;
    }

    public static Brush Brush(string key)
    {
        if (Application.Current != null && Application.Current.Resources.Contains(key))
            return (Brush)Application.Current.Resources[key];
        return Brushes.Gray;
    }
}
