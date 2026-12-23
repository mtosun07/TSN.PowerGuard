; Creates the data folder with its final permissions before anything is written to it.
;
; Every user may create folders under ProgramData, and new permissions do not
; apply to a program that already holds a file or folder open. An existing
; folder is therefore never used as it is: a new one is created under another
; name, the files of this program are copied into it, and it then takes the
; place of the old one. Nothing is copied from a folder that does not belong to
; the system or to the Administrators group, or that is a link to another
; place; it was not made by this setup. The two folders are exchanged in one
; file system transaction, because every user could take the name in the moment
; in which it is free. If a foreign folder stays at the place of the data
; folder, the service is not started.

#ifndef DataFolderOwner
  #define DataFolderOwner "O:BA"
#endif

[CustomMessages]
en.DataFolderFailed=The data folder %1 could not be secured (code %2). Nothing has been installed.
tr.DataFolderFailed=Veri klasörünün (%1) güvenliği sağlanamadı (kod %2). Kurulum yapılmadı.
en.DataFolderInUse=The data folder %1 could not be renewed because it, or a file in it, is open in another program (code %2). Nothing has been installed. Close that program or restart the computer, and then run the setup again.
tr.DataFolderInUse=Veri klasörü (%1) yenilenemedi; klasör veya içindeki bir dosya başka bir programda açık (kod %2). Kurulum yapılmadı. O program kapatılmalı veya bilgisayar yeniden başlatılmalı, ardından bu kurulum tekrar çalıştırılmalıdır.
en.DataFolderNoSettings=The settings file could not be copied, because it is a link, has a second name in another folder, or cannot be opened, and there is no copy of it:%n%n%1%n%nNothing has been installed.
tr.DataFolderNoSettings=Ayar dosyası kopyalanamadı; dosya bir bağ, başka bir klasörde ikinci bir adı var veya açılamıyor. Dosyanın yedeği de yok:%n%n%1%n%nKurulum yapılmadı.
en.DataFolderNotOwn=The service was not started, because the folder %1 does not belong to an administrator. The computer is not protected until this setup succeeds. Restart the computer and run it again.
tr.DataFolderNotOwn=%1 klasörü bir yöneticiye ait olmadığı için hizmet başlatılmadı. Bu kurulum başarıyla tamamlanana kadar bilgisayar korunmaz. Bilgisayar yeniden başlatılmalı ve kurulum tekrar çalıştırılmalıdır.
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
  NewFolderSuffix = '.new';
  DataFileCount = 8;
  InvalidAttributes = $FFFFFFFF;
  InvalidHandle = $FFFFFFFF;
  DirectoryAttribute = $10;
  ReparsePointAttribute = $400;
  NameLength = 8;
  GenericRead = $80000000;
  GenericWrite = $40000000;
  ShareAll = 7;
  CreateNewFile = 1;
  OpenExistingFile = 3;
  OpenReparsePoint = $200000;
  OpenFolderItself = $2200000;
  ReadOwner = $20080;
  ReadOwnerAndLock = $20081;
  InvalidData = 13;
  ShareWithoutDelete = 3;
  AccessDenied = 5;
  InvalidFunction = 1;
  WriteFault = 29;
  SharingViolation = 32;
  FileObject = 1;
  OwnerInformation = 1;
  LocalSystemSid = 22;
  AdministratorsSid = 26;
  RenameAttempts = 20;
  RenameDelay = 500;
  AlreadyExists = 183;
  TransactionalConflict = 6800;

type
  TCopiedFiles = array[1..DataFileCount] of Boolean;
  TRandomParts = array[1..4] of Cardinal;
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
function MoveFolderInTransaction(ExistingName, NewName: String; Progress, Data, Flags, Transaction: Cardinal): Boolean;
  external 'MoveFileTransactedW@kernel32.dll stdcall setuponly delayload';
function CreateTransaction(Attributes, UnitOfWork, Options, IsolationLevel, IsolationFlags, Timeout: Cardinal; Description: String): Cardinal;
  external 'CreateTransaction@ktmw32.dll stdcall setuponly delayload';
