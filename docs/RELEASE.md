# FirstChat Desktop 1.0.0-beta.5 · Windows x64

A count can look complete even when a message never finished loading. In a controlled WebView2 test, Beta 4 reached the top of a 100-message list with 99 saved. Beta 5 now holds the position when it detects that kind of unfinished row. It waits for the row and its neighbours to line up before continuing.

## Changes

- **Counting and recovery.** A hidden message slot contributes zero messages. The scanner retains an unresolved slot across stop, restart, and history backup. An unresolved gap blocks completion. A permanently ambiguous slot can leave a scan stalled.
- **Verify and resume.** When an unexpected record appears inside a saved count, open the same conversation and select **Verify and resume** in Task manager. The app scans the saved range again. A fresh arrival after the original cutoff stays outside that count. If a previous ID is missing or sender evidence differs, the saved total stays unchanged.
- **Photos and voice.** One message can contain several photos. When extra photos arrive later, the stored item count can grow without adding a second message. Repeated players and quoted previews stay out of the total. Calls stay separate.
- **Faster stable pages.** Settings → Processing → Check stable pages sooner enables an experimental timing option for Balanced and Performance. It starts checking after 140 ms following three clean overlapping observations. Eco is unchanged. Timing falls back after a delay or failed check. The option is off by default.
- **Dashboard.** View saved, sent, received, unknown-sender and pending counts together. Inspect recent throughput, last progress, media and recovery. The dashboard offers Resume or Update based on the selected chat. Incomplete work and file imports have distinct labels.
- **Local data.** Text logging remains off by default. Saved progress and backup now include unresolved order evidence and album sizes. Share aggregate reports only after checking their contents.

## Checks before release

The initial [Windows CI run](https://github.com/arafatislam41/FirstChat-Desktop/actions/runs/51772485160) passed 117 unit tests, interrupted-process recovery, delayed rows, a Beta 4 upgrade and portable launch. The expanded local suite passed 133 unit tests, including a 4,800-message recovery with two missed records and 65 later arrivals. Two local endurance tests matched 283,300 records in two hours and 1,033,940 in eight hours.

| Controlled WebView2 replay | Normal median | With early checks | Reduction |
| --- | ---: | ---: | ---: |
| 1,000 messages | 46.948 s | 35.901 s | 23.53% |
| 10,000 messages | 428.762 s | 312.952 s | 27.01% |

These are 30 paired development runs per size, with fixed synthetic scroll distances. Real Messenger timing varies. See the [test record](https://github.com/arafatislam41/FirstChat-Desktop/blob/v1.0.0-beta.5/docs/TESTING.md) for scope and limitations.

## Before upgrading

If you have a development build marked Beta 5, install this release manually even if the displayed version matches. Save your current scan. Under Privacy, create a backup and keep it private. Exit from the tray, then use the x64 installer or extract the portable archive into a new directory. The Windows binaries are unsigned. The SHA-256 file is for integrity checks. Older results retain their original verification level. For a fresh check of prior history, start a separate full count.

## Scope

The real-world check was a bounded stop and resume on one authorized conversation, with text logging disabled. Its totals reconciled against local storage. It did not establish the total size of the conversation. An entirely unexposed message can leave no detectable trace. Updates cover newer messages only. Use a full count to check older edits and deletions. Live search and date navigation remain experimental. Results depend on the history the site renders.

## বাংলা

কোনো বার্তা লোড না হলে এখন অ্যাপ অপেক্ষা করে এবং সন্দেহ থাকলে আংশিক ফল রাখে। সেভ করা মোট, যাচাই বাকি, সাম্প্রতিক গতি, ছবি, ভয়েস ও শেয়ার ড্যাশবোর্ডে দেখা যাবে। আগের কাজ চালিয়ে যেতে একই চ্যাটে **আবার চালান** চাপুন। যাচাই থেমে গেলে **কাজের তালিকা → যাচাই করে চালান** বেছে নিন। আগের রেকর্ড যাচাইয়ের সময় মোট স্থির থাকবে। পূর্ণ গণনার পর শুধু নতুন অংশের জন্য **নতুন বার্তা গুনুন** বেছে নিন।

দ্রুত পরীক্ষার বিকল্পটি সেটিংসে আছে এবং শুরুতে বন্ধ। আপগ্রেডের আগে ব্যাকআপ নিন ও ট্রে থেকে অ্যাপ বন্ধ করুন। এটি পরীক্ষামূলক, স্বাক্ষরবিহীন Windows সংস্করণ। Messenger কোনো বার্তা দেখায়নি বা কোনো চিহ্ন রাখেনি এমন ক্ষেত্রে বাদ পড়া বার্তা শনাক্ত করা সম্ভব নাও হতে পারে।
