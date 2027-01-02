import AppKit
import XCTest
@testable import CordaKit

final class EdgeControlsTests: XCTestCase {
    @MainActor
    private final class FakeLevels: Levels {
        var values: [EdgeControl: Double] = [.volume: 0.5, .brightness: 0.5]
        var muted: Bool? = false
        func level(_ control: EdgeControl) -> Double? { values[control] }
        func set(_ control: EdgeControl, to level: Double) { values[control] = level }
        func setMuted(_ muted: Bool) { self.muted = muted }
    }

    private final class FakePointer: PointerHold {
        var held = false
        override func remember() {}
        override func hold() { held = true }
        override func release() { held = false }
    }

    @MainActor
    private struct Desk {
        let levels = FakeLevels()
        let pointer = FakePointer()
        let controls: EdgeControls
        init(_ change: (inout EdgeSettings) -> Void = { _ in }) {
            controls = EdgeControls(levels: levels, pointer: pointer)
            controls.wantsFine = { false }
            var settings = EdgeSettings()
            settings.enabled = true
            change(&settings)
            controls.settings = settings
        }
    }

    @MainActor
    func testSubeYBajaSinPasarse() {
        let desk = Desk()
        var ticks = 0
        desk.controls.onTick = { _ in ticks += 1 }
        desk.controls.handle(.began(.right))
        for _ in 0..<25 { desk.controls.handle(.moved(.right, 0.01)) }
        XCTAssertEqual(desk.levels.values[.volume] ?? 0, 0.75, accuracy: 0.0001)
        XCTAssertEqual(ticks, 4, "un cuarto son cuatro pasos de dieciséis")
        desk.controls.handle(.moved(.right, 3))
        XCTAssertEqual(desk.levels.values[.volume], 1)
        ticks = 0
        desk.controls.handle(.moved(.right, 1))
        XCTAssertEqual(ticks, 0, "en el tope ya no vibra")
        desk.controls.handle(.moved(.right, -0.1))
        XCTAssertEqual(desk.levels.values[.volume] ?? 0, 0.9, accuracy: 0.0001, "al volver responde enseguida")
        desk.controls.handle(.ended(.right))
        desk.controls.handle(.moved(.right, -0.5))
        XCTAssertEqual(desk.levels.values[.volume] ?? 0, 0.9, accuracy: 0.0001, "terminado, ya no cambia")
        XCTAssertEqual(desk.levels.values[.brightness], 0.5)
    }

    @MainActor
    func testTemblarEntreDosPasosNoVibraSinParar() {
        let desk = Desk()
        var ticks = 0
        desk.controls.onTick = { _ in ticks += 1 }
        desk.controls.handle(.began(.left))
        desk.controls.handle(.moved(.left, 0.0626))
        for _ in 0..<20 {
            desk.controls.handle(.moved(.left, -0.002))
            desk.controls.handle(.moved(.left, 0.002))
        }
        XCTAssertEqual(ticks, 1)
    }

    @MainActor
    func testAjusteFino() {
        let desk = Desk()
        desk.controls.handle(.began(.right))
        desk.controls.wantsFine = { true }
        desk.controls.handle(.moved(.right, 0.4))
        XCTAssertEqual(desk.levels.values[.volume] ?? 0, 0.6, accuracy: 0.0001)
    }

    @MainActor
    func testElPunteroSeSueltaSiempre() {
        let desk = Desk()
        desk.controls.handle(.began(.right))
        XCTAssertTrue(desk.pointer.held)
        desk.controls.handle(.ended(.right))
        XCTAssertFalse(desk.pointer.held)
        desk.controls.handle(.began(.right))
        desk.controls.settings.enabled = false
        XCTAssertFalse(desk.pointer.held, "también al desactivarlo a medias")
        let free = Desk { $0.holdsPointer = false }
        free.controls.handle(.began(.right))
        free.controls.handle(.moved(.right, 0.1))
        XCTAssertFalse(free.pointer.held)
    }

