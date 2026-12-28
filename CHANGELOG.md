# 1.0.1-beta.1 · [Windows prerelease](https://github.com/arafatislam41/FirstChat-Desktop/releases/tag/v1.0.1-beta.1)

- Exclude anonymous loading markers positioned beside a hydrating post-cutoff arrival without waiving interior slots.
- Retain uncertain gaps as unplaced when the saved cutoff disappears without a slot during startup, resume, or saved-range review. Clear unplaced post-cutoff tuples only after current multi-read confirmation and a passing guard.
- Preserve unplaced right-edge tuples across interruption and backup without prematurely requiring unverified right-edge neighbours inside `Review`, and complete narrow 3-row prepend handoffs after a verified saved-range probe.
- Catch clipped candidate removals before confirmation (including across pause) and hold promoted voice/album candidates for consecutive matching reads after a preview downgrade.
- Recognize below-the-fold restore notices and call controls inside clipped scrollable modals (`overflow:hidden` dialog wrapping an inner scroller), ignore dormant progress indicators (`visibility:hidden`, `opacity:0`, `height:0;overflow:hidden`), and bound deep-tree style lookups with a per-tick cache.
- Detect legacy v1.0.0 disconnected post-cutoff obligations on narrow viewports, keeping original counts and evidence intact while guiding users to recount separately.
- Fix prerelease SemVer upgrade checks so `1.0.1-beta.1` properly detects later beta builds (when opted in) and stable `1.0.1`+ releases.
- Includes all Review 06 and Review 07 recovery, multi-window Update, layout-guard, and isolated WebView2 improvements since `v1.0.0`.

