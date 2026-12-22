; Inno Setup script for CbrEditor installer
; Edit the preprocessor defines below if you publish to a different folder or change the exe name.

#define ExeName "CbrEditor.exe"
#define PublishExeDir "C:\\Users\\sudzw\\OneDrive\\Documents\\cbr editor\\publish\\win-x64"
#define PublishExe "{#PublishExeDir}\\{#ExeName}"
#define OutputBaseFilename "CbrEditor_Installer"
; Optional license file (leave empty to skip)
#define LicenseFile "C:\\Users\\sudzw\\OneDrive\\Documents\\cbr editor\\LICENSE.txt"

[Setup]
AppName=CbrEditor
AppVersion=0.2.0
DefaultDirName={pf}\CbrEditor
DefaultGroupName=CbrEditor
OutputBaseFilename={#OutputBaseFilename}
Compression=lzma
SolidCompression=yes

[Files]
; Install everything from the publish folder (recursively)
Source: "{#PublishExeDir}\\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
; Also include repository-level license if specified
#if LicenseFile != ""
Source: "{#LicenseFile}"; DestDir: "{app}"; Flags: ignoreversion; Check: FileExists(ExpandConstant('{#LicenseFile}'))
#endif

[Icons]
Name: "{group}\\CbrEditor"; Filename: "{app}\\{#ExeName}"; WorkingDir: "{app}"
Name: "{commondesktop}\\CbrEditor"; Filename: "{app}\\{#ExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\\{#ExeName}"; Description: "Launch CbrEditor"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{app}\\{#ExeName}"; Parameters: "/uninstall"; Flags: runhidden

[Registry]
; Associate .cbz and .cbr with our ProgID
Root: HKCR; Subkey: ".cbz"; ValueType: string; ValueName: ""; ValueData: "CbrEditor.File"; Flags: uninsdeletevalue
Root: HKCR; Subkey: ".cbr"; ValueType: string; ValueName: ""; ValueData: "CbrEditor.File"; Flags: uninsdeletevalue

Root: HKCR; Subkey: "CbrEditor.File"; ValueType: string; ValueName: ""; ValueData: "CbrEditor Comic Archive"; Flags: uninsdeletekey
Root: HKCR; Subkey: "CbrEditor.File\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\{#ExeName},0"; Flags: uninsdeletekey
Root: HKCR; Subkey: "CbrEditor.File\Shell\Open\Command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#ExeName}"" ""%1"""; Flags: uninsdeletekey

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop icon"; GroupDescription: "Additional icons:"; Flags: unchecked

[Code]
function FileExistsWrapper(const S: String): Boolean;
begin
  Result := FileExists(S);
end;

function InitializeSetup(): Boolean;
begin
  Result := True;
end;
