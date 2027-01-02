#if VER < 0x06060000
  #error SMT requires Inno Setup 6.6 or newer for the system theme.
#endif

#define TitleZh "群星联机工具箱"
#define TitleEn "Stellaris Multiplayer Toolkit"

[Setup]
AppId=StellarisMultiplayerToolkit
AppName={cm:ProductName}
AppVerName={cm:ProductName} {#SmtVersion}
AppVersion={#SmtVersion}
VersionInfoDescription=SMT · 群星联机工具箱安装程序
VersionInfoProductName=Stellaris Multiplayer Toolkit
AppPublisher=whystars
AppPublisherURL=https://github.com/whystars/StellarisMultiplayerToolkit
AppSupportURL=https://github.com/whystars/StellarisMultiplayerToolkit/issues
AppUpdatesURL=https://github.com/whystars/StellarisMultiplayerToolkit/releases
DefaultDirName={autopf}\SMT
DefaultGroupName={cm:ProductName}
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog
UsePreviousPrivileges=yes
UsePreviousAppDir=yes
UsePreviousTasks=yes
DisableDirPage=no
DisableWelcomePage=no
ShowLanguageDialog=yes
LanguageDetectionMethod=uilanguage
WizardImageFile=wizard.bmp
WizardSmallImageFile=wizard-small.bmp
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
WizardStyle=modern dynamic
DisableProgramGroupPage=yes
SetupIconFile=..\Desktop\Assets\smt.ico
UninstallDisplayIcon={app}\SMT.exe
OutputDir=..\artifacts\smt\installer
OutputBaseFilename=SMT-Setup-x64
Compression=lzma2
SolidCompression=yes
CloseApplications=yes
RestartApplications=no

[Languages]
; Vendored ChineseSimplified.isl, revision and license in THIRD-PARTY-NOTICES.txt.
Name: "zhCN"; MessagesFile: "zh-CN.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[LangOptions]
zhCN.DialogFontName=Microsoft YaHei UI
zhCN.DialogFontSize=9
zhCN.WelcomeFontName=Microsoft YaHei UI
zhCN.WelcomeFontSize=14

[Messages]
; Inno asks for the install scope before it can resolve the localized AppName.
zhCN.PrivilegesRequiredOverrideTitle=选择安装范围
zhCN.PrivilegesRequiredOverrideInstruction=为谁安装{#TitleZh}？
zhCN.PrivilegesRequiredOverrideText1=为所有用户安装需要管理员权限。
zhCN.PrivilegesRequiredOverrideText2=仅为当前用户安装无需管理员权限。
en.PrivilegesRequiredOverrideInstruction=Who can use SMT?
en.PrivilegesRequiredOverrideText1=Installing {#TitleEn} for all users requires administrator privileges. You can also install just for yourself.
en.PrivilegesRequiredOverrideText2=You can install just for yourself or for all users. Installing for all users requires administrator privileges.

zhCN.SelectTasksLabel2=开始菜单中会自动添加[name]。如需从桌面启动，请勾选下方选项。
zhCN.ErrorCreatingDir=无法创建目录：%n%1%n%n请选择可写的安装位置，并检查是否有同名文件
zhCN.ConfirmUninstall=要卸载 %1 吗？本机的个人设置、历史和备份会保留。
en.ConfirmUninstall=Uninstall %1? Your personal settings, history and backups will be kept.

[CustomMessages]
zhCN.ProductName={#TitleZh}
en.ProductName={#TitleEn}
zhCN.StartToolkit=立即启动群星联机工具箱(&S)
en.StartToolkit=&Launch Stellaris Multiplayer Toolkit
zhCN.RuntimePrompt=需要 .NET 10 桌面运行时 (x64)。是否打开微软官方下载页？安装运行时后，请重新运行此安装包。
en.RuntimePrompt=SMT requires .NET 10 Desktop Runtime (x64). Open the Microsoft download page? Run Setup again after installing the runtime.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked

[Files]
Source: "..\artifacts\smt\app\SMT.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\artifacts\smt\app\SMTLauncher.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "installed.mode"; DestDir: "{app}"; Flags: ignoreversion
Source: "installed.mode"; DestDir: "{app}"; DestName: "machine.mode"; Flags: ignoreversion; Check: IsAdminInstallMode
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\THIRD-PARTY-NOTICES.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{code:ShortcutName|menu}"; Filename: "{app}\SMTLauncher.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\{code:ShortcutName|desktop}"; Filename: "{app}\SMTLauncher.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\SMTLauncher.exe"; WorkingDir: "{app}"; Description: "{cm:StartToolkit}"; Flags: nowait postinstall skipifsilent runasoriginaluser

[Code]
// Keep this install's existing link when the wizard switches languages.
function ShortcutName(Location: String): String;
var Folder, Other, LinkPath, Target: String;
    Shell, Parent, Item, Link: Variant;
begin
  Result := CustomMessage('ProductName');
  if Location = 'desktop' then Folder := ExpandConstant('{autodesktop}\')
  else Folder := ExpandConstant('{autoprograms}\');
  if Result = '{#TitleZh}' then Other := '{#TitleEn}' else Other := '{#TitleZh}';
  LinkPath := Folder + Other + '.lnk';
  if not FileExists(LinkPath) then Exit;
  try
    // WScript.Shell can return an empty target for names outside the system code page.
    Shell := CreateOleObject('Shell.Application');
    Parent := Shell.NameSpace(Folder);
    Item := Parent.ParseName(Other + '.lnk');
    Link := Item.GetLink;
    Target := Link.Path;
    if CompareText(Target, ExpandConstant('{app}\SMTLauncher.exe')) = 0 then
      Result := Other;
  except
    Log('Could not inspect previous shortcut. Using the selected language.');
  end;
end;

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
  if RuntimeAt(ExpandConstant('{commonpf64}\dotnet')) then begin Result := True; Exit; end;
  if IsAdminInstallMode then begin Result := False; Exit; end;
  Root := RuntimeRoot(1);
  if RuntimeAt(Root) then begin Result := True; Exit; end;
  Result := RuntimeAt(ExpandConstant('{localappdata}\Microsoft\dotnet'));
end;

function InitializeSetup(): Boolean;
var Code: Integer;
begin
  Result := HasDesktopRuntime();
  if not Result and not WizardSilent() then begin
    if MsgBox(CustomMessage('RuntimePrompt'),mbConfirmation,MB_YESNO) = IDYES then
      ShellExec('open', 'https://dotnet.microsoft.com/download/dotnet/10.0', '', '', SW_SHOWNORMAL, ewNoWait, Code);
  end;
end;
