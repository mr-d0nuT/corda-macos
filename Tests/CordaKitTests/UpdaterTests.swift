import CryptoKit
import Foundation
import XCTest
@testable import CordaKit

final class UpdaterTests: XCTestCase {
    private let secret = Curve25519.Signing.PrivateKey()
    private var folder: URL!

    override func setUpWithError() throws {
        folder = FileManager.default.temporaryDirectory.appendingPathComponent("CordaTests-" + UUID().uuidString, isDirectory: true)
        try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
    }

    override func tearDownWithError() throws { try FileManager.default.removeItem(at: folder) }

    func testComparaVersiones() {
        XCTAssertTrue(Updater.isNewer("1.1.0", than: "1.0.0"))
        XCTAssertTrue(Updater.isNewer("1.10.0", than: "1.9.2"))
        XCTAssertTrue(Updater.isNewer("2", than: "1.9"))
        XCTAssertFalse(Updater.isNewer("1.1", than: "1.1.0"))
        XCTAssertFalse(Updater.isNewer("1.0.9", than: "1.1.0"))
        XCTAssertFalse(Updater.isNewer("9.9.9-beta", than: "1.0.0"))
    }

    func testLeeLaVersionPublicada() throws {
        let files = ["CordaInstalador.pkg", "Corda.zip", "Corda.zip.firma"]
        let update = try XCTUnwrap(updater("1.0.0").update(from: release("v1.1.0", files)))
        XCTAssertEqual(update.version, "1.1.0")
        XCTAssertEqual(update.notes, "- Novedad")
        XCTAssertEqual(update.package.lastPathComponent, "Corda.zip")
        XCTAssertNil(try updater("1.1.0").update(from: release("v1.1.0", files)), "ya está al día")
        XCTAssertNil(try updater("1.0.0").update(from: release("v1.1.0", ["CordaInstalador.pkg"])), "sin paquete firmado no se ofrece")
    }

    func testCadaIdiomaConSusNovedades() {
        defer { Language.chosen = nil }
        let body = "- Hola\n\n## En català\n\n- Bon dia\n\n## In English\n\n- Good morning\n\n## Instalar\n\nDescarga"
        Language.chosen = .spanish
        XCTAssertEqual(Updater.news(body), "- Hola")
        XCTAssertEqual(t("Abrir", "Obre", "Open"), "Abrir")
        Language.chosen = .catalan
        XCTAssertEqual(Updater.news(body), "- Bon dia")
        XCTAssertEqual(Updater.news("- Hola"), "- Hola", "sin traducir, las que haya")
        XCTAssertEqual(t("Abrir", "Obre", "Open"), "Obre")
        Language.chosen = .english
        XCTAssertEqual(Updater.news(body), "- Good morning")
        XCTAssertEqual(Updater.news("- Hola\n\n## En català\n\n- Bon dia"), "- Hola", "las de antes no venían en inglés")
        XCTAssertEqual(t("Abrir", "Obre", "Open"), "Open")
    }

    func testBuscaUnaVezAlDia() {
        var settings = Settings()
        XCTAssertTrue(Updates.isDue(settings))
        settings.lastUpdateCheck = Date(timeIntervalSinceNow: -3600)
        XCTAssertFalse(Updates.isDue(settings))
        settings.lastUpdateCheck = Date(timeIntervalSinceNow: -25 * 3600)
        XCTAssertTrue(Updates.isDue(settings))
        settings.checkUpdates = false
        XCTAssertFalse(Updates.isDue(settings))
    }

    func testSustituyeLaApp() throws {
        let installed = try app("1.0.0", in: "instalada")
        let package = try zip(app("1.1.0", in: "nueva"))
        try updater("1.0.0", installed).replaceApp(with: package, signature: UpdateSignature.sign(package, privateKey: key), version: "1.1.0")
        XCTAssertEqual(version(installed), "1.1.0")
    }

