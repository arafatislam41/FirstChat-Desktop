# Architecture

## Beta 5 · Saved-range verification

A stopped count with an interior discrepancy records the disputed ID hashes in the protected checkpoint. An empty review list still represents a pending check, including on a legacy stalled count with no specific pending slot. The reviewer checks the transcript between the original newest record and the oldest saved edge. For each pair of consecutive known IDs in a frame, it records which ID came first. Recycled rows can shorten a visible window. Disjoint windows trigger a bounded search for overlap without advancing the saved count.

Before resuming normal counting, the review requires all stored identities, sender roles, participant hashes and event flags to agree. The observed pairs must admit exactly one topological ordering of all saved IDs. A cycle, missing ID, ambiguous order or disagreement with the saved anchors blocks recovery. Each extra record needs repeated observations between the same saved neighbours. Those neighbours must be adjacent in the verified order. Subsequent disappearance between visible neighbours invalidates that evidence. The original store commits any verified additions, revised boundaries and cleared review flag together. Interruptions preserve the saved total and restart verification on the next resume. The original scan still needs its own end-of-history evidence.

## Beta 5 · Stable observations

The DOM reader collects candidate gaps and readable rows during one synchronous observation. It filters quoted content, decorative controls and hidden duplicates of visible IDs. A marker with no ID between two known neighbours can be resolved only by a unique insertion. Newly mounted media participates in resize tracking. The app treats stability as a scheduling hint. It does not certify history by time or scroll position.

A RenderGap becomes a tuple of hashed keys before being saved in the protected checkpoint. The scan freezes its edge, waits for two consistent observations in order and checks storage before dropping the obligation. An unresolved entry survives cancellation. The scan cannot complete with pending evidence. A blocked incremental update leaves the previously completed snapshot unchanged.

Protocol 5 adds per-category counters and a sparse albums table keyed by session and message. Repeated photos in one album contribute one message. Delayed increases to an album's observed size are applied transactionally. Older checkpoints keep their old protocol. Backup restoration accepts older databases without the extra table.

ScanControl resets the early-poll eligibility after waits and interruptions. The default first poll remains 200 ms. With the experimental option, three clean overlapping observations allow the next check after 140 ms and retries after 60 ms within the existing budget. No verification read is skipped. A single browser dispatcher and the existing SQLite writer continue to own navigation and durable commits.

Dashboard state is scoped to the selected chat or active job. A rolling ten-minute queue of committed increments drives the chart, with the last sixty seconds measured against a monotonic clock. Pending checks and unknown senders have different units. History renders at most ten entries per page.

## Beta 4 reliability changes

The scanner serializes observation, verification, SQLite commit and movement. A background queue that discards old frames could mask a gap. Full-frame verification remains authoritative. A document-local MutationObserver keeps at most 256 adjacent removal hints. It retains no body text. A hint is checked against the saved order and never counted directly. This can detect some short-lived rows between polls in supported DOM layouts. It cannot see records that were never rendered.

Checkpoint revision checks reject concurrent stale saves even if totals did not change. The encrypted payload can retain an unresolved ordered window, a proof of role and type, and a pending count. Confirmation atomically commits newly verified rows and clears that evidence. The normal reports retain aggregate pending counts and remove the window, proof and resume data. Sender uncertainty remains distinct from coverage.

Media corrections require repeated evidence for the same role and ID. Compatible duplicate representations collapse to one. Batch corrections roll back together on conflict. A photo count reflects observed photo items, not independent file downloads. A history backup copies sessions, records, protected names and journal rows only. Restore validates decrypted checkpoints and stored counts before committing previously absent sessions.

## Components

FirstChat.Desktop owns the WPF shell, coordinator, system tray, reports and dedicated WebView2 controller. A Windows dispatcher handles browser work. The coordinator schedules a single active operation, publishes progress to the UI and persists queued work. Hiding the shell leaves the embedded page available. Sleep and exit interrupt processing.

The browser adapter checks the selected conversation and observes rendered rows. The browser directory contains adapted MIT extension logic and the desktop bridge. esbuild produces the embedded dom.js. Change the sources and regenerate the bundle. Never depend on internal Messenger endpoints.

FirstChat.Core separates adapters, counting, search, analytics, import and SQLite storage. The counter aligns ordered overlapping windows and checks known stable IDs. Weak evidence may leave uncertainty. A gap or a missing resume boundary stops the scan. Incremental work requires a verified anchor and cannot reconcile arbitrary historical changes. The finder requires evidence of result exhaustion before moving on.

SQLite runs locally with WAL. Checkpoint payloads and private settings use Windows user DPAPI. Aggregate and record metadata remain readable to the Windows user. See PRIVACY.md. The browser maintains separate site storage. The offline importer reads local files independently of WebView2.

## Beta 3

The browser reuses a document-local collector. MutationObserver and ResizeObserver inform bounded settling checks, with the C# scheduler keeping control of timeouts. The page cannot issue native commands. A repeated observation still has to pass the route and ID checks. Scroll coordinates can help return to a previous spot but never prove identity.

A rolling set of up to 12 ID sequences supports recovery. Once inside a saved region, the counter checks membership in SQLite. The active edge must still align. A confirmed insertion inside a fully bounded ordered window can be committed without adding its neighbours twice. Conflict or insufficient evidence stops the scan. SQLite WAL, FULL synchronization and atomic checkpoint writes are retained. Indexed ID lookups run in batches. One writer commits before traversal advances. Integrity checks run at the first open of each database per process.

Optional text logging uses a separate DPAPI blob per record and a cascading session foreign key. Hybrid mode requires a completed import with stable IDs and unambiguous recent timestamps. It uses an independent tentative session and verifies the three newest IDs in order with matching sender roles and event status. A normal mismatch removes the tentative session. The source stays intact. The confirmation concerns the overlap only. It cannot certify completeness of older archive data.
