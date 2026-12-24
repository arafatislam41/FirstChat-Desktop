# 1.0.0-beta.1 · Windows x64

[Download the unsigned Windows beta](https://github.com/arafatislam41/FirstChat-Desktop/releases/tag/v1.0.0-beta.1). The update client depends on a future matching GitHub release with a digest. SHA-256 checks file integrity, not publisher identity.

Includes embedded Messenger, message counting, checkpoint history, optional JSON import, search and date tools, queue controls, tray operation and five local report formats. Read [installation](INSTALL.md) and [test evidence](TESTING.md).

## Known limitations

- Only rendered history is accessible. Deleted, inaccessible, encrypted or unsynced history may be absent. A partial task can contain valid records without covering every message.
- Search stalled on the tested live layout. Do not rely on the first-message or date finder until results can be verified. A successful fixture does not establish live compatibility.
- Layout, account, region and language changes affect labels, timestamps and sender attribution. Ambiguous repeated messages without stable IDs require review. Charts use available timestamp metadata.
- The app must stay running and Windows awake. Notifications depend on Windows settings. The queue and resume workflow need user oversight after interruption.
- Portable mode uses the normal per-user data directory. No password-protected archive extraction, account recovery or PIN automation. Some technical status labels remain English.
- Production qualification requires a longer supervised live comparison, interruption tests and signed distribution.

## Packaging

Run the README build first, then ./scripts/package.ps1 with Inno Setup 6 installed. Run ./scripts/accept.ps1 only under an isolated Windows test account without an existing installation. It performs a real install, same-version reinstall, uninstall and portable smoke test. Share only the versioned installer, ZIP and SHA256SUMS.txt with authorization. Never upload the artifacts directory wholesale.
