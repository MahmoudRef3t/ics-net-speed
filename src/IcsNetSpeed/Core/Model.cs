using System;
using System.Globalization;

namespace IcsNetSpeed.Core;

public sealed class Reading
{
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public double DownloadMbps { get; set; }
    public double UploadMbps { get; set; }
    public double PingMs { get; set; }
    public double JitterMs { get; set; }
    public double DataMB { get; set; }
    public long DurationMs { get; set; }
    public bool Failed { get; set; }
    public string Endpoint { get; set; } = "";
    public string Error { get; set; } = "";

    public string TimeText => Timestamp.ToString("HH:mm", CultureInfo.InvariantCulture);
    public string DateTimeText => Timestamp.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
    public string DownloadText => Failed ? "—" : DownloadMbps.ToString("0.0", CultureInfo.InvariantCulture);
    public string UploadText => Failed ? "—" : UploadMbps.ToString("0.0", CultureInfo.InvariantCulture);
    public string PingText => Failed ? "—" : PingMs.ToString("0", CultureInfo.InvariantCulture);
    public string JitterText => Failed ? "—" : JitterMs.ToString("0.0", CultureInfo.InvariantCulture);
    public string StatusText => Failed ? Strings.Get("Failed") : Strings.Get("Ok");
    public string DataText => "\u200E" + DataMB.ToString("0", CultureInfo.InvariantCulture) + " MB\u200E";
    public string TooltipText => Failed ? Error : DateTimeText + " · " + DownloadMbps.ToString("0.0", CultureInfo.InvariantCulture) + " / " + UploadMbps.ToString("0.0", CultureInfo.InvariantCulture) + " Mbps · " + PingMs.ToString("0", CultureInfo.InvariantCulture) + " ms";
}
