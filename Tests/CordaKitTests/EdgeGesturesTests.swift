import Foundation
import XCTest
@testable import CordaKit

final class EdgeGesturesTests: XCTestCase {
    private var gestures = EdgeGestures(settings: EdgeSettings(), width: 122, height: 74)
    private var now = 10.0
    private var finger: Int32 = 0

    override func setUpWithError() throws {
        gestures = EdgeGestures(settings: on(), width: 122, height: 74)
        now = 10
    }

    private func on(_ change: (inout EdgeSettings) -> Void = { _ in }) -> EdgeSettings {
        var settings = EdgeSettings()
        settings.enabled = true
        change(&settings)
        return settings
    }

    /// Un dedo que va de un punto a otro y se levanta.
    private func stroke(_ from: (Double, Double), _ to: (Double, Double), time: Double = 0.3, size: Double = 8, others: [Touch] = [], lift: Bool = true) -> [EdgeGestures.Event] {
        finger += 1
        var events: [EdgeGestures.Event] = []
        let steps = max(2, Int(time * 100))
        for step in 0...steps {
            let part = Double(step) / Double(steps)
            now += 0.01
            events += gestures.feed([Touch(id: finger, x: from.0 + (to.0 - from.0) * part, y: from.1 + (to.1 - from.1) * part, size: size)] + (step > steps / 2 ? others : []), at: now)
        }
        if lift { events += self.lift() }
        return events.filter { $0 != .armed }
    }

    private func lift() -> [EdgeGestures.Event] {
        now += 0.01
        var events = gestures.feed([], at: now)
        now += 0.2
        events += gestures.expire(at: now)
        now += 0.3
        return events
    }

    private func travelled(_ events: [EdgeGestures.Event]) -> Double {
        events.reduce(0) { if case .moved(_, let part) = $1 { return $0 + part } else { return $0 } }
    }

    func testCadaLadoDeEsquinaAEsquina() {
        gestures.settings = on { $0.bottom = .volume }
        for (edge, from, to) in [(Edge.right, (120.0, 3.0), (120.0, 71.0)), (.left, (2, 3), (2, 71)), (.top, (3, 72), (119, 72)), (.bottom, (3, 2), (119, 2))] {
            let events = stroke(from, to, time: 0.6)
            XCTAssertEqual(events.first, .began(edge))
            XCTAssertEqual(events.last, .ended(edge))
            XCTAssertEqual(travelled(events), 1, accuracy: 0.08, "\(edge): el lado entero es de 0 a 100")
            XCTAssertEqual(travelled(stroke(to, from, time: 0.6)), -1, accuracy: 0.08)
        }
    }

    func testMoverElPunteroNoCuenta() {
        XCTAssertEqual(stroke((60, 10), (60, 60)), [], "por el centro")
        XCTAssertEqual(stroke((90, 20), (121, 20)), [], "llega al borde desde dentro")
        XCTAssertEqual(stroke((121, 20), (80, 25)), [], "sale del borde hacia dentro")
        XCTAssertEqual(stroke((120, 10), (95, 60)), [], "en diagonal")
        XCTAssertEqual(stroke((112, 10), (112, 60)), [], "cerca del borde, pero no en él")
    }

    func testLlegarAlBordeYSeguirPorElNoCuenta() {
        finger += 1
        var events: [EdgeGestures.Event] = []
        for step in 0..<60 {
            now += 0.01
            let touch = step < 30 ? Touch(id: finger, x: 91 + Double(step), y: 20) : Touch(id: finger, x: 120, y: 20 + Double(step - 30))
            events += gestures.feed([touch], at: now)
        }
        XCTAssertEqual(events + lift(), [])
    }

    func testPalmaYVariosDedosNoCuentan() {
        XCTAssertEqual(stroke((120, 10), (120, 60), size: 22), [], "la palma")
        let both = [Touch(id: 900, x: 100, y: 30)]
        finger += 1
        now += 0.01
        XCTAssertEqual(gestures.feed([Touch(id: finger, x: 120, y: 30)] + both, at: now), [], "dos dedos desde la derecha: es de macOS")
        XCTAssertEqual(lift(), [])
        let events = stroke((120, 5), (120, 65), others: both)
        XCTAssertEqual(events.last, .ended(.right), "otro dedo a medias lo termina")
        XCTAssertLessThan(travelled(events), 0.6)
    }

    func testTrasMoverElPunteroHayUnaPausa() {
        finger += 1
        for x in 0..<20 { now += 0.01; _ = gestures.feed([Touch(id: finger, x: 60 + Double(x), y: 30)], at: now) }
        now += 0.01
        _ = gestures.feed([], at: now)
        now += 0.08
        XCTAssertEqual(stroke((120, 10), (120, 50)), [], "aún se está moviendo el puntero a tirones")
        XCTAssertFalse(stroke((120, 10), (120, 50)).isEmpty, "un momento después, sí")
        XCTAssertFalse(stroke((120, 10), (120, 50)).isEmpty, "y repetir el gesto no obliga a esperar")
    }

