#ifndef AppVersion
  #define AppVersion "0.12.0"
#endif
#define AppExe "idmLite.exe"
#define PublishDir "publish\folder\win-x64"

[Setup]
AppId={{1754A44C-8B94-4748-979B-32B4C4F44144}
AppName=idmLite
AppVersion={#AppVersion}
AppPublisher=idmLite contributors
AppMutex=Local\idmLite-v1
DefaultDirName={localappdata}\idmLite
DefaultGroupName=idmLite
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
UninstallDisplayIcon={app}\{#AppExe}
OutputDir=artifacts\windows
OutputBaseFilename=idmLite-{#AppVersion}-win-x64-setup
SetupIconFile=src\IdmLite.App\Assets\idm.ico
VersionInfoVersion={#AppVersion}.0
VersionInfoProductVersion={#AppVersion}.0
VersionInfoProductTextVersion={#AppVersion}
VersionInfoCompany=idmLite contributors
VersionInfoDescription=idmLite Download Manager Setup
VersionInfoProductName=idmLite
AppCopyright=Copyright (c) 2026 idmLite contributors
#ifdef SignedBuild
SignedUninstaller=yes
SignedUninstallerDir=publish\sign-input
#endif
WizardStyle=modern
Compression=lzma2/fast
SolidCompression=yes
CloseApplications=no
RestartApplications=no

[Languages]
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
tr.StartWithWindows=Windows oturumu açıldığında idmLite'ı başlat
en.StartWithWindows=Start idmLite when I sign in to Windows
tr.RemovePreferences=Kullanıcı ayarları da silinsin mi?%n%nİndirilen dosyalar, geçmiş, geçici indirme parçaları ve günlükler korunur.
en.RemovePreferences=Also remove your preferences?%n%nDownloads, history, partial downloads and logs will be kept.
tr.RemoveFailed=Bazı ayarlar silinemedi. Dosyalar kullanımda olabilir.
en.RemoveFailed=Some preferences could not be deleted. Files may be in use.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked
Name: "startup"; Description: "{cm:StartWithWindows}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Excludes: "config.json,state.db*,*.pdb,*.part"; Flags: ignoreversion recursesubdirs
Source: "LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "licenses\*"; DestDir: "{app}\licenses"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{userprograms}\idmLite"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"
Name: "{userdesktop}\idmLite"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"; Tasks: desktopicon
Name: "{userstartup}\idmLite"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"; Tasks: startup

[UninstallRun]
Filename: "{app}\{#AppExe}"; Parameters: "--uninstall-browser-host"; Flags: runhidden waituntilterminated skipifdoesntexist

[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Config: String;
  Failed: Boolean;
begin
  if (CurUninstallStep <> usPostUninstall) or UninstallSilent then Exit;
  Config := ExpandConstant('{userappdata}\idmLite\config.json');
  if not (FileExists(Config) or FileExists(Config + '.tmp')) then Exit;
  if MsgBox(CustomMessage('RemovePreferences'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) <> IDYES then Exit;
  Failed := False;
  if FileExists(Config) then Failed := not DeleteFile(Config);
  if FileExists(Config + '.tmp') then
    if not DeleteFile(Config + '.tmp') then Failed := True;
  if Failed then MsgBox(CustomMessage('RemoveFailed'), mbError, MB_OK);
end;
