# Corda para macOS

App de barra de menús en Swift y AppKit, sin dependencias. Cuelga bajo la barra de menús las capturas y lo que se copia. Es la hermana de [Corda para Windows](https://github.com/mr-d0nuT/cuerda-windows), que ya está publicada: mismo diseño y mismo comportamiento, escrita aparte.

El README explica el uso y de qué se ocupa cada archivo. Los comentarios y la documentación van en español. Los textos de la app, en castellano, catalán e inglés, por ese orden y juntos en cada `t("…", "…", "…")`: al cambiar uno, cambia los otros.

## Estado

Compila, y las pruebas y la app funcionan en un MacBook con muesca y macOS 26. Lo que las pruebas no cubren y conviene mirar a mano antes de publicar cambios que lo toquen:

- Una captura (⌘⇧4, y también con ⌃ para copiarla) cuelga **una sola** prenda.
- La cuerda baja al llevar el puntero arriba, al centro, y se recoge al apartarlo. Con dos pantallas y con una app a pantalla completa.
- Arrastrar un archivo desde el Finder (la hoja sustituye a la imagen que trae el Finder), soltarlo y elegir en el menú; arrastrar una prenda a otra app.
- Actualizar desde una versión publicada anterior.
- Los bordes del trackpad con el dedo: los cuatro lados, que el puntero no se mueva y que no salte al usar el Mac con normalidad. También con un Magic Trackpad, al conectarlo y al despertar el Mac.
- Grabar un gesto propio con los dedos y usarlo, también una cadena; que no salte con los gestos de macOS ni al apoyar la mano.
- «Arrancar al iniciar sesión», y los permisos que pide macOS para el Escritorio y el portapapeles.

`swift test` necesita Xcode: las Command Line Tools no traen XCTest. `LineControllerTests` abre la cuerda en pantalla y le manda clics y teclas: con la pantalla dormida o bloqueada falla, porque macOS no manda fotogramas.

Si el trabajo `web` falla al activar Pages, hay que elegir **GitHub Actions** en Settings › Pages del repo.

## Publicar

`VERSION` manda. Cada cambio en `main` compila, prueba el instalador y actualiza la web. Al subir una etiqueta con el mismo número (`v1.0.0`) se crea además la versión con `CordaInstalador.pkg`, `Corda.zip`, `Cuerda.zip` y sus firmas. Antes, pon en `instalador/novedades.md` lo nuevo, en castellano, en catalán (`## En català`) y en inglés (`## In English`): es lo que enseña el aviso de actualización.

Las apps instaladas solo aceptan un `Corda.zip` firmado con la clave privada del secreto `CLAVE_ACTUALIZACIONES`. La pública está en `UpdateSignature`. Hay copia de la privada en el Llavero de quien publica («Cuerda: clave para firmar actualizaciones»). Si se pierde, las versiones instaladas ya no podrán actualizarse solas.

La app lleva firma local, sin cuenta de desarrollador de Apple. Por eso macOS bloquea el instalador la primera vez, y al actualizar puede volver a pedir los permisos. Con un certificado «Developer ID Application» basta ponerlo en la variable `FIRMA` al ejecutar `empaquetar.sh`; faltaría firmar el `.pkg` y notarizarlo.

## El nombre

Hasta la 1.1.0 la app y el repositorio se llamaban Cuerda (`cuerda-macos`). «La cuerda», en minúscula, es el objeto donde se cuelga y en castellano se sigue diciendo así.

- El identificador sigue siendo `io.github.mr-d0nut.cuerda`: la 1.1.0 no acepta otro al actualizarse.
- Cada versión publica además `Cuerda.zip`, la misma app con el nombre viejo por fuera, porque es lo único que sabe buscar la 1.1.0. Al abrirse, `FormerName` le cambia el nombre y muda la carpeta de datos.
- También publica `CuerdaInstalador.pkg`, igual que el otro, para los enlaces directos que ya se habían compartido.
- No crees otro repositorio llamado `cuerda-macos`: GitHub dejaría de redirigir a este, y la 1.1.0 no encontraría las versiones nuevas.

## Decisiones

- Código, diseño, textos e imágenes propios. No copies nada de otras aplicaciones.
- `CordaKit` separa lógica y dibujo de las ventanas: `LineScene` y `FallingArt` no saben nada de AppKit como sistema de ventanas, y las usan igual la app, las pruebas y `CordaArte`.
- En los dibujos, las coordenadas crecen hacia abajo con el origen en la cuerda. Las sombras de CoreGraphics no: se miden en píxeles y hacia arriba.
- La cuerda puede ser más larga que la pantalla. En `LineScene` las posiciones son siempre las de la pantalla y `shift` las mueve todas; las prendas que no se ven no se dibujan.
- Cuando es larga se pinta un velo casi invisible entre las prendas: donde la ventana es transparente, los dos dedos moverían la aplicación de detrás. Si caben todas no se pone, para que los clics entre ellas sigan pasando.
- Solo las doce imágenes más recientes están enteras en memoria (`Garment.lighten`). Las demás guardan una pequeña para dibujarse, `look`, y `picture` las vuelve a leer del archivo.
- Se mueve el contenido y no la ventana, para que no se vea cruzar un monitor colocado encima.
- Los duplicados se detectan comparando todos los píxeles (`Pictures.fingerprint`), no el archivo.
- Todo lo que cuelga y los ajustes están en `~/Library/Application Support/Corda`. Nada se cae solo ni se olvida al salir: solo se va lo que se descuelga. Fijar quita la cruz y protege al vaciar la cuerda.
- De una captura guardada en una carpeta del usuario se hace una copia (`Garment.spare`) por si la borra. Las que solo están en la cuerda (`onlyHere`) van a la papelera al descolgarlas, sin preguntar.
- Un original movido a la cuerda no está en ningún otro sitio. Nunca se borra sin preguntar, y va a la papelera.
- Arrastrar fuera siempre copia. Si se permitiera mover, el Finder se llevaría la captura original.
- Los archivos son hojas de papel (`Garment.isPaper`) y lo demás es tela. Mientras se arrastra uno solo se usa su icono: leerlo antes de que lo suelten podría hacer que macOS pidiera permiso.
- Los bordes del trackpad usan funciones de macOS sin interfaz pública (`SystemLibrary`): no hay otra forma de leer el trackpad entero ni de regular la luz. Si faltan, esa parte deja de estar disponible y la app sigue igual. No piden permisos, y así debe seguir.
- Al bajar la cuerda con el trackpad (`pull`) no se recoge sola ni se hace con el teclado: espera al gesto contrario, a Esc o al atajo.
- `EdgeGestures` descarta ante la duda: es peor cambiar el volumen sin querer que tener que repetir el gesto. Cada motivo de descarte tiene su prueba.
- Los gestos grabados (`StepReader`) piden tres dedos o más, o dos si van encadenados y con algún toque, pausa o círculo (`isEveryday`): lo demás con dos es desplazarse y ampliar. Con uno solo cuentan los dibujos de `Symbol`, que van sin encadenar para no hacer esperar a los demás gestos. Si cambias los límites de `Stroke`, mide con `Finger` (en las pruebas) los aciertos y los que saltan al mover el puntero, y haz lo mismo en la versión de Windows. Un gesto que empieza como otro más largo espera medio segundo; los demás saltan al levantar los dedos.
- Sus funciones tampoco piden permisos, salvo vaciar la papelera (`Trash`), que solo puede hacerlo el Finder: necesita `NSAppleEventsUsageDescription` y `instalador/Corda.entitlements`, y siempre pregunta antes. Por eso no hay ninguna que pulse teclas o coloque ventanas de otras aplicaciones: haría falta el de Accesibilidad, que con la firma local se perdería en cada actualización.
- La zona de soltar se pinta al arrastrar un archivo porque macOS no deja soltar nada donde la ventana es transparente.