    func testNoInstalaNadaQueNoSeaAutentico() throws {
        let installed = try app("1.0.0", in: "instalada")
        let good = try zip(app("1.1.0", in: "nueva")), old = try zip(app("0.9.0", in: "antigua"))
        let altered = try app("1.1.0", in: "alterada")
        try Data("otra cosa".utf8).write(to: altered.appendingPathComponent("Contents/Resources/dato.txt"))
        let broken = try zip(altered), stranger = Curve25519.Signing.PrivateKey().rawRepresentation.base64EncodedString()
        let attempts: [(String, Data, Data)] = [
            ("sin firma", good, Data()),
            ("firmada con otra clave", good, try UpdateSignature.sign(good, privateKey: stranger)),
            ("con la firma de otro paquete", good, try UpdateSignature.sign(old, privateKey: key)),
            ("una versión antigua hecha pasar por nueva", old, try UpdateSignature.sign(old, privateKey: key)),
            ("alterada por dentro", broken, try UpdateSignature.sign(broken, privateKey: key))
        ]
        for (what, package, signature) in attempts {
            do {
                try updater("1.0.0", installed).replaceApp(with: package, signature: signature, version: "1.1.0")
                XCTFail("se ha instalado " + what)
            } catch {
                XCTAssertTrue(error as? UpdateError == .notAuthentic, "\(what): \(error)")
            }
            XCTAssertEqual(version(installed), "1.0.0", what)
        }
    }

    // MARK: Utilidades

    private var key: String { secret.rawRepresentation.base64EncodedString() }

    private func updater(_ current: String, _ app: URL? = nil) -> Updater {
        Updater(key: secret.publicKey.rawRepresentation.base64EncodedString(), app: app ?? folder, identifier: "corda.pruebas", current: current)
    }

    private func release(_ tag: String, _ files: [String]) throws -> Data {
        let assets = files.map { ["name": $0, "browser_download_url": "https://example.com/" + $0] }
        return try JSONSerialization.data(withJSONObject: ["tag_name": tag, "body": "- Novedad\n\n## Instalar\n\nDescarga", "assets": assets])
    }

    /// Una app mínima con su sello.
    private func app(_ version: String, in place: String) throws -> URL {
        let app = folder.appendingPathComponent(place).appendingPathComponent("Corda.app", isDirectory: true)
        for part in ["Contents/MacOS", "Contents/Resources"] {
            try FileManager.default.createDirectory(at: app.appendingPathComponent(part), withIntermediateDirectories: true)
        }
        let info: NSDictionary = ["CFBundleIdentifier": "corda.pruebas", "CFBundleExecutable": "Corda", "CFBundlePackageType": "APPL", "CFBundleShortVersionString": version]
        try info.write(to: app.appendingPathComponent("Contents/Info.plist"))
        try FileManager.default.copyItem(atPath: "/usr/bin/true", toPath: app.appendingPathComponent("Contents/MacOS/Corda").path)
        try Data("dato".utf8).write(to: app.appendingPathComponent("Contents/Resources/dato.txt"))
        try run("/usr/bin/codesign", "--force", "--sign", "-", app.path)
        return app
    }

    private func zip(_ app: URL) throws -> Data {
        let file = folder.appendingPathComponent(UUID().uuidString + ".zip")
        try run("/usr/bin/ditto", "-c", "-k", "--norsrc", "--noextattr", "--keepParent", app.path, file.path)
        return try Data(contentsOf: file)
    }

    private func run(_ tool: String, _ arguments: String...) throws {
        let process = Process()
        process.executableURL = URL(fileURLWithPath: tool)
        process.arguments = arguments
        process.standardError = FileHandle.nullDevice
        try process.run()
        process.waitUntilExit()
        XCTAssertEqual(process.terminationStatus, 0, tool)
    }

    private func version(_ app: URL) -> String? {
        NSDictionary(contentsOf: app.appendingPathComponent("Contents/Info.plist"))?["CFBundleShortVersionString"] as? String
    }
}
