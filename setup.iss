[Setup]
AppId=ALGIFRI.RustyFiles.Multilingual.Test
AppName=RustyFiles Multilingual (ALGIFRI Test)
AppVersion=0.4
AppPublisher=ALGIFRI - unofficial test build
DefaultDirName={localappdata}\ALGIFRI\RustyFiles-Multilingual
DefaultGroupName=RustyFiles Multilingual (ALGIFRI Test)
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
DisableProgramGroupPage=yes
DisableDirPage=yes
OutputDir=dist
OutputBaseFilename=RustyFiles-Multilingual-RTL-v0.4-Setup-x64
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\current\rustyfiles.exe
CloseApplications=no
RestartApplications=no
LicenseFile=payload\LICENSE
[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked
[Files]
Source: "payload\current\*"; DestDir: "{app}\current"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "payload\.portable"; DestDir: "{app}"; Flags: ignoreversion
Source: "payload\Start-RustyFiles.cmd"; DestDir: "{app}"; Flags: ignoreversion
Source: "payload\data\settings.toml"; DestDir: "{app}\data"; Flags: onlyifdoesntexist uninsneveruninstall
Source: "payload\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "payload\SHA256.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "payload\README.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "payload\licenses\*"; DestDir: "{app}\licenses"; Flags: ignoreversion recursesubdirs createallsubdirs skipifsourcedoesntexist
[Icons]
Name: "{group}\RustyFiles Multilingual"; Filename: "{app}\Start-RustyFiles.cmd"; WorkingDir: "{app}"; IconFilename: "{app}\current\rustyfiles.exe"
Name: "{group}\Uninstall RustyFiles Multilingual"; Filename: "{uninstallexe}"
Name: "{userdesktop}\RustyFiles Multilingual"; Filename: "{app}\Start-RustyFiles.cmd"; WorkingDir: "{app}"; IconFilename: "{app}\current\rustyfiles.exe"; Tasks: desktopicon
