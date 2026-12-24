# Architecture

FirstChat.Desktop owns the WPF shell, coordinator, system tray, reports and dedicated WebView2 controller. A Windows dispatcher handles browser work. The coordinator schedules a single active operation, publishes progress to the UI and persists queued work. Hiding the shell leaves the embedded page available. Sleep and exit interrupt processing.

The browser adapter checks the selected conversation and observes rendered rows. The browser directory contains adapted MIT extension logic and the desktop bridge. esbuild produces the embedded dom.js. Change the sources and regenerate the bundle. Never depend on internal Messenger endpoints.

FirstChat.Core separates adapters, counting, search, analytics, import and SQLite storage. The counter aligns ordered overlapping windows and checks known stable IDs. Weak evidence may leave uncertainty. A gap or a missing resume boundary stops the scan. Incremental work requires a verified anchor and cannot reconcile arbitrary historical changes. The finder requires evidence of result exhaustion before moving on.

SQLite runs locally with WAL. Checkpoint payloads and private settings use Windows user DPAPI. Aggregate and record metadata remain readable to the Windows user. See PRIVACY.md. The browser maintains separate site storage. The offline importer reads local files independently of WebView2.
