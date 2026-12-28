import AppKit

/// Editor de una nota.
@MainActor
final class NoteEditor: NSObject, NSWindowDelegate {
    private static var open: [NoteEditor] = []

    private let window: NSWindow
    private let text = NSTextView()
    private let save: (String) -> Void

    static func edit(_ garment: Garment, save: @escaping (String) -> Void) {
        open.append(NoteEditor(garment.text, save))
    }

    private init(_ initial: String, _ save: @escaping (String) -> Void) {
        self.save = save
        window = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 460, height: 320),
                          styleMask: [.titled, .closable, .resizable], backing: .buffered, defer: false)
        super.init()
        window.title = t("Editar nota", "Edita la nota", "Edit Note")
        window.isReleasedWhenClosed = false
        window.delegate = self
        window.minSize = NSSize(width: 300, height: 200)

        text.string = initial
        text.font = .systemFont(ofSize: 14)
        text.isRichText = false
        text.allowsUndo = true
        text.textContainerInset = NSSize(width: 10, height: 12)
        text.autoresizingMask = [.width]
        text.isVerticallyResizable = true
        let scroll = NSScrollView()
        scroll.hasVerticalScroller = true
        scroll.documentView = text

        let cancel = NSButton(title: t("Cancelar", "Cancel·la", "Cancel"), target: self, action: #selector(cancelEdit))
        cancel.keyEquivalent = "\u{1b}"
        let accept = NSButton(title: t("Guardar", "Desa", "Save"), target: self, action: #selector(acceptEdit))
        accept.keyEquivalent = "\r"
        accept.keyEquivalentModifierMask = .command

        let content = NSView()
        for view in [scroll, cancel, accept] as [NSView] {
            view.translatesAutoresizingMaskIntoConstraints = false
            content.addSubview(view)
        }
        NSLayoutConstraint.activate([
            scroll.topAnchor.constraint(equalTo: content.topAnchor),
            scroll.leadingAnchor.constraint(equalTo: content.leadingAnchor),
            scroll.trailingAnchor.constraint(equalTo: content.trailingAnchor),
            accept.topAnchor.constraint(equalTo: scroll.bottomAnchor, constant: 12),
            accept.trailingAnchor.constraint(equalTo: content.trailingAnchor, constant: -16),
            accept.bottomAnchor.constraint(equalTo: content.bottomAnchor, constant: -14),
            cancel.centerYAnchor.constraint(equalTo: accept.centerYAnchor),
            cancel.trailingAnchor.constraint(equalTo: accept.leadingAnchor, constant: -8)
        ])
        window.contentView = content
        window.setContentSize(NSSize(width: 460, height: 320))
        window.center()
        NSApp.activate(ignoringOtherApps: true)
        window.makeKeyAndOrderFront(nil)
        window.makeFirstResponder(text)
    }

    @objc private func cancelEdit() { window.close() }

    @objc private func acceptEdit() {
        let result = text.string.trimmingCharacters(in: .whitespacesAndNewlines)
        if !result.isEmpty { save(result) }
        window.close()
    }

    func windowWillClose(_ notification: Notification) {
        Self.open.removeAll { $0 === self }
    }
}

/// Una prenda que se queda a la vista, encima de las demás ventanas.
@MainActor
final class FloatingWindow: NSObject, NSWindowDelegate {
    private static var open: [FloatingWindow] = []
    private let panel: NSPanel

    static func show(_ garment: Garment) { open.append(FloatingWindow(garment)) }

    private init(_ garment: Garment) {
        let content: NSView
        var size = NSSize(width: 320, height: 200)
        if let picture = garment.picture {
            let view = NSImageView(image: NSImage(cgImage: picture, size: .zero))
            view.imageScaling = .scaleProportionallyUpOrDown
            view.setContentCompressionResistancePriority(.defaultLow, for: .horizontal)
            view.setContentCompressionResistancePriority(.defaultLow, for: .vertical)
            let scale = min(1, 520 / CGFloat(picture.width), 420 / CGFloat(picture.height))
            size = NSSize(width: max(160, CGFloat(picture.width) * scale), height: max(100, CGFloat(picture.height) * scale))
            content = view
        } else {
            let text = NSTextView(frame: NSRect(origin: .zero, size: size))
            text.string = garment.text
            text.font = .systemFont(ofSize: 14)
            text.isEditable = false
            text.textContainerInset = NSSize(width: 10, height: 12)
            text.autoresizingMask = [.width]
            let scroll = NSScrollView()
            scroll.documentView = text
            scroll.hasVerticalScroller = true
            content = scroll
        }
        panel = NSPanel(contentRect: NSRect(origin: .zero, size: size),
                        styleMask: [.titled, .closable, .resizable, .utilityWindow, .nonactivatingPanel], backing: .buffered, defer: false)
        super.init()
        panel.title = garment.title
        panel.level = .floating
        panel.hidesOnDeactivate = false
        panel.isReleasedWhenClosed = false
        panel.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary]
        panel.contentView = content
        panel.setContentSize(size)
        panel.delegate = self
        panel.center()
        panel.orderFrontRegardless()
    }

    func windowWillClose(_ notification: Notification) {
        Self.open.removeAll { $0 === self }
    }
}
