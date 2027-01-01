import AppKit
import XCTest
@testable import CordaKit

/// Los gestos que graba cada uno: entenderlos, encadenarlos, guardarlos y elegir qué hacen.
final class GestureTests: XCTestCase {
    /// Una mano sobre un trackpad de 130 × 80 mm, a cien fotogramas por segundo.
    private struct Hand {
        var reader = StepReader()
        var time = 10.0
        var events: [StepReader.Event] = []

        private static let offsets = [(0.0, 0.0), (16.0, 5.0), (32.0, 3.0), (47.0, -6.0), (-14.0, -12.0)]

        /// - Parameters:
        ///   - route: por dónde va el primer dedo; los demás lo acompañan.
        ///   - spread: cuánto se separan al final, de 1 en adelante, o se juntan, de 1 hacia abajo.
        mutating func move(_ fingers: Int, _ route: [(Double, Double)], lasting: Double, spread: Double = 1, palm: Bool = false) {
            let frames = max(3, Int(lasting * 100))
            for frame in 0...frames {
                let part = Double(frame) / Double(frames) * Double(route.count - 1), leg = min(Int(part), max(0, route.count - 2))
                let from = route[leg], to = route[min(leg + 1, route.count - 1)], along = part - Double(leg)
                let x = from.0 + (to.0 - from.0) * along, y = from.1 + (to.1 - from.1) * along
                let scale = 1 + (spread - 1) * Double(frame) / Double(frames)
                // No se apoyan ni se levantan todos a la vez, y tiemblan un poco.
                let down = min(fingers, 1 + frame, 1 + frames - frame)
                let center = (16.0, 0.0)
                feed(Self.offsets.prefix(down).enumerated().map { index, offset in
                    Touch(id: Int32(index), x: x + center.0 + (offset.0 - center.0) * scale + 0.15 * sin(time * 90 + Double(index)), y: y + offset.1 * scale, size: palm && index == 0 ? 30 : index == 4 ? 17 : 8)
                })
            }
            feed([])
        }

        mutating func feed(_ touches: [Touch]) {
            time += 0.01
            events += reader.feed(touches, at: time)
        }

        mutating func tap(_ fingers: Int) { move(fingers, [(40, 40)], lasting: 0.12) }

        /// Lo entendido desde la última vez.
        mutating func said() -> [String] {
            defer { events = [] }
            return events.compactMap {
                switch $0 {
                case .began: return nil
                case .step(let step): return step.code
                case .other: return "otra cosa"
                case .unclear: return "?"
                case .scribble: return "garabato"
                }
            }
        }
    }

    private static func circle(_ sign: Double, turn: Double = 1) -> [(Double, Double)] {
        (0...24).map { let angle = sign * Double($0) / 24 * 2 * .pi * turn; return (45 + 14 * cos(angle), 40 + 14 * sin(angle)) }
    }

    func testCadaGestoSeEntiende() {
        var hand = Hand()
        for fingers in 3...5 {
            hand.tap(fingers)
            XCTAssertEqual(hand.said(), ["\(fingers):tap"])
            hand.move(fingers, [(40, 40)], lasting: 0.9)
            XCTAssertEqual(hand.said(), ["\(fingers):hold"])
            hand.move(fingers, [(40, 60), (40, 25)], lasting: 0.3)
            XCTAssertEqual(hand.said(), ["\(fingers):D"])
            hand.move(fingers, [(30, 40), (62, 44)], lasting: 0.3)
            XCTAssertEqual(hand.said(), ["\(fingers):R"], "un poco torcido también vale")
            hand.move(fingers, [(40, 62), (40, 30), (70, 30)], lasting: 0.6)
            XCTAssertEqual(hand.said(), ["\(fingers):DR"])
            hand.move(fingers, [(40, 30), (40, 60), (40, 30)], lasting: 0.6)
            XCTAssertEqual(hand.said(), ["\(fingers):UD"])
            hand.move(fingers, Self.circle(1), lasting: 0.8)
            XCTAssertEqual(hand.said(), ["\(fingers):ccw"])
            hand.move(fingers, Self.circle(-1), lasting: 0.8)
            XCTAssertEqual(hand.said(), ["\(fingers):cw"])
            hand.move(fingers, [(40, 40)], lasting: 0.5, spread: 2.2)
            XCTAssertEqual(hand.said(), ["\(fingers):spread"])
            hand.move(fingers, [(40, 40)], lasting: 0.5, spread: 0.3)
            XCTAssertEqual(hand.said(), ["\(fingers):pinch"])
        }
    }

