[Setup]
AppId={{8E3C6C3A-4F92-4D90-9F5B-5B1E6E7D4A21}
AppName=Cuerda
AppVersion=2.1.0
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
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Crear acceso directo en el escritorio"; GroupDescription: "Accesos directos:"
Name: "startup"; Description: "Arrancar Cuerda con Windows (se puede cambiar después en su menú)"; GroupDescription: "Inicio:"; Flags: unchecked

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\Cuerda"; Filename: "{app}\Cuerda.exe"
Name: "{group}\Desinstalar Cuerda"; Filename: "{uninstallexe}"
Name: "{autodesktop}\Cuerda"; Filename: "{app}\Cuerda.exe"; Tasks: desktopicon
Name: "{userstartup}\Cuerda"; Filename: "{app}\Cuerda.exe"; Tasks: startup

[InstallDelete]
Type: files; Name: "{userstartup}\Cuerda.lnk"; Tasks: not startup

[UninstallDelete]
Type: files; Name: "{userstartup}\Cuerda.lnk"

[Run]
Filename: "{app}\Cuerda.exe"; Description: "Iniciar Cuerda ahora"; Flags: nowait postinstall skipifsilent

[Code]
var
  StartupShown: Boolean;

{ Al actualizar, la casilla refleja lo elegido en el menú de Cuerda, no lo que se marcó al instalar. }
procedure CurPageChanged(CurPageID: Integer);
begin
  if (CurPageID <> wpSelectTasks) or StartupShown then Exit;
  StartupShown := True;
  if not FileExists(ExpandConstant('{app}\Cuerda.exe')) then Exit;
  if FileExists(ExpandConstant('{userstartup}\Cuerda.lnk')) then
    WizardSelectTasks('startup')
  else
    WizardSelectTasks('!startup');
end;
