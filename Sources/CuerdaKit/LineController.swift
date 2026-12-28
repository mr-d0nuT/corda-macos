import AppKit
import Carbon.HIToolbox
import UniformTypeIdentifiers

/// La franja bajo la barra de menús: une la cuerda, el teclado y el ratón.
@MainActor
final class LineController: NSObject, NSSearchFieldDelegate {
    private static let searchHeight: CGFloat = 48

    /// Con las coordenadas hacia abajo, como todo lo que cuelga de la cuerda.
    private final class Sheet: NSView {
        override var isFlipped: Bool { true }
    }

    private let line: Clothesline
    private let clipboard: ClipboardInbox
    private let vault: FileVault
    private let panel = OverlayPanel(NSRect(x: 0, y: 0, width: 800, height: LineScene.height))
    private let sheet = Sheet()
    private let view = LineView()
    private let search = NSSearchField()
    private var clock: FrameClock?

    private var screen = NSScreen.main ?? NSScreen.screens[0]
    private(set) var isOpen = false
    private var searching = false
    private var menuOpen = false
    /// Abierta con el teclado o el menú: espera al ratón en vez de recogerse sola.
    private var waitsForPointer = false
    private var slide: CGFloat = 0          // 0 recogida, 1 a la vista
    private var stayUntil = Date.distantPast
    private var restingSince: Date?
    private var awaySince: Date?
    private var lastDrop = Date.distantPast
    /// Archivos llevados a la papelera, por si se deshace.
    private var trashed: [(garment: Garment, place: URL)] = []
    /// El portapapeles de arrastre cambia al empezar a arrastrar algo.
    private let dragBoard = NSPasteboard(name: .drag)
    private lazy var lastDrag = dragBoard.changeCount

    /// Archivos soltados en la cuerda y lo que se ha elegido hacer con ellos. Devuelve los que han fallado.
    var onDrop: ([URL], Intake.Drop, @escaping ([URL]) -> Void) -> Void = { _, _, _ in }

    init(line: Clothesline, clipboard: ClipboardInbox, vault: FileVault) {
        self.line = line
        self.vault = vault
        self.clipboard = clipboard
        super.init()

        let host = NSView()
        panel.contentView = host
        host.addSubview(sheet)
        sheet.addSubview(view)
        search.placeholderString = "Busca en notas, enlaces y en el texto de las capturas"
        search.delegate = self
        search.controlSize = .large
        sheet.addSubview(search)

        line.onChange = { [weak self] in self?.refresh() }
        view.onCopy = { [weak self] in self?.copy($0) }
        view.onOpen = { [weak self] in self?.open($0) }
        view.onTakeDown = { [weak self] in self?.takeDown([$0]) }
        view.onMenu = { [weak self] in self?.showMenu($0, $1) }
        view.onMove = { [weak self] garment, neighbour in
            guard let self else { return }
            if !line.move(garment, before: neighbour) { refresh() }
        }
        view.onCarryCancelled = { [weak self] in self?.refresh() }
        // Entre los resultados de una búsqueda no hay un sitio al que moverla.
        view.canMove = { [weak self] in self?.searching == false }
        view.registerForDraggedTypes([.fileURL])
        view.onDrop = { [weak self] in self?.askWhatToDo(with: $0, at: $1) }
        view.onKey = { [weak self] in self?.handleKey($0) ?? false }
        panel.onKeyEquivalent = { [weak self] in self?.handleShortcut($0) ?? false }

        let timer = Timer(timeInterval: 0.05, repeats: true) { [weak self] _ in
            MainActor.assumeIsolated { self?.followPointer() }
        }
        timer.tolerance = 0.02
        RunLoop.main.add(timer, forMode: .common)
    }

    // MARK: Contenido

    private var shown: [Garment] { line.inOrder(matching: searching ? search.stringValue : "") }

    private func refresh() { view.scene.show(shown) }

    func hang(_ garment: Garment) {
        view.scene.closeGaps()
        if let leaving = line.nextToLeave { drop(leaving) }
        line.hang(garment)
        readText(garment)
    }

