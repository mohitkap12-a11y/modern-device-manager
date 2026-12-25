; Builds the installer. The release workflow passes Arch (x64 or arm64), Version and Files, the folder with the published app.
#ifndef Arch
  #define Arch "x64"
#endif
#ifndef Version
  #define Version "1.0.0"
#endif
#ifndef Files
  #define Files "..\artifacts\" + Arch
#endif
#define Repo "https://github.com/mohitkap12-a11y/modern-device-manager"

[Setup]
AppId={{7C0B7C52-6C0E-4F0B-9E0D-2B1B7B7C5A41}
AppName=Modern Device Manager
AppVersion={#Version}
AppVerName=Modern Device Manager {#Version}
AppPublisher=mohitkap12-a11y
AppPublisherURL={#Repo}
AppSupportURL={#Repo}/issues
AppUpdatesURL={#Repo}/releases
VersionInfoVersion={#Version}
VersionInfoDescription=Modern Device Manager Setup
; Program Files, so that nothing without administrator rights can change an app that runs with them.
PrivilegesRequired=admin
DefaultDirName={autopf}\Modern Device Manager
DisableProgramGroupPage=yes
#if Arch == "arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
#else
; Not x64compatible: an emulated app may not install drivers, so Windows on ARM gets its own installer.
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
#endif
MinVersion=10.0.19041
WizardStyle=modern dynamic
SetupIconFile=..\src\ModernDeviceManager\Assets\app.ico
UninstallDisplayIcon={app}\ModernDeviceManager.exe
UninstallDisplayName=Modern Device Manager
Compression=lzma2/max
SolidCompression=yes
OutputDir=..\artifacts\release
OutputBaseFilename=ModernDeviceManager-{#Version}-{#Arch}-setup

[Tasks]
Name: desktopicon; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[InstallDelete]
; An update must not leave files of the version before it behind.
Type: filesandordirs; Name: "{app}\*"

[Files]
Source: "{#Files}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Modern Device Manager"; Filename: "{app}\ModernDeviceManager.exe"
Name: "{autodesktop}\Modern Device Manager"; Filename: "{app}\ModernDeviceManager.exe"; Tasks: desktopicon

[Run]
; shellexec, because the app asks for its own administrator rights.
Filename: "{app}\ModernDeviceManager.exe"; Description: "{cm:LaunchProgram,Modern Device Manager}"; Flags: nowait postinstall skipifsilent shellexec
