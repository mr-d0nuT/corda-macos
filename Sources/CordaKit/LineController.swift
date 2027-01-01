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
    /// Bajada con el trackpad: se queda hasta que se recoja a propósito.
    private var holds = false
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
    var onDrop: ([URL], Intake.Drop, Clothesline.Spot, @escaping ([URL]) -> Void) -> Void = { _, _, _, _ in }

    init(line: Clothesline, clipboard: ClipboardInbox, vault: FileVault) {
        self.line = line
        self.vault = vault
        self.clipboard = clipboard
        super.init()

        let host = NSView()
        panel.contentView = host
        host.addSubview(sheet)
        sheet.addSubview(view)
        search.delegate = self
        search.controlSize = .large
        sheet.addSubview(search)

        line.onChange = { [weak self] in self?.refresh() }
        view.onCopy = { [weak self] in self?.copy($0) }
        view.onOpen = { [weak self] in self?.open($0) }
        view.onTakeDown = { [weak self] in self?.takeDown([$0]) }
        view.onPin = { [weak self] in self?.togglePin($0) }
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

    /// - Parameter spot: dónde, si se ha soltado a mano. Entonces ocupa el sitio de la hoja que esperaba.
    func hang(_ garment: Garment, at spot: Clothesline.Spot? = nil) {
        view.scene.closeGaps()
        if spot != nil { view.scene.welcome(garment) }
        line.hang(garment, at: spot ?? .first)
        if isOpen { view.scene.reveal(garment) }
        lookInside(garment)
    }

    /// Lee el texto de las imágenes y busca la primera página de los documentos.
    func lookInside(_ garment: Garment) {
        if garment.kind == .file, garment.hasFile, let file = garment.file {
            PagePreview.make(for: file) { [weak self] page in
                garment.preview = page
                self?.refresh()
            }
        }
        guard garment.kind == .picture, garment.recognizedText == nil else { return }
        // Si ya se había aligerado se lee del archivo cuando le toque, y así no están todas a la vez en memoria.
        let whole = garment.isWhole ? garment.picture : nil, file = garment.file
        TextRecognizer.read({ whole ?? file.flatMap { try? Data(contentsOf: $0) }.flatMap(Pictures.decode) }) { [weak self] text in
            garment.recognizedText = text
            self?.line.edited()   // se guarda, y no hay que volver a leerla al reiniciar
        }
    }

    /// Descuelga las prendas. Si alguna es un original que solo está en la cuerda, antes pregunta.
    func takeDown(_ wanted: [Garment]) {
        var garments = wanted, stuck: [Garment] = [], choice = OriginalsChoice.trash
        let originals = garments.filter { $0.origin != nil && $0.hasFile }
        if !originals.isEmpty {
            menuOpen = true
            choice = askAboutOriginals(originals)
            menuOpen = false
            awaySince = nil
            stayUntil = Date().addingTimeInterval(2.5)   // que dé tiempo a ver la caída
            guard choice != .cancel else { return }
            stuck = originals.filter { choice == .giveBack ? !giveBack($0) : !throwAway($0) }
        }
        if stuck.isEmpty {
            stuck = garments.filter { $0.onlyHere && $0.hasFile && !throwAway($0) }
            if !stuck.isEmpty { choice = .trash }
        }
        garments.removeAll(where: stuck.contains)
        if stuck.isEmpty { letDown(garments) } else { sayStuck(stuck, choice, thenTakeDown: garments) }
    }

    private func togglePin(_ garment: Garment) {
        line.togglePin(garment)
        view.scene.say(garment.pinned ? t("Fijado: no se descuelga al vaciar la cuerda", "Fixat: no es despenja en buidar la corda", "Pinned: it stays when you clear the line")
            : t("Ya no está fijado", "Ja no està fixat", "No longer pinned"))
    }

    private func letDown(_ garments: [Garment]) {
        guard !garments.isEmpty else { return }
        garments.forEach(drop)
        line.takeDown(garments)
        let safe = garments.contains { garment in trashed.contains { $0.garment == garment } } ? t("  ·  Archivo en la papelera", "  ·  Fitxer a la paperera", "  ·  File moved to the Trash")
            : garments.contains(where: \.kept) ? t("  ·  La copia sigue en la carpeta de Corda", "  ·  La còpia continua a la carpeta de Corda", "  ·  The copy is still in Corda’s folder") : ""
        view.scene.say((garments.count == 1 ? t("Descolgado", "Despenjat", "Taken down") : t("\(garments.count) prendas descolgadas", "\(garments.count) peces despenjades", "\(garments.count) items taken down")) + safe + t("  ·  ⌘Z lo devuelve", "  ·  ⌘Z ho torna a penjar", "  ·  ⌘Z puts it back"))
    }

    // MARK: Archivos

    /// Se puede cambiar en las pruebas para no abrir el menú. Devuelve false si se cierra sin elegir.
    var showDropMenu: (NSMenu, NSPoint, NSView) -> Bool = { $0.popUp(positioning: nil, at: $1, in: $2) }

    /// Al soltar archivos se pregunta. Cerrar el menú sin elegir no hace nada.
    private func askWhatToDo(with files: [URL], at spot: Clothesline.Spot) {
        guard let guest = view.scene.guest else { return }
        let menu = NSMenu()
        let count = min(files.count, Intake.filesAtOnce)
        let title = files.count == 1 ? "«\(files[0].lastPathComponent)»"
            : files.count > count ? t("Los \(count) primeros de \(files.count) archivos", "Els \(count) primers de \(files.count) fitxers", "The first \(count) of \(files.count) files") : t("\(count) archivos", "\(count) fitxers", "\(count) files")
        menu.addItem(withTitle: title, action: nil, keyEquivalent: "")
        menu.addItem(.separator())
        func option(_ title: String, _ way: Intake.Drop, _ symbol: String) {
            let item = menu.addAction(title) { [weak self] in
                if way != .shortcut { self?.view.scene.guestIsBusy(way == .move ? t("Moviendo…", "Movent…", "Moving…") : t("Copiando…", "Copiant…", "Copying…")) }
                self?.onDrop(files, way, spot) { failed in
                    self?.view.scene.dismissGuest(guest)   // si no la ha sustituido ninguna
                    guard !failed.isEmpty else { return }
                    self?.view.scene.say(t("macOS no ha dejado \(way == .move ? "mover" : "copiar") ", "macOS no ha deixat \(way == .move ? "moure" : "copiar") ", "macOS wouldn’t \(way == .move ? "move" : "copy") ")
                                           + (failed.count == 1 ? "«\(failed[0].lastPathComponent)»" : t("\(failed.count) archivos", "\(failed.count) fitxers", "\(failed.count) files")))
                }
            }
            item.image = NSImage(systemSymbolName: symbol, accessibilityDescription: nil)
        }
        option(t("Crear acceso directo", "Crea un accés directe", "Create a Shortcut"), .shortcut, "arrowshape.turn.up.right")
        option(count == 1 ? t("Mover el original a la cuerda", "Mou l’original a la corda", "Move the Original to the Line") : t("Mover los originales a la cuerda", "Mou els originals a la corda", "Move the Originals to the Line"), .move, "tray.and.arrow.down")
        option(t("Hacer una copia en la cuerda", "Fes-ne una còpia a la corda", "Make a Copy on the Line"), .copy, "doc.on.doc")
        menuOpen = true
        if !showDropMenu(menu, view.scene.placeUnder(guest), view) { view.scene.dismissGuest(guest) }
        menuOpen = false
        awaySince = nil
        stayUntil = Date().addingTimeInterval(2.5)   // que dé tiempo a verlo colgado
    }

    enum OriginalsChoice { case giveBack, trash, cancel }

    /// Se puede cambiar en las pruebas para no enseñar el aviso.
    var askAboutOriginals: ([Garment]) -> OriginalsChoice = LineController.warnAboutOriginals

    private static func warnAboutOriginals(_ originals: [Garment]) -> OriginalsChoice {
        let one = originals.count == 1
        let alert = NSAlert()
        alert.alertStyle = .warning
        alert.messageText = one ? t("«\(originals[0].title)» solo está en la cuerda. ¿Seguro que quieres borrarlo?", "«\(originals[0].title)» només és a la corda. Segur que el vols esborrar?", "“\(originals[0].title)” is only on the line. Are you sure you want to delete it?")
            : t("Hay \(originals.count) archivos que solo están en la cuerda. ¿Seguro que quieres borrarlos?", "Hi ha \(originals.count) fitxers que només són a la corda. Segur que els vols esborrar?", "\(originals.count) files are only on the line. Are you sure you want to delete them?")
        alert.informativeText = one ? t("Moviste aquí el original y no hay otra copia en su carpeta.", "Vas moure aquí l’original i no n’hi ha cap altra còpia a la seva carpeta.", "You moved the original here, and there is no other copy in its folder.") : t("Moviste aquí los originales y no hay otra copia en sus carpetas.", "Vas moure aquí els originals i no n’hi ha cap altra còpia a les seves carpetes.", "You moved the originals here, and there are no other copies in their folders.")
        // El primero es el que responde a la tecla Intro: el que no pierde nada.
        alert.addButton(withTitle: one ? t("Devolver a su carpeta", "Torna’l a la seva carpeta", "Return to Its Folder") : t("Devolver a sus carpetas", "Torna’ls a les seves carpetes", "Return to Their Folders"))
        alert.addButton(withTitle: t("Cancelar", "Cancel·la", "Cancel")).keyEquivalent = "\u{1b}"
        alert.addButton(withTitle: t("Mover a la papelera", "Mou a la paperera", "Move to Trash")).hasDestructiveAction = true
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
        let what = stuck.count == 1 ? "«\(stuck[0].title)»" : t("\(stuck.count) archivos", "\(stuck.count) fitxers", "\(stuck.count) files")
        view.scene.say(choice == .giveBack ? t("macOS no ha dejado devolver \(what) a su carpeta", "macOS no ha deixat tornar \(what) a la seva carpeta", "macOS wouldn’t return \(what) to its folder")
            : t("macOS no ha dejado llevar \(what) a la papelera", "macOS no ha deixat dur \(what) a la paperera", "macOS wouldn’t move \(what) to the Trash"))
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
        if garment.kind == .file && !garment.hasFile || garment.kind == .picture && garment.picture == nil { return sayFileIsGone() }
        if clipboard.write(garment) { view.scene.markCopied(garment) } else { sayClipboardFailed() }
    }

    private func sayClipboardFailed() { view.scene.say(t("macOS no ha dejado copiar. Prueba otra vez.", "macOS no ha deixat copiar. Torna-ho a provar.", "macOS wouldn’t copy it. Try again.")) }

    private func sayFileIsGone() { view.scene.say(t("El archivo ya no está donde estaba.", "El fitxer ja no és on era.", "The file is no longer where it was.")) }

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
                if garment.picture == nil { return sayFileIsGone() }
                view.scene.say(t("El archivo ya no está. La imagen aún se puede copiar o guardar.", "El fitxer ja no hi és. La imatge encara es pot copiar o desar.", "The file is gone. You can still copy or save the image."))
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
            view.scene.say(t("Guardado", "Desat", "Saved"))
        } catch {
            NSAlert(error: error).runModal()
        }
    }

    private func showMenu(_ garment: Garment, _ event: NSEvent) {
        let menu = NSMenu()
        menu.addAction(t("Copiar", "Copia", "Copy")) { [weak self] in self?.copy(garment) }
        if let text = garment.recognizedText, !text.isEmpty {
            menu.addAction(t("Copiar el texto de la imagen", "Copia el text de la imatge", "Copy Text from Image")) { [weak self] in
                guard let self else { return }
                if clipboard.write(text) { view.scene.markCopied(garment) } else { sayClipboardFailed() }
            }
        }
        menu.addAction(garment.kind == .note ? t("Editar", "Edita", "Edit") : t("Abrir", "Obre", "Open")) { [weak self] in self?.open(garment) }
        if garment.kind == .file {
            menu.addAction(t("Mostrar en el Finder", "Mostra al Finder", "Show in Finder")) { [weak self] in
                guard garment.hasFile, let file = garment.file else { self?.sayFileIsGone(); return }
                NSWorkspace.shared.activateFileViewerSelecting([file])
            }
        } else {
            menu.addAction(t("Guardar como…", "Desa com a…", "Save As…")) { [weak self] in self?.saveAs(garment) }
        }
        menu.addItem(.separator())
        if garment.origin != nil {
            menu.addAction(t("Devolver a su carpeta", "Torna’l a la seva carpeta", "Return to Its Folder")) { [weak self] in
                guard let self else { return }
                if giveBack(garment) { view.scene.say(t("Devuelto a su carpeta", "Tornat a la seva carpeta", "Returned to its folder")) } else { sayStuck([garment], .giveBack, thenTakeDown: []) }
            }
        }
        menu.addAction(garment.pinned ? t("Dejar de fijar", "Deixa de fixar", "Unpin") : t("Fijar", "Fixa", "Pin")) { [weak self] in self?.togglePin(garment) }
        if garment.kind != .file {
            menu.addAction(t("Dejar flotando en pantalla", "Deixa flotant a la pantalla", "Float on Screen")) { [weak self] in
                FloatingWindow.show(garment)
                self?.close()
            }
        }
        menu.addItem(.separator())
        menu.addAction(t("Descolgar", "Despenja", "Take Down")) { [weak self] in self?.takeDown([garment]) }
        menuOpen = true
        NSMenu.popUpContextMenu(menu, with: event, for: view)
        menuOpen = false
        awaySince = nil
    }

    // MARK: Abrir y recoger

    func toggle() {
        if isOpen { close() } else { open(onPurpose: true) }
    }

    /// Lo que un gesto grabado hace con la cuerda.
    func run(_ action: GestureAction) {
        switch action {
        case .newNote:
            NoteEditor.edit(Garment(.note)) { [weak self] text in
                self?.hang(Garment(.note, title: Intake.firstLine(text), text: text))
                self?.open(onPurpose: false, staying: 2.5)
            }
        case .copyNewest, .floatNewest:
            guard let newest = line.newest else { return tell(t("No hay nada colgado", "No hi ha res penjat", "Nothing is hanging")) }
            if action == .copyNewest {
                open(onPurpose: false, staying: 1.5)   // que se vea qué se ha copiado
                copy(newest)
            } else if newest.kind == .file {
                tell(t("Los archivos no pueden flotar", "Els fitxers no poden surar", "Files can’t float"))
            } else {
                FloatingWindow.show(newest)
            }
        default: break
        }
    }

    private func tell(_ text: String) {
        open(onPurpose: false, staying: 2)
        view.scene.say(text)
    }

    /// Desde un lado del trackpad. Baja también sobre una aplicación a pantalla completa, y no le
    /// quita el teclado a la ventana en la que se está escribiendo.
    func pull(down: Bool) {
        guard down else { return close() }
        holds = true
        if !isOpen || !NSMouseInRect(NSEvent.mouseLocation, screen.frame, false) { open(onPurpose: false) }
    }

    /// - Parameters:
    ///   - search: abre también el buscador.
    ///   - onPurpose: pedida con el teclado o el menú, no al acercar el ratón.
    ///   - seconds: tiempo que se queda a la vista aunque el ratón esté lejos.
    func open(search wantsSearch: Bool = false, onPurpose: Bool, staying seconds: TimeInterval = 0) {
        let pointer = NSEvent.mouseLocation
        screen = NSScreen.screens.first { NSMouseInRect(pointer, $0.frame, false) } ?? NSScreen.main ?? screen
        if !onPurpose && !holds && isCovered(screen) { return }
        waitsForPointer = onPurpose
        stayUntil = Date().addingTimeInterval(seconds)
        awaySince = nil
        searching = wantsSearch
        search.isHidden = !wantsSearch
        search.placeholderString = t("Busca en notas, enlaces y en el texto de las capturas", "Cerca en notes, enllaços i en el text de les captures", "Search notes, links and the text in screenshots")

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
            // Al abrirla se ve lo último que ha llegado, aunque haya mucho fijado delante.
            view.scene.rewind()
            if let first = line.loose.first { view.scene.reveal(first) }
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
        holds = false
        // Con el puntero aún arriba volvería a bajar enseguida: antes tiene que apartarse.
        restingSince = .distantFuture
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
        view.scene.forgetGuest()
        view.scene.pointerMoved(to: nil)
        view.scene.closeGaps()
        refresh()
    }

    /// Se puede cambiar en las pruebas para no poner nada a pantalla completa.
    var isCovered: (NSScreen) -> Bool = LineController.isFullScreen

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
        if searching || holds || waitsForPointer || menuOpen || now < stayUntil { return }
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
        if line.undo() { view.scene.say(recoverFromTrash() ? t("Deshecho", "Desfet", "Undone") : t("Deshecho  ·  El archivo sigue en la papelera: sácalo desde el Finder", "Desfet  ·  El fitxer continua a la paperera: treu-l’en des del Finder", "Undone  ·  The file is still in the Trash: restore it from the Finder")) }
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
            let next = shown[(current + step + shown.count) % shown.count]
            view.scene.selected = next
            view.scene.reveal(next)
        case kVK_Delete, kVK_ForwardDelete:
            if let selected = view.scene.selected { takeDown([selected]) }
        default:
            return false
        }
        return true
    }

    // MARK: Búsqueda

    func controlTextDidChange(_ notification: Notification) {
        refresh()
        view.scene.rewind()   // los resultados se miran desde el principio
    }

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
