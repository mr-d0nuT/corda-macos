[Setup]
AppId={{8E3C6C3A-4F92-4D90-9F5B-5B1E6E7D4A21}
AppName=Cuerda
AppVersion=1.0.1
AppPublisher=Open Source (Inspirado en Tendedero)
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
Name: "startup"; Description: "Iniciar Cuerda automáticamente al encender Windows"; GroupDescription: "Inicio:"; Flags: unchecked

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\Cuerda"; Filename: "{app}\Cuerda.exe"
Name: "{group}\Desinstalar Cuerda"; Filename: "{uninstallexe}"
Name: "{autodesktop}\Cuerda"; Filename: "{app}\Cuerda.exe"; Tasks: desktopicon
Name: "{userstartup}\Cuerda"; Filename: "{app}\Cuerda.exe"; Tasks: startup

[Run]
Filename: "{app}\Cuerda.exe"; Description: "Iniciar Cuerda ahora"; Flags: nowait postinstall skipifsilent