    func readText(_ garment: Garment) {
        guard let picture = garment.picture else { return }
        TextRecognizer.read(picture) { [weak self] text in
            garment.recognizedText = text
            if let self, searching { refresh() }
        }
    }

    /// Descuelga las prendas. Si alguna es un original que solo está en la cuerda, antes pregunta.
    func takeDown(_ wanted: [Garment]) {
        var garments = wanted
        let originals = garments.filter { $0.origin != nil && $0.hasFile }
        if !originals.isEmpty {
            menuOpen = true
            let choice = askAboutOriginals(originals)
            menuOpen = false
            awaySince = nil
            stayUntil = Date().addingTimeInterval(2.5)   // que dé tiempo a ver la caída
            guard choice != .cancel else { return }
            let stuck = originals.filter { choice == .giveBack ? !giveBack($0) : !throwAway($0) }
            garments.removeAll(where: stuck.contains)
            if !stuck.isEmpty { return sayStuck(stuck, choice, thenTakeDown: garments) }
        }
        letDown(garments)
    }

    private func letDown(_ garments: [Garment]) {
        guard !garments.isEmpty else { return }
        garments.forEach(drop)
        line.takeDown(garments)
        let safe = garments.contains { garment in trashed.contains { $0.garment == garment } } ? "  ·  Archivo en la papelera"
            : garments.contains(where: \.kept) ? "  ·  La copia sigue en la carpeta de Cuerda" : ""
        view.scene.say((garments.count == 1 ? "Descolgado" : "\(garments.count) prendas descolgadas") + safe + "  ·  ⌘Z lo devuelve")
    }

    // MARK: Archivos

    /// Al soltar archivos se pregunta. Cerrar el menú sin elegir no hace nada.
    private func askWhatToDo(with files: [URL], at point: NSPoint) {
        let menu = NSMenu()
        let count = min(files.count, Intake.filesAtOnce)
        let title = files.count == 1 ? "«\(files[0].lastPathComponent)»" : files.count > count ? "Los \(count) primeros de \(files.count) archivos" : "\(count) archivos"
        menu.addItem(withTitle: title, action: nil, keyEquivalent: "")
        menu.addItem(.separator())
        func option(_ title: String, _ way: Intake.Drop) {
            menu.addAction(title) { [weak self] in
                self?.onDrop(files, way) { failed in
                    guard !failed.isEmpty else { return }
                    self?.view.scene.say("macOS no ha dejado \(way == .move ? "mover" : "copiar") " + (failed.count == 1 ? "«\(failed[0].lastPathComponent)»" : "\(failed.count) archivos"))
                }
            }
        }
        option("Crear acceso directo", .shortcut)
        option(count == 1 ? "Mover el original a la cuerda" : "Mover los originales a la cuerda", .move)
        option("Hacer una copia en la cuerda", .copy)
        menuOpen = true
        menu.popUp(positioning: nil, at: point, in: view)
        menuOpen = false
        awaySince = nil
    }

    enum OriginalsChoice { case giveBack, trash, cancel }

    /// Se puede cambiar en las pruebas para no enseñar el aviso.
    var askAboutOriginals: ([Garment]) -> OriginalsChoice = LineController.warnAboutOriginals

    private static func warnAboutOriginals(_ originals: [Garment]) -> OriginalsChoice {
        let one = originals.count == 1
        let alert = NSAlert()
        alert.alertStyle = .warning
        alert.messageText = one ? "«\(originals[0].title)» solo está en la cuerda. ¿Seguro que quieres borrarlo?"
            : "Hay \(originals.count) archivos que solo están en la cuerda. ¿Seguro que quieres borrarlos?"
        alert.informativeText = one ? "Moviste aquí el original y no hay otra copia en su carpeta." : "Moviste aquí los originales y no hay otra copia en sus carpetas."
        // El primero es el que responde a la tecla Intro: el que no pierde nada.
        alert.addButton(withTitle: one ? "Devolver a su carpeta" : "Devolver a sus carpetas")
        alert.addButton(withTitle: "Cancelar").keyEquivalent = "\u{1b}"
        alert.addButton(withTitle: "Mover a la papelera").hasDestructiveAction = true
        NSApp.activate(ignoringOtherApps: true)
        switch alert.runModal() {
        case .alertFirstButtonReturn: return .giveBack
        case .alertThirdButtonReturn: return .trash
        default: return .cancel
        }
    }

