# FirstChat Desktop · Windows test record

## Version 1.0.1-beta.1 · Review 08 and prerelease packaging

All 25 new [Review 08 recovery cases](../tests/FirstChat.Tests/Review08Tests.cs) and the expanded WebView2 assertions in `ReviewFixtures` pass on the versioned `1.0.1-beta.1` Release build (`0` warnings, `0` errors). The full offline suite passed **381 .NET tests** with zero skips, all **7 abrupt-exit WAL probes**, **1,500 deterministic generated scenarios** (`1,300` completed including `400` resumed, `600` safe stops, `200` expected conflict stops), the **delayed WebView2 replay regression** (`PASS harness`, all `100/100` exact IDs across `1.35 s`, `2 s` normal/fast, and `5 s` delays plus jump and late-insertion checks), and the **isolated synthetic WebView2 self-test** (including clipped scrollable modals, dormant progressbars, and deep-tree style reads `observe=641`, `guard=645` within the `< 3000` budget).

No live Messenger conversation, personal profile, or real user database was accessed. Upgrading an older `v1.0.0` checkpoint with disconnected post-cutoff obligations preserves its original total, `Rendering`, and `OrderWindows`, and advises keeping the partial result and recounting separately.

## Local changes after v1.0.0 · Review 07

On the Review 06 baseline (`4cb346b`), 21 of the first 23 new counter assertions failed. Four cases reopened an incomplete checkpoint as completed. In another test the result was correct but an unnecessary wait was charged. Thirteen new WebView2 checks also failed, including a stylesheet-only row disappearance and missed recovery and call notices.

The final [Review 07 suite](../tests/FirstChat.Tests/Review07Tests.cs) contains 33 cases. All 356 .NET tests passed with zero skips. The local Windows Release build emitted no warnings or errors. All seven abrupt-exit probes passed. The new child process exited with two adjacent incomplete slots saved. Reopening without those IDs held the original four records. When both returned, six IDs were saved once each and four later arrivals remained excluded.

Of 1,500 generated cases, 900 completed on the first pass, 400 after Resume and 200 remained incomplete as intended for route or sender conflicts. The isolated desktop suite passed, including a 48-ID recovery over 11 views. WebView2 tests covered dialog copy and call controls below the fold, timestamped grid buttons, clipped and transparent controls, a floating header and messages hidden and restored through CSS. The browser bundle reproduced byte for byte. Application, test and replay builds used identical core assemblies.

All five delayed WebView2 replays matched the exact set of 100 expected IDs. The two-second case ran in both timing modes. The other delays were 1.35, 5 and 90 seconds. The 90-second run completed in 114.046 seconds with 64 observations and six moves.

These are generated fixtures. No Messenger conversation, Messenger profile or old user database was opened for these tests. Reopening an already inconsistent v1.0.0 checkpoint can still require a separate recount. The tests check that conflicting evidence survives. A previously completed scan that never recorded a missing message cannot be retrospectively certified from its stored total alone.

## Local changes after v1.0.0 · Review 06

The first 22 [new regression cases](../tests/FirstChat.Tests/Review06Tests.cs) failed against the implementation in the published tag `v1.0.0` (`c462c1e`). They include a stale incremental update after a transcript change and a clipped extra that disappeared during final validation. Six isolated WebView2 assertions also failed on that implementation. They covered recovery notices, a blank profile heading and transfer of an unkeyed row's text with logging off. The text check measured the WebView2 response in memory. It did not establish that text was written to disk.

The local suite now includes 32 Review 06 cases. The additional cases include a pause in the middle of a three-window update, a right clip whose distant cutoff stays off screen and a missing boundary with no visible loading slot. The latter retains the hashed tuple across reopening. Once the oldest saved ID returns, an older tuple must still be verified before the counter adds earlier messages. A tuple inside the saved range must match the verified order.