function CommitTransaction(Transaction: Cardinal): Boolean;
  external 'CommitTransaction@ktmw32.dll stdcall setuponly delayload';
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
function CreateGuid(var Guid: TRandomParts): Cardinal;
  external 'CoCreateGuid@ole32.dll stdcall setuponly';
function GetSecurityInfo(Handle: Cardinal; ObjectType: Integer; Information: Cardinal; var Owner: Cardinal; Group, Dacl, Sacl: Cardinal; var Descriptor: Cardinal): Cardinal;
  external 'GetSecurityInfo@advapi32.dll stdcall setuponly';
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

{ Opens a folder that belongs to the system or to the Administrators group. The folder itself is opened, not the target of a
  link. With ReadOwnerAndLock it cannot be renamed, deleted or exchanged for a link while it is open; Windows ignores the
  sharing mode when only the owner and the attributes are read. Returns InvalidHandle for any other folder; Code is then the
  reason if the folder is only in use at the moment, and 0 otherwise. }
function OpenOwnFolder(const Path: String; Access: Cardinal; var Code: Cardinal): Cardinal;
var
  Owner, Descriptor: Cardinal;
  I: Integer;
  IsOwn: Boolean;
  Information: TFileInformation;
begin
  for I := 1 to RenameAttempts do
  begin
    Code := 0;
    Result := OpenFile(Path, Access, ShareWithoutDelete, 0, OpenExistingFile, OpenFolderItself, 0);
    if Result <> InvalidHandle then
      Break;
    Code := DLLGetLastError;
    if Code <> SharingViolation then
    begin
      Code := 0;
      Exit;
    end;
    Sleep(RenameDelay);
  end;
  if Result = InvalidHandle then
    Exit;
  IsOwn := False;
  if GetFileInformationByHandle(Result, Information) then
    if (Information.Attributes and (DirectoryAttribute or ReparsePointAttribute)) = DirectoryAttribute then
      if GetSecurityInfo(Result, FileObject, OwnerInformation, Owner, 0, 0, 0, Descriptor) = 0 then
      begin
        IsOwn := IsWellKnownSid(Owner, AdministratorsSid) or IsWellKnownSid(Owner, LocalSystemSid);
        LocalFree(Descriptor);
      end;
  if IsOwn then
    Exit;
  CloseHandle(Result);
  Result := InvalidHandle;
end;

function IsOwnFolder(const Path: String): Boolean;
var
  Handle, Code: Cardinal;
begin
  Handle := OpenOwnFolder(Path, ReadOwner, Code);
  Result := Handle <> InvalidHandle;
  if Result then
    CloseHandle(Handle);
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

{ Copies one file. A folder, a link, a file with a second name elsewhere or a file that administrators cannot open is not
  copied, since it was not made by this program and could show the content of another file to every user. }
function CopyDataFile(const SourceFolder, TargetFolder, Name: String; var IsCopied: Boolean): Cardinal;
var
  Source, Attributes: Cardinal;
  I: Integer;
  Information: TFileInformation;