    @MainActor
    func testSilencio() {
        let desk = Desk { $0.topRight = .mute }
        var notices: [LevelNotice] = []
        desk.controls.onNotice = { notices.append($0) }
        desk.controls.handle(.doubleTapped(.topRight))
        XCTAssertEqual(desk.levels.muted, true)
        XCTAssertEqual(notices.last?.symbol, "speaker.slash.fill")
        desk.controls.handle(.began(.right))
        desk.controls.handle(.moved(.right, -0.1))
        XCTAssertEqual(desk.levels.muted, true, "bajar no lo quita")
        desk.controls.handle(.moved(.right, 0.1))
        XCTAssertEqual(desk.levels.muted, false, "subir, sí")
    }

    @MainActor
    func testLoQueNoSePuedeRegularSeDice() {
        let desk = Desk()
        var notices: [LevelNotice] = []
        desk.controls.onNotice = { notices.append($0) }
        desk.controls.handle(.began(.top))   // este Mac de mentira no tiene luz en el teclado
        desk.controls.handle(.moved(.top, 0.3))
        desk.controls.handle(.ended(.top))
        XCTAssertEqual(notices.count, 1)
        XCTAssertNil(notices.first?.level)
        XCTAssertFalse(desk.pointer.held)
    }

    @MainActor
    func testCancionesYAcciones() {
        let desk = Desk { $0.bottomLeft = .showLine }
        var tracks: [Bool] = [], actions: [EdgeAction] = []
        desk.controls.onTrack = { tracks.append($0) }
        desk.controls.onAction = { actions.append($0) }
        desk.controls.handle(.swiped(.bottom, forward: true))
        desk.controls.handle(.swiped(.bottom, forward: false))
        desk.controls.handle(.doubleTapped(.bottomLeft))
        desk.controls.handle(.doubleTapped(.bottomRight))
        XCTAssertEqual(tracks, [true, false])
        XCTAssertEqual(actions, [.showLine])
    }

    @MainActor
    func testTirarDeLaCuerda() {
        let desk = Desk { $0.left = .line }
        var pulls: [Bool] = [], ticks = 0, notices = 0
        desk.controls.onLine = { pulls.append($0) }
        desk.controls.onTick = { _ in ticks += 1 }
        desk.controls.onNotice = { _ in notices += 1 }
        func slide(_ total: Double) { for _ in 0..<20 { desk.controls.handle(.moved(.left, total / 20)) } }

        desk.controls.handle(.began(.left))
        XCTAssertTrue(desk.pointer.held)
        slide(-0.1)
        XCTAssertEqual(pulls, [], "un tirón corto no basta")
        slide(-0.1)
        XCTAssertEqual(pulls, [true])
        slide(-0.6)
        XCTAssertEqual(pulls, [true], "una sola vez, por mucho que se siga")
        for _ in 0..<20 { slide(0.05); slide(-0.05) }
        XCTAssertEqual(pulls, [true], "un dedo que tiembla no la recoge")
        slide(0.2)
        XCTAssertEqual(pulls, [true, false], "sin levantar el dedo se puede cambiar de idea")
        desk.controls.handle(.ended(.left))
        XCTAssertFalse(desk.pointer.held)
        slide(-0.5)
        XCTAssertEqual(pulls, [true, false], "terminado, ya no cuenta")

        desk.controls.handle(.began(.left))
        slide(0.3)
        XCTAssertEqual(pulls, [true, false, false])
        XCTAssertEqual(ticks, 3)
        XCTAssertEqual(notices, 0, "ya se ve la cuerda: no hace falta aviso")
        XCTAssertEqual(desk.levels.values, [.volume: 0.5, .brightness: 0.5])
        desk.controls.settings.enabled = false
        XCTAssertFalse(desk.pointer.held)
    }

