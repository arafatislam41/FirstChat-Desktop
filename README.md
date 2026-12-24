<div align="center">

<img src="assets/Brand.png" width="88" alt="FirstChat Desktop logo">

# FirstChat Desktop

**Count accessible Messenger messages on Windows while you work.**

[![Windows build](https://github.com/arafatislam41/FirstChat-Desktop/actions/workflows/ci.yml/badge.svg)](https://github.com/arafatislam41/FirstChat-Desktop/actions/workflows/ci.yml)
![Windows](https://img.shields.io/badge/Windows-x64-0078d4)
![.NET](https://img.shields.io/badge/.NET-10-512bd4)
[![License](https://img.shields.io/badge/license-MIT-168272)](LICENSE)
[![Version](https://img.shields.io/badge/version-1.0.0--beta.1-orange)](https://github.com/arafatislam41/FirstChat-Desktop/releases/tag/v1.0.0-beta.1)
![Downloads](https://img.shields.io/github/downloads/arafatislam41/FirstChat-Desktop/total)

The working tree contains beta 2 recovery changes. The published downloads below are beta 1.

**[Download installer](https://github.com/arafatislam41/FirstChat-Desktop/releases/download/v1.0.0-beta.1/FirstChat-Desktop-Setup-v1.0.0-beta.1-x64.exe) · [Portable ZIP](https://github.com/arafatislam41/FirstChat-Desktop/releases/download/v1.0.0-beta.1/FirstChat-Desktop-v1.0.0-beta.1-x64.zip) · [SHA-256](https://github.com/arafatislam41/FirstChat-Desktop/releases/download/v1.0.0-beta.1/SHA256SUMS.txt)**

[বাংলা নির্দেশিকা](README.bn.md) · [Installation](docs/INSTALL.md) · [Known limitations](docs/RELEASE.md) · [Privacy](PRIVACY.md)

</div>

FirstChat Desktop counts individual messages in a conversation you select. Compare sender totals, explore activity by date and save a report on your PC. The app uses its own browser profile and works independently of the Chrome extension.

> [!IMPORTANT]
> **Beta for personal analysis.** Local tests passed for counting, tray operation and exports. The live scan covered part of one conversation. Search stalled on that layout. Check coverage before relying on totals or dates. The Windows binaries are unsigned.

![Dashboard with synthetic data](assets/dashboard.png)

## What you can do

| Task | How it works |
| --- | --- |
| Count in the background | Start a full recount and minimize to the tray. Pause, resume or save progress. Keep Windows awake. |
| Check repeated messages | Stable IDs help separate repeated previews from separate sends of the same photo, link or reel. Missing IDs can create uncertainty. |
| Explore activity | Review sent, received and unknown counts, message types and trends using available timestamps. |
| Work offline | Import readable JSON files or a ZIP for one conversation. Export PDF, Excel, HTML, CSV or JSON reports. |
| Find early messages | Experimental search and date tools stop when they cannot verify progress. |

## Before you sign in

Use only conversations you have permission to process. Sign in on the provider page yourself. Browser site data and local scan metadata remain on this Windows account. The scan database omits message bodies. Reports may reveal activity patterns. Read [how to clear local data](PRIVACY.md).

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
| Local beta 2 suite | 60 passed, 0 failed |
| Repeated interruption fixture | 1,000 messages, five jumps and calls, no duplicate count |
| Synthetic storage benchmark | Up to 1,100,000 records, no detected count or sender mismatch |
| Hidden WebView2 fixture | 70,980 of 70,980 records in 30 minutes |
| Windows 11 x64 packaging | Setup, reinstall, uninstall and portable launch passed |
| Live Messenger | Partial background count and pause/resume verified. Full accuracy remains unverified. |

These benchmarks exclude live network delays. All screenshots use synthetic records. [Test methods](docs/TESTING.md) · [Raw benchmark data](docs/performance.json) · [Roadmap](ROADMAP.md)

## Develop

On Windows x64 with .NET 10 SDK, WebView2 Runtime, Node.js and PowerShell 7, run the following in the repository root.

```powershell
npm ci
npm run build
dotnet build FirstChat.Desktop.sln -c Release
dotnet test FirstChat.Desktop.sln -c Release --no-build
dotnet run --project src/FirstChat.Desktop
```

[Architecture](docs/ARCHITECTURE.md) · [Test evidence](docs/TESTING.md) · [Troubleshooting](docs/TROUBLESHOOTING.md) · [Contribute](CONTRIBUTING.md) · [Security](SECURITY.md) · [Dependencies](THIRD-PARTY.md) · [MIT](LICENSE)

## Support

[Report a bug](https://github.com/arafatislam41/FirstChat-Desktop/issues/new/choose) using synthetic examples. Never upload private chats, screenshots, tokens, PINs or browser profiles.

Maintained by [Md. Arafat Islam](https://github.com/arafatislam41). Independent of Meta, Facebook and Messenger. [Original FirstChat extension](https://github.com/arafatislam41/FirstChat).
