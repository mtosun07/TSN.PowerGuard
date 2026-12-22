; Setup script of TSN PowerGuard for Inno Setup 6.
;
; Build the solution in the Release configuration first, then compile this
; script:
;
;   dotnet build TSN.PowerGuard.sln -c Release
;   iscc installer\TSN.PowerGuard.iss
;
; The setup file is written to installer\Output.

#define AppName "TSN PowerGuard"
#define AppPublisher "Mustafa Tosun"
#define AppExe "TSN.PowerGuard.exe"
#define ServiceExe "TSN.PowerGuard.Service.exe"
#define ServiceName "TSN.PowerGuard"
#define DataFolder "TSN.PowerGuard"
#define AppGuid "{FFF1F977-DEF0-461C-8B98-13A99B4D82D4}"
#define AppUrl "https://github.com/mtosun07/TSN.PowerGuard"

#ifndef Configuration
  #define Configuration "Release"
#endif

#define AppBin "..\src\TSN.PowerGuard\bin\" + Configuration + "\net48"
#define ServiceBin "..\src\TSN.PowerGuard.Service\bin\" + Configuration + "\net48"

#define Major
#define Minor
#define Revision
#define Build
#expr GetVersionComponents(AppBin + "\" + AppExe, Major, Minor, Revision, Build)
#define AppVersion Str(Major) + "." + Str(Minor) + "." + Str(Revision)

