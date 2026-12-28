import CuerdaKit
import Foundation

// Uso: swift run CuerdaArte icono CARPETA.iconset
//      swift run CuerdaArte imagenes CARPETA
//      swift run CuerdaArte firmar Cuerda.zip   (con la clave privada en CLAVE_ACTUALIZACIONES)
let arguments = CommandLine.arguments
guard arguments.count == 3 else {
    print("Uso: CuerdaArte icono|imagenes CARPETA, o firmar ARCHIVO")
    exit(2)
}
let target = URL(fileURLWithPath: arguments[2])
switch arguments[1] {
case "icono": try DocumentationArt.writeIconSet(to: target)
case "imagenes": try DocumentationArt.writePictures(to: target)
case "firmar":
    guard let key = ProcessInfo.processInfo.environment["CLAVE_ACTUALIZACIONES"], !key.isEmpty else {
        print("Falta la clave en CLAVE_ACTUALIZACIONES")
        exit(1)
    }
    try UpdateSignature.signFile(target, privateKey: key)
    print("Firmado: \(target.lastPathComponent)")
default:
    print("No existe «\(arguments[1])»")
    exit(2)
}
