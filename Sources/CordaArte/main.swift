import CordaKit
import Foundation

// Uso: swift run CordaArte icono CARPETA.iconset
//      swift run CordaArte imagenes CARPETA
//      swift run CordaArte firmar Corda.zip   (con la clave privada en CLAVE_ACTUALIZACIONES)
let arguments = CommandLine.arguments
guard arguments.count == 3 else {
    print("Uso: CordaArte icono|imagenes CARPETA, o firmar ARCHIVO")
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
