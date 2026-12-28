# Cuerda

**Tu portapapeles, tendido al sol.**

Cuerda tiende en el borde superior de la pantalla las capturas que haces y los textos, enlaces e imágenes que copias. Acerca el ratón arriba y la cuerda baja; apártalo y se recoge. Para Windows 10 y 11, sin conexión y sin cuentas.

![La cuerda con notas, capturas y un enlace sujetos con pinzas de madera](docs/imagenes/cuerda.png)

## Instalar

Descarga `CuerdaSetup.exe` desde [Releases](../../releases/latest) y ejecútalo. No necesita nada más ni permisos de administrador.

El instalador te pregunta si quieres que arranque con Windows. Puedes cambiarlo cuando quieras con «Arrancar con Windows», en el menú del icono junto al reloj.

Si ya tenías Cuerda, instálala encima: el instalador cierra la versión abierta y la sustituye.

## Cómo se usa

| Con el ratón | |
| :--- | :--- |
| Dejar el puntero arriba, en el centro | Baja la cuerda en ese monitor |
| Clic en una prenda | La copia |
| Doble clic | Abre la imagen o el enlace, o edita la nota |
| Arrastrar | Lleva una copia a otra aplicación o carpeta |
| Clic en la cruz | La prenda se suelta de las pinzas, cae y desaparece |
| Clic derecho | Copiar el texto de la imagen, guardar, fijar, dejar flotando… |

| Con el teclado | |
| :--- | :--- |
| `Ctrl` + `Alt` + `T` | Muestra u oculta la cuerda |
| `Ctrl` + `Alt` + `F` | Busca, también dentro de las capturas |
| `Ctrl` + `1` … `9` | Copia una de las nueve más recientes |
| `←` `→` y `Enter` | Recorre la cuerda y copia |
| `Supr` | Descuelga la prenda seleccionada |
| `Ctrl` + `Z` | Devuelve lo último que descolgaste o fijaste |
| `Esc` | Recoge la cuerda |

Los atajos sin `Alt` funcionan con la cuerda abierta y activa: ábrela con el teclado o haz clic en ella.

![La prenda se suelta de una pinza, luego de la otra, cae y se desvanece](docs/imagenes/caida.png)

## Qué se guarda y qué no

- Caben doce prendas sueltas. Al llegar otra, cae la más antigua.
- **Lo fijado se queda**: cuelga a la izquierda del nudo, con pinzas rojas, no lo empuja nada y sigue ahí al reiniciar.
- Lo demás se olvida al cerrar Cuerda. Las imágenes copiadas pasan por `%LOCALAPPDATA%\Cuerda\Cache`, que se limpia sola al arrancar cuando tienen más de un día.
- Descolgar una captura no borra su archivo de la carpeta de capturas.
- Se ignoran las contraseñas que los gestores marcan como privadas.
- Nada sale del equipo. El texto de las capturas se lee con el OCR de Windows.

En el menú del icono, junto al reloj, puedes elegir si se cuelgan imágenes, textos o enlaces.

## Compilar

Hace falta el [SDK de .NET 8](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
dotnet run --project src
dotnet run --project tests
```

Cada cambio en `main` pasa las pruebas, genera el instalador, lo publica en Releases con la versión de `src/Cuerda.csproj` y actualiza la web de `docs`. Al cambiar de versión, cámbiala también en `installer/Cuerda.iss`.

| Archivo de `src` | De qué se ocupa |
| :--- | :--- |
| `App.cs` | Arranque: crea las piezas y las conecta |
| `Clothesline.cs`, `Garment.cs` | Qué cuelga, en qué orden, fijar y deshacer |
| `ClipboardInbox.cs`, `ScreenshotInbox.cs` | Entradas: portapapeles y carpeta de capturas |
| `Intake.cs`, `EchoFilter.cs` | Qué se cuelga; evita que una captura salga repetida |
| `LineCanvas.cs`, `RopeShape.cs`, `GarmentArt.cs` | La cuerda, el viento y el dibujo de las prendas |
| `FallMotion.cs`, `FallingGarment.cs` | La caída al descolgar |
| `MainWindow.cs` | Mostrar, ocultar, ratón, teclado y búsqueda |
| `Storage.cs`, `TextRecognizer.cs`, `Pictures.cs` | Datos en disco, OCR e imágenes |
| `StartupShortcut.cs` | Arrancar con Windows |
| `TrayIcon.cs`, `FloatingWindow.cs`, `NoteEditor.cs`, `Theme.cs` | Icono, ventanas auxiliares y colores |
| `Native.cs` | Llamadas a Windows |

### Por qué una captura no sale tres veces

La herramienta Recortes escribe cada recorte dos veces en el portapapeles y además lo guarda como archivo. Cuerda compara los píxeles de lo que llega: si es la misma imagen, conserva una sola prenda y la enlaza con el archivo definitivo.

## Licencia

[MIT](LICENSE)
