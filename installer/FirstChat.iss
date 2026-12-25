[Setup]
AppId={{86B11339-771B-43D7-AB30-DDA6E361F0E7}
AppName=FirstChat Desktop
AppVersion=1.0.0-beta.5
AppPublisher=Md. Arafat Islam
AppPublisherURL=https://github.com/arafatislam41
VersionInfoVersion=1.0.0.5
VersionInfoProductVersion=1.0.0.5
VersionInfoCompany=Md. Arafat Islam
DefaultDirName={localappdata}\Programs\FirstChat Desktop
DefaultGroupName=FirstChat Desktop
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
DisableProgramGroupPage=yes
OutputDir=..\artifacts
OutputBaseFilename=FirstChat-Desktop-Setup-v1.0.0-beta.5-x64
SetupIconFile=..\assets\FirstChat.ico
UninstallDisplayIcon={app}\FirstChat.Desktop.exe
Compression=lzma2/fast
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
LicenseFile=..\LICENSE

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked
[Files]
Source: "..\artifacts\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{group}\FirstChat Desktop"; Filename: "{app}\FirstChat.Desktop.exe"
Name: "{autodesktop}\FirstChat Desktop"; Filename: "{app}\FirstChat.Desktop.exe"; Tasks: desktopicon
[Run]
Filename: "{app}\FirstChat.Desktop.exe"; Description: "Open FirstChat Desktop"; Flags: nowait postinstall skipifsilent
[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "FirstChatDesktop"; Flags: dontcreatekey uninsdeletevalue
[Code]
function HasRuntime(Root: Integer): Boolean;
var V: String;
begin
  Result := RegQueryStringValue(Root, 'Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}', 'pv', V) and (V <> '') and (V <> '0.0.0.0');
end;
function InitializeSetup(): Boolean;
var Code: Integer;
begin
  Result := HasRuntime(HKLM32) or HasRuntime(HKCU32) or HasRuntime(HKCU64);
  if not Result and not WizardSilent then
    if MsgBox('Microsoft Edge WebView2 Runtime is required. Open the Microsoft download page, install Evergreen Runtime, then restart Setup?', mbConfirmation, MB_YESNO) = IDYES then
      ShellExec('open','https://developer.microsoft.com/microsoft-edge/webview2/','','',SW_SHOWNORMAL,ewNoWait,Code);
end;
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var Folder: String;
begin
 if (CurUninstallStep=usPostUninstall) and not UninstallSilent then begin
   Folder := ExpandConstant('{localappdata}\FirstChat Desktop');
   if DirExists(Folder) and (MsgBox('Also remove the local FirstChat Desktop profile, saved sessions, settings and scans for this Windows user?',mbConfirmation,MB_YESNO or MB_DEFBUTTON2)=IDYES) then
     if not DelTree(Folder,True,True,True) then MsgBox('Some data is still in use. Close FirstChat and remove the remaining application folder manually.',mbInformation,MB_OK);
 end;
end;
