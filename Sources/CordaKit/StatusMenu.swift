import AppKit

/// El icono de la barra de menús y sus opciones.
@MainActor
final class StatusMenu: NSObject, NSMenuDelegate {
    private let item = StatusMenu.newItem()
    private let menu = NSMenu()
    private var refreshers: [() -> Void] = []

    var onToggle: () -> Void = {}
    var onSearch: () -> Void = {}
    var onClear: () -> Void = {}
    var onFolder: () -> Void = {}
    var onUpdate: () -> Void = {}
    var onLanguage: (Language?) -> Void = { _ in }
    /// Grabar un gesto, o cambiar uno.
    var onGesture: (CustomGesture?) -> Void = { _ in }

    private let settings: () -> Settings
    private let change: ((inout Settings) -> Void) -> Void

    init(settings: @escaping () -> Settings, change: @escaping ((inout Settings) -> Void) -> Void) {
        self.settings = settings
        self.change = change
        super.init()
        menu.delegate = self
        build()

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
        item.button?.setAccessibilityLabel("Corda")
        refresh()
    }

    /// macOS pone los iconos nuevos a la izquierda del todo, y en un Mac con muesca los que no caben
    /// quedan escondidos detrás. La primera vez se pide sitio a la derecha; después manda donde lo
    /// deje cada uno al arrastrarlo con ⌘, que macOS apunta en esta misma clave.
    private static func newItem() -> NSStatusItem {
        let name = "Corda", place = "NSStatusItem Preferred Position " + name
        if UserDefaults.standard.object(forKey: place) == nil { UserDefaults.standard.set(0, forKey: place) }
        let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        item.autosaveName = name
        return item
    }

    /// Se rehace al cambiar de idioma.
    private func build() {
        menu.removeAllItems()
        refreshers = []
        hint(menu.addAction(t("Mostrar u ocultar la cuerda", "Mostra o amaga la corda", "Show or Hide the Line")) { [weak self] in self?.onToggle() }, "t")
        hint(menu.addAction(t("Buscar", "Cerca", "Search")) { [weak self] in self?.onSearch() }, "f")
        menu.addItem(.separator())
        option(t("Colgar imágenes y capturas", "Penja imatges i captures", "Hang Images and Screenshots"), \.hangPictures)
        let shots = menu.addAction(t("Guardar las capturas solo en la cuerda", "Desa les captures només a la corda", "Keep Screenshots Only on the Line")) { [weak self] in
            self?.change {
                $0.screenshotsOnlyHere.toggle()
                if $0.screenshotsOnlyHere { $0.hangPictures = true }   // si no se cuelgan, no haría nada
            }
            self?.refresh()
        }
        refreshers.append { [weak self] in shots.state = self?.settings().screenshotsOnlyHere == true && self?.settings().hangPictures == true ? .on : .off }
        option(t("Colgar textos", "Penja textos", "Hang Text"), \.hangNotes)
        option(t("Colgar enlaces", "Penja enllaços", "Hang Links"), \.hangLinks)
        option(t("Colgar archivos copiados", "Penja fitxers copiats", "Hang Copied Files"), \.hangFiles)
        menu.addItem(.separator())
        menu.addItem(edges())
        menu.addItem(gestures())
        menu.addItem(.separator())
        let login = menu.addAction(t("Arrancar al iniciar sesión", "Obre en iniciar la sessió", "Open at Login")) { Self.setLogin(!LoginItem.enabled) }
        // Se mira cada vez: también se cambia desde Ajustes del Sistema.
        refreshers.append { login.state = LoginItem.enabled ? .on : .off }
        option(t("Avisar de versiones nuevas", "Avisa de versions noves", "Notify Me of New Versions"), \.checkUpdates)
        menu.addItem(languages())
        menu.addItem(.separator())
        menu.addAction(t("Descolgar todo lo que no esté fijado", "Despenja tot el que no estigui fixat", "Take Down Everything Not Pinned")) { [weak self] in self?.onClear() }
        menu.addAction(t("Abrir la carpeta de archivos guardados", "Obre la carpeta de fitxers desats", "Open the Saved Files Folder")) { [weak self] in self?.onFolder() }
        menu.addItem(.separator())
        menu.addAction(t("Buscar actualizaciones…", "Cerca actualitzacions…", "Check for Updates…")) { [weak self] in self?.onUpdate() }
        menu.addAction(t("Salir de Corda", "Surt de Corda", "Quit Corda")) { NSApp.terminate(nil) }
    }

    private func edges() -> NSMenuItem {
        EdgeMenu(settings: { [settings] in settings().edges }, change: { [weak self] edit in
            self?.change { edit(&$0.edges) }
            self?.refresh()
        }, onRefresh: { [weak self] in self?.refreshers.append($0) }).item()
    }

    private func gestures() -> NSMenuItem {
        GestureMenu(gestures: settings().gestures.all, change: { [weak self] edit in
            self?.change { edit(&$0.gestures) }
            self?.rebuild()
        }, edit: { [weak self] in self?.onGesture($0) }).item()
    }

    /// Cuando cambian los gestos grabados.
    func rebuild() {
        build()
        refresh()
    }

    private func languages() -> NSMenuItem {
        let choices = NSMenu()
        let automatic: [(String, Language?)] = [(t("Automático, el del Mac", "Automàtic, el del Mac", "Automatic (Same as the Mac)"), nil)]
        for (title, language) in automatic + Language.allCases.map({ ($0.name, $0) }) {
            let item = choices.addAction(title) { [weak self] in
                self?.onLanguage(language)
                self?.rebuild()
            }
            refreshers.append { [weak self] in item.state = self?.settings().language == language ? .on : .off }
        }
        let holder = NSMenuItem(title: t("Idioma", "Idioma", "Language"), action: nil, keyEquivalent: "")
        holder.submenu = choices
        return holder
    }

    static func setLogin(_ enabled: Bool) {
        do {
            try LoginItem.set(enabled)
        } catch {
            NSApp.activate(ignoringOtherApps: true)
            let alert = NSAlert()
            alert.messageText = t("macOS no ha dejado cambiar el arranque", "macOS no ha deixat canviar l’inici automàtic", "macOS wouldn’t change the login setting")
            alert.informativeText = t("Puedes hacerlo en Ajustes del Sistema › General › Ítems de inicio.", "Ho pots fer a Configuració del Sistema › General › Ítems d’inici.", "You can do it in System Settings › General › Login Items.")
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
            self?.change { $0[keyPath: key].toggle() }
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
