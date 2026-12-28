import AppKit

/// La carpeta de los archivos que se mueven o se copian a la cuerda, y de las capturas que solo están en ella.
///
/// Un original movido no está en ningún otro sitio: de aquí solo sale si se pide, y a la papelera.
class FileVault {
    let folder: URL

    init(folder: URL) { self.folder = folder }

    /// Guarda un archivo o una carpeta. Puede tardar si viene de otro disco.
    /// - Returns: dónde ha quedado.
    func keep(_ file: URL, moving: Bool) throws -> URL {
        try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        if moving && contains(file) { return file }
        let target = Self.free(folder.appendingPathComponent(file.lastPathComponent))
        if moving {
            try FileManager.default.moveItem(at: file, to: target)
        } else {
            try FileManager.default.copyItem(at: file, to: target)
        }
        return target
    }

    /// Devuelve un original a la carpeta de la que vino.
    func giveBack(_ file: URL, to origin: URL) throws -> URL {
        let target = Self.free(origin)
        try FileManager.default.moveItem(at: file, to: target)
        return target
    }

    /// - Returns: dónde está en la papelera, para poder recuperarlo.
    func trash(_ file: URL) throws -> URL {
        var place: NSURL?
        try FileManager.default.trashItem(at: file, resultingItemURL: &place)
        return (place as URL?) ?? file
    }

    func contains(_ file: URL) -> Bool {
        file.deletingLastPathComponent().standardizedFileURL.path == folder.standardizedFileURL.path
    }

    /// Abre la carpeta en el Finder.
    func reveal() {
        try? FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        NSWorkspace.shared.open(folder)
    }

    /// Nunca se pisa otro archivo: «informe.pdf» pasa a ser «informe 2.pdf».
    private static func free(_ wanted: URL) -> URL {
        let folder = wanted.deletingLastPathComponent(), suffix = wanted.pathExtension
        let name = wanted.deletingPathExtension().lastPathComponent
        var target = wanted, number = 2
        while (try? target.checkResourceIsReachable()) == true {
            target = folder.appendingPathComponent("\(name) \(number)" + (suffix.isEmpty ? "" : "." + suffix))
            number += 1
        }
        return target
    }
}
