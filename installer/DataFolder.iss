; Creates the data folder with its final permissions before anything is written to it.
;
; Every user may create folders under ProgramData, and new permissions do not
; apply to a program that already holds a file or folder open. An existing
; folder is therefore never used as it is: it is renamed, a new one is created,
; and the files of this program are copied into it. Nothing is copied from a
; folder that does not belong to the system or to the Administrators group, or
; that is a link to another place; it was not made by this setup.

#ifndef DataFolderOwner
  #define DataFolderOwner "O:BA"
#endif

[CustomMessages]
en.DataFolderFailed=The data folder %1 could not be secured (code %2). Nothing has been installed.
tr.DataFolderFailed=Veri klasörünün (%1) güvenliği sağlanamadı (kod %2). Kurulum yapılmadı.
en.DataFolderInUse=The data folder %1 could not be renewed because it, or a file in it, is open in another program (code %2). Nothing has been installed. Close that program or restart the computer, and then run the setup again.
tr.DataFolderInUse=Veri klasörü (%1) yenilenemedi; klasör veya içindeki bir dosya başka bir programda açık (kod %2). Kurulum yapılmadı. O program kapatılmalı veya bilgisayar yeniden başlatılmalı, ardından bu kurulum tekrar çalıştırılmalıdır.
en.DataFolderNotRestored=The settings and the event log are now in this folder:%n%n%1
tr.DataFolderNotRestored=Ayarlar ve olay günlüğü şu anda bu klasörde:%n%n%1
en.DataFolderSetAside=A folder at the place of the data folder did not belong to an administrator, or was a link to another place. It is not used; it was renamed to:%n%n%1
tr.DataFolderSetAside=Veri klasörünün yerinde, bir yöneticiye ait olmayan veya başka bir yere bağlanan bir klasör vardı. Bu klasör kullanılmadı; yeni adı:%n%n%1
en.DataFolderRemains=The data folder was created again with the settings and the event log. Other files that were in it were not copied; they are in this folder:%n%n%1
tr.DataFolderRemains=Veri klasörü, ayarlar ve olay günlüğüyle birlikte yeniden oluşturuldu. İçindeki diğer dosyalar kopyalanmadı; bu dosyaların bulunduğu klasör:%n%n%1

[Code]
const
  DataFolderSecurity = '{#DataFolderOwner}D:P(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)(A;OICI;0x1200a9;;;BU)';
  PrivateFileSecurity = '{#DataFolderOwner}D:P(A;;FA;;;SY)(A;;FA;;;BA)';
  SettingsFileName = 'config.json';
  SettingsCopyFileName = 'config.last.json';
  TemporarySuffix = '.tmp';
  DataFileCount = 8;
  InvalidAttributes = $FFFFFFFF;
  InvalidHandle = $FFFFFFFF;
  DirectoryAttribute = $10;
  ReparsePointAttribute = $400;
  GenericRead = $80000000;
  GenericWrite = $40000000;
  ShareAll = 7;
  CreateNewFile = 1;
  OpenExistingFile = 3;
  OpenReparsePoint = $200000;
  AccessDenied = 5;
  WriteFault = 29;
  SharingViolation = 32;
  FileObject = 1;
  OwnerInformation = 1;
  LocalSystemSid = 22;
  AdministratorsSid = 26;
  RenameAttempts = 20;
  RenameDelay = 500;

type
  TSecurityAttributes = record
    Length: Cardinal;
    Descriptor: Cardinal;
    InheritHandle: Integer;
  end;
  TFileInformation = record
    Attributes: Cardinal;
    CreationTimeLow, CreationTimeHigh: Cardinal;
    AccessTimeLow, AccessTimeHigh: Cardinal;
    WriteTimeLow, WriteTimeHigh: Cardinal;
    VolumeSerialNumber: Cardinal;
    SizeHigh, SizeLow: Cardinal;
    LinkCount: Cardinal;
    IndexHigh, IndexLow: Cardinal;
  end;

function GetFileAttributes(FileName: String): Cardinal;
  external 'GetFileAttributesW@kernel32.dll stdcall setuponly';
function CreateDirectory(PathName: String; var Attributes: TSecurityAttributes): Boolean;
  external 'CreateDirectoryW@kernel32.dll stdcall setuponly';
function CreateSecuredFile(FileName: String; Access, ShareMode: Cardinal; var Attributes: TSecurityAttributes; Disposition, Flags, Template: Cardinal): Cardinal;
  external 'CreateFileW@kernel32.dll stdcall setuponly';
function OpenFile(FileName: String; Access, ShareMode, Attributes, Disposition, Flags, Template: Cardinal): Cardinal;
  external 'CreateFileW@kernel32.dll stdcall setuponly';
function MoveFolder(ExistingName, NewName: String): Boolean;
  external 'MoveFileW@kernel32.dll stdcall setuponly';
