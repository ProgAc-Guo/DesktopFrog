import AppKit
import AVFoundation
import CoreGraphics
import ImageIO

struct FrogMotion {
    enum State { case sleeping, waking, hopping, awake }

    private(set) var state: State = .sleeping
    private(set) var sleepStart: TimeInterval
    private var lastActivity: TimeInterval = 0
    private var wakeStart: TimeInterval = 0
    private var jumpStart: TimeInterval = 0

    init(now: TimeInterval) { sleepStart = now }

    mutating func key(at now: TimeInterval) {
        update(at: now)
        lastActivity = now
        if state == .sleeping { wake(at: now) }
        if state == .awake { jump(at: now) }
    }

    mutating func click(at now: TimeInterval) {
        update(at: now)
        if state == .sleeping {
            lastActivity = now
            wake(at: now)
        }
    }

    mutating func update(at now: TimeInterval) {
        let quiet = now - lastActivity
        if state == .waking && now - wakeStart >= 0.28 && quiet < 1 {
            jump(at: now)
        }
        if (state == .waking || state == .hopping) && quiet >= 1 {
            state = .awake
        }
        if state == .awake && quiet >= 3 {
            state = .sleeping
            sleepStart = now
        }
    }

    func frame(at now: TimeInterval) -> Int {
        (4 + Int(max(0, now - jumpStart) * 30)) % 29
    }

    private mutating func wake(at now: TimeInterval) {
        state = .waking
        wakeStart = now
    }

    private mutating func jump(at now: TimeInterval) {
        state = .hopping
        jumpStart = now
    }
}

final class FrogView: NSView {
    static let canvas = NSSize(width: 183, height: 198)
    private let frames: [NSImage]
    private let closedEyes: NSImage
    private var motion = FrogMotion(now: 0)
    private var now: TimeInterval = 0

    override var isFlipped: Bool { true }

    init?(resources: Bundle) {
        guard let spriteURL = resources.url(forResource: "sprites", withExtension: "png"),
              let source = CGImageSourceCreateWithURL(spriteURL as CFURL, nil),
              let sheet = CGImageSourceCreateImageAtIndex(source, 0, nil),
              let eyeURL = resources.url(forResource: "closed-eyes", withExtension: "png"),
              let closed = NSImage(contentsOf: eyeURL) else { return nil }

        let sprites = (0..<30).compactMap { index -> NSImage? in
            let tile = CGRect(x: index % 6 * 183, y: index / 6 * 198, width: 183, height: 198)
            guard let pixels = sheet.cropping(to: tile) else { return nil }
            return NSImage(cgImage: pixels, size: Self.canvas)
        }
        guard sprites.count == 30 else { return nil }
        frames = sprites
        closedEyes = closed
        super.init(frame: NSRect(origin: .zero, size: Self.canvas))
    }

    required init?(coder: NSCoder) { return nil }

    func display(_ motion: FrogMotion, at now: TimeInterval) {
        self.motion = motion
        self.now = now
        needsDisplay = true
    }

    override func draw(_ dirtyRect: NSRect) {
        NSGraphicsContext.saveGraphicsState()
        NSGraphicsContext.current?.cgContext.clear(dirtyRect)
        let sprite: NSImage
        switch motion.state {
        case .sleeping: sprite = closedEyes
        case .hopping: sprite = frames[motion.frame(at: now)]
        case .awake, .waking: sprite = frames[29]
        }
        sprite.draw(in: bounds, from: .zero, operation: .sourceOver, fraction: 1, respectFlipped: true, hints: nil)
        if motion.state == .sleeping { drawSleepMarks() }
        if motion.state == .waking { drawWakeMark() }
        NSGraphicsContext.restoreGraphicsState()
    }

    override func mouseDown(with event: NSEvent) { window?.performDrag(with: event) }