    /// Del dedo a la cuerda, en un trackpad de 80 mm de alto y en las tres zonas.
    @MainActor
    func testDelDedoALaCuerda() {
        for area in EdgeSettings.Area.allCases {
            let desk = Desk { $0.right = .line; $0.area = area }
            var pulls: [Bool] = []
            desk.controls.onLine = { pulls.append($0) }
            var gestures = EdgeGestures(settings: desk.controls.settings, width: 130, height: 80), time = 10.0
            func finger(x: Double, from: Double, to: Double) {
                for step in 0...30 {
                    time += 0.01
                    gestures.feed([Touch(id: 1, x: x, y: from + (to - from) * Double(step) / 30)], at: time).forEach(desk.controls.handle)
                }
                for _ in 0..<30 { time += 0.01; gestures.feed([], at: time).forEach(desk.controls.handle) }
            }
            finger(x: 128, from: 35, to: 12)
            XCTAssertEqual(pulls, [true], "\(area)")
            finger(x: 128, from: 12, to: 35)
            XCTAssertEqual(pulls, [true, false], "\(area)")
            finger(x: 128, from: 35, to: 29)
            finger(x: 65, from: 35, to: 5)
            XCTAssertEqual(pulls, [true, false], "corto, o por el centro, no es para la cuerda")
            XCTAssertFalse(desk.pointer.held)
        }
    }

    @MainActor
    func testLaCuerdaSoloSeOfreceEnLosLados() throws {
        var settings = EdgeSettings()
        settings.enabled = true
        let menu = try XCTUnwrap(EdgeMenu(settings: { settings }, change: { $0(&settings) }, onRefresh: { _ in }).item().submenu)
        let edges = menu.items.compactMap(\.submenu).prefix(4).map { $0.items.map(\.title) }
        XCTAssertEqual(edges.map { $0.contains(EdgeControl.line.title) }, [true, true, false, false])
    }

    /// Se pulsa cada opción del menú, en los tres idiomas, y se mira que cambie algo y quede marcada.
    /// Elegir la vibración o qué hace un borde con todo apagado no hacía nada, y parecía estropeado.
    @MainActor
    func testElegirUnaOpcionLosEnciende() throws {
        var settings = EdgeSettings()
        settings.enabled = true   // en un Mac sin trackpad, como el de GitHub, apagado no hay submenú
        let item = EdgeMenu(settings: { settings }, change: { $0(&settings) }, onRefresh: { _ in }).item()
        let menu = try XCTUnwrap(item.submenu)
        settings.enabled = false
        func press(_ item: NSMenuItem?) { _ = item?.target?.perform(item?.action) }
        XCTAssertFalse(settings.enabled)
        press(menu.items.last { $0.submenu != nil }?.submenu?.items.last)
        XCTAssertEqual(settings.haptics, .strong)
        XCTAssertTrue(settings.enabled)
        press(menu.items.first)
        XCTAssertFalse(settings.enabled, "y se pueden apagar")
    }

    @MainActor
    func testTodoElMenuFunciona() {
        defer { Language.chosen = nil }
        for language in Language.allCases {
            Language.chosen = language
            var settings = EdgeSettings(), refreshers: [() -> Void] = []
            settings.enabled = true
            let menu = EdgeMenu(settings: { settings }, change: { $0(&settings) }, onRefresh: { refreshers.append($0) }).item()
            func press(_ menu: NSMenu) {
                for item in menu.items where !item.isSeparatorItem {
                    if let inside = item.submenu { press(inside); continue }
                    let before = settings
                    refreshers.forEach { $0() }
                    let wasOn = item.state == .on
                    _ = item.target?.perform(item.action)
                    refreshers.forEach { $0() }
                    let isChoice = menu.items.filter { $0.state == .on }.count == 1 && menu !== root
                    XCTAssertEqual(item.state == .on, isChoice || !wasOn, item.title)
                    if !isChoice || !wasOn { XCTAssertFalse(settings == before, item.title) }
                }
            }
            let root = menu.submenu
            XCTAssertNotNil(root)
            if let root { press(root) }
            XCTAssertEqual(settings.right, .line, "la última de la lista")
            XCTAssertEqual(settings.top, .tracks)
            XCTAssertEqual(settings.bottomTap, .lockScreen)
        }
    }
}