[Setup]
AppId={{#AppGuid}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppUrl}
AppSupportURL={#AppUrl}/issues
AppUpdatesURL={#AppUrl}/releases
AppCopyright=Copyright (c) 2026 {#AppPublisher} (www.mustafatosun.net)
VersionInfoVersion={#AppVersion}
VersionInfoCompany={#AppPublisher}
VersionInfoProductName={#AppName}
VersionInfoDescription={#AppName} Setup
DefaultDirName={autopf}\{#AppName}
DisableDirPage=yes
UsePreviousAppDir=no
DisableProgramGroupPage=yes
UninstallDisplayName={#AppName}
UninstallDisplayIcon={app}\{#AppExe}
PrivilegesRequired=admin
MinVersion=6.1sp1
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=no
RestartApplications=no
SetupIconFile=..\src\TSN.PowerGuard\Resources\App.ico
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
OutputDir=Output
OutputBaseFilename=TSN.PowerGuard-{#AppVersion}-Setup

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"; LicenseFile: "VersionTerms.txt"
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"; LicenseFile: "VersionTerms.tr.txt"

[CustomMessages]
en.NetFrameworkMissing={#AppName} requires .NET Framework 4.8, which is not installed on this computer.%n%nOpen the download page now?
tr.NetFrameworkMissing={#AppName} için .NET Framework 4.8 gerekir; bu bilgisayarda kurulu değil.%n%nİndirme sayfası şimdi açılsın mı?
en.ServiceDescription=Watches mains-powered devices for power outages (shutting the computer down before the UPS battery runs out) and optionally monitors internet access across priority networks.
tr.ServiceDescription=Elektrik kesintisi için tanımlı cihazları izleyerek UPS aküsü bitmeden bilgisayarı güvenli kapatır ve isteğe bağlı olarak internet erişimini ağ listesinde izler.
en.ServiceFailed=The {#AppName} service could not be registered or started (code %1). The computer is not protected until the service runs.
tr.ServiceFailed={#AppName} hizmeti kaydedilemedi veya başlatılamadı (kod %1). Hizmet çalışana kadar bilgisayar korunmaz.
en.ServiceStillRunning=The {#AppName} service could not be stopped, so its files cannot be replaced.%n%nRestart the computer and run this setup again. The installed version has not been changed.
tr.ServiceStillRunning={#AppName} hizmeti durdurulamadı; bu yüzden dosyaları değiştirilemiyor.%n%nBilgisayar yeniden başlatılıp bu kurulum tekrar çalıştırılmalıdır. Kurulu sürümde değişiklik yapılmadı.
en.ServiceFileInUse=The {#AppName} service has stopped, but another program keeps its file open, so the file cannot be replaced:%n%n%1%n%nClose that program, or restart the computer, and run this setup again. The installed version has not been changed.
tr.ServiceFileInUse={#AppName} hizmeti durdu; ancak dosyasını başka bir program açık tuttuğu için dosya değiştirilemiyor:%n%n%1%n%nO program kapatılmalı veya bilgisayar yeniden başlatılmalı, ardından bu kurulum tekrar çalıştırılmalıdır. Kurulu sürümde değişiklik yapılmadı.
en.ProgramFolderFixed={#AppName} can be installed only in %1, because its service runs with full rights and its files must be protected from other users. Run the setup without /DIR.
tr.ProgramFolderFixed={#AppName} yalnızca %1 klasörüne kurulabilir; hizmeti tam yetkiyle çalıştığı için dosyaları diğer kullanıcılardan korunmalıdır. Kurulum /DIR olmadan çalıştırılmalıdır.
en.ProgramFolderMoved={#AppName} is now installed in %1. The earlier program folder is no longer used and can be deleted:%n%n%2%n%nLanguage files that you added there must be copied to the lang folder of the new place first.
tr.ProgramFolderMoved={#AppName} artık %1 klasöründe kurulu. Önceki program klasörü kullanılmıyor ve silinebilir:%n%n%2%n%nOraya eklenmiş dil dosyaları varsa önce yeni yerdeki lang klasörüne kopyalanmalıdır.
en.RemoveData=Remove the settings and the event log as well?%n%nChoose No to keep them for a later installation.
tr.RemoveData=Ayarlar ve olay günlüğü de silinsin mi?%n%nSonraki bir kurulumda kullanılmak üzere saklanmaları için Hayır seçilir.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Dirs]
Name: "{commonappdata}\{#DataFolder}"; Flags: uninsneveruninstall

[Files]
Source: "{#AppBin}\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#AppBin}\{#AppExe}.config"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#AppBin}\TSN.PowerGuard.Core.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#ServiceBin}\{#ServiceExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#ServiceBin}\{#ServiceExe}.config"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#AppBin}\lang\*.json"; DestDir: "{app}\lang"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "VersionTerms.txt"; DestDir: "{app}"; DestName: "TERMS.txt"; Flags: ignoreversion
Source: "VersionTerms.tr.txt"; DestDir: "{app}"; DestName: "TERMS.tr.txt"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
Root: HKLM; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "{#AppName}"; ValueData: """{app}\{#AppExe}"" --tray"; Flags: uninsdeletevalue

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent runasoriginaluser

#include "DataFolder.iss"

[Code]
const
  NetFramework48Release = 528040;
  NetFrameworkPage = 'https://dotnet.microsoft.com/download/dotnet-framework/net48';
  ServiceAlreadyRunning = 1056;
  ServiceNotFound = 1060;
  ServiceNotRunning = 1062;
  ServiceStopChecks = 60;
  ServiceStopDelay = 500;
  UninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{#AppGuid}_is1';

var
  PreviousFolder: String;
  IsServiceStopped: Boolean;

function HasCmdParam(const Name: String): Boolean;
var
  I: Integer;
begin
  Result := False;
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), Name) = 0 then
    begin
      Result := True;
      Exit;
    end;
end;

function RunHidden(const FileName, Parameters: String): Integer;
var
  ResultCode: Integer;
begin
  if Exec(FileName, Parameters, '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
    Result := ResultCode
  else
    Result := -1;
end;

function ServiceExists: Boolean;
begin
  Result := RunHidden(ExpandConstant('{sys}\sc.exe'), 'query {#ServiceName}') = 0;
end;

procedure StopService;
begin
  IsServiceStopped := ServiceExists;
  if IsServiceStopped then
    RunHidden(ExpandConstant('{sys}\net.exe'), 'stop {#ServiceName}');
end;

function StartService: Integer;
begin
  IsServiceStopped := False;
  Result := RunHidden(ExpandConstant('{sys}\sc.exe'), 'start {#ServiceName} /reopen');
  if Result = ServiceAlreadyRunning then
    Result := 0;
end;

function IsInUse(const FileName: String): Boolean;
var
  Stream: TFileStream;
begin
  Result := False;
  if not FileExists(FileName) then
    Exit;
  try
    Stream := TFileStream.Create(FileName, fmOpenReadWrite or fmShareExclusive);
    Stream.Free;
  except
    Result := True;
  end;
end;

function WaitForServiceExit: Boolean;
var
  I: Integer;
begin
  I := 0;
  while (IsInUse(ExpandConstant('{app}\{#ServiceExe}')) or ((PreviousFolder <> '') and IsInUse(PreviousFolder + '\{#ServiceExe}'))) and (I < ServiceStopChecks) do
  begin
    Sleep(ServiceStopDelay);
    I := I + 1;
  end;
  Result := I < ServiceStopChecks;
end;

function DescribeBlockedService: String;
var
  ResultCode: Integer;
  FileName: String;
begin
  Result := CustomMessage('ServiceStillRunning');
  ResultCode := RunHidden(ExpandConstant('{sys}\sc.exe'), 'stop {#ServiceName}');
  if (ResultCode <> ServiceNotRunning) and (ResultCode <> ServiceNotFound) then
    Exit;
  FileName := ExpandConstant('{app}\{#ServiceExe}');
  if not IsInUse(FileName) and (PreviousFolder <> '') then
    FileName := PreviousFolder + '\{#ServiceExe}';
  Result := FmtMessage(CustomMessage('ServiceFileInUse'), [FileName]);
end;

procedure CloseApplication;
begin
  RunHidden(ExpandConstant('{sys}\taskkill.exe'), '/F /IM {#AppExe}');
  Sleep(500);
end;

function RegisterService: Integer;
var
  Sc, Action, Options: String;
begin
  Sc := ExpandConstant('{sys}\sc.exe');
  Options := ' binPath= "\"' + ExpandConstant('{app}\{#ServiceExe}') + '\"" start= auto obj= LocalSystem DisplayName= "{#AppName}"';
  if ServiceExists then
    Action := 'config'
  else
    Action := 'create';
  Result := RunHidden(Sc, Action + ' {#ServiceName}' + Options);
  if Result <> 0 then
    Exit;
  RunHidden(Sc, 'description {#ServiceName} "' + CustomMessage('ServiceDescription') + '"');
  RunHidden(Sc, 'failure {#ServiceName} reset= 86400 actions= restart/60000/restart/60000/restart/300000');
  Result := StartService;
end;

function InitializeSetup: Boolean;
var
  Release: Cardinal;
  ErrorCode: Integer;
begin
  Result := RegQueryDWordValue(HKLM, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', Release) and (Release >= NetFramework48Release);
  if not Result then
    if SuppressibleMsgBox(CustomMessage('NetFrameworkMissing'), mbError, MB_YESNO, IDNO) = IDYES then
      ShellExecAsOriginalUser('open', NetFrameworkPage, '', '', SW_SHOWNORMAL, ewNoWait, ErrorCode);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ProgramFolder: String;
begin
  ProgramFolder := ExpandConstant('{autopf}\{#AppName}');
  if CompareText(RemoveBackslashUnlessRoot(ExpandConstant('{app}')), ProgramFolder) <> 0 then
  begin
    Result := FmtMessage(CustomMessage('ProgramFolderFixed'), [ProgramFolder]);
    Exit;
  end;
  if not RegQueryStringValue(HKLM, UninstallKey, 'Inno Setup: App Path', PreviousFolder) or (CompareText(RemoveBackslashUnlessRoot(PreviousFolder), ProgramFolder) = 0) then
    PreviousFolder := '';
  StopService;
  if WaitForServiceExit then
  begin
    CloseApplication;
    Result := PrepareDataFolder(ExpandConstant('{commonappdata}\{#DataFolder}'));
  end
  else
    Result := DescribeBlockedService;
  if (Result <> '') and IsServiceStopped then
    StartService;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
  LaunchParams: String;
begin
  if CurStep <> ssPostInstall then
    Exit;
  ResultCode := RegisterService;
  if ResultCode <> 0 then
    SuppressibleMsgBox(FmtMessage(CustomMessage('ServiceFailed'), [IntToStr(ResultCode)]), mbError, MB_OK, IDOK);
  if PreviousFolder <> '' then
    SuppressibleMsgBox(FmtMessage(CustomMessage('ProgramFolderMoved'), [ExpandConstant('{app}'), PreviousFolder]), mbInformation, MB_OK, IDOK);
  if HasCmdParam('/REOPEN') then
    LaunchParams := ''
  else
    LaunchParams := '--tray';
  ExecAsOriginalUser(ExpandConstant('{app}\{#AppExe}'), LaunchParams, '', SW_SHOWNORMAL, ewNoWait, ResultCode);
end;

procedure DeinitializeSetup;
begin
  if IsServiceStopped then
    StartService;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
  begin
    StopService;
    WaitForServiceExit;
    RunHidden(ExpandConstant('{sys}\sc.exe'), 'delete {#ServiceName}');
    CloseApplication;
  end
  else if (CurUninstallStep = usPostUninstall) and not UninstallSilent then
    if MsgBox(CustomMessage('RemoveData'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
    begin
      DelTree(ExpandConstant('{commonappdata}\{#DataFolder}'), True, True, True);
      DelTree(ExpandConstant('{localappdata}\{#DataFolder}'), True, True, True);
    end;
end;