    private func drawSleepMarks() {
        for index in 0..<3 {
            let age = now - motion.sleepStart - Double(index) * 0.9
            guard age >= 0 else { continue }
            let progress = age.truncatingRemainder(dividingBy: 2.7) / 2.7
            let opacity = min(1, min(progress / 0.12, (1 - progress) / 0.35))
            let x = 83 + 38 * progress
            let y = 78 - 50 * progress
            let scale = 0.7 + 0.7 * progress
            let z = NSBezierPath()
            z.move(to: NSPoint(x: x + 2 * scale, y: y + 2 * scale))
            z.line(to: NSPoint(x: x + 13 * scale, y: y + 2 * scale))
            z.line(to: NSPoint(x: x + 2 * scale, y: y + 13 * scale))
            z.line(to: NSPoint(x: x + 13 * scale, y: y + 13 * scale))
            z.lineCapStyle = .round
            z.lineJoinStyle = .round
            z.lineWidth = 4.2 * scale
            NSColor(srgbRed: 0.27, green: 0.30, blue: 0.43, alpha: opacity).setStroke()
            z.stroke()
            z.lineWidth = 2.3 * scale
            NSColor(srgbRed: 0.86, green: 0.90, blue: 1, alpha: opacity).setStroke()
            z.stroke()
        }
    }

    private func drawWakeMark() {
        let mark = NSBezierPath()
        mark.move(to: NSPoint(x: 85, y: 44))
        mark.line(to: NSPoint(x: 102, y: 44))
        mark.line(to: NSPoint(x: 99, y: 71))
        mark.line(to: NSPoint(x: 88, y: 71))
        mark.close()
        mark.append(NSBezierPath(roundedRect: NSRect(x: 87, y: 76, width: 13, height: 11), xRadius: 2, yRadius: 2))
        mark.lineJoinStyle = .round
        mark.lineWidth = 1.8
        NSColor(srgbRed: 1, green: 0.81, blue: 0.25, alpha: 1).setFill()
        NSColor(srgbRed: 0.54, green: 0.34, blue: 0.09, alpha: 1).setStroke()
        mark.fill()
        mark.stroke()
    }
}

final class KeyboardMonitor {
    private var port: CFMachPort?
    private var source: CFRunLoopSource?
    private let onKey: () -> Void

    init(onKey: @escaping () -> Void) { self.onKey = onKey }

    func start() {
        guard port == nil else { return }
        if !CGPreflightListenEventAccess() { _ = CGRequestListenEventAccess() }
        let mask: CGEventMask = 1 << CGEventType.keyDown.rawValue
        guard let tap = CGEvent.tapCreate(
            tap: .cgSessionEventTap, place: .headInsertEventTap, options: .listenOnly,
            eventsOfInterest: mask, callback: { _, type, event, context in
                if let context {
                    let monitor = Unmanaged<KeyboardMonitor>.fromOpaque(context).takeUnretainedValue()
                    if type == .tapDisabledByTimeout || type == .tapDisabledByUserInput {
                        if let port = monitor.port { CGEvent.tapEnable(tap: port, enable: true) }
                    } else if type == .keyDown && event.getIntegerValueField(.keyboardEventAutorepeat) == 0 {
                        monitor.onKey()
                    }
                }
                return Unmanaged.passUnretained(event)
            }, userInfo: Unmanaged.passUnretained(self).toOpaque()
        ), let runSource = CFMachPortCreateRunLoopSource(nil, tap, 0) else { return }
        port = tap
        source = runSource
        CFRunLoopAddSource(CFRunLoopGetMain(), runSource, .commonModes)
        CGEvent.tapEnable(tap: tap, enable: true)
    }

    deinit {
        if let source { CFRunLoopRemoveSource(CFRunLoopGetMain(), source, .commonModes) }
        if let port { CFMachPortInvalidate(port) }
    }
}

final class FrogApp: NSObject {
    private let view: FrogView
    private let window: NSPanel
    private let player: AVAudioPlayer
    private var motion = FrogMotion(now: ProcessInfo.processInfo.systemUptime)
    private var mouseMonitor: Any?
    private var localMonitor: Any?
    private var timer: Timer?
    private lazy var keyboard = KeyboardMonitor { [weak self] in self?.receiveKey() }

