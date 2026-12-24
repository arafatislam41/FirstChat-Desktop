# Windows beta test record

Run dotnet test FirstChat.Desktop.sln -c Release. All 49 cases passed locally. Coverage includes route rejection, event exclusion, individual attachment and caption handling, repeated photo, link and reel IDs versus separate sends, sender totals, SQLite reopen, rollback, overlap, gaps, incremental work, cancellation and recovery. This does not cover every platform layout.

The packaged installed and portable executables passed isolated synthetic acceptance. The harness rendered 12 screens, switched languages and themes, hid and restored the shell, checked queue admission, exported JSON, CSV, XLSX, HTML and PDF, counted 100 messages including 50 self sends, and exercised search through exhaustion and earliest accessible selection. The installer passed same-version reinstall and removal. Visual samples in assets contain synthetic data only.

## Performance

Run dotnet run -c Release --project tests/FirstChat.PerformanceTests -- 1000000. The [six measurements](performance.json) use a Ryzen 5 5600, alternating senders, an extra repeated ID per hundred records and batches of 2,000. All totals matched with zero detected sequence or role errors. CPU is process time. Peak working set here is sampled at batch boundaries. This measures local storage and verification, excluding network and browser latency.

## Limited live verification

A user authenticated and chose one Messenger conversation. The selected route and browser session persisted across test launches. A hidden-window developer run exercised pause and resume. At the six-minute diagnostic cutoff the scan stopped with balanced sender totals and detected duplicate observations. CANCELLED was intentional. No independent full transcript or per-media truth set was used. Search reached STALLED without verified results and was cancelled. No other conversation was used. No private page content is part of this report.

Live delivery of notifications, sleep, forced network failure, forced termination, other layouts, Windows 10, clean-machine runtime setup and a multi-hour session remain unverified. Use a separate consented test account for further live work. Never send private test material to CI.

## Background soak

An isolated development build ran a hidden synthetic WebView2 159.0.4402.78 page for 1,801.8 seconds. The harness re-read 100 rows per tick with 20 overlapping IDs after the first tick. Expected and actual both reached 70,980. Peak app working set was 128,344,064 bytes. At tick 871 the app had consumed 14.047 CPU seconds. The largest minute sample of the browser parent was 125,378,560 bytes. Renderer children are excluded. This was a development soak, separate from the final package smoke tests and live account test.