    /// Deshace «Mover el original»: vuelve a su carpeta y la prenda pasa a ser un acceso directo.
    private func giveBack(_ garment: Garment) -> Bool {
        guard let file = garment.file, let origin = garment.origin, let back = try? vault.giveBack(file, to: origin) else { return false }
        garment.file = back
        garment.title = back.lastPathComponent
        garment.kept = false
        garment.origin = nil
        line.edited()
        return true
    }

    private func throwAway(_ garment: Garment) -> Bool {
        guard let file = garment.file, let place = try? vault.trash(file) else { return false }
        trashed.append((garment, place))
        return true
    }

    /// Lo que no se ha podido mover se queda colgado: descolgarlo sería perderlo de vista.
    private func sayStuck(_ stuck: [Garment], _ choice: OriginalsChoice, thenTakeDown rest: [Garment]) {
        letDown(rest)
        let what = stuck.count == 1 ? "«\(stuck[0].title)»" : "\(stuck.count) archivos"
        view.scene.say("macOS no ha dejado " + (choice == .giveBack ? "devolver \(what) a su carpeta" : "llevar \(what) a la papelera"))
    }

    /// Al deshacer, saca de la papelera los archivos de las prendas que han vuelto.
    private func recoverFromTrash() -> Bool {
        let hanging = line.inOrder()
        let back = trashed.filter { hanging.contains($0.garment) }
        trashed.removeAll { hanging.contains($0.garment) }
        return back.allSatisfy { garment, place in
            guard let file = garment.file else { return false }
            return (try? FileManager.default.moveItem(at: place, to: file)) != nil
        }
    }

    /// Suelta la prenda a la vista: cae y desaparece.
    private func drop(_ garment: Garment) {
        // Se respeta "Reducir movimiento" de macOS.
        guard isOpen, slide > 0.5, !NSWorkspace.shared.accessibilityDisplayShouldReduceMotion,
              let fall = view.scene.letGo(garment) else { return }
        lastDrop = Date()
        let rope = panel.convertPoint(toScreen: view.convert(fall.rope, to: nil))
        FallingGarment.letGo(garment, from: rope, posture: fall.posture, scale: view.scene.scale)
    }

    private func copy(_ garment: Garment) {
        if garment.kind == .file && !garment.hasFile { return sayFileIsGone() }
        if clipboard.write(garment) { view.scene.markCopied(garment) } else { sayClipboardFailed() }
    }

    private func sayClipboardFailed() { view.scene.say("macOS no ha dejado copiar. Prueba otra vez.") }

    private func sayFileIsGone() { view.scene.say("El archivo ya no está donde estaba.") }

    private func open(_ garment: Garment) {
        switch garment.kind {
        case .note:
            NoteEditor.edit(garment) { [weak self] text in
                garment.text = text
                garment.title = Intake.firstLine(text)
                self?.line.edited()
            }
        case .link:
            if let url = URL(string: garment.text) { NSWorkspace.shared.open(url) }
        case .file:
            guard garment.hasFile, let file = garment.file else { return sayFileIsGone() }
            NSWorkspace.shared.open(file)
        case .picture:
            guard garment.hasFile, let file = garment.file else {
                view.scene.say("El archivo ya no está. La imagen aún se puede copiar o guardar.")
                return
            }
            NSWorkspace.shared.open(file)
        }
    }

