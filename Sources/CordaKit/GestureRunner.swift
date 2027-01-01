import AppKit
import CoreAudio
import CoreWLAN
import IOKit.ps
import IOKit.pwr_mgt

/// Hace lo que pide un gesto grabado, y lo cuenta cuando no se vería.
@MainActor
final class GestureRunner {
    var onNotice: (LevelNotice, TimeInterval) -> Void = { _, _ in }
    /// Lo que depende de la cuerda: las tres últimas de la lista.
    var onLine: (GestureAction) -> Void = { _ in }

    var trash = Trash.finder
    var confirm: (_ count: Int) -> Bool = GestureRunner.confirmEmptying

    private(set) var emptying = false
    private var awake: IOPMAssertionID?
    private var countdown: Timer?
    private let voice = NSSpeechSynthesizer()
    private var sampler: NSColorSampler?

    private func say(_ symbol: String, _ text: String, for seconds: TimeInterval = 1.1) { onNotice(LevelNotice(symbol: symbol, text: text), seconds) }
    private func cannot(_ text: String) { say("exclamationmark.triangle.fill", text, for: 2) }

    func run(_ gesture: CustomGesture) {
        let detail = gesture.detail ?? ""
        switch gesture.action {
        case .showDesktop: Self.dock("com.apple.showdesktop.awake")
        case .allApps: showAllApps()
        case .hideApp: NSWorkspace.shared.frontmostApplication?.hide()
        case .hideOthers: hideOthers()
        case .quitApp: quitFront()
        case .openApp, .openItem: openFile(detail)
        case .openWeb: if let url = CustomGesture.webAddress(detail) { NSWorkspace.shared.open(url) }
        case .runShortcut: runShortcut(detail)
        case .screenshotTools: openApp("com.apple.screenshot.launcher")
        case .darkMode: switchDark()
        case .nightShift: switchNight()
        case .keepAwake: switchAwake()
        case .sleepMac: Self.launch("/usr/bin/pmset", ["sleepnow"])
        case .wifi: switchWifi()
        case .ejectDisks: ejectDisks()
        case .emptyTrash: emptyTrash()
        case .timeAndBattery: sayTime()
        case .timer: switchTimer(minutes: Double(detail) ?? 5)
        case .muteMic: switchMicrophone()
        case .nextOutput: switchOutput()
        case .speakClipboard: speak()
        case .pickColor: pickColor()
        case .plainText: plain()
        case .copyNewest, .floatNewest, .newNote: onLine(gesture.action)
        }
    }

    func stop() {
        if awake != nil { switchAwake() }
    }

    // MARK: Ventanas y aplicaciones

    private static let carbon = dlopen("/System/Library/Frameworks/ApplicationServices.framework/ApplicationServices", RTLD_NOW)
    private static let notifyDock = dlsym(carbon, "CoreDockSendNotification").map { unsafeBitCast($0, to: (@convention(c) (CFString, Int32) -> Int32).self) }

    /// Lo mismo que hacen las teclas y los gestos de macOS: repetirlo lo deshace.
    private static func dock(_ order: String) { _ = notifyDock?(order as CFString, 0) }

    private func showAllApps() {
        // Desde macOS 26 es una aplicación; antes, Launchpad.
        if NSWorkspace.shared.urlForApplication(withBundleIdentifier: "com.apple.apps.launcher") != nil { openApp("com.apple.apps.launcher") } else { Self.dock("com.apple.launchpad.toggle") }
    }

    private func openApp(_ id: String) {
        guard let app = NSWorkspace.shared.urlForApplication(withBundleIdentifier: id) else { return }
        NSWorkspace.shared.openApplication(at: app, configuration: NSWorkspace.OpenConfiguration())
    }

    private func hideOthers() {
        let front = NSWorkspace.shared.frontmostApplication
        for app in NSWorkspace.shared.runningApplications where app.activationPolicy == .regular && app != front && !app.isHidden { app.hide() }
    }

