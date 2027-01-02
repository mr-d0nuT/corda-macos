import AppKit
import UniformTypeIdentifiers

/// El trackpad con los dedos y el rastro que dejan.
struct PadArt {
    var size = (width: 130.0, height: 80.0)
    var fingers: [Touch] = []
    var trails: [[CGPoint]] = []   // en milímetros, como los dedos
    var hint = ""
    /// El gesto ya grabado, en vez de los dedos.
    var steps: [GestureStep] = []

    func render(in context: CGContext, _ area: CGRect, theme: Theme) {
        let pad = area.insetBy(dx: 1, dy: 1), plate = CGPath.rounded(pad, 16)
        context.fill(plate, theme.dark ? rgb(56, 57, 63) : rgb(244, 240, 231))
        context.stroke(plate, theme.outline, width: 1.5)
        guard steps.isEmpty else { return draw(steps, in: context, pad, theme) }
        func place(_ point: CGPoint) -> CGPoint {
            CGPoint(x: pad.minX + point.x / size.width * pad.width, y: pad.maxY - point.y / size.height * pad.height)
        }
        let blue = theme.dark ? rgb(120, 164, 226) : Theme.accent
        context.saveGState()
        context.addPath(plate)
        context.clip()
        for trail in trails where trail.count > 1 {
            context.stroke(CGPath.through(trail.map(place), closed: false), blue.copy(alpha: 0.45) ?? blue, width: 7)
        }
        for finger in fingers {
            let center = place(CGPoint(x: finger.x, y: finger.y))
            context.glow(blue.copy(alpha: 0.35) ?? blue, at: center, radius: 30)
            context.fill(CGPath(ellipseIn: CGRect(x: center.x - 13, y: center.y - 13, width: 26, height: 26), transform: nil), blue)
        }
        context.restoreGState()
        guard fingers.isEmpty, trails.isEmpty, !hint.isEmpty else { return }
        let text = Lettering(hint, .systemFont(ofSize: 13), theme.ink.copy(alpha: 0.55) ?? theme.ink, fitting: CGSize(width: pad.width - 60, height: 80))
        text.draw(at: CGPoint(x: pad.midX - text.size.width / 2, y: pad.midY - text.size.height / 2))
    }

    /// Un cuadro por paso: los dedos y, debajo, lo que hacen.
    private func draw(_ steps: [GestureStep], in context: CGContext, _ pad: CGRect, _ theme: Theme) {
        let blue = theme.dark ? rgb(120, 164, 226) : Theme.accent, cell = pad.width / CGFloat(steps.count)
        for (index, step) in steps.enumerated() {
            let middle = pad.minX + cell * (CGFloat(index) + 0.5)
            for finger in 0..<step.fingers {
                let place = CGFloat(finger) - CGFloat(step.fingers - 1) / 2
                let center = CGPoint(x: middle + place * 18, y: pad.midY - 26 + place * place * 3)   // en arco, como los de una mano
                context.fill(CGPath(ellipseIn: CGRect(x: center.x - 7, y: center.y - 7, width: 14, height: 14), transform: nil), blue)
            }
            let short = step.title.count < 4
            let text = Lettering(step.title, .systemFont(ofSize: short ? 30 : 15, weight: .medium), theme.ink, fitting: CGSize(width: cell - 8, height: 60))
            text.draw(at: CGPoint(x: middle - text.size.width / 2, y: pad.midY + 30 - text.size.height / 2))
        }
    }
}

/// Graba un gesto y deja elegir qué hace, o cambia lo que hace uno ya grabado.
@MainActor
final class GestureWindow: NSObject, NSWindowDelegate, NSTextFieldDelegate {
    private final class Pad: NSView {
        var art = PadArt() { didSet { needsDisplay = true } }
        override var isFlipped: Bool { true }
        override func draw(_ dirtyRect: NSRect) {
            guard let context = NSGraphicsContext.current?.cgContext else { return }
            art.render(in: context, bounds, theme: Theme(dark: effectiveAppearance.bestMatch(from: [.aqua, .darkAqua]) == .darkAqua))
        }
    }

    private static let width: CGFloat = 440

    var onListen: (Bool) -> Void = { _ in }
    var onSave: (CustomGesture) -> Void = { _ in }
    var onClose: () -> Void = {}

