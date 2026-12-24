# Windows x64 setup

Use the [official release assets](https://github.com/arafatislam41/FirstChat-Desktop/releases/tag/v1.0.0-beta.1). Select the Setup executable or the versioned Windows x64 ZIP. GitHub's automatic source archives require a build. Verify the installer or ZIP with Get-FileHash -Algorithm SHA256 and compare the result with SHA256SUMS.txt from a trusted copy. The beta is unsigned. Stop if the digest differs. Windows 11 x64 was tested. Use the [WebView2 Evergreen Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) if it is missing. The .NET runtime ships with the application.

Run the per-user Setup executable or extract the entire ZIP into a writable directory and launch FirstChat.Desktop.exe. Use one instance at a time. Both editions use the same local Windows account data. Close from the tray before replacing files. Sign in on the provider page only. The app cannot recover your PIN.

Uninstall through Windows Settings or remove the extracted folder after exit. Use Privacy & data to clear the profile and saved work before removal if desired. Keep any reports you want separately.
