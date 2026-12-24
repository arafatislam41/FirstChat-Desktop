param([string]$Compiler="$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe")
$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot)
if(!(Test-Path $Compiler)){$Compiler="${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"}
if(!(Test-Path $Compiler)){throw 'Install Inno Setup 6 or use -Compiler.'}
$publish=Join-Path $PWD 'artifacts\publish'
if(Test-Path -LiteralPath $publish){
 if((Get-Item -LiteralPath $publish).LinkType){throw 'Unexpected link at publish path'}
 $oldName='publish-'+[guid]::NewGuid().ToString('N')
 Rename-Item -LiteralPath $publish -NewName $oldName
}
dotnet publish src/FirstChat.Desktop -r win-x64 --self-contained true -c Release -p:RestoreLockedMode=true -p:DebugType=None -p:DebugSymbols=false -o $publish
if($LASTEXITCODE){throw 'Publish failed'}
Copy-Item -LiteralPath LICENSE,PRIVACY.md,THIRD-PARTY.md,README.bn.md -Destination $publish
Copy-Item -LiteralPath browser/LICENSE -Destination "$publish\Extension-LICENSE.txt"
$wv="$HOME\.nuget\packages\microsoft.web.webview2\1.0.3240.44"
Copy-Item -LiteralPath "$wv\LICENSE.txt" -Destination "$publish\WebView2-LICENSE.txt"
Copy-Item -LiteralPath "$wv\NOTICE.txt" -Destination "$publish\WebView2-NOTICE.txt"
$bad=Get-ChildItem $publish -Force -Recurse | Where-Object {$_.Name -match '(^Profile$|\.db(?:-wal|-shm)?$|\.sqlite3?(?:-wal|-shm)?$|\.log$|\.pfx$|\.pdb$|\.jsonl$|^Cookies$|^Login Data$|^History$|^WebView2$|^\.env|\.bak$)'}
if($bad){throw 'Unexpected data file in publish output'}
$zip=Join-Path $PWD 'artifacts\FirstChat-Desktop-v1.0.0-beta.4-x64.zip'
if(Test-Path -LiteralPath $zip){Rename-Item -LiteralPath $zip -NewName ("previous-"+[guid]::NewGuid().ToString('N')+'.zip')}
[IO.Compression.ZipFile]::CreateFromDirectory($publish,$zip,[IO.Compression.CompressionLevel]::Fastest,$false)
& $Compiler /Qp installer/FirstChat.iss
if($LASTEXITCODE){throw 'Installer failed'}
$setup=Join-Path $PWD 'artifacts\FirstChat-Desktop-Setup-v1.0.0-beta.4-x64.exe'
Get-FileHash -Algorithm SHA256 -LiteralPath $setup,$zip | ForEach-Object { $_.Hash.ToLowerInvariant()+'  '+(Split-Path $_.Path -Leaf) } | Set-Content artifacts/SHA256SUMS.txt -Encoding ascii
Get-Content artifacts/SHA256SUMS.txt