    func testUsarElTrackpadConNormalidadNoEsUnGesto() {
        var hand = Hand()
        hand.tap(1)
        hand.move(1, [(20, 20), (80, 60)], lasting: 0.5)
        hand.tap(2)
        hand.move(2, [(40, 60), (40, 20)], lasting: 0.4)
        hand.move(2, Self.circle(1), lasting: 1)
        XCTAssertEqual(Set(hand.said()), ["otra cosa"])
        hand.move(4, [(40, 40)], lasting: 0.12, palm: true)
        XCTAssertEqual(hand.said(), ["?"], "con la palma apoyada no cuenta")
        hand.move(3, [(40, 40)], lasting: 0.47)
        XCTAssertEqual(hand.said(), ["?"], "ni toque ni mantener")
        hand.move(3, [(20, 20), (50, 50)], lasting: 0.3)
        XCTAssertEqual(hand.said(), ["?"], "en diagonal no está claro")
        hand.reader.isBusy = { true }
        hand.tap(4)
        XCTAssertEqual(hand.said(), ["?"], "escribiendo o con un botón pulsado, tampoco")
    }

    /// Mientras solo hay uno o dos dedos se dice enseguida, para no dejar esperando a un gesto ya hecho.
    func testEnseguidaSeSabeQueNoEsUnGesto() {
        var hand = Hand()
        for _ in 0..<14 { hand.feed([Touch(id: 1, x: 40, y: 40)]) }
        XCTAssertEqual(hand.said(), ["otra cosa"])
        for _ in 0..<50 { hand.feed([Touch(id: 1, x: 40, y: 40)]) }
        hand.feed([])
        XCTAssertEqual(hand.said(), [], "y una sola vez")
    }

    private func steps(_ codes: String) -> [GestureStep] { codes.split(separator: " ").compactMap { GestureStep(code: String($0)) } }

    func testCadenas() {
        let tap = steps("4:tap")[0], down = steps("3:D")[0], other = steps("5:hold")[0]
        var chain = GestureChain([steps("4:tap"), steps("4:tap 4:tap"), steps("4:tap 3:D"), steps("5:hold 3:D")])
        XCTAssertEqual(chain.add(tap), [.wait], "podría ser el doble")
        XCTAssertEqual(chain.settle(), .found(0))
        XCTAssertEqual(chain.settle(), .none)
        XCTAssertEqual(chain.add(tap), [.wait])
        XCTAssertEqual(chain.add(tap), [.found(1)], "nada más largo: no hay que esperar")
        XCTAssertEqual(chain.add(tap), [.wait])
        XCTAssertEqual(chain.add(down), [.found(2)])
        XCTAssertEqual(chain.add(down), [.none])
        XCTAssertEqual(chain.add(other), [.wait])
        XCTAssertEqual(chain.settle(), .none, "a medias no es nada")
        XCTAssertEqual(chain.add(other), [.wait])
        XCTAssertEqual(chain.add(tap), [.wait], "lo de antes no encajaba, pero esto empieza otro")
        XCTAssertEqual(chain.add(down), [.found(2)])

        // Uno ya completo no se pierde porque detrás venga otra cosa.
        chain = GestureChain([steps("4:tap"), steps("4:tap 4:tap"), steps("3:D")])
        XCTAssertEqual(chain.add(tap), [.wait])
        XCTAssertEqual(chain.add(other), [.found(0), .none])
        XCTAssertEqual(chain.add(tap), [.wait])
        XCTAssertEqual(chain.add(down), [.found(0), .found(2)])
    }