    /// Como ⌘Q: si hay algo sin guardar, la aplicación pregunta.
    private func quitFront() {
        guard let front = NSWorkspace.shared.frontmostApplication, front.activationPolicy == .regular, front.bundleIdentifier != "com.apple.finder" else { return }
        say("xmark.app.fill", t("Salir de ", "Sortir de ", "Quit ") + (front.localizedName ?? ""))
        front.terminate()
    }

    // MARK: Abrir

    private func openFile(_ path: String) {
        guard FileManager.default.fileExists(atPath: path) else {
            return cannot(t("Ya no está: ", "Ja no hi és: ", "No longer there: ") + FileManager.default.displayName(atPath: path))
        }
        NSWorkspace.shared.open(URL(fileURLWithPath: path))
    }

    private func runShortcut(_ name: String) {
        say("square.2.layers.3d.fill", name)
        Self.launch("/usr/bin/shortcuts", ["run", name]) { [weak self] worked in
            if !worked { self?.cannot(t("El atajo no ha terminado bien", "La drecera no ha acabat bé", "The shortcut didn’t finish")) }
        }
    }

    /// Los nombres de los atajos del usuario.
    nonisolated static func shortcuts() -> [String] {
        let command = Process(), output = Pipe()
        command.executableURL = URL(fileURLWithPath: "/usr/bin/shortcuts")
        command.arguments = ["list"]
        command.standardOutput = output
        command.standardError = FileHandle.nullDevice
        guard (try? command.run()) != nil else { return [] }
        let text = String(decoding: output.fileHandleForReading.readDataToEndOfFile(), as: UTF8.self)
        command.waitUntilExit()
        return text.split(separator: "\n").map(String.init).sorted { $0.localizedStandardCompare($1) == .orderedAscending }
    }

    private static func launch(_ path: String, _ arguments: [String], then done: (@MainActor (Bool) -> Void)? = nil) {
        let command = Process()
        command.executableURL = URL(fileURLWithPath: path)
        command.arguments = arguments
        command.standardOutput = FileHandle.nullDevice
        command.standardError = FileHandle.nullDevice
        if let done {
            command.terminationHandler = { ended in
                let worked = ended.terminationStatus == 0
                DispatchQueue.main.async { MainActor.assumeIsolated { done(worked) } }
            }
        }
        if (try? command.run()) == nil { done?(false) }
    }

    // MARK: El Mac

    private static let windows = SystemLibrary("SkyLight")
    private static let isDark = windows.function("SLSGetAppearanceThemeLegacy", as: (@convention(c) () -> Bool).self)
    private static let setDark = windows.function("SLSSetAppearanceThemeLegacy", as: (@convention(c) (Bool) -> Void).self)

    private func switchDark() {
        guard let isDark = Self.isDark, let setDark = Self.setDark else { return cannot(t("Este macOS no deja cambiarlo", "Aquest macOS no deixa canviar-ho", "This macOS won’t allow it")) }
        setDark(!isDark())
    }

    private static let lights = SystemLibrary("CoreBrightness")
    private lazy var night: NSObject? = {
        _ = Self.lights
        return (NSClassFromString("CBBlueLightClient") as? NSObject.Type)?.init()
    }()

    /// El estado es una estructura de macOS; lo que interesa, si está puesto, es su segundo byte.
    var nightShift: Bool? {
        let read = NSSelectorFromString("getBlueLightStatus:")
        guard let night, night.responds(to: read) else { return nil }
        let status = UnsafeMutableRawPointer.allocate(byteCount: 128, alignment: 16)
        defer { status.deallocate() }
        status.initializeMemory(as: UInt8.self, repeating: 0, count: 128)
        typealias Read = @convention(c) (NSObject, Selector, UnsafeMutableRawPointer) -> Bool
        guard unsafeBitCast(night.method(for: read), to: Read.self)(night, read, status) else { return nil }
        return status.load(fromByteOffset: 1, as: UInt8.self) != 0
    }

