; Installateur RGB Fusion Studio (Inno Setup 6)
; Installation par utilisateur, sans droits administrateur ; aucun pilote n'est installé.

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

#define AppName "RGB Fusion Studio"
#define AppExe "RGBFusionStudio.exe"

[Setup]
AppId={{6B7F3C2A-9E41-4D8B-A5C7-2F1E8D9B4A60}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=RGB Fusion Studio
AppPublisherURL=https://github.com/hempreur/G-HubClick
AppSupportURL=https://github.com/hempreur/G-HubClick/issues
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=..\publish
OutputBaseFilename=RGBFusionStudio-Setup-{#AppVersion}-win-x64
SetupIconFile=..\assets\rgbfusion.ico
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
Name: "autostart"; Description: "Lancer RGB Fusion Studio au démarrage de Windows (réduit dans la zone de notification)"; GroupDescription: "Démarrage :"; Flags: unchecked

[Files]
Source: "..\publish\app\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\docs\GUIDE_INSTALLATION.md"; DestDir: "{app}\Documentation"; Flags: ignoreversion
Source: "..\docs\MANUEL_UTILISATEUR.md"; DestDir: "{app}\Documentation"; Flags: ignoreversion
Source: "..\docs\Notice_G-HubClick.pdf"; DestDir: "{app}\Documentation"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\presets\*.json"; DestDir: "{app}\Profils predefinis"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autoprograms}\Notice d'utilisation G-HubClick"; Filename: "{app}\Documentation\Notice_G-HubClick.pdf"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "RGB Fusion Studio"; ValueData: """{app}\{#AppExe}"" --demarrage"; Tasks: autostart; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "RGB Fusion Studio"; Flags: dontcreatekey uninsdeletevalue

[Run]
Filename: "{app}\{#AppExe}"; Description: "Lancer {#AppName}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{cmd}"; Parameters: "/C taskkill /IM {#AppExe} /F"; Flags: runhidden; RunOnceId: "StopRgbFusion"