    init?(resources: Bundle) {
        guard let image = FrogView(resources: resources),
              let track = resources.url(forResource: "release-music", withExtension: "mp3")
                  ?? resources.url(forResource: "frog-demo-v1", withExtension: "wav"),
              let audio = Self.makePlayer(track: track) else { return nil }
        view = image
        player = audio
        let screen = NSScreen.main?.visibleFrame ?? NSRect(x: 0, y: 0, width: 1024, height: 768)
        let size = FrogView.canvas
        window = NSPanel(contentRect: NSRect(x: screen.maxX - size.width - 24, y: screen.minY + 16,
                                            width: size.width, height: size.height),
                         styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
        super.init()
        window.title = "桌面小跳蛙"
        window.backgroundColor = .clear
        window.isOpaque = false
        window.hasShadow = false
        window.hidesOnDeactivate = false
        window.level = .floating
        window.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary]
        window.contentView = view
        let menu = NSMenu()
        let exit = NSMenuItem(title: "送走小跳蛙", action: #selector(quit), keyEquivalent: "")
        exit.target = self
        menu.addItem(exit)
        view.menu = menu
        player.numberOfLoops = -1
        player.prepareToPlay()
    }

    func start() {
        window.orderFrontRegardless()
        mouseMonitor = NSEvent.addGlobalMonitorForEvents(matching: .leftMouseDown) { [weak self] _ in
            self?.receiveClick()
        }
        localMonitor = NSEvent.addLocalMonitorForEvents(matching: [.leftMouseDown, .keyDown]) { [weak self] event in
            if event.type == .leftMouseDown { self?.receiveClick() }
            if event.type == .keyDown && !event.isARepeat { self?.receiveKey() }
            return event
        }
        let clock = Timer(timeInterval: 1.0 / 30, repeats: true) { [weak self] _ in
            self?.update { motion, now in motion.update(at: now) }
        }
        timer = clock
        RunLoop.main.add(clock, forMode: .common)
        DispatchQueue.main.async { [weak self] in self?.keyboard.start() }
    }

    private func receiveKey() { update { motion, now in motion.key(at: now) } }
    private func receiveClick() { update { motion, now in motion.click(at: now) } }

    private func update(_ advance: (inout FrogMotion, TimeInterval) -> Void) {
        let now = ProcessInfo.processInfo.systemUptime
        let before = motion.state
        advance(&motion, now)
        if before != motion.state {
            if motion.state == .hopping { player.play() }
            else if before == .hopping { player.pause() }
        }
        if before != motion.state || motion.state == .hopping || motion.state == .sleeping {
            view.display(motion, at: now)
        }
    }

    private static func makePlayer(track: URL) -> AVAudioPlayer? {
        if let support = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask).first {
            let local = support.appendingPathComponent("DesktopFrog/local-music.mp3")
            if let choice = try? AVAudioPlayer(contentsOf: local) { return choice }
        }
        return try? AVAudioPlayer(contentsOf: track)
    }

    @objc private func quit() { NSApp.terminate(nil) }

    deinit {
        timer?.invalidate()
        if let mouseMonitor { NSEvent.removeMonitor(mouseMonitor) }
        if let localMonitor { NSEvent.removeMonitor(localMonitor) }
    }
}

@main enum DesktopFrogMain {
    static func main() {
        let app = NSApplication.shared
        app.setActivationPolicy(.accessory)
        if CommandLine.arguments.contains("--self-test") {
            test()
            return
        }
        guard let frog = FrogApp(resources: .main) else {
            let alert = NSAlert()
            alert.messageText = "无法加载小跳蛙素材"
            alert.runModal()
            return
        }
        frog.start()
        withExtendedLifetime(frog) { app.run() }
    }

    static func test() {
        guard let app = FrogApp(resources: .main) else { fatalError("Unable to load the app bundle") }
        var motion = FrogMotion(now: 10)
        precondition(motion.state == .sleeping)
        motion.click(at: 11)
        precondition(motion.state == .waking)
        motion.update(at: 11.30)
        precondition(motion.state == .hopping && motion.frame(at: 11.4) != 4)
        motion.update(at: 12.01)
        precondition(motion.state == .awake)
        motion.update(at: 14.01)
        precondition(motion.state == .sleeping)
        motion.key(at: 14.10)
        precondition(motion.state == .waking)
        motion.update(at: 14.40)
        precondition(motion.state == .hopping)
        withExtendedLifetime(app) { print("AppKit view, embedded audio, and awake/sleep timing OK") }
    }
}
