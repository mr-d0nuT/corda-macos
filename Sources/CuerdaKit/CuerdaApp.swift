import AppKit
import Carbon.HIToolbox

@MainActor
public enum CuerdaApp {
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
    private let storage = Storage.forThisUser()
    private let line = Clothesline()
    private let clipboard = ClipboardInbox()
    private let screenshots = ScreenshotInbox(folder: ScreenshotInbox.systemFolder())
    private lazy var settings = storage.loadSettings()
    private var controller: LineController?
    private var status: StatusMenu?
    private var intake: Intake?

    func applicationDidFinishLaunching(_ notification: Notification) {
        if let id = Bundle.main.bundleIdentifier, NSRunningApplication.runningApplications(withBundleIdentifier: id).count > 1 {
            NSApp.terminate(nil)
            return
        }
        NSApp.mainMenu = Self.editMenu()

        let controller = LineController(line: line, clipboard: clipboard, vault: storage.vault)
        self.controller = controller
        restoreHung(controller)

        let intake = Intake(line: line, folder: storage.copies, vault: storage.vault) { [unowned self] in settings }
        self.intake = intake
        intake.onArrival = { controller.hang($0) }
        clipboard.onPicture = { intake.picture($0) }
        clipboard.onText = { intake.text($0) }
        clipboard.onFiles = { intake.files($0) }
        controller.onDrop = { intake.drop($0, as: $1, then: $2) }
        screenshots.onScreenshot = { intake.picture($1, file: $0) }

        let status = StatusMenu(settings: { [unowned self] in settings }) { [unowned self] key in
            settings[keyPath: key].toggle()
            storage.save(settings)
        }
        self.status = status
        status.onToggle = { controller.toggle() }
        status.onSearch = { controller.open(search: true, onPurpose: true) }
        status.onFolder = { [storage] in storage.vault.reveal() }
        status.onClear = { [line] in controller.takeDown(line.loose) }

        let toggles = HotKeys.add(kVK_ANSI_T) { controller.toggle() }
        let searches = HotKeys.add(kVK_ANSI_F) { controller.open(search: true, onPurpose: true) }
        if !toggles || !searches { NSLog("Cuerda: otra aplicación ya usa alguno de los atajos") }

        clipboard.start()
        screenshots.start()
        // Se asoma un momento al arrancar, para que se vea dónde está.
        controller.open(onPurpose: false, staying: 2.5)
        askAboutLogin()
    }

    /// Abrir Cuerda otra vez desde Aplicaciones enseña la cuerda.
    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows: Bool) -> Bool {
        controller?.open(onPurpose: true)
        return false
    }

    private func restoreHung(_ controller: LineController) {
        let hung = storage.loadHung()
        line.restore(hung)
        hung.forEach(controller.readText)
        storage.cleanCopies(keeping: hung)
        let refresh = line.onChange
        line.onChange = { [storage, line] in
            refresh()
            storage.saveHung(line.lasting)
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
            alert.messageText = "¿Quieres que Cuerda arranque al iniciar sesión?"
            alert.informativeText = "Puedes cambiarlo cuando quieras en su menú, en la barra de menús."
            alert.addButton(withTitle: "Sí, arrancar siempre")
            alert.addButton(withTitle: "Ahora no")
            if alert.runModal() == .alertFirstButtonReturn { StatusMenu.setLogin(true) }
        }
    }

    /// No se ve, pero sin él no funcionan ⌘C, ⌘V ni ⌘Z al escribir.
    private static func editMenu() -> NSMenu {
        let edit = NSMenu(title: "Edición")
        edit.addItem(withTitle: "Deshacer", action: Selector(("undo:")), keyEquivalent: "z")
        edit.addItem(withTitle: "Rehacer", action: Selector(("redo:")), keyEquivalent: "Z")
        edit.addItem(withTitle: "Cortar", action: #selector(NSText.cut(_:)), keyEquivalent: "x")
        edit.addItem(withTitle: "Copiar", action: #selector(NSText.copy(_:)), keyEquivalent: "c")
        edit.addItem(withTitle: "Pegar", action: #selector(NSText.paste(_:)), keyEquivalent: "v")
        edit.addItem(withTitle: "Seleccionar todo", action: #selector(NSText.selectAll(_:)), keyEquivalent: "a")
        let main = NSMenu()
        main.addItem(NSMenuItem())
        let holder = NSMenuItem()
        holder.submenu = edit
        main.addItem(holder)
        return main
    }
}
