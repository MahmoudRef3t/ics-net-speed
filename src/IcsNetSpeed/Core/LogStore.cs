using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace IcsNetSpeed.Core;

public static class LogStore
{
    private static readonly object Gate = new();
    public const string Header = "timestamp,download_mbps,upload_mbps,ping_ms,jitter_ms,data_mb,status,endpoint,error";

    public static void Append(Reading r)
    {
        lock (Gate)
        {
            try
            {
                Directory.CreateDirectory(Settings.Home);
                var sb = new StringBuilder();
                if (!File.Exists(Settings.LogPath)) sb.AppendLine(Header);
                sb.Append(r.Timestamp.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append(',')
                  .Append(r.Failed ? "" : r.DownloadMbps.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
                  .Append(r.Failed ? "" : r.UploadMbps.ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
                  .Append(r.Failed ? "" : r.PingMs.ToString("0.0", CultureInfo.InvariantCulture)).Append(',')
                  .Append(r.Failed ? "" : r.JitterMs.ToString("0.0", CultureInfo.InvariantCulture)).Append(',')
                  .Append(r.DataMB.ToString("0", CultureInfo.InvariantCulture)).Append(',')
                  .Append(r.Failed ? "fail" : "ok").Append(',')
                  .Append(Clean(r.Endpoint)).Append(',')
                  .Append(Clean(r.Error))
                  .Append('\n');
                File.AppendAllText(Settings.LogPath, sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }
    }

    private static string Clean(string? s) => (s ?? "").Replace(',', ';').Replace('\r', ' ').Replace('\n', ' ');

    private static double ParseD(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return 0;
        return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;
    }

    public static List<Reading> Load(int max = 0)
    {
        var list = new List<Reading>();
        lock (Gate)
        {
            try
            {
                if (!File.Exists(Settings.LogPath)) return list;
                var lines = File.ReadAllLines(Settings.LogPath);
                foreach (var line in lines.Skip(1))
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    var f = line.Split(',');
                    if (f.Length < 7) continue;
                    if (!DateTime.TryParseExact(f[0], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var ts)) continue;
                    var r = new Reading
                    {
                        Timestamp = ts,
                        DownloadMbps = ParseD(f[1]),
                        UploadMbps = ParseD(f[2]),
                        PingMs = ParseD(f[3]),
                        JitterMs = ParseD(f[4]),
                        DataMB = ParseD(f[5]),
                        Failed = !string.Equals(f[6].Trim(), "ok", StringComparison.OrdinalIgnoreCase),
                        Endpoint = f.Length > 7 ? f[7] : "",
                        Error = f.Length > 8 ? string.Join(",", f.Skip(8)) : ""
                    };
                    list.Add(r);
                }
            }
            catch { }
        }
        if (max > 0 && list.Count > max) list = list.Skip(list.Count - max).ToList();
        return list;
    }
}