    private func saveAs(_ garment: Garment) {
        let dialog = NSSavePanel()
        let picture = garment.kind == .picture
        let original = garment.hasFile ? garment.file : nil
        let suffix = picture ? (original?.pathExtension.lowercased() ?? "png") : "txt"
        dialog.nameFieldStringValue = picture ? ((garment.title as NSString).deletingPathExtension + "." + suffix) : "nota.txt"
        if let type = UTType(filenameExtension: suffix) { dialog.allowedContentTypes = [type] }
        NSApp.activate(ignoringOtherApps: true)
        guard dialog.runModal() == .OK, let target = dialog.url else { return }
        do {
            let data: Data
            if !picture {
                data = Data(garment.text.utf8)
            } else if let original {
                data = try Data(contentsOf: original)
            } else if let image = garment.picture, let png = Pictures.encode(image) {
                data = png
            } else {
                return
            }
            try data.write(to: target, options: .atomic)
            view.scene.say("Guardado")
        } catch {
            NSAlert(error: error).runModal()
        }
    }

    private func showMenu(_ garment: Garment, _ event: NSEvent) {
        let menu = NSMenu()
        menu.addAction("Copiar") { [weak self] in self?.copy(garment) }
        if !garment.recognizedText.isEmpty {
            menu.addAction("Copiar el texto de la imagen") { [weak self] in
                guard let self else { return }
                if clipboard.write(garment.recognizedText) { view.scene.markCopied(garment) } else { sayClipboardFailed() }
            }
        }
        menu.addAction(garment.kind == .note ? "Editar" : "Abrir") { [weak self] in self?.open(garment) }
        if garment.kind == .file {
            menu.addAction("Mostrar en el Finder") { [weak self] in
                guard garment.hasFile, let file = garment.file else { self?.sayFileIsGone(); return }
                NSWorkspace.shared.activateFileViewerSelecting([file])
            }
        } else {
            menu.addAction("Guardar como…") { [weak self] in self?.saveAs(garment) }
        }
        menu.addItem(.separator())
        if garment.origin != nil {
            menu.addAction("Devolver a su carpeta") { [weak self] in
                guard let self else { return }
                if giveBack(garment) { view.scene.say("Devuelto a su carpeta") } else { sayStuck([garment], .giveBack, thenTakeDown: []) }
            }
        }
        menu.addAction(garment.pinned ? "Dejar de fijar" : "Fijar") { [weak self] in self?.line.togglePin(garment) }
        if garment.kind != .file {
            menu.addAction("Dejar flotando en pantalla") { [weak self] in
                FloatingWindow.show(garment)
                self?.close()
            }
        }
        menu.addItem(.separator())
        menu.addAction("Descolgar") { [weak self] in self?.takeDown([garment]) }
        menuOpen = true
        NSMenu.popUpContextMenu(menu, with: event, for: view)
        menuOpen = false
        awaySince = nil
    }

    // MARK: Abrir y recoger

    func toggle() {
        if isOpen { close() } else { open(onPurpose: true) }
    }

    /// - Parameters:
    ///   - search: abre también el buscador.
    ///   - onPurpose: pedida con el teclado o el menú, no al acercar el ratón.
    ///   - seconds: tiempo que se queda a la vista aunque el ratón esté lejos.
    func open(search wantsSearch: Bool = false, onPurpose: Bool, staying seconds: TimeInterval = 0) {
        let pointer = NSEvent.mouseLocation
        screen = NSScreen.screens.first { NSMouseInRect(pointer, $0.frame, false) } ?? NSScreen.main ?? screen
        if !onPurpose && Self.isFullScreen(screen) { return }
        waitsForPointer = onPurpose
        stayUntil = Date().addingTimeInterval(seconds)
        awaySince = nil
        searching = wantsSearch
        search.isHidden = !wantsSearch

        // Cuelga justo debajo de la barra de menús, y de la muesca si la hay.
        let size = NSSize(width: screen.frame.width, height: LineScene.height + (wantsSearch ? Self.searchHeight : 0))
        panel.setFrame(NSRect(x: screen.frame.minX, y: screen.visibleFrame.maxY - size.height, width: size.width, height: size.height), display: false)
        sheet.setFrameSize(size)
        view.frame = NSRect(x: 0, y: 0, width: size.width, height: LineScene.height)
        search.frame = NSRect(x: (size.width - 430) / 2, y: LineScene.height + 6, width: 430, height: 30)
        view.syncAppearance()
        refresh()

        if !isOpen {
            isOpen = true
            placeSheet()
            panel.orderFrontRegardless()
            view.scene.visible = true
            view.scene.gust()
            clock?.stop()
            clock = FrameClock(view) { [weak self] in self?.step($0) }
        }
        guard onPurpose else { return }
        panel.makeKeyAndOrderFront(nil)
        panel.makeFirstResponder(wantsSearch ? search : view)
    }

