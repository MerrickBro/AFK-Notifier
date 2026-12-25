; --== AFK-NOTIFIER INSTALLER (INNO SETUP) ==--
; Build: ISCC /DAppVersion=1.0.0 /DArch=x64 installer.iss  (expects the published app in pkg)

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef Arch
  #define Arch "x64"
#endif

[Setup]
AppId={{B7C41E52-9D06-4A3B-A1F8-63E2D05C7A94}
AppName=AFK Notifier
AppVersion={#AppVersion}
AppVerName=AFK Notifier {#AppVersion}
AppPublisher=MerrickBro
AppPublisherURL=https://github.com/MerrickBro/AFK-Notifier
AppUpdatesURL=https://github.com/MerrickBro/AFK-Notifier/releases
DefaultDirName={localappdata}\Programs\AFK Notifier
DisableProgramGroupPage=yes
DisableDirPage=yes
PrivilegesRequired=lowest
MinVersion=10.0.19041
#if Arch == "arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
OutputBaseFilename=AFK-Notifier Installer ARM64
#else
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputBaseFilename=AFK-Notifier Installer
#endif
OutputDir=.
SetupIconFile=src\AFKNotifier\Assets\icon.ico
UninstallDisplayIcon={app}\AFKNotifier.exe
UninstallDisplayName=AFK Notifier
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=no
#if Ver >= EncodeVer(6, 7, 0)
RedirectionGuard=no
#endif

[Tasks]
Name: "desktopicon"; Description: "Add a desktop shortcut"; Flags: unchecked

[InstallDelete]
Type: filesandordirs; Name: "{app}\*"

[Files]
Source: "pkg\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\AFK Notifier"; Filename: "{app}\AFKNotifier.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\AFK Notifier"; Filename: "{app}\AFKNotifier.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\AFKNotifier.exe"; Description: "Open AFK Notifier"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: filesandordirs; Name: "{app}"

[Code]
// -= Close the app so files can be replaced =-
procedure StopOurs();
var
  Code: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM AFKNotifier.exe /IM AFKNotifier.RecognizerWorker.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Sleep(500);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopOurs();
  Result := '';
end;

// -= Settings and the speech model stay unless asked =-
procedure CurUninstallStepChanged(Step: TUninstallStep);
var
  Data: String;
begin
  if Step = usUninstall then
    StopOurs();
  Data := ExpandConstant('{localappdata}\AFK Notifier');
  if (Step = usPostUninstall) and DirExists(Data) then
    if SuppressibleMsgBox('Remove your AFK Notifier settings and the downloaded speech model too?', mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES then
      DelTree(Data, True, True, True);
end;