    func testConDosDedosSoloRapidoYSiHaceFalta() {
        var hand = Hand()
        hand.reader.fewest = 2
        hand.tap(1)
        hand.move(1, [(20, 20), (80, 60)], lasting: 0.5)
        XCTAssertEqual(hand.said(), ["otra cosa", "otra cosa"], "con uno, nunca")
        hand.tap(2)
        hand.move(2, [(40, 60), (40, 25)], lasting: 0.3)
        hand.move(2, [(40, 40)], lasting: 0.9)
        hand.move(2, Self.circle(1), lasting: 0.8)
        hand.move(2, [(40, 62), (40, 30), (70, 30)], lasting: 0.6)
        XCTAssertEqual(hand.said(), ["2:tap", "2:D", "2:hold", "2:ccw", "2:DR"])
        hand.move(2, [(40, 60), (40, 20), (40, 60)], lasting: 2.5)
        XCTAssertEqual(hand.said(), ["?"], "un desplazamiento largo no es un gesto")
        // El puntero ya se estaba moviendo cuando se apoya el segundo.
        for frame in 0..<20 { hand.feed([Touch(id: 1, x: 40 + Double(frame), y: 40)]) }
        for frame in 0..<20 { hand.feed([Touch(id: 1, x: 60, y: 40 - Double(frame)), Touch(id: 2, x: 75, y: 44 - Double(frame))]) }
        hand.feed([])
        XCTAssertEqual(hand.said(), ["otra cosa"])
        hand.tap(4)
        XCTAssertEqual(hand.said(), ["4:tap"])
    }

    func testLoDeTodosLosDiasConDosDedosNoSePuedeGrabar() {
        for everyday in ["2:tap", "2:cw", "2:D", "2:D 2:D", "2:U 2:D 2:U", "2:pinch 2:spread", "2:DR 2:L"] {
            XCTAssertTrue(StepReader.isEveryday(steps(everyday)), everyday)
            var recorder = GestureRecorder()
            steps(everyday).forEach { recorder.add($0) }
            XCTAssertEqual(recorder.settle(), .everyday)
            XCTAssertEqual(recorder.stage, .first)
            XCTAssertEqual(recorder.steps, [])
        }
        for good in ["2:tap 2:tap", "2:tap 2:D", "2:hold 2:R", "2:cw 2:cw", "3:tap 2:D", "3:tap", "4:D"] { XCTAssertFalse(StepReader.isEveryday(steps(good)), good) }
    }

    func testSeDibujaConUnDedo() {
        for symbol in Symbol.allCases {
            var finger = Finger(seed: 40), good = 0
            for _ in 0..<40 {
                finger.draw(symbol)
                let said = finger.said()
                XCTAssertTrue(said.isEmpty || said == [symbol], "nunca se toma uno por otro: \(symbol), \(said)")
                if said == [symbol] { good += 1 }
            }
            XCTAssertGreaterThanOrEqual(good, 37, symbol.rawValue)
        }
    }

    func testMoverElPunteroNoDibujaNada() {
        for habit in Finger.Habit.allCases {
            var finger = Finger(seed: 90), loose = 0
            for _ in 0..<150 { finger.live(habit); loose += finger.said().count }
            XCTAssertLessThanOrEqual(loose, 1, "\(habit)")
        }
    }

