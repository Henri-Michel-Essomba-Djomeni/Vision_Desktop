; Vision — script Inno Setup 6
; Installation par utilisateur dans %LocalAppData%\Programs\Vision,
; SANS droits administrateur. Le desinstalleur ne supprime PAS les donnees
; de %LocalAppData%\Vision (base, sauvegardes, journaux, secrets).

#define MyAppName "Vision"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "Essomba Djomeni Henri Michel (Sperline)"
#define MyAppExeName "Vision.Desktop.exe"

[Setup]
AppId={{A7C3E5F1-4B2D-4E8A-9C6D-1F2A3B4C5D6E}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={localappdata}\Programs\Vision
DefaultGroupName=Vision
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=output
OutputBaseFilename=Vision-Setup-1.0.0
SetupIconFile=..\Vision.Desktop\Assets\app.ico
Compression=lzma
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
UninstallDisplayName=Vision
UninstallDisplayIcon={app}\{#MyAppExeName}

[Languages]
Name: "french"; MessagesFile: "compiler:Languages\French.isl"

[Tasks]
Name: "startmenuicon"; Description: "Raccourci dans le menu Demarrer"; GroupDescription: "Raccourcis :"
Name: "desktopicon"; Description: "Raccourci sur le Bureau"; GroupDescription: "Raccourcis :"; Flags: unchecked

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: startmenuicon
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,Vision}"; Flags: nowait postinstall skipifsilent

[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
    MsgBox('Les données de Vision (base de données, sauvegardes, journaux et secrets) sont conservées dans %LocalAppData%\Vision et ne seront pas supprimées.' + #13#10#13#10 + 'Supprimez ce dossier manuellement si vous souhaitez tout effacer.', mbInformation, MB_OK);
end;
