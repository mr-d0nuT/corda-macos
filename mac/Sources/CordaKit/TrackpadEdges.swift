import AppKit

/// Une el trackpad, lo que hacen sus bordes y los gestos grabados, y el aviso en pantalla.
@MainActor
final class TrackpadEdges {
    var onLine: () -> Void = {}
    var onPull: (_ down: Bool) -> Void = { _ in }
    var onSearch: () -> Void = {}

    /// Mientras se graba un gesto, lo que pasa en el trackpad va aquí y no hace nada más.
    var recording: ((Trackpad.Event) -> Void)? { didSet { update() } }
    let runner = GestureRunner()

    private var settings = EdgeSettings()
    private var gestures: [CustomGesture] = []
    private var chain = GestureChain()
    private var waiting: DispatchWorkItem?
    private let controls = EdgeControls(levels: SystemLevels(), pointer: PointerHold())
    private let panel = LevelPanel()
    private var trackpad: Trackpad?
    private var watch: Timer?

    init() {
        let trackpad = Trackpad { [weak self] in self?.handle($0) }
        self.trackpad = trackpad
        controls.onNotice = { [panel] in panel.show($0) }
        runner.onNotice = { [panel] in panel.show($0, for: $1) }
        controls.onTick = { trackpad.tick($0) }
        controls.onTrack = { SystemCommand.playback($0 ? .next : .previous) }
        controls.onLine = { [weak self] in self?.onPull($0) }
        controls.onAction = { [weak self] in self?.run($0) }
        controls.onSliding = { [weak self] in self?.watch($0) }
    }

    func apply(_ settings: EdgeSettings, _ gestures: [CustomGesture] = []) {
        self.settings = settings
        self.gestures = gestures
        controls.settings = settings
        chain.known = gestures.map(\.steps)
        update()
    }

    private func update() {
        trackpad?.apply(Trackpad.Wishes(edges: settings, gestures: !gestures.isEmpty, fewest: StepReader.fewest(for: gestures.map(\.steps)), fingers: recording != nil))
    }

    func stop() {
        recording = nil
        apply(EdgeSettings())
        runner.stop()
    }

    private func handle(_ event: Trackpad.Event) {
        if let recording { return recording(event) }
        switch event {
        case .edge(let event): controls.handle(event)
        case .gesture(let event): follow(event)
        case .fingers: break
        }
    }

    // MARK: Gestos grabados

    func follow(_ event: StepReader.Event) {
        waiting?.cancel()
        waiting = nil
        switch event {
        case .began: break   // quizá siga la cadena: se sabrá al levantar los dedos, o enseguida si no es nada
        case .step(let step): chain.add(step).forEach(finish)
        case .other, .unclear, .scribble: finish(chain.settle())
        }
    }

    private func finish(_ outcome: GestureChain.Outcome) {
        switch outcome {
        case .none: break
        case .found(let index):
            trackpad?.tick(settings.haptics)
            runner.run(gestures[index])
        case .wait:
            let work = DispatchWorkItem { [weak self] in
                MainActor.assumeIsolated {
                    guard let self else { return }
                    self.waiting = nil
                    self.finish(self.chain.settle())
                }
            }
            waiting = work
            DispatchQueue.main.asyncAfter(deadline: .now() + GestureChain.pause, execute: work)
        }
    }

    // MARK: Bordes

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
