[Setup]
AppId={{8E3C6C3A-4F92-4D90-9F5B-5B1E6E7D4A21}
AppName=Cuerda
AppVersion=2.2.0
AppPublisher=mr-d0nuT
DefaultDirName={localappdata}\Programs\Cuerda
DefaultGroupName=Cuerda
PrivilegesRequired=lowest
CloseApplications=force
RestartApplications=no
OutputDir=..\dist
OutputBaseFilename=CuerdaSetup
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
SetupIconFile=..\src\cuerda.ico
UninstallDisplayIcon={app}\Cuerda.exe

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "catalan"; MessagesFile: "compiler:Languages\Catalan.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
spanish.Shortcuts=Accesos directos:
spanish.Desktop=Crear acceso directo en el escritorio
spanish.Start=Inicio:
spanish.WithWindows=Arrancar Cuerda con Windows (se puede cambiar después en su menú)
spanish.Remove=Desinstalar Cuerda
spanish.OpenNow=Iniciar Cuerda ahora
catalan.Shortcuts=Accessos directes:
catalan.Desktop=Crea un accés directe a l'escriptori
catalan.Start=Inici:
catalan.WithWindows=Arrenca Cuerda amb el Windows (es pot canviar després al seu menú)
catalan.Remove=Desinstal·la Cuerda
catalan.OpenNow=Obre Cuerda ara
english.Shortcuts=Shortcuts:
english.Desktop=Create a desktop shortcut
english.Start=Startup:
english.WithWindows=Start Cuerda with Windows (you can change it later in its menu)
english.Remove=Uninstall Cuerda
english.OpenNow=Start Cuerda now

[Tasks]
Name: "desktopicon"; Description: "{cm:Desktop}"; GroupDescription: "{cm:Shortcuts}"
Name: "startup"; Description: "{cm:WithWindows}"; GroupDescription: "{cm:Start}"; Flags: unchecked

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\Cuerda"; Filename: "{app}\Cuerda.exe"
Name: "{group}\{cm:Remove}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\Cuerda"; Filename: "{app}\Cuerda.exe"; Tasks: desktopicon
Name: "{userstartup}\Cuerda"; Filename: "{app}\Cuerda.exe"; Tasks: startup

[InstallDelete]
Type: files; Name: "{userstartup}\Cuerda.lnk"; Tasks: not startup

[UninstallDelete]
Type: files; Name: "{app}\idioma.txt"
Type: files; Name: "{userstartup}\Cuerda.lnk"

[Run]
Filename: "{app}\Cuerda.exe"; Description: "{cm:OpenNow}"; Flags: nowait postinstall skipifsilent

[Code]
var
  StartupShown: Boolean;

{ Cuerda empieza en el idioma en que se ha instalado. Al actualizarse sola no se toca el que tenga. }
procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssPostInstall) and not WizardSilent then
    SaveStringToFile(ExpandConstant('{app}\idioma.txt'), ActiveLanguage, False);
end;

{ Cuerda se ha cerrado para actualizarse: se vuelve a abrir, también si la instalación ha fallado. }
procedure DeinitializeSetup;
var
  Code: Integer;
begin
  if ExpandConstant('{param:REABRIR|0}') <> '1' then Exit;
  try
    Exec(ExpandConstant('{app}\Cuerda.exe'), '', '', SW_SHOWNORMAL, ewNoWait, Code);
  except
  end;
end;

{ Al actualizar a mano, la casilla refleja lo elegido en el menú de Cuerda, no lo que se marcó al instalar.
  Sin nadie delante manda lo que se pide al lanzar el instalador. }
procedure CurPageChanged(CurPageID: Integer);
begin
  if (CurPageID <> wpSelectTasks) or StartupShown or WizardSilent then Exit;
  StartupShown := True;
  if not FileExists(ExpandConstant('{app}\Cuerda.exe')) then Exit;
  if FileExists(ExpandConstant('{userstartup}\Cuerda.lnk')) then
    WizardSelectTasks('startup')
  else
    WizardSelectTasks('!startup');
end;
