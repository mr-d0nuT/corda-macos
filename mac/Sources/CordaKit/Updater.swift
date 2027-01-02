import CryptoKit
import Foundation
import Security

/// Una versión publicada, más nueva que la que está en marcha.
struct Update: Equatable {
    let version: String
    let notes: String
    let package: URL
    let signature: URL
}

enum UpdateError: Error {
    /// No lleva la firma de Corda o el contenido no es el que se firmó.
    case notAuthentic
    /// La app está donde este usuario no puede cambiarla.
    case notReplaceable
    case unreachable
}

/// Busca versiones nuevas en GitHub, comprueba que son auténticas y sustituye la app.
struct Updater {
    static let releases = URL(string: "https://github.com/mr-d0nuT/corda/releases/latest")!

    /// El número del repositorio, que no cambia aunque cambie de nombre.
    var feed = URL(string: "https://api.github.com/repositories/1515029346/releases/latest")!
    var key = UpdateSignature.publicKey
    var app = Bundle.main.bundleURL
    var identifier = Bundle.main.bundleIdentifier ?? ""
    var current = Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? "0"

    // MARK: Buscar

    private struct Release: Decodable {
        struct Asset: Decodable {
            let name: String
            let browser_download_url: URL
        }
        let tag_name: String
        let body: String?
        let assets: [Asset]
    }

    /// - Returns: nil si no hay nada más nuevo.
    func latest() async throws -> Update? { try update(from: await fetch(feed)) }

    func update(from data: Data) throws -> Update? {
        let release = try JSONDecoder().decode(Release.self, from: data)
        let version = release.tag_name.hasPrefix("v") ? String(release.tag_name.dropFirst()) : release.tag_name
        guard Self.isNewer(version, than: current),
              let package = release.assets.first(where: { $0.name == UpdateSignature.packageName }),
              let signature = release.assets.first(where: { $0.name == UpdateSignature.signatureName }) else { return nil }
        return Update(version: version, notes: Self.news(release.body ?? ""), package: package.browser_download_url, signature: signature.browser_download_url)
    }

    /// Las novedades en el idioma de la app, sin las instrucciones de instalación que van detrás.
    static func news(_ body: String) -> String {
        // Lo primero va en castellano; lo demás, cada idioma tras su título.
        let parts = body.components(separatedBy: "## Instalar")[0].components(separatedBy: "\n## ")
        let title: String?
        switch Language.current {
        case .spanish: title = nil
        case .catalan: title = "En català"
        case .english: title = "In English"
        }
        let mine = title.flatMap { title in parts.first { $0.hasPrefix(title) }?.dropFirst(title.count) } ?? parts[0][...]
        return mine.trimmingCharacters(in: .whitespacesAndNewlines)
    }

    /// Compara número a número: la 1.10.0 es más nueva que la 1.9.2.
    static func isNewer(_ version: String, than other: String) -> Bool {
        func numbers(_ text: String) -> [Int]? {
            let parts = text.split(separator: ".", omittingEmptySubsequences: false).map { Int($0) }
            return parts.contains(nil) ? nil : parts.compactMap { $0 }
        }
        guard let a = numbers(version), let b = numbers(other) else { return false }
        for index in 0..<max(a.count, b.count) {
            let x = index < a.count ? a[index] : 0, y = index < b.count ? b[index] : 0
            if x != y { return x > y }
        }
        return false
    }

    private func fetch(_ address: URL) async throws -> Data {
        let request = URLRequest(url: address, cachePolicy: .reloadIgnoringLocalCacheData, timeoutInterval: 30)
        guard let (data, response) = try? await URLSession.shared.data(for: request),
              (response as? HTTPURLResponse)?.statusCode == 200 else { throw UpdateError.unreachable }
        return data
    }

    // MARK: Instalar

    func install(_ update: Update) async throws {
        let package = try await fetch(update.package), signature = try await fetch(update.signature)
        try replaceApp(with: package, signature: signature, version: update.version)
    }

