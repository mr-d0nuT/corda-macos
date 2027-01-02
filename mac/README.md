# Corda para Mac

**Tu portapapeles, tendido al sol.**

Corda tiende bajo la barra de menús las capturas que haces y los textos, enlaces, imágenes y archivos que copias. Acerca el puntero arriba y la cuerda baja; apártalo y se recoge. Para macOS 13 o posterior, con Apple Silicon o Intel, en inglés, castellano y catalán, y sin cuentas. Además, si quieres, convierte los bordes del trackpad en mandos de volumen y luz, o en la forma de bajar y subir la cuerda, y te deja grabar tus propios gestos para abrir una aplicación, ver el escritorio y dos docenas de cosas más.

![La cuerda con notas, capturas y un enlace sujetos con pinzas de madera](docs/imagenes/cuerda.png)

Hasta la 1.1.0 se llamaba Cuerda. También hay [Corda para Windows](https://github.com/mr-d0nuT/cuerda-windows).

## Instalar

1. Descarga `CordaInstalador.pkg` desde [Releases](../../releases/latest) y ábrelo. macOS lo bloqueará, porque la app no está firmada con una cuenta de desarrollador de Apple.
2. Entra en **Ajustes del Sistema › Privacidad y seguridad**, baja hasta **Seguridad** y pulsa **Abrir igualmente**.
3. Sigue los pasos. Corda queda en Aplicaciones y se abre sola.

La primera vez te pregunta si quieres que arranque al iniciar sesión. Puedes cambiarlo cuando quieras en su menú, la camiseta de la barra de menús. Ahí están todas las opciones. Para mover el icono, arrástralo con `⌘`.

macOS puede pedirte permiso para que Corda vea la carpeta donde guardas las capturas, que suele ser el Escritorio, y para leer lo que copias. Sin el primero solo cuelga lo que copies; sin el segundo, solo las capturas guardadas.

Corda busca versiones nuevas una vez al día. Cuando hay una, te enseña las novedades y, si pulsas **Actualizar**, la descarga, comprueba su firma, se sustituye y se vuelve a abrir con todo lo que tenías colgado. Después, macOS puede volver a pedirte los permisos. En su menú puedes buscar cuando quieras o desactivar el aviso. **Desde la 1.0.0 hay que pasar a mano**, abriendo el instalador nuevo encima: esa versión aún no sabe actualizarse.

Usa el idioma del Mac: castellano, catalán o, en los demás casos, inglés. Para cambiarlo, elige **Idioma** en su menú.

Para desinstalar, saca antes de la cuerda los originales que hayas movido a ella, sal de Corda y lleva la app a la papelera.

## Cómo se usa

| Con el ratón | |
| :--- | :--- |
| Dejar el puntero arriba del todo, en el centro | Baja la cuerda en esa pantalla |
| Dos dedos a los lados, o la rueda del ratón | Desplaza la cuerda cuando hay más prendas de las que caben en la pantalla; a cada lado pone cuántas quedan |
| Clic en una prenda | La copia |
| Doble clic | Abre la imagen, el enlace o el archivo, o edita la nota |
| Arrastrar a lo largo de la cuerda | Cambia la prenda de sitio; al llevarla al borde, la cuerda avanza |
| Arrastrar hacia abajo | Lleva una copia a otra aplicación o carpeta |
| Soltar un archivo en la cuerda | Lo cuelga donde lo sueltes: pregunta si quieres un acceso directo, mover el original o hacer una copia |
| Clic en la cruz | La prenda se suelta de las pinzas, cae y desaparece |
| Clic en la chincheta, encima de la cruz | La fija o la suelta. Lo fijado no tiene cruz |
| Clic derecho | Copiar el texto de la imagen, guardar, fijar, dejar flotando… |

| Con el teclado | |
| :--- | :--- |
| `⌃` `⌥` `T` | Muestra u oculta la cuerda |
| `⌃` `⌥` `F` | Busca, también dentro de las capturas |
| `⌘` `1` … `9` | Copia una de las nueve primeras sin fijar |
| `←` `→` y `↩` | Recorre la cuerda y copia |
| `⌫` | Descuelga la prenda seleccionada |
| `⌘` `Z` | Deshace lo último que descolgaste, fijaste o cambiaste de sitio |
| `esc` | Recoge la cuerda |

Los atajos sin `⌃` `⌥` funcionan con la cuerda abierta y activa: ábrela con el teclado o haz clic en ella.

![La prenda se suelta de una pinza, luego de la otra, cae y se desvanece](docs/imagenes/caida.png)

## Archivos

![Un PDF arrastrado sobre la cuerda, convertido en una hoja de papel que aparta a las demás prendas](docs/imagenes/soltar.png)

Los archivos no cuelgan como una tela, sino como una hoja de papel, más pequeña y de una sola pinza. Si es un documento se ve su primera página, y si es una foto, la foto entera. Cuando macOS no tiene vista previa, como en un zip o una carpeta, sale su icono. La etiqueta dice el nombre y si es un acceso directo, una copia o el original.

## Los bordes del trackpad

![Un trackpad con sus cuatro bordes marcados: luz de la pantalla a la izquierda, volumen a la derecha, luz del teclado arriba y canciones abajo](docs/imagenes/bordes.png)

Desliza un dedo por un borde y regula lo que tenga asignado; de esquina a esquina va de 0 a 100. Viene desactivado: enciéndelo en el menú de Corda, en **Bordes del trackpad › Activar**, o elige ahí cualquier opción y se enciende solo. No pide ningún permiso.

| De fábrica | |
| :--- | :--- |
| Borde derecho, arriba y abajo | Volumen |
| Borde izquierdo, arriba y abajo | Luz de la pantalla |
| Borde de arriba, a los lados | Luz del teclado |
| Borde de abajo, a los lados y rápido | Canción siguiente o anterior |
| Con `⌥` `⇧` pulsadas | Ajuste fino: cuatro veces más despacio |

Los lados también pueden **bajar y subir la cuerda**: elígelo en el borde izquierdo o en el derecho. Desliza el dedo hacia abajo y la cuerda baja, aunque haya una aplicación a pantalla completa, y se queda ahí sin quitarte el teclado. Desliza hacia arriba y se recoge.

En el mismo menú eliges qué hace cada borde, un doble toque en las esquinas (silenciar, pausar, mostrar la cuerda, bloquear el Mac…), la anchura de la franja, qué parte de los lados cuenta y la fuerza de la vibración. Las esquinas vienen vacías porque, con «Tocar para hacer clic», dos toques también son un doble clic.

Para que no salte sin querer, solo cuenta un dedo solo, que empiece en la franja de fuera y avance recto y pegado al borde. No cuenta si vienes de mover el puntero, si estás escribiendo, si hay un botón pulsado, si se apoya la palma o si hay más dedos. Si aun así te estorba, elige una franja más estrecha o **Solo con fn o ⌥ pulsada**.

Funciona con el trackpad del portátil y con el Magic Trackpad, no con el Magic Mouse. La luz se regula en las pantallas que macOS sabe regular, como la del portátil.

## Tus propios gestos

En el menú de Corda, **Gestos propios › Grabar un gesto…**. Haz el gesto en el trackpad, repítelo para confirmarlo y elige qué hace. Vale con tres, cuatro o cinco dedos: un toque, mantener y soltar, deslizar en cualquier dirección o con esquinas (abajo y a la derecha), un círculo, juntar o separar. Y puedes encadenar hasta cuatro: por ejemplo, dos toques con cuatro dedos.

| | |
| :--- | :--- |
| Ventanas y aplicaciones | Apartar las ventanas y ver el escritorio, ver todas las aplicaciones, ocultar la de delante o las demás, salir de ella |
| Abrir | La aplicación, el archivo, la carpeta o la página web que elijas, o un atajo de la app Atajos |
| El Mac | Herramientas de captura, claro u oscuro, Night Shift, mantenerlo despierto, reposo, wifi, expulsar discos, vaciar la papelera, hora y batería, temporizador |
| Sonido | Silenciar el micrófono, cambiar de altavoz o auriculares, leer en voz alta lo copiado |
| Portapapeles y cuerda | Quitar el formato, copiar un color de la pantalla, copiar o dejar flotando lo último colgado, escribir una nota |

Con dos dedos también se puede, pero solo **encadenando**: por ejemplo, dos toques, o un toque y deslizar hacia abajo. Alguno de los pasos tiene que ser un toque, mantener o un círculo, y cada uno ha de durar menos de un segundo y medio; si no, saltaría al desplazarte o ampliar. Ten en cuenta que macOS hace además lo suyo: cada toque con dos dedos es un clic derecho, y al deslizar se desplaza lo de debajo.

**Con un dedo** puedes dibujar un símbolo: ∞ + ✕ △ □ ☆ ♡. Hazlo grande, de una vez y en menos de dos segundos y medio; la cruz y el aspa, con dos rayas seguidas. Va siempre solo, sin encadenar, y no cuenta si estás arrastrando algo. Mientras dibujas, el puntero también se mueve.

Ningún gesto cuenta mientras escribes, con un botón pulsado o con la palma apoyada. Si macOS ya usa un gesto igual, la ventana te avisa: los toques con cuatro o cinco dedos están siempre libres. Solo una función pide permiso: para vaciar la papelera, macOS te preguntará la primera vez si Corda puede usar el Finder, y quizá otra vez después de actualizar. Además, Corda pregunta siempre antes de borrar.

## Qué se guarda y qué no

- **Todo lo que cuelga se queda** hasta que lo descuelgas, también al reiniciar, y no hay un máximo.
- **Lo fijado** cuelga a la izquierda del nudo, con pinzas rojas. No tiene cruz y no se va con **Descolgar todo lo que no esté fijado**.
- **Las capturas** se quedan en el Escritorio, o donde las guardes, y cuelgan de la cuerda. Si borras el archivo, la prenda sigue: Corda guarda una copia. Con **Guardar las capturas solo en la cuerda** el archivo se muda a la carpeta de Corda y, al descolgarla, va a la papelera. Solo ocurre con Corda abierta, y no con las grabaciones de pantalla.
- **Los archivos que mueves o copias a la cuerda** se guardan en `~/Library/Application Support/Corda/Archivos`. La carpeta se abre desde el menú de Corda.
- Si descuelgas un original que solo está en la cuerda, Corda avisa y te deja devolverlo a su carpeta o llevarlo a la papelera. Al descolgar una copia, el archivo se queda en esa carpeta.
- Un acceso directo solo apunta al archivo: descolgarlo no lo toca. Lo que copias con `⌘` `C` en el Finder cuelga así, hasta seis archivos de una vez.
- Las imágenes copiadas y las copias de las capturas están en `~/Library/Application Support/Corda/Copias`. Al abrir la app se borran las que ya no cuelgan, cuando tienen más de un día.
- Descolgar una captura que está en el Escritorio no borra su archivo.
- Se ignoran las contraseñas que los gestores marcan como privadas.
- Nada de lo que cuelgas sale del Mac. Corda solo se conecta a GitHub, para ver si hay una versión nueva y descargarla si la aceptas. El texto de las capturas se lee con el reconocimiento de macOS.

## Compilar

Hace falta Xcode 15 o posterior.

```sh
swift test                      # pruebas
bash instalador/empaquetar.sh   # crea dist/CordaInstalador.pkg
```

Cada cambio en `main` se compila, se prueba instalándolo en un Mac de GitHub y actualiza la web. Para publicar una versión, cambia `VERSION` y sube una etiqueta con el mismo número, por ejemplo `v1.2.1`. Las novedades que enseña la app salen de `instalador/novedades.md`.

| En `Sources/CordaKit` | De qué se ocupa |
| :--- | :--- |
| `CordaApp` | Arranque: crea las piezas y las conecta |
| `Clothesline`, `Garment` | Qué cuelga, en qué orden, mover, fijar y deshacer |
| `ClipboardInbox`, `ScreenshotInbox` | Entradas: portapapeles y carpeta de capturas |
| `Intake`, `EchoFilter` | Qué se cuelga; evita que una captura salga repetida |
| `LineScene`, `RopeShape`, `GarmentArt`, `PaperArt`, `PinArt`, `Drawing` | La cuerda, el viento y el dibujo de las prendas, las hojas y las pinzas |
| `FallMotion`, `FallingGarment` | La caída al descolgar |
| `LineController`, `LineView`, `FrameClock` | Mostrar, ocultar, ratón, teclado y búsqueda |
| `Storage`, `FileVault` | Ajustes, prendas que duran y archivos guardados en la cuerda |
| `FormerName` | El paso de Cuerda, el nombre de antes, a Corda |
| `Pictures`, `PagePreview`, `TextRecognizer` | Imágenes, primera página de los documentos y lectura de texto |
| `Updater`, `UpdateWindow` | Buscar, comprobar e instalar versiones nuevas |
| `EdgeGestures`, `EdgeSettings` | Reconocer los gestos de los bordes del trackpad y descartar lo demás |
| `Trackpad`, `SystemLevels`, `SystemLibrary` | Leer los dedos y vibrar; volumen, luz de la pantalla y del teclado |
| `EdgeControls`, `TrackpadEdges`, `EdgeMenu`, `LevelArt` | Qué cambia cada gesto, sus opciones y el aviso en pantalla |
| `GestureSteps` | Entender los gestos grabados, encadenarlos y guardarlos |
| `GestureAction`, `GestureRunner` | Las funciones que puede hacer un gesto, y cómo se hacen |
| `GestureWindow`, `GestureMenu` | La ventana para grabarlos y su menú |
| `Language` | Los textos en inglés, castellano y catalán |
| `StatusMenu`, `LoginItem`, `HotKeys`, `Windows` | Menú, arranque, atajos y ventanas auxiliares |
| `DocumentationArt` | Icono e imágenes de esta página |

## Licencia

[MIT](LICENSE)
