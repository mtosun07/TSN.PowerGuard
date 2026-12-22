; Creates the data folder with its final permissions, or repairs the permissions
; of an existing one, before anything is written to it.
;
; Every user may create folders under ProgramData. A folder that does not belong
; to the system or to the Administrators group, or that is a link to another
; place, was not made by this setup and is set aside instead of being used.

#ifndef DataFolderOwner
  #define DataFolderOwner "O:BA"
#endif

[CustomMessages]
en.DataFolderFailed=The data folder %1 could not be secured (code %2). Nothing has been installed.
tr.DataFolderFailed=Veri klasörünün (%1) güvenliği sağlanamadı (kod %2). Kurulum yapılmadı.
en.DataFolderSetAside=A folder at the place of the data folder did not belong to an administrator, or was a link to another place. It is not used; it was renamed to:%n%n%1
tr.DataFolderSetAside=Veri klasörünün yerinde, bir yöneticiye ait olmayan veya başka bir yere bağlanan bir klasör vardı. Bu klasör kullanılmadı; yeni adı:%n%n%1

[Code]
const
  DataFolderSecurity = '{#DataFolderOwner}D:P(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)(A;OICI;0x1200a9;;;BU)';
  InvalidAttributes = $FFFFFFFF;
  DirectoryAttribute = $10;
  ReparsePointAttribute = $400;
  FileObject = 1;
  OwnerInformation = 1;
  ProtectedDaclInformation = $80000004;
  LocalSystemSid = 22;
  AdministratorsSid = 26;

type
  TSecurityAttributes = record
    Length: Cardinal;
    Descriptor: Cardinal;
    InheritHandle: Integer;
  end;

function GetFileAttributes(FileName: String): Cardinal;
  external 'GetFileAttributesW@kernel32.dll stdcall setuponly';
function CreateDirectory(PathName: String; var Attributes: TSecurityAttributes): Boolean;
  external 'CreateDirectoryW@kernel32.dll stdcall setuponly';
function LocalFree(Memory: Cardinal): Cardinal;
  external 'LocalFree@kernel32.dll stdcall setuponly';
function ConvertSecurityDescriptor(Text: String; Revision: Cardinal; var Descriptor: Cardinal; Size: Cardinal): Boolean;
  external 'ConvertStringSecurityDescriptorToSecurityDescriptorW@advapi32.dll stdcall setuponly';
function GetSecurityDescriptorDacl(Descriptor: Cardinal; var Present: Integer; var Dacl: Cardinal; var Defaulted: Integer): Boolean;
  external 'GetSecurityDescriptorDacl@advapi32.dll stdcall setuponly';
function GetNamedSecurityInfo(ObjectName: String; ObjectType: Integer; Information: Cardinal; var Owner: Cardinal; Group, Dacl, Sacl: Cardinal; var Descriptor: Cardinal): Cardinal;
  external 'GetNamedSecurityInfoW@advapi32.dll stdcall setuponly';
function SetNamedSecurityInfo(ObjectName: String; ObjectType: Integer; Information, Owner, Group, Dacl, Sacl: Cardinal): Cardinal;
  external 'SetNamedSecurityInfoW@advapi32.dll stdcall setuponly';
function IsWellKnownSid(Sid: Cardinal; SidType: Integer): Boolean;
  external 'IsWellKnownSid@advapi32.dll stdcall setuponly';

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

function CreateDataFolder(const Path: String): Cardinal;
var
  Attributes: TSecurityAttributes;
begin
  Result := 0;
  Attributes.Length := 12;
  Attributes.InheritHandle := 0;
  if not ConvertSecurityDescriptor(DataFolderSecurity, 1, Attributes.Descriptor, 0) then
  begin
    Result := DLLGetLastError;
    Exit;
  end;
  if not CreateDirectory(Path, Attributes) then
    Result := DLLGetLastError;
  LocalFree(Attributes.Descriptor);
end;

function RepairDataFolder(const Path: String): Cardinal;
var
  Descriptor, Dacl: Cardinal;
  Present, Defaulted, ResultCode: Integer;
  Icacls: String;
begin
  if not ConvertSecurityDescriptor(DataFolderSecurity, 1, Descriptor, 0) then
  begin
    Result := DLLGetLastError;
    Exit;
  end;
  if GetSecurityDescriptorDacl(Descriptor, Present, Dacl, Defaulted) then
    Result := SetNamedSecurityInfo(Path, FileObject, ProtectedDaclInformation, 0, 0, Dacl, 0)
  else
    Result := DLLGetLastError;
  LocalFree(Descriptor);
  if Result <> 0 then
    Exit;
  Icacls := ExpandConstant('{sys}\icacls.exe');
  Exec(Icacls, '"' + Path + '\*" /setowner *S-1-5-32-544 /C /L /Q', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Exec(Icacls, '"' + Path + '\*" /reset /C /L /Q', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

function PrepareDataFolder(const Path: String): String;
var
  Code: Cardinal;
  AsidePath: String;
begin
  Result := '';
  AsidePath := '';
  if GetFileAttributes(Path) = InvalidAttributes then
    Code := CreateDataFolder(Path)
  else if IsOwnFolder(Path) then
    Code := RepairDataFolder(Path)
  else
  begin
    AsidePath := Path + '.' + GetDateTimeString('yyyymmddhhnnss', #0, #0);
    if RenameFile(Path, AsidePath) then
      Code := CreateDataFolder(Path)
    else
      Code := DLLGetLastError;
  end;
  if Code <> 0 then
    Result := FmtMessage(CustomMessage('DataFolderFailed'), [Path, IntToStr(Code)])
  else if AsidePath <> '' then
    SuppressibleMsgBox(FmtMessage(CustomMessage('DataFolderSetAside'), [AsidePath]), mbInformation, MB_OK, IDOK);
end;
