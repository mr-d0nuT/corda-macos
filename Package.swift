// swift-tools-version:5.9
import PackageDescription

let package = Package(
    name: "Cuerda",
    platforms: [.macOS(.v13)],
    targets: [
        // Todo lo que hace la app. Va aparte del ejecutable para poder probarlo.
        .target(name: "CuerdaKit"),
        .executableTarget(name: "Cuerda", dependencies: ["CuerdaKit"]),
        // Dibuja el icono y las imágenes de la documentación con el mismo código de la app.
        .executableTarget(name: "CuerdaArte", dependencies: ["CuerdaKit"]),
        .testTarget(name: "CuerdaKitTests", dependencies: ["CuerdaKit"])
    ]
)
