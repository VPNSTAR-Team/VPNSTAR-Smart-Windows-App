; Inno Setup script - builds "VPNSTAR Smart Windows App.exe"
#define MyAppName "VPN STAR"
#define MyAppVersion "1.3.4"

[Setup]
AppId={{7B1A5C3E-4D2F-4B8A-9E61-5C0A2F7D3B14}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher=VPN STAR
AppPublisherURL=https://www.vipshopstar.com
AppSupportURL=https://www.vipshopstar.com
DefaultDirName={autopf}\VPNSTAR
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
OutputDir=installer-out
OutputBaseFilename=VPNSTAR Smart Windows App
SetupIconFile=src\Assets\app.ico
UninstallDisplayIcon={app}\VPNSTAR.exe
UninstallDisplayName={#MyAppName}
Compression=lzma2
SolidCompression=yes
PrivilegesRequired=admin
WizardStyle=modern
VersionInfoVersion={#MyAppVersion}
VersionInfoCompany=VPN STAR
VersionInfoDescription=VPN STAR Smart Windows App Setup
VersionInfoCopyright=Copyright (c) VPN STAR
VersionInfoProductVersion={#MyAppVersion}
AppCopyright=Copyright (c) VPN STAR
VersionInfoProductName={#MyAppName}

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "out\VPNSTAR.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\VPNSTAR.exe"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\VPNSTAR.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\VPNSTAR.exe"; Description: "{cm:LaunchProgram,{#MyAppName}}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{sys}\rasdial.exe"; Parameters: """VPNSTAR"" /disconnect"; Flags: runhidden; RunOnceId: "VpnStarHangup"
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""VPNSTAR-KS"""; Flags: runhidden; RunOnceId: "VpnStarKillSwitch"

[Code]
function IsDotNet45Installed: Boolean;
var
  Release: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', Release)
            and (Release >= 378389);
end;

function InitializeSetup: Boolean;
var
  ErrorCode: Integer;
begin
  Result := True;
  if not IsDotNet45Installed then
  begin
    if MsgBox('VPN STAR needs Microsoft .NET Framework 4.5 or newer (4.8 recommended).' + #13#10 +
              'It is already included in Windows 10 and Windows 11, but not in Windows 7.' + #13#10#13#10 +
              'Open the download page now? Run this setup again after installing it.',
              mbConfirmation, MB_YESNO) = IDYES then
      ShellExec('open', 'https://dotnet.microsoft.com/download/dotnet-framework/net48', '', '', SW_SHOWNORMAL, ewNoWait, ErrorCode);
    Result := False;
  end;
end;
