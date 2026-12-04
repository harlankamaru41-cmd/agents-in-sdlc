[Setup]
AppName=HK92
AppVersion=1.0.0
DefaultDirName={autopf}\HK92
DefaultGroupName=HK92
OutputDir=D:\HK92\Publish\Installer_Output
OutputBaseFilename=HK92_Setup
SetupIconFile=D:\HK92\HK92.Desktop\Assets\HK92.ico
UninstallDisplayIcon={app}\HK92.exe
Compression=lzma2
SolidCompression=yes
ArchitecturesInstallIn64BitMode=x64compatible

[Files]
Source: "D:\HK92\Publish\HK92_Release\HK92.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\HK92"; Filename: "{app}\HK92.exe"
Name: "{autodesktop}\HK92"; Filename: "{app}\HK92.exe"

[Run]
Filename: "{app}\HK92.exe"; Description: "Jalankan HK92 sekarang"; Flags: nowait postinstall skipifsilent
