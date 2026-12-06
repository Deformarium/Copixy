; Copixy installer — Inno Setup 6 (https://jrsoftware.org/isinfo.php)
; Built by release.cmd (or the GitHub Actions workflow):  ISCC.exe /DAppVersion=2.0 installer\Copixy.iss
; Output: dist\Copixy-Setup.exe
;
; - Installs for the current user by default (%LOCALAPPDATA%\Programs\Copixy, no admin rights needed);
;   the user can pick "install for all users" (Program Files) in the first dialog.
; - Start menu shortcut, optional desktop shortcut, optional "Start with Windows" (same Run entry the app uses).
; - Uninstall removes the autostart entry and the extracted fonts, and asks whether to delete the settings.
;   Screenshots are never touched.

#ifndef AppVersion
  #define AppVersion "2.0"
#endif
#define AppExe "Copixy.exe"
#define RunKey "Software\Microsoft\Windows\CurrentVersion\Run"

[Setup]
AppId={{888DF14A-051E-42C7-A44A-97289F4E418A}
AppName=Copixy
AppVersion={#AppVersion}
AppVerName=Copixy {#AppVersion}
AppPublisher=Deformarium
AppPublisherURL=https://github.com/Deformarium/Copixy
AppSupportURL=https://github.com/Deformarium/Copixy/issues
AppUpdatesURL=https://github.com/Deformarium/Copixy/releases
VersionInfoVersion={#AppVersion}
VersionInfoProductName=Copixy
VersionInfoDescription=Copixy Setup

DefaultDirName={autopf}\Copixy
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
MinVersion=10.0

; the running app holds this mutex (Program.cs): Setup and Uninstall ask to close it first
AppMutex=Deformarium.Copixy.Instance
CloseApplications=yes

SetupIconFile=..\resources\app.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName=Copixy
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
OutputDir=..\dist
OutputBaseFilename=Copixy-Setup

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "french"; MessagesFile: "compiler:Languages\French.isl"
Name: "italian"; MessagesFile: "compiler:Languages\Italian.isl"
Name: "polish"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "ukrainian"; MessagesFile: "compiler:Languages\Ukrainian.isl"

[CustomMessages]
english.StartupGroup=Startup:
russian.StartupGroup=Запуск:
english.AutoStartTask=Start Copixy with Windows
russian.AutoStartTask=Запускать Copixy вместе с Windows
english.DeleteSettings=Also delete Copixy settings?%n%n%1
russian.DeleteSettings=Удалить также настройки Copixy?%n%n%1
german.StartupGroup=Autostart:
german.AutoStartTask=Copixy mit Windows starten
german.DeleteSettings=Auch die Einstellungen von Copixy löschen?%n%n%1
spanish.StartupGroup=Inicio:
spanish.AutoStartTask=Iniciar Copixy con Windows
spanish.DeleteSettings=¿Eliminar también la configuración de Copixy?%n%n%1
french.StartupGroup=Démarrage :
french.AutoStartTask=Lancer Copixy avec Windows
french.DeleteSettings=Supprimer aussi les paramètres de Copixy ?%n%n%1
italian.StartupGroup=Avvio:
italian.AutoStartTask=Avvia Copixy con Windows
italian.DeleteSettings=Eliminare anche le impostazioni di Copixy?%n%n%1
polish.StartupGroup=Uruchamianie:
polish.AutoStartTask=Uruchamiaj Copixy z systemem Windows
polish.DeleteSettings=Usunąć także ustawienia Copixy?%n%n%1
brazilianportuguese.StartupGroup=Inicialização:
brazilianportuguese.AutoStartTask=Iniciar o Copixy com o Windows
brazilianportuguese.DeleteSettings=Excluir também as configurações do Copixy?%n%n%1
turkish.StartupGroup=Başlangıç:
turkish.AutoStartTask=Copixy'yi Windows ile başlat
turkish.DeleteSettings=Copixy ayarları da silinsin mi?%n%n%1
ukrainian.StartupGroup=Запуск:
ukrainian.AutoStartTask=Запускати Copixy разом із Windows
ukrainian.DeleteSettings=Видалити також налаштування Copixy?%n%n%1

[Tasks]
Name: "autostart"; Description: "{cm:AutoStartTask}"; GroupDescription: "{cm:StartupGroup}"
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[InstallDelete]
; an installed copy is never portable
Type: files; Name: "{app}\portable.txt"

[Files]
Source: "..\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Copixy"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\Copixy"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
; the same value Copixy writes itself (Settings.ApplyAutoStart), so the "Start with Windows" checkbox in the app stays in sync
Root: HKCU; Subkey: "{#RunKey}"; ValueType: string; ValueName: "Copixy"; ValueData: """{app}\{#AppExe}"" --tray"; Tasks: autostart

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,Copixy}"; Flags: nowait postinstall skipifsilent

[Code]
var
  AutoStartChecked: Boolean;

function AutoStartRegistered(): Boolean;
var
  V: String;
begin
  Result := RegQueryStringValue(HKCU, '{#RunKey}', 'Copixy', V);
end;

{ On an update, the autostart checkbox shows what is set now (it may have been changed in the app's Settings). }
procedure CurPageChanged(CurPageID: Integer);
begin
  if (CurPageID = wpSelectTasks) and not AutoStartChecked then
  begin
    AutoStartChecked := True;
    if AutoStartRegistered() then
      WizardSelectTasks('autostart')
    else if RegValueExists(HKA, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{888DF14A-051E-42C7-A44A-97289F4E418A}_is1', 'UninstallString') then
      WizardSelectTasks('!autostart');
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssPostInstall) and not WizardIsTaskSelected('autostart') then
    RegDeleteValue(HKCU, '{#RunKey}', 'Copixy');
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  SettingsDir: String;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    RegDeleteValue(HKCU, '{#RunKey}', 'Copixy');
    { fonts the app extracts for the text tool }
    DelTree(ExpandConstant('{localappdata}\Copixy\fonts'), True, True, True);
    RemoveDir(ExpandConstant('{localappdata}\Copixy'));
    SettingsDir := ExpandConstant('{userappdata}\Copixy');
    if DirExists(SettingsDir) and not UninstallSilent() then
      if MsgBox(FmtMessage(CustomMessage('DeleteSettings'), [SettingsDir]), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
        DelTree(SettingsDir, True, True, True);
  end;
end;