    func close() {
        guard isOpen else { return }
        isOpen = false
        view.scene.visible = false
    }

    private func step(_ elapsed: CGFloat) {
        // Se mueve el contenido y no la ventana: con otro monitor encima, una ventana que
        // subiera se vería cruzarlo.
        let target: CGFloat = isOpen ? 1 : 0
        if slide != target {
            slide += (target - slide) * min(1, elapsed * (isOpen ? 13 : 20))
            if abs(slide - target) < 0.004 { slide = target }
            placeSheet()
        }
        view.scene.advance(elapsed)
        view.needsDisplay = true
        if !isOpen && slide == 0 { hide() }
    }

    private func placeSheet() {
        guard let host = panel.contentView else { return }
        sheet.setFrameOrigin(NSPoint(x: 0, y: host.bounds.height - sheet.frame.height + (1 - slide) * sheet.frame.height))
    }

    /// Con la cuerda recogida no se anima nada: ni CPU ni batería.
    private func hide() {
        clock?.stop()
        clock = nil
        panel.orderOut(nil)
        searching = false
        search.stringValue = ""
        view.scene.selected = nil
        view.scene.showsNumbers = false
        view.scene.awaitingDrop = false
        view.scene.cancelCarry()
        view.scene.pointerMoved(to: nil)
        view.scene.closeGaps()
        refresh()
    }

    /// Una aplicación a pantalla completa tapa también la barra de menús.
    private static func isFullScreen(_ screen: NSScreen) -> Bool {
        guard let front = NSWorkspace.shared.frontmostApplication, front.bundleIdentifier != "com.apple.finder",
              let windows = CGWindowListCopyWindowInfo([.optionOnScreenOnly, .excludeDesktopElements], kCGNullWindowID) as? [[String: Any]]
        else { return false }
        return windows.contains { window in
            guard window[kCGWindowOwnerPID as String] as? pid_t == front.processIdentifier,
                  window[kCGWindowLayer as String] as? Int == 0,
                  let bounds = window[kCGWindowBounds as String] as? NSDictionary,
                  let area = CGRect(dictionaryRepresentation: bounds) else { return false }
            return fills(area, screen.frame, notch: screen.safeAreaInsets.top)
        }
    }

    /// Con muesca, lo que está a pantalla completa empieza un punto por debajo de ella. Una ventana
    /// ampliada empieza más abajo, tras la barra de menús, y no cuenta.
    static func fills(_ window: CGRect, _ screen: CGRect, notch: CGFloat) -> Bool {
        window.minX == screen.minX && window.width == screen.width && window.height >= screen.height - (notch > 0 ? notch + 1 : 0)
    }

    // MARK: Ratón

    private var pointerIsOnLine: Bool {
        let bottom = panel.frame.minY - 30
        let area = NSRect(x: screen.frame.minX, y: bottom, width: screen.frame.width, height: screen.frame.maxY - bottom)
        return NSMouseInRect(NSEvent.mouseLocation, area, false)
    }

