# Corda

**Tu portapapeles, tendido al sol.**

Corda tiende en el borde superior de la pantalla las capturas que haces y los textos, enlaces, imágenes y archivos que copias. Acerca el puntero arriba y la cuerda baja; apártalo y se recoge. Para Mac y para Windows, en castellano, catalán e inglés, y sin cuentas.

![La cuerda con notas, capturas y un enlace sujetos con pinzas de madera](docs/mac/imagenes/cuerda.png)

| | Necesitas | Descarga | Guía |
| :--- | :--- | :--- | :--- |
| **Mac** | macOS 13 o posterior, Apple Silicon o Intel | [CordaInstalador.pkg](https://github.com/mr-d0nuT/corda/releases/latest/download/CordaInstalador.pkg) | [Corda para Mac](mac/README.md) |
| **Windows** | Windows 10 u 11, 64 bits | [CordaSetup.exe](https://github.com/mr-d0nuT/corda/releases/latest/download/CordaSetup.exe) | [Corda para Windows](windows/README.md) |

En Mac, el sistema bloquea el instalador la primera vez: en la guía tienes [cómo abrirlo](mac/README.md#instalar).

## El repositorio

| Carpeta | |
| :--- | :--- |
| `mac` | La app para Mac, en Swift y AppKit |
| `windows` | La app para Windows, en C# y WPF |
| `docs` | La web: la portada y una página para cada una |
| `publicacion` | Las novedades y las instrucciones que acompañan a cada versión |
| `VERSION` | El número de versión de las dos |

Son dos apps hermanas, con el mismo diseño y el mismo comportamiento, escritas aparte. Hasta la 2.7 la de Windows estaba en [cuerda-windows](https://github.com/mr-d0nuT/cuerda-windows), donde siguen sus versiones anteriores.

## Publicar

Cada cambio en `main` compila las dos, pasa sus pruebas, prueba los instaladores y actualiza la web. Para publicar una versión:

1. Cambia el número en `VERSION` y escribe lo nuevo en `publicacion/novedades.md`.
2. Cuando `main` pase las pruebas, sube una etiqueta con el mismo número, por ejemplo `v3.0.1`.

Las dos se publican siempre juntas: cada app mira la última versión del repositorio, y si faltara su instalador dejaría de actualizarse.

## Licencia

[MIT](LICENSE)
