import Foundation

/// Lo que puede hacer un gesto grabado. Solo vaciar la papelera pide un permiso a macOS. Se guardan por su nombre.
enum GestureAction: String, Codable, CaseIterable {
    // Ventanas y aplicaciones
    case showDesktop, allApps, hideApp, hideOthers, quitApp
    // Abrir
    case openApp, openItem, openWeb, runShortcut
    // El Mac
    case screenshotTools, darkMode, nightShift, keepAwake, sleepMac, wifi, ejectDisks, emptyTrash, timeAndBattery, timer
    // Sonido
    case muteMic, nextOutput, speakClipboard
    // Portapapeles y cuerda
    case plainText, pickColor, copyNewest, floatNewest, newNote

    /// Lo que hay que elegir o escribir al configurarla.
    enum Need { case nothing, app, item, web, shortcut, minutes }

    var need: Need {
        switch self {
        case .openApp: return .app
        case .openItem: return .item
        case .openWeb: return .web
        case .runShortcut: return .shortcut
        case .timer: return .minutes
        default: return .nothing
        }
    }

    static var groups: [(title: String, actions: [GestureAction])] {
        [(t("Ventanas y aplicaciones", "Finestres i aplicacions", "Windows and Apps"), [.showDesktop, .allApps, .hideApp, .hideOthers, .quitApp]),
         (t("Abrir", "Obrir", "Open"), [.openApp, .openItem, .openWeb, .runShortcut]),
         (t("El Mac", "El Mac", "The Mac"), [.screenshotTools, .darkMode, .nightShift, .keepAwake, .sleepMac, .wifi, .ejectDisks, .emptyTrash, .timeAndBattery, .timer]),
         (t("Sonido", "So", "Sound"), [.muteMic, .nextOutput, .speakClipboard]),
         (t("Portapapeles y cuerda", "Porta-retalls i corda", "Clipboard and Line"), [.plainText, .pickColor, .copyNewest, .floatNewest, .newNote])]
    }

    var title: String {
        switch self {
        case .showDesktop: return t("Apartar las ventanas y ver el escritorio", "Aparta les finestres i mostra l’escriptori", "Clear the Windows and Show the Desktop")
        case .allApps: return t("Ver todas las aplicaciones", "Mostra totes les aplicacions", "Show All Apps")
        case .hideApp: return t("Ocultar la aplicación", "Amaga l’aplicació", "Hide the App")
        case .hideOthers: return t("Ocultar las demás aplicaciones", "Amaga les altres aplicacions", "Hide the Other Apps")
        case .quitApp: return t("Salir de la aplicación", "Surt de l’aplicació", "Quit the App")
        case .openApp: return t("Abrir una aplicación…", "Obre una aplicació…", "Open an App…")
        case .openItem: return t("Abrir un archivo o una carpeta…", "Obre un fitxer o una carpeta…", "Open a File or Folder…")
        case .openWeb: return t("Abrir una página web…", "Obre una pàgina web…", "Open a Web Page…")
        case .runShortcut: return t("Ejecutar un atajo de la app Atajos…", "Executa una drecera de l’app Dreceres…", "Run a Shortcut from the Shortcuts App…")
        case .screenshotTools: return t("Herramientas de captura", "Eines de captura", "Screenshot Tools")
        case .darkMode: return t("Cambiar entre claro y oscuro", "Canvia entre clar i fosc", "Switch Between Light and Dark")
        case .nightShift: return t("Activar o quitar Night Shift", "Activa o treu Night Shift", "Turn Night Shift On or Off")
        case .keepAwake: return t("Mantener el Mac despierto", "Mantén el Mac despert", "Keep the Mac Awake")
        case .sleepMac: return t("Poner el Mac en reposo", "Posa el Mac en repòs", "Put the Mac to Sleep")
        case .wifi: return t("Activar o quitar el wifi", "Activa o treu el wifi", "Turn Wi-Fi On or Off")
        case .ejectDisks: return t("Expulsar los discos externos", "Expulsa els discos externs", "Eject External Disks")
        case .emptyTrash: return t("Vaciar la papelera", "Buida la paperera", "Empty the Trash")
        case .timeAndBattery: return t("Ver la hora y la batería", "Mostra l’hora i la bateria", "Show the Time and Battery")
        case .timer: return t("Poner un temporizador…", "Posa un temporitzador…", "Start a Timer…")
        case .muteMic: return t("Silenciar el micrófono", "Silencia el micròfon", "Mute the Microphone")
        case .nextOutput: return t("Cambiar de altavoz o auriculares", "Canvia d’altaveu o auriculars", "Switch Speakers or Headphones")
        case .speakClipboard: return t("Leer en voz alta lo copiado", "Llegeix en veu alta el que has copiat", "Read the Clipboard Aloud")
        case .plainText: return t("Quitar el formato a lo copiado", "Treu el format al que has copiat", "Remove Formatting from the Clipboard")
        case .pickColor: return t("Copiar un color de la pantalla", "Copia un color de la pantalla", "Copy a Color from the Screen")
        case .copyNewest: return t("Copiar lo último colgado", "Copia l’últim que has penjat", "Copy the Newest Item")
        case .floatNewest: return t("Dejar flotando lo último colgado", "Deixa flotant l’últim que has penjat", "Float the Newest Item")
        case .newNote: return t("Escribir una nota y colgarla", "Escriu una nota i penja-la", "Write a Note and Hang It")
        }
    }
}

extension CustomGesture {
    /// Lo que hace, con lo elegido: «Abrir Safari», «Temporizador de 5 minutos».
    var summary: String {
        guard let detail, !detail.isEmpty else { return action.title }
        switch action.need {
        case .nothing: return action.title
        case .app: return t("Abrir ", "Obre ", "Open ") + Self.name(detail)
        case .item: return t("Abrir ", "Obre ", "Open ") + "«\((detail as NSString).lastPathComponent)»"
        case .web: return t("Abrir ", "Obre ", "Open ") + detail
        case .shortcut: return t("Atajo «\(detail)»", "Drecera «\(detail)»", "Shortcut “\(detail)”")
        case .minutes: return t("Temporizador de \(detail) min", "Temporitzador de \(detail) min", "\(detail)-Minute Timer")
        }
    }

    /// El nombre de un archivo o de una aplicación, como lo enseña el Finder.
    static func name(_ path: String) -> String {
        let name = FileManager.default.displayName(atPath: path)
        return name.hasSuffix(".app") ? String(name.dropLast(4)) : name
    }

    /// Lo escrito, listo para usar. Solo páginas: nada de otras clases de dirección.
    static func webAddress(_ text: String) -> URL? {
        let text = text.trimmingCharacters(in: .whitespacesAndNewlines)
        guard let url = URL(string: text.contains("://") ? text : "https://" + text), let scheme = url.scheme?.lowercased(),
              ["http", "https"].contains(scheme), let host = url.host, host == "localhost" || host.contains(".") else { return nil }
        return url
    }
}