function GetFileInformationByHandle(Handle: Cardinal; var Information: TFileInformation): Boolean;
  external 'GetFileInformationByHandle@kernel32.dll stdcall setuponly';
function FlushFileBuffers(Handle: Cardinal): Boolean;
  external 'FlushFileBuffers@kernel32.dll stdcall setuponly';
function CloseHandle(Handle: Cardinal): Boolean;
  external 'CloseHandle@kernel32.dll stdcall setuponly';
function LocalFree(Memory: Cardinal): Cardinal;
  external 'LocalFree@kernel32.dll stdcall setuponly';
function ConvertSecurityDescriptor(Text: String; Revision: Cardinal; var Descriptor: Cardinal; Size: Cardinal): Boolean;
  external 'ConvertStringSecurityDescriptorToSecurityDescriptorW@advapi32.dll stdcall setuponly';
function GetNamedSecurityInfo(ObjectName: String; ObjectType: Integer; Information: Cardinal; var Owner: Cardinal; Group, Dacl, Sacl: Cardinal; var Descriptor: Cardinal): Cardinal;
  external 'GetNamedSecurityInfoW@advapi32.dll stdcall setuponly';
function IsWellKnownSid(Sid: Cardinal; SidType: Integer): Boolean;
  external 'IsWellKnownSid@advapi32.dll stdcall setuponly';

function GetDataFileName(Index: Integer): String;
begin
  case Index of
    1: Result := SettingsFileName;
    2: Result := SettingsCopyFileName;
    3: Result := 'config.v1.bak.json';
    4: Result := 'state.json';
    5: Result := 'devices.json';
    6: Result := 'sessions.json';
    7: Result := 'log.txt';
    8: Result := 'log.old.txt';
  end;
end;

function IsOwnFolder(const Path: String): Boolean;
var
  Attributes, Owner, Descriptor: Cardinal;
begin
  Result := False;
  Attributes := GetFileAttributes(Path);
  if (Attributes = InvalidAttributes) or ((Attributes and DirectoryAttribute) = 0) or ((Attributes and ReparsePointAttribute) <> 0) then
    Exit;
  if GetNamedSecurityInfo(Path, FileObject, OwnerInformation, Owner, 0, 0, 0, Descriptor) <> 0 then
    Exit;
  Result := IsWellKnownSid(Owner, AdministratorsSid) or IsWellKnownSid(Owner, LocalSystemSid);
  LocalFree(Descriptor);
end;

function CreateAttributes(const Security: String; var Attributes: TSecurityAttributes): Cardinal;
begin
  Result := 0;
  Attributes.Length := 12;
  Attributes.InheritHandle := 0;
  if not ConvertSecurityDescriptor(Security, 1, Attributes.Descriptor, 0) then
    Result := DLLGetLastError;
end;

function CreateDataFolder(const Path: String): Cardinal;
var
  Attributes: TSecurityAttributes;
begin
  Result := CreateAttributes(DataFolderSecurity, Attributes);
  if Result <> 0 then
    Exit;
  if not CreateDirectory(Path, Attributes) then
    Result := DLLGetLastError;
  LocalFree(Attributes.Descriptor);
end;

{ Creates a file and copies the content of an open one into it. The settings copy can be opened only by the system and by
  administrators; every other file gets the permissions of the folder. The content is written to the disk before the
  original is deleted. }
function CopyContent(Source: Cardinal; const Target: String; IsPrivate: Boolean): Cardinal;
var
  Attributes: TSecurityAttributes;
  Handle: Cardinal;
  Reader, Writer: THandleStream;
begin
  if IsPrivate then
  begin
    Result := CreateAttributes(PrivateFileSecurity, Attributes);
    if Result <> 0 then
      Exit;
    Handle := CreateSecuredFile(Target, GenericWrite, 0, Attributes, CreateNewFile, 0, 0);
    Result := DLLGetLastError;
    LocalFree(Attributes.Descriptor);
  end
  else
  begin
    Handle := OpenFile(Target, GenericWrite, 0, 0, CreateNewFile, 0, 0);
    Result := DLLGetLastError;
  end;
  if Handle = InvalidHandle then
    Exit;
  Result := 0;
  try
    Reader := THandleStream.Create(Source);
    try
      Writer := THandleStream.Create(Handle);
      try
        Reader.Position := 0;
        if Reader.Size > 0 then
          Writer.CopyFrom(Reader, Reader.Size, $10000);
      finally
        Writer.Free;
      end;
    finally
      Reader.Free;
    end;
    if not FlushFileBuffers(Handle) then
      Result := DLLGetLastError;
  except
    Result := WriteFault;
  end;
  CloseHandle(Handle);
end;

{ Copies one file. A folder, a link or a file with a second name elsewhere is not copied, since it was not made by this
  program and could show the content of another file to every user. }
function CopyDataFile(const SourceFolder, TargetFolder, Name: String; var IsCopied: Boolean): Cardinal;
var
  Source, Attributes: Cardinal;
  Information: TFileInformation;