[Compare v1.0.0 and v1.0.1-beta.1](https://github.com/arafatislam41/FirstChat-Desktop/compare/v1.0.0...v1.0.1-beta.1)

# [1.0.0 · Windows x64](https://github.com/arafatislam41/FirstChat-Desktop/releases/tag/v1.0.0)

- Retain clipped neighbours and adjacent missing slots through interrupted reviews and backups. Keep conflicting startup reads out of the saved order.
- Recheck temporary visual changes before writing, detect lost introductory evidence and recognize long recovery prompts and visible action labels.
- Wait for displaced saved endpoints when older IDs are already visible. Keep ordinary arrival probes out of the loading retry count.
- Verify startup order across viewport changes. Prevent a displaced row from being counted in the wrong position.
- Recover a pending insertion and an unresolved row together. Preserve missing rows beside a newly observed neighbour.
- Hold at a delayed saved boundary, re-read after a pause during saving and reject stale media, call, visibility and text observations. Ignore ordinary message rows and hidden dialog controls when checking for recovery prompts.
- Hold counting when recognized Messenger sync, restore, login, offline or call notices interrupt history loading. Explain the interruption in English and Bengali.
- Preserve the first window and missing IDs through an abrupt exit before the first batch. Ignore new arrivals beyond the saved cutoff.
- Wait longer for delayed rows, reduce movement after a slow overlap and recheck the oldest messages before completion. Keep the previous total if the evidence disagrees.
- See [Messenger history checks and limits](docs/MESSENGER-RELIABILITY.md) for the scope of the offline tests.
- Preserve both IDs when a message row is reused during a call. Ignore sender and date metadata from hidden or quoted replies.
- Resume interrupted insertions across smaller views and preserve richer media evidence. Avoid repeated stalls when a legacy album grows.
- Store just the repaired pairs when all earlier pairs are verified. Preserve a full order on the first repair of an incomplete chain.
- Check stored order across batches and backups. Preserve uncertain counts when rows disappear, conflict or move.
- Recheck late voice notes and growing albums together with new messages. Keep calls separate from recovered messages.
- Verify missing rows, hidden copies, caption links, reversed layouts and interrupted views in isolated WebView2 tests.
- Report the number of matched records and the reason a saved-range review stopped in English and Bengali.
- See [local audit and limitations](docs/BETA5-AUDIT.md) for verification scope.

## Additional changes since Beta 4

- Recover stalled counts from Task manager or Dashboard. Verify saved IDs, senders and boundary order before merging any confirmed interior messages. Keep the original total on cancellation or disagreement.
- Retain unresolved render evidence across process interruption and withhold completion until the ordered records are verified.
- Correct late album item counts and recheck conflicting senders. Preserve the existing scan when an incremental update cannot be verified.
- Offer earlier polling after three stable observations, opt-in for Balanced and Performance.
- Add selected-chat progress, a minute chart, media bars, recovery actions and clearer report labels.
- Exercise delayed WebView2 rows, generated scenarios, keyboard-accessible dashboard actions and a Beta 4 upgrade.

# 1.0.0-beta.4 · Windows x64

- Retain transient interior message evidence in the protected checkpoint and prevent false completion after cancellation, restart or disappearance. Check totals against stored rows.
- Reconcile duplicate media representations, confirm late media in a transaction, distinguish quoted shares from direct sends and track photo items separately.
- Correct opt-in import text capture. Keep logs disabled by default. Add a local backup and restore workflow for missing sessions only.
- Try nearby rows before restarting history traversal. Reject stale revisions, preserve manual pauses and discard observations from a superseded page.
- Add progress details, diagnostic export and Bengali status labels. Distinguish older verification rules in History.
- Add locked builds, synthetic crash and low-disk tests, generated scenarios, extended hidden-window checks and an installer upgrade test from Beta 3.

# 1.0.0-beta.3 · [Windows prerelease](https://github.com/arafatislam41/FirstChat-Desktop/releases/tag/v1.0.0-beta.3)

- Fixed a false completion when an interior message appeared after initial loading. Validate the available saved segment, roles and events, including on resume.
- Use a rolling set of 12 ID sequences, bounded scroll hints and batched SQLite membership checks. Preserve the last committed count on ambiguity.
- Reuse the document reader and observe DOM and layout changes. Let users request one follow-up update.
- Show scan diagnostics, voice and call totals, retries and recovered rows.
- Add optional per-task DPAPI text storage with a paged viewer and deletion. Default scans omit bodies.
- Combine eligible imports with newer live messages after checking three stable IDs and roles. Reject uncertain overlaps without changing the source.
- Add a repeatable synthetic WebView2 timing harness and two-hour developer soak mode.

[Compare Beta 2 and Beta 3](https://github.com/arafatislam41/FirstChat-Desktop/compare/v1.0.0-beta.2...v1.0.0-beta.3)

# 1.0.0-beta.2 · [Windows prerelease](https://github.com/arafatislam41/FirstChat-Desktop/releases/tag/v1.0.0-beta.2)

- Count recognized voice notes once per stable message ID. Separate recognized calls from messages and wait through detected call dialogs.
- Freeze the newest visible message at the first usable bottom frame. Use Update new messages after completion for subsequent arrivals.
- Verify ordered overlap at the oldest counted edge. On a gap, pause additions, retry locally, then seek the saved edge automatically. Unresolved gaps leave a partial result.
- Reject stale checkpoint saves. Show the oldest available message date alongside saved progress.
- Full scans now require stable IDs. Layouts that previously produced uncertain totals can stall earlier.

- Recognize additional voice-note fields in local JSON exports. Ignore quoted voice players in replies.
- Verify the latest and oldest saved IDs when writing progress. Commit counts and checkpoints together in SQLite.
- Exercise repeated scroll jumps, call interruptions, restart recovery and multi-window updates in the expanded 60-test suite.

[Upgrade guide](docs/INSTALL.md#upgrade-from-beta-1) · [Full comparison](https://github.com/arafatislam41/FirstChat-Desktop/compare/v1.0.0-beta.1...v1.0.0-beta.2)

# 1.0.0-beta.1

First Windows desktop beta. Includes a dedicated WebView2 session, sequential DOM counter, encrypted checkpoint payloads, optional local export analysis, history, queue, tray actions, multilingual search, analytics and local reports. Only accessible coverage is measured. The desktop app does not require the Chrome extension.
