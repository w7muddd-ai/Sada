; ─────────────────────────────────────────────────────────────
;  Sada Control Center — Windows installer (Inno Setup 6)
;  Build:  ISCC.exe /DAppVersion=1.0.0 installer\Sada.iss
;  (build.ps1 does this automatically after "dotnet publish")
; ─────────────────────────────────────────────────────────────

#define AppName "Sada"
#define AppFullName "Sada Control Center"
#define AppPublisher "Sada"
#define AppExe "Sada.exe"
#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

[Setup]
; Keep this AppId forever — Windows uses it to recognise upgrades of the same app.
AppId={{8C3E2B9A-5D41-4F6E-9A7C-2B1D0E4F7A31}
AppName={#AppFullName}
AppVersion={#AppVersion}
AppVerName={#AppFullName} {#AppVersion}
AppPublisher={#AppPublisher}
VersionInfoVersion={#AppVersion}
; Per-user install: no administrator rights needed, every user gets their own settings.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
OutputDir=Output
OutputBaseFilename=SadaSetup-{#AppVersion}
SetupIconFile=..\src\Sada\Assets\sada.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppFullName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "startup"; Description: "Start Sada automatically with Windows"; GroupDescription: "Options:"; Flags: unchecked

[Files]
; Self-contained publish output (includes the .NET runtime — nothing else to install)
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
; Optional autostart (the same value the app's own "Start with Windows" switch uses)
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Sada"; \
    ValueData: """{app}\{#AppExe}"" --minimized"; Tasks: startup; Flags: uninsdeletevalue
; Always remove the autostart entry on uninstall, even if it was enabled from inside the app
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "Sada"; Flags: uninsdeletevalue

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
; Close a running instance so its files can be removed
Filename: "{sys}\taskkill.exe"; Parameters: "/f /im {#AppExe}"; Flags: runhidden; RunOnceId: "KillSada"

[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if (CurUninstallStep = usPostUninstall) and (not UninstallSilent) then
  begin
    if MsgBox('Also delete your Sada profiles, buttons and settings?' + #13#10 +
              '(Choose "No" to keep them for a later reinstall.)',
              mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
      DelTree(ExpandConstant('{localappdata}\Sada'), True, True, True);
  end;
end;
