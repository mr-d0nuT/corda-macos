import AppKit

/// La papelera. macOS no deja que otra aplicación la mire ni la vacíe: hay que pedírselo al Finder, y la
/// primera vez pregunta si Corda puede usarlo. Puede tardar: nunca desde el hilo principal.
struct Trash {
    enum Failure: Error, Equatable {
        /// El usuario no deja que Corda use el Finder.
        case denied
        /// El Finder también ha preguntado, y ha dicho que no.
        case cancelled
        case other(Int)

        init(code: Int) { self = code == -1743 ? .denied : code == -128 ? .cancelled : .other(code) }
    }

    var count: () throws -> Int
    /// El Finder está puesto para preguntar antes de vaciarla.
    var warns: () throws -> Bool
    var empty: () throws -> Void

    static let finder = Trash(
        count: { Int(try ask("core", "cnte", about: trash, ["kocl": .init(typeCode: code("cobj"))])?.int32Value ?? 0) },
        warns: { try ask("core", "getd", about: property("warn", of: trash))?.booleanValue ?? false },
        empty: { _ = try ask("fndr", "empt", about: trash) }
    )

    /// Si ya se puede usar el Finder, sin preguntarlo.
    static var isAllowed: Bool {
        let finder = NSAppleEventDescriptor(bundleIdentifier: "com.apple.finder")
        return finder.aeDesc.map { AEDeterminePermissionToAutomateTarget($0, typeWildCard, typeWildCard, false) == noErr } ?? false
    }

    private static func code(_ text: String) -> OSType { text.utf8.reduce(0) { $0 << 8 | OSType($1) } }

    private static var trash: NSAppleEventDescriptor { property("trsh", of: .null()) }

    /// «La propiedad tal de tal cosa», como la entiende el Finder.
    private static func property(_ name: String, of owner: NSAppleEventDescriptor) -> NSAppleEventDescriptor {
        let about = NSAppleEventDescriptor.record()
        about.setDescriptor(.init(typeCode: code("prop")), forKeyword: code("want"))
        about.setDescriptor(.init(enumCode: code("prop")), forKeyword: code("form"))
        about.setDescriptor(.init(typeCode: code(name)), forKeyword: code("seld"))
        about.setDescriptor(owner, forKeyword: code("from"))
        return about.coerce(toDescriptorType: code("obj ")) ?? about
    }

    private static func ask(_ family: String, _ order: String, about object: NSAppleEventDescriptor, _ more: [String: NSAppleEventDescriptor] = [:]) throws -> NSAppleEventDescriptor? {
        let event = NSAppleEventDescriptor(eventClass: code(family), eventID: code(order), targetDescriptor: .init(bundleIdentifier: "com.apple.finder"),
                                           returnID: AEReturnID(kAutoGenerateReturnID), transactionID: AETransactionID(kAnyTransactionID))
        event.setParam(object, forKeyword: code("----"))
        for (name, value) in more { event.setParam(value, forKeyword: code(name)) }
        let reply: NSAppleEventDescriptor
        do { reply = try event.sendEvent(options: [.waitForReply, .canInteract], timeout: 600) } catch { throw Failure(code: (error as NSError).code) }
        if let problem = reply.paramDescriptor(forKeyword: code("errn"))?.int32Value, problem != 0 { throw Failure(code: Int(problem)) }
        return reply.paramDescriptor(forKeyword: code("----"))
    }
}
