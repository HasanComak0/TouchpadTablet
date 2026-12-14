; Inno Setup betiği (isteğe bağlı). Önce publish.bat ile exe'yi üret, sonra bu dosyayı Inno Setup ile derle.
[Setup]
AppName=Touchpad Tablet
AppVersion=1.1.0
DefaultDirName={autopf}\Touchpad Tablet
DefaultGroupName=Touchpad Tablet
OutputBaseFilename=TouchpadTablet-Kurulum
OutputDir=.
Compression=lzma2
SolidCompression=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Tasks]
Name: "desktopicon"; Description: "Masaüstü kısayolu oluştur"; Flags: unchecked
Name: "startup"; Description: "Windows ile birlikte başlat"; Flags: unchecked

[Files]
Source: "..\publish\TouchpadTablet.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\Touchpad Tablet"; Filename: "{app}\TouchpadTablet.exe"
Name: "{autodesktop}\Touchpad Tablet"; Filename: "{app}\TouchpadTablet.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "TouchpadTablet"; ValueData: """{app}\TouchpadTablet.exe"""; Tasks: startup; Flags: uninsdeletevalue

[Run]
Filename: "{app}\TouchpadTablet.exe"; Description: "Touchpad Tablet'i başlat"; Flags: nowait postinstall skipifsilent
