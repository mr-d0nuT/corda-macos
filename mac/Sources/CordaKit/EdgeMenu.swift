import AppKit

/// El submenú «Bordes del trackpad».
@MainActor
struct EdgeMenu {
    let settings: () -> EdgeSettings
    let change: ((inout EdgeSettings) -> Void) -> Void
    /// Para poner al día las marcas al abrir el menú.
    let onRefresh: (@escaping () -> Void) -> Void

    func item() -> NSMenuItem {
        let menu = NSMenu()
        guard Trackpad.isPresent || settings().enabled else {
            return holder(t("Bordes del trackpad: no hay trackpad", "Vores del trackpad: no hi ha trackpad", "Trackpad Edges: No Trackpad"), nil)
        }
        toggle(menu, t("Activar", "Activa", "Turn On"), \.enabled)
        menu.addItem(.separator())
        choice(menu, t("Borde izquierdo", "Vora esquerra", "Left Edge"), \.left, EdgeControl.sides) { $0.title }
        choice(menu, t("Borde derecho", "Vora dreta", "Right Edge"), \.right, EdgeControl.sides) { $0.title }
        choice(menu, t("Borde de arriba", "Vora de dalt", "Top Edge"), \.top, EdgeControl.ends) { $0.title }
        choice(menu, t("Borde de abajo", "Vora de baix", "Bottom Edge"), \.bottom, EdgeControl.ends) { $0.title }
        let taps = NSMenu()
        for (title, key) in [(t("Esquina de arriba a la izquierda", "Cantonada de dalt a l’esquerra", "Top Left Corner"), \.topLeft),
                             (t("Esquina de arriba a la derecha", "Cantonada de dalt a la dreta", "Top Right Corner"), \.topRight),
                             (t("Esquina de abajo a la izquierda", "Cantonada de baix a l’esquerra", "Bottom Left Corner"), \.bottomLeft),
                             (t("Esquina de abajo a la derecha", "Cantonada de baix a la dreta", "Bottom Right Corner"), \.bottomRight),
                             (t("Borde de abajo", "Vora de baix", "Bottom Edge"), \.bottomTap)] as [(String, WritableKeyPath<EdgeSettings, EdgeAction>)] {
            choice(taps, title, key) { $0.title }
        }
        menu.addItem(holder(t("Doble toque", "Doble toc", "Double Tap"), taps))
        menu.addItem(.separator())
        choice(menu, t("Anchura del borde", "Amplada de la vora", "Edge Width"), \.width) {
            switch $0 {
            case .narrow: return t("Estrecha", "Estreta", "Narrow")
            case .normal: return t("Normal", "Normal", "Normal")
            case .wide: return t("Ancha", "Ampla", "Wide")
            }
        }
        choice(menu, t("Zona de los lados", "Zona dels costats", "Side Area"), \.area) {
            switch $0 {
            case .whole: return t("De esquina a esquina", "De cantonada a cantonada", "Corner to Corner")
            case .threeQuarters: return t("Tres cuartos, desde abajo", "Tres quarts, des de baix", "Three Quarters, from the Bottom")
            case .half: return t("La mitad de abajo", "La meitat de baix", "Bottom Half")
            }
        }
        choice(menu, t("Vibración", "Vibració", "Haptics"), \.haptics) {
            switch $0 {
            case .off: return t("Ninguna", "Cap", "None")
            case .light: return t("Suave", "Suau", "Light")
            case .medium: return t("Media", "Mitjana", "Medium")
            case .strong: return t("Fuerte", "Forta", "Strong")
            }
        }
        toggle(menu, t("Ajuste fino siempre (si no, con ⌥ ⇧)", "Ajust fi sempre (si no, amb ⌥ ⇧)", "Always Fine Control (Otherwise ⌥ ⇧)"), \.fine)
        toggle(menu, t("Solo con fn o ⌥ pulsada", "Només amb fn o ⌥ premuda", "Only While Holding fn or ⌥"), \.needsKey)
        toggle(menu, t("Dejar quieto el puntero", "Deixa quiet el punter", "Hold the Pointer Still"), \.holdsPointer)
        return holder(t("Bordes del trackpad", "Vores del trackpad", "Trackpad Edges"), menu)
    }

    private func holder(_ title: String, _ menu: NSMenu?) -> NSMenuItem {
        let item = NSMenuItem(title: title, action: nil, keyEquivalent: "")
        item.submenu = menu
        item.isEnabled = menu != nil
        return item
    }

    private func toggle(_ menu: NSMenu, _ title: String, _ key: WritableKeyPath<EdgeSettings, Bool>) {
        let item = menu.addAction(title) { change { $0[keyPath: key].toggle() } }
        onRefresh { item.state = settings()[keyPath: key] ? .on : .off }
    }

    private func choice<T: CaseIterable & Equatable>(_ menu: NSMenu, _ title: String, _ key: WritableKeyPath<EdgeSettings, T>, _ values: [T]? = nil, name: (T) -> String) {
        let choices = NSMenu()
        for value in values ?? Array(T.allCases) {
            let item = choices.addAction(name(value)) {
                change {
                    $0[keyPath: key] = value
                    $0.enabled = true   // quien elige qué hace un borde quiere usarlo: apagado parecería que no funciona
                }
            }
            onRefresh { item.state = settings()[keyPath: key] == value ? .on : .off }
        }
        menu.addItem(holder(title, choices))
    }
}

extension EdgeControl {
    var title: String {
        switch self {
        case .none: return t("Nada", "Res", "Nothing")
        case .volume: return t("Volumen", "Volum", "Volume")
        case .brightness: return t("Luz de la pantalla", "Llum de la pantalla", "Screen Brightness")
        case .keyboard: return t("Luz del teclado", "Llum del teclat", "Keyboard Light")
        case .tracks: return t("Cambiar de canción", "Canvia de cançó", "Skip Track")
        case .line: return t("Bajar y subir la cuerda", "Baixa i puja la corda", "Pull the Line Down and Up")
        }
    }
}

extension EdgeAction {
    var title: String {
        switch self {
        case .none: return t("Nada", "Res", "Nothing")
        case .mute: return t("Silenciar", "Silencia", "Mute")
        case .playPause: return t("Reproducir o pausar", "Reprodueix o pausa", "Play or Pause")
        case .nextTrack: return t("Canción siguiente", "Cançó següent", "Next Track")
        case .previousTrack: return t("Canción anterior", "Cançó anterior", "Previous Track")
        case .showLine: return t("Mostrar u ocultar la cuerda", "Mostra o amaga la corda", "Show or Hide the Line")
        case .searchLine: return t("Buscar en la cuerda", "Cerca a la corda", "Search the Line")
        case .missionControl: return "Mission Control"
        case .screenSaver: return t("Salvapantallas", "Estalvi de pantalla", "Screen Saver")
        case .sleepScreen: return t("Apagar la pantalla", "Apaga la pantalla", "Turn Off the Display")
        case .lockScreen: return t("Bloquear el Mac", "Bloca el Mac", "Lock the Mac")
        }
    }
}
