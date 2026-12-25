; Windows installer: a normal install, or a portable copy in Downloads. Built by build.py (gives Tag, Win and Art).
; Switches: /VERYSILENT and /DIR="..." do the normal install; /PORTABLE makes the portable copy.
; The saves (AppData\LocalLow\GIAMAT13) and the settings (HKCU\Software\GIAMAT13) are never touched here.
#define Exe "Last Ember.exe"

[Setup]
AppId={{2C4E0B0D-7F0B-4B0C-9C57-3B1E6A0F15E4}
AppName=Last Ember
; No AppVersion on purpose: the game updates itself, so Windows would go on showing an old number.
AppVerName=Last Ember
AppPublisher=GIAMAT13
AppPublisherURL=https://lastember.giamat13.com/
VersionInfoVersion={#Copy(Tag, 2)}
; Per user: the auto update writes into the game's folder, which must not need admin rights.
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\Last Ember
DisableProgramGroupPage=yes
Uninstallable=not IsPortable
UninstallDisplayIcon={app}\{#Exe}
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
; GameClosed asks the player to close the game; Setup must never close it.
CloseApplications=no
Compression=lzma2/max
SolidCompression=yes
LZMAUseSeparateProcess=yes
WizardStyle=modern
SetupIconFile={#Art}\LastEmber.ico
WizardSmallImageFile={#Art}\LastEmber.png
OutputBaseFilename=LastEmber-{#Tag}-windows-setup

[Tasks]
Name: desktop; Description: "Put a shortcut on the desktop"; Flags: unchecked; Check: not IsPortable

[Files]
Source: "{#Win}\*"; DestDir: "{app}"; Excludes: "*DoNotShip\*,*.provenance.json"; Flags: ignoreversion recursesubdirs

[Icons]
; Through Explorer: a shortcut straight to the game can hang it before its window opens (Windows, Game Bar and shell lock each other).
Name: "{autoprograms}\Last Ember"; Filename: "{win}\explorer.exe"; Parameters: """{app}\{#Exe}"""; IconFilename: "{app}\{#Exe}"; Check: not IsPortable
Name: "{autodesktop}\{code:DesktopName}"; Filename: "{win}\explorer.exe"; Parameters: """{app}\{#Exe}"""; IconFilename: "{app}\{#Exe}"; Tasks: desktop; Check: not IsPortable

[Run]
Filename: "{app}\{#Exe}"; Description: "Play Last Ember now"; Flags: postinstall nowait skipifsilent

[UninstallDelete]
; What the auto update added is not in the uninstaller's list. Only the game's own names, never the whole folder.
Type: filesandordirs; Name: "{app}\Last Ember_Data"
Type: filesandordirs; Name: "{app}\MonoBleedingEdge"
Type: filesandordirs; Name: "{app}\D3D12"
Type: filesandordirs; Name: "{app}\.update"
Type: files; Name: "{app}\{#Exe}"
Type: files; Name: "{app}\UnityPlayer.dll"
Type: files; Name: "{app}\UnityCrashHandler64.exe"
Type: files; Name: "{app}\{#Exe}.old"
Type: files; Name: "{app}\UnityPlayer.dll.old"
Type: files; Name: "{app}\UnityCrashHandler64.exe.old"
Type: files; Name: "{app}\.write-test"
Type: dirifempty; Name: "{app}"

[Code]
var
  Choice: TInputOptionWizardPage;
  InstallDir: String;

function IsPortable: Boolean;
begin
  Result := Choice.SelectedValueIndex = 1;
end;

function PortableDir: String;
var
  Shell: Variant;
  Base: String;
  I: Integer;
begin
  try
    Shell := CreateOleObject('Shell.Application');
    Base := Shell.NameSpace('shell:Downloads').Self.Path;
  except
    Base := ExpandConstant('{%USERPROFILE}\Downloads');
  end;
  Base := AddBackslash(Base) + 'Last Ember';
  Result := Base;
  I := 2;
  while FileOrDirExists(Result) do begin
    Result := Base + ' (' + IntToStr(I) + ')';
    I := I + 1;
  end;
end;

procedure SetDir;
begin
  if IsPortable then WizardForm.DirEdit.Text := PortableDir
  else WizardForm.DirEdit.Text := InstallDir;
end;

procedure InitializeWizard;
var
  I: Integer;
begin
  Choice := CreateInputOptionPage(wpWelcome, 'How do you want to play?', 'Your worlds are kept either way, and the game keeps itself up to date.',
    'Choose one, then click Next.', True, False);
  Choice.Add('Install on this computer (recommended)' + #13#10 + 'Adds Last Ember to the Start menu. Remove it like any other app.');
  Choice.Add('Portable' + #13#10 + 'Only a game folder in your Downloads. No shortcuts. To remove it, delete the folder.');
  Choice.SelectedValueIndex := 0;
  InstallDir := WizardForm.DirEdit.Text;
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), '/PORTABLE') = 0 then begin
      Choice.SelectedValueIndex := 1;
      if ExpandConstant('{param:DIR}') = '' then SetDir;
    end;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (CurPageID = Choice.ID) and not WizardSilent then SetDir;
  if (CurPageID = wpSelectDir) and not IsPortable then InstallDir := WizardForm.DirEdit.Text;
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := (PageID = wpSelectDir) and IsPortable;
end;

{ Another "Last Ember" shortcut (say, of an Android emulator) must not be replaced. }
function DesktopName(Param: String): String;
var
  Link, Target: String;
  Shell: Variant;
begin
  Result := 'Last Ember';
  Link := ExpandConstant('{autodesktop}\Last Ember.lnk');
  if not FileExists(Link) then Exit;
  try
    Shell := CreateOleObject('WScript.Shell');
    Target := Shell.CreateShortcut(Link).TargetPath;
  except
  end;
  if CompareText(Target, ExpandConstant('{app}\{#Exe}')) <> 0 then Result := 'Last Ember (Windows)';
end;

{ Windows does not let anyone write to the exe of a running program. }
function IsGameOpen: Boolean;
var
  Exe: String;
begin
  Result := False;
  Exe := ExpandConstant('{app}\{#Exe}');
  if FileExists(Exe) then
    try
      TFileStream.Create(Exe, fmOpenReadWrite or fmShareDenyNone).Free;
    except
      Result := True;
    end;
end;

function GameClosed: Boolean;
begin
  Result := True;
  while Result and IsGameOpen do
    Result := SuppressibleMsgBox('Last Ember is open. Save and close the game, then click Retry.', mbError, MB_RETRYCANCEL, IDCANCEL) = IDRETRY;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  if not GameClosed then Result := 'Last Ember is still open. Close the game and start again.';
end;

{ The game asks an old portable copy whether to install; this one was chosen, so it stays quiet. }
procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssPostInstall) and IsPortable then
    SaveStringToFile(ExpandConstant('{app}\portable.txt'), 'Portable copy of Last Ember.', False);
end;

function InitializeUninstall: Boolean;
begin
  Result := GameClosed;
end;
