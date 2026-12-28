import Foundation

/// Qué cuelga y en qué orden. No sabe nada de ventanas ni de animaciones.
final class Clothesline {
    static let looseLimit = 100
    /// Las imágenes más recientes se guardan enteras en memoria; de las demás, una pequeña.
    static let wholePictures = 12
    private static let undoLimit = 30

    private var garments: [Garment] = []   // de izquierda a derecha; las nuevas entran por la izquierda
    private var arrivals = 0
    private var undoSteps: [() -> Void] = []

    var onChange: () -> Void = {}

    /// La última en llegar, aunque se haya cambiado de sitio.
    var newest: Garment? { garments.max { $0.arrival < $1.arrival } }
    var loose: [Garment] { garments.filter { !$0.pinned } }
    var pinned: [Garment] { garments.filter(\.pinned) }

    /// Lo que sigue colgado al reiniciar.
    var lasting: [Garment] { inOrder().filter { $0.pinned || $0.kept } }

    /// Con la cuerda llena, la suelta más antigua: la próxima en dejar sitio. Los archivos
    /// guardados en Corda no se caen solos ni ocupan plaza.
    var nextToLeave: Garment? {
        let loose = self.loose.filter { !$0.kept }
        return loose.count >= Self.looseLimit ? loose.reversed().min { $0.arrival < $1.arrival } : nil
    }

    /// De izquierda a derecha: primero lo fijado y después lo demás.
    func inOrder(matching query: String = "") -> [Garment] {
        (pinned + loose).filter { $0.matches(query) }
    }

    func garment(for file: URL) -> Garment? {
        garments.first { $0.file?.standardizedFileURL.path == file.standardizedFileURL.path }
    }

    func picture(withFingerprint fingerprint: String) -> Garment? {
        fingerprint.isEmpty ? nil : garments.first { $0.fingerprint == fingerprint }
    }

    /// Dónde se cuelga lo nuevo. Lo que llega solo entra por la izquierda.
    enum Spot: Equatable {
        case first, before(Garment), last
    }

    func hang(_ garment: Garment, at spot: Spot = .first) {
        var index = 0
        switch spot {
        case .first: break
        case .before(let neighbour): index = garments.firstIndex(of: neighbour) ?? 0
        case .last: index = garments.count
        }
        if let leaving = nextToLeave, let old = garments.firstIndex(of: leaving) {
            garments.remove(at: old)
            if old < index { index -= 1 }
        }
        arrivals += 1
        garment.arrival = arrivals
        garments.insert(garment, at: index)
        lighten()
        onChange()
    }

    private func lighten() {
        let pictures = garments.filter { $0.kind == .picture }.sorted { $0.arrival > $1.arrival }
        pictures.dropFirst(Self.wholePictures).forEach { $0.lighten() }
    }

    func restore(_ saved: [Garment]) {
        garments += saved
        lighten()
        onChange()
    }

    /// Descuelga varias a la vez; un solo deshacer las devuelve todas a su sitio.
    @discardableResult
    func takeDown(_ taken: [Garment]) -> Bool {
        let before = garments
        garments.removeAll(where: taken.contains)
        guard garments.count < before.count else { return false }
        remember { [unowned self] in
            // De la última a la primera: así la vecina de detrás ya está en su sitio.
            for index in before.indices.reversed() where taken.contains(before[index]) && !self.garments.contains(before[index]) {
                let neighbour = before[(index + 1)...].lazy.compactMap { self.garments.firstIndex(of: $0) }.first
                self.garments.insert(before[index], at: neighbour ?? self.garments.count)
            }
        }
        onChange()
        return true
    }

    /// Cambia una prenda de sitio entre las de su lado del nudo.
    /// - Parameter neighbour: la que queda justo a su derecha, o nil si pasa a ser la última.
    @discardableResult
    func move(_ garment: Garment, before neighbour: Garment?) -> Bool {
        let before = garments
        let shown = inOrder()
        guard place(garment, before: neighbour), inOrder() != shown else {
            garments = before
            return false
        }
        remember { [unowned self] in
            guard let old = before.firstIndex(of: garment) else { return }
            place(garment, before: before[(old + 1)...].first { $0.pinned == garment.pinned && self.garments.contains($0) })
        }
        onChange()
        return true
    }

    @discardableResult
    private func place(_ garment: Garment, before neighbour: Garment?) -> Bool {
        guard garment != neighbour, let old = garments.firstIndex(of: garment) else { return false }
        garments.remove(at: old)
        garments.insert(garment, at: neighbour.flatMap(garments.firstIndex(of:)) ?? garments.count)
        return true
    }

    func togglePin(_ garment: Garment) {
        garment.pinned.toggle()
        remember { garment.pinned.toggle() }
        onChange()
    }

    /// El contenido de una prenda ha cambiado sin moverse de sitio.
    func edited() { onChange() }

    @discardableResult
    func undo() -> Bool {
        guard let last = undoSteps.popLast() else { return false }
        last()
        onChange()
        return true
    }

    private func remember(_ revert: @escaping () -> Void) {
        undoSteps.append(revert)
        if undoSteps.count > Self.undoLimit { undoSteps.removeFirst() }
    }
}