    private let panel: NSPanel
    private let pad = Pad()
    private let heading = NSTextField(labelWithString: "")
    private let steps = NSTextField(labelWithString: " ")
    private let advice = NSTextField(wrappingLabelWithString: " ")
    private let actions = NSPopUpButton()
    private let detailRow = NSStackView()
    private let choose = NSButton(title: "", target: nil, action: nil)
    private let chosen = NSTextField(labelWithString: "")
    private let web = NSTextField()
    private let shortcuts = NSPopUpButton()
    private let minutes = NSPopUpButton()
    private let again = NSButton(title: t("Grabar otra vez", "Torna a gravar", "Record Again"), target: nil, action: nil)
    private let cancel = NSButton(title: t("Cancelar", "Cancel·la", "Cancel"), target: nil, action: nil)
    private let accept = NSButton(title: t("Guardar", "Desa", "Save"), target: nil, action: nil)

    private let known: [CustomGesture]
    private var gesture: CustomGesture?
    private(set) var recorder: GestureRecorder
    private var detail: String?
    /// Por el orden en que se apoyaron los dedos y el número de cada uno.
    private var trails: [[Int]: [CGPoint]] = [:]
    private var landings = 0
    private var fading: DispatchWorkItem?
    private var waiting: DispatchWorkItem?
    private var shortcutsLoaded = false