    /// Sustituye la app por la del paquete. Si algo no cuadra, la que hay se queda como está.
    func replaceApp(with package: Data, signature: Data, version: String) throws {
        guard UpdateSignature.isValid(signature, for: package, key: key) else { throw UpdateError.notAuthentic }
        let files = FileManager.default
        guard files.isWritableFile(atPath: app.deletingLastPathComponent().path), files.isWritableFile(atPath: app.path),
              let work = try? files.url(for: .itemReplacementDirectory, in: .userDomainMask, appropriateFor: app, create: true) else { throw UpdateError.notReplaceable }
        defer { try? files.removeItem(at: work) }

        let zip = work.appendingPathComponent("paquete.zip"), content = work.appendingPathComponent("contenido", isDirectory: true)
        try package.write(to: zip)
        let unzip = Process()
        unzip.executableURL = URL(fileURLWithPath: "/usr/bin/ditto")
        unzip.arguments = ["-x", "-k", zip.path, content.path]
        try unzip.run()
        unzip.waitUntilExit()
        let fresh = content.appendingPathComponent("Corda.app", isDirectory: true)
        // La firma podría ser la de una versión antigua, publicada como si fuera nueva.
        guard unzip.terminationStatus == 0, Self.isIntact(fresh),
              let info = NSDictionary(contentsOf: fresh.appendingPathComponent("Contents/Info.plist")),
              info["CFBundleIdentifier"] as? String == identifier,
              let found = info["CFBundleShortVersionString"] as? String, found == version,
              Self.isNewer(found, than: current) else { throw UpdateError.notAuthentic }

        do {
            _ = try files.replaceItemAt(app, withItemAt: fresh, options: .usingNewMetadataOnly)
        } catch {
            throw UpdateError.notReplaceable
        }
    }

    /// El sello de macOS: ningún archivo de la app falta ni ha cambiado.
    private static func isIntact(_ app: URL) -> Bool {
        var code: SecStaticCode?
        guard SecStaticCodeCreateWithPath(app as CFURL, [], &code) == errSecSuccess, let code else { return false }
        return SecStaticCodeCheckValidity(code, SecCSFlags(rawValue: kSecCSStrictValidate | kSecCSCheckAllArchitectures), nil) == errSecSuccess
    }

    /// Deja preparada la apertura de la versión nueva para cuando esta se cierre.
    func reopenAfterQuitting() throws {
        let wait = Process()
        wait.executableURL = URL(fileURLWithPath: "/bin/sh")
        wait.arguments = ["-c", "while kill -0 \"$1\" 2>/dev/null; do sleep 0.2; done; exec /usr/bin/open \"$2\"", "corda",
                          String(ProcessInfo.processInfo.processIdentifier), app.path]
        try wait.run()
    }
}

/// La firma que demuestra que una versión la ha publicado quien hace Corda. La clave privada
/// está en el secreto CLAVE_ACTUALIZACIONES del repositorio; sin ella no se puede firmar.
public enum UpdateSignature {
    static let publicKey = "8TVKycRtx9dU1KT+kU2iVefLBs9loj2nWMd3fkTs3fQ="
    static let packageName = "Corda.zip"
    static let signatureName = "Corda.zip.firma"

    static func isValid(_ signature: Data, for package: Data, key: String) -> Bool {
        guard let key = Data(base64Encoded: key).flatMap({ try? Curve25519.Signing.PublicKey(rawRepresentation: $0) }),
              let text = String(data: signature, encoding: .utf8),
              let signature = Data(base64Encoded: text.trimmingCharacters(in: .whitespacesAndNewlines)) else { return false }
        return key.isValidSignature(signature, for: package)
    }

    static func sign(_ package: Data, privateKey: String) throws -> Data {
        guard let raw = Data(base64Encoded: privateKey.trimmingCharacters(in: .whitespacesAndNewlines)) else { throw CocoaError(.coderInvalidValue) }
        return Data(try Curve25519.Signing.PrivateKey(rawRepresentation: raw).signature(for: package).base64EncodedString().utf8)
    }

    /// Crea «Corda.zip.firma» junto al paquete, y comprueba que las apps instaladas la aceptarán.
    public static func signFile(_ file: URL, privateKey: String) throws {
        let package = try Data(contentsOf: file)
        let signature = try sign(package, privateKey: privateKey)
        guard isValid(signature, for: package, key: publicKey) else { throw UpdateError.notAuthentic }
        try signature.write(to: file.appendingPathExtension("firma"))
    }
}