    private func switchNight() {
        let write = NSSelectorFromString("setEnabled:")
        guard let on = nightShift, let night, night.responds(to: write) else { return cannot(t("Este Mac no tiene Night Shift", "Aquest Mac no té Night Shift", "This Mac doesn’t have Night Shift")) }
        typealias Write = @convention(c) (NSObject, Selector, Bool) -> Bool
        _ = unsafeBitCast(night.method(for: write), to: Write.self)(night, write, !on)
        say(on ? "sun.max.fill" : "moon.fill", on ? t("Night Shift desactivado", "Night Shift desactivat", "Night Shift Off") : t("Night Shift activado", "Night Shift activat", "Night Shift On"))
    }

    private func switchAwake() {
        if let id = awake {
            IOPMAssertionRelease(id)
            awake = nil
            return say("moon.zzz.fill", t("El Mac ya puede dormirse", "El Mac ja es pot adormir", "The Mac can sleep again"))
        }
        var id: IOPMAssertionID = 0
        guard IOPMAssertionCreateWithName(kIOPMAssertionTypePreventUserIdleDisplaySleep as CFString, IOPMAssertionLevel(kIOPMAssertionLevelOn),
                                          "Corda: mantener despierto" as CFString, &id) == kIOReturnSuccess else { return }
        awake = id
        say("cup.and.saucer.fill", t("El Mac no se dormirá. Repite el gesto para quitarlo.", "El Mac no s’adormirà. Repeteix el gest per treure-ho.", "The Mac will stay awake. Repeat the gesture to stop."), for: 2)
    }

    private func switchWifi() {
        guard let wifi = CWWiFiClient.shared().interface() else { return cannot(t("Este Mac no tiene wifi", "Aquest Mac no té wifi", "This Mac has no Wi-Fi")) }
        let on = wifi.powerOn()
        do {
            try wifi.setPower(!on)
            say(on ? "wifi.slash" : "wifi", on ? t("Wifi desactivado", "Wifi desactivat", "Wi-Fi Off") : t("Wifi activado", "Wifi activat", "Wi-Fi On"))
        } catch {
            cannot(t("macOS no ha dejado cambiar el wifi", "macOS no ha deixat canviar el wifi", "macOS wouldn’t change Wi-Fi"))
        }
    }

    private func ejectDisks() {
        let keys: [URLResourceKey] = [.volumeIsEjectableKey, .volumeIsRemovableKey, .volumeIsInternalKey, .volumeIsLocalKey]
        let disks = (FileManager.default.mountedVolumeURLs(includingResourceValuesForKeys: keys, options: .skipHiddenVolumes) ?? []).filter {
            guard let about = try? $0.resourceValues(forKeys: Set(keys)), about.volumeIsLocal == true, $0.path != "/" else { return false }
            return about.volumeIsEjectable == true || about.volumeIsRemovable == true || about.volumeIsInternal == false
        }
        guard !disks.isEmpty else { return say("externaldrive", t("No hay discos externos", "No hi ha discos externs", "No external disks")) }
        say("eject.fill", t("Expulsando…", "S’està expulsant…", "Ejecting…"))
        DispatchQueue.global().async { [weak self] in
            var stuck: [String] = []
            for disk in disks where FileManager.default.fileExists(atPath: disk.path) {   // dos volúmenes del mismo disco salen juntos
                do { try NSWorkspace.shared.unmountAndEjectDevice(at: disk) } catch { stuck.append(disk.lastPathComponent) }
            }
            DispatchQueue.main.async {
                MainActor.assumeIsolated {
                    guard let self else { return }
                    if stuck.isEmpty { self.say("eject.fill", t("Ya puedes desconectarlos", "Ja els pots desconnectar", "Safe to unplug"), for: 2) } else {
                        self.cannot(t("Se está usando: ", "S’està fent servir: ", "In use: ") + stuck.joined(separator: ", "))
                    }
                }
            }
        }
    }

