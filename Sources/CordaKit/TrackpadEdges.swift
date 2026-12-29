import AppKit

/// Une el trackpad, lo que regula y el aviso en pantalla.
@MainActor
final class TrackpadEdges {
    var onLine: () -> Void = {}
    var onPull: (_ down: Bool) -> Void = { _ in }
    var onSearch: () -> Void = {}

    private let controls = EdgeControls(levels: SystemLevels(), pointer: PointerHold())
    private let panel = LevelPanel()
    private var trackpad: Trackpad?
    private var watch: Timer?

    init() {
        let trackpad = Trackpad { [controls] in controls.handle($0) }
        self.trackpad = trackpad
        controls.onNotice = { [panel] in panel.show($0) }
        controls.onTick = { trackpad.tick($0) }
        controls.onTrack = { SystemCommand.playback($0 ? .next : .previous) }
        controls.onLine = { [weak self] in self?.onPull($0) }
        controls.onAction = { [weak self] in self?.run($0) }
        controls.onSliding = { [weak self] in self?.watch($0) }
    }

    func apply(_ settings: EdgeSettings) {
        controls.settings = settings
        trackpad?.apply(settings)
    }

    func stop() { apply(EdgeSettings()) }

    /// Mientras se desliza se comprueba que el dedo sigue ahí; si no, el puntero se quedaría quieto.
    private func watch(_ sliding: Bool) {
        watch?.invalidate()
        watch = nil
        guard sliding else { return }
        let timer = Timer(timeInterval: 0.1, repeats: true) { [weak self] _ in
            MainActor.assumeIsolated { self?.trackpad?.expire() }
        }
        RunLoop.main.add(timer, forMode: .common)
        watch = timer
    }

    private func run(_ action: EdgeAction) {
        switch action {
        case .none, .mute: break
        case .playPause: SystemCommand.playback(.toggle)
        case .nextTrack: SystemCommand.playback(.next)
        case .previousTrack: SystemCommand.playback(.previous)
        case .showLine: onLine()
        case .searchLine: onSearch()
        case .missionControl: SystemCommand.open("/System/Applications/Mission Control.app")
        case .screenSaver: SystemCommand.open("/System/Library/CoreServices/ScreenSaverEngine.app")
        case .sleepScreen: SystemCommand.sleepScreen()
        case .lockScreen: SystemCommand.lockScreen()
        }
    }
}