    func testUnDibujoVaDeUnaVezYSinArrastrarNada() {
        let square: [(Double, Double)] = [(40, 20), (80, 20), (80, 60), (40, 60), (40, 20)]
        func read(_ path: [(Double, Double)], _ lasting: Double, _ prepare: (inout Finger) -> Void = { _ in }) -> [Symbol] {
            var finger = Finger(seed: 1)
            prepare(&finger)
            finger.follow(path, lasting: lasting)
            return finger.said()
        }
        XCTAssertEqual(read(square, 1), [.square])
        XCTAssertEqual(read(square, 3.5), [], "demasiado despacio")
        XCTAssertEqual(read(square.map { ($0.0 / 4, $0.1 / 4) }, 1), [], "demasiado pequeño")
        XCTAssertEqual(read(Array(square.dropLast()), 1), [], "sin cerrar")
        XCTAssertEqual(read(square, 1) { $0.reader.fewest = 2 }, [], "si no hay ninguno grabado, no se mira")
        var calls = 0
        XCTAssertEqual(read(square, 1) { $0.reader.isBusy = { calls += 1; return calls == 20 } }, [], "con el botón pulsado a medias se está arrastrando")

        // La segunda raya de una cruz ha de llegar enseguida, y cruzarse por el medio.
        func cross(_ wait: Double, _ second: [(Double, Double)]) -> [Symbol] {
            var finger = Finger(seed: 2)
            finger.follow([(40, 40), (80, 40)], lasting: 0.25)
            finger.rest(wait)
            finger.follow(second, lasting: 0.25)
            return finger.said()
        }
        XCTAssertEqual(cross(0.2, [(60, 60), (60, 20)]), [.cross])
        XCTAssertEqual(cross(0.8, [(60, 60), (60, 20)]), [])
        XCTAssertEqual(cross(0.2, [(80, 60), (80, 20)]), [], "una esquina no es una cruz")
        XCTAssertEqual(cross(0.2, [(40, 42), (80, 42)]), [], "dos pasadas del puntero")
    }

    /// Mover el puntero no retrasa un gesto ya hecho, y un garabato se dice para poder explicarlo.
    func testUnDedoNoHaceEsperar() {
        var reader = StepReader(), events: [StepReader.Event] = []
        reader.fewest = 1
        for frame in 0..<14 { events += reader.feed([Touch(id: 1, x: 40 + Double(frame), y: 40)], at: Double(frame) / 100) }
        XCTAssertEqual(events, [.began, .other])
        for frame in 14..<134 {
            let angle = Double(frame) / 120 * 4 * .pi
            events += reader.feed([Touch(id: 1, x: 50 + 15 * cos(angle), y: 40 + 15 * sin(angle))], at: Double(frame) / 100)
        }
        events += reader.feed([], at: 1.34)
        XCTAssertEqual(events, [.began, .other, .scribble])
    }

    func testSoloSeMiraLoQueHaceFalta() {
        XCTAssertEqual(StepReader.fewest(for: []), 3)
        XCTAssertEqual(StepReader.fewest(for: [steps("5:tap 5:tap")]), 3, "los cinco no se apoyan a la vez")
        XCTAssertEqual(StepReader.fewest(for: [steps("5:tap"), steps("3:tap 2:D")]), 2)
        XCTAssertEqual(StepReader.fewest(for: [steps("5:tap"), steps("1:x")]), 1)
    }

    func testLosDibujosVanSolos() {
        XCTAssertEqual(steps("1:infinity 1:cross 1:x 1:triangle 1:square 1:star 1:heart").map(\.code.count).count, Symbol.allCases.count)
        XCTAssertNil(GestureStep(code: "2:star"))
        var recorder = GestureRecorder()
        steps("4:tap 1:star").forEach { recorder.add($0) }
        XCTAssertEqual(recorder.attempt, steps("1:star"))
        recorder.add(steps("3:tap")[0])
        XCTAssertEqual(recorder.attempt, steps("3:tap"))
        XCTAssertFalse(StepReader.isEveryday(steps("1:star")))
        XCTAssertFalse(SystemGestures.clash(steps("1:star")) { _ in 2 })
        XCTAssertTrue(GestureStep.title(steps("1:infinity")).hasPrefix("1 "))
        XCTAssertEqual(Set(Symbol.allCases.map(\.sign)).count, Symbol.allCases.count)
    }

