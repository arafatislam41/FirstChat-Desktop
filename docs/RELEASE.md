# FirstChat Desktop 1.0.1-beta.1 · Windows x64 (Prerelease)

This prerelease targets beta-channel users and testers validating the Review 06–08 recovery, multi-window Update, and DOM-guard hardening fixes ahead of stable `1.0.1`. Stable `v1.0.0` remains the primary release for general use.

## Download

- **[Windows installer](https://github.com/arafatislam41/FirstChat-Desktop/releases/download/v1.0.1-beta.1/FirstChat-Desktop-Setup-v1.0.1-beta.1-x64.exe)** for a per-user installation or upgrade.
- **[Portable ZIP](https://github.com/arafatislam41/FirstChat-Desktop/releases/download/v1.0.1-beta.1/FirstChat-Desktop-v1.0.1-beta.1-x64.zip)** to extract into a new folder. Start `FirstChat.Desktop.exe`.
- **[SHA-256 checksums](https://github.com/arafatislam41/FirstChat-Desktop/releases/download/v1.0.1-beta.1/SHA256SUMS.txt)** for both downloads.

The Windows binaries are **unsigned**. Windows may show a publisher warning. Compare the download with the corresponding checksum before running it. The .NET runtime is included. Microsoft Edge WebView2 Evergreen Runtime is required.

## What changed since 1.0.0

- **Frozen cutoff & arrival separation.** Anonymous loading markers next to a hydrating arrival no longer poison startup or resume. If the cutoff disappears without a slot, uncertain tuples stay unplaced until the cutoff returns; clearing an unplaced post-cutoff tuple requires current multi-read confirmation and a passing guard.
- **Saved-range & narrow-viewport recovery.** Unplaced right-edge tuples survive interruption and backup without locking unverified arrivals into `Review`. Narrow 3-row prepend handoffs after a verified saved-range probe now complete cleanly when rows return in order and still stall if rows are missing or swapped.
- **Clipped candidates & media stability.** Removing a clipped candidate before final confirmation (including across pause) now stops safely instead of committing stale witnesses. A promoted voice note or larger album that briefly downgrades to a preview waits for consecutive matching reads instead of aborting early.
- **Multi-window Update & layout guards.** Every incremental Update window is guarded before moving, empty narrow updates preserve tip anchors, and CSS-only visibility changes (`display:none`, `visibility:hidden`, `opacity:0`) trigger a fresh read before commit.
- **Recovery modals, dormant spinners & performance.** Below-the-fold restore notices and call buttons inside rounded `overflow:hidden` scrollable dialogs are now detected, dormant progress indicators (`visibility:hidden`, `opacity:0`, `height:0;overflow:hidden`) no longer stall reads, and a per-tick style/layout cache keeps deep-tree lookups bounded.
- **Legacy v1.0.0 saves & updater.** Narrow viewports encountering legacy v1.0.0 post-cutoff obligations preserve the original count and evidence and guide users to keep the partial result and recount separately. Prerelease update checks now properly recognize subsequent `1.0.1-beta.x` (beta channel) and stable `1.0.1`+ releases.

## Upgrade and first use

1. Save active work with **Stop & save**. Use **Privacy & data → Save backup**, then exit FirstChat from the system tray.
2. Run Setup or extract the portable ZIP into a new folder. Both editions share the same local Windows account data. Use one copy at a time.
3. Verify **v1.0.1-beta.1** in **About**. Sign in and restore history only on the Messenger page if prompted.
4. Check coverage before relying on a total. Never add two partial results together.

## Verification and limits

The versioned `1.0.1-beta.1` Windows build passed:
- **381 / 381** .NET unit and recovery tests (including all Review 06, Review 07, and Review 08 regression suites) with 0 warnings and 0 errors.
- **7 / 7** abrupt-exit SQLite WAL recovery probes.
- **1,500** deterministic generated scenarios (`1,300` completed including `400` resumed, `600` initial safe stops, `200` expected conflict stops).
- **Isolated WebView2 acceptance & `ReviewFixtures`**, including clipped scrollable modals, dormant progress indicators, 48-row scrolling resume across 11 views, and deep-tree style reads (`observe=641`, `guard=645`).
- **Delayed WebView2 replay regression** (`FirstChat.Replay -- --regression`), matching `100/100` expected IDs across all delayed-row configurations (`1.35 s`, `2 s` normal/fast, `5 s`) and jump/late-insertion checks.

These are controlled offline and synthetic WebView2 tests. No live Messenger conversation, profile, or personal database was used for this prerelease verification. **Completed** applies to accessible history only. FirstChat is independent of Meta and Messenger.

[Installation and upgrade](https://github.com/arafatislam41/FirstChat-Desktop/blob/v1.0.1-beta.1/docs/INSTALL.md) · [Test evidence](https://github.com/arafatislam41/FirstChat-Desktop/blob/v1.0.1-beta.1/docs/TESTING.md) · [Privacy](https://github.com/arafatislam41/FirstChat-Desktop/blob/v1.0.1-beta.1/PRIVACY.md)

## বাংলা নির্দেশিকা

এটি **v1.0.1-beta.1 প্রি-রিলিজ** (বেটা চ্যানেল ও পরীক্ষামূলক ব্যবহারের জন্য)। সাধারণ ব্যবহারের জন্য স্থিতিশীল **v1.0.0** চালু আছে। Windows x64-এ ইনস্টল বা আপগ্রেড করতে উপরের **Windows installer** নিন অথবা পোর্টেবল ZIP নতুন ফোল্ডারে আনজিপ করুন। ফাইলগুলো ডিজিটালি স্বাক্ষরবিহীন; ডাউনলোডের পর `SHA256SUMS.txt` মিলিয়ে নিন।

আপগ্রেডের আগে চলমান কাজ **Stop & save** দিয়ে সেভ করুন, ব্যাকআপ নিন এবং সিস্টেম ট্রে থেকে অ্যাপ বন্ধ করুন। আগের v1.0.0 সেভে কাটঅফের পরের অসামঞ্জস্যপূর্ণ তথ্য থাকলে অ্যাপ আগের মোট ও প্রমাণ অক্ষুণ্ণ রেখে আলাদা গণনার পরামর্শ দেবে। সব যাচাই অফলাইন ও সিন্থেটিক WebView2 পরিবেশে করা হয়েছে; লাইভ মেসেঞ্জার চ্যাটে এখনো আলাদা পরীক্ষা করা হয়নি।

[সম্পূর্ণ বাংলা নির্দেশিকা](https://github.com/arafatislam41/FirstChat-Desktop/blob/v1.0.1-beta.1/README.bn.md)
