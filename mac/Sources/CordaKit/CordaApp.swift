import AppKit
import Carbon.HIToolbox

@MainActor
public enum CordaApp {
    public static func run() {
        let app = NSApplication.shared
        let delegate = AppDelegate()
        app.delegate = delegate
        app.setActivationPolicy(.accessory)
        withExtendedLifetime(delegate) { app.run() }
    }
}

/// Crea las piezas y las conecta.
@MainActor
private final class AppDelegate: NSObject, NSApplicationDelegate {
    private lazy var storage = Storage.forThisUser()   // después de saber que no hay otra abierta
    private let line = Clothesline()
    private let clipboard = ClipboardInbox()
    private let screenshots = ScreenshotInbox(folder: ScreenshotInbox.systemFolder())
    private lazy var settings = storage.loadSettings()
    private var controller: LineController?
    private var status: StatusMenu?
    private var intake: Intake?
    private var updates: Updates?
    private let edges = TrackpadEdges()
    private var recorder: GestureWindow?

    func applicationDidFinishLaunching(_ notification: Notification) {
        if let id = Bundle.main.bundleIdentifier, NSRunningApplication.runningApplications(withBundleIdentifier: id).count > 1 {
            NSApp.terminate(nil)
            return
        }
        if let renamed = FormerName.renameApp(Bundle.main.bundleURL) {
            try? Updater(app: renamed).reopenAfterQuitting()
            NSApp.terminate(nil)
            return
        }
        NSApp.mainMenu = Self.editMenu()
        Language.chosen = settings.language

        let controller = LineController(line: line, clipboard: clipboard, vault: storage.vault)
        self.controller = controller
        restoreHung(controller)

        let intake = Intake(line: line, folder: storage.copies, vault: storage.vault) { [unowned self] in settings }
        self.intake = intake
        intake.onArrival = { controller.hang($0, at: $1) }
        clipboard.onPicture = { intake.picture($0) }
        clipboard.onText = { intake.text($0) }
        clipboard.onFiles = { intake.files($0) }
        controller.onDrop = { intake.drop($0, as: $1, at: $2, then: $3) }
        screenshots.onScreenshot = { intake.picture($1, file: $0) }

        let status = StatusMenu(settings: { [unowned self] in settings }) { [unowned self] edit in
            edit(&settings)
            storage.save(settings)
            edges.apply(settings.edges, settings.gestures.active)
        }
        self.status = status
        status.onGesture = { [unowned self] in editGesture($0) }
        status.onLanguage = { [unowned self] in
            settings.language = $0
            Language.chosen = $0
            storage.save(settings)
        }
        status.onToggle = { controller.toggle() }
        status.onSearch = { controller.open(search: true, onPurpose: true) }
        status.onFolder = { [storage] in storage.vault.reveal() }
        status.onClear = { [line] in controller.takeDown(line.loose) }

        let updates = Updates(settings: { [unowned self] in settings }, checked: { [unowned self] in
            settings.lastUpdateCheck = $0
            storage.save(settings)
        })
        self.updates = updates
        status.onUpdate = { updates.check(onPurpose: true) }

        let toggles = HotKeys.add(kVK_ANSI_T) { controller.toggle() }
        let searches = HotKeys.add(kVK_ANSI_F) { controller.open(search: true, onPurpose: true) }
        if !toggles || !searches { NSLog("Corda: otra aplicación ya usa alguno de los atajos") }

        edges.onLine = { controller.toggle() }
        edges.onPull = { controller.pull(down: $0) }
        edges.onSearch = { controller.open(search: true, onPurpose: true) }
        edges.runner.onLine = { controller.run($0) }
        edges.apply(settings.edges, settings.gestures.active)

        clipboard.start()
        screenshots.start()
        // Se asoma un momento al arrancar, para que se vea dónde está.
        controller.open(onPurpose: false, staying: 2.5)
        askAboutLogin()
        updates.start()
    }

    /// El puntero no puede quedarse sujeto.
    func applicationWillTerminate(_ notification: Notification) { edges.stop() }

    /// Abrir Corda otra vez desde Aplicaciones enseña la cuerda.
    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows: Bool) -> Bool {
        controller?.open(onPurpose: true)
        return false
    }

    private func editGesture(_ gesture: CustomGesture?) {
        recorder?.close()
        let window = GestureWindow(gesture, known: settings.gestures.all)
        recorder = window
        window.onListen = { [edges, weak window] on in edges.recording = on ? { window?.handle($0) } : nil }
        window.onSave = { [unowned self] in
            settings.gestures.save($0)
            storage.save(settings)
            edges.apply(settings.edges, settings.gestures.active)
            status?.rebuild()
        }
        window.onClose = { [unowned self, weak window] in if recorder === window { recorder = nil } }
        window.show()
    }

    private func restoreHung(_ controller: LineController) {
        let hung = storage.loadHung()
        line.restore(hung)
        hung.forEach(controller.lookInside)
        storage.cleanCopies(keeping: hung)
        let refresh = line.onChange
        line.onChange = { [storage, line] in
            refresh()
            storage.saveHung(line.inOrder())
        }
    }

    /// Solo la primera vez. Después se cambia en el menú.
    private func askAboutLogin() {
        guard !settings.askedAboutLogin, !LoginItem.enabled else { return }
        settings.askedAboutLogin = true
        storage.save(settings)
        DispatchQueue.main.asyncAfter(deadline: .now() + 3) {
            NSApp.activate(ignoringOtherApps: true)
            let alert = NSAlert()
            alert.messageText = t("¿Quieres que Corda arranque al iniciar sesión?", "Vols que Corda s’obri en iniciar la sessió?", "Do you want Corda to open at login?")
            alert.informativeText = t("Puedes cambiarlo cuando quieras en su menú, en la barra de menús.", "Ho pots canviar quan vulguis al seu menú, a la barra de menús.", "You can change this at any time in its menu, in the menu bar.")
            alert.addButton(withTitle: t("Sí, arrancar siempre", "Sí, obre-la sempre", "Yes, Always Open"))
            alert.addButton(withTitle: t("Ahora no", "Ara no", "Not Now"))
            if alert.runModal() == .alertFirstButtonReturn { StatusMenu.setLogin(true) }
        }
    }

    /// No se ve, pero sin él no funcionan ⌘C, ⌘V ni ⌘Z al escribir.
    private static func editMenu() -> NSMenu {
        let edit = NSMenu(title: t("Edición", "Edició", "Edit"))
        edit.addItem(withTitle: t("Deshacer", "Desfés", "Undo"), action: Selector(("undo:")), keyEquivalent: "z")
        edit.addItem(withTitle: t("Rehacer", "Refés", "Redo"), action: Selector(("redo:")), keyEquivalent: "Z")
        edit.addItem(withTitle: t("Cortar", "Retalla", "Cut"), action: #selector(NSText.cut(_:)), keyEquivalent: "x")
        edit.addItem(withTitle: t("Copiar", "Copia", "Copy"), action: #selector(NSText.copy(_:)), keyEquivalent: "c")
        edit.addItem(withTitle: t("Pegar", "Enganxa", "Paste"), action: #selector(NSText.paste(_:)), keyEquivalent: "v")
        edit.addItem(withTitle: t("Seleccionar todo", "Selecciona-ho tot", "Select All"), action: #selector(NSText.selectAll(_:)), keyEquivalent: "a")
        let main = NSMenu()
        main.addItem(NSMenuItem())
        let holder = NSMenuItem()
        holder.submenu = edit
        main.addItem(holder)
        return main
    }
}
