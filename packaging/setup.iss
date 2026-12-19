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
CloseApplications=no

[Files]
Source: "..\artifacts\lite\StellarisConcord.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "installed.mode"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\THIRD-PARTY-NOTICES.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\群星同调院"; Filename: "{app}\StellarisConcord.exe"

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
function HasDesktopRuntime(): Boolean;
var Versions: TArrayOfString;
    I: Integer;
begin
  Result := False;
  if RegGetValueNames(HKLM32, 'SOFTWARE\dotnet\Setup\InstalledVersions\x64\sharedfx\Microsoft.WindowsDesktop.App', Versions) then
    for I := 0 to GetArrayLength(Versions)-1 do
      if (Pos('10.0.', Versions[I]) = 1) and (Pos('-',Versions[I]) = 0) then begin
        Result := True;
        Exit;
      end;
end;

function InitializeSetup(): Boolean;
var Code: Integer;
begin
  Result := HasDesktopRuntime();
  if not Result and not WizardSilent() then begin
    if MsgBox('未检测到 .NET 10 桌面运行时（x64）。是否打开微软下载页？安装运行时后请重新运行本安装包，或直接使用自带运行时的便携完整版。',mbConfirmation,MB_YESNO) = IDYES then
      ShellExec('open', 'https://dotnet.microsoft.com/download/dotnet/10.0', '', '', SW_SHOWNORMAL, ewNoWait, Code);
  end;
end;
