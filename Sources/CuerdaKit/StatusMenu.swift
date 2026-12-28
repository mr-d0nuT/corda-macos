import AppKit

/// El icono de la barra de menús y sus opciones.
@MainActor
final class StatusMenu: NSObject, NSMenuDelegate {
    private let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
    private let menu = NSMenu()
    private var refreshers: [() -> Void] = []

    var onToggle: () -> Void = {}
    var onSearch: () -> Void = {}
    var onClear: () -> Void = {}
    var onFolder: () -> Void = {}

    private let settings: () -> Settings
    private let change: (WritableKeyPath<Settings, Bool>) -> Void

    init(settings: @escaping () -> Settings, change: @escaping (WritableKeyPath<Settings, Bool>) -> Void) {
        self.settings = settings
        self.change = change
        super.init()

        menu.delegate = self
        hint(menu.addAction("Mostrar u ocultar la cuerda") { [weak self] in self?.onToggle() }, "t")
        hint(menu.addAction("Buscar") { [weak self] in self?.onSearch() }, "f")
        menu.addItem(.separator())
        option("Colgar imágenes y capturas", \.hangPictures)
        option("Colgar textos", \.hangNotes)
        option("Colgar enlaces", \.hangLinks)
        option("Colgar archivos copiados", \.hangFiles)
        menu.addItem(.separator())
        let login = menu.addAction("Arrancar al iniciar sesión") { Self.setLogin(!LoginItem.enabled) }
        // Se mira cada vez: también se cambia desde Ajustes del Sistema.
        refreshers.append { login.state = LoginItem.enabled ? .on : .off }
        menu.addItem(.separator())
        menu.addAction("Descolgar todo lo que no esté fijado") { [weak self] in self?.onClear() }
        menu.addAction("Abrir la carpeta de archivos guardados") { [weak self] in self?.onFolder() }
        menu.addAction("Salir de Cuerda") { NSApp.terminate(nil) }

        item.menu = menu
        let image = NSImage(size: NSSize(width: 18, height: 18), flipped: true) { _ in
            guard let context = NSGraphicsContext.current?.cgContext else { return false }
            context.scaleBy(x: 18 / 32, y: 18 / 32)
            let black = rgb(0, 0, 0)
            GarmentArt.shirt(context, cloth: black, rope: black, pin: black)
            return true
        }
        image.isTemplate = true
        item.button?.image = image
        item.button?.setAccessibilityLabel("Cuerda")
        refresh()
    }

    static func setLogin(_ enabled: Bool) {
        do {
            try LoginItem.set(enabled)
        } catch {
            NSApp.activate(ignoringOtherApps: true)
            let alert = NSAlert()
            alert.messageText = "macOS no ha dejado cambiar el arranque"
            alert.informativeText = "Puedes hacerlo en Ajustes del Sistema › General › Ítems de inicio."
            alert.runModal()
        }
    }

    /// Enseña el atajo global junto al texto.
    private func hint(_ item: NSMenuItem, _ key: String) {
        item.keyEquivalent = key
        item.keyEquivalentModifierMask = [.control, .option]
    }

    private func option(_ title: String, _ key: WritableKeyPath<Settings, Bool>) {
        let item = menu.addAction(title) { [weak self] in
            self?.change(key)
            self?.refresh()
        }
        refreshers.append { [weak self] in item.state = self?.settings()[keyPath: key] == true ? .on : .off }
    }

    private func refresh() {
        refreshers.forEach { $0() }
        let now = settings()
        item.button?.appearsDisabled = !(now.hangPictures || now.hangNotes || now.hangLinks || now.hangFiles)
    }

    func menuWillOpen(_ menu: NSMenu) { refresh() }
}
