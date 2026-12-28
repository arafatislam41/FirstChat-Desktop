# Architecture

## Beta 5 · Saved-range verification

A stopped count with an interior discrepancy records the disputed ID hashes in the protected checkpoint. An empty review list still represents a pending check, including on a legacy stalled count with no specific pending slot. The reviewer checks the transcript between the original newest record and the oldest saved edge. For each pair of consecutive known IDs in a frame, it records which ID came first. Recycled rows can shorten a visible window. Disjoint windows trigger a bounded search for overlap without advancing the saved count.

Before resuming normal counting, the review requires all stored identities, sender roles, participant hashes and event flags to agree. The observed pairs must admit exactly one topological ordering of all saved IDs. A cycle, missing ID, ambiguous order or disagreement with the saved anchors blocks recovery. Each extra record needs a repeated sequence between the same saved neighbours or a chain of repeatedly observed adjacent pairs. Those saved neighbours must be adjacent in the verified order. Subsequent disappearance between visible neighbours invalidates that evidence. The original store commits any verified additions, revised boundaries and cleared review flag together. Interruptions preserve the saved total and restart verification on the next resume. The original scan still needs its own end-of-history evidence.

### Partial observations during review

One clipped view cannot confirm an insertion. A cluster wider than the viewport needs a chain between saved IDs, two observations per link and per candidate, matching directions and a unique order. A clipped view can contradict an earlier sighting through a changed sender, event classification or visible neighbour. These conflicts keep the original count on hold. After several stationary reads at the oldest edge, a known missing ID gets a bounded wait in place. Reaching the time limit cannot confirm an absent ID. A changed window must establish stability again. When the oldest edge appears after a jump and the newest edge is off screen, verification can make one extra backtrack before returning to the oldest edge.

After an unsuccessful review, the protected checkpoint retains a reason and the counts of matched, expected and disputed records. Only a pass that reached both boundaries and ended with absent IDs reports a missing count. Other interruptions leave it unspecified. A new review clears the previous summary. Old checkpoints without a summary remain readable.

## Beta 5 · Stable observations

[History loading](MESSENGER-RELIABILITY.md) coordinates retry timing across counting and saved-range verification. Browser observations carry a restricted reason code. Another check before a count write or completion can reject a stale page, an active prompt or a tracked change. The reader uses the rendered page. Completion cannot attest to content that Messenger never provided.

Before the first committed batch, StartupPrefix holds the ordered reference sequence. StartupExtra and StartupWindows preserve extra IDs and their observed order while more than one ordering remains possible. StartupOrder combines the observed precedences and requires a unique topological order. A cycle preserves earlier evidence and records a conflict. A missing interior row blocks the first write. Only an exact suffix can be committed when an older part of the window is missing. A displaced prefix can then return only ahead of the saved edge. The initial cutoff excludes later arrivals. The analytics summary clears the internal ID arrays and retains the aggregate unresolved count.

A checkpoint with both an insertion and an unresolved rendering slot enters saved-range verification. When a gap borders an uncommitted neighbour, saved evidence on both sides can establish that neighbour's membership in the interval. The checkpoint retains that membership and the gap. Both must be verified after a restart. This avoids absorbing unrelated arrivals or older records from an overshoot.

A contradictory startup observation leaves the prior IDs, sequences and missing count unchanged. The conflict flag blocks that attempt. Any ID found only in the rejected observation must be independently observed in a consistent read before it can enter the ordered sequence.

The two sides of an unresolved slot can name other unresolved slots. During review, the verifier propagates the left and right bounds separately through these links. An overlapping window can also contain a clipped neighbour. These restrictions survive cancellation, and each original and replacement ID must still lie between its own neighbours in the complete proven order. Multiple restrictions can refer to the same ID. Pending checks measure outstanding evidence and never contribute to the message total.

A pause during a pre-commit check discards the proposed write. A same-transcript mutation returns Recheck and permits up to three fresh attempts with increasing waits. Navigation, a different transcript, ID replacement and lost removal information can still stop the attempt. Saved-range recovery verifies the edge again in place and retains outstanding slots until a clean guard, ordinary counting re-observes the page, and incremental updates discard the uncommitted part of that frame before re-reading it. Reacquiring a saved edge with zero added rows does not reset the history wait budget.

The DOM reader collects candidate gaps and readable rows during one synchronous observation. It filters quoted content, decorative controls and hidden duplicates of visible IDs. A marker with no ID requires both neighbours and at least one intervening row. The counter confirms all of those rows before it clears the marker. Newly mounted media participates in resize tracking. The app treats stability as a scheduling hint. It does not certify history by time or scroll position.

A RenderGap becomes a tuple of hashed keys before being saved in the protected checkpoint. If an ID changes in place between two mounted neighbours, a gap can include both the original ID and its replacement. Both need to reappear inside the same bounds. An unresolved entry survives cancellation. Named gaps inside the saved history are checked against the proven order during recovery. The scan cannot complete with pending evidence. A blocked incremental update leaves the previously completed snapshot unchanged.

The optional order_windows table records sequences of hashed message IDs in the transaction that saved each new batch. New prepends include an overlapping ID. Reviews check each stored sequence against the newly observed order. They also mark each consecutive pair already covered by a stored sequence. If every pair is covered, an insertion needs only its two endpoints and its confirmed IDs. Adjacent insertions share their common endpoint. If any pair lacks evidence, a successful repair stores the entire newly verified order once. The application does not infer the past order of unrecorded intervals. Existing windows remain intact. The protected checkpoint records the expected number of windows. A backup that lacks required windows fails restoration.

The v2 pending proof separates stable ID, sender and event evidence from compatible improvements in media classification. It stores no message bodies. A smaller viewport on reopen can recover a pending insertion or a transient removal after a complete range check. The original IDs must retain their relative order. Only independently confirmed additions can intervene. The richest compatible observation survives a clipped preview. Older type proofs require an exact match. During startup, a contiguous displaced prefix remains outstanding until its IDs return in order. Calls stay in the event total and never contribute to recovered message counts.

Protocol 5 adds per-category counters and a sparse albums table keyed by session and message. Repeated photos in one album contribute one message. Delayed increases to an album's observed size are applied transactionally. Older checkpoints keep their old protocol and original album size. A larger preview alone cannot block their resumption. Backup restoration accepts older databases without the extra table.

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
