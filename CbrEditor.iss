; Inno Setup script for CbrEditor installer
; Update the preprocessor defines below before compiling with ISCC.exe

#define ExeName "CbrEditor.exe"
#define PublishExeDir "C:\\Users\\sudzw\\OneDrive\\Documents\\cbr editor\\publish\\win-x64"
#define PublishExe "{#PublishExeDir}\\{#ExeName}"
#define OutputBaseFilename "CbrEditor_Installer"

[Setup]
AppName=CbrEditor
AppVersion=0.1
DefaultDirName={pf}\CbrEditor
DefaultGroupName=CbrEditor
OutputBaseFilename={#OutputBaseFilename}
Compression=lzma
SolidCompression=yes

[Files]
; Main executable and supporting files
Source: "{#PublishExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PublishExeDir}\\cbr.png"; DestDir: "{app}"; Flags: ignoreversion
; Optional license
Source: "{#PublishExeDir}\\LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs; Check: FileExists(ExpandConstant('{#PublishExeDir}\\LICENSE.txt'))

[Icons]
Name: "{group}\CbrEditor"; Filename: "{app}\\{#ExeName}"; WorkingDir: "{app}"
Name: "{commondesktop}\CbrEditor"; Filename: "{app}\\{#ExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\\{#ExeName}"; Description: "Launch CbrEditor"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{app}\\{#ExeName}"; Parameters: "/uninstall"; Flags: runhidden

[Registry]
; Associate .cbz and .cbr with our ProgID
Root: HKCR; Subkey: ".cbz"; ValueType: string; ValueName: ""; ValueData: "CbrEditor.cbz"; Flags: uninsdeletevalue
Root: HKCR; Subkey: ".cbr"; ValueType: string; ValueName: ""; ValueData: "CbrEditor.cbz"; Flags: uninsdeletevalue

Root: HKCR; Subkey: "CbrEditor.cbz"; ValueType: string; ValueName: ""; ValueData: "CBR Archive"; Flags: uninsdeletekey
Root: HKCR; Subkey: "CbrEditor.cbz\\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\\{#ExeName},0"; Flags: uninsdeletekey
Root: HKCR; Subkey: "CbrEditor.cbz\\Shell\\Open\\Command"; ValueType: string; ValueName: ""; ValueData: '"{app}\\{#ExeName}" "%1"'; Flags: uninsdeletekey

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop icon"; GroupDescription: "Additional icons:"; Flags: unchecked

[Code]
function FileExists(const S: String): Boolean;
begin
  Result := FileExists(S);
end;
[Setup]
AppName=CbrEditor
AppVersion=0.1
DefaultDirName={pf}\CbrEditor
DefaultGroupName=CbrEditor
OutputBaseFilename=CbrEditor_Installer
Compression=lzma
SolidCompression=yes

[Files]
Source: "{#PublishExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PublishExeDir}\cbr.png"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\CbrEditor"; Filename: "{app}\{#ExeName}"; WorkingDir: "{app}"

[Registry]
Root: HKCR; Subkey: ".cbz"; ValueType: string; ValueName: ""; ValueData: "CbrEditor.cbz"; Flags: uninsdeletevalue
Root: HKCR; Subkey: ".cbr"; ValueType: string; ValueName: ""; ValueData: "CbrEditor.cbz"; Flags: uninsdeletevalue
Root: HKCR; Subkey: "CbrEditor.cbz\Shell\Open\Command"; ValueType: string; ValueName: ""; ValueData: '"{app}\{#ExeName}" "%1"'; Flags: uninsdeletekey

[Code]
function InitializeSetup(): Boolean;
begin
  Result := True;
end;

{ --- preprocessor definitions --- }
; these should be set by the user or replaced before compiling
#define ExeName "CbrEditor.exe"
#define PublishExe "C:\\Users\\sudzw\\OneDrive\\Documents\\cbr editor\\publish\\win-x64\\CbrEditor.exe"
#define PublishExeDir "C:\\Users\\sudzw\\OneDrive\\Documents\\cbr editor\\publish\\win-x64"
