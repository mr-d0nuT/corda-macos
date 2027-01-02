// swift-tools-version:5.9
import PackageDescription

let package = Package(
    name: "Corda",
    platforms: [.macOS(.v13)],
    targets: [
        // Todo lo que hace la app. Va aparte del ejecutable para poder probarlo.
        .target(name: "CordaKit"),
        .executableTarget(name: "Corda", dependencies: ["CordaKit"]),
        // Dibuja el icono y las imágenes de la documentación con el mismo código de la app.
        .executableTarget(name: "CordaArte", dependencies: ["CordaKit"]),
        .testTarget(name: "CordaKitTests", dependencies: ["CordaKit"])
    ]
)