    func testGrabarPideRepetirlo() {
        var recorder = GestureRecorder()
        XCTAssertEqual(recorder.settle(), .nothing)
        steps("4:tap 4:tap").forEach { recorder.add($0) }
        XCTAssertEqual(recorder.settle(), .heard)
        recorder.add(steps("4:tap")[0])
        XCTAssertEqual(recorder.settle(), .different)
        XCTAssertEqual(recorder.stage, .first)
        XCTAssertEqual(recorder.steps, [])
        for _ in 0..<2 {
            steps("4:tap 3:DR").forEach { recorder.add($0) }
            _ = recorder.settle()
        }
        XCTAssertEqual(recorder.stage, .done)
        XCTAssertEqual(recorder.steps, steps("4:tap 3:DR"))
        recorder.add(steps("4:tap")[0])
        XCTAssertEqual(recorder.settle(), .nothing, "ya grabado, no cambia solo")
        var long = GestureRecorder()
        for _ in 0..<9 { long.add(steps("3:tap")[0]) }
        XCTAssertEqual(long.attempt.count, GestureRecorder.longest)
    }

    func testSeGuardanYLoDesconocidoNoEstropeaElResto() throws {
        var settings = Settings()
        settings.gestures.save(CustomGesture(steps: steps("4:tap 4:tap"), action: .showDesktop))
        settings.gestures.save(CustomGesture(steps: steps("3:DR 5:hold 3:cw 4:spread"), action: .openWeb, detail: "https://example.com", enabled: false))
        let data = try JSONEncoder().encode(settings)
        XCTAssertEqual(try JSONDecoder().decode(Settings.self, from: data), settings)
        XCTAssertEqual(settings.gestures.active.count, 1)

        let future = try XCTUnwrap(String(data: data, encoding: .utf8)).replacingOccurrences(of: "showDesktop", with: "volar")
        XCTAssertEqual(try JSONDecoder().decode(Settings.self, from: Data(future.utf8)).gestures.all, [settings.gestures.all[1]])
        XCTAssertEqual(try JSONDecoder().decode(Settings.self, from: Data("{}".utf8)).gestures.all, [])
        XCTAssertNil(GestureStep(code: "1:tap"))
        XCTAssertNil(GestureStep(code: "6:tap"))
        XCTAssertNil(GestureStep(code: "3:DX"))

        // El mismo gesto no puede hacer dos cosas.
        settings.gestures.save(CustomGesture(steps: steps("4:tap 4:tap"), action: .wifi))
        XCTAssertEqual(settings.gestures.all.map(\.action), [.openWeb, .wifi])
        var changed = settings.gestures.all[0]
        changed.action = .darkMode
        settings.gestures.save(changed)
        XCTAssertEqual(settings.gestures.all.map(\.action), [.darkMode, .wifi])
    }

    func testAvisaSiChocaConMacOS() {
        let mine: [String: Int] = ["TrackpadThreeFingerTapGesture": 0, "TrackpadThreeFingerHorizSwipeGesture": 2, "TrackpadFourFingerVertSwipeGesture": 2,
                                   "TrackpadThreeFingerVertSwipeGesture": 0, "TrackpadFourFingerPinchGesture": 2, "TrackpadThreeFingerDrag": 0]
        func clash(_ codes: String) -> Bool { SystemGestures.clash(steps(codes)) { mine[$0] } }
        XCTAssertFalse(clash("3:tap 4:tap 5:tap 4:hold"))
        XCTAssertTrue(clash("4:tap 4:D"))
        XCTAssertFalse(clash("3:DR"), "en este Mac, hacia abajo con tres no hace nada")
        XCTAssertTrue(clash("3:RD"))
        XCTAssertTrue(clash("4:pinch"))
        XCTAssertFalse(clash("3:pinch"))
        XCTAssertTrue(SystemGestures.clash(steps("3:tap")) { _ in 2 })
        XCTAssertTrue(clash("2:tap 2:tap"), "el clic derecho")
        XCTAssertTrue(clash("2:hold 2:D"), "desplaza")
        XCTAssertFalse(clash("2:hold 2:hold"))
        XCTAssertFalse(SystemGestures.clash(steps("2:tap 2:hold")) { _ in 0 })
    }

