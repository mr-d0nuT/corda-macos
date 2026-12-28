import CuerdaKit
import Foundation

// Uso: swift run CuerdaArte icono CARPETA.iconset
//      swift run CuerdaArte imagenes CARPETA
let arguments = CommandLine.arguments
guard arguments.count == 3 else {
    print("Uso: CuerdaArte icono|imagenes CARPETA")
    exit(2)
}
let folder = URL(fileURLWithPath: arguments[2], isDirectory: true)
if arguments[1] == "icono" {
    try DocumentationArt.writeIconSet(to: folder)
} else {
    try DocumentationArt.writePictures(to: folder)
}
