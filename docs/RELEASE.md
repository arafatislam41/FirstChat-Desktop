# 1.0.0-beta.3 · Windows x64

[Download the unsigned Windows beta](https://github.com/arafatislam41/FirstChat-Desktop/releases/tag/v1.0.0-beta.3). The update client checks GitHub release metadata on request. SHA-256 checks file integrity, not publisher identity.

Includes embedded Messenger, message counting, checkpoint history, optional JSON import, search and date tools, queue controls, tray operation and five local report formats. Read [installation](INSTALL.md) and [test evidence](TESTING.md).

## Beta 3 changes

See the [changelog](../CHANGELOG.md) and [privacy guide](../PRIVACY.md). Beta 3 rechecks late insertions, caches the document reader, watches layout changes and stores up to 12 recent checkpoint sequences. A pixel hint can help recovery, but the counter must verify IDs before moving forward.

The Message counter screen offers two opt-ins. One saves available text for this count or import using DPAPI. The other checks for arrivals once after a successful full recount. The optional hybrid workflow is under History. Use only a completed, stable-ID export with a known sender identity. Ensure the correct live chat is selected. Failure leaves the original import intact.

## Counting boundaries

A full count fixes its newest message at the first usable bottom position. For example, if 20 new messages arrive after the scan starts, let it complete, then use **Update new messages**. The update verifies the previous newest IDs before adding newer records. It does not revisit old edits or deletions.

Recognized voice notes count once per stable ID. Recognized calls stay in the event breakdown. During a detected call dialog the app waits. If the scroll position changes, it checks the oldest saved edge, retries, then searches for that edge again without adding messages along the way. The retry budget resets after verified progress.

History shows the oldest dated message available. The actual resume boundary uses ordered ID hashes. Stale saves cannot replace a newer count or changed boundary. An unresolved gap preserves the partial count. [Recovery steps](TROUBLESHOOTING.md) · [Upgrade guide](INSTALL.md#upgrade-from-beta-1)

## Verification

All 79 local tests passed. A synthetic thread with five interruptions finished at 1,000 of 1,000 messages with no duplicate count. The extracted portable app passed synthetic WebView2, export and navigation checks. Live calls and an in-place installer upgrade over an earlier beta have not been verified.

## Recovery in practice

The app can traverse windows of previously verified records while keeping the count fixed. Near recent checkpoints, it uses smaller steps. A voice player that appears late for a known sender and stable ID can correct the type without adding to the total. An unresolved identity gap or conflicting sender still stops the task. A live test demonstrated both successful recovery and a later unresolved gap. Never add two partial results.

## Known limitations

- Only rendered history is accessible. Deleted, inaccessible, encrypted or unsynced history may be absent. A partial task can contain valid records without covering every message.
- Search stalled on the live layout tested with Beta 1. Do not rely on the first-message or date finder until results can be verified. A successful fixture does not establish live compatibility.
- Layout, account, region and language changes affect labels, timestamps and sender attribution. Full scans stop if stable message IDs remain unavailable. Charts use available timestamp metadata.
- The app must stay running and Windows awake. Notifications depend on Windows settings. The queue and resume workflow need user oversight after interruption.
- Portable mode uses the normal per-user data directory. No password-protected archive extraction, account recovery or PIN automation. Some technical status labels remain English.
- Production qualification requires a longer supervised live comparison, interruption tests and signed distribution.

## Packaging

Run the README build first, then ./scripts/package.ps1 with Inno Setup 6 installed. Run ./scripts/accept.ps1 only under an isolated Windows test account without an existing installation. It performs a real install, same-version reinstall, uninstall and portable smoke test. Share only the versioned installer, ZIP and SHA256SUMS.txt with authorization. Never upload the artifacts directory wholesale.
