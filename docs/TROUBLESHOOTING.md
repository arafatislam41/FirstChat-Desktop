# Troubleshooting

- **Browser unavailable**. Check the Evergreen Runtime and access to the local application data folder. Close other FirstChat processes. Complete any provider checks in the browser yourself.
- **STALLED or interrupted**. Reconnect, check secure storage and reopen the exact selected thread. Retry or resume from history. A missing boundary or ambiguous layout can require a fresh recount. Keep partial sessions separate.
- **No search progress**. Bring the browser forward and check whether in-conversation search actually loaded. Retry the same keyword. Avoid treating a timeout as an empty result.
- **Unexpected counts**. Compare a small known interval against individual messages. Several pictures can be one send. A link preview is part of its parent. Unavailable timestamps, sender labels or identifiers limit comparisons.
- **No notification**. Check app preferences, Windows notifications, Do Not Disturb and hidden tray icons. Inspect the task state after restoring.
- **Import rejected**. Select readable JSON from a single conversation. Never submit exports or credentials with a bug report.

## Interrupted full count (beta 2)

RECOVERING can mean that the app is waiting for a recognized call dialog to close or re-reading earlier windows to locate the saved IDs. The total stays fixed while seeking. A long resume may require scrolling from the newest messages again. If the exact edge is missing, the app will stop after bounded attempts. Let the original transcript finish loading and use History → Resume for that exact session. A separate recount is necessary if the saved IDs remain unavailable. Do not combine two partial totals. Checkpoints use the existing local retention setting (30 days by default).