    func testTodasLasFuncionesSePuedenElegir() {
        defer { Language.chosen = nil }
        let listed = GestureAction.groups.flatMap(\.actions)
        XCTAssertEqual(listed.count, GestureAction.allCases.count)
        XCTAssertEqual(Set(listed), Set(GestureAction.allCases))
        XCTAssertGreaterThan(listed.count, 20)
        for language in Language.allCases {
            Language.chosen = language
            XCTAssertEqual(Set(listed.map(\.title)).count, listed.count, "sin repetir nombres")
        }
        XCTAssertEqual(CustomGesture.webAddress(" example.com/a ")?.absoluteString, "https://example.com/a")
        XCTAssertEqual(CustomGesture.webAddress("http://localhost:8080")?.absoluteString, "http://localhost:8080")
        for bad in ["", "hola", "file:///etc/hosts", "javascript:alert(1)", "dos palabras.com"] { XCTAssertNil(CustomGesture.webAddress(bad), bad) }
        XCTAssertEqual(GestureRunner.hex(NSColor(srgbRed: 1, green: 0.5, blue: 0, alpha: 1)), "#FF8000")
    }

    /// Lo que se borra de la papelera no vuelve: sin un sí, no se toca.
    @MainActor
    func testVaciarLaPapeleraPreguntaSiempre() {
        final class Can: @unchecked Sendable { var count = 3, emptied = 0, problem: Trash.Failure? }
        let can = Can(), runner = GestureRunner()
        var asked: [Int] = [], said: [String] = [], answer = false
        runner.trash = Trash(count: { if let problem = can.problem { throw problem }; return can.count }, warns: { false }, empty: { can.emptied += 1 })
        runner.confirm = { asked.append($0); return answer }
        runner.onNotice = { notice, _ in said.append(notice.symbol) }
        func go() {
            runner.run(CustomGesture(steps: steps("1:x"), action: .emptyTrash))
            runner.run(CustomGesture(steps: steps("1:x"), action: .emptyTrash))   // repetido enseguida, no pregunta dos veces
            // Lo hace en segundo plano, y una máquina cargada puede tardar.
            let limit = Date() + 30
            while runner.emptying, Date() < limit { RunLoop.main.run(until: Date() + 0.02) }
        }
        go()
        XCTAssertEqual(asked, [3])
        XCTAssertEqual(can.emptied, 0, "ha dicho que no")
        XCTAssertEqual(said, [])
        answer = true
        go()
        XCTAssertEqual(asked, [3, 3])
        XCTAssertEqual(can.emptied, 1)
        can.count = 0
        go()
        XCTAssertEqual(asked.count, 2, "vacía, no hay nada que preguntar")
        XCTAssertEqual(can.emptied, 1)
        can.problem = .other(-1712)
        go()
        XCTAssertEqual(asked.count, 2)
        XCTAssertEqual(said.last, "exclamationmark.triangle.fill")
        XCTAssertEqual(Trash.Failure(code: -1743), .denied)
        XCTAssertEqual(Trash.Failure(code: -128), .cancelled)
    }

    /// Con la papelera de verdad, solo en la máquina de GitHub y si deja usar el Finder.
    func testVaciaLaPapeleraDeVerdad() throws {
        guard ProcessInfo.processInfo.environment["GITHUB_ACTIONS"] == "true" else { return }
        guard Trash.isAllowed else { return print("papelera: aquí no se puede usar el Finder") }
        let file = FileManager.default.temporaryDirectory.appendingPathComponent("corda-\(UUID().uuidString).txt")
        try Data("prueba".utf8).write(to: file)
        try FileManager.default.trashItem(at: file, resultingItemURL: nil)
        XCTAssertGreaterThan(try Trash.finder.count(), 0)
        // Allí no hay nadie para responder al Finder.
        let quiet = try Process.run(URL(fileURLWithPath: "/usr/bin/osascript"), arguments: ["-e", "tell application \"Finder\" to set warns before emptying of trash to false"])
        quiet.waitUntilExit()
        guard try !Trash.finder.warns() else { return print("papelera: el Finder también pregunta") }
        try Trash.finder.empty()
        XCTAssertEqual(try Trash.finder.count(), 0)
    }

