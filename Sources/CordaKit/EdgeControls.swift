import AppKit

/// Lo que se enseña un momento mientras se regula algo.
struct LevelNotice: Equatable {
    var symbol: String
    var text: String
    /// Sin nivel solo sale el texto.
    var level: Double?
}

/// Convierte los gestos de los bordes en cambios. Lo que toca del Mac entra por fuera, y así se prueba.
@MainActor
final class EdgeControls {
    var settings = EdgeSettings() { didSet { if !settings.enabled { release() } } }

    var onAction: (EdgeAction) -> Void = { _ in }
    var onTrack: (_ forward: Bool) -> Void = { _ in }
    var onLine: (_ down: Bool) -> Void = { _ in }
    var onNotice: (LevelNotice) -> Void = { _ in }
    var onTick: (EdgeSettings.Haptics) -> Void = { _ in }
    /// Verdadero mientras dura el gesto.
    var onSliding: (Bool) -> Void = { _ in }
    var wantsFine: () -> Bool = { NSEvent.modifierFlags.isSuperset(of: [.shift, .option]) }

    private let levels: Levels
    private let pointer: PointerHold
    private var active: (control: EdgeControl, value: Double, ticked: Double)?
    /// Dónde va el dedo que tira de la cuerda, lo más arriba y lo más abajo que ha estado, y lo último que ha hecho.
    private var pull: (place: Double, top: Double, bottom: Double, down: Bool?)?

    /// Los mismos dieciséis pasos que dan las teclas; en ajuste fino, cuatro por cada uno.
    static let steps = 16.0
    /// La parte del lado que hay que recorrer para bajar o recoger la cuerda.
    static let pullLength = 0.15

    init(levels: Levels, pointer: PointerHold) {
        self.levels = levels
        self.pointer = pointer
    }

    func handle(_ event: EdgeGestures.Event) {
        switch event {
        case .armed: pointer.remember()
        case .began(let edge): begin(settings.control(edge))
        case .moved(_, let part): move(part)
        case .ended: release()
        case .swiped(_, let forward):
            onTrack(forward)
            onTick(settings.haptics)
            onNotice(LevelNotice(symbol: forward ? "forward.fill" : "backward.fill", text: forward ? t("Siguiente", "Següent", "Next") : t("Anterior", "Anterior", "Previous")))
        case .doubleTapped(let spot): act(settings.action(spot))
        }
    }

    private func begin(_ control: EdgeControl) {
        if control == .line {
            pull = (0, 0, 0, nil)
            grab()
            return
        }
        guard let level = levels.level(control) else {
            onNotice(LevelNotice(symbol: Self.symbol(control, 0, muted: false), text: Self.unavailable(control)))
            return
        }
        active = (control, level, level)
        grab()
        notice(control, level)
    }

    private func grab() {
        onSliding(true)
        if settings.holdsPointer { pointer.hold() }
    }

    /// Sin levantar el dedo se puede cambiar de idea: se cuenta desde donde ha dado la vuelta.
    private func tug(_ part: Double) {
        guard var now = pull else { return }
        if settings.holdsPointer { pointer.hold() }
        now.place += part
        now.top = max(now.top, now.place)
        now.bottom = min(now.bottom, now.place)
        let down = now.top - now.place >= Self.pullLength, up = now.place - now.bottom >= Self.pullLength
        if down || up {
            now.top = now.place
            now.bottom = now.place
            if now.down != down {
                now.down = down
                onTick(settings.haptics)
                onLine(down)
            }
        }
        pull = now
    }

    private func move(_ part: Double) {
        if pull != nil { return tug(part) }
        guard let (control, before, ticked) = active else { return }
        if settings.holdsPointer { pointer.hold() }
        let fine = settings.fine || wantsFine()
        let value = min(1, max(0, before + part * (fine ? 0.25 : 1)))
        active?.value = value
        guard value != before else { return }
        levels.set(control, to: value)
        if control == .volume, value > before, levels.muted == true { levels.setMuted(false) }

        // Se cuenta desde el último aviso, y así un dedo que tiembla entre dos pasos no vibra sin parar.
        let step = 1 / Self.steps / (fine ? 4 : 1)
        let passed = ((value - ticked) / step).rounded(.towardZero)
        if passed != 0 || value == 0 || value == 1 {
            active?.ticked = value == 0 || value == 1 ? value : ticked + passed * step
            onTick(settings.haptics)
        }
        notice(control, value)
    }

    private func release() {
        guard active != nil || pull != nil else { return }
        active = nil
        pull = nil
        pointer.release()
        onSliding(false)
    }

    private func act(_ action: EdgeAction) {
        guard action != .none else { return }
        onTick(settings.haptics)
        switch action {
        case .mute:
            guard let muted = levels.muted else {
                onNotice(LevelNotice(symbol: "speaker.slash.fill", text: Self.unavailable(.volume)))
                return
            }
            levels.setMuted(!muted)
            notice(.volume, levels.level(.volume) ?? 0)
        case .playPause: onNotice(LevelNotice(symbol: "playpause.fill", text: t("Reproducir o pausar", "Reprodueix o pausa", "Play or Pause")))
        case .nextTrack: onNotice(LevelNotice(symbol: "forward.fill", text: t("Siguiente", "Següent", "Next")))
        case .previousTrack: onNotice(LevelNotice(symbol: "backward.fill", text: t("Anterior", "Anterior", "Previous")))
        default: break
        }
        if action != .mute { onAction(action) }
    }

    private func notice(_ control: EdgeControl, _ level: Double) {
        let muted = control == .volume && levels.muted == true
        onNotice(LevelNotice(symbol: Self.symbol(control, level, muted: muted),
                             text: muted ? t("Silencio", "Silenci", "Muted") : "\(Int((level * 100).rounded())) %", level: level))
    }

    private static func symbol(_ control: EdgeControl, _ level: Double, muted: Bool) -> String {
        switch control {
        case .volume: return muted || level == 0 ? "speaker.slash.fill" : level < 0.5 ? "speaker.wave.1.fill" : "speaker.wave.3.fill"
        case .brightness: return level < 0.5 ? "sun.min.fill" : "sun.max.fill"
        case .keyboard: return "keyboard"
        case .tracks, .line, .none: return "music.note"
        }
    }

    private static func unavailable(_ control: EdgeControl) -> String {
        switch control {
        case .brightness: return t("Esta pantalla no se deja regular", "Aquesta pantalla no es pot regular", "This display can’t be adjusted")
        case .keyboard: return t("Este teclado no tiene luz", "Aquest teclat no té llum", "This keyboard has no backlight")
        default: return t("Esta salida no deja cambiar el volumen", "Aquesta sortida no deixa canviar el volum", "This output’s volume can’t be changed")
        }
    }
}

/// Deja el puntero donde estaba mientras el dedo recorre un borde. No necesita permisos.
@MainActor
class PointerHold {
    private var place: CGPoint?
    private var isHolding = false

    /// Al apoyar el dedo, porque hasta saber si es un gesto el puntero ya se ha movido un poco.
    func remember() { place = CGEvent(source: nil)?.location }

    func hold() {
        guard let place else { return }
        if !isHolding { CGAssociateMouseAndMouseCursorPosition(0) }
        isHolding = true
        if let now = CGEvent(source: nil)?.location, now != place { CGWarpMouseCursorPosition(place) }
    }

    func release() {
        guard isHolding else { return }
        isHolding = false
        CGAssociateMouseAndMouseCursorPosition(1)
    }
}
