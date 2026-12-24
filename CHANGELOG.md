# 1.0.0-beta.2 · Local build

- Count recognized voice notes once per stable message ID. Separate recognized calls from messages and wait through detected call dialogs.
- Freeze the newest visible message at the first usable bottom frame. Use Update new messages after completion for subsequent arrivals.
- Verify ordered overlap at the oldest counted edge. On a gap, pause additions, retry locally, then seek the saved edge automatically. Unresolved gaps leave a partial result.
- Reject stale checkpoint saves. Show the oldest available message date alongside saved progress.
- Full scans now require stable IDs. Layouts that previously produced uncertain totals can stall earlier.

# 1.0.0-beta.1

First Windows desktop beta. Includes a dedicated WebView2 session, sequential DOM counter, encrypted checkpoint payloads, optional local export analysis, history, queue, tray actions, multilingual search, analytics and local reports. Only accessible coverage is measured. The desktop app does not require the Chrome extension.
