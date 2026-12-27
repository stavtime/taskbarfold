; Inno Setup script for TaskbarFold.
;
; Installs per-user into %LOCALAPPDATA% so the installer never needs elevation. That is
; deliberate: nothing in this application requires administrator rights, and asking for
; them for a taskbar utility is the kind of thing that stops people installing it.

#define AppName "TaskbarFold"

; Overridden by CI with the git tag: ISCC /DAppVersion=0.2.0
; The literal below is only the fallback for a local build.
#ifndef AppVersion
  #define AppVersion "1.1.0"
#endif
#define AppPublisher "TaskbarFold contributors"
#define AppUrl "https://github.com/stavtime/taskbarfold"
#define AppExe "TaskbarFold.exe"
#ifndef PublishDir
  #define PublishDir "..\artifacts\publish"
#endif

[Setup]
AppId={{7C3B1A64-9D2E-4E71-9C2F-2E5A6B4D8F13}
AppName={#AppName}
AppVersion={#AppVersion}
VersionInfoVersion={#AppVersion}.0
AppPublisher={#AppPublisher}
AppPublisherURL={#AppUrl}
AppSupportURL={#AppUrl}/issues
AppUpdatesURL={#AppUrl}/releases
SetupMutex=TaskbarFold.Setup.7C3B1A64-9D2E-4E71-9C2F-2E5A6B4D8F13

DefaultDirName={localappdata}\Programs\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
DisableDirPage=auto
UsePreviousAppDir=yes
UsePreviousTasks=no
UninstallLogMode=overwrite
LicenseFile=..\LICENSE

; Per-user install, no UAC prompt.
PrivilegesRequired=lowest
CloseApplications=yes
RestartApplications=no
SetupLogging=yes

OutputDir=..\artifacts\installer
OutputBaseFilename=TaskbarFold-{#AppVersion}-setup
SetupIconFile=..\src\TaskbarFold.App\Assets\TaskbarFold.ico
UninstallDisplayIcon={app}\{#AppExe}

Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern

; The published binary is self-contained x64.
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[CustomMessages]
english.StartupTask=Start {#AppName} when I sign in
russian.StartupTask=Запускать {#AppName} при входе в Windows
english.CloseResident=Choose Exit from the TaskbarFold tray menu and try again.
russian.CloseResident=Выберите «Выход» в меню TaskbarFold рядом с часами и повторите операцию.
english.MigrationFailed=TaskbarFold was installed, but some shortcuts could not be updated. Close TaskbarFold and run Setup again.
russian.MigrationFailed=TaskbarFold установлен, но часть ярлыков не удалось обновить. Закройте TaskbarFold и снова запустите установщик.
english.StartFailed=TaskbarFold was installed, but could not be started. Open it from the Start menu.
russian.StartFailed=TaskbarFold установлен, но не запустился. Откройте его через меню «Пуск».

[Tasks]
Name: "startup"; Description: "{cm:StartupTask}"

[Files]
Source: "{#PublishDir}\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion; BeforeInstall: RequireResidentStopped
Source: "{#PublishDir}\TaskbarFold.Launcher.exe"; DestDir: "{app}"; Flags: ignoreversion

; Identifies the package type without inspecting the user's installation path.
[INI]
Filename: "{app}\TaskbarFold.installed"; Section: "Setup"; Key: "Version"; String: "{#AppVersion}"

[UninstallDelete]
Type: files; Name: "{app}\TaskbarFold.installed"

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{userdesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Check: KeepDesktopShortcut

[Registry]
; --tray so signing in does not throw the settings window at the user.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; \
    ValueType: string; ValueName: "TaskbarFold"; ValueData: """{app}\{#AppExe}"" --tray"; \
    Tasks: startup
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; \
    ValueType: none; ValueName: "TaskbarFold"; Flags: deletevalue; Tasks: not startup

[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  RunValue = '{#AppName}';
  UninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{7C3B1A64-9D2E-4E71-9C2F-2E5A6B4D8F13}_is1';

var
  ResidentExecutable: string;
  PostInstallError: Boolean;
  StartupDefaultSet: Boolean;
  FirstInstall: Boolean;

function FindWindowEx(Parent, Previous: HWND; ClassName: LongWord; WindowName: string): HWND;
  external 'FindWindowExW@user32.dll stdcall';
function GetWindowThreadProcessId(Window: HWND; var ProcessId: LongWord): LongWord;
  external 'GetWindowThreadProcessId@user32.dll stdcall';
function OpenProcess(Access: LongWord; Inherit: Boolean; ProcessId: LongWord): THandle;
  external 'OpenProcess@kernel32.dll stdcall';
function QueryFullProcessImageName(Process: THandle; Flags: LongWord; Buffer: string; var Size: LongWord): Boolean;
  external 'QueryFullProcessImageNameW@kernel32.dll stdcall';
function CloseProcessHandle(Process: THandle): Boolean;
  external 'CloseHandle@kernel32.dll stdcall';

function ResidentWindow: HWND;
begin
  { The message-only hotkey window exists even when the settings are closed. }
  Result := FindWindowEx(HWND(-3), 0, 0, 'TaskbarFold.Hotkeys');
end;

function ExecutableForWindow(Window: HWND): string;
var
  ProcessId, Size: LongWord;
  Process: THandle;
  Buffer: string;
begin
  Result := '';
  ProcessId := 0;
  GetWindowThreadProcessId(Window, ProcessId);
  if ProcessId = 0 then
    Exit;
  Process := OpenProcess($1000, False, ProcessId); { PROCESS_QUERY_LIMITED_INFORMATION }
  if Process = 0 then
    Exit;
  try
    Size := 32768;
    SetLength(Buffer, Size);
    if QueryFullProcessImageName(Process, 0, Buffer, Size) then
      Result := Copy(Buffer, 1, Size);
  finally
    CloseProcessHandle(Process);
  end;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if (CurPageID <> wpSelectTasks) or StartupDefaultSet then
    Exit;
  StartupDefaultSet := True;
  { Existing users' live choice supersedes any selection saved by a previous setup. }
  if not RegValueExists(HKCU, RunKey, RunValue) and
     (RegKeyExists(HKCU, UninstallKey) or FileExists(ExpandConstant('{userappdata}\TaskbarFold\groups.json'))) and
     (ExpandConstant('{param:TASKS|#unset#}') = '#unset#') and
     (ExpandConstant('{param:MERGETASKS|#unset#}') = '#unset#') then
    WizardSelectTasks('!startup');
end;

function KeepDesktopShortcut: Boolean;
begin
  Result := WizardIsTaskSelected('startup') or
    (RegKeyExists(HKCU, UninstallKey) and FileExists(ExpandConstant('{userdesktop}\{#AppName}.lnk')));
end;

function PrepareToInstall(var NeedsRestart: Boolean): string;
var
  Window: HWND;
begin
  Result := '';
  FirstInstall := not RegKeyExists(HKCU, UninstallKey) and
    not FileExists(ExpandConstant('{userappdata}\TaskbarFold\groups.json'));
  ResidentExecutable := '';
  Window := ResidentWindow;
  if Window <> 0 then
  begin
    ResidentExecutable := ExecutableForWindow(Window);
    if ResidentExecutable = '' then
      Result := CustomMessage('CloseResident');
  end;
end;

procedure RegisterExtraCloseApplicationsResources;
begin
  { The resident may be running from a portable directory outside the install folder. }
  if (ResidentExecutable <> '') and
     (CompareText(ResidentExecutable, ExpandConstant('{app}\{#AppExe}')) <> 0) then
    RegisterExtraCloseApplicationsResource(False, ResidentExecutable);
end;

procedure RequireResidentStopped;
begin
  { Restart Manager has already tried to close applications before copying begins. }
  if ResidentWindow <> 0 then
    RaiseException(CustomMessage('CloseResident'));
end;

procedure ReportSetupError(MessageText: string);
begin
  PostInstallError := True;
  Log(MessageText);
  SuppressibleMsgBox(MessageText, mbError, MB_OK, IDOK);
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  AppDir, Executable, StartArgs: string;
  ShowMode: Integer;
  ExitCode: Integer;
begin
  if CurStep <> ssPostInstall then
    Exit;

  AppDir := ExpandConstant('{app}');
  Executable := AppDir + '\{#AppExe}';
  if not Exec(Executable, '--migrate-shortcuts', AppDir, SW_HIDE, ewWaitUntilTerminated, ExitCode) or
     (ExitCode <> 0) then
    ReportSetupError(CustomMessage('MigrationFailed'));

  StartArgs := '--tray';
  ShowMode := SW_HIDE;
  if FirstInstall and not WizardSilent then
  begin
    StartArgs := '';
    ShowMode := SW_SHOWNORMAL;
  end;
  if ResidentWindow <> 0 then
    ReportSetupError(CustomMessage('CloseResident'))
  else if not Exec(Executable, StartArgs, AppDir, ShowMode, ewNoWait, ExitCode) then
    ReportSetupError(CustomMessage('StartFailed'));
end;

function GetCustomSetupExitCode: Integer;
begin
  Result := 0;
  if PostInstallError then
    Result := 10;
end;

function InitializeUninstall: Boolean;
var
  Window: HWND;
begin
  Window := ResidentWindow;
  Result := (Window = 0) or
    (CompareText(ExecutableForWindow(Window), ExpandConstant('{app}\{#AppExe}')) <> 0);
  if not Result then
    SuppressibleMsgBox(CustomMessage('CloseResident'), mbError, MB_OK, IDOK);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Command, InstalledCommand: string;
begin
  if CurUninstallStep <> usPostUninstall then
    Exit;
  InstalledCommand := '"' + ExpandConstant('{app}\{#AppExe}') + '" --tray';
  if RegQueryStringValue(HKCU, RunKey, RunValue, Command) and
     (CompareText(Command, InstalledCommand) = 0) then
    RegDeleteValue(HKCU, RunKey, RunValue);
end;