The Windows Release build passed with zero warnings and errors. All 323 .NET tests passed with no skips. Six abrupt-exit probes passed. Of 1,500 generated cases, 900 completed immediately, 400 completed after Resume and 200 stopped as intended when the route or sender conflicted. The isolated desktop acceptance run passed, including the layout-only loss of a profile image. The core assemblies matched across the application, unit tests, scenario runner and WebView2 replay builds. Rebuilding the browser bundle gave identical bytes.

Five WebView2 replays returned the exact 100 expected IDs in each run. They used delays of 1.35, 2, 5 and 90 seconds, with the two-second case run in both timing modes. The separate scrolling fixture verified 48 of 48 IDs across 11 views.

The fixtures use generated IDs and isolated temporary databases. They do not establish whether a particular real conversation was affected. There is no automatic deletion of conflicting evidence in older saves. A save with earlier contradictory obligations may still stop for verification. The published installer and portable archive do not contain these local changes.

## Version 1.0.0 · Windows x64

### Release packaging

The versioned 1.0.0 Windows solution passed a local Release build, 291 .NET tests and six recovery probes. The isolated desktop acceptance suite also checks that a stable install skips its own release and older beta builds when checking for updates.

### Review 05 · interrupted history and stale observations

The local Release build completed with zero errors and warnings. All **291 .NET tests** passed, including 27 review 05 tests. All six separate child-process recovery probes and the isolated desktop acceptance suite passed. The core assemblies matched across the test, application and replay outputs. The desktop assembly matched the browser test output.

All 15,000 generated cases met their expected outcomes. Of these, 9,000 finished on the first pass, 4,000 finished after Resume and 2,000 remained incomplete as intended on route or sender conflicts. The 4,000 resumptions are part of the 6,000 initial stops. These cases vary the data within 15 single-window templates. The separate 100 variable-window runs and WebView2 checks exercise movement and revalidation.

The first 12 counter cases and eight WebView2 checks reproduced failures on the previous local tree. The periodic-resize cases showed inadequate time assigned to loading retries, even when the simulated feed eventually finished. The frequency of these situations in a real Messenger conversation remains unknown.

| Risk | Verified local behavior |
| --- | --- |
| Contradictory startup order | A conflicting read leaves the original sequence, prior extra IDs and precedence constraints intact. An ID seen only on the rejected frame never becomes an unconstrained requirement. A later consistent observation can complete. |
| Clipped and adjacent gaps | Left, right and both clipped neighbours, a recycled row, and two adjacent slots in either input order survive interruption. After a backup round trip, three slots in the wrong order preserve the prior count. Correct order recovers each once. |
| Displaced cutoff and waits | A seek can cross later arrivals without charging ordinary probes as history retries. When older saved IDs mount before the cutoff, movement stops for the delayed row. Periodic height changes cannot bypass the wait. A first-frame gap can survive displacement before the first clean read. |
| Stale writes | Same-transcript changes receive bounded rechecks. A changing introduction cannot certify the top. A repeated mutation storm stops after the initial check and three retries. A late voice note is promoted once. Cancellation, disappearance, sender conflict and restore prompts preserve the uncommitted repair for a later attempt. |
| Notice scope | Long dialog copy, action labels and synthetic grid system rows can request recovery. Labelled chat rows, hidden instructions and hidden introductions cannot supply a prompt or start evidence in the tested cases. |

The real WebView2 reader ran against isolated HTML. A hover class added between observation and the first write caused a fresh read, followed by a correct eight-message result. With two hidden adjacent rows, SQLite reopened with six messages. Removing the nodes generated a third ordering constraint for the same two IDs. The test initially assumed one constraint per ID. The corrected assertion verifies both original tuples, the exact missing ID set, unchanged total and absence of both IDs from stored records. Restoring both rows recovered eight unique messages. The separate scroll test crossed 11 mounted windows, with all 48 IDs and one recovered message.

