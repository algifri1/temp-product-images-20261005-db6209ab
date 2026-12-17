[Setup]
AppId=ALGIFRI.Workspace.Native
AppName=ALGIFRI Workspace
AppVersion=0.6.1
AppPublisher=ALGIFRI - unofficial test build
DefaultDirName={localappdata}\ALGIFRI\Workspace
DefaultGroupName=ALGIFRI Workspace
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
DisableProgramGroupPage=yes
DisableDirPage=yes
OutputDir=dist
OutputBaseFilename=ALGIFRI-Workspace-v0.6.1-Setup-x64
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\current\rustyfiles.exe
CloseApplications=no
RestartApplications=no
LicenseFile=payload\LICENSE
[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: checkedonce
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
Name: "{group}\ALGIFRI Workspace"; Filename: "{app}\current\rustyfiles.exe"; WorkingDir: "{app}"; IconFilename: "{app}\current\rustyfiles.exe"
Name: "{group}\Uninstall ALGIFRI Workspace"; Filename: "{uninstallexe}"
Name: "{userdesktop}\ALGIFRI Workspace"; Filename: "{app}\current\rustyfiles.exe"; WorkingDir: "{app}"; IconFilename: "{app}\current\rustyfiles.exe"; Tasks: desktopicon

[Code]
function InitializeUninstall(): Boolean;
var
  Cmd: String;
  Exe: String;
begin
  Result := True;
  Exe := Lowercase(ExpandConstant('{app}\current\rustyfiles.exe'));
  if RegQueryStringValue(HKCU, 'Software\Classes\Folder\shell\open\command', '', Cmd) then
    if Pos(Exe, Lowercase(Cmd)) > 0 then
    begin
      MsgBox('ALGIFRI Workspace is still the default file manager. Open its Settings and turn off Open folders in rustyfiles before uninstalling.', mbError, MB_OK);
      Result := False;
    end;
end;
