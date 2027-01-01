# Corda

**Tu portapapeles, tendido al sol.**

Corda tiende en el borde superior de la pantalla las capturas que haces, los textos, enlaces, imágenes y archivos que copias, y los archivos que arrastras hasta ella. Acerca el ratón arriba y la cuerda baja; apártalo y se recoge. Para Windows 10 y 11, en castellano, catalán e inglés, y sin cuentas. Además, si quieres, convierte los bordes del panel táctil en mandos de volumen y luz, o en la forma de bajar y subir la cuerda, y te deja grabar tus propios gestos para abrir una aplicación, ver el escritorio y dos docenas de cosas más.

![La cuerda con notas, capturas y un enlace sujetos con pinzas de madera](docs/imagenes/cuerda.png)

Hasta la 2.2 se llamaba Cuerda. También hay [Corda para Mac](https://github.com/mr-d0nuT/corda-macos).

## Instalar

Descarga `CordaSetup.exe` desde [Releases](../../releases/latest) y ejecútalo. No necesita nada más ni permisos de administrador.

El instalador te pregunta si quieres que arranque con Windows. Puedes cambiarlo cuando quieras con «Arrancar con Windows», en el menú del icono junto al reloj.

### Actualizar

Desde la 2.2, Corda mira una vez al día si hay una versión nueva y te avisa junto al reloj. Si pulsas «Actualizar», la descarga, comprueba que es exactamente la publicada en GitHub, la instala y vuelve a abrirse con todo lo que tenías colgado. En el menú del icono puedes buscarla cuando quieras o desactivar el aviso.

Si tienes una versión anterior, o una Cuerda 2.2 que dice estar al día, descarga el instalador y ejecútalo encima: conserva lo colgado, los archivos y los ajustes.

### Idioma

Corda usa el idioma con el que la instalas. Para cambiarlo, elige «Idioma» en el menú del icono: castellano, catalán, inglés o el de Windows. Si Windows está en otro idioma, sale en inglés.

## Cómo se usa

| Con el ratón | |
| :--- | :--- |
| Dejar el puntero arriba, en el centro | Baja la cuerda en ese monitor |
| Dos dedos a los lados, o la rueda del ratón | Desplaza la cuerda cuando hay más prendas de las que caben en la pantalla; a cada lado pone cuántas quedan |
| Clic en una prenda | La copia |
| Doble clic | Abre la imagen, el enlace o el archivo, o edita la nota |
| Arrastrar por la cuerda | Cambia la prenda de sitio. Al cruzar el nudo, se fija o deja de estar fijada; al llevarla al borde, la cuerda avanza |
| Arrastrar hacia abajo, fuera de la cuerda | Lleva una copia a otra aplicación o carpeta |
| Soltar archivos, enlaces o texto en la cuerda | Los cuelga donde los sueltes |
| Clic en la cruz | La prenda se suelta de las pinzas, cae y desaparece |
| Clic en la chincheta, encima de la cruz | La fija o la suelta. Lo fijado no tiene cruz |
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
- Los adjuntos del correo y lo que sale de un `.zip` o del navegador no tienen un original en el disco: se cuelga siempre una copia, sin preguntar.
- Al copiar un archivo con `Ctrl` + `C` cuelga un acceso directo. Con `Ctrl` + `X`, no.

## Los bordes del panel táctil

![El aviso en pantalla: una pinza que corre por una cuerda corta marca el volumen o la luz](docs/imagenes/nivel.png)

Desliza un dedo por un borde y regula lo que tenga asignado; de esquina a esquina va de 0 a 100. Viene desactivado: enciéndelo en el menú del icono, en «Bordes del panel táctil › Activar», o elige ahí cualquier opción y se enciende solo.

| De fábrica | |
| :--- | :--- |
| Borde derecho, arriba y abajo | Volumen |
| Borde izquierdo, arriba y abajo | Luz de la pantalla |
| Borde de abajo, a los lados y rápido | Canción siguiente o anterior |
| Con `Ctrl` pulsada | Ajuste fino: cuatro veces más despacio |

Los lados también pueden **bajar y subir la cuerda**: elígelo en el borde izquierdo o en el derecho. Desliza el dedo hacia abajo y la cuerda baja, aunque haya un vídeo o una presentación a pantalla completa, y se queda ahí sin quitarte el teclado. Desliza hacia arriba y se recoge.

En el mismo menú eliges qué hace cada borde, un doble toque en las esquinas (silenciar, pausar, mostrar la cuerda, bloquear el equipo…), la anchura de la franja y qué parte de los lados cuenta. Las esquinas vienen vacías porque dos toques también son un doble clic.

Para que no salte sin querer, solo cuenta un dedo solo, que empiece en la franja de fuera y avance recto y pegado al borde. No cuenta si vienes de mover el puntero, si estás escribiendo, si hay un botón pulsado, si se apoya la palma o si hay más dedos. Si aun así te estorba, elige una franja más estrecha o «Solo con Mayús pulsada».

Hace falta un panel táctil de precisión, como el de casi todos los portátiles con Windows 10 u 11. La luz solo se regula en la pantalla del portátil. Si tu portátil ya trae gestos propios en los bordes, usa unos u otros.

## Tus propios gestos

En el menú del icono, «Gestos propios › Grabar un gesto…». Haz el gesto en el panel táctil, repítelo para confirmarlo y elige qué hace. Vale con tres, cuatro o cinco dedos: un toque, mantener y soltar, deslizar en cualquier dirección o con esquinas (abajo y a la derecha), un círculo, juntar o separar. Y puedes encadenar hasta cuatro: por ejemplo, dos toques con cinco dedos.

| | |
| :--- | :--- |
| Ventanas | Minimizar todo y ver el escritorio, menú Inicio, minimizar la de delante o las demás, cerrarla |
| Abrir y teclear | La aplicación, el archivo, la carpeta o la página web que elijas, o pulsar un atajo de teclado |
| El equipo | Recortar la pantalla, claro u oscuro, ajustes rápidos, mantenerlo despierto, suspender, wifi, expulsar memorias USB, vaciar la papelera, hora y batería, temporizador |
| Sonido | Silenciar el micrófono, cambiar de altavoz o auriculares, leer en voz alta lo copiado |
| Portapapeles y cuerda | Quitar el formato, copiar el color que hay bajo el puntero, copiar o dejar flotando lo último colgado, escribir una nota |

Con dos dedos también se puede, pero solo **encadenando**: por ejemplo, dos toques, o un toque y deslizar hacia abajo. Alguno de los pasos tiene que ser un toque, mantener o un círculo, y cada uno ha de durar menos de un segundo y medio; si no, saltaría al desplazarte o ampliar. Ten en cuenta que Windows hace además lo suyo: cada toque con dos dedos es un clic derecho, y al deslizar se desplaza lo de debajo.

**Con un dedo** puedes dibujar un símbolo: ∞ + ✕ △ □ ☆ ♡. Hazlo grande, de una vez y en menos de dos segundos y medio; la cruz y el aspa, con dos rayas seguidas. Va siempre solo, sin encadenar, y no cuenta si estás arrastrando algo. Mientras dibujas, el puntero también se mueve.

Ningún gesto cuenta mientras escribes, con un botón pulsado o con la palma apoyada. Windows ya usa muchos gestos de tres y cuatro dedos: si coincide, la ventana te avisa. Los de cinco dedos están libres, si tu panel los distingue. Vaciar la papelera pregunta siempre antes de borrar.

## Qué se guarda y qué no

- **Todo lo que cuelga se queda** hasta que lo descuelgas, también al reiniciar, y no hay un máximo.
- **Lo fijado** cuelga a la izquierda del nudo, con pinzas rojas. No tiene cruz y no se va con «Descolgar todo lo que no esté fijado».
- **Las capturas** se quedan en su carpeta y cuelgan de la cuerda. Si borras el archivo, la prenda sigue: Corda guarda una copia. Con «Guardar las capturas solo en la cuerda» el archivo se muda a la carpeta de Corda y, al descolgarla, va a la papelera. Solo ocurre con Corda abierta y con capturas recién hechas.
- Las imágenes copiadas y las copias de las capturas están en `%LOCALAPPDATA%\Corda\Cache`. Al abrir Corda se borran las que ya no cuelgan, cuando tienen más de un día.
- Descolgar una captura que está en su carpeta no borra el archivo.
- Se ignoran las contraseñas que los gestores marcan como privadas.
- Nada de lo que cuelgas sale del equipo. Corda solo se conecta a GitHub, para mirar si hay una versión nueva y descargarla. El texto de las capturas se lee con el OCR de Windows.

En el menú del icono, junto al reloj, puedes elegir si se cuelgan imágenes, textos, enlaces o archivos copiados. Lo que arrastras a la cuerda se cuelga siempre.

## Compilar

Hace falta el [SDK de .NET 8](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
dotnet run --project src
dotnet run --project tests
dotnet run --project tests -- imagenes CARPETA   # las del README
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
| `EdgeGestures.cs`, `EdgeSettings.cs` | Reconocer los gestos de los bordes del panel táctil y descartar lo demás |
| `Touchpad.cs`, `SystemLevels.cs` | Leer los dedos; volumen, luz de la pantalla y órdenes de Windows |
| `EdgeControls.cs`, `EdgeMenu.cs`, `LevelPanel.cs` | Qué cambia cada gesto, sus opciones y el aviso en pantalla |
| `GestureSteps.cs` | Entender los gestos grabados, encadenarlos y guardarlos |
| `GestureActions.cs`, `GestureRunner.cs` | Las funciones que puede hacer un gesto, y cómo se hacen |
| `GestureWindow.cs`, `GestureMenu.cs` | La ventana para grabarlos y su menú |
| `Storage.cs`, `TextRecognizer.cs`, `Pictures.cs` | Datos en disco, OCR e imágenes |
| `Updater.cs`, `UpdateNotice.cs` | Buscar, comprobar e instalar versiones nuevas, y el aviso |
| `Texts.cs` | Los textos en catalán y en inglés. Si falta uno, las pruebas fallan |
| `StartupShortcut.cs` | Arrancar con Windows |
| `FormerName.cs` | El paso de Cuerda, el nombre de antes, a Corda |
| `TrayIcon.cs`, `FloatingWindow.cs`, `NoteEditor.cs`, `Theme.cs` | Icono, ventanas auxiliares y colores |
| `Native.cs` | Llamadas a Windows |

### Por qué una captura no sale tres veces

La herramienta Recortes escribe cada recorte dos veces en el portapapeles y además lo guarda como archivo. Corda compara los píxeles de lo que llega: si es la misma imagen, conserva una sola prenda y la enlaza con el archivo definitivo.

## Licencia

[MIT](LICENSE)
