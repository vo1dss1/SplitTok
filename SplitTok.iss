#define AppName "SplitTok Studio"
#define AppVersion "1.5.0"

[Setup]
AppId={{6BBCC00B-AB94-4D05-B963-FC1E2A95AC42}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=SplitTok
DefaultDirName={localappdata}\Programs\SplitTok
DefaultGroupName=SplitTok Studio
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=commandline
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir=build
OutputBaseFilename=SplitTok-Engine
SetupIconFile=SplitTok.ico
UninstallDisplayIcon={app}\SplitTok.exe
WizardStyle=modern dark includetitlebar hidebevels
WizardSizePercent=130,125
DisableWelcomePage=no
WizardImageFile=WizardHero.png
WizardSmallImageFile=WizardSmall.png
Compression=lzma2
SolidCompression=yes
CloseApplications=no
RestartApplications=no
DisableProgramGroupPage=yes
DisableDirPage=no
CreateAppDir=yes

[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Messages]
russian.WelcomeLabel1=Добро пожаловать в SplitTok Studio
russian.WelcomeLabel2=Установите SplitTok Studio для монтажа вертикальных видео.%n%nВ приложении доступны разделённый экран, субтитры, шаблоны и рекламные блоки.%n%nНажмите «Далее», чтобы начать.
russian.FinishedHeadingLabel=SplitTok Studio готов к работе
russian.FinishedLabel=Установка завершена. Вы можете запустить SplitTok Studio прямо сейчас.
english.WelcomeLabel1=Welcome to SplitTok Studio
english.WelcomeLabel2=Install SplitTok Studio to edit vertical videos.%n%nCreate split-screen videos with captions, templates and advertising blocks.%n%nSelect Next to continue.
english.FinishedHeadingLabel=SplitTok Studio is ready
english.FinishedLabel=Installation is complete. You can launch SplitTok Studio now.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "SplitTok.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "SplitTok.exe.config"; DestDir: "{app}"; Flags: ignoreversion
Source: "Theme.xaml"; DestDir: "{app}"; Flags: ignoreversion
Source: "tools\*"; DestDir: "{app}\tools"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\SplitTok Studio"; Filename: "{app}\SplitTok.exe"; WorkingDir: "{app}"
Name: "{group}\{cm:UninstallProgram,SplitTok Studio}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\SplitTok Studio"; Filename: "{app}\SplitTok.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\SplitTok.exe"; Description: "{cm:LaunchProgram,SplitTok Studio}"; Flags: nowait postinstall skipifsilent

; Projects, media, settings and FFmpeg are kept in the user's LocalAppData\SplitTok folder.

[Code]
var
  LastProgress: Integer;

procedure CurInstallProgressChanged(CurProgress, MaxProgress: Integer);
var
  Percent: Integer;
  ProgressFile: String;
begin
  ProgressFile := ExpandConstant('{param:ProgressFile|}');
  if (ProgressFile = '') or (MaxProgress <= 0) then Exit;
  Percent := (CurProgress * 100) div MaxProgress;
  if Percent <> LastProgress then begin
    LastProgress := Percent;
    SaveStringToFile(ProgressFile, IntToStr(Percent), False);
  end;
end;
