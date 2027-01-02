; La misma versión para las dos Cordas.
#define Version Trim(FileRead(FileOpen(AddBackslash(SourcePath) + "..\..\VERSION")))

[Setup]
AppId={{8E3C6C3A-4F92-4D90-9F5B-5B1E6E7D4A21}
AppName=Corda
AppVersion={#Version}
AppPublisher=mr-d0nuT
DefaultDirName={localappdata}\Programs\Corda
DefaultGroupName=Corda
; Hasta la 2.2 se llamaba Cuerda. El AppId es el mismo, así que se instala encima, en su carpeta.
UsePreviousGroup=no
PrivilegesRequired=lowest
CloseApplications=force
RestartApplications=no
OutputDir=..\dist
OutputBaseFilename=CordaSetup
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
SetupIconFile=..\src\corda.ico
UninstallDisplayIcon={app}\Corda.exe

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "catalan"; MessagesFile: "compiler:Languages\Catalan.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
spanish.Shortcuts=Accesos directos:
spanish.Desktop=Crear acceso directo en el escritorio
spanish.Start=Inicio:
spanish.WithWindows=Arrancar Corda con Windows (se puede cambiar después en su menú)
spanish.Remove=Desinstalar Corda
spanish.OpenNow=Iniciar Corda ahora
catalan.Shortcuts=Accessos directes:
catalan.Desktop=Crea un accés directe a l'escriptori
catalan.Start=Inici:
catalan.WithWindows=Arrenca Corda amb el Windows (es pot canviar després al seu menú)
catalan.Remove=Desinstal·la Corda
catalan.OpenNow=Obre Corda ara
english.Shortcuts=Shortcuts:
english.Desktop=Create a desktop shortcut
english.Start=Startup:
english.WithWindows=Start Corda with Windows (you can change it later in its menu)
english.Remove=Uninstall Corda
english.OpenNow=Start Corda now

[Tasks]
Name: "desktopicon"; Description: "{cm:Desktop}"; GroupDescription: "{cm:Shortcuts}"
Name: "startup"; Description: "{cm:WithWindows}"; GroupDescription: "{cm:Start}"; Flags: unchecked

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\Corda"; Filename: "{app}\Corda.exe"
Name: "{group}\{cm:Remove}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\Corda"; Filename: "{app}\Corda.exe"; Tasks: desktopicon
Name: "{userstartup}\Corda"; Filename: "{app}\Corda.exe"; Tasks: startup

[InstallDelete]
Type: files; Name: "{userstartup}\Corda.lnk"; Tasks: not startup
; Lo que dejó con el nombre de antes.
Type: files; Name: "{app}\Cuerda.exe"
Type: files; Name: "{userstartup}\Cuerda.lnk"
Type: files; Name: "{autodesktop}\Cuerda.lnk"
Type: files; Name: "{autoprograms}\Cuerda\*.lnk"
Type: dirifempty; Name: "{autoprograms}\Cuerda"

[UninstallDelete]
Type: files; Name: "{app}\idioma.txt"
Type: files; Name: "{userstartup}\Corda.lnk"

[Run]
Filename: "{app}\Corda.exe"; Description: "{cm:OpenNow}"; Flags: nowait postinstall skipifsilent

[Code]
var
  StartupShown: Boolean;

{ Corda empieza en el idioma en que se ha instalado. Al actualizarse sola no se toca el que tenga. }
procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssPostInstall) and not WizardSilent then
    SaveStringToFile(ExpandConstant('{app}\idioma.txt'), ActiveLanguage, False);
end;

{ Corda se ha cerrado para actualizarse: se vuelve a abrir, también si la instalación ha fallado. }
procedure DeinitializeSetup;
var
  Code: Integer;
begin
  if ExpandConstant('{param:REABRIR|0}') <> '1' then Exit;
  try
    if not Exec(ExpandConstant('{app}\Corda.exe'), '', '', SW_SHOWNORMAL, ewNoWait, Code) then
      Exec(ExpandConstant('{app}\Cuerda.exe'), '', '', SW_SHOWNORMAL, ewNoWait, Code);
  except
  end;
end;

{ Al actualizar a mano, la casilla refleja lo elegido en el menú de Corda, no lo que se marcó al instalar.
  Sin nadie delante manda lo que se pide al lanzar el instalador. }
procedure CurPageChanged(CurPageID: Integer);
begin
  if (CurPageID <> wpSelectTasks) or StartupShown or WizardSilent then Exit;
  StartupShown := True;
  if not FileExists(ExpandConstant('{app}\Corda.exe')) and not FileExists(ExpandConstant('{app}\Cuerda.exe')) then Exit;
  if FileExists(ExpandConstant('{userstartup}\Corda.lnk')) or FileExists(ExpandConstant('{userstartup}\Cuerda.lnk')) then
    WizardSelectTasks('startup')
  else
    WizardSelectTasks('!startup');
end;