All five timed WebView2 cases matched the 100 expected IDs and sender totals with no duplicates. The 90-second hidden row case took 113.740 seconds overall, with 64 observations, six movements and 93.138 seconds of recorded history waits. These times describe this fixture only.

The two additional child-process exit tests interrupt a saved-range review with simultaneous insertion, rendering and review obligations, and a startup order conflict. Both reopen the local store, verify analytics redaction, restore a backup, compare ordering metadata and check the final six records including a voice note. They do not simulate power loss.

No account, personal save, real network outage, live encrypted history or actual Messenger restore flow was used. The checks used synthetic data only.

### Review 04 · loading, ordering and Resume

Local review of the five reported risks found reproducible defects in all five groups. Before the fixes, 15 of the first 16 .NET cases and 14 of the first 15 added browser checks failed. The original smaller-window example advanced on its own, so its replacement requires actual movement before revealing the displaced row. Two follow-up cases reproduced an early stop on changing heights and an extra arrival counted during a paused update.

| Area | New local evidence |
| --- | --- |
| Startup order | An earlier ID cannot return inside a saved suffix. Partial windows preserve order through cancellation and a smaller viewport. A displaced cutoff is reacquired before counting. Reports omit the internal sequences. |
| Browser checks | Voice buttons, call cards, changes to a child label, duration, forwarding, edit markers, row visibility, text and quote structure invalidate stale reads. A replacement transcript remains observed during a call. |
| Combined recovery | A pending insertion and a loading slot recover together. A gap beside an uncommitted neighbour on either side survives reopening. Missing proof retains the prior count. |
| Delay and pause | Delayed endpoints across windows, changing height and an empty seek cannot exhaust or renew the wrong wait budget. Pausing at the first write, last check, saved-range repair or update requires a fresh read. A later arrival stays outside the interval. |
| Notice scope | Sibling-labelled rows, unrelated alerts, hidden controls and quoted content do not request recovery in these fixtures. Visible multipart notices and a recovery dialog next to a form are detected. |

The local Release suite passed **264 tests**, including 24 review 04 cases. Four of those tests each run 25 generated sequences, covering **100** multi-window resumes with changing viewport sizes, delayed endpoints, an interrupted load, a new arrival and one omitted voice note, reel, album or missed call. They check the original IDs, sender counts, event and media counts, outstanding evidence and duplicate count. Delays are simulated here.

The 15,000-case rerun uses 15 single-window templates. All seeds met their expected outcome. Of 6,000 initial stops, 4,000 recovered on Resume and 2,000 correctly stayed incomplete for route or sender conflicts. Together with 9,000 first-pass completions this yields 13,000 completed cases. The variable-window tests above exercise scrolling separately.

Four abrupt-exit probes passed. The fourth terminated a child with two partial startup orders, reopened its SQLite checkpoint, then recovered 11 records through two smaller windows, including a voice note and excluding a later arrival. This covers process termination. It does not simulate a machine losing power.

The isolated Windows acceptance run used the actual browser adapter to scroll a synthetic page. SQLite initially held 47 of 48 records. Only 16 rows were mounted at a time. WebView2 traversed 11 window positions, recovered exactly one missing record, and finished with all 48 IDs, 24 messages in each direction and zero duplicates. The fixture uses real scroll positions and start evidence with shortened scheduling delays. The separate timed replays below use controlled boundaries.

All five timed replays matched 100 of 100 expected IDs with zero duplicates. The final 90-second delayed-row run took 114.125 seconds with 64 reads, six moves and 93.445 seconds of history waits. The clock was real and the WebView2 page was synthetic.

One repeated suite run encountered a Windows sharing violation deleting a temporary test database after the large-review test. Test cleanup now retries Windows sharing and lock violations for at most 775 ms of scheduled delays. A persistent lock still fails the test. The full rerun and three additional isolated runs of that case passed.

These checks do not exercise a live Messenger account, actual E2EE recovery, a real renderer crash or a network outage. The previous personal result was not reopened. Live scrolling was excluded from this review.