    /// Lo borrado así no se recupera: se pregunta siempre, aunque el Finder esté puesto para no hacerlo.
    private func emptyTrash() {
        guard !emptying else { return }
        emptying = true
        let trash = trash
        inBackground({ (count: try trash.count(), warns: try trash.warns()) }) { [weak self] found in
            guard let self else { return }
            guard case .success(let found) = found, found.count > 0, confirm(found.count) else {
                emptying = false
                switch found {
                case .failure(let problem): trashFailed(problem)
                case .success(let found): if found.count == 0 { say("trash", t("La papelera ya está vacía", "La paperera ja és buida", "The Trash is already empty")) }
                }
                return
            }
            // Si el Finder también pregunta, que se vea.
            if found.warns { NSRunningApplication.runningApplications(withBundleIdentifier: "com.apple.finder").first?.activate(options: .activateIgnoringOtherApps) }
            say("trash", t("Vaciando la papelera…", "S’està buidant la paperera…", "Emptying the Trash…"))
            inBackground({ try trash.empty() }) { [weak self] done in
                guard let self else { return }
                emptying = false
                switch done {
                case .success: say("trash", t("Papelera vacía", "Paperera buida", "Trash emptied"), for: 1.6)
                case .failure(let problem): trashFailed(problem)
                }
            }
        }
    }

    private func inBackground<Answer>(_ work: @escaping () throws -> Answer, then: @escaping @MainActor (Result<Answer, Error>) -> Void) {
        DispatchQueue.global(qos: .userInitiated).async {
            let answer = Result { try work() }
            DispatchQueue.main.async { MainActor.assumeIsolated { then(answer) } }
        }
    }

    private func trashFailed(_ problem: Error) {
        switch problem as? Trash.Failure {
        case .cancelled: break
        case .denied:
            cannot(t("Deja que Corda use el Finder, en Automatización", "Deixa que Corda faci servir el Finder, a Automatització", "Allow Corda to use the Finder, under Automation"))
            if let settings = URL(string: "x-apple.systempreferences:com.apple.preference.security?Privacy_Automation") { NSWorkspace.shared.open(settings) }
        default: cannot(t("El Finder no ha podido vaciar la papelera", "El Finder no ha pogut buidar la paperera", "The Finder couldn’t empty the Trash"))
        }
    }

    private static func confirmEmptying(_ count: Int) -> Bool {
        let alert = NSAlert()
        alert.alertStyle = .warning
        alert.messageText = t("¿Vaciar la papelera?", "Vols buidar la paperera?", "Empty the Trash?")
        alert.informativeText = count == 1 ? t("Se borrará 1 elemento para siempre. No se puede deshacer.", "S’esborrarà 1 element per sempre. No es pot desfer.", "1 item will be deleted forever. You can’t undo this.")
            : t("Se borrarán \(count) elementos para siempre. No se puede deshacer.", "S’esborraran \(count) elements per sempre. No es pot desfer.", "\(count) items will be deleted forever. You can’t undo this.")
        // El primero es el que responde a la tecla Intro: el que no borra nada.
        alert.addButton(withTitle: t("Cancelar", "Cancel·la", "Cancel"))
        alert.addButton(withTitle: t("Vaciar la papelera", "Buida la paperera", "Empty the Trash")).hasDestructiveAction = true
        alert.window.level = .floating
        NSApp.activate(ignoringOtherApps: true)
        return alert.runModal() == .alertSecondButtonReturn
    }