    func testEscribiendoOConElBotonPulsadoNoCuenta() {
        gestures.settings = on { $0.topRight = .mute }
        gestures.isBusy = { true }
        XCTAssertEqual(stroke((120, 10), (120, 60)), [])
        XCTAssertEqual(stroke((118, 70), (118, 70), time: 0.05) + stroke((118, 70), (118, 70), time: 0.05), [])
    }

    func testUnDedoQueDescansaNoCuenta() {
        finger += 1
        for _ in 0..<120 { now += 0.01; _ = gestures.feed([Touch(id: finger, x: 120, y: 30)], at: now) }
        var events: [EdgeGestures.Event] = []
        for step in 0..<30 { now += 0.01; events += gestures.feed([Touch(id: finger, x: 120, y: 30 + Double(step))], at: now) }
        XCTAssertEqual(events + lift(), [])
    }

    func testUnParpadeoDelTrackpadNoLoCorta() {
        _ = stroke((120, 10), (120, 40), lift: false)
        now += 0.01
        XCTAssertEqual(gestures.feed([], at: now), [])
        now += 0.05
        let back = gestures.feed([Touch(id: 777, x: 120, y: 42)], at: now)
        XCTAssertEqual(travelled(back), 2.0 / 64, accuracy: 0.001, "sigue aunque vuelva con otro número")
        XCTAssertEqual(lift(), [.ended(.right)])
    }

    func testSiElTrackpadCallaSeSuelta() {
        _ = stroke((120, 10), (120, 40), lift: false)
        XCTAssertEqual(gestures.expire(at: now + 0.5), [], "quieto, pero apoyado")
        XCTAssertEqual(gestures.expire(at: now + 2), [.ended(.right)])
    }

    func testCambiarDeCancion() {
        XCTAssertEqual(stroke((30, 2), (80, 2), time: 0.3), [.swiped(.bottom, forward: true)])
        XCTAssertEqual(stroke((80, 2), (30, 2), time: 0.3), [.swiped(.bottom, forward: false)])
        XCTAssertEqual(stroke((30, 2), (44, 2)), [], "corto")
        XCTAssertEqual(stroke((30, 2), (52, 2), time: 1.6), [], "lento")
    }

    func testDobleToqueEnUnaEsquina() {
        gestures.settings = on { $0.topRight = .mute }
        func tap(_ x: Double, _ y: Double, after pause: Double = 0.1) -> [EdgeGestures.Event] {
            finger += 1
            now += pause
            _ = gestures.feed([Touch(id: finger, x: x, y: y)], at: now)
            now += 0.06
            return gestures.feed([], at: now)
        }
        XCTAssertEqual(tap(118, 70), [])
        XCTAssertEqual(tap(117, 69), [.doubleTapped(.topRight)])
        XCTAssertEqual(tap(118, 70, after: 1), [], "el tercero empieza de nuevo")
        XCTAssertEqual(tap(118, 70, after: 0.8), [], "demasiado separados")
        XCTAssertEqual(tap(4, 70, after: 1) + tap(4, 70), [], "esquina sin función")
        XCTAssertEqual(tap(60, 40, after: 1) + tap(60, 40), [], "en el centro es un clic normal")
    }

    func testLoQueSeEligeEnElMenu() {
        gestures.settings = on { $0.right = .none; $0.area = .half; $0.width = .narrow }
        XCTAssertEqual(stroke((120, 10), (120, 60)), [], "borde sin función")
        XCTAssertEqual(stroke((2, 50), (2, 70)), [], "fuera de la zona activa")
        XCTAssertEqual(stroke((4.5, 5), (4.5, 30)), [], "fuera de la franja estrecha")
        XCTAssertFalse(stroke((2, 5), (2, 30)).isEmpty)
        gestures.settings.enabled = false
        XCTAssertEqual(stroke((2, 5), (2, 30)), [])
    }

    func testAjustesDeOtraVersion() throws {
        let saved = Data(#"{"enabled":true,"left":"algo que no existe","haptics":"strong"}"#.utf8)
        let settings = try JSONDecoder().decode(EdgeSettings.self, from: saved)
        XCTAssertTrue(settings.enabled)
        XCTAssertEqual(settings.left, .brightness)
        XCTAssertEqual(settings.haptics, .strong)
        XCTAssertEqual(try JSONDecoder().decode(EdgeSettings.self, from: JSONEncoder().encode(settings)), settings)
    }
}
