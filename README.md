# Corda

**Tu portapapeles, tendido al sol.**

Corda tiende en el borde superior de la pantalla las capturas que haces, los textos, enlaces, imágenes y archivos que copias, y los archivos que arrastras hasta ella. Acerca el ratón arriba y la cuerda baja; apártalo y se recoge. Para Windows 10 y 11, en castellano y en catalán, sin cuentas.

![La cuerda con notas, capturas y un enlace sujetos con pinzas de madera](docs/imagenes/cuerda.png)

Hasta la 2.2 se llamaba Cuerda. También hay [Corda para Mac](https://github.com/mr-d0nuT/corda-macos).

## Instalar

Descarga `CordaSetup.exe` desde [Releases](../../releases/latest) y ejecútalo. No necesita nada más ni permisos de administrador.

El instalador te pregunta si quieres que arranque con Windows. Puedes cambiarlo cuando quieras con «Arrancar con Windows», en el menú del icono junto al reloj.

### Actualizar

Desde la 2.2, Corda mira una vez al día si hay una versión nueva y te avisa junto al reloj. Si pulsas «Actualizar», la descarga, comprueba que es exactamente la publicada en GitHub, la instala y vuelve a abrirse con todo lo que tenías fijado. En el menú del icono puedes buscarla cuando quieras o desactivar el aviso.

Si tienes una versión anterior, o una Cuerda 2.2 que dice estar al día, descarga el instalador y ejecútalo encima: conserva lo fijado, los archivos y los ajustes.

### Idioma

Corda usa el idioma con el que la instalas. Para cambiarlo, elige «Idioma» en el menú del icono: castellano, catalán o el de Windows.

## Cómo se usa

| Con el ratón | |
| :--- | :--- |
| Dejar el puntero arriba, en el centro | Baja la cuerda en ese monitor |
| Clic en una prenda | La copia |
| Doble clic | Abre la imagen, el enlace o el archivo, o edita la nota |
| Arrastrar por la cuerda | Cambia la prenda de sitio. Al cruzar el nudo, se fija o deja de estar fijada |
| Arrastrar hacia abajo, fuera de la cuerda | Lleva una copia a otra aplicación o carpeta |
| Soltar archivos, enlaces o texto en la cuerda | Los cuelga donde los sueltes |
| Clic en la cruz | La prenda se suelta de las pinzas, cae y desaparece |
| Clic derecho | Copiar el texto de la imagen, guardar, fijar, dejar flotando… |

| Con el teclado | |
| :--- | :--- |
| `Ctrl` + `Alt` + `T` | Muestra u oculta la cuerda |
| `Ctrl` + `Alt` + `F` | Busca, también dentro de las capturas |
| `Ctrl` + `1` … `9` | Copia una de las nueve primeras a la derecha del nudo |
| `←` `→` y `Enter` | Recorre la cuerda y copia |
| `Supr` | Descuelga la prenda seleccionada |
| `Ctrl` + `Z` | Deshace lo último que descolgaste, fijaste o cambiaste de sitio |
| `Esc` | Recoge la cuerda |

Los atajos sin `Alt` funcionan con la cuerda abierta y activa: ábrela con el teclado o haz clic en ella.

![La prenda se suelta de una pinza, luego de la otra, cae y se desvanece](docs/imagenes/caida.png)

## Archivos

![Un PDF con su primera página, un texto, un plano, una imagen, una carpeta y una hoja de cálculo; los apaisados, con dos pinzas](docs/imagenes/archivos.png)

Los archivos no son tela, sino papel: los verticales cuelgan de una pinza y los apaisados de dos, con su nombre debajo. Enseñan la primera página de los PDF, los documentos de Word y los textos, y las fotos y los vídeos en miniatura, con un borde blanco. De los demás tipos se ve la vista previa que tenga Windows o, si no hay, su icono.

Arrastra archivos o carpetas hasta arriba, en el centro de la pantalla. Cuando baje la cuerda, suéltalos y elige:

| | Dónde queda el original | Al descolgar |
| :--- | :--- | :--- |
| **Acceso directo** (flecha azul) | En su sitio | No le pasa nada |
| **Mover el original** (sin marca) | En `Documentos\Corda` | Vuelve a su carpeta |
| **Una copia** (hojas verdes) | En su sitio | La copia va a la papelera pasado un día, la próxima vez que se abra Corda |

- Corda nunca borra un original ni sustituye otro archivo: si el nombre está ocupado, añade un número. Si la carpeta de la que salió ya no existe, el original se queda en `Documentos\Corda`.
- Los archivos movidos y las copias siguen colgados al reiniciar. Un acceso directo, solo si lo fijas.
- Los adjuntos del correo y lo que sale de un `.zip` o del navegador no tienen un original en el disco: se cuelga siempre una copia, sin preguntar.
- Al copiar un archivo con `Ctrl` + `C` cuelga un acceso directo. Con `Ctrl` + `X`, no.

## Qué se guarda y qué no

- Caben doce prendas de paso. Al llegar otra, cae la más antigua. Lo fijado, lo movido y las copias de archivos no cuentan.
- **Lo fijado se queda**: cuelga a la izquierda del nudo, con pinzas rojas, no lo empuja nada y sigue ahí al reiniciar.
- Lo demás se olvida al cerrar Corda. Las imágenes copiadas pasan por `%LOCALAPPDATA%\Corda\Cache`, que se limpia sola al arrancar cuando tienen más de un día.
- Descolgar una captura no borra su archivo de la carpeta de capturas.
- Se ignoran las contraseñas que los gestores marcan como privadas.
- Nada de lo que cuelgas sale del equipo. Corda solo se conecta a GitHub, para mirar si hay una versión nueva y descargarla. El texto de las capturas se lee con el OCR de Windows.

En el menú del icono, junto al reloj, puedes elegir si se cuelgan imágenes, textos, enlaces o archivos copiados. Lo que arrastras a la cuerda se cuelga siempre.

## Compilar

Hace falta el [SDK de .NET 8](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
dotnet run --project src
dotnet run --project tests
```

Cada cambio en `main` pasa las pruebas, genera el instalador, lo publica en Releases con la versión de `src/Corda.csproj` y actualiza la web de `docs`. Al cambiar de versión, cámbiala también en `installer/Corda.iss`.

| Archivo de `src` | De qué se ocupa |
| :--- | :--- |
| `App.cs` | Arranque: crea las piezas y las conecta |
| `Clothesline.cs`, `Garment.cs` | Qué cuelga, en qué orden, fijar y deshacer |
| `ClipboardInbox.cs`, `ScreenshotInbox.cs` | Entradas: portapapeles y carpeta de capturas |
| `Intake.cs`, `EchoFilter.cs` | Qué se cuelga; evita que una captura salga repetida |
| `DroppedData.cs`, `HangChoice.cs` | Lo que se suelta en la cuerda y la pregunta de qué hacer con ello |
| `FileKeeper.cs` | Mover, devolver y copiar archivos |
| `FileLook.cs`, `FileArt.cs` | Primera página, miniatura o icono de un archivo, y su dibujo |
| `LineCanvas.cs`, `RopeShape.cs`, `GarmentArt.cs` | La cuerda, el viento, las pinzas y el dibujo de las prendas |
| `ClothesPin.cs`, `PinVisual.cs` | Las pinzas: una pala delante de la prenda y otra detrás |
| `FallMotion.cs`, `FallingGarment.cs` | La caída al descolgar |
| `MainWindow.cs` | Mostrar, ocultar, ratón, teclado y búsqueda |
| `Storage.cs`, `TextRecognizer.cs`, `Pictures.cs` | Datos en disco, OCR e imágenes |
| `Updater.cs`, `UpdateNotice.cs` | Buscar, comprobar e instalar versiones nuevas, y el aviso |
| `Texts.cs` | Los textos en catalán. Si falta uno, las pruebas fallan |
| `StartupShortcut.cs` | Arrancar con Windows |
| `FormerName.cs` | El paso de Cuerda, el nombre de antes, a Corda |
| `TrayIcon.cs`, `FloatingWindow.cs`, `NoteEditor.cs`, `Theme.cs` | Icono, ventanas auxiliares y colores |
| `Native.cs` | Llamadas a Windows |

### Por qué una captura no sale tres veces

La herramienta Recortes escribe cada recorte dos veces en el portapapeles y además lo guarda como archivo. Corda compara los píxeles de lo que llega: si es la misma imagen, conserva una sola prenda y la enlaza con el archivo definitivo.

## Licencia

[MIT](LICENSE)
