# Beta 5 saved history review

**Historical audit of a Windows development build.** The audit was evaluated against the working tree based on `82258b5`. This record covers synthetic tests only. The original personal checkpoint and Messenger profile were excluded. None of these results establishes why a particular live transcript stopped returning every saved ID.

## Findings and decisions

| Audit finding | Change and remaining limit |
| --- | --- |
| F-01, F-02 | An empty keyed shell stays pending. A label wrapper supplies metadata to its keyed bubble. A hidden distinct row creates a gap. A hidden copy of a readable row cannot become a gap neighbour. Unknown future page layouts remain a risk. |
| F-03, F-06 | Check IDs between saved neighbours during navigation, including before the bottom settles. Persist bracketed disputes. Keep unproven outer IDs local to a review. Exclude an arrival seen beyond the original cutoff even when that cutoff is recycled. |
| F-04 | Rebuild the old edge and tip from one proven order. Include confirmed insertions when the current window overlaps only part of the latest snapshot. |
| F-05, F-15 | Repeated adjacent observations can span viewports. Reject contradictory positions, flickering additions between visible endpoints and non-adjacent duplicate IDs. Persist order of new batches in `order_windows` and check it on later reviews. Old saves only have the original anchors and any newer evidence collected since upgrade. |
| F-07 | A new pending proof protects ID, role, sender and event identity independently of minimum media evidence. A full review can reassemble a smaller viewport after reopen. Legacy pending proofs still require their original match. |
| F-08 | A bounded anonymous marker can resolve into one or several real rows. Zero rows leave it pending. A disappearing loading marker alone cannot distinguish a missing message from an empty placeholder. Outstanding gaps may still require simultaneous visibility. |
| F-09 | Reset retries on progress toward the cutoff, ignore only demonstrably later gaps, and bound a return after a jump. Confirmed unknown senders remain unknown. Calls count as events. Some stalls still require a full range review, which can be slow. |
| F-10, F-23 | Stage richer media over three observations and write it with recovered rows in one transaction. Reject conflicting strong types. Track the prior photo count to avoid querying unchanged albums repeatedly. |
| F-11, F-13, F-21 | Observe wrapper removals and ID recycling, disconnect on loss of the transcript and restart the quiet period on motion. Reverse direct flex groups while preserving the order within each wrapper. Fixtures use a local WebView2 document. They do not exercise a real SPA account transition. |
| F-12 | An update stops at the first known batch missing its expected newest ID. The completed session stays unchanged. |
| F-14 | A pinned header cannot prove the beginning. An unquoted restoration warning can block completion. Language and markup coverage are finite. |
| F-16 | Unkeyed imports remain ambiguous. No content/time deduplication was added because two real sends may have identical content and timestamps. |
| F-17, F-18, F-19 | Preserve captioned photos and album item counts, filter quoted media, improve compatible promotions, and retain available text and timestamps across duplicate representations. |
| F-20 | A displaced contiguous prefix must return in order before completion. The original newest ID stays fixed. An unexplained interior omission is still a stop. |
| F-22 | Reuse the adapter, avoid the full header scan away from the boundary in count mode and find the first visible timestamp without sorting all labels. No new speed claim was benchmarked. |
| F-24 | Validate sender identity and participant scope on corrections and verify atomic rollback. The store continues to use a single writer. A broader concurrency redesign was outside this pass. |

## Second review

All five static predictions were reproduced on synthetic data. Before the corresponding fixes, eight of the first 16 new .NET cases failed, along with three checks in WebView2. The follow-up suite in [RecoveryEvidenceTests.cs](../tests/FirstChat.Tests/RecoveryEvidenceTests.cs) now contains 26 cases, including further failures found during testing. The full local .NET suite passed 209 tests.

