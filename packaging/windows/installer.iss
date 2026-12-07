; Inno-Setup-Skript für TherapieTerminPlaner. Wird von build-windows.ps1 aufgerufen.
#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

[Setup]
AppId={{7B0C2B8E-4E5B-4C6A-9E57-2F4C1D7A9B31}
AppName=TherapieTerminPlaner
AppVersion={#AppVersion}
AppVerName=TherapieTerminPlaner {#AppVersion}
AppPublisher=TherapieTerminPlaner
DefaultDirName={autopf}\TherapieTerminPlaner
DefaultGroupName=TherapieTerminPlaner
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir={#OutputDir}
OutputBaseFilename=TherapieTerminPlaner-{#AppVersion}-Windows-x64-Setup
SetupIconFile={#RootDir}\src\TherapieTerminPlaner.Desktop\Assets\app.ico
UninstallDisplayIcon={app}\TherapieTerminPlaner.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "german"; MessagesFile: "compiler:Languages\German.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\TherapieTerminPlaner"; Filename: "{app}\TherapieTerminPlaner.exe"
Name: "{autodesktop}\TherapieTerminPlaner"; Filename: "{app}\TherapieTerminPlaner.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\TherapieTerminPlaner.exe"; Description: "{cm:LaunchProgram,TherapieTerminPlaner}"; Flags: nowait postinstall skipifsilent
