# Corda

Dos apps hermanas que cuelgan de una cuerda, arriba en la pantalla, las capturas y lo que se copia: `mac` (Swift y AppKit) y `windows` (C# y WPF, .NET 8). Mismo diseño y mismo comportamiento, escritas aparte: lo que se añade a una se añade a la otra.

Los comentarios, la documentación y los commits van en español. Los textos de las apps, en castellano, catalán e inglés: al cambiar uno, cambia los otros. Cómo es cada una por dentro está en `mac/README.md` y `windows/README.md`; las decisiones de la de Mac, en `mac/CLAUDE.md`.

## Publicar

- `VERSION` manda en las dos. Un cambio en `main` compila, prueba y actualiza la web; una etiqueta con el mismo número (`v3.0.1`) publica además la versión. Antes, pon lo nuevo en `publicacion/novedades.md`, en castellano, en catalán (`## En català`) y en inglés (`## In English`): es lo que enseña la de Mac al actualizarse.
- Cada versión lleva siempre los instaladores de las dos. Las apps miran la última versión del repositorio, y si falta el suyo no se actualizan. El trabajo `publicar` lo comprueba.
- No publiques a mano otra versión que pueda quedar como «la última» sin esos archivos.

## De dónde buscan sus versiones las apps instaladas

- **Mac, 1.2.0 a 1.8.0:** en `corda-macos`, como se llamaba este repositorio. **1.1.0:** en `cuerda-macos`, el nombre anterior. GitHub redirige los dos aquí: no crees ningún repositorio que se llame así.
- **Windows, 2.2.0 a 2.7.0:** solo aceptan descargas de `cuerda-windows`. Allí está publicada también la 3.0.0, que ya busca aquí. No lo borres, no le cambies el nombre ni publiques allí nada más.
- **Desde la 3.0.0, las dos:** aquí, por el número del repositorio (1515029346), que no cambia aunque cambie de nombre. La de Windows comprueba además que la descarga sea de `mr-d0nuT/corda`: si el repositorio cambia de nombre, hay que publicar antes una versión que acepte el nuevo.
