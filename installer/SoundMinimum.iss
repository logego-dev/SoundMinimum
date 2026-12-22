#ifndef Mode
  #define Mode "standalone"
#endif

#define MyAppName "Sound Minimum"
#define MyAppVersion "3.2.1"
#define MyAppPublisher "logego-dev"
#define MyAppURL "https://github.com/logego-dev/SoundMinimum"
#define MyAppExeName "SoundMinimum.exe"
#define MyAppId "{B4E8D2A1-6C9F-4F3B-9E2A-7D5C8A1F3E01}"

#if Mode == "standalone"
  #define SourceDir "..\publish\standalone"
  #define OutBaseName "SoundMinimum-v3.2.1-win-x64-setup-standalone"
  #define ModeTag "Standalone"
#elif Mode == "standard"
  #define SourceDir "..\publish\portable"
  #define OutBaseName "SoundMinimum-v3.2.1-win-x64-setup-standard"
  #define ModeTag "Standard"
#elif Mode == "auto"
  #define SourceDir "..\publish\portable"
  #define OutBaseName "SoundMinimum-v3.2.1-win-x64-setup-auto"
  #define ModeTag "Auto"
#else
  #error "Unknown Mode. Use standalone, standard, or auto."
#endif

[Setup]
AppId={{#MyAppId}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} v{#MyAppVersion} ({#ModeTag})
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}/releases
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
UsePreviousAppDir=yes
UsePreviousGroup=yes
UsePreviousTasks=yes
CloseApplications=yes
CloseApplicationsFilter={#MyAppExeName}
RestartApplications=no
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
SetupIconFile=..\SoundMinimum.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2/fast
SolidCompression=no
WizardStyle=modern
ShowLanguageDialog=yes
OutputDir=..\publish\installers
OutputBaseFilename={#OutBaseName}

[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
russian.InstallingDotNet=Установка .NET 8 Desktop Runtime (x64)...
english.InstallingDotNet=Installing .NET 8 Desktop Runtime (x64)...
russian.UpgradeNotice=Обнаружена установленная версия Sound Minimum.%nСтарые файлы программы будут аккуратно удалены и заменены на версию 3.2.1.%n%nВсе ваши проекты, профили, настройки, избранное и локальный кэш будут сохранены.
english.UpgradeNotice=An existing installation of Sound Minimum was detected.%nOld program files will be cleanly removed and replaced with v3.2.1.%n%nAll your projects, profiles, settings, favorites, and local media cache will be preserved.
russian.DotNetMissingWarning=На этом ПК не обнаружен .NET 8 Desktop Runtime (x64), необходимый для обычной версии.%n%nРекомендуется использовать установщик Auto (включает .NET 8) или Standalone (всё включено).%n%nПродолжить установку всё равно?
english.DotNetMissingWarning=.NET 8 Desktop Runtime (x64) was not detected on this PC and is required for the Standard edition.%n%nWe recommend using the Auto installer (bundles .NET 8) or Standalone (all-in-one).%n%nContinue installation anyway?

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Dirs]
Name: "{app}"; Permissions: users-modify

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
#if Mode == "auto"
Source: "..\publish\prereqs\windowsdesktop-runtime-8-win-x64.exe"; DestDir: "{tmp}"; Flags: deleteafterinstall; Check: NeedsDotNetInstall
#endif

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\SoundMinimum.ico"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\SoundMinimum.ico"; Tasks: desktopicon

[Run]
#if Mode == "auto"
Filename: "{tmp}\windowsdesktop-runtime-8-win-x64.exe"; Parameters: "/install /quiet /norestart"; StatusMsg: "{cm:InstallingDotNet}"; Flags: waituntilterminated; Check: NeedsDotNetInstall
#endif
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[Code]
var
  UpgradeDetected: Boolean;
#if Mode == "auto"
  DotNetMissing: Boolean;
#endif

function IsUpgrade(): Boolean;
var
  UninstallKey: String;
begin
  UninstallKey := 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{#MyAppId}_is1';
  Result := RegKeyExists(HKCU, UninstallKey) or RegKeyExists(HKLM, UninstallKey);
  if (not Result) and IsWin64 then
    Result := RegKeyExists(HKLM64, UninstallKey);
end;

function IsDotNet8DesktopInstalled(): Boolean;
var
  Names: TArrayOfString;
  I: Integer;
  FindRec: TFindRec;
  RegPath: String;
begin
  Result := False;
  RegPath := 'SOFTWARE\dotnet\Setup\InstalledVersions\x64\sharedfx\Microsoft.WindowsDesktop.App';

  if IsWin64 then
  begin
    if RegGetValueNames(HKLM64, RegPath, Names) then
    begin
      for I := 0 to GetArrayLength(Names) - 1 do
      begin
        if Copy(Names[I], 1, 2) = '8.' then
        begin
          Result := True;
          Exit;
        end;
      end;
    end;
  end;

  if RegGetValueNames(HKLM, RegPath, Names) then
  begin
    for I := 0 to GetArrayLength(Names) - 1 do
    begin
      if Copy(Names[I], 1, 2) = '8.' then
      begin
        Result := True;
        Exit;
      end;
    end;
  end;

  if FindFirst(ExpandConstant('{commonpf64}\dotnet\shared\Microsoft.WindowsDesktop.App\8.*'), FindRec) then
  begin
    Result := True;
    FindClose(FindRec);
  end;
end;

#if Mode == "auto"
function NeedsDotNetInstall(): Boolean;
begin
  Result := DotNetMissing;
end;
#endif

procedure InitializeWizard();
begin
  UpgradeDetected := IsUpgrade();

#if Mode == "auto"
  DotNetMissing := not IsDotNet8DesktopInstalled();
#endif

  if UpgradeDetected then
  begin
    WizardForm.WelcomeLabel2.Caption :=
      CustomMessage('UpgradeNotice') + #13#10#13#10 +
      WizardForm.WelcomeLabel2.Caption;
  end;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;

#if Mode == "standard"
  if (CurPageID = wpWelcome) and (not IsDotNet8DesktopInstalled()) then
  begin
    if MsgBox(CustomMessage('DotNetMissingWarning'), mbConfirmation, MB_YESNO) = IDNO then
    begin
      Result := False;
      Exit;
    end;
  end;
#endif
end;

function IsPreservedDir(Name: String): Boolean;
var
  Lower: String;
begin
  Lower := LowerCase(Name);
  Result := (Lower = '.') or (Lower = '..') or
            (Lower = 'cache') or (Lower = 'projects') or (Lower = 'backups');
end;

function IsPreservedFile(Name: String): Boolean;
var
  Lower, Ext: String;
begin
  Lower := LowerCase(Name);
  Ext := LowerCase(ExtractFileExt(Name));
  Result := (Lower = 'master.json') or
            (Lower = 'favorites.json') or
            (Copy(Lower, 1, 5) = 'unins') or
            (Ext = '.smproj') or
            (Ext = '.smpack') or
            (Ext = '.smproject');
end;

procedure CleanOldAppFiles(AppDir: String);
var
  FindRec: TFindRec;
  BaseDir, FullPath: String;
begin
  if not DirExists(AppDir) then Exit;
  BaseDir := AddBackslash(AppDir);
  if (not UpgradeDetected) and (not FileExists(BaseDir + '{#MyAppExeName}')) then Exit;

  if FindFirst(BaseDir + '*', FindRec) then
  begin
    try
      repeat
        FullPath := BaseDir + FindRec.Name;
        if (FindRec.Attributes and FILE_ATTRIBUTE_DIRECTORY) <> 0 then
        begin
          if not IsPreservedDir(FindRec.Name) then
            DelTree(FullPath, True, True, True);
        end
        else
        begin
          if not IsPreservedFile(FindRec.Name) then
            DeleteFile(FullPath);
        end;
      until not FindNext(FindRec);
    finally
      FindClose(FindRec);
    end;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  MasterJsonPath: String;
begin
  if CurStep = ssInstall then
  begin
    CleanOldAppFiles(ExpandConstant('{app}'));
  end
  else if CurStep = ssPostInstall then
  begin
    MasterJsonPath := ExpandConstant('{app}\master.json');
    if (not FileExists(MasterJsonPath)) and (ActiveLanguage() = 'english') then
    begin
      SaveStringToFile(MasterJsonPath, '{"Language": "en"}', False);
    end;
  end;
end;
