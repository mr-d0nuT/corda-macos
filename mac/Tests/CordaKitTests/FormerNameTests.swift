import Foundation
import XCTest
@testable import CordaKit

/// El paso de «Cuerda», como se llamaba hasta la 1.1.0, a «Corda».
final class FormerNameTests: XCTestCase {
    private var support: URL!
    private let files = FileManager.default

    override func setUpWithError() throws {
        support = files.temporaryDirectory.appendingPathComponent("CordaTests-" + UUID().uuidString, isDirectory: true)
        try files.createDirectory(at: support, withIntermediateDirectories: true)
    }

    override func tearDownWithError() throws { try files.removeItem(at: support) }

    func testLoColgadoYLosOriginalesSeConservan() throws {
        let outside = support.appendingPathComponent("fuera.txt")
        try Data("fuera".utf8).write(to: outside)
        let before = Storage(folder: support.appendingPathComponent("Cuerda", isDirectory: true))
        var settings = Settings()
        settings.askedAboutLogin = true
        settings.hangLinks = false
        before.save(settings)
        let source = support.appendingPathComponent("informe.txt")
        try Data("original".utf8).write(to: source)
        let original = Garment(.file, title: "informe.txt", text: "")
        original.file = try before.vault.keep(source, moving: true)
        original.kept = true
        original.origin = source
        let link = Garment(.file, title: "fuera.txt", text: "")
        link.file = outside
        link.pinned = true
        before.saveHung([original, link])

        for _ in 1...2 {   // la segunda vez ya no hay nada que mudar
            let now = Storage.inside(support)
            let hung = now.loadHung()
            XCTAssertEqual(hung.map(\.title), ["informe.txt", "fuera.txt"])
            let file = try XCTUnwrap(hung[0].file)
            XCTAssertTrue(now.vault.contains(file), "el original está en la carpeta nueva")
            XCTAssertEqual(try String(contentsOf: file, encoding: .utf8), "original")
            XCTAssertEqual(hung[0].origin?.path, source.path)
            XCTAssertEqual(hung[1].file?.path, outside.path, "lo de fuera no se toca")
            XCTAssertFalse(now.loadSettings().hangLinks)
            XCTAssertFalse(now.loadSettings().askedAboutLogin, "se vuelve a preguntar si macOS lo ha olvidado")
            XCTAssertFalse(files.fileExists(atPath: support.appendingPathComponent("Cuerda").path))
        }
    }

    func testNoSeMezclanDosCarpetas() throws {
        let former = support.appendingPathComponent("Cuerda", isDirectory: true)
        let folder = support.appendingPathComponent("Corda", isDirectory: true)
        try files.createDirectory(at: former, withIntermediateDirectories: true)
        try files.createDirectory(at: folder, withIntermediateDirectories: true)
        let result = FormerName.adoptFolder(in: support)
        XCTAssertEqual(result.folder.lastPathComponent, "Corda")
        XCTAssertFalse(result.moved)
        XCTAssertTrue(files.fileExists(atPath: former.path))
    }

    func testLaAppTomaSuNombre() throws {
        let app = support.appendingPathComponent("Cuerda.app", isDirectory: true)
        let target = support.appendingPathComponent("Corda.app", isDirectory: true)
        XCTAssertNil(FormerName.renameApp(target), "ya se llama así")
        try files.createDirectory(at: app, withIntermediateDirectories: true)
        XCTAssertEqual(FormerName.renameApp(app)?.path, target.path)
        XCTAssertTrue(files.fileExists(atPath: target.path))
        try files.createDirectory(at: app, withIntermediateDirectories: true)
        XCTAssertNil(FormerName.renameApp(app), "nunca pisa otra app")
        XCTAssertTrue(files.fileExists(atPath: app.path))
    }
}
