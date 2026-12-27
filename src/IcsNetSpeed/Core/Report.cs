using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace IcsNetSpeed.Core;

public static class Report
{
    public static string Build(IReadOnlyList<Reading> all, DateTime now)
    {
        var ar = Strings.IsArabic;
        var sb = new StringBuilder();
        var ok = all.Where(r => !r.Failed).ToList();
        var fails = all.Count - ok.Count;

        sb.AppendLine(ar ? "تقرير سرعة الإنترنت — ICS NET SPEED" : "Internet speed report — ICS NET SPEED");
        sb.AppendLine(ar ? "وقت التقرير: " + now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : "Generated: " + now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
        if (all.Count == 0)
        {
            sb.AppendLine();
            sb.AppendLine(Strings.Get("NoData"));
            return sb.ToString();
        }

        var first = all.Min(r => r.Timestamp);
        var last = all.Max(r => r.Timestamp);
        sb.AppendLine((ar ? "الفترة: " : "Period: ") + first.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " → " + last.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
        sb.AppendLine((ar ? "عدد القراءات: " : "Readings: ") + Ltr(all.Count.ToString(CultureInfo.InvariantCulture)) + (ar ? " · اختبارات فاشلة: " : " · failed: ") + Ltr(fails.ToString(CultureInfo.InvariantCulture)));
        sb.AppendLine();

        if (ok.Count > 0)
        {
            sb.AppendLine(ar ? "الملخص" : "Summary");
            sb.AppendLine("  " + Strings.Get("DownloadShort") + ": " + M(ok.Average(r => r.DownloadMbps)) + " " + Strings.Get("Avg") + " · " + M(ok.Min(r => r.DownloadMbps)) + " " + Strings.Get("Min") + " · " + M(ok.Max(r => r.DownloadMbps)) + " " + Strings.Get("Max"));
            sb.AppendLine("  " + Strings.Get("UploadShort") + ":   " + M(ok.Average(r => r.UploadMbps)) + " " + Strings.Get("Avg") + " · " + M(ok.Min(r => r.UploadMbps)) + " " + Strings.Get("Min") + " · " + M(ok.Max(r => r.UploadMbps)) + " " + Strings.Get("Max"));
            var pings = ok.Where(r => r.PingMs > 0).ToList();
            if (pings.Count > 0)
                sb.AppendLine("  " + Strings.Get("PingShort") + ":     " + Ms(pings.Average(r => r.PingMs)) + " " + Strings.Get("Avg") + " · " + Ms(pings.Min(r => r.PingMs)) + " " + Strings.Get("Min") + " · " + Ms(pings.Max(r => r.PingMs)) + " " + Strings.Get("Max"));
            sb.AppendLine();

            var worst = ok.GroupBy(r => r.Timestamp.Hour)
                          .Select(g => new { Hour = g.Key, Avg = g.Average(r => r.DownloadMbps), N = g.Count() })
                          .OrderBy(x => x.Avg)
                          .Take(5)
                          .ToList();
            sb.AppendLine(Strings.Get("WorstHours"));
            foreach (var w in worst)
                sb.AppendLine("  " + Ltr(w.Hour.ToString("00", CultureInfo.InvariantCulture) + ":00") + " — " + M(w.Avg) + " (" + N(w.N, ar ? "قراءة" : "readings") + ")");
            sb.AppendLine();

            sb.AppendLine(Strings.Get("DayAvg"));
            foreach (var d in ok.GroupBy(r => r.Timestamp.Date).OrderBy(g => g.Key))
                sb.AppendLine("  " + Ltr(d.Key.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) + " — " + Ltr(F(d.Average(r => r.DownloadMbps)) + " / " + F(d.Average(r => r.UploadMbps)) + " Mbps") + " · " + Ms(d.Average(r => r.PingMs)) + " · " + N(d.Count(), ar ? "قراءة" : "readings"));
            sb.AppendLine();
        }

        var failedRows = all.Where(r => r.Failed).OrderByDescending(r => r.Timestamp).Take(20).ToList();
        if (failedRows.Count > 0)
        {
            sb.AppendLine(ar ? "الاختبارات الفاشلة (آخر ٢٠)" : "Failed tests (last 20)");
            foreach (var f in failedRows)
                sb.AppendLine("  " + f.Timestamp.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " — " + f.Error);
            sb.AppendLine();
        }

        sb.AppendLine(ar ? "الملفات: " + Settings.LogPath : "Files: " + Settings.LogPath);
        return sb.ToString();
    }

    private static string F(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);

    private static string Ltr(string s) => "\u200E" + s + "\u200E";

    private static string M(double v) => Ltr(F(v) + " Mbps");

    private static string Ms(double v) => Ltr(F(v) + " ms");

    private static string N(int v, string unit) => Ltr(v.ToString(CultureInfo.InvariantCulture) + " " + unit);
}
