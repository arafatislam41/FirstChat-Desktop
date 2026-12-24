# Architecture

FirstChat.Desktop owns the WPF shell, coordinator, system tray, reports and dedicated WebView2 controller. A Windows dispatcher handles browser work. The coordinator schedules a single active operation, publishes progress to the UI and persists queued work. Hiding the shell leaves the embedded page available. Sleep and exit interrupt processing.

The browser adapter checks the selected conversation and observes rendered rows. The browser directory contains adapted MIT extension logic and the desktop bridge. esbuild produces the embedded dom.js. Change the sources and regenerate the bundle. Never depend on internal Messenger endpoints.

FirstChat.Core separates adapters, counting, search, analytics, import and SQLite storage. The counter aligns ordered overlapping windows and checks known stable IDs. Weak evidence may leave uncertainty. A gap or a missing resume boundary stops the scan. Incremental work requires a verified anchor and cannot reconcile arbitrary historical changes. The finder requires evidence of result exhaustion before moving on.

SQLite runs locally with WAL. Checkpoint payloads and private settings use Windows user DPAPI. Aggregate and record metadata remain readable to the Windows user. See PRIVACY.md. The browser maintains separate site storage. The offline importer reads local files independently of WebView2.

## Beta 3

The browser reuses a document-local collector. MutationObserver and ResizeObserver inform bounded settling checks, with the C# scheduler keeping control of timeouts. The page cannot issue native commands. A repeated observation still has to pass the route and ID checks. Scroll coordinates can help return to a previous spot but never prove identity.

A rolling set of up to 12 ID sequences supports recovery. Once inside a saved region, the counter checks membership in SQLite. The active edge must still align. A confirmed insertion inside a fully bounded ordered window can be committed without adding its neighbours twice. Conflict or insufficient evidence stops the scan. SQLite WAL, FULL synchronization and atomic checkpoint writes are retained. Indexed ID lookups run in batches. One writer commits before traversal advances. Integrity checks run at the first open of each database per process.

Optional text logging uses a separate DPAPI blob per record and a cascading session foreign key. Hybrid mode requires a completed import with stable IDs and unambiguous recent timestamps. It uses an independent tentative session and verifies the three newest IDs in order with matching sender roles and event status. A normal mismatch removes the tentative session. The source stays intact. The confirmation concerns the overlap only. It cannot certify completeness of older archive data.
