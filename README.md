# ICS NET SPEED

مراقب سرعة الإنترنت لجهاز ويندوز. بيعمل اختبار سرعة على فاصل زمني (افتراضي كل ساعة)، بيسجّل التحميل والرفع والبنق والتذبذب في ملف CSV، وبيعمل تقرير تقدر تبعته لمزود الخدمة كدليل على ضعف الخط.

## What it does

- Scheduled speed test (default every 60 minutes, configurable 15 min to 8 h) plus an instant "اختبر الآن" button.
- Each reading records: timestamp, download Mbps, upload Mbps, ping ms, jitter ms, data used, ok/fail.
- Every reading is appended to `%LOCALAPPDATA%\IcsNetSpeed\readings.csv`.
- A readable report (`report.txt` / the التقرير tab) with averages, worst hours of the day, daily averages and failed tests.
- Data per test is 2-32 MB (default 8 MB) and the UI states the cost.
- Chart over time plus a table of readings.
- Runs in the tray, keeps testing after network drops, starts with Windows (optional).
- Arabic and English, light and dark, 1366x660.

## Build

```
dotnet publish src/IcsNetSpeed/IcsNetSpeed.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
```

Framework-dependent single exe (needs .NET 8 Desktop Runtime).

## Test hooks

```
IcsNetSpeed.exe --selftest --data-mb 2                 # live test, writes readings.csv + report.txt + selftest.txt
IcsNetSpeed.exe --selftest --endpoint http://127.0.0.1:9/ --no-fallback --expect-fail
IcsNetSpeed.exe --shots .\screenshots                  # renders the UI screenshots at 1366x660
```

`ICSNETSPEED_HOME` overrides the data folder (used by CI).

## Endpoints

Cloudflare's keyless speed endpoints (`speed.cloudflare.com/__down`, `/__up`) for ping, download and upload, with a fixed-file fallback for download when Cloudflare is unreachable.
