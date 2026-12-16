; ValMultiRBX - Inno Setup script (for a real .exe installer, like RoALT ships).
; Build it with Inno Setup 6+ :   ISCC.exe installer\RobloxMultiHub.iss
; It expects a prebuilt RobloxMultiHub.exe in the project root (run Build.bat first).
; Output: installer\Output\ValMultiRBX-Setup.exe  (per-user, no admin needed).

#define AppName "ValMultiRBX"
#define AppVersion "1.4.7"
#define AppExe "RobloxMultiHub.exe"

[Setup]
AppId={{B6B6F3A2-7C2E-4C2B-9F1A-ROBLOXMULTIHUB}}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=ValMultiRBX
DefaultDirName={localappdata}\Programs\ValMultiRBX
DefaultGroupName=ValMultiRBX
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=Output
OutputBaseFilename=ValMultiRBX-Setup
SetupIconFile=..\app.ico
UninstallDisplayIcon={app}\app.ico
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Shortcuts:"

[Files]
Source: "..\RobloxMultiHub.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\app.ico";           DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md";         DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist
Source: "..\LICENSE";           DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist

[Icons]
Name: "{group}\ValMultiRBX"; Filename: "{app}\{#AppExe}"; IconFilename: "{app}\app.ico"
Name: "{userdesktop}\ValMultiRBX"; Filename: "{app}\{#AppExe}"; IconFilename: "{app}\app.ico"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "Start ValMultiRBX"; Flags: nowait postinstall skipifsilent
