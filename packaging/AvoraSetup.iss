; Avora Standalone Offline Installer (Inno Setup 6)
; Silent install:   AvoraSetup-1.0.0.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-
; Silent uninstall: unins000.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART

#ifndef MyAppVersion
  #define MyAppVersion "1.0.0"
#endif

#ifndef SourceDir
  #define SourceDir "..\src\App.UI\bin\Release\net8.0-windows10.0.19041.0\win-x64\publish"
#endif

[Setup]
AppId={{6D6A6C90-4A47-4B8F-9C2E-8A7E9B41F047}
AppName=Avora
AppVersion={#MyAppVersion}
AppVerName=Avora {#MyAppVersion}
AppPublisher=VoidRanger-47
AppPublisherURL=https://github.com/VoidRanger-47/Avora
AppSupportURL=https://github.com/VoidRanger-47/Avora/issues
AppUpdatesURL=https://github.com/VoidRanger-47/Avora/releases
DefaultDirName={localappdata}\Programs\Avora
DefaultGroupName=Avora
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
OutputDir=dist
OutputBaseFilename=AvoraSetup-{#MyAppVersion}
SetupIconFile=..\src\App.UI\Assets\Avora.ico
UninstallDisplayIcon={app}\Avora.exe
UninstallDisplayName=Avora
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional icons:"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\src\AvoraIslandLite\bin\AvoraIsland.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Avora"; Filename: "{app}\Avora.exe"
Name: "{autodesktop}\Avora"; Filename: "{app}\Avora.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Avora.exe"; Description: "Launch Avora"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{app}\AvoraIsland.exe"; Parameters: "--restore-taskbar"; Flags: runhidden skipifdoesntexist; RunOnceId: "RestoreTaskbar"
Filename: "{app}\AvoraIsland.exe"; Parameters: "--quit"; Flags: runhidden skipifdoesntexist; RunOnceId: "QuitIsland"

[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  ResultCode: Integer;
begin
  if CurUninstallStep = usUninstall then
  begin
    if FileExists(ExpandConstant('{app}\AvoraIsland.exe')) then
    begin
      Exec(ExpandConstant('{app}\AvoraIsland.exe'), '--restore-taskbar', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
      Exec(ExpandConstant('{app}\AvoraIsland.exe'), '--quit', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    end;
  end;
end;
