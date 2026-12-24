# Windows x64 setup

Use the [official release assets](https://github.com/arafatislam41/FirstChat-Desktop/releases/tag/v1.0.0-beta.4). Select the Setup executable or the versioned Windows x64 ZIP. GitHub's automatic source archives require a build. Verify the installer or ZIP with Get-FileHash -Algorithm SHA256 and compare the result with SHA256SUMS.txt from a trusted copy. The beta is unsigned. Stop if the digest differs. Windows 11 x64 was tested. Use the [WebView2 Evergreen Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) if it is missing. The .NET runtime ships with the application.

Run the per-user Setup executable or extract the entire ZIP into a writable directory and launch FirstChat.Desktop.exe. Use one instance at a time. Both editions use the same local Windows account data. Close from the tray before replacing files. Sign in on the provider page only. The app cannot recover your PIN.

Uninstall through Windows Settings or remove the extracted folder after exit. Use Privacy & data to clear the profile and saved work before removal if desired. Keep any reports you want separately.

## Upgrade from Beta 1

1. For Beta 1, 2 or 3, use **Stop & save** on the active task and **Exit** in the tray. Keep the existing local profile and history.
2. Download the Beta 4 Setup or extract the entire portable ZIP into a new folder. Verify the matching file in PowerShell from the download directory.

```powershell
Get-FileHash -Algorithm SHA256 .\FirstChat-Desktop-Setup-v1.0.0-beta.4-x64.exe
Get-FileHash -Algorithm SHA256 .\FirstChat-Desktop-v1.0.0-beta.4-x64.zip
```

3. Run Setup or start the extracted executable. Check the version in **About** before resuming. Both editions share the Windows user's data. Avoid running two copies together.
4. In **History**, choose the saved count for the correct conversation. **Resume** checks the saved message IDs. If they cannot be confirmed, keep the partial result and start a separate full count. Never add partial totals together.

The portable build passed synthetic smoke tests. For Beta 4 and later, use Privacy → Save backup before an upgrade. Only restore your own backup from this Windows user. Restoring skips existing sessions. Save important reports separately before upgrading.
