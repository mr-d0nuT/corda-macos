import AppKit

/// Busca versiones nuevas cada día, avisa y las instala si se acepta.
@MainActor
final class Updates {
    private let updater: Updater
    private let settings: () -> Settings
    private let checked: (Date) -> Void
    /// Guarda lo que está colgado, para que siga ahí al volver a abrirse.
    private let beforeRestart: () -> Void
    private var window: UpdateWindow?
    private var busy = false

    init(updater: Updater = Updater(), settings: @escaping () -> Settings, checked: @escaping (Date) -> Void, beforeRestart: @escaping () -> Void) {
        self.updater = updater
        self.settings = settings
        self.checked = checked
        self.beforeRestart = beforeRestart
    }

    func start() {
        let timer = Timer(timeInterval: 3600, repeats: true) { [weak self] _ in MainActor.assumeIsolated { self?.checkIfDue() } }
        timer.tolerance = 600
        RunLoop.main.add(timer, forMode: .common)
        DispatchQueue.main.asyncAfter(deadline: .now() + 20) { [weak self] in self?.checkIfDue() }
    }

    nonisolated static func isDue(_ settings: Settings, now: Date = Date()) -> Bool {
        settings.checkUpdates && abs(now.timeIntervalSince(settings.lastUpdateCheck ?? .distantPast)) >= 24 * 3600
    }

    private func checkIfDue() {
        if Self.isDue(settings()) { check(onPurpose: false) }
    }

    /// - Parameter onPurpose: pedido en el menú; entonces también se dice si no hay nada nuevo.
    func check(onPurpose: Bool) {
        guard !busy else { return }
        if let window { return window.show(active: onPurpose) }
        busy = true
        Task {
            defer { busy = false }
            do {
                let update = try await updater.latest()
                checked(Date())
                if let update {
                    offer(update, active: onPurpose)
                } else if onPurpose {
                    say(t("Corda está al día", "Corda està al dia", "Corda is up to date"), t("Tienes la versión \(updater.current).", "Tens la versió \(updater.current).", "You have version \(updater.current)."))
                }
            } catch {
                if onPurpose { say(t("No se ha podido buscar", "No s’ha pogut cercar", "Couldn’t check for updates"), t("Comprueba la conexión a internet y vuelve a intentarlo.", "Comprova la connexió a internet i torna-ho a provar.", "Check your internet connection and try again.")) }
            }
        }
    }

    private func offer(_ update: Update, active: Bool) {
        let window = UpdateWindow(update, current: updater.current)
        self.window = window
        window.onClose = { [weak self] in self?.window = nil }
        window.onAccept = { [weak self] in self?.install(update) }
        window.show(active: active)
    }

    private func install(_ update: Update) {
        let updater = self.updater
        window?.showProgress()
        Task {
            do {
                // Descargar, descomprimir y comprobar, sin parar la cuerda.
                try await Task.detached { try await updater.install(update) }.value
                beforeRestart()
                try updater.reopenAfterQuitting()
                NSApp.terminate(nil)
            } catch UpdateError.notAuthentic {
                window?.showFailure(t("La descarga no lleva la firma de Corda, así que no se ha instalado.", "La baixada no porta la signatura de Corda, i per això no s’ha instal·lat.", "The download isn’t signed by Corda, so it wasn’t installed."))
            } catch UpdateError.unreachable {
                window?.showFailure(t("No se ha podido descargar. Comprueba la conexión.", "No s’ha pogut baixar. Comprova la connexió.", "Couldn’t download it. Check your connection."))
            } catch {
                window?.showFailure(t("macOS no ha dejado sustituir la app. Descarga el instalador y ábrelo.", "macOS no ha deixat substituir l’app. Baixa l’instal·lador i obre’l.", "macOS wouldn’t replace the app. Download the installer and open it."))
            }
        }
    }

    private func say(_ title: String, _ text: String) {
        NSApp.activate(ignoringOtherApps: true)
        let alert = NSAlert()
        alert.messageText = title
        alert.informativeText = text
        alert.runModal()
    }
}

/// El aviso de una versión nueva. No es modal ni quita el teclado a la aplicación en uso:
/// aparece solo, y una tecla pulsada sin mirar no debe contestarlo.
@MainActor
final class UpdateWindow: NSObject, NSWindowDelegate {
    private let panel: NSPanel
    private let status = NSTextField(labelWithString: "")
    private let spinner = NSProgressIndicator()
    private let later = NSButton(title: t("Más tarde", "Més tard", "Later"), target: nil, action: nil)
    private let accept = NSButton(title: t("Actualizar", "Actualitza", "Update"), target: nil, action: nil)
    private var failed = false

    var onAccept: () -> Void = {}
    var onClose: () -> Void = {}

    init(_ update: Update, current: String) {
        panel = NSPanel(contentRect: NSRect(x: 0, y: 0, width: 440, height: 300), styleMask: [.titled, .closable, .nonactivatingPanel], backing: .buffered, defer: false)
        super.init()
        panel.title = t("Actualización de Corda", "Actualització de Corda", "Corda Update")
        panel.level = .floating
        panel.hidesOnDeactivate = false
        panel.isReleasedWhenClosed = false
        panel.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary]
        panel.delegate = self

