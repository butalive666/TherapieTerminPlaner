; Inno-Setup-Skript für TherapiePlanner. Wird von build-windows.ps1 aufgerufen.
#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

[Setup]
AppId={{7B0C2B8E-4E5B-4C6A-9E57-2F4C1D7A9B31}
AppName=Therapie Planner
AppVersion={#AppVersion}
AppVerName=Therapie Planner {#AppVersion}
AppPublisher=butalive666 et al.
DefaultDirName={autopf}\TherapiePlanner
DefaultGroupName=Therapie Planner
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir={#OutputDir}
OutputBaseFilename=TherapiePlanner-{#AppVersion}-Windows-x64-Setup
SetupIconFile={#RootDir}\src\TherapiePlanner.Desktop\Assets\app.ico
UninstallDisplayIcon={app}\TherapiePlanner.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "german"; MessagesFile: "compiler:Languages\German.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[InstallDelete]
; Programmdateien und Verknüpfungen der Versionen bis 2.0.3 (damals TherapieTerminPlaner.exe)
Type: files; Name: "{app}\TherapieTerminPlaner*"
Type: files; Name: "{autodesktop}\TherapieTerminPlaner.lnk"
Type: files; Name: "{autoprograms}\TherapieTerminPlaner.lnk"

[Icons]
Name: "{autoprograms}\Therapie Planner"; Filename: "{app}\TherapiePlanner.exe"
Name: "{autodesktop}\Therapie Planner"; Filename: "{app}\TherapiePlanner.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\TherapiePlanner.exe"; Description: "{cm:LaunchProgram,Therapie Planner}"; Flags: nowait postinstall skipifsilent
