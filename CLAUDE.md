# Cuerda para macOS

App de barra de menús en Swift y AppKit, sin dependencias. Cuelga bajo la barra de menús las capturas y lo que se copia. Es la hermana de [cuerda-windows](https://github.com/mr-d0nuT/cuerda-windows), que ya está publicada: mismo diseño y mismo comportamiento, escrita aparte.

El README explica el uso y de qué se ocupa cada archivo. La app, los textos y los comentarios van en español.

## Estado

**Escrito desde Windows, sin un Mac delante. Cuando se escribió este archivo, el código no se había compilado ni ejecutado nunca.** Mira en Actions cómo fue la última compilación y sigue por aquí, en orden:

1. `swift build` y `swift test`, y corregir lo que falle.
2. `swift run CuerdaArte imagenes docs/imagenes`. Mirar las cuatro imágenes (`cuerda`, `vacia`, `llena`, `caida`): nada del revés, sombras hacia abajo, textos sin cortar. Subir al repo `cuerda.png` y `caida.png`, que el README ya enlaza.
3. `bash instalador/empaquetar.sh` y abrir `dist/CuerdaInstalador.pkg`.
4. Probar a mano lo que no cubren las pruebas:
   - Al pulsar la cruz, la prenda se suelta de una pinza, luego de la otra, **cae hacia abajo y desaparece**. Es lo más importante. El hueco queda abierto hasta apartar el ratón, y ⌘Z la devuelve.
   - Una captura (⌘⇧4, y también con ⌃ para copiarla) cuelga **una sola** prenda.
   - La cuerda baja al llevar el puntero arriba, al centro, y se recoge al apartarlo. Con muesca, con dos pantallas y con una app a pantalla completa.
   - ⌃⌥T y ⌃⌥F, ⌘1–9, flechas, ↩, ⌫, esc.
   - Arrastrar a otra app, menú del botón derecho, editar una nota, dejar flotando.
   - «Arrancar al iniciar sesión»: lo pregunta la primera vez y se cambia en el menú.
   - Los permisos que pide macOS para el Escritorio y para el portapapeles.
5. En `.github/workflows/build.yml`, quitar el paso «Fotografiar Cuerda en marcha». Es temporal: publica `docs/prueba/escritorio.png` en la web para poder ver la app sin un Mac.
6. Publicar (ver abajo).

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
- Lo fijado y los ajustes se guardan en `~/Library/Application Support/Cuerda`. Lo demás se olvida al salir.
- Arrastrar siempre copia. Si se permitiera mover, el Finder se llevaría la captura original.