    private func sayTime() {
        var text = Date().formatted(date: .omitted, time: .shortened)
        var symbol = "clock.fill"
        if let info = IOPSCopyPowerSourcesInfo()?.takeRetainedValue(), let sources = IOPSCopyPowerSourcesList(info)?.takeRetainedValue() as? [CFTypeRef] {
            for source in sources {
                guard let about = IOPSGetPowerSourceDescription(info, source)?.takeUnretainedValue() as? [String: Any],
                      about[kIOPSTypeKey] as? String == kIOPSInternalBatteryType, let level = about[kIOPSCurrentCapacityKey] as? Int else { continue }
                text += "  ·  \(level) %"
                symbol = about[kIOPSPowerSourceStateKey] as? String == kIOPSACPowerValue ? "battery.100.bolt" : level < 25 ? "battery.25" : "battery.75"
            }
        }
        say(symbol, text, for: 2.5)
    }

    private func switchTimer(minutes: Double) {
        if countdown != nil {
            countdown?.invalidate()
            countdown = nil
            return say("timer", t("Temporizador quitado", "Temporitzador tret", "Timer cancelled"))
        }
        let text = String(format: "%g", minutes)
        say("timer", t("\(text) minutos", "\(text) minuts", "\(text) minutes"))
        let timer = Timer(timeInterval: minutes * 60, repeats: false) { [weak self] _ in
            MainActor.assumeIsolated {
                self?.countdown = nil
                self?.say("bell.fill", t("Han pasado \(text) minutos", "Han passat \(text) minuts", "\(text) minutes are up"), for: 8)
                for turn in 0..<3 { DispatchQueue.main.asyncAfter(deadline: .now() + Double(turn) * 1.6) { NSSound(named: "Glass")?.play() } }
            }
        }
        RunLoop.main.add(timer, forMode: .common)
        countdown = timer
    }

    // MARK: Sonido

    private static func address(_ selector: AudioObjectPropertySelector, _ scope: AudioObjectPropertyScope) -> AudioObjectPropertyAddress {
        AudioObjectPropertyAddress(mSelector: selector, mScope: scope, mElement: kAudioObjectPropertyElementMain)
    }

    private static func read<T>(_ object: AudioObjectID, _ selector: AudioObjectPropertySelector, _ scope: AudioObjectPropertyScope, _ empty: T) -> T? {
        var address = address(selector, scope), value = empty, size = UInt32(MemoryLayout<T>.size)
        return withUnsafeMutablePointer(to: &value) { AudioObjectGetPropertyData(object, &address, 0, nil, &size, $0) } == noErr ? value : nil
    }

    private static func write<T>(_ object: AudioObjectID, _ selector: AudioObjectPropertySelector, _ scope: AudioObjectPropertyScope, _ value: T) -> Bool {
        var address = address(selector, scope), value = value, can = DarwinBoolean(false)
        guard AudioObjectIsPropertySettable(object, &address, &can) == noErr, can.boolValue else { return false }
        return withUnsafePointer(to: &value) { AudioObjectSetPropertyData(object, &address, 0, nil, UInt32(MemoryLayout<T>.size), $0) } == noErr
    }

    private static let system = AudioObjectID(kAudioObjectSystemObject)

    var microphoneMuted: Bool? {
        get {
            guard let mic = Self.read(Self.system, kAudioHardwarePropertyDefaultInputDevice, kAudioObjectPropertyScopeGlobal, AudioDeviceID(0)), mic != 0,
                  let value = Self.read(mic, kAudioDevicePropertyMute, kAudioDevicePropertyScopeInput, UInt32(0)) else { return nil }
            return value != 0
        }
        set {
            guard let newValue, let mic = Self.read(Self.system, kAudioHardwarePropertyDefaultInputDevice, kAudioObjectPropertyScopeGlobal, AudioDeviceID(0)) else { return }
            _ = Self.write(mic, kAudioDevicePropertyMute, kAudioDevicePropertyScopeInput, UInt32(newValue ? 1 : 0))
        }
    }