        let title = NSTextField(labelWithString: t("Ya está disponible Corda \(update.version)", "Ja està disponible Corda \(update.version)", "Corda \(update.version) is available"))
        title.font = .systemFont(ofSize: 16, weight: .semibold)
        let detail = NSTextField(wrappingLabelWithString: t("Tienes la \(current). Corda se cerrará un momento y volverá con todo lo que tienes colgado.", "Tens la \(current). Corda es tancarà un moment i tornarà amb tot el que hi tens penjat.", "You have \(current). Corda will close for a moment and come back with everything you have hanging."))
        detail.textColor = .secondaryLabelColor

        let notes = NSTextView(frame: NSRect(x: 0, y: 0, width: 400, height: 120))
        notes.string = update.notes.isEmpty ? t("Sin novedades anotadas.", "No hi ha novetats anotades.", "No release notes.") : update.notes.replacingOccurrences(of: "**", with: "").replacingOccurrences(of: "\n- ", with: "\n•  ").replacingOccurrences(of: "^- ", with: "•  ", options: .regularExpression)
        notes.font = .systemFont(ofSize: 13)
        notes.isEditable = false
        notes.textContainerInset = NSSize(width: 6, height: 8)
        notes.autoresizingMask = [.width]
        let scroll = NSScrollView()
        scroll.documentView = notes
        scroll.hasVerticalScroller = true
        scroll.borderType = .lineBorder

        spinner.style = .spinning
        spinner.controlSize = .small
        spinner.isDisplayedWhenStopped = false
        status.textColor = .secondaryLabelColor
        status.lineBreakMode = .byWordWrapping
        status.maximumNumberOfLines = 3
        status.setContentCompressionResistancePriority(.defaultLow, for: .horizontal)
        later.target = self
        later.action = #selector(close)
        accept.target = self
        accept.action = #selector(go)
        accept.bezelColor = .controlAccentColor

        let content = NSView()
        for view in [title, detail, scroll, spinner, status, later, accept] as [NSView] {
            view.translatesAutoresizingMaskIntoConstraints = false
            content.addSubview(view)
        }
        NSLayoutConstraint.activate([
            title.topAnchor.constraint(equalTo: content.topAnchor, constant: 18),
            title.leadingAnchor.constraint(equalTo: content.leadingAnchor, constant: 20),
            title.trailingAnchor.constraint(lessThanOrEqualTo: content.trailingAnchor, constant: -20),
            detail.topAnchor.constraint(equalTo: title.bottomAnchor, constant: 6),
            detail.leadingAnchor.constraint(equalTo: title.leadingAnchor),
            detail.trailingAnchor.constraint(equalTo: content.trailingAnchor, constant: -20),
            scroll.topAnchor.constraint(equalTo: detail.bottomAnchor, constant: 12),
            scroll.leadingAnchor.constraint(equalTo: title.leadingAnchor),
            scroll.trailingAnchor.constraint(equalTo: detail.trailingAnchor),
            scroll.heightAnchor.constraint(equalToConstant: 130),
            accept.topAnchor.constraint(equalTo: scroll.bottomAnchor, constant: 16),
            accept.trailingAnchor.constraint(equalTo: detail.trailingAnchor),
            accept.bottomAnchor.constraint(equalTo: content.bottomAnchor, constant: -16),
            later.centerYAnchor.constraint(equalTo: accept.centerYAnchor),
            later.trailingAnchor.constraint(equalTo: accept.leadingAnchor, constant: -8),
            spinner.leadingAnchor.constraint(equalTo: title.leadingAnchor),
            spinner.centerYAnchor.constraint(equalTo: accept.centerYAnchor),
            status.leadingAnchor.constraint(equalTo: title.leadingAnchor),
            status.centerYAnchor.constraint(equalTo: accept.centerYAnchor),
            status.trailingAnchor.constraint(lessThanOrEqualTo: later.leadingAnchor, constant: -12),
            content.widthAnchor.constraint(equalToConstant: 460)
        ])
        panel.contentView = content
        panel.setContentSize(content.fittingSize)
        // Ya se sabe lo que mide el hueco: el texto se ajusta a él.
        content.layoutSubtreeIfNeeded()
        notes.textContainer?.widthTracksTextView = true
        notes.setFrameSize(NSSize(width: scroll.contentSize.width, height: notes.frame.height))
        panel.center()
    }

    func show(active: Bool) {
        if active {
            NSApp.activate(ignoringOtherApps: true)
            panel.makeKeyAndOrderFront(nil)
        } else {
            panel.orderFrontRegardless()
        }
    }

    func showProgress() {
        accept.isEnabled = false
        later.isEnabled = false
        panel.styleMask.remove(.closable)
        status.stringValue = ""
        spinner.startAnimation(nil)
    }

    func showFailure(_ text: String) {
        failed = true
        spinner.stopAnimation(nil)
        status.stringValue = text
        accept.title = t("Ver en GitHub", "Mostra a GitHub", "View on GitHub")
        accept.isEnabled = true
        later.title = t("Cerrar", "Tanca", "Close")
        later.isEnabled = true
        panel.styleMask.insert(.closable)
    }

    @objc private func go() {
        guard failed else { return onAccept() }
        NSWorkspace.shared.open(Updater.releases)
        close()
    }

    @objc private func close() { panel.close() }

    func windowWillClose(_ notification: Notification) { onClose() }
}
