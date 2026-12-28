import CoreGraphics
import CryptoKit
import Foundation
import ImageIO
import UniformTypeIdentifiers

/// Conversión y comparación de imágenes.
enum Pictures {
    static func decode(_ data: Data) -> CGImage? {
        guard let source = CGImageSourceCreateWithData(data as CFData, nil), CGImageSourceGetCount(source) > 0 else { return nil }
        let about = CGImageSourceCopyPropertiesAtIndex(source, 0, nil) as? [CFString: Any]
        if let turned = about?[kCGImagePropertyOrientation] as? Int, turned != 1,
           let width = about?[kCGImagePropertyPixelWidth] as? Int, let height = about?[kCGImagePropertyPixelHeight] as? Int {
            // Las cámaras guardan la foto tal como sale del sensor y anotan cómo hay que girarla.
            let upright = CGImageSourceCreateThumbnailAtIndex(source, 0, [
                kCGImageSourceCreateThumbnailFromImageAlways: true, kCGImageSourceCreateThumbnailWithTransform: true,
                kCGImageSourceThumbnailMaxPixelSize: max(width, height), kCGImageSourceShouldCacheImmediately: true
            ] as CFDictionary)
            if let upright { return upright }
        }
        return CGImageSourceCreateImageAtIndex(source, 0, [kCGImageSourceShouldCacheImmediately: true] as CFDictionary)
    }

    /// Con el lado mayor de 640 puntos: de sobra para una prenda, también en Retina. Nil si ya era pequeña.
    static func shrink(_ picture: CGImage) -> CGImage? {
        let scale = 640 / CGFloat(max(picture.width, picture.height))
        guard scale < 1 else { return nil }
        let size = CGSize(width: max(1, (CGFloat(picture.width) * scale).rounded()), height: max(1, (CGFloat(picture.height) * scale).rounded()))
        guard let context = CGContext(data: nil, width: Int(size.width), height: Int(size.height), bitsPerComponent: 8, bytesPerRow: 0,
                                      space: CGColorSpace(name: CGColorSpace.displayP3)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue) else { return nil }
        context.interpolationQuality = .high
        context.draw(picture, in: CGRect(origin: .zero, size: size))
        // En memoria se queda comprimida: puede haber cientos colgadas y solo se dibujan las que se ven.
        guard let small = context.makeImage() else { return nil }
        return encode(small).flatMap { CGImageSourceCreateWithData($0 as CFData, nil) }
            .flatMap { CGImageSourceCreateImageAtIndex($0, 0, [kCGImageSourceShouldCache: false] as CFDictionary) } ?? small
    }

    static func encode(_ picture: CGImage, as type: UTType = .png) -> Data? {
        let data = NSMutableData()
        guard let target = CGImageDestinationCreateWithData(data, type.identifier as CFString, 1, nil) else { return nil }
        CGImageDestinationAddImage(target, picture, nil)
        return CGImageDestinationFinalize(target) ? data as Data : nil
    }

    /// Huella de todos los píxeles, sin transparencia. Dos archivos distintos con la
    /// misma imagen coinciden, y dos capturas que solo cambian en un detalle, no.
    static func fingerprint(_ picture: CGImage) -> String {
        let width = picture.width, height = picture.height
        // En su propio espacio de color: convertirlo podría alterar algún píxel.
        let own = picture.colorSpace.flatMap { $0.model == .rgb && $0.supportsOutput ? $0 : nil }
        guard let space = own ?? CGColorSpace(name: CGColorSpace.sRGB),
              let context = CGContext(data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: width * 4,
                                      space: space, bitmapInfo: CGImageAlphaInfo.noneSkipLast.rawValue),
              let pixels = context.data else { return "" }
        let area = CGRect(x: 0, y: 0, width: width, height: height)
        context.setFillColor(CGColor(gray: 0, alpha: 1))
        context.fill(area)
        context.interpolationQuality = .none
        context.draw(picture, in: area)
        // El cuarto byte de cada píxel no se usa: se iguala para que no influya.
        let bytes = pixels.bindMemory(to: UInt8.self, capacity: width * height * 4)
        for index in stride(from: 3, to: width * height * 4, by: 4) { bytes[index] = 255 }
        let digest = SHA256.hash(data: UnsafeRawBufferPointer(start: pixels, count: width * height * 4))
        return "\(width)x\(height)-" + digest.map { String(format: "%02x", $0) }.joined()
    }
}
