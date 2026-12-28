import Foundation

/// Reconoce los ecos de una misma captura. Muchas herramientas la copian al
/// portapapeles y además la guardan como archivo: sin este filtro colgaría dos veces.
struct EchoFilter {
    /// Margen para que llegue el archivo, que macOS retiene mientras enseña la miniatura.
    static let whileHanging: TimeInterval = 12
    /// Si ya se ha descolgado solo se callan los ecos inmediatos: volver a copiarla la cuelga.
    static let afterTakenDown: TimeInterval = 3

    private var seen: [String: Date] = [:]

    mutating func isEcho(_ fingerprint: String, hanging: Bool, newest: Bool, now: Date = Date()) -> Bool {
        guard !fingerprint.isEmpty else { return false }
        seen = seen.filter { now.timeIntervalSince($0.value) <= Self.whileHanging }
        defer { seen[fingerprint] = now }
        if newest { return true }
        guard let last = seen[fingerprint] else { return false }
        return now.timeIntervalSince(last) <= (hanging ? Self.whileHanging : Self.afterTakenDown)
    }
}