begin
  Result := 0;
  IsCopied := False;
  Attributes := GetFileAttributes(SourceFolder + '\' + Name);
  if (Attributes = InvalidAttributes) or ((Attributes and (DirectoryAttribute or ReparsePointAttribute)) <> 0) then
    Exit;
  Source := OpenFile(SourceFolder + '\' + Name, GenericRead, ShareAll, 0, OpenExistingFile, OpenReparsePoint, 0);
  if Source = InvalidHandle then
  begin
    Result := DLLGetLastError;
    Exit;
  end;
  if not GetFileInformationByHandle(Source, Information) then
    Result := DLLGetLastError
  else if ((Information.Attributes and (DirectoryAttribute or ReparsePointAttribute)) = 0) and (Information.LinkCount = 1) then
  begin
    Result := CopyContent(Source, TargetFolder + '\' + Name, Name = SettingsCopyFileName);
    if (Result = 0) and (Name = SettingsFileName) and (GetFileAttributes(SourceFolder + '\' + SettingsCopyFileName) = InvalidAttributes) then
      Result := CopyContent(Source, TargetFolder + '\' + SettingsCopyFileName, True);
    IsCopied := Result = 0;
  end;
  CloseHandle(Source);
end;

{ Moves the files of this program to the new folder. The originals are deleted only after all of them were copied. }
function CopyDataFiles(const SourceFolder, TargetFolder: String): Cardinal;
var
  I: Integer;
  IsCopied: array[1..DataFileCount] of Boolean;
begin
  Result := 0;
  for I := 1 to DataFileCount do
  begin
    Result := CopyDataFile(SourceFolder, TargetFolder, GetDataFileName(I), IsCopied[I]);
    if Result <> 0 then
      Exit;
  end;
  for I := 1 to DataFileCount do
  begin
    if IsCopied[I] then
      DeleteFile(SourceFolder + '\' + GetDataFileName(I));
    DeleteFile(SourceFolder + '\' + GetDataFileName(I) + TemporarySuffix);
  end;
end;

function RenameFolder(const Path, NewPath: String): Cardinal;
var
  I: Integer;
begin
  for I := 1 to RenameAttempts do
  begin
    Result := 0;
    if MoveFolder(Path, NewPath) then
      Exit;
    Result := DLLGetLastError;
    if (Result <> AccessDenied) and (Result <> SharingViolation) then
      Exit;
    Sleep(RenameDelay);
  end;
end;

procedure RestoreDataFolder(const Path, AsidePath: String);
var
  I: Integer;
begin
  for I := 1 to DataFileCount do
    DeleteFile(Path + '\' + GetDataFileName(I));
  RemoveDir(Path);
  RenameFile(AsidePath, Path);
end;

function PrepareDataFolder(const Path: String): String;
var
  Code: Cardinal;
  AsidePath: String;
  IsOwn: Boolean;
begin
  Result := '';
  if GetFileAttributes(Path) = InvalidAttributes then
  begin
    Code := CreateDataFolder(Path);
    if Code <> 0 then
      Result := FmtMessage(CustomMessage('DataFolderFailed'), [Path, IntToStr(Code)]);
    Exit;
  end;
  AsidePath := Path + '.' + GetDateTimeString('yyyymmddhhnnss', #0, #0);
  Code := RenameFolder(Path, AsidePath);
  if Code <> 0 then
  begin
    if (Code = AccessDenied) or (Code = SharingViolation) then
      Result := FmtMessage(CustomMessage('DataFolderInUse'), [Path, IntToStr(Code)])
    else
      Result := FmtMessage(CustomMessage('DataFolderFailed'), [Path, IntToStr(Code)]);
    Exit;
  end;
  IsOwn := IsOwnFolder(AsidePath);
  Code := CreateDataFolder(Path);
  if (Code = 0) and IsOwn then
  begin
    Code := CopyDataFiles(AsidePath, Path);
    if Code <> 0 then
      RestoreDataFolder(Path, AsidePath);
  end
  else if (Code <> 0) and IsOwn then
    RenameFile(AsidePath, Path);
  if Code <> 0 then
  begin
    Result := FmtMessage(CustomMessage('DataFolderFailed'), [Path, IntToStr(Code)]);
    if IsOwn and DirExists(AsidePath) then
      Result := Result + #13#10#13#10 + FmtMessage(CustomMessage('DataFolderNotRestored'), [AsidePath]);
    Exit;
  end;
  if not IsOwn then
    SuppressibleMsgBox(FmtMessage(CustomMessage('DataFolderSetAside'), [AsidePath]), mbInformation, MB_OK, IDOK)
  else if not RemoveDir(AsidePath) then
    SuppressibleMsgBox(FmtMessage(CustomMessage('DataFolderRemains'), [AsidePath]), mbInformation, MB_OK, IDOK);
end;
