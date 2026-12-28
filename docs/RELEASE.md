# FirstChat Desktop 1.0.0 · Windows x64

Count the messages Messenger makes available in a conversation you select. Compare sent and received totals, check voice notes and shared media, and save a report on your PC. The interface is available in English and বাংলা.

## Download

- **[Windows installer](https://github.com/arafatislam41/FirstChat-Desktop/releases/download/v1.0.0/FirstChat-Desktop-Setup-v1.0.0-x64.exe)** for a per-user installation or upgrade.
- **[Portable ZIP](https://github.com/arafatislam41/FirstChat-Desktop/releases/download/v1.0.0/FirstChat-Desktop-v1.0.0-x64.zip)** to extract into a new folder. Start `FirstChat.Desktop.exe`.
- **[SHA-256 checksums](https://github.com/arafatislam41/FirstChat-Desktop/releases/download/v1.0.0/SHA256SUMS.txt)** for both downloads.

The Windows binaries are **unsigned**. Windows may show a publisher warning. Compare the download with the corresponding checksum before running it. The .NET runtime is included. Microsoft Edge WebView2 Evergreen Runtime is required.

## What changed since Beta 4

- **Counting and media.** Message IDs and their order are checked across overlapping views. An album counts as one message, with a separate photo item count. Voice notes, links and reels have their own totals. Call events are separate. Quoted previews do not supply the sender of a reply.
- **Delayed history.** Recognized connection, sync and call notices pause progress. When history is slow the app waits in place and takes smaller steps. It rechecks the oldest visible messages before marking a scan complete. Login or history restoration stays inside Messenger.
- **Verify and resume.** Pending rows and their neighbours survive interruptions, even before the first batch. A review checks the saved range before changing totals. If a previous ID, order or sender cannot be verified, keep the partial result. Later arrivals stay outside the original cutoff until an Update.
- **Dashboard and reports.** See the selected conversation's progress, recent counting rate, sender split, media and pending checks. Export JSON, CSV, Excel, HTML or PDF. Pending checks are never added to the message total.
- **Local privacy.** Text logging is off by default. History and backups can include message ID hashes, timing and order metadata. Keep backups and reports private. Beta updates are optional for new installations.

## Upgrade and first use

1. Save active work with **Stop & save**. If available, use **Privacy & data → Save backup**. Exit FirstChat from the system tray.
2. Run Setup or extract the portable ZIP into a new folder. Both editions share the same local Windows account data. Use one copy at a time.
3. Verify **1.0.0** in **About**. Sign in and restore history only on the Messenger page if prompted. Select the original chat, then choose **Resume** or **Verify and resume**. Verification can revisit older pages. Opening a conversation can mark messages as read.
4. Check coverage before relying on a total. Never add two partial results together. Update checks newer messages only. A separate full count is needed to reassess historical edits or deletions.

## Verification and limits

The local suite passed 291 .NET tests and six abrupt-exit recovery probes. A synthetic WebView2 page showed 16 rows at a time. The app recovered one missing ID from a 47-record save and verified all 48, with no duplicates. A separate 90-second delayed-row replay verified 100 of 100 expected IDs.

These are controlled tests. A previous bounded live check did not establish a full conversation total. Messenger may never render part of an encrypted history, and a message that leaves no visible trace cannot be detected. **Completed** applies to accessible history only. Search and date navigation remain experimental. FirstChat is independent of Meta and Messenger.

[Installation and upgrade](https://github.com/arafatislam41/FirstChat-Desktop/blob/v1.0.0/docs/INSTALL.md) · [Test evidence](https://github.com/arafatislam41/FirstChat-Desktop/blob/v1.0.0/docs/TESTING.md) · [Privacy](https://github.com/arafatislam41/FirstChat-Desktop/blob/v1.0.0/PRIVACY.md)

## বাংলা নির্দেশিকা

Windows x64-এ ইনস্টল বা আপগ্রেড করতে উপরের **Windows installer** নিন। পোর্টেবল সংস্করণের জন্য ZIP পুরোটা নতুন ফোল্ডারে খুলুন। ফাইলগুলো ডিজিটালি স্বাক্ষরবিহীন। ডাউনলোডের পর SHA-256 মিলিয়ে নিন।

আপগ্রেডের আগে চলমান কাজ সেভ করুন। ব্যাকআপের সুবিধা থাকলে ব্যাকআপ নিয়ে ট্রে থেকে অ্যাপ বন্ধ করুন। আগের সেভ চালাতে একই চ্যাট বেছে **আবার চালান** অথবা **যাচাই করে চালান** চাপুন। যাচাইয়ের সময় চ্যাটের আগের অংশ আবার স্ক্রল হতে পারে। PIN বা লগইনের তথ্য শুধু Messenger-এ নিজে দিন।

ভয়েস মেসেজ, শেয়ার, ছবি ও কল আলাদাভাবে দেখা যায়। একসঙ্গে পাঠানো কয়েকটি ছবির অ্যালবাম একটি মেসেজ হিসেবে গণনা হয়। সন্দেহ থাকলে অ্যাপ আংশিক ফল রাখে। যাচাই বাকি সংখ্যাটি মোটের সঙ্গে যোগ করবেন না। Messenger যে বার্তা কখনও দেখায়নি, তার কোনো চিহ্ন না থাকলে অ্যাপ সেটি শনাক্ত করতে পারবে না।

[সম্পূর্ণ বাংলা নির্দেশিকা](https://github.com/arafatislam41/FirstChat-Desktop/blob/v1.0.0/README.bn.md)
