# Cuerda para macOS

App de barra de menús en Swift y AppKit, sin dependencias. Cuelga bajo la barra de menús las capturas y lo que se copia. Es la hermana de [cuerda-windows](https://github.com/mr-d0nuT/cuerda-windows), que ya está publicada: mismo diseño y mismo comportamiento, escrita aparte.

El README explica el uso y de qué se ocupa cada archivo. La app, los textos y los comentarios van en español.

## Estado

Compila, y las pruebas y la app funcionan en un MacBook con muesca y macOS 26. Lo que las pruebas no cubren y conviene mirar a mano antes de publicar cambios que lo toquen:

- Una captura (⌘⇧4, y también con ⌃ para copiarla) cuelga **una sola** prenda.
- La cuerda baja al llevar el puntero arriba, al centro, y se recoge al apartarlo. Con dos pantallas y con una app a pantalla completa.
- Soltar un archivo desde el Finder y elegir en el menú; arrastrar una prenda a otra app.
- «Arrancar al iniciar sesión», y los permisos que pide macOS para el Escritorio y el portapapeles.

`swift test` necesita Xcode: las Command Line Tools no traen XCTest. `LineControllerTests` abre la cuerda en pantalla y le manda clics y teclas.

Si el trabajo `web` falla al activar Pages, hay que elegir **GitHub Actions** en Settings › Pages del repo.

## Publicar

`VERSION` manda. Cada cambio en `main` compila, prueba el instalador y actualiza la web. Al subir una etiqueta con el mismo número (`v1.0.0`) se crea además la versión con `CuerdaInstalador.pkg`. Aún no hay ninguna publicada, así que el botón de descarga de la web no funcionará hasta entonces.

La app lleva firma local, sin cuenta de desarrollador de Apple. Por eso macOS bloquea el instalador la primera vez, y al actualizar puede volver a pedir los permisos. Con un certificado «Developer ID Application» basta ponerlo en la variable `FIRMA` al ejecutar `empaquetar.sh`; faltaría firmar el `.pkg` y notarizarlo.

## Decisiones

- Código, diseño, textos e imágenes propios. No copies nada de otras aplicaciones.
- `CuerdaKit` separa lógica y dibujo de las ventanas: `LineScene` y `FallingArt` no saben nada de AppKit como sistema de ventanas, y las usan igual la app, las pruebas y `CuerdaArte`.
- En los dibujos, las coordenadas crecen hacia abajo con el origen en la cuerda. Las sombras de CoreGraphics no: se miden en píxeles y hacia arriba.
- Se mueve el contenido y no la ventana, para que no se vea cruzar un monitor colocado encima.
- Los duplicados se detectan comparando todos los píxeles (`Pictures.fingerprint`), no el archivo.
- Lo fijado, los archivos guardados y los ajustes están en `~/Library/Application Support/Cuerda`. Lo demás se olvida al salir.
- Un original movido a la cuerda no está en ningún otro sitio. Nunca se borra sin preguntar, y va a la papelera; tampoco se cae al llenarse la cuerda.
- Arrastrar fuera siempre copia. Si se permitiera mover, el Finder se llevaría la captura original.
- La zona de soltar se pinta al arrastrar un archivo porque macOS no deja soltar nada donde la ventana es transparente.
