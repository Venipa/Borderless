; Borderless — Inno Setup installer (NativeAOT single exe; no .NET runtime needed)
; Build: ISCC.exe /DMyAppVersion=1.0.0.0 /DMyAppSourceDir=..\publish installer\Borderless.iss

#ifndef MyAppVersion
  #define MyAppVersion "0.0.0.0"
#endif

#ifndef MyAppSourceDir
  #define MyAppSourceDir "..\publish"
#endif

#define MyAppName "Borderless"
#define MyAppPublisher "Venipa"
#define MyAppExeName "Borderless.exe"
#define MyAppIcon "..\Borderless.App\Resources\app.ico"
#define MyAppURL "https://github.com/Venipa/Borderless"

[Setup]
AppId={{8F3C2A91-6B4E-4D7A-9C1F-2E5B8A0D4F73}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}/releases
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
OutputDir=..
OutputBaseFilename=Borderless-{#MyAppVersion}-win-x64-setup
SetupIconFile={#MyAppIcon}
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
CloseApplications=yes
RestartApplications=no
UsedUserAreasWarning=no
VersionInfoVersion={#MyAppVersion}
VersionInfoProductVersion={#MyAppVersion}
VersionInfoCompany={#MyAppPublisher}
VersionInfoProductName={#MyAppName}
VersionInfoDescription={#MyAppName} Setup

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"


[Files]
Source: "{#MyAppSourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
; Launch elevated after install (including silent immediate updates).
; Pass /NORUN to skip — used by "install after exit".
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#MyAppName}}"; Verb: runas; Flags: nowait postinstall shellexec; Check: ShouldLaunchAfterInstall

[Code]
// Compatible with older Inno (CI) — CmdLineParamExists needs newer ISCC.
function HasSetupSwitch(const Switch: String): Boolean;
var
  I: Integer;
begin
  Result := False;
  for I := 1 to ParamCount do
  begin
    if CompareText(ParamStr(I), Switch) = 0 then
    begin
      Result := True;
      Exit;
    end;
  end;
end;

function ShouldLaunchAfterInstall: Boolean;
begin
  Result := not HasSetupSwitch('/NORUN');
end;

// The user can choose any folder: only one that is named after the app and has it inside is ours to clear.
function IsOwnFolder(const Dir: String): Boolean;
begin
  Result := (CompareText(ExtractFileName(RemoveBackslash(Dir)), '{#MyAppName}') = 0)
    and FileExists(AddBackslash(Dir) + '{#MyAppExeName}');
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  // Upgrade: old .NET runtime DLLs from earlier builds must not linger next to the AOT exe.
  if (CurStep = ssInstall) and IsOwnFolder(ExpandConstant('{app}')) then
    DelTree(ExpandConstant('{app}'), False, True, True);
end;