    /// Del dedo a la ventana y de la ventana a los ajustes.
    @MainActor
    func testLaVentanaGrabaYGuarda() throws {
        _ = NSApplication.shared
        var listening: [Bool] = [], saved: CustomGesture?
        let window = GestureWindow(nil, known: [])
        window.onListen = { listening.append($0) }
        window.onSave = { saved = $0 }
        window.show()
        let panel = try XCTUnwrap(NSApp.windows.first { $0.delegate === window })
        func views(_ view: NSView) -> [NSView] { [view] + view.subviews.flatMap(views) }
        let all = try views(XCTUnwrap(panel.contentView))
        let menu = try XCTUnwrap(all.compactMap { $0 as? NSPopUpButton }.first { $0.itemArray.contains { $0.representedObject as? String == "showDesktop" } })
        let save = try XCTUnwrap(all.compactMap { $0 as? NSButton }.first { $0.keyEquivalent == "\r" })
        func wait(_ seconds: Double) { RunLoop.main.run(until: Date() + seconds) }
        func doIt() {
            for _ in 0..<2 {
                window.handle(.gesture(.began))
                window.handle(.fingers([Touch(id: 1, x: 40, y: 40), Touch(id: 2, x: 60, y: 42), Touch(id: 3, x: 80, y: 40)], width: 130, height: 80))
                window.handle(.gesture(.step(GestureStep(fingers: 4, move: .tap))))
            }
            wait(GestureRecorder.pause + 0.2)
        }
        XCTAssertFalse(menu.isEnabled)
        doIt()
        XCTAssertEqual(window.recorder.stage, .again)
        doIt()
        XCTAssertEqual(window.recorder.stage, .done)
        XCTAssertEqual(listening, [true, false], "grabado, deja de escuchar")
        XCTAssertTrue(menu.isEnabled)
        XCTAssertFalse(save.isEnabled, "falta elegir qué hace")
        func pick(_ action: GestureAction) {
            menu.select(menu.itemArray.first { $0.representedObject as? String == action.rawValue })
            _ = menu.target?.perform(menu.action)
        }
        pick(.openWeb)
        XCTAssertFalse(save.isEnabled, "falta la dirección")
        pick(.timer)
        XCTAssertTrue(save.isEnabled)
        _ = save.target?.perform(save.action)
        XCTAssertEqual(saved?.steps, steps("4:tap 4:tap"))
        XCTAssertEqual(saved?.action, .timer)
        XCTAssertEqual(saved?.detail, "5")
        XCTAssertFalse(panel.isVisible)
    }

    @MainActor
    func testElMenuApagaYBorra() throws {
        var gestures = CustomGestures([CustomGesture(steps: steps("4:tap"), action: .wifi), CustomGesture(steps: steps("5:tap"), action: .darkMode)])
        var edited: [CustomGesture?] = []
        func menu() throws -> NSMenu { try XCTUnwrap(GestureMenu(gestures: gestures.all, change: { $0(&gestures) }, edit: { edited.append($0) }).item().submenu) }
        func press(_ item: NSMenuItem?) { _ = item?.target?.perform(item?.action) }
        press(try menu().items.first)
        press(try menu().items[2].submenu?.items[1])
        XCTAssertEqual(edited.map { $0?.action }, [nil, .wifi])
        press(try menu().items[2].submenu?.items[0])
        XCTAssertEqual(gestures.active.map(\.action), [.darkMode])
        press(try menu().items[2].submenu?.items.last)
        XCTAssertEqual(gestures.all.map(\.action), [.darkMode])
    }
}
