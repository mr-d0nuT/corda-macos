import Foundation

/// Hasta la 1.1.0 la app se llamaba «Cuerda». Aquí está todo lo que hace falta para que quien la
/// tenía siga con sus cosas y no acabe con dos. El identificador de la app no ha cambiado.
enum FormerName {
    private static let name = "Cuerda"

    /// La carpeta de datos dentro de `support`. La primera vez, la de antes pasa a llamarse como ahora.
    /// - Returns: la carpeta que hay que usar, y si acaba de cambiar de nombre.
    static func adoptFolder(in support: URL) -> (folder: URL, moved: Bool) {
        let former = support.appendingPathComponent(name, isDirectory: true)
        let folder = support.appendingPathComponent("Corda", isDirectory: true)
        let files = FileManager.default
        guard files.fileExists(atPath: former.path), !files.fileExists(atPath: folder.path) else { return (folder, false) }
        do {
            try files.moveItem(at: former, to: folder)
            return (folder, true)
        } catch {
            return (former, false)   // mejor el nombre viejo que perder de vista lo guardado
        }
    }

    /// Lo colgado se anotó con la ruta de antes: si el archivo estaba en la carpeta de la app, ahora está en `folder`.
    static func current(_ file: URL, in folder: URL) -> URL {
        let former = folder.deletingLastPathComponent().appendingPathComponent(name, isDirectory: true).standardizedFileURL.path + "/"
        let path = file.standardizedFileURL.path
        guard folder.lastPathComponent != name, path.hasPrefix(former), !FileManager.default.fileExists(atPath: path) else { return file }
        return folder.appendingPathComponent(String(path.dropFirst(former.count)), isDirectory: file.hasDirectoryPath)
    }

    /// Al actualizarse sola, la app nueva ocupa el sitio de «Cuerda.app». Le pone su nombre.
    /// - Returns: dónde ha quedado, o nil si no había nada que cambiar.
    static func renameApp(_ app: URL) -> URL? {
        guard app.lastPathComponent == name + ".app" else { return nil }
        let target = app.deletingLastPathComponent().appendingPathComponent("Corda.app", isDirectory: true)
        guard !FileManager.default.fileExists(atPath: target.path),
              (try? FileManager.default.moveItem(at: app, to: target)) != nil else { return nil }
        return target
    }
}
