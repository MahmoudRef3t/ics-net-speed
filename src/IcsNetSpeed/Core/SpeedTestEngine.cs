using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace IcsNetSpeed.Core;

public sealed class SpeedTestEngine
{
    public const string Cloudflare = "https://speed.cloudflare.com";
    private static readonly HttpClient Http = Create();
    private static readonly Random Rng = new();

    public string PrimaryBase { get; set; } = Cloudflare;
    public string FallbackDownloadUrl { get; set; } = "https://speedtest.tele2.net/1MB.zip";
    public bool UseFallback { get; set; } = true;

    private static HttpClient Create()
    {
        var handler = new SocketsHttpHandler
        {
            ConnectTimeout = TimeSpan.FromSeconds(10),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            AutomaticDecompression = DecompressionMethods.None,
            AllowAutoRedirect = true
        };
        var c = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("IcsNetSpeed/1.0");
        return c;
    }

    public async Task<Reading> RunAsync(int dataMB, Action<string>? progress, CancellationToken outer)
    {
        var r = new Reading { Timestamp = DateTime.Now, DataMB = dataMB };
        var watch = Stopwatch.StartNew();
        var notes = new List<string>();
        using var overall = CancellationTokenSource.CreateLinkedTokenSource(outer);
        overall.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(dataMB * 6 + 120, 120, 420)));
        var ct = overall.Token;

        try
        {
            progress?.Invoke("ping");
            try
            {
                var (ping, jitter) = await MeasurePingAsync(ct).ConfigureAwait(false);
                r.PingMs = ping;
                r.JitterMs = jitter;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                notes.Add("ping: " + Short(ex));
            }

            long totalBytes = Math.Max(2L, (long)dataMB) * 1_000_000L;
            long downBytes = (long)(totalBytes * 0.6);
            long upBytes = (long)(totalBytes * 0.4);

            progress?.Invoke("download");
            var (downMbps, downEndpoint) = await MeasureDownloadAsync(downBytes, ct).ConfigureAwait(false);
            r.DownloadMbps = downMbps;
            r.Endpoint = downEndpoint;

            progress?.Invoke("upload");
            try
            {
                r.UploadMbps = await MeasureUploadAsync(upBytes, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                notes.Add("upload: " + Short(ex));
            }
        }
        catch (Exception ex)
        {
            r.Failed = true;
            r.Error = Short(ex);
        }

        watch.Stop();
        r.DurationMs = watch.ElapsedMilliseconds;
        if (notes.Count > 0)
            r.Error = string.Join(" | ", notes);
        if (r.Failed && string.IsNullOrWhiteSpace(r.Endpoint))
            r.Endpoint = PrimaryBase;
        progress?.Invoke("done");
        return r;
    }

    private static string Short(Exception ex)
    {
        var e = ex;
        while (e is AggregateException ae && ae.InnerException != null) e = ae.InnerException;
        var msg = e.Message;
        if (msg.Length > 160) msg = msg.Substring(0, 160);
        return e.GetType().Name + ": " + msg;
    }

    private async Task<(double ping, double jitter)> MeasurePingAsync(CancellationToken ct)
    {
        var samples = new List<double>();
        for (var i = 0; i < 7; i++)
        {
            using var stage = CancellationTokenSource.CreateLinkedTokenSource(ct);
            stage.CancelAfter(TimeSpan.FromSeconds(6));
            var sw = Stopwatch.StartNew();
            using var resp = await Http.GetAsync(PrimaryBase + "/__down?bytes=1&r=" + i, HttpCompletionOption.ResponseHeadersRead, stage.Token).ConfigureAwait(false);
            await resp.Content.ReadAsByteArrayAsync(stage.Token).ConfigureAwait(false);
            sw.Stop();
            if (i > 0) samples.Add(sw.Elapsed.TotalMilliseconds);
        }
        if (samples.Count == 0) throw new InvalidOperationException("no ping samples");
        var ordered = samples.OrderBy(x => x).ToList();
        var median = ordered[ordered.Count / 2];
        double jitter = 0;
        for (var i = 1; i < samples.Count; i++) jitter += Math.Abs(samples[i] - samples[i - 1]);
        if (samples.Count > 1) jitter /= samples.Count - 1;
        return (median, jitter);
    }

    private async Task<(double mbps, string endpoint)> MeasureDownloadAsync(long bytes, CancellationToken ct)
    {
        // warm-up so TLS handshake does not eat the measurement
        try
        {
            using var warm = CancellationTokenSource.CreateLinkedTokenSource(ct);
            warm.CancelAfter(TimeSpan.FromSeconds(12));
            await DrainAsync(PrimaryBase + "/__down?bytes=262144", warm.Token).ConfigureAwait(false);
        }
        catch { }

        Exception? first = null;
        try
        {
            using var stage = CancellationTokenSource.CreateLinkedTokenSource(ct);
            stage.CancelAfter(TimeSpan.FromSeconds(75));
            var sw = Stopwatch.StartNew();
            var got = await DrainAsync(PrimaryBase + "/__down?bytes=" + bytes.ToString(CultureInfo.InvariantCulture), stage.Token).ConfigureAwait(false);
            sw.Stop();
            if (got <= 0) throw new InvalidOperationException("download returned no data");
            return (got * 8.0 / Math.Max(0.05, sw.Elapsed.TotalSeconds) / 1_000_000.0, PrimaryBase);
        }
        catch (Exception ex)
        {
            first = ex;
            if (!UseFallback || string.IsNullOrWhiteSpace(FallbackDownloadUrl)) throw;
        }

        // fallback: one fixed-size file, repeated until the sample is big enough
        try
        {
            using var stage = CancellationTokenSource.CreateLinkedTokenSource(ct);
            stage.CancelAfter(TimeSpan.FromSeconds(75));
            long got = 0;
            var sw = Stopwatch.StartNew();
            for (var i = 0; i < 3 && got < bytes / 2; i++)
                got += await DrainAsync(FallbackDownloadUrl!, stage.Token).ConfigureAwait(false);
            sw.Stop();
            if (got <= 0) throw new InvalidOperationException("fallback download returned no data");
            return (got * 8.0 / Math.Max(0.05, sw.Elapsed.TotalSeconds) / 1_000_000.0, FallbackDownloadUrl!);
        }
        catch (Exception ex2)
        {
            throw new InvalidOperationException("download failed. primary: " + Short(first!) + " | fallback: " + Short(ex2), ex2);
        }
    }

    private static async Task<long> DrainAsync(string url, CancellationToken ct)
    {
        using var resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        using var stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        var buffer = new byte[81920];
        long total = 0;
        while (true)
        {
            var n = await stream.ReadAsync(buffer, 0, buffer.Length, ct).ConfigureAwait(false);
            if (n <= 0) break;
            total += n;
        }
        return total;
    }

    private async Task<double> MeasureUploadAsync(long bytes, CancellationToken ct)
    {
        var payload = new byte[bytes];
        lock (Rng) Rng.NextBytes(payload);
        Exception? first = null;
        for (var attempt = 0; attempt < 2; attempt++)
        {
            try
            {
                using var stage = CancellationTokenSource.CreateLinkedTokenSource(ct);
                stage.CancelAfter(TimeSpan.FromSeconds(75));
                using var content = new ByteArrayContent(payload);
                content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
                var sw = Stopwatch.StartNew();
                using var resp = await Http.PostAsync(PrimaryBase + "/__up", content, stage.Token).ConfigureAwait(false);
                sw.Stop();
                resp.EnsureSuccessStatusCode();
                var secs = Math.Max(0.05, sw.Elapsed.TotalSeconds);
                return bytes * 8.0 / secs / 1_000_000.0;
            }
            catch (Exception ex)
            {
                first = ex;
            }
        }
        throw first ?? new InvalidOperationException("upload failed");
    }
}
