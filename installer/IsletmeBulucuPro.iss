#define AppName "İşletme Bulucu Pro"
#ifndef AppVersion
#define AppVersion "1.0.0"
#endif
[Setup]
AppId={{3A2434D1-5DF5-42E1-A93D-3E4829B5A4D1}
AppName={#AppName}
AppVersion={#AppVersion}
DefaultDirName={autopf}\Isletme Bulucu Pro
DefaultGroupName={#AppName}
OutputDir=artifacts
OutputBaseFilename=IsletmeBulucuPro-Setup-win-x64
ArchitecturesInstallIn64BitMode=x64
PrivilegesRequired=admin
UninstallDisplayIcon={app}\IsletmeBulucuPro.exe
SetupIconFile=installer\app.ico
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
LanguageDetectionMethod=none
WizardLanguage=tr
[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"
[Tasks]
Name: "desktopicon"; Description: "Masaüstü kısayolu oluştur"; Flags: unchecked
[Files]
Source: "artifacts\portable\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{group}\İşletme Bulucu Pro"; Filename: "{app}\IsletmeBulucuPro.exe"
Name: "{autodesktop}\İşletme Bulucu Pro"; Filename: "{app}\IsletmeBulucuPro.exe"; Tasks: desktopicon
[Dirs]
Name: "{localappdata}\IsletmeBulucuPro"; Flags: uninsneveruninstall
