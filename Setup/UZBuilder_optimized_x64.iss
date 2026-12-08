
#define public Dependency_NoExampleSetup
#include "CodeDependencies.iss"

#ifndef PreviewNumber
  #define PreviewNumber "142"
#endif

#ifndef PackageDir
  #define PackageDir "..\..\..\Releases\Ultimate Zone Builder Optimized x64 Preview " + PreviewNumber
#endif

#ifndef InstallerOutputDir
  #define InstallerOutputDir "..\..\..\Releases\Ultimate Zone Builder Optimized x64 Preview " + PreviewNumber + " Installer"
#endif

#ifndef SetupAssetsDir
  #define SetupAssetsDir "."
#endif

#define ProductName "Ultimate Zone Builder Optimized"
#define ProductVersion GetStringFileInfo(PackageDir + "\Builder.exe", PRODUCT_VERSION)
#define ProductFileVersion GetVersionNumbersString(PackageDir + "\Builder.exe")
#define ProductDisplayVersion ProductVersion + " Preview " + PreviewNumber
#define ProductAppUserModelId "UltimateZoneBuilder.Optimized"

[Setup]
AppId={{36c5ad8a-1415-43f1-9677-67f079eef10b}
AppName={#ProductName}
AppVerName={#ProductName} {#ProductDisplayVersion} (64-bit)
AppVersion={#ProductVersion}
VersionInfoVersion={#ProductFileVersion}
VersionInfoCompany=Ultimate Zone Builder Optimized contributors
VersionInfoDescription={#ProductName} installer
VersionInfoProductName={#ProductName}
VersionInfoProductVersion={#ProductVersion}
AppPublisher=Ultimate Zone Builder Optimized contributors
DefaultDirName={autopf}\Ultimate Zone Builder Optimized
DefaultGroupName=Ultimate Zone Builder Optimized
DisableProgramGroupPage=auto
AllowNoIcons=yes
LicenseFile={#PackageDir}\LICENSE.txt
OutputDir={#InstallerOutputDir}
OutputBaseFilename=Ultimate Zone Builder Installer
SetupIconFile={#PackageDir}\UZB.ico
UninstallDisplayIcon={app}\Builder.exe
Compression=lzma2/ultra64
SolidCompression=yes
SourceDir={#PackageDir}
SetupLogging=no
AppMutex=ultimatezonebuilder
SetupMutex=ultimatezonebuilderoptimizedsetup
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog
ShowLanguageDialog=no
LanguageDetectionMethod=none
MinVersion=6.1sp1
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
WizardStyle=modern
WizardImageFile={#SetupAssetsDir}\UZB-large.bmp
WizardSmallImageFile={#SetupAssetsDir}\UZB-small.bmp
WizardImageAlphaFormat=defined
WizardImageStretch=no
CloseApplications=yes
RestartApplications=no
ChangesAssociations=no
UsePreviousAppDir=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
#ifdef IntegrityArchive
Source: "{#IntegrityArchive}"; Flags: dontcopy noencryption nocompression solidbreak
Source: "Builder.exe"; DestDir: "{app}"; Flags: ignoreversion nocompression solidbreak
Source: "{tmp}\UZBFiles\*"; DestDir: "{app}"; ExternalSize: {#IntegrityArchiveSize}; Flags: external ignoreversion recursesubdirs
#else
Source: "*"; DestDir: "{app}"; Excludes: "*.pdb,UZBuilder.log,UZBCrash.txt,Updater.exe,Updater.ini,.gitignore,BuilderNative.exp,BuilderNative.lib,ScintillaNET.xml,ResourceIndexCache\*,Restore\*"; Flags: ignoreversion recursesubdirs
#endif

[Icons]
Name: "{group}\Ultimate Zone Builder Optimized"; Filename: "{app}\Builder.exe"; WorkingDir: "{app}"; IconFilename: "{app}\UZB.ico"; AppUserModelID: "{#ProductAppUserModelId}"
Name: "{group}\{cm:UninstallProgram,Ultimate Zone Builder Optimized}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\Ultimate Zone Builder Optimized"; Filename: "{app}\Builder.exe"; WorkingDir: "{app}"; IconFilename: "{app}\UZB.ico"; AppUserModelID: "{#ProductAppUserModelId}"; Tasks: desktopicon

[Run]
Filename: "{app}\Builder.exe"; WorkingDir: "{app}"; Description: "Launch {#ProductName}"; Flags: nowait postinstall skipifsilent; Check: not IsInAppUpdate
Filename: "{app}\Builder.exe"; WorkingDir: "{app}"; Flags: nowait runasoriginaluser; Check: RelaunchAfterUpdate

[Registry]
Root: HKCU; Subkey: "Software\Ultimate Zone Builder"; ValueType: string; ValueName: "Location"; ValueData: "{app}"; Flags: uninsdeletevalue

[InstallDelete]
Type: filesandordirs; Name: "{app}\BCC"
Type: filesandordirs; Name: "{app}\Hexen"
Type: filesandordirs; Name: "{app}\Nodebuilders"
Type: filesandordirs; Name: "{app}\Zandronum"
Type: filesandordirs; Name: "{app}\ZDaemon"
Type: filesandordirs; Name: "{app}\ZDoom"
Type: filesandordirs; Name: "{app}\ZT-BCC"
Type: files; Name: "{app}\Compilers\bcc.cfg"
Type: files; Name: "{app}\Compilers\bcc.exe"
Type: files; Name: "{app}\Compilers\std.acs"
Type: files; Name: "{app}\Compilers\zcommon.bcs"
Type: files; Name: "{app}\BuilderNative.exp"
Type: files; Name: "{app}\BuilderNative.lib"
Type: files; Name: "{app}\ScintillaNET.xml"

[UninstallDelete]
Type: files; Name: "{app}\UZBuilder.log"
Type: filesandordirs; Name: "{app}\ResourceIndexCache"

[Code]
function OpenUpdateProcess(Access: Cardinal; InheritHandle: Integer; ProcessId: Cardinal): THandle;
  external 'OpenProcess@kernel32.dll stdcall';
function WaitForUpdateProcess(Handle: THandle; Milliseconds: Cardinal): Cardinal;
  external 'WaitForSingleObject@kernel32.dll stdcall';
function CloseUpdateProcess(Handle: THandle): Integer;
  external 'CloseHandle@kernel32.dll stdcall';

function IsInAppUpdate(): Boolean;
begin
  Result := StrToIntDef(ExpandConstant('{param:UZBUPDATEPID|0}'), 0) > 0;
end;

function RelaunchAfterUpdate(): Boolean;
begin
  Result := IsInAppUpdate() and (ExpandConstant('{param:UZBRESTART|0}') = '1');
end;

function InitializeSetup(): Boolean;
var
  EditorId: Integer;
  EditorHandle: THandle;
begin
  Result := True;
  EditorId := StrToIntDef(ExpandConstant('{param:UZBUPDATEPID|0}'), 0);
  if EditorId <= 0 then Exit;

  EditorHandle := OpenUpdateProcess($00100000, 0, EditorId);
  if EditorHandle = 0 then Exit;
  try
    Result := WaitForUpdateProcess(EditorHandle, 15000) = 0;
  finally
    CloseUpdateProcess(EditorHandle);
  end;
  if not Result then
    SuppressibleMsgBox('UZB is still closing. Open the editor again to retry the update.', mbError, MB_OK, IDOK);
end;

procedure InitializeWizard();
begin
  Dependency_AddDotNet47;
end;

#ifdef IntegrityArchive
<event('PrepareToInstall')>
function PrepareIntegrityPayload(var NeedsRestart: Boolean): String;
begin
  Result := '';
  try
    if not FileExists(ExpandConstant('{tmp}\{#IntegrityArchiveName}')) then
      ExtractTemporaryFile('{#IntegrityArchiveName}');
    Extract7ZipArchive(ExpandConstant('{tmp}\{#IntegrityArchiveName}'), ExpandConstant('{tmp}\UZBFiles'), True, nil);
  except
    Result := GetExceptionMessage;
  end;
end;
#endif

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if (CurUninstallStep = usUninstall) and (not UninstallSilent) then
  begin
    if MsgBox(
      'Also delete Ultimate Zone Builder settings, logs, crash reports, and map restore data for this Windows account?'#13#10#13#10 +
      'Choose No to keep them for a future installation.',
      mbConfirmation, MB_YESNO) = IDYES then
    begin
      DelTree(ExpandConstant('{localappdata}\Ultimate Zone Builder\Restore'), True, True, True);
      DeleteFile(ExpandConstant('{localappdata}\Ultimate Zone Builder\UZBuilder.cfg'));
      DeleteFile(ExpandConstant('{localappdata}\Ultimate Zone Builder\UZBuilder.log'));
      DeleteFile(ExpandConstant('{localappdata}\Ultimate Zone Builder\UZBCrash.txt'));
    end;
  end;
end;