### Earlier Messenger loading and Resume checks · local only

The [history checks](MESSENGER-RELIABILITY.md) were evaluated in isolation. No account, personal history, real network interruption, live encrypted conversation or Messenger restore operation was used. These checks do not establish the number of messages in any personal conversation. These results describe the development build.

- The Release solution build completed without warnings. All **240** tests passed, including 31 history-loading cases. The latter use generated frames and simulated time for 5, 20, 45 and 90 second delays, silent omissions, offline and sync notices, an extended slow overlap, and a two-minute call during a pending load. An acknowledged pause while checking the oldest rows required fresh evidence.
- The interrupted-startup reproducer originally completed a nine-message snapshot after an interior record disappeared from a ten-message sequence. Both variants now hold the count, then recover the original ten IDs when they return. Two later arrivals remain excluded. The report contains the number of missing IDs and omits the internal startup arrays.
- All three abrupt process exit probes passed. Each child exited before orderly cleanup. The parent reopened SQLite and verified the original ten IDs and totals with zero duplicates. The startup probe also attempted an incomplete resume before the lost row returned.
- All 15,000 generated cases produced their expected outcomes. 9,000 completed immediately. Of 6,000 initial stops, 4,000 completed after Resume and 2,000 deliberately stayed incomplete on a changed route or conflicting sender. The checks cover exact IDs, sender totals, voice notes, shares, separate call events and arrivals after the cutoff. The core binary in this run matched the one used by the unit, browser and abrupt exit tests. The 31 targeted history cases also passed a separate repeat run.
- Isolated Windows acceptance passed. The browser cases include a visible spinner before the log appears, a Bengali recovery dialog, message and quote lookalikes, a normal encryption notice, a call with row recycling, a same-route page replacement, a late prepend during the final check, and sender, media, ID or restore changes between observation and commit.
- Five timed WebView2 replays used the desktop pre-commit check. Each read 100 expected IDs through 40 recycled elements, with 50 messages in each direction, zero duplicates, six movements and matching storage totals. Movement while a load was blocked would fail the fixture. The first four runs delayed a row by 2, 1.35, 2 and 5 seconds. The separate `--slow-history` run hid a row for **90 real seconds**. The final run took 114.003 s with 64 observations and 93.361 s of history waits, including the extra confirmation interval for the recovered row. The elapsed time is for this local fixture only.

The startup and delayed-load tests exercise partial windows that give the reader some evidence of missing content. A message that was never rendered and left no detectable gap remains outside the test oracle. The synthetic browser supplies controlled conversation boundaries. It does not run Meta's sync service. Earlier live and performance results below concern earlier builds.

### Local review after 82258b5