    private func switchMicrophone() {
        guard let muted = microphoneMuted else { return cannot(t("Este micrófono no se deja silenciar", "Aquest micròfon no es pot silenciar", "This microphone can’t be muted")) }
        microphoneMuted = !muted
        // Se dice lo que ha quedado, no lo que se ha pedido: aquí equivocarse importa.
        guard microphoneMuted == !muted else { return cannot(t("El micrófono no ha cambiado", "El micròfon no ha canviat", "The microphone didn’t change")) }
        say(muted ? "mic.fill" : "mic.slash.fill", muted ? t("Micrófono activado", "Micròfon activat", "Microphone On") : t("Micrófono silenciado", "Micròfon silenciat", "Microphone Muted"), for: 2)
    }

    /// Por dónde puede sonar el Mac.
    static func outputs() -> [(id: AudioDeviceID, name: String)] {
        var list = address(kAudioHardwarePropertyDevices, kAudioObjectPropertyScopeGlobal), size: UInt32 = 0
        guard AudioObjectGetPropertyDataSize(system, &list, 0, nil, &size) == noErr else { return [] }
        var devices = [AudioDeviceID](repeating: 0, count: Int(size) / MemoryLayout<AudioDeviceID>.size)
        guard AudioObjectGetPropertyData(system, &list, 0, nil, &size, &devices) == noErr else { return [] }
        return devices.compactMap { device in
            guard read(device, kAudioDevicePropertyDeviceCanBeDefaultDevice, kAudioDevicePropertyScopeOutput, UInt32(0)) == 1,
                  let name = read(device, kAudioObjectPropertyName, kAudioObjectPropertyScopeGlobal, "" as CFString) else { return nil }
            return (device, name as String)
        }
    }

    private func switchOutput() {
        let all = Self.outputs(), now = Self.read(Self.system, kAudioHardwarePropertyDefaultOutputDevice, kAudioObjectPropertyScopeGlobal, AudioDeviceID(0))
        guard all.count > 1 else { return say("speaker.wave.2.fill", t("No hay otra salida", "No hi ha cap altra sortida", "No other output")) }
        let next = all[((all.firstIndex { $0.id == now } ?? -1) + 1) % all.count]
        if Self.write(Self.system, kAudioHardwarePropertyDefaultOutputDevice, kAudioObjectPropertyScopeGlobal, next.id) { say("speaker.wave.2.fill", next.name, for: 1.6) }
    }

    private func speak() {
        if voice.isSpeaking { return voice.stopSpeaking() }
        guard let text = ClipboardInbox.readableText(.general) else { return say("speaker.slash.fill", t("No hay ningún texto copiado", "No hi ha cap text copiat", "No text copied")) }
        voice.startSpeaking(text)
    }

    // MARK: Portapapeles

    private func plain() {
        guard let text = ClipboardInbox.readableText(.general) else { return say("textformat", t("No hay ningún texto copiado", "No hi ha cap text copiat", "No text copied")) }
        say("textformat", ClipboardInbox().write(text) ? t("Sin formato, listo para pegar", "Sense format, a punt per enganxar", "Plain text, ready to paste") : t("macOS no ha dejado copiar", "macOS no ha deixat copiar", "macOS wouldn’t copy it"))
    }

    private func pickColor() {
        let sampler = NSColorSampler()
        self.sampler = sampler
        sampler.show { [weak self] color in
            MainActor.assumeIsolated {
                self?.sampler = nil
                guard let text = color.flatMap(Self.hex) else { return }
                // Sin la marca de Corda, para que además cuelgue.
                NSPasteboard.general.clearContents()
                NSPasteboard.general.setString(text, forType: .string)
                self?.say("eyedropper.halffull", text + t("  copiado", "  copiat", "  copied"), for: 1.6)
            }
        }
    }

    nonisolated static func hex(_ color: NSColor) -> String? {
        guard let color = color.usingColorSpace(.sRGB) else { return nil }
        let parts = [color.redComponent, color.greenComponent, color.blueComponent].map { Int((min(1, max(0, $0)) * 255).rounded()) }
        return String(format: "#%02X%02X%02X", parts[0], parts[1], parts[2])
    }
}