| Finding | Confirmed behavior after the fix |
| --- | --- |
| Recycled rows | The reader follows single-message wrappers. A replacement between mounted neighbours cannot erase the original ID. If either candidate vanishes, returns outside those neighbours or fails verification after restart, the scan holds its last count. A confirmed later arrival outside the cutoff cannot block that count. |
| Quoted metadata | A quote or hidden element cannot supply the author or timestamp of a reply. Missing metadata remains unknown. A visible reply's own metadata still wins. |
| Interrupted media | A clipped text preview cannot erase a previously observed voice player. Additional messages can split a pending pair only after their positions and identities have been verified. A moved, vanished or conflicting record blocks the repair. |
| Protocol 4 albums | A bigger preview keeps the original protocol and item count. Protocol 5 still corrects the album after confirmation. The two paths both keep a single message. |
| Smaller viewports | A pending ID recorded by the observer can be recovered across overlapping windows. Disappearance or reappearance in another gap blocks the repair. |

### Order storage benchmark

Each synthetic history was written in batches of 10, then reviewed 10 times with one new interior ID on each pass. The old implementation appended a full copy of the verified order after every repair. The new implementation first checks every old window and every consecutive link. A fully covered history then needs only the two neighbours and one inserted ID per repair. Incomplete histories still get a full sequence on the first successful repair. This update never deletes older windows.

| Original messages | Order JSON before | Order JSON after | Review time before | Review time after |
| ---: | ---: | ---: | ---: | ---: |
| 10,000 | 3,998,954 B | 398,054 B | 1,227 ms | 1,137 ms |
| 50,000 | 19,986,954 B | 1,986,054 B | 4,903 ms | 3,884 ms |
| 100,000 | 39,971,954 B | 3,971,054 B | 9,000 ms | 7,172 ms |

At 100,000 messages, the initial order took 3,969,964 bytes. The 10 repairs added 1,090 bytes with the new logic. The full history backup after 10 repairs measured 26,341,376 bytes, down from 62,390,272. Each run checked the total, the inserted ID, duplicate count, outstanding obligations and saved counters after each repair. A separate regression restored the backup and rejected a permutation of recovered rows.

[All 24 samples](beta5-order-repair.csv) include the states after 0, 1, 5 and 10 repairs. Times are cumulative wall-clock time inside the synthetic reviews, excluding initial writes and backups. Allocation is cumulative on the executing thread. The three sizes ran concurrently once per implementation, so timing depends on machine load. The storage figures describe the serialized order column. No live Messenger speed or whole-chat completeness was measured.

## First review evidence

The first regression set reproduced 11 failures among 12 .NET cases and nine failing WebView2 checks before the corresponding changes. The expanded local suite passed 183 .NET tests. It includes 38 new cases in [ReviewRegressionTests.cs](../tests/FirstChat.Tests/ReviewRegressionTests.cs). Two separate child processes terminated with pending work. Both recovered after WAL reopen.

[ReviewFixtures.cs](../src/FirstChat.Desktop/ReviewFixtures.cs) initially added 11 checks to the isolated desktop acceptance suite. The second review added three more. The delayed-row replay matched all 100 expected IDs in each of four runs at 1.35, 2 and 5 seconds, including both polling modes at 2 seconds. The fixture suite exercises synthetic pages and local storage. [Reproduction commands](TESTING.md#reproduction) are available in the test record.

The deterministic run passed seeds 0 through 14,999. Of the 15,000 scenarios, 9,000 completed immediately and 6,000 stopped as expected on the first attempt. Of those 6,000, 4,000 resumed successfully with restored evidence. The remaining 2,000 halted on a route change or a conflicting row. The total of 13,000 completed scenarios already includes all successful resumptions. These cases use 15 synthetic scenario patterns with simulated waits.

## Release limits

At the time of this audit, the local changes had not been published or tested in a new live session. Later checks are documented in the [test record](TESTING.md). Old data was not rewritten to invent missing sequence evidence. The proposed protocol migration and automatic reconciliation of unavailable or unsent history remain deferred. Missing evidence must keep the original total on hold.
