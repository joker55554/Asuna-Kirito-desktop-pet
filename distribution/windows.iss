[Setup]
AppId=AincradDesktopPets
AppName=Aincrad Desktop Pets
AppVersion=1.0.0
DefaultDirName={localappdata}\Programs\Aincrad Desktop Pets
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
DefaultGroupName=Aincrad Desktop Pets
OutputDir={#ReleaseDir}
OutputBaseFilename=Aincrad-Desktop-Pets-Windows-x64-Setup
Compression=zip/1
SolidCompression=no
UninstallDisplayIcon={app}\桐人和亚丝娜.exe
[Files]
Source: "{#Payload}\*"; DestDir: "{app}"; Flags: recursesubdirs createallsubdirs ignoreversion
[Icons]
Name: "{group}\桐人和亚丝娜"; Filename: "{app}\桐人和亚丝娜.exe"; WorkingDir: "{app}"
[Run]
Filename: "{app}\桐人和亚丝娜.exe"; WorkingDir: "{app}"; Description: "启动桌宠"; Flags: nowait postinstall skipifsilent
