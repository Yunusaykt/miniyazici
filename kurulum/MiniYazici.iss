; Mini Yazıcı kurulum sihirbazı (Inno Setup 6). Derlemek için: kurulum\derle.ps1
#define Surum "1.1.1"
[Setup]
AppId={{6E1B7C52-3D0A-4B57-9C1E-5D8F2A9B7C10}
AppName=Mini Yazıcı
AppVersion={#Surum}
AppPublisher=Mini Yazıcı
DefaultDirName={autopf}\Mini Yazici
DisableDirPage=no
DisableProgramGroupPage=yes
DisableWelcomePage=no
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir=..\cikti
OutputBaseFilename=MiniYaziciKurulum
SetupIconFile=..\src\MiniYazici\Varlik\simge.ico
UninstallDisplayIcon={app}\MiniYazici.exe
UninstallDisplayName=Mini Yazıcı
Compression=lzma2/max
SolidCompression=yes
LZMAUseSeparateProcess=yes
WizardStyle=modern
ShowLanguageDialog=yes

[Languages]
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
tr.Kisayollar=Kısayollar:
en.Kisayollar=Shortcuts:
tr.Masaustu=Masaüstüne kısayol koy
en.Masaustu=Create a desktop shortcut
tr.WindowsIle=Windows ile birlikte:
en.WindowsIle=Windows integration:
tr.CtrlP=Ctrl+P yazıcı listesine "Mini Yazıcı" olarak ekle
en.CtrlP=Add to the Ctrl+P printer list as "Mini Yazıcı"
tr.SagTik=Resim ve PDF'lerin sağ tık menüsüne "Mini Yazıcı ile yazdır" ekle
en.SagTik=Add "Print with Mini Yazıcı" to the right-click menu of images and PDFs
tr.Baslangic=Windows açılınca arka planda başlat
en.Baslangic=Start in the background with Windows
tr.IleYazdir=Mini Yazıcı ile yazdır
en.IleYazdir=Print with Mini Yazıcı
tr.YaziciEkleniyor=Ctrl+P yazıcısı ekleniyor...
en.YaziciEkleniyor=Adding the Ctrl+P printer...
tr.Ac=Mini Yazıcı'yı aç
en.Ac=Open Mini Yazıcı
tr.GecmisSilinsin=Baskı geçmişi ve ayarlar da silinsin mi?
en.GecmisSilinsin=Delete the print history and settings too?

[Tasks]
Name: "masaustu"; Description: "{cm:Masaustu}"; GroupDescription: "{cm:Kisayollar}"
Name: "ctrlp"; Description: "{cm:CtrlP}"; GroupDescription: "{cm:WindowsIle}"
Name: "sagtik"; Description: "{cm:SagTik}"; GroupDescription: "{cm:WindowsIle}"
Name: "baslangic"; Description: "{cm:Baslangic}"; GroupDescription: "{cm:WindowsIle}"; Flags: unchecked

[Files]
Source: "..\cikti\program\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{autoprograms}\Mini Yazıcı"; Filename: "{app}\MiniYazici.exe"
Name: "{autodesktop}\Mini Yazıcı"; Filename: "{app}\MiniYazici.exe"; Tasks: masaustu

[Registry]
; Program ilk açılışta sihirbazda seçilen dille gelir
Root: HKLM; Subkey: "Software\MiniYazici"; ValueType: string; ValueName: "Dil"; ValueData: "{language}"; Flags: uninsdeletekey
Root: HKLM; Subkey: "Software\Classes\SystemFileAssociations\image\shell\MiniYazici"; ValueType: string; ValueData: "{cm:IleYazdir}"; Tasks: sagtik; Flags: uninsdeletekey
Root: HKLM; Subkey: "Software\Classes\SystemFileAssociations\image\shell\MiniYazici"; ValueType: string; ValueName: "Icon"; ValueData: "{app}\MiniYazici.exe"; Tasks: sagtik
Root: HKLM; Subkey: "Software\Classes\SystemFileAssociations\image\shell\MiniYazici\command"; ValueType: string; ValueData: """{app}\MiniYazici.exe"" ""%1"""; Tasks: sagtik
Root: HKLM; Subkey: "Software\Classes\SystemFileAssociations\.pdf\shell\MiniYazici"; ValueType: string; ValueData: "{cm:IleYazdir}"; Tasks: sagtik; Flags: uninsdeletekey
Root: HKLM; Subkey: "Software\Classes\SystemFileAssociations\.pdf\shell\MiniYazici"; ValueType: string; ValueName: "Icon"; ValueData: "{app}\MiniYazici.exe"; Tasks: sagtik
Root: HKLM; Subkey: "Software\Classes\SystemFileAssociations\.pdf\shell\MiniYazici\command"; ValueType: string; ValueData: """{app}\MiniYazici.exe"" ""%1"""; Tasks: sagtik

[Run]
Filename: "{app}\MiniYazici.exe"; Parameters: "--yonetici ""{tmp}\sonuc.txt"" yazici-ekle"; StatusMsg: "{cm:YaziciEkleniyor}"; Tasks: ctrlp
Filename: "{app}\MiniYazici.exe"; Parameters: "--baslangic-ac"; Tasks: baslangic; Flags: runasoriginaluser
Filename: "{app}\MiniYazici.exe"; Description: "{cm:Ac}"; Flags: postinstall nowait skipifsilent

[UninstallRun]
Filename: "{app}\MiniYazici.exe"; Parameters: "--kapat"; RunOnceId: "Kapat"
Filename: "{app}\MiniYazici.exe"; Parameters: "--yonetici ""{tmp}\sonuc.txt"" hepsini-kaldir"; RunOnceId: "Temizle"

[Code]
procedure Kapat;
var K: Integer;
begin
  { Program açık dosyalarını bıraksın: önce nazikçe, kalırsa zorla }
  if FileExists(ExpandConstant('{app}\MiniYazici.exe')) then
    Exec(ExpandConstant('{app}\MiniYazici.exe'), '--kapat', '', SW_HIDE, ewWaitUntilTerminated, K);
  Sleep(1500);
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM MiniYazici.exe', '', SW_HIDE, ewWaitUntilTerminated, K);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Kapat;
  Result := '';
end;

procedure CurUninstallStepChanged(Adim: TUninstallStep);
begin
  if Adim = usPostUninstall then
  begin
    RegDeleteValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\Run', 'MiniYazici');
    DelTree(ExpandConstant('{commonappdata}\MiniYazici'), True, True, True);
    if DirExists(ExpandConstant('{localappdata}\MiniYazici')) then
      if SuppressibleMsgBox(ExpandConstant('{cm:GecmisSilinsin}'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES then
        DelTree(ExpandConstant('{localappdata}\MiniYazici'), True, True, True);
  end;
end;
