<div align="center">

<img src="assets/Brand.png" width="88" alt="FirstChat Desktop logo">

# FirstChat Desktop

**Count accessible Messenger messages on Windows while you work.**

[![Windows build](https://github.com/arafatislam41/FirstChat-Desktop/actions/workflows/ci.yml/badge.svg)](https://github.com/arafatislam41/FirstChat-Desktop/actions/workflows/ci.yml)
![Windows](https://img.shields.io/badge/Windows-x64-0078d4)
![.NET](https://img.shields.io/badge/.NET-10-512bd4)
[![License](https://img.shields.io/badge/license-MIT-168272)](LICENSE)
[![Version](https://img.shields.io/badge/version-1.0.0-blue)](https://github.com/arafatislam41/FirstChat-Desktop/releases/tag/v1.0.0)
![Downloads](https://img.shields.io/github/downloads/arafatislam41/FirstChat-Desktop/total)

**v1.0.0 · [What changed](docs/RELEASE.md) · [Upgrade from earlier betas](docs/INSTALL.md#upgrade-from-beta-1) · [v1.0.1-beta.1 prerelease](https://github.com/arafatislam41/FirstChat-Desktop/releases/tag/v1.0.1-beta.1)**

**[Download installer](https://github.com/arafatislam41/FirstChat-Desktop/releases/download/v1.0.0/FirstChat-Desktop-Setup-v1.0.0-x64.exe) · [Portable ZIP](https://github.com/arafatislam41/FirstChat-Desktop/releases/download/v1.0.0/FirstChat-Desktop-v1.0.0-x64.zip) · [SHA-256](https://github.com/arafatislam41/FirstChat-Desktop/releases/download/v1.0.0/SHA256SUMS.txt)**

[বাংলা নির্দেশিকা](README.bn.md) · [Installation](docs/INSTALL.md) · [Known limitations](docs/RELEASE.md) · [Privacy](PRIVACY.md)

</div>

FirstChat Desktop counts individual messages in a conversation you select. Compare sender totals, explore activity by date and save a report on your PC. The app uses its own browser profile and works independently of the Chrome extension.

> [!IMPORTANT]
> **Coverage and limitations.** Local tests passed for counting, tray operation and exports. A limited live scan resumed and added further records before a planned stop. Full counts remain unverified. Search stalled in Beta 1. Check coverage before relying on totals or dates. The Windows binaries are unsigned.

![Dashboard with synthetic data](assets/dashboard-review.png)

## New in 1.0.0

- **Wait for incomplete rows.** The counter saves the position of an unresolved message slot and checks its neighbours before proceeding. Stop and resume preserves that obligation. An unverifiable slot leaves a partial result.
- **Verify and resume.** If a saved scan stops on an unfamiliar message, select the same chat and use **Task manager → Verify and resume**. The total stays fixed while FirstChat checks the saved range. Only confirmed additions can change the total. A conflicting history stays incomplete.
- **Faster checks on stable pages.** Enable **Settings → Check stable pages sooner** to try earlier checks after three clean observations. Balanced and Performance support this option. Eco retains its fixed delay.
- **One dashboard for the selected chat.** Inspect saved counts, pending checks, recent throughput, recovery, and media. Resume a saved scan or update a compatible completed one.
- **Album corrections.** Extra photos in a previously counted message update photo items. Changes to sender identity or event classification require verification.

In 30 paired synthetic development replays per size, earlier checks reduced median time by **23.53%** for 1,000 messages and **27.01%** for 10,000. All 120 runs matched the expected IDs and sender totals. A real Messenger chat can load at a different speed. See the [Beta 5 test record](docs/TESTING.md) and [raw replay results](docs/beta5-replay.csv). All screenshots use artificial data.

<details>
<summary>Recovering a stopped count in Task manager</summary>

![Verify and resume on a synthetic saved count](assets/saved-review.png)

</details>

## Features from Beta 4

- **Unresolved messages survive a restart.** When an ID appears briefly inside a saved window, the app keeps the unconfirmed sequence. If it disappears, counting stops with a partial result. Resume that scan to recheck it.
- **Media attribution** groups compatible duplicate players, filters quoted shares and lists observed photo items separately from the number of messages. Several delayed media types can be corrected together.
- **History backup** under Privacy restores missing scans on the same Windows account. Keep the file private. It contains metadata and any saved, protected text. Browser data and settings are excluded.
- **Task manager** shows pending IDs, sender uncertainty, retries, media corrections and recent progress. Save a diagnostic summary without names, message bodies or chat routes.

![Task manager with synthetic media](assets/progress.png)

## Other features

- **Late messages** · If a previously missing ID appears between verified neighbours, FirstChat rechecks the sequence before committing the extra record. A changed sender role or newly recognized call can stop a count for review.
- **Adaptive waiting** · Balanced and Performance check for changes to the transcript. Eco keeps fixed delays. A position hint can shorten recovery, but matching IDs remain necessary.
- **Coverage checks** · Open Task manager to see batches, late rows, retries, voice messages, call events and checkpoint history. A zero gap count cannot prove that Messenger exposed every message.
- **Catch-up** · On Message counter, opt into one update at the end of a completed full scan.
- **Hybrid** · Select a chat and import a matching single-thread archive with your correct sender name. In History, use **Combine with selected** on the completed import. Three recent IDs must match in order, with matching sender roles. The original stays separate. Many exports lack usable IDs.
- **Optional local text** · Turn on text storage for a single count or import. Open or delete the entries under **History → Text log**. Read [what is stored](PRIVACY.md) before enabling it.

## What happens when a scan is interrupted?

| During a full count | Version 1.0 behavior |
| --- | --- |
| A new message arrives | The scan keeps its original cutoff. Choose **Update new messages** after completion to include later arrivals. |
| A recognized call dialog appears | The app waits without scrolling or increasing the count. Call records are separate from messages. |
| A voice player appears more than once | One stable message ID contributes one message. Separate sends with distinct IDs count separately. |
| The page jumps to another position | The total stays fixed while FirstChat checks the saved messages in order. If the IDs cannot be verified, the task stops at **STALLED**. |
| You restart the app | Choose **History → Resume** for the saved session. Reaching the last verified position may require scrolling again. |

## What you can do

| Task | How it works |
| --- | --- |
| Count in the background | Start a full recount and minimize to the tray. Pause, resume or save progress. Keep Windows awake. |
| Check repeated messages | Stable IDs help separate repeated previews from separate sends of the same photo, link or reel. Missing IDs can create uncertainty. |
| Explore activity | Review sent, received and unknown counts, message types and trends using available timestamps. |
| Work offline | Import readable JSON files or a ZIP for one conversation. Export PDF, Excel, HTML, CSV or JSON reports. |
| Find early messages | Experimental search and date tools stop when they cannot verify progress. |

## Before you sign in

Use only conversations you have permission to process. Sign in on the provider page yourself. Browser site data and local scan metadata remain on this Windows account. Text logging is off by default. Opt-in text uses Windows account protection. Reports may reveal activity patterns. Read [how to clear local data](PRIVACY.md).

## Count a conversation

1. Open Messenger in FirstChat. Sign in yourself, restore any secure history and open one conversation you have permission to process.
2. Choose **Select conversation** and verify the selection. Opening a conversation can mark it read.
3. Under **Message counter**, start a full recount. Leave the embedded conversation unchanged. Minimize to tray to keep working.
4. New messages arriving after the initial boundary are excluded. Use **Update new messages** after a completed scan. Recognized voice notes count once and call events are separate.
5. Restore from the tray and check the task state and coverage before interpreting totals. A stalled task can be incomplete even when all sender subtotals add up.
6. Select a history entry for analytics or save a local report. For offline work, import readable JSON parts for one conversation.

![Analytics from the synthetic test](assets/analytics.png)

## What we verified

| Test | Result |
| --- | --- |
| Version 1.0 unit tests | 291 passed, 0 failed |
| Saved history | 4,800 expected messages, two missed IDs recovered, 65 later arrivals excluded |
| Generated recovery cases | 15,000 expected outcomes, including 4,000 successful resumptions |
| Delayed history | 100 of 100 after a 90-second delay in WebView2 |
| Beta 5 storage | 1,100,000 records, 11,000 inserted repeats, zero missing records or sender errors |
| Desktop dashboard | Light, dark, Bengali, selected-session isolation, pause and resume tested |
| Briefly visible messages | 0 false completions in 8 interior positions, with recovery after reopening |
| Generated scenarios | 10,000 cases, including 2,000 resumptions after safe stops |
| Delayed rows | All nine positions tested returned 10 of 10, including both voice messages |
| Repeated interruption fixture | 1,000 messages, five jumps and calls, no duplicate count |
| Beta 4 portable WebView2 test | Voice players, call dialog, quoted audio, count and report export passed |
| Beta 1 synthetic storage benchmark | Up to 1,100,000 records, no detected count or sender mismatch |
| Beta 1 hidden WebView2 fixture | 70,980 of 70,980 records in 30 minutes |
| Beta 1 Windows 11 x64 packaging | Setup, reinstall, uninstall and portable launch passed |
| Beta 1 live Messenger | Partial background count and pause/resume verified. Full accuracy remains unverified. |

In five earlier Beta 4 WebView2 replays per mode, median time for 1,000 messages was **47.747 seconds** with adaptive settling and **140.683 seconds** with fixed base delays. Each run observed 500 self sends. Actual Messenger loading and recovery may take much longer.

Two separate hidden-window tests on a Beta 4 development build matched all 283,060 expected synthetic records in two hours and all 1,133,220 in eight hours. The [clean Windows upgrade test](https://github.com/arafatislam41/FirstChat-Desktop/actions/runs/51650213740) also passed.

These benchmarks exclude live network delays. All screenshots use synthetic records. [Test methods](docs/TESTING.md) · [Raw benchmark data](docs/performance.json) · [Roadmap](ROADMAP.md)

## Develop

On Windows x64 with .NET 10 SDK, WebView2 Runtime, Node.js and PowerShell 7, run the following in the repository root.

```powershell
npm ci
npm run build
dotnet restore FirstChat.Desktop.sln --locked-mode
dotnet build FirstChat.Desktop.sln -c Release --no-restore
dotnet test FirstChat.Desktop.sln -c Release --no-build
dotnet run --project src/FirstChat.Desktop
```

[Architecture](docs/ARCHITECTURE.md) · [Test evidence](docs/TESTING.md) · [Troubleshooting](docs/TROUBLESHOOTING.md) · [Contribute](CONTRIBUTING.md) · [Security](SECURITY.md) · [Dependencies](THIRD-PARTY.md) · [MIT](LICENSE)

## Support

[Report a bug](https://github.com/arafatislam41/FirstChat-Desktop/issues/new/choose) using synthetic examples. Never upload private chats, screenshots, tokens, PINs or browser profiles.

Maintained by [Md. Arafat Islam](https://github.com/arafatislam41). Independent of Meta, Facebook and Messenger. [Original FirstChat extension](https://github.com/arafatislam41/FirstChat).
