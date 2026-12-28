import CoreGraphics
import Foundation
import QuickLookThumbnailing

/// La primera página de un documento, dibujada por la Vista Rápida de macOS.
enum PagePreview {
    /// - Parameter finish: en el hilo principal. No se llama si ese archivo no tiene vista previa,
    ///   como un zip o una carpeta: entonces se queda con su icono.
    static func make(for file: URL, then finish: @escaping (CGImage) -> Void) {
        let request = QLThumbnailGenerator.Request(fileAt: file, size: CGSize(width: 130, height: 130), scale: 3, representationTypes: .thumbnail)
        QLThumbnailGenerator.shared.generateBestRepresentation(for: request) { page, _ in
            guard let image = page?.cgImage else { return }
            DispatchQueue.main.async { finish(image) }
        }
    }
}
