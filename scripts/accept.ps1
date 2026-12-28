param([string]$PreviousSetup)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot)
$root=Join-Path (Resolve-Path artifacts) ('qa-'+[guid]::NewGuid().ToString('N'))
$target=Join-Path $root 'installed'
$portable=Join-Path $root 'portable'
$setup=(Resolve-Path artifacts/FirstChat-Desktop-Setup-v1.0.1-beta.1-x64.exe).Path
$key='HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{86B11339-771B-43D7-AB30-DDA6E361F0E7}_is1'
if(Test-Path -LiteralPath $key){throw 'A user installation already exists. Use a clean test account.'}
if((Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -ErrorAction SilentlyContinue).FirstChatDesktop){throw 'Existing startup setting. Use a clean account.'}
New-Item -ItemType Directory -Path $root | Out-Null
$root | Set-Content artifacts/qa-location.txt
function Invoke-LocalTest([string]$File,[string]$Arguments){
 $process=Start-Process -FilePath $File -ArgumentList $Arguments -WindowStyle Hidden -PassThru
 if(!$process.WaitForExit(200000)){throw "Timeout $File"}
 if($process.ExitCode -ne 0){throw "Exit $($process.ExitCode) from $File"}
}
$flags='/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /NOCLOSEAPPLICATIONS /NOICONS /TASKS="" /DIR="'+$target+'"'
if($PreviousSetup){
 $prior=(Resolve-Path -LiteralPath $PreviousSetup).Path
 if((Get-FileHash -LiteralPath $prior).Hash -ne '57d6e2a752a3334ad4b838e04d23d2b8432f8917fe12aaec305c717ce51ca102'){throw 'Beta 4 checksum mismatch'}
 Invoke-LocalTest $prior $flags
 Invoke-LocalTest "$target\FirstChat.Desktop.exe" ('--self-test "'+$root+'\prior-test"')
 $previous=@(Get-ChildItem "$root\prior-test\isolated-*\FirstChat.db")
 if($previous.Count -ne 1){throw 'Missing Beta 4 synthetic history'}
 New-Item -ItemType Directory "$root\installed-test" | Out-Null
 Copy-Item -LiteralPath $previous[0].FullName -Destination "$root\installed-test\previous.fixture"
 'PASS installed Beta 4 and created synthetic history'
}
Invoke-LocalTest $setup $flags
if(!(Test-Path "$target\FirstChat.Desktop.exe")){throw 'Install failed'}
if((Get-Item "$target\FirstChat.Desktop.dll").VersionInfo.ProductVersion -notmatch '^1\.0\.1-beta\.1(?:\+|$)'){throw 'Unexpected installed build'}
'Installed isolated copy'
Invoke-LocalTest $setup $flags
'Installed over same version'
Invoke-LocalTest "$target\FirstChat.Desktop.exe" ('--self-test "' + $root + '\installed-test"')
Get-Content "$root\installed-test\acceptance.txt"
if($PreviousSetup -and !(Select-String -Path "$root\installed-test\acceptance.txt" -SimpleMatch 'PASS Beta 4 history')){throw 'Upgrade verification missing'}
if(!(Test-Path "$root\installed-test\test.pdf")){throw 'Missing report'}
if((Resolve-Path $target).Path -ne $target -or (Get-Item -LiteralPath $target).LinkType){throw 'Unexpected path'}
Invoke-LocalTest "$target\unins000.exe" '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART'
Start-Sleep -Seconds 2
if((Test-Path "$target\FirstChat.Desktop.exe") -or (Test-Path -LiteralPath $key)){throw 'Uninstall incomplete'}
'Uninstalled isolated copy'
[IO.Compression.ZipFile]::ExtractToDirectory((Resolve-Path artifacts/FirstChat-Desktop-v1.0.1-beta.1-x64.zip).Path,$portable)
Invoke-LocalTest "$portable\FirstChat.Desktop.exe" ('--self-test "' + $root + '\portable-test"')
Get-Content "$root\portable-test\acceptance.txt"
'PASS setup, reinstall, removal and portable'