    private func followPointer() {
        let now = Date()
        followDrag()
        guard isOpen else {
            let pointer = NSEvent.mouseLocation
            guard let screen = NSScreen.screens.first(where: { NSMouseInRect(pointer, $0.frame, false) }),
                  pointer.y >= screen.frame.maxY - 3,
                  abs((pointer.x - screen.frame.minX) / screen.frame.width - 0.5) <= 0.2 else {
                restingSince = nil
                return
            }
            if restingSince == nil { restingSince = now }
            if let restingSince, now.timeIntervalSince(restingSince) >= 0.16 {
                self.restingSince = nil
                open(onPurpose: false)
            }
            return
        }

        if pointerIsOnLine {
            waitsForPointer = false
            awaySince = nil
            return
        }
        // Los huecos se cierran al apartar el ratón, cuando la caída ya ha terminado.
        if view.scene.hasGaps, now.timeIntervalSince(lastDrop) > FallMotion.duration { view.scene.closeGaps() }
        if searching || waitsForPointer || menuOpen || now < stayUntil { return }
        if awaySince == nil { awaySince = now }
        if let awaySince, now.timeIntervalSince(awaySince) >= 0.22 { close() }
    }

    /// Al arrastrar un archivo desde otra aplicación, la cuerda enseña dónde soltarlo.
    private func followDrag() {
        guard NSEvent.pressedMouseButtons & 1 != 0 else {
            lastDrag = dragBoard.changeCount
            view.scene.awaitingDrop = false
            return
        }
        guard isOpen, !view.draggingOut, !view.scene.awaitingDrop, dragBoard.changeCount != lastDrag else { return }
        view.scene.awaitingDrop = dragBoard.types?.contains(.fileURL) == true
    }

    // MARK: Teclado

    /// ⌘1 … ⌘9 y ⌘Z.
    private func handleShortcut(_ event: NSEvent) -> Bool {
        guard isOpen, event.modifierFlags.intersection([.command, .option, .control, .shift]) == .command,
              let key = event.charactersIgnoringModifiers else { return false }
        if let number = Int(key), (1...9).contains(number) {
            let loose = shown.filter { !$0.pinned }
            if number <= loose.count { copy(loose[number - 1]) }
            return true
        }
        // En el buscador, ⌘Z deshace lo escrito.
        guard key == "z", panel.firstResponder === view else { return false }
        if line.undo() { view.scene.say(recoverFromTrash() ? "Deshecho" : "Deshecho  ·  El archivo sigue en la papelera: sácalo desde el Finder") }
        return true
    }

    private func handleKey(_ event: NSEvent) -> Bool {
        switch Int(event.keyCode) {
        case kVK_Escape:
            close()
        case kVK_Return, kVK_ANSI_KeypadEnter:
            if let selected = view.scene.selected { copy(selected) }
        case kVK_LeftArrow, kVK_RightArrow:
            let shown = self.shown
            guard !shown.isEmpty else { return true }
            let step = Int(event.keyCode) == kVK_RightArrow ? 1 : -1
            let current = view.scene.selected.flatMap { shown.firstIndex(of: $0) } ?? (step > 0 ? -1 : shown.count)
            view.scene.selected = shown[(current + step + shown.count) % shown.count]
        case kVK_Delete, kVK_ForwardDelete:
            if let selected = view.scene.selected { takeDown([selected]) }
        default:
            return false
        }
        return true
    }

    // MARK: Búsqueda

    func controlTextDidChange(_ notification: Notification) { refresh() }

    func control(_ control: NSControl, textView: NSTextView, doCommandBy command: Selector) -> Bool {
        switch command {
        case #selector(NSResponder.cancelOperation(_:)):
            close()
        case #selector(NSResponder.insertNewline(_:)):
            if let first = shown.first { copy(first) }
        default:
            return false
        }
        return true
    }
}

// MARK: Menús con acciones sencillas

private final class ActionItem: NSMenuItem {
    private let run: () -> Void

    init(_ title: String, _ run: @escaping () -> Void) {
        self.run = run
        super.init(title: title, action: #selector(fire), keyEquivalent: "")
        target = self
    }

    required init(coder: NSCoder) { fatalError("no se guarda en disco") }

    @objc private func fire() { run() }
}

extension NSMenu {
    @discardableResult
    func addAction(_ title: String, _ run: @escaping () -> Void) -> NSMenuItem {
        let item = ActionItem(title, run)
        addItem(item)
        return item
    }
}