The [Beta 5 audit record](BETA5-AUDIT.md) covers the local work. The first pass ran 183 unit tests. The second pass verified all 209 tests and added [order storage measurements](BETA5-AUDIT.md#order-storage-benchmark). Both abrupt-exit probes, isolated WPF acceptance and four delayed-row WebView2 runs passed. The final core assembly matched the one used by all the synthetic suites. Across 15,000 scenarios, 9,000 completed on the first attempt and 4,000 more completed after resume. The remaining 2,000 stopped as expected on a route change or inconsistent sender evidence. No live test or publishing step was performed in this review.

### Earlier results

The initial [clean Windows run](https://github.com/arafatislam41/FirstChat-Desktop/actions/runs/51772485160) passed all 117 unit tests, abrupt process exit in both insertion and unrendered-slot cases, 1,500 generated scenarios, the delayed WebView2 suite, and the installer and portable tests. The runner installed the checksum-pinned Beta 4 build, created synthetic history, upgraded, reinstalled, restored that history from backup and checked removal. The local run included 15,000 generated scenarios. The separate desktop acceptance suite verified an accessible primary action, pause feedback, actual pause acknowledgement, resume, a narrow window and five export formats.

| Synthetic messages | Normal median | Earlier checks median | Time saved | Normal P95 | Earlier checks P95 |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 1,000 | 46.948 s | 35.901 s | 23.53% | 47.116 s | 36.505 s |
| 10,000 | 428.762 s | 312.952 s | 27.01% | 431.106 s | 319.861 s |

[All 120 runs](beta5-replay.csv) matched the expected IDs and sender totals. Each size has 30 paired comparisons. P95 uses the nearest rank. The faster option took less time in 30 of 30 short pairs and 29 of 30 long pairs. Checks were preserved at 200 reads per 1,000 and 2,000 reads per 10,000. The initial packaging build was checked again over three additional pairs at each size. All twelve runs matched, with median reductions of 24.02% and 27.31%. Separate delayed-row tests with 1.35, 2 and 5 second delays each recovered all 100 records.

| Development soak | Elapsed | Expected | Saved | Peak app working set | Largest sampled browser group working set |
| --- | ---: | ---: | ---: | ---: | ---: |
| Two hours | 7,201.1 s | 283,300 | 283,300 | 140,746,752 bytes | 348,897,280 bytes |
| Eight hours | 28,802.6 s | 1,033,940 | 1,033,940 | 141,590,528 bytes | 379,564,032 bytes |

The soak exercises a hidden WebView2 fixture and repeated database commits, with a two-second delay between batches. The number of processed batches depends on machine load. Browser group samples sum working sets across the profile's processes and may include shared pages. The soak checks the final record and duplicate counts, sender balance and empty text journal. It does not simulate live network availability.

### Saved history and resume

The expanded local suite passed 133 unit tests. A simulated 4,800-message conversation had two missing records within its saved range and 65 arrivals after the cutoff. Verification held the displayed total constant, repaired both missed records, continued from the original edge and matched all 4,800 IDs with zero duplicates. Separate cases covered a missing saved ID, changed sender, changed order, a disputed ID that vanished, cancellation and multiple overlapping windows. The review handled a displaced first row and a jump beyond the overlap. Two further fixtures included every original ID but had ambiguous or contradictory ordering. Both stopped without adding messages. Moving windows with a voice note, an album and its repeated preview were accepted only after confirmation. Single reads, disappearing media and a sender change left the total unchanged. The desktop acceptance suite checked the saved-scan action on a stopped task. The 1,500 generated scenarios, abrupt exit tests and delayed-row suite were repeated after this change.

### Offline tests for partial windows

An earlier local run passed 145 unit tests, including 12 new cases. The last [Windows CI run](https://github.com/arafatislam41/FirstChat-Desktop/actions/runs/51826199690) tested the earlier 133-test revision. The local rerun covered both abrupt exits, synthetic desktop acceptance, delayed WebView2 rows and 15,000 generated scenarios. Of those scenarios, 13,000 completed, including 4,000 successful resumptions. The remaining 2,000 stopped as expected. The new changes have not been tested on a live chat or released.

In the synthetic six-record fixture, two complete views contain a candidate voice note between the same saved neighbours. A later clipped view changes the candidate's sender, role, event classification, neighbour, media type or album size. All six variants previously completed. They must now preserve the six saved messages and flag the disagreement. A separate set of cases checks that a less detailed preview cannot erase a confirmed voice note, reel or album.

At a stable boundary, a delayed record can still appear during three extra stationary observations. The fixture with a permanent omission reports five of six saved records matched, one unseen and one disputed addition. These numbers survive backup and restore. A successful retry clears the summary. If the overlap breaks before the oldest boundary, the missing count stays unknown. The isolated desktop acceptance test checks the English and Bengali labels. These tests do not establish recovery on a live conversation.

### Incomplete rows and recovery

On the original Beta 4 implementation, the new WebView2 regression returned COMPLETED with 99 out of 100 when a row was present but lacked a layout box for 2 seconds. The new reader records pending slots within the same traversal as visible rows. The counter rechecks the neighbours and saved boundary. Hidden slots are never counted. The regression rejects any incorrect ID set, duplicate write, sender split, total or completion status.

The generated suite exercised 15,000 deterministic scenarios. 6,000 runs reached an expected safe stop, including 4,000 that recovered after reloading the saved checkpoint. The other 2,000 stopped on an unexpected route or sender conflict. The 13,000 completed results include the recovered scans. The oracle checks every expected ID, role, eligible type promotions, sender totals, voices, shared records, event counts and default text storage. These runs use simulated waits.

The storage benchmark processed 1,100,000 synthetic rows with 11,000 extra repeated inserts. Observed counts matched every expected position and sender role. This measures SQLite and analytics, independently of Messenger loading time. The separate Windows acceptance suite exercises a live WPF dispatcher, dashboard buttons, English and Bengali layouts, isolated WebView2 fixtures, export formats and local history.

### Reproduction

From a clean checkout, run the locked restore, browser bundle and Release build commands in the Windows workflow. The following tests use synthetic data.

On the local test host the default npm command shell did not resolve the installed esbuild shim. Running `npm --script-shell="$((Get-Command powershell.exe).Source)" run build` used the same locked package and produced the same embedded browser bundle without changing global settings.

```powershell
dotnet test FirstChat.Desktop.sln -c Release --no-build
dotnet run --project tests/FirstChat.PerformanceTests -c Release --no-build -- --crash-test
dotnet run --project tests/FirstChat.PerformanceTests -c Release --no-build -- 15000 --scenarios
foreach ($size in 10000, 50000, 100000) {
    dotnet run --project tests/FirstChat.PerformanceTests -c Release --no-build -- $size --repair-benchmark
}
dotnet run --project tests/FirstChat.PerformanceTests -c Release --no-build -- 1100000
dotnet run --project tests/FirstChat.Replay -c Release -- --regression
dotnet run --project tests/FirstChat.Replay -c Release -- --slow-history
dotnet run --project tests/FirstChat.Replay -c Release -- --pairs
```

The paired test alternates the order of normal and early checks for 1,000 and 10,000 messages. It uses real WebView2 reads of 40 recycled elements, 10 rows per move, controlled ends of history, and the actual counter and store. Timing starts after fixture setup and ends before the test oracle runs. Each option uses the same safety checks. The long runs use a development build, with separate profiles and overlapping background tests on one PC. They are not clean-room benchmarks of the final package.

A separate, bounded live smoke test used the previously selected conversation. It stopped, reopened an isolated checkpoint, rechecked its location and added further records from the older part of the transcript. The log of message contents stayed disabled. Private conversation details are excluded. No independent full-thread reference was available.

## Beta 4 · Regression tests

The local .NET suite passed 106 cases. In eight synthetic interior positions Beta 3 reported 9 of 10 messages as complete when a late ID appeared only once. Beta 4 saved nine, left one pending and refused completion in all eight. After reopening and observing the complete sequence, it returned ten. Quoted photos and reels stayed replies in the WebView2 fixture. Seven actual messages produced three shared messages, two replies and two voice notes. A call remained separate.

Run these from the repository root on Windows with .NET 10, WebView2 and Node installed.

```powershell
npm ci
npm run build
dotnet restore FirstChat.Desktop.sln --locked-mode
dotnet build FirstChat.Desktop.sln -c Release --no-restore
dotnet test FirstChat.Desktop.sln -c Release --no-build
dotnet run --project tests/FirstChat.PerformanceTests -c Release --no-build -- --crash-test
dotnet run --project tests/FirstChat.PerformanceTests -c Release --no-build -- 10000 --scenarios
dotnet run --project tests/FirstChat.PerformanceTests -c Release --no-build -- 1100000
dotnet run --project tests/FirstChat.Replay -c Release
```

The generated run uses seeds 0 through 9,999 with ten scenario families, simulated waits, variable senders, calls and media. There were 6,000 ordinary completions and 4,000 deliberate stops. Of those stops, 2,000 were resumed to completion. The other 2,000 involved a changed conversation or conflicting sender evidence. Each accepted full result matched the known fixture and default journals stayed empty. This is a controlled test distribution, not a prediction of live failure rates.

A child process exited immediately after a pending ID was persisted. The parent reopened SQLite, checked the pending count and recovered the message. Tests also simulate SQLITE_FULL using a per-connection page limit and reject a damaged history without a partial restore. During a limited live scan, saved totals did not increase while the app sought the checkpoint. New rows were added after the boundary matched. The scan was intentionally stopped. Private statistics are excluded. Independent full-thread accuracy, real calls and actual Windows sleep are unverified.

The packaged application supports `--soak <fresh-local-directory>` (two hours) and `--overnight <fresh-local-directory>` (eight hours). Each runs a synthetic hidden WebView2 and verifies storage and sender counts. Keep the machine awake. These are independent of live Messenger and the full traversal algorithm.

### Beta 4 measurements and their scope

Both hidden WebView2 tests used an early Beta 4 development build and separate local profiles. Each batch presented 100 synthetic IDs with a 20-ID overlap after the first batch. The harness checked the running total and sender split at each step, then checked the database totals, duplicate count and empty default journal. These tests exercise sustained browser reads and storage. The packaged scan, real network, calls and end-to-end traversal have separate coverage.

| Duration | Expected | Stored | Peak app memory |
| --- | ---: | ---: | ---: |
| 7,200.3 seconds | 283,060 | 283,060 | 138,645,504 bytes |
| 28,802.2 seconds | 1,133,220 | 1,133,220 | 138,186,752 bytes |

The separate storage run retained 1,100,000 records, excluded 11,000 deliberately repeated IDs and found zero missing or misattributed records. It used 136.948 seconds of wall time, 106.109 CPU seconds and 72,937,472 bytes peak working set. App memory excludes WebView2 processes.

Five development replays in each mode returned 1,000 messages with 500 self sends. Median wall time was 47.747 seconds adaptive and 140.683 seconds with fixed waits. A separate jump simulation compared nearby recovery with searching again from the newest end at five offsets. Median requested delay fell from 70.36 to 1.98 seconds. Simulated delays do not predict live recovery time.

[Clean Windows CI](https://github.com/arafatislam41/FirstChat-Desktop/actions/runs/51650213740) verified the pinned Beta 3 installer, synthetic history, upgrade to Beta 4, same-version reinstall, local history backup and restore, removal and portable launch. No personal profile was involved.

## Beta 3 · Local verification

All 82 .NET tests passed. Resume tests cover both previously counted players that disappear and remount and newly loaded players at the saved edge. Six voice players mounting together reproduced a false stall after four verified corrections. Resetting the retry limit after each persisted correction allowed all six classifications to be updated without changing the total. A regression fixture starts with a 10-message window missing one of the first nine records, then delivers the complete window after the third observation. Beta 2 incorrectly reported 9 as complete in six cases. Beta 3 counted all 10 in each case. The newest slot is deliberately excluded because it defines the initial cutoff. Other tests cover role conflicts, stale saves, hint rejection, hybrid mismatches, DPAPI journal rollback and deletion.

Run `dotnet run --project tests/FirstChat.Replay -c Release` from the repository root on Windows. It uses an isolated WebView2 profile, a 40-row DOM and 10-row steps over 1,000 synthetic messages, with the replay adapter controlling the scroll boundaries. One development run measured 47.757 seconds with adaptive settling and 140.857 seconds with fixed 600 ms base delays. Both returned 1,000 messages, 500 self sends. This measures a deterministic local replay without network delays. Do not extrapolate it to live throughput.

The 1,100,000-record storage benchmark took 152.841 seconds, 122.265 CPU seconds and 73,105,408 bytes peak working set on this run. All 11,000 injected duplicate IDs were skipped. No missing or misattributed records were detected. Earlier beta timing was 144.717 seconds. The measurements were made under different concurrent loads.

A second replay returned 1,000 messages in each configuration, with 47.995 seconds adaptive and 140.732 seconds fixed. The packaged application test covers bounded position hints, voice and call separation, text capture controls, hybrid matching, an immutable source, subsequent message catch-up and local report formats. Clean Windows CI exercises setup, same-version reinstall, removal and ZIP extraction. It does not upgrade the user's own installed copy.

In a consented live conversation, a development build preserved partial progress through interruption. Recovery successfully crossed previously counted regions and recognized a late voice player. A later window exposed previously unseen IDs without trustworthy coverage and the session stalled. The test did not establish ground truth. No private messages or conversation-specific metrics are included.

## Beta 2 · Local synthetic verification

All 60 .NET cases passed. New cases include incoming messages during initial stabilization, voice exports, repeated players sharing an ID, missed and video calls, cancellation followed by database reopen, stale writers, missing IDs, reordered anchors and incremental updates spanning multiple windows. A 1,000-message scenario injected five call interruptions and scroll jumps. Expected and actual both equalled 1,000 with 500 self sends and no duplicates. A separate test held a call overlay for 90 simulated polls with no scroll or increase. Delays were simulated in these cases.

The WebView2 self-test exercises audio elements, English and Bengali voice controls, call cards, an incoming call dialog, plain text mentioning a call and a quoted player. The test uses a local synthetic page. Actual call UI, every language variant and real-time recovery in a live chat remain unverified for this build.

## Beta 1 · Earlier results

Run dotnet test FirstChat.Desktop.sln -c Release. All 49 cases passed locally. Coverage includes route rejection, event exclusion, individual attachment and caption handling, repeated photo, link and reel IDs versus separate sends, sender totals, SQLite reopen, rollback, overlap, gaps, incremental work, cancellation and recovery. This does not cover every platform layout.

The packaged installed and portable executables passed isolated synthetic acceptance. The harness rendered 12 screens, switched languages and themes, hid and restored the shell, checked queue admission, exported JSON, CSV, XLSX, HTML and PDF, counted 100 messages including 50 self sends, and exercised search through exhaustion and earliest accessible selection. The installer passed same-version reinstall and removal. Visual samples in assets contain synthetic data only.

## Performance

Run dotnet run -c Release --project tests/FirstChat.PerformanceTests -- 1000000. The [six measurements](performance.json) use a Ryzen 5 5600, alternating senders, an extra repeated ID per hundred records and batches of 2,000. All totals matched with zero detected sequence or role errors. CPU is process time. Peak working set here is sampled at batch boundaries. This measures local storage and verification, excluding network and browser latency.

## Limited live verification

A user authenticated and chose one Messenger conversation. The selected route and browser session persisted across test launches. A hidden-window developer run exercised pause and resume. At the six-minute diagnostic cutoff the scan stopped with balanced sender totals and detected duplicate observations. CANCELLED was intentional. No independent full transcript or per-media truth set was used. Search reached STALLED without verified results and was cancelled. No other conversation was used. No private page content is part of this report.

Live delivery of notifications, sleep, forced network failure, forced termination, other layouts, Windows 10, clean-machine runtime setup and a multi-hour session remain unverified. Use a separate consented test account for further live work. Never send private test material to CI.

## Background soak

An isolated development build ran a hidden synthetic WebView2 159.0.4402.78 page for 1,801.8 seconds. The harness re-read 100 rows per tick with 20 overlapping IDs after the first tick. Expected and actual both reached 70,980. Peak app working set was 128,344,064 bytes. At tick 871 the app had consumed 14.047 CPU seconds. The largest minute sample of the browser parent was 125,378,560 bytes. Renderer children are excluded. This was a development soak, separate from the final package smoke tests and live account test.