    init(_ gesture: CustomGesture?, known: [CustomGesture]) {
        self.gesture = gesture
        self.known = known
        recorder = gesture.map { GestureRecorder(done: $0.steps) } ?? GestureRecorder()
        detail = gesture?.detail
        panel = NSPanel(contentRect: NSRect(x: 0, y: 0, width: 480, height: 480), styleMask: [.titled, .closable], backing: .buffered, defer: false)
        super.init()
        panel.title = gesture == nil ? t("Grabar un gesto", "Grava un gest", "Record a Gesture") : t("Cambiar un gesto", "Canvia un gest", "Change a Gesture")
        panel.level = .floating
        panel.hidesOnDeactivate = false
        panel.isReleasedWhenClosed = false
        panel.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary]
        panel.delegate = self
        build()
        if let gesture { select(gesture.action) }
        update()
    }

    private func build() {
        heading.font = .systemFont(ofSize: 16, weight: .semibold)
        steps.font = .systemFont(ofSize: 15, weight: .medium)
        steps.alignment = .center
        advice.textColor = .secondaryLabelColor
        advice.font = .systemFont(ofSize: 12)
        advice.preferredMaxLayoutWidth = Self.width

        let menu = NSMenu()
        menu.autoenablesItems = false
        menu.addItem(withTitle: t("Elige qué hace…", "Tria què fa…", "Choose What It Does…"), action: nil, keyEquivalent: "")
        for group in GestureAction.groups {
            menu.addItem(.separator())
            menu.addItem(withTitle: group.title, action: nil, keyEquivalent: "").isEnabled = false
            for action in group.actions {
                let item = menu.addItem(withTitle: action.title, action: nil, keyEquivalent: "")
                item.representedObject = action.rawValue
                item.indentationLevel = 1
            }
        }
        actions.menu = menu
        for count in [1, 3, 5, 10, 15, 20, 25, 30, 45, 60, 90] {
            minutes.addItem(withTitle: t("\(count) minutos", "\(count) minuts", "\(count) minutes"))
            minutes.lastItem?.representedObject = "\(count)"
        }
        web.placeholderString = "https://"
        web.delegate = self
        chosen.lineBreakMode = .byTruncatingMiddle
        chosen.setContentCompressionResistancePriority(.defaultLow, for: .horizontal)
        detailRow.orientation = .horizontal
        detailRow.setViews([choose, chosen, web, shortcuts, minutes], in: .leading)

        for (control, selector) in [(actions, #selector(actionChosen)), (choose, #selector(chooseFile)), (shortcuts, #selector(detailChosen)), (minutes, #selector(detailChosen)),
                                    (again, #selector(recordAgain)), (cancel, #selector(close)), (accept, #selector(save))] as [(NSControl, Selector)] {
            control.target = self
            control.action = selector
        }
        cancel.keyEquivalent = "\u{1b}"
        accept.keyEquivalent = "\r"

        let gap = NSView()
        gap.setContentHuggingPriority(.defaultLow, for: .horizontal)
        let buttons = NSStackView(views: [again, gap, cancel, accept])
        let column = NSStackView(views: [heading, pad, steps, advice, actions, detailRow, buttons])
        column.orientation = .vertical
        column.alignment = .leading
        column.spacing = 12
        column.edgeInsets = NSEdgeInsets(top: 18, left: 20, bottom: 16, right: 20)
        column.setCustomSpacing(18, after: detailRow)
        column.setCustomSpacing(6, after: steps)
        var rules = [pad.heightAnchor.constraint(equalToConstant: 250), advice.heightAnchor.constraint(equalToConstant: 46), detailRow.heightAnchor.constraint(equalToConstant: 26)]
        for view in [pad, steps, advice, actions, detailRow, buttons] as [NSView] { rules.append(view.widthAnchor.constraint(equalToConstant: Self.width)) }
        rules.append(web.widthAnchor.constraint(equalToConstant: Self.width))
        for view in [shortcuts, minutes] { rules.append(view.widthAnchor.constraint(greaterThanOrEqualToConstant: 180)) }
        NSLayoutConstraint.activate(rules)
        panel.contentView = column
        panel.setContentSize(column.fittingSize)
        panel.center()
    }

    func show() {
        NSApp.activate(ignoringOtherApps: true)
        panel.makeKeyAndOrderFront(nil)
        panel.makeFirstResponder(nil)
        onListen(recorder.stage != .done)
    }

    @objc func close() { panel.close() }

    func windowWillClose(_ notification: Notification) {
        waiting?.cancel()
        onListen(false)
        onClose()
    }

    // MARK: Grabar

    func handle(_ event: Trackpad.Event) {
        guard recorder.stage != .done else { return }
        switch event {
        case .edge: break
        case .fingers(let fingers, let width, let height): draw(fingers, width, height)
        case .gesture(.began):
            // Una cruz son dos rayas: la primera se queda un momento.
            if waiting == nil, fading == nil { trails = [:] }
            fading?.cancel()
            fading = nil
            landings += 1
            waiting?.cancel()
        case .gesture(.step(let step)):
            recorder.add(step)
            update()
            waitForMore()
        case .gesture(.other): waitForMore()
        case .gesture(.scribble):
            waitForMore()
            guard recorder.attempt.isEmpty else { return }
            update(t("Con un dedo solo valen estos dibujos, grandes y de una vez:\n\(Symbol.signs)", "Amb un dit només valen aquests dibuixos, grans i d’una tirada:\n\(Symbol.signs)", "With one finger only these drawings count, large and in one go:\n\(Symbol.signs)"))
        case .gesture(.unclear):
            waiting?.cancel()
            waiting = nil
            recorder.discardAttempt()
            update(t("No lo he entendido. Prueba con toques, o con movimientos rectos o en círculo.", "No ho he entès. Prova amb tocs, o amb moviments rectes o en cercle.", "I didn’t get that. Try taps, or straight or circular moves."))
        }
    }

    private func draw(_ fingers: [Touch], _ width: Double, _ height: Double) {
        pad.art.size = (width, height)
        pad.art.fingers = fingers
        for finger in fingers { trails[[landings, Int(finger.id)], default: []].append(CGPoint(x: finger.x, y: finger.y)) }
        if fingers.isEmpty, waiting == nil, fading == nil, !trails.isEmpty { fade() }
        pad.art.trails = Array(trails.values)
    }

    private func fade() {
        let work = DispatchWorkItem { [weak self] in
            MainActor.assumeIsolated {
                guard let self, self.waiting == nil else { return }
                self.fading = nil
                self.trails = [:]
                self.pad.art.trails = []
            }
        }
        fading = work
        DispatchQueue.main.asyncAfter(deadline: .now() + StepReader.between + 0.1, execute: work)
    }

    private func waitForMore() {
        waiting?.cancel()
        guard !recorder.attempt.isEmpty else { waiting = nil; return }
        let work = DispatchWorkItem { [weak self] in MainActor.assumeIsolated { self?.settle() } }
        waiting = work
        DispatchQueue.main.asyncAfter(deadline: .now() + GestureRecorder.pause, execute: work)
    }

    private func settle() {
        waiting = nil
        trails = [:]
        pad.art.trails = []
        switch recorder.settle() {
        case .nothing: break
        case .heard, .confirmed: update()
        case .different: update(t("No ha salido igual las dos veces. Empieza de nuevo.", "No ha sortit igual les dues vegades. Torna a començar.", "It wasn’t the same both times. Start over."))
        case .everyday: update(t("Con dos dedos, eso ya lo haces al usar el Mac y saltaría sin querer. Encadena dos pasos o más, y que alguno sea un toque, mantener o un círculo.",
                                 "Amb dos dits, això ja ho fas en fer servir el Mac i saltaria sense voler. Encadena dos passos o més, i que algun sigui un toc, mantenir o un cercle.",
                                 "You already do that with two fingers all the time, so it would go off by accident. Chain two or more steps, with at least one tap, hold or circle."))
        }
        if recorder.stage == .done { onListen(false) }
    }

    @objc private func recordAgain() {
        recorder = GestureRecorder()
        trails = [:]
        pad.art.trails = []
        update()
        onListen(true)
    }

    // MARK: Elegir qué hace

    private var action: GestureAction? { (actions.selectedItem?.representedObject as? String).flatMap(GestureAction.init) }

    private func select(_ action: GestureAction) {
        if let item = actions.menu?.items.first(where: { $0.representedObject as? String == action.rawValue }) { actions.select(item) }
        prepareDetail()
    }

    @objc private func actionChosen() {
        detail = nil
        web.stringValue = ""
        prepareDetail()
        update()
        if action?.need == .app || action?.need == .item { chooseFile() }
        if action?.need == .web { panel.makeFirstResponder(web) }
    }

    private func prepareDetail() {
        switch action?.need ?? .nothing {
        case .nothing: break
        case .app: choose.title = t("Elegir aplicación…", "Tria l’aplicació…", "Choose App…")
        case .item: choose.title = t("Elegir archivo o carpeta…", "Tria el fitxer o la carpeta…", "Choose File or Folder…")
        case .web: web.stringValue = detail ?? ""
        case .shortcut: loadShortcuts()
        case .minutes:
            let wanted = detail ?? "5"
            minutes.select(minutes.itemArray.first { $0.representedObject as? String == wanted })
            detail = wanted
        }
    }

    private func loadShortcuts() {
        if shortcutsLoaded {
            shortcuts.select(shortcuts.itemArray.first { $0.representedObject as? String == detail } ?? shortcuts.item(at: 0))
            return detailChosen()
        }
        shortcuts.removeAllItems()
        shortcuts.addItem(withTitle: t("Buscando atajos…", "S’estan cercant dreceres…", "Looking for shortcuts…"))
        DispatchQueue.global(qos: .userInitiated).async { [weak self] in
            let names = GestureRunner.shortcuts()
            DispatchQueue.main.async { MainActor.assumeIsolated { self?.fillShortcuts(names) } }
        }
    }

    private func fillShortcuts(_ names: [String]) {
        shortcutsLoaded = true
        shortcuts.removeAllItems()
        // Uno a uno y por su objeto: dos atajos pueden llamarse igual.
        for name in names {
            let item = NSMenuItem(title: name, action: nil, keyEquivalent: "")
            item.representedObject = name
            shortcuts.menu?.addItem(item)
        }
        if names.isEmpty { shortcuts.addItem(withTitle: t("No hay atajos en la app Atajos", "No hi ha dreceres a l’app Dreceres", "No shortcuts in the Shortcuts app")) }
        guard action?.need == .shortcut else { return }
        loadShortcuts()
    }

    @objc private func detailChosen() {
        detail = (action?.need == .minutes ? minutes : shortcuts).selectedItem?.representedObject as? String
        update()
    }

    @objc private func chooseFile() {
        let dialog = NSOpenPanel()
        if action?.need == .app {
            dialog.directoryURL = URL(fileURLWithPath: "/Applications")
            dialog.allowedContentTypes = [.application]
        } else {
            dialog.canChooseDirectories = true
        }
        dialog.beginSheetModal(for: panel) { [weak self] answer in
            MainActor.assumeIsolated {
                guard answer == .OK, let file = dialog.url else { return }
                self?.detail = file.path
                self?.update()
            }
        }
    }

    func controlTextDidChange(_ notification: Notification) {
        detail = web.stringValue
        update()
    }

    /// El gesto tal como está ahora, si ya no le falta nada.
    private var ready: CustomGesture? {
        guard recorder.stage == .done, let action else { return nil }
        var made = gesture ?? CustomGesture(steps: recorder.steps, action: action)
        made.steps = recorder.steps
        made.action = action
        made.detail = action.need == .nothing ? nil : detail
        switch action.need {
        case .nothing: break
        case .web:
            guard let url = detail.flatMap(CustomGesture.webAddress) else { return nil }
            made.detail = url.absoluteString
        default: if (detail ?? "").isEmpty { return nil }
        }
        return made
    }

    @objc private func save() {
        guard let ready else { return }
        onSave(ready)
        close()
    }

    // MARK: Lo que se ve

    private func update(_ problem: String? = nil) {
        switch recorder.stage {
        case .first: heading.stringValue = t("Haz el gesto en el trackpad", "Fes el gest al trackpad", "Make the gesture on the trackpad")
        case .again: heading.stringValue = t("Repítelo para confirmarlo", "Repeteix-lo per confirmar-lo", "Repeat it to confirm")
        case .done: heading.stringValue = t("Gesto grabado. ¿Qué hace?", "Gest gravat. Què fa?", "Gesture recorded. What does it do?")
        }
        pad.art.hint = recorder.stage == .done ? "" : t("Con tres, cuatro o cinco dedos,\nencadenando pasos con dos\no dibujando con uno:  \(Symbol.signs)", "Amb tres, quatre o cinc dits,\nencadenant passos amb dos\no dibuixant amb un:  \(Symbol.signs)", "With three, four or five fingers,\na chain of steps with two\nor a drawing with one:  \(Symbol.signs)")
        pad.art.steps = recorder.stage == .done ? recorder.steps : []
        if recorder.stage == .done { pad.art.fingers = [] }
        let shown = recorder.attempt.isEmpty ? recorder.steps : recorder.attempt
        steps.stringValue = shown.isEmpty ? " " : GestureStep.title(shown)
        advice.stringValue = problem ?? note
        advice.textColor = problem == nil ? .secondaryLabelColor : .systemOrange

        let need = action?.need ?? .nothing
        actions.isEnabled = recorder.stage == .done
        choose.isHidden = need != .app && need != .item
        chosen.isHidden = choose.isHidden
        chosen.stringValue = detail.map(CustomGesture.name) ?? ""
        web.isHidden = need != .web
        shortcuts.isHidden = need != .shortcut
        minutes.isHidden = need != .minutes
        again.isHidden = recorder.stage == .first
        accept.isEnabled = ready != nil
    }

    private var note: String {
        guard recorder.stage == .done else {
            return t("Un toque, mantener y soltar, deslizar, hacer un círculo, juntar o separar los dedos. Puedes encadenar hasta cuatro.",
                     "Un toc, mantenir i deixar anar, lliscar, fer un cercle, ajuntar o separar els dits. En pots encadenar fins a quatre.",
                     "Tap, hold and release, swipe, draw a circle, pinch or spread. You can chain up to four.")
        }
        if let other = known.first(where: { $0.steps == recorder.steps && $0.id != gesture?.id }) {
            return t("Ya lo usas para: \(other.summary). Si guardas, lo sustituye.", "Ja el fas servir per a: \(other.summary). Si deses, el substitueix.", "You already use it for: \(other.summary). Saving will replace it.")
        }
        if action == .emptyTrash {
            return t("Siempre preguntará antes de borrar. La primera vez, macOS te pedirá además que dejes a Corda usar el Finder.",
                     "Sempre preguntarà abans d’esborrar. La primera vegada, macOS et demanarà a més que deixis que Corda faci servir el Finder.",
                     "It will always ask before deleting. The first time, macOS will also ask you to let Corda use the Finder.")
        }
        if recorder.steps.contains(where: { $0.fingers == 1 }) {
            return t("Dibújalo grande y de una vez. Mientras dibujas, el puntero también se mueve.", "Dibuixa’l gran i d’una tirada. Mentre dibuixes, el punter també es mou.", "Draw it large and in one go. The pointer moves too while you draw.")
        }
        if SystemGestures.clash(recorder.steps.filter { $0.fingers == 2 }) {
            return t("Con dos dedos, macOS hará además lo suyo: cada toque es un clic derecho, y al deslizar se desplaza lo de debajo. Los toques con cuatro o cinco están libres.",
                     "Amb dos dits, macOS farà a més el que fa sempre: cada toc és un clic dret, i en lliscar es desplaça el que hi ha a sota. Els tocs amb quatre o cinc estan lliures.",
                     "With two fingers, macOS will also do its usual thing: each tap is a right click, and swiping scrolls what’s below. Taps with four or five are free.")
        }
        if SystemGestures.clash(recorder.steps) {
            return t("macOS ya usa un gesto que empieza así, y ocurrirían las dos cosas. Los toques con cuatro o cinco dedos no chocan con nada.",
                     "macOS ja fa servir un gest que comença així, i passarien les dues coses. Els tocs amb quatre o cinc dits no xoquen amb res.",
                     "macOS already uses a gesture that starts like this, so both things would happen. Taps with four or five fingers don’t clash with anything.")
        }
        return " "
    }
}
