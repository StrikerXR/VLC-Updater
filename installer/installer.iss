; Version and CPU type are passed in by the build (/DMyAppVersion=2.1.0 /DMyArch=arm64).
; Single source for the version: the VERSION file (MAJOR.MINOR.PATCH). MyArch is x64 or arm64.
; Requires Windows 11 24H2 (build 26100) or newer. 64-bit is the normal build; ARM64 only when asked for.
#ifndef MyAppVersion
  #define MyAppVersion "27.1"
#endif
#ifndef MyArch
  #define MyArch "x64"
#endif
#define MyAppName "VLC Updater"
#define MyAppExe "VlcUpdater.exe"
#define MyAppUrl "https://github.com/strikrx/VLC-Updater"

[Setup]
; Keep this GUID forever: it's how a newer installer recognises (and updates) an older install.
AppId={{B3F1C2A4-7D5E-4A9B-9C21-5E8F0A6D1B77}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher=StrikerXR
AppPublisherURL={#MyAppUrl}
AppSupportURL={#MyAppUrl}/issues
AppUpdatesURL={#MyAppUrl}/releases
VersionInfoVersion={#MyAppVersion}
VersionInfoTextVersion={#MyAppVersion}
VersionInfoProductTextVersion={#MyAppVersion}
VersionInfoProductName={#MyAppName}
VersionInfoDescription={#MyAppName} Setup

; Per-user, no admin, no questions about where to install
DefaultDirName={autopf}\{#MyAppName}
UsePreviousAppDir=yes
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=lowest
#if MyArch == "arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
#define MyArchLabel "ARM64"
#else
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#define MyArchLabel "64-bit"
#endif
; Windows 11 24H2 = build 26100
MinVersion=10.0.26100

; If the updater is open, close it for the user instead of failing
CloseApplications=yes
RestartApplications=no

OutputDir=..\dist
; The -x64/-arm64 suffix is how the in-app self-updater finds the right file in a GitHub Release.
OutputBaseFilename=VlcUpdater-Setup-{#MyAppVersion}-{#MyArch}
SetupIconFile=..\VlcUpdater\Assets\app.ico
UninstallDisplayIcon={app}\{#MyAppExe}
Compression=lzma2/ultra64
SolidCompression=yes

; Native 64-bit Windows 11 wizard that follows the system light/dark setting (needs Inno Setup 7.2+)
#if Ver < 0x07020000
  #error Inno Setup 7.2 or newer is required
#endif
SetupArchitecture=x64
WizardStyle=modern dynamic windows11 hidebevels
WizardBackImageFile=assets\wizard-back-light.png
WizardBackImageFileDynamicDark=assets\wizard-back.png
WizardImageFile=
WizardSmallImageFile=
RedirectionGuard=yes
WizardSizePercent=115,115
ShowLanguageDialog=no
; No setup log: it would leave a "Setup Log ....txt" file in %TEMP% that the uninstaller can't know about.
SetupLogging=no
DisableWelcomePage=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Messages]
WindowsVersionNotSupported=VLC Updater needs Windows 11 24H2 or newer.%n%nPlease update Windows and run this setup again.
ExitSetupTitle=Cancel setup

[InstallDelete]
; Clean update: wipe the old program files first. Settings live in %LOCALAPPDATA%\VlcUpdater
; and VLC's config in %APPDATA%\vlc, so neither is touched by an update.
Type: filesandordirs; Name: "{app}\*"
; The Start menu entry was called "VLC Nightly Updater" before 7.0.0; remove it so there aren't two.
Type: files; Name: "{autoprograms}\VLC Nightly Updater.lnk"

[UninstallDelete]
; Uninstall removes everything: anything the app created next to itself, plus any Windows crash dumps it caused.
; (Settings, cache, temp files, the scheduled task and registry keys are removed in [Code] below.)
Type: filesandordirs; Name: "{app}"
Type: files; Name: "{localappdata}\CrashDumps\VlcUpdater.exe.*.dmp"

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
; Start Menu only. No desktop icon, no startup entry, no services. (The optional background check, off by default,
; creates one scheduled task from inside the app, and the uninstaller removes it.)
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExe}"

[Run]
Filename: "{app}\{#MyAppExe}"; Description: "Open {#MyAppName} now"; Flags: nowait postinstall skipifsilent
; Self-update: the running updater starts this setup with /SILENT /relaunch=1 and exits, so bring it back up.
Filename: "{app}\{#MyAppExe}"; Flags: nowait; Check: ShouldRelaunch

[Code]
const
  UninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{B3F1C2A4-7D5E-4A9B-9C21-5E8F0A6D1B77}_is1';
  NewVersion = '{#MyAppVersion}';

var
  Mode: Integer;      // 0 = fresh install, 1 = update, 2 = same version (reinstall), 3 = older than installed
  OldVersion: String;

function ShouldRelaunch(): Boolean;
begin
  Result := ExpandConstant('{param:relaunch|0}') = '1';
end;

function DetectMode(): Integer;
var
  PackedOld, PackedNew: Int64;
begin
  Result := 0;
  OldVersion := '';
  if not RegQueryStringValue(HKCU, UninstallKey, 'DisplayVersion', OldVersion) then
    Exit;

  Result := 1;
  if StrToVersion(OldVersion, PackedOld) and StrToVersion(NewVersion, PackedNew) then
  begin
    if ComparePackedVersion(PackedOld, PackedNew) = 0 then
      Result := 2
    else if ComparePackedVersion(PackedOld, PackedNew) > 0 then
      Result := 3;
  end;
end;

const
  Accent = $0088FF;      // VLC orange (BGR)
  MutedDark  = $B8B4B0;
  MutedLight = $565A60;

procedure StyleLabel(L: TNewStaticText; Size: Integer; Bold: Boolean; Color: TColor);
begin
  L.Font.Size := Size;
  if Bold then L.Font.Style := [fsBold] else L.Font.Style := [];
  L.Font.Color := Color;
end;

// Segoe UI Variable ships with Windows 11 (build 26100+ is the minimum here).
function UseVariableFont(): Boolean;
var
  V: TWindowsVersion;
begin
  GetWindowsVersionEx(V);
  Result := V.Build >= 26100;
end;

// Windows 11 task dialog before going back to an older version. Silent installs carry on.
function InitializeSetup(): Boolean;
begin
  Mode := DetectMode();
  Result := True;
  if Mode = 3 then
    Result := SuppressibleTaskDialogMsgBox('Install an older version?',
      'Version ' + OldVersion + ' is installed. This setup contains ' + NewVersion + '.',
      mbConfirmation, MB_YESNO, ['Install the older version', 'Keep the current version'], 0, IDYES) = IDYES;
end;

procedure InitializeWizard();
var
  Muted: TColor;
begin
  if IsDarkInstallMode() then Muted := MutedDark else Muted := MutedLight;

  // Typography: the Windows 11 UI font (Segoe UI Variable).
  if UseVariableFont() then
  begin
    WizardForm.Font.Name := 'Segoe UI Variable Text';
    WizardForm.WelcomeLabel1.Font.Name := 'Segoe UI Variable Display';
    WizardForm.FinishedHeadingLabel.Font.Name := 'Segoe UI Variable Display';
    WizardForm.PageNameLabel.Font.Name := 'Segoe UI Variable Display';
  end;

  // No banner: the welcome and finished text use the full width.
  WizardForm.WizardBitmapImage.Visible := False;
  WizardForm.WizardBitmapImage2.Visible := False;
  WizardForm.WelcomeLabel1.Left := ScaleX(36);
  WizardForm.WelcomeLabel2.Left := ScaleX(36);
  WizardForm.FinishedHeadingLabel.Left := ScaleX(36);
  WizardForm.FinishedLabel.Left := ScaleX(36);
  WizardForm.RunList.Left := ScaleX(36);
  WizardForm.WelcomeLabel1.Width := WizardForm.WelcomePage.Width - ScaleX(72);
  WizardForm.WelcomeLabel2.Width := WizardForm.WelcomeLabel1.Width;
  WizardForm.FinishedHeadingLabel.Width := WizardForm.WelcomeLabel1.Width;
  WizardForm.FinishedLabel.Width := WizardForm.WelcomeLabel1.Width;

  StyleLabel(WizardForm.WelcomeLabel1, 20, True, Accent);
  WizardForm.WelcomeLabel1.Height := ScaleY(40);
  WizardForm.WelcomeLabel2.Top := WizardForm.WelcomeLabel1.Top + WizardForm.WelcomeLabel1.Height + ScaleY(10);
  WizardForm.WelcomeLabel2.Height := WizardForm.WelcomePage.Height - WizardForm.WelcomeLabel2.Top - ScaleY(8);
  WizardForm.WelcomeLabel2.Font.Size := 10;
  WizardForm.WelcomeLabel2.Font.Color := Muted;

  StyleLabel(WizardForm.FinishedHeadingLabel, 20, True, Accent);
  WizardForm.FinishedHeadingLabel.Height := ScaleY(40);
  WizardForm.FinishedLabel.Top := WizardForm.FinishedHeadingLabel.Top + WizardForm.FinishedHeadingLabel.Height + ScaleY(10);
  WizardForm.FinishedLabel.Font.Size := 10;
  WizardForm.FinishedLabel.Font.Color := Muted;

  StyleLabel(WizardForm.PageNameLabel, 12, True, Accent);

  case Mode of
    0: begin
         WizardForm.WelcomeLabel1.Caption := 'Welcome to ' + '{#MyAppName}';
         WizardForm.WelcomeLabel2.Caption :=
           'Keeps your VLC nightly fresh with a single click.' + #13#10 + #13#10 +
           '    Only runs when you open it. Background update checks are off unless you turn them on.' + #13#10 + #13#10 +
           '    Installs just for you. No admin rights needed.' + #13#10 + #13#10 +
           '    Never touches your VLC settings.' + #13#10 + #13#10 +
           '    Built for {#MyArchLabel} Windows 11 24H2 or newer.' + #13#10 + #13#10 + #13#10 +
           'Setup takes a few seconds.';
       end;
    1: begin
         WizardForm.Caption := 'Update {#MyAppName}';
         WizardForm.WelcomeLabel1.Caption := 'Update available';
         WizardForm.WelcomeLabel2.Caption :=
           OldVersion + '   >   ' + NewVersion + #13#10 + #13#10 +
           'This replaces the old program files with the new ones. ' +
           'Your updater settings and your VLC configuration are kept exactly as they are.' + #13#10 + #13#10 +
           'It only takes a few seconds.';
       end;
    2: begin
         WizardForm.Caption := 'Reinstall {#MyAppName}';
         WizardForm.WelcomeLabel1.Caption := 'Reinstall';
         WizardForm.WelcomeLabel2.Caption :=
           'Version ' + OldVersion + ' is already installed.' + #13#10 + #13#10 +
           'This refreshes its program files. Your settings are kept.';
       end;
    3: begin
         WizardForm.Caption := 'Install an older version?';
         WizardForm.WelcomeLabel1.Caption := 'Install an older version?';
         WizardForm.WelcomeLabel2.Caption :=
           'Version ' + OldVersion + ' is installed, and this setup contains the older version ' +
           NewVersion + '.' + #13#10 + #13#10 +
           'Continuing will replace it. Your settings are kept.';
       end;
  end;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  case CurPageID of
    wpWelcome:
      case Mode of
        1: WizardForm.NextButton.Caption := 'Update';
        2: WizardForm.NextButton.Caption := 'Reinstall';
      else
        WizardForm.NextButton.Caption := 'Install';
      end;

    wpInstalling:
      begin
        if Mode = 0 then
        begin
          WizardForm.PageNameLabel.Caption := 'Installing';
          WizardForm.PageDescriptionLabel.Caption := 'Setting up {#MyAppName} {#MyAppVersion} for you.';
        end
        else
        begin
          WizardForm.PageNameLabel.Caption := 'Updating';
          WizardForm.PageDescriptionLabel.Caption := 'Swapping in {#MyAppName} {#MyAppVersion}.';
        end;
      end;

    wpFinished:
      begin
        if Mode = 0 then
        begin
          WizardForm.FinishedHeadingLabel.Caption := 'You''re all set';
          WizardForm.FinishedLabel.Caption :=
            '{#MyAppName} is installed. Find it in your Start menu whenever you want to update VLC.';
        end
        else
        begin
          WizardForm.FinishedHeadingLabel.Caption := 'Updated to ' + NewVersion;
          WizardForm.FinishedLabel.Caption := 'Your settings were kept. You''re good to go.';
        end;
      end;
  end;
end;

// ---------- icon cache ----------
// Explorer keeps the old icon in its icon cache. "ie4uinit -show" rebuilds that cache, and the shell change
// notification tells Explorer to redraw. Best effort: if an old icon still shows, restart Explorer or sign out.
const
  SHCNE_ASSOCCHANGED = $08000000;
  SHCNF_FLUSH = $1000;

procedure SHChangeNotify(EventId: Integer; Flags: Integer; Item1: UINT_PTR; Item2: UINT_PTR);
  external 'SHChangeNotify@shell32.dll stdcall';

procedure RefreshIconCache();
var
  Code: Integer;
begin
  Exec(ExpandConstant('{sys}\ie4uinit.exe'), '-show', '', SW_HIDE, ewWaitUntilTerminated, Code);
  SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_FLUSH, 0, 0);
end;

// ---------- one-time cleanup of the names used before the rename to "VLC Updater" ----------
// The old scheduled task and registry keys would otherwise point at an exe that no longer exists.
// (The app moves the old %LOCALAPPDATA%\VlcNightlyUpdater settings folder itself on first start.)
procedure RemoveLegacyNames();
var
  Code: Integer;
begin
  Exec(ExpandConstant('{sys}\schtasks.exe'), '/Delete /TN "VlcNightlyUpdater Background Check" /F', '', SW_HIDE, ewWaitUntilTerminated, Code);
  RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Classes\AppUserModelId\StrikerXR.VlcNightlyUpdater');
  RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Classes\vlcnightlyupdater');
  RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Notifications\Settings\StrikerXR.VlcNightlyUpdater');
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssInstall then RemoveLegacyNames();
  if CurStep = ssPostInstall then RefreshIconCache();
end;

// ---------- uninstall: remove every trace ----------
// Names below must match Services/BackgroundCheck.cs. Your VLC settings (%APPDATA%\vlc) are never touched.
const
  BgTaskName = 'VlcUpdater Background Check';
  BgAumid    = 'StrikerXR.VlcUpdater';

procedure RunHidden(const Exe, Params: String);
var
  Code: Integer;
begin
  Exec(Exe, Params, '', SW_HIDE, ewWaitUntilTerminated, Code);
end;

function InitializeUninstall(): Boolean;
begin
  // Remove the scheduled task first so nothing restarts the app, then close it so its files can be deleted.
  RunHidden(ExpandConstant('{sys}\schtasks.exe'), '/Delete /TN "' + BgTaskName + '" /F');
  RunHidden(ExpandConstant('{sys}\taskkill.exe'), '/F /IM {#MyAppExe}');
  Result := True;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
  begin
    RefreshIconCache();
    // Saved settings, cached VLC installers, state file
    DelTree(ExpandConstant('{localappdata}\VlcUpdater'), True, True, True);
    // Leftover self-update downloads
    DelTree(AddBackslash(GetEnv('TEMP')) + 'VlcUpdater', True, True, True);

    // Notification + click-to-open registration (only exists if background checks were ever turned on)
    RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Classes\AppUserModelId\' + BgAumid);
    RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Classes\vlcupdater');
    RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Notifications\Settings\' + BgAumid);
  end;
end;