begin
  Result := 0;
  IsCopied := False;
  Attributes := GetFileAttributes(SourceFolder + '\' + Name);
  if (Attributes = InvalidAttributes) or ((Attributes and (DirectoryAttribute or ReparsePointAttribute)) <> 0) then
    Exit;
  for I := 1 to RenameAttempts do
  begin
    Result := 0;
    Source := OpenFile(SourceFolder + '\' + Name, GenericRead, ShareAll, 0, OpenExistingFile, OpenReparsePoint, 0);
    if Source <> InvalidHandle then
      Break;
    Result := DLLGetLastError;
    if Result = AccessDenied then
      Result := 0;
    if Result <> SharingViolation then
      Exit;
    Sleep(RenameDelay);
  end;
  if Result <> 0 then
    Exit;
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

{ Copies the files of this program to the new folder. The originals stay until the new folder is in place. If the settings
  file is not copied, the service writes it again from its copy; without that copy the settings would be lost, so nothing is
  installed. }
function CopyDataFiles(const SourceFolder, TargetFolder: String; var IsCopied: TCopiedFiles): Cardinal;
var
  I: Integer;
begin
  Result := 0;
  for I := 1 to DataFileCount do
  begin
    Result := CopyDataFile(SourceFolder, TargetFolder, GetDataFileName(I), IsCopied[I]);
    if Result <> 0 then
      Exit;
  end;
  if (GetFileAttributes(SourceFolder + '\' + SettingsFileName) <> InvalidAttributes) and (GetFileAttributes(TargetFolder + '\' + SettingsFileName) = InvalidAttributes) and (GetFileAttributes(TargetFolder + '\' + SettingsCopyFileName) = InvalidAttributes) then
    Result := InvalidData;
end;

procedure DeleteCopiedFiles(const Folder: String; const IsCopied: TCopiedFiles);
var
  I: Integer;
begin
  for I := 1 to DataFileCount do
  begin
    if IsCopied[I] then
      DeleteFile(Folder + '\' + GetDataFileName(I));
    DeleteFile(Folder + '\' + GetDataFileName(I) + TemporarySuffix);
  end;
end;

procedure RemoveNewFolder(const Path: String);
var
  I: Integer;
begin
  for I := 1 to DataFileCount do
    DeleteFile(Path + '\' + GetDataFileName(I));
  RemoveDir(Path);
end;

{ Every user may create folders beside the data folder and see those that are there, so each name is chosen on its own and
  cannot be foreseen. }
function CreateName(const Path, Suffix: String): String;
var
  Parts: TRandomParts;
begin
  if CreateGuid(Parts) <> 0 then
    Parts[1] := 0;
  Result := Path + '.' + GetDateTimeString('yyyymmddhhnnss', #0, #0) + '-' + Copy(GetSHA256OfString(Format('%d %d %d %d', [Parts[1], Parts[2], Parts[3], Parts[4]])), 1, NameLength) + Suffix;
end;

{ Renames the folder at the place of the data folder and gives its name to the new one, so that the name is never free.
  Closing a transaction that was not committed undoes it. }
function ExchangeInTransaction(const NewPath, Path, AsidePath: String): Cardinal;
var
  Transaction: Cardinal;
begin
  try
    Transaction := CreateTransaction(0, 0, 0, 0, 0, 0, '');
    if Transaction = InvalidHandle then
    begin
      Result := DLLGetLastError;
      Exit;
    end;
    Result := 0;
    if not MoveFolderInTransaction(Path, AsidePath, 0, 0, 0, Transaction) then
      Result := DLLGetLastError
    else if not MoveFolderInTransaction(NewPath, Path, 0, 0, 0, Transaction) then
      Result := DLLGetLastError
    else if not CommitTransaction(Transaction) then
      Result := DLLGetLastError;
    CloseHandle(Transaction);
  except
    Result := InvalidFunction;
  end;
end;

{ The same in two steps, for a file system without transactions. A folder that another program creates in between is removed
  or renamed. IsMoved is True if the old folder could not be put back. }
function ExchangeInSteps(const NewPath, Path, AsidePath: String; var IsMoved: Boolean): Cardinal;
var
  I: Integer;
begin
  Result := 0;
  if not MoveFolder(Path, AsidePath) then
  begin
    Result := DLLGetLastError;
    Exit;
  end;
  for I := 1 to RenameAttempts do
  begin
    Result := 0;
    if MoveFolder(NewPath, Path) then
      Exit;
    Result := DLLGetLastError;
    if not RemoveDir(Path) then
      if not MoveFolder(Path, CreateName(Path, '')) then
        Sleep(RenameDelay);
  end;
  IsMoved := not MoveFolder(AsidePath, Path);
end;

function IsTemporaryError(Code: Cardinal): Boolean;
begin
  Result := (Code = AccessDenied) or (Code = SharingViolation) or (Code = AlreadyExists) or (Code = TransactionalConflict);
end;

{ Puts the new folder in its place. AsidePath is the name that the old folder has got, or empty if there was none. }
function PlaceFolder(const NewPath, Path: String; var AsidePath: String): Cardinal;
var
  I: Integer;
  IsMoved: Boolean;
begin
  IsMoved := False;
  for I := 1 to RenameAttempts do
  begin
    Result := 0;
    AsidePath := '';
    if GetFileAttributes(Path) = InvalidAttributes then
    begin
      if MoveFolder(NewPath, Path) then
        Exit;
      Result := DLLGetLastError;
    end
    else
    begin
      AsidePath := CreateName(Path, '');
      Result := ExchangeInTransaction(NewPath, Path, AsidePath);
      if (Result <> 0) and not IsTemporaryError(Result) then
        Result := ExchangeInSteps(NewPath, Path, AsidePath, IsMoved);
    end;
    if (Result = 0) or IsMoved or not IsTemporaryError(Result) then
      Exit;
    Sleep(RenameDelay);
  end;
end;

function DescribeDataFolderError(const Path: String; Code: Cardinal; IsInUse: Boolean): String;
begin
  if Code = InvalidData then
    Result := FmtMessage(CustomMessage('DataFolderNoSettings'), [Path + '\' + SettingsFileName])
  else if IsInUse then
    Result := FmtMessage(CustomMessage('DataFolderInUse'), [Path, IntToStr(Code)])
  else
    Result := FmtMessage(CustomMessage('DataFolderFailed'), [Path, IntToStr(Code)]);
end;

{ Returns an empty text on success. CanStartService is False when the folder at the place of the data folder is not one that
  this setup made. }
function PrepareDataFolder(const Path: String; var CanStartService: Boolean): String;
var
  Code, Folder: Cardinal;
  AsidePath, NewPath: String;
  IsOwn, IsLocked: Boolean;
  IsCopied: TCopiedFiles;
begin
  Result := '';
  CanStartService := True;
  AsidePath := '';
  NewPath := CreateName(Path, NewFolderSuffix);
  Folder := OpenOwnFolder(Path, ReadOwnerAndLock, Code);
  IsOwn := Folder <> InvalidHandle;
  IsLocked := Code <> 0;
  if Code = 0 then
    Code := CreateDataFolder(NewPath);
  if Code = 0 then
  begin
    if IsOwn then
    begin
      Code := CopyDataFiles(Path, NewPath, IsCopied);
      IsLocked := Code = SharingViolation;
    end;
    if IsOwn then
      CloseHandle(Folder);
    if Code = 0 then
    begin
      Code := PlaceFolder(NewPath, Path, AsidePath);
      IsLocked := (Code = AccessDenied) or (Code = SharingViolation);
    end;
    if Code <> 0 then
      RemoveNewFolder(NewPath);
  end
  else if IsOwn then
    CloseHandle(Folder);
  if Code <> 0 then
  begin
    Result := DescribeDataFolderError(Path, Code, IsLocked);
    CanStartService := (GetFileAttributes(Path) = InvalidAttributes) or IsOwnFolder(Path);
    if not CanStartService then
      Result := Result + #13#10#13#10 + FmtMessage(CustomMessage('DataFolderNotOwn'), [Path]);
    if IsOwn and (AsidePath <> '') and IsOwnFolder(AsidePath) then
      Result := Result + #13#10#13#10 + FmtMessage(CustomMessage('DataFolderNotRestored'), [AsidePath]);
    Exit;
  end;
  if AsidePath = '' then
    Exit;
  if not IsOwn then
    SuppressibleMsgBox(FmtMessage(CustomMessage('DataFolderSetAside'), [AsidePath]), mbInformation, MB_OK, IDOK)
  else
  begin
    Folder := OpenOwnFolder(AsidePath, ReadOwnerAndLock, Code);
    if Folder <> InvalidHandle then
    begin
      DeleteCopiedFiles(AsidePath, IsCopied);
      CloseHandle(Folder);
    end;
    if not RemoveDir(AsidePath) then
      SuppressibleMsgBox(FmtMessage(CustomMessage('DataFolderRemains'), [AsidePath]), mbInformation, MB_OK, IDOK);
  end;
end;
