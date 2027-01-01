import AppKit

/// El submenú «Gestos propios».
@MainActor
struct GestureMenu {
    let gestures: [CustomGesture]
    let change: ((inout CustomGestures) -> Void) -> Void
    /// nil para grabar uno nuevo.
    let edit: (CustomGesture?) -> Void

    func item() -> NSMenuItem {
        let item = NSMenuItem(title: t("Gestos propios", "Gestos propis", "My Gestures"), action: nil, keyEquivalent: "")
        guard Trackpad.isPresent || !gestures.isEmpty else {
            item.title = t("Gestos propios: no hay trackpad", "Gestos propis: no hi ha trackpad", "My Gestures: No Trackpad")
            item.isEnabled = false
            return item
        }
        let menu = NSMenu()
        menu.addAction(t("Grabar un gesto…", "Grava un gest…", "Record a Gesture…")) { edit(nil) }
        if !gestures.isEmpty { menu.addItem(.separator()) }
        for gesture in gestures {
            let holder = NSMenuItem(title: "\(GestureStep.title(gesture.steps))  —  \(gesture.summary)", action: nil, keyEquivalent: "")
            holder.state = gesture.enabled ? .on : .off
            let choices = NSMenu()
            choices.addAction(t("Activado", "Activat", "On")) {
                change { gestures in
                    for index in gestures.all.indices where gestures.all[index].id == gesture.id { gestures.all[index].enabled.toggle() }
                }
            }.state = holder.state
            choices.addAction(t("Cambiar…", "Canvia…", "Change…")) { edit(gesture) }
            choices.addItem(.separator())
            choices.addAction(t("Borrar", "Esborra", "Delete")) { change { $0.all.removeAll { $0.id == gesture.id } } }
            holder.submenu = choices
            menu.addItem(holder)
        }
        item.submenu = menu
        return item
    }
}
