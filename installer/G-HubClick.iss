; Installateur G-HubClick (Inno Setup 6)
; Installation par utilisateur, sans droits administrateur ; aucun pilote n'est installé.

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

#define AppName "G-HubClick"
#define AppExe "G-HubClick.exe"

[Setup]
AppId={{6B7F3C2A-9E41-4D8B-A5C7-2F1E8D9B4A60}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=G-HubClick
AppPublisherURL=https://github.com/hempreur/G-HubClick
AppSupportURL=https://github.com/hempreur/G-HubClick/issues
DefaultDirName={autopf}\{#AppName}
UsePreviousAppDir=yes
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=..\publish
OutputBaseFilename=G-HubClick-Setup-{#AppVersion}-win-x64
SetupIconFile=..\assets\ghubclick.ico
UninstallDisplayIcon={app}\{#AppExe}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "french"; MessagesFile: "compiler:Languages\French.isl"

[Tasks]
Name: "desktopicon"; Description: "Créer une icône sur le Bureau"; GroupDescription: "Raccourcis :"
Name: "autostart"; Description: "Lancer G-HubClick au démarrage de Windows (réduit dans la zone de notification)"; GroupDescription: "Démarrage :"; Flags: unchecked

[Files]
Source: "..\publish\app\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\docs\GUIDE_INSTALLATION.md"; DestDir: "{app}\Documentation"; Flags: ignoreversion
Source: "..\docs\MANUEL_UTILISATEUR.md"; DestDir: "{app}\Documentation"; Flags: ignoreversion
Source: "..\docs\Notice_G-HubClick.pdf"; DestDir: "{app}\Documentation"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\presets\*.json"; DestDir: "{app}\Profils predefinis"; Flags: ignoreversion

[InstallDelete]
; Fichiers et raccourcis des versions antérieures à 1.3.2, publiées sous l'ancien nom du logiciel (nécessaire à la mise à jour)
Type: files; Name: "{app}\RGBFusionStudio.exe"
Type: files; Name: "{autoprograms}\RGB Fusion Studio.lnk"
Type: files; Name: "{autoprograms}\Manuel utilisateur RGB Fusion Studio.lnk"
Type: files; Name: "{autodesktop}\RGB Fusion Studio.lnk"

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autoprograms}\Notice d'utilisation G-HubClick"; Filename: "{app}\Documentation\Notice_G-HubClick.pdf"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "G-HubClick"; ValueData: """{app}\{#AppExe}"" --demarrage"; Tasks: autostart; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "G-HubClick"; Flags: dontcreatekey uninsdeletevalue
; Entrée de démarrage de l'ancienne version : remplacée par celle ci-dessus
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "RGB Fusion Studio"; ValueType: none; Flags: deletevalue dontcreatekey uninsdeletevalue

[Run]
Filename: "{app}\{#AppExe}"; Description: "Lancer {#AppName}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{cmd}"; Parameters: "/C taskkill /IM {#AppExe} /F & taskkill /IM RGBFusionStudio.exe /F"; Flags: runhidden; RunOnceId: "StopGHubClick"
