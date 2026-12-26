[Setup]
AppId=StellarisConcord
AppName=群星同调院
AppVersion={#ConcordVersion}
AppPublisher=Stellaris Concord
DefaultDirName={localappdata}\Programs\StellarisConcord
DefaultGroupName=群星同调院
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
WizardStyle=modern
DisableProgramGroupPage=yes
SetupIconFile=..\Desktop\Assets\concord.ico
UninstallDisplayIcon={app}\StellarisConcord.exe
OutputDir=..\artifacts\installer
OutputBaseFilename=StellarisConcord-Setup-x64
Compression=lzma2
SolidCompression=yes
CloseApplications=force
RestartApplications=no

[Files]
Source: "..\artifacts\app\StellarisConcord.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\artifacts\app\StellarisConcordLauncher.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "installed.mode"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\THIRD-PARTY-NOTICES.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\群星同调院"; Filename: "{app}\StellarisConcordLauncher.exe"

[Messages]
SetupWindowTitle=安装 %1
ButtonBack=上一步(&B)
ButtonNext=下一步(&N)
ButtonCancel=取消
ButtonInstall=安装(&I)
ButtonFinish=完成(&F)
SelectDirLabel3=安装程序将把 [name] 安装到下列文件夹。
WizardSelectDir=选择安装位置
WizardReady=准备安装
ReadyLabel1=准备将 [name] 安装到你的电脑。
ReadyLabel2a=点击“安装”继续，或点击“上一步”修改设置。
WizardInstalling=正在安装
FinishedHeadingLabel=[name] 安装完成
FinishedLabelNoIcons=已安装 [name]。
FinishedLabel=已安装 [name]，可从开始菜单打开。

[Code]
function RuntimeAt(Root: String): Boolean;
var FindRec: TFindRec;
    Pattern: String;
begin
  Result := False;
  if Root = '' then Exit;
  Pattern := AddBackslash(Root) + 'shared\Microsoft.WindowsDesktop.App\*';
  if FindFirst(Pattern, FindRec) then begin
    try
      repeat
        if ((FindRec.Attributes and FILE_ATTRIBUTE_DIRECTORY) <> 0) and
           (Copy(FindRec.Name, 1, 5) = '10.0.') and (Pos('-', FindRec.Name) = 0) then begin
          Result := True;
          Exit;
        end;
      until not FindNext(FindRec);
    finally
      FindClose(FindRec);
    end;
  end;
end;

function RuntimeRoot(Hive: Integer): String;
begin
  Result := '';
  if Hive = 0 then
    RegQueryStringValue(HKLM64, 'SOFTWARE\dotnet\Setup\InstalledVersions\x64\sharedhost', 'Path', Result)
  else
    RegQueryStringValue(HKCU64, 'SOFTWARE\dotnet\Setup\InstalledVersions\x64\sharedhost', 'Path', Result);
end;

function HasDesktopRuntime(): Boolean;
var Root: String;
begin
  Root := RuntimeRoot(0);
  if RuntimeAt(Root) then begin Result := True; Exit; end;
  Root := RuntimeRoot(1);
  if RuntimeAt(Root) then begin Result := True; Exit; end;
  if RuntimeAt(ExpandConstant('{autopf}\dotnet')) then begin Result := True; Exit; end;
  Result := RuntimeAt(ExpandConstant('{localappdata}\Microsoft\dotnet'));
end;

function InitializeSetup(): Boolean;
var Code: Integer;
begin
  Result := HasDesktopRuntime();
  if not Result and not WizardSilent() then begin
    if MsgBox('未检测到 .NET 10 Desktop Runtime（x64）。它不会随本应用安装。是否打开微软官方下载页？安装完成后请重新运行安装包。',mbConfirmation,MB_YESNO) = IDYES then
      ShellExec('open', 'https://dotnet.microsoft.com/download/dotnet/10.0', '', '', SW_SHOWNORMAL, ewNoWait, Code);
  end;
end;
