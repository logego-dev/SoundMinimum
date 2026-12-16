#ifndef Mode
  #define Mode "standalone"
#endif

#define MyAppName "Sound Minimum"
#define MyAppVersion "3.0.0"
#define MyAppPublisher "logego-dev"
#define MyAppURL "https://github.com/logego-dev/SoundMinimum"
#define MyAppExeName "SoundMinimum.exe"
#define MyAppId "{B4E8D2A1-6C9F-4F3B-9E2A-7D5C8A1F3E01}"

#if Mode == "standalone"
  #define SourceDir "..\publish\standalone"
  #define OutBaseName "SoundMinimum-v3.0.0-win-x64-setup-standalone"
  #define ModeTag "Standalone (без .NET)"
#elif Mode == "standard"
  #define SourceDir "..\publish\portable"
  #define OutBaseName "SoundMinimum-v3.0.0-win-x64-setup-standard"
  #define ModeTag "Обычный (требует .NET 8)"
#elif Mode == "auto"
  #define SourceDir "..\publish\portable"
  #define OutBaseName "SoundMinimum-v3.0.0-win-x64-setup-auto"
  #define ModeTag "Авто (сам установит .NET 8 при необходимости)"
#else
  #error "Unknown Mode. Use standalone, standard, or auto."
#endif

[Setup]
AppId={{#MyAppId}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} v{#MyAppVersion} — {#ModeTag}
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
OutputDir=..\publish\installers
OutputBaseFilename={#OutBaseName}

[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Dirs]
Name: "{app}"; Permissions: users-modify

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\SoundMinimum.ico"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\SoundMinimum.ico"; Tasks: desktopicon

[Run]
#if Mode == "auto"
Filename: "{tmp}\windowsdesktop-runtime-8-win-x64.exe"; Parameters: "/install /quiet /norestart"; StatusMsg: "Установка .NET 8 Desktop Runtime (x64)..."; Flags: waituntilterminated; Check: NeedsDotNetInstall
#endif
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[Code]
var
  UpgradeDetected: Boolean;
#if Mode == "auto"
  DownloadPage: TDownloadWizardPage;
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
  Result := DotNetMissing and FileExists(ExpandConstant('{tmp}\windowsdesktop-runtime-8-win-x64.exe'));
end;

function OnDownloadProgress(const Url, FileName: String; const Progress, ProgressMax: Int64): Boolean;
begin
  Result := True;
end;
#endif

procedure InitializeWizard();
begin
  UpgradeDetected := IsUpgrade();

#if Mode == "auto"
  DotNetMissing := not IsDotNet8DesktopInstalled();
  DownloadPage := CreateDownloadPage(SetupMessage(msgWizardPreparing), SetupMessage(msgPreparingDesc), @OnDownloadProgress);
#endif

  if UpgradeDetected then
  begin
    WizardForm.WelcomeLabel2.Caption :=
      'Обнаружена установленная версия Sound Minimum.' + #13#10 +
      'Программа будет обновлена до версии {#MyAppVersion} в ту же папку.' + #13#10#13#10 +
      'Все ваши профили, настройки, избранное и локальный кэш будут сохранены.' + #13#10#13#10 +
      WizardForm.WelcomeLabel2.Caption;
  end;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;

#if Mode == "standard"
  if (CurPageID = wpWelcome) and (not IsDotNet8DesktopInstalled()) then
  begin
    if MsgBox(
      'На этом ПК не обнаружен .NET 8 Desktop Runtime (x64), необходимый для обычной версии.' + #13#10#13#10 +
      'Рекомендуется использовать установщик Auto (скачает .NET 8 автоматически) или Standalone (всё включено).' + #13#10#13#10 +
      'Продолжить установку всё равно?',
      mbConfirmation, MB_YESNO) = IDNO then
    begin
      Result := False;
      Exit;
    end;
  end;
#endif

#if Mode == "auto"
  if (CurPageID = wpReady) and DotNetMissing then
  begin
    DownloadPage.Clear;
    DownloadPage.Add('https://aka.ms/dotnet/8.0/windowsdesktop-runtime-win-x64.exe', 'windowsdesktop-runtime-8-win-x64.exe', '');
    DownloadPage.Show;
    try
      try
        DownloadPage.Download;
      except
        if DownloadPage.AbortedByUser then
          Log('Download aborted by user.')
        else
          SuppressibleMsgBox(AddPeriod(GetExceptionMessage), mbCriticalError, MB_OK, IDOK);
        Result := False;
      end;
    finally
      DownloadPage.Hide;
    end;
  end;
#endif
end;
