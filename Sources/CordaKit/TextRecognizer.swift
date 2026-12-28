import CoreGraphics
import Vision

/// Lee el texto de las imágenes con el reconocimiento de macOS, sin conexión.
enum TextRecognizer {
    private static let queue = DispatchQueue(label: "corda.texto", qos: .utility)

    /// - Parameter picture: se pide en el momento de leerla.
    static func read(_ picture: @escaping () -> CGImage?, then finish: @escaping (String) -> Void) {
        queue.async {
            guard let text = autoreleasepool(invoking: { picture().map { read($0) } }) else { return }
            DispatchQueue.main.async { finish(text) }
        }
    }

    static func read(_ picture: CGImage) -> String {
        let request = VNRecognizeTextRequest()
        request.recognitionLevel = .accurate
        request.automaticallyDetectsLanguage = true
        try? VNImageRequestHandler(cgImage: picture).perform([request])
        return (request.results ?? []).compactMap { $0.topCandidates(1).first?.string }.joined(separator: "\n")
    }
}
