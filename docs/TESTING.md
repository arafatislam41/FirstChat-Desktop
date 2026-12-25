# Windows beta test record

## Beta 5 · Windows x64

### Results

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

### Incomplete rows and recovery

On the original Beta 4 implementation, the new WebView2 regression returned COMPLETED with 99 out of 100 when a row was present but lacked a layout box for 2 seconds. The new reader records pending slots within the same traversal as visible rows. The counter rechecks the neighbours and saved boundary. Hidden slots are never counted. The regression rejects any incorrect ID set, duplicate write, sender split, total or completion status.

The generated suite exercised 15,000 deterministic scenarios. 6,000 runs reached an expected safe stop, including 4,000 that recovered after reloading the saved checkpoint. The other 2,000 stopped on an unexpected route or sender conflict. The 13,000 completed results include the recovered scans. The oracle checks every expected ID, role, eligible type promotions, sender totals, voices, shared records, event counts and default text storage. These runs use simulated waits.

The storage benchmark processed 1,100,000 synthetic rows with 11,000 extra repeated inserts. Observed counts matched every expected position and sender role. This measures SQLite and analytics, independently of Messenger loading time. The separate Windows acceptance suite exercises a live WPF dispatcher, dashboard buttons, English and Bengali layouts, isolated WebView2 fixtures, export formats and local history.

### Reproduction

From a clean checkout, run the locked restore, browser bundle and Release build commands in the Windows workflow. The following tests use synthetic data.

```powershell
dotnet test FirstChat.Desktop.sln -c Release --no-build
dotnet run --project tests/FirstChat.PerformanceTests -c Release --no-build -- --crash-test
dotnet run --project tests/FirstChat.PerformanceTests -c Release --no-build -- 15000 --scenarios
dotnet run --project tests/FirstChat.PerformanceTests -c Release --no-build -- 1100000
dotnet run --project tests/FirstChat.Replay -c Release -- --regression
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
