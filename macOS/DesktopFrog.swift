import AppKit
import AVFoundation
import CoreGraphics
import ImageIO

enum Skin: String, CaseIterable {
    case classic, guitar, yellow

    var title: String {
        switch self {
        case .classic: return "原版小跳蛙"
        case .guitar: return "吉他小跳蛙"
        case .yellow: return "黄色小跳蛙"
        }
    }
}

struct WakeSounds {
    private var previous: Int?

    mutating func next() -> Int {
        let choice = (0..<4).filter { $0 != previous }.randomElement()!
        previous = choice
        return choice
    }
}

struct FrogMotion {
    enum State { case sleeping, waking, hopping, awake, laughing }
    static let laughFrameCount = 415
    static let framesPerSecond = 30.0

    private(set) var state: State = .sleeping
    private(set) var sleepStart: TimeInterval
    private var lastActivity: TimeInterval = 0
    private var wakeStart: TimeInterval = 0
    private var jumpStart: TimeInterval = 0
    private var laughStart: TimeInterval = 0
    private var firstTap: TimeInterval?
    private var lastTap: TimeInterval = 0
    private var tapCount = 0

    init(now: TimeInterval) { sleepStart = now }

    mutating func key(at now: TimeInterval) {
        guard state != .laughing else { return }
        update(at: now)
        lastActivity = now
        if state == .sleeping { wake(at: now) }
        if state == .awake && tapCount == 0 { jump(at: now) }
    }

    mutating func click(at now: TimeInterval) {
        guard state != .laughing else { return }
        update(at: now)
        if state == .sleeping {
            lastActivity = now
            wake(at: now)
        }
    }

    mutating func update(at now: TimeInterval) {
        if state == .laughing {
            if now - laughStart >= Double(Self.laughFrameCount) / Self.framesPerSecond {
                endLaugh(at: now)
            }
            return
        }
        if tapCount != 0 {
            if now - lastTap <= 0.7 { return }
            clearTaps()
        }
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
        (4 + Int(jumpAge(at: now) * Self.framesPerSecond)) % 29
    }

    func jumpAge(at now: TimeInterval) -> TimeInterval {
        max(0, (firstTap ?? now) - jumpStart)
    }

    func laughFrame(at now: TimeInterval) -> Int {
        min(Self.laughFrameCount - 1, Int(max(0, now - laughStart) * Self.framesPerSecond))
    }

    mutating func tapYellowFrog(at now: TimeInterval) {
        guard state != .laughing else { return }
        if tapCount == 0 || now - lastTap > 0.7 {
            clearTaps()
            firstTap = now
        }
        tapCount += 1
        lastTap = now
        if tapCount == 5 {
            clearTaps()
            laughStart = now
            state = .laughing
        }
    }

    mutating func clearTaps() {
        tapCount = 0
        firstTap = nil
    }

    mutating func endLaugh(at now: TimeInterval) {
        state = .awake
        lastActivity = now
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
    private let frames: [FrogFrame]
    private let yellowFrames: [FrogFrame]
    private let closedEyes: NSImage
    private let yellowClosedEyes: NSImage
    private let laughSheet: CGImage
    private var laughFrames: [Int: NSImage] = [:]
    private let guitar: GuitarDrawing
    private var motion = FrogMotion(now: 0)
    private var now: TimeInterval = 0
    var skin = Skin.classic { didSet { needsDisplay = true } }
    var onPress: ((Bool) -> Void)?
    var onYellowTap: (() -> Void)?
    var onCancelTaps: (() -> Void)?
    private struct Press {
        let location: NSPoint
        let windowOrigin: NSPoint
        let hitFrog: Bool
        var dragging = false
    }
    private var press: Press?

    override var isFlipped: Bool { true }

    init?(resources: Bundle) {
        func atlas(_ name: String) -> CGImage? {
            guard let url = resources.url(forResource: name, withExtension: "png"),
                  let source = CGImageSourceCreateWithURL(url as CFURL, nil) else { return nil }
            return CGImageSourceCreateImageAtIndex(source, 0, nil)
        }
        guard let green = atlas("sprites"), let yellow = atlas("yellow-sprites"),
              let greenEyes = atlas("closed-eyes"), let yellowEyes = atlas("yellow-closed-eyes"),
              let laugh = atlas("laugh-sprites"),
              let last = Self.crop(laugh, at: FrogMotion.laughFrameCount - 1, columns: 10),
              let guitarArt = atlas("guitar") else { return nil }
        let sprites = (0..<30).compactMap { Self.crop(green, at: $0, columns: 6).flatMap(FrogFrame.init) }
        let yellowSprites = (0..<30).compactMap { Self.crop(yellow, at: $0, columns: 6).flatMap(FrogFrame.init) }
        guard sprites.count == 30, yellowSprites.count == 30 else { return nil }
        frames = sprites
        yellowFrames = yellowSprites
        closedEyes = NSImage(cgImage: greenEyes, size: Self.canvas)
        yellowClosedEyes = NSImage(cgImage: yellowEyes, size: Self.canvas)
        laughSheet = laugh
        guitar = GuitarDrawing(artwork: NSImage(cgImage: guitarArt, size: NSSize(width: 150, height: 60)))
        super.init(frame: NSRect(origin: .zero, size: Self.canvas))
        laughFrames[FrogMotion.laughFrameCount - 1] = NSImage(cgImage: last, size: Self.canvas)
    }

    required init?(coder: NSCoder) { return nil }

    private static func crop(_ sheet: CGImage, at index: Int, columns: Int) -> CGImage? {
        sheet.cropping(to: CGRect(x: index % columns * 183, y: index / columns * 198, width: 183, height: 198))
    }

    private func laughSprite(at index: Int) -> NSImage? {
        if let frame = laughFrames[index] { return frame }
        guard let image = Self.crop(laughSheet, at: index, columns: 10) else { return nil }
        let frame = NSImage(cgImage: image, size: Self.canvas)
        laughFrames[index] = frame
        return frame
    }

    func display(_ motion: FrogMotion, at now: TimeInterval) {
        self.motion = motion
        self.now = now
        needsDisplay = true
    }

    override func draw(_ dirtyRect: NSRect) {
        NSGraphicsContext.saveGraphicsState()
        defer { NSGraphicsContext.restoreGraphicsState() }
        NSGraphicsContext.current?.cgContext.clear(dirtyRect)
        if motion.state == .laughing {
            laughSprite(at: motion.laughFrame(at: now))?.draw(in: bounds, from: .zero, operation: .sourceOver,
                                                              fraction: 1, respectFlipped: true, hints: nil)
            return
        }
        let frameIndex = motion.state == .hopping ? motion.frame(at: now) : 29
        let frame = skin == .yellow ? yellowFrames[frameIndex] : frames[frameIndex]
        let sprite: NSImage
        if motion.state == .sleeping {
            sprite = skin == .yellow ? yellowClosedEyes : closedEyes
        } else {
            sprite = frame.image
        }
        sprite.draw(in: bounds, from: .zero, operation: .sourceOver, fraction: 1, respectFlipped: true, hints: nil)
        if skin == .guitar, let context = NSGraphicsContext.current?.cgContext {
            let elapsed = motion.state == .hopping ? motion.jumpAge(at: now) : 0
            guitar.draw(in: context, body: frame.body, elapsed: elapsed, canvasHeight: bounds.height)
        }
        if motion.state == .sleeping { drawSleepMarks() }
        if motion.state == .waking { drawWakeMark() }
    }

    override func mouseDown(with event: NSEvent) {
        guard let window else { return }
        if skin != .yellow || motion.state == .laughing {
            onPress?(false)
            window.performDrag(with: event)
            return
        }
        let point = convert(event.locationInWindow, from: nil)
        let frameIndex = motion.state == .hopping ? motion.frame(at: now) : 29
        let hit = yellowFrames[frameIndex].contains(point)
        press = Press(location: NSEvent.mouseLocation, windowOrigin: window.frame.origin, hitFrog: hit)
        onPress?(hit)
    }

    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }

    override func mouseDragged(with event: NSEvent) {
        guard var press else { return }
        let location = NSEvent.mouseLocation
        let dx = location.x - press.location.x
        let dy = location.y - press.location.y
        if !press.dragging {
            guard abs(dx) >= 4 || abs(dy) >= 4 else { return }
            press.dragging = true
            self.press = press
            onCancelTaps?()
        }
        window?.setFrameOrigin(NSPoint(x: press.windowOrigin.x + dx, y: press.windowOrigin.y + dy))
    }

    override func mouseUp(with event: NSEvent) {
        guard let press else { return }
        self.press = nil
        if press.hitFrog && !press.dragging { onYellowTap?() }
    }

    override func menu(for event: NSEvent) -> NSMenu? {
        onCancelTaps?()
        return super.menu(for: event)
    }

    func verifySprites() {
        precondition(frames[29].contains(CGPoint(x: 91, y: 140)))
        precondition(yellowFrames[29].contains(CGPoint(x: 91, y: 140)))
        precondition(!yellowFrames[29].contains(CGPoint(x: 91, y: 12)))
        precondition(laughSprite(at: 0) != nil && laughSprite(at: FrogMotion.laughFrameCount - 1) != nil)
    }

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
    private let wakePlayers: [AVAudioPlayer]
    private let laughPlayer: AVAudioPlayer
    private var wakeSounds = WakeSounds()
    private var activeWake: AVAudioPlayer?
    private var skin: Skin
    private let skinMenu = NSMenu(title: "皮肤")
    private var motion = FrogMotion(now: ProcessInfo.processInfo.systemUptime)
    private var mouseMonitor: Any?
    private var localMonitor: Any?
    private var timer: Timer?
    private lazy var keyboard = KeyboardMonitor { [weak self] in self?.receiveKey() }

    init?(resources: Bundle) {
        func audio(_ name: String) -> AVAudioPlayer? {
            guard let url = resources.url(forResource: name, withExtension: "wav"),
                  let player = try? AVAudioPlayer(contentsOf: url) else { return nil }
            return player
        }
        let wake = (1...4).compactMap { audio("wake-\($0)") }
        guard let image = FrogView(resources: resources), let laugh = audio("laugh-audio"), wake.count == 4 else { return nil }
        view = image
        wakePlayers = wake
        laughPlayer = laugh
        skin = UserDefaults.standard.string(forKey: "Skin").flatMap(Skin.init(rawValue:)) ?? .classic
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
        view.skin = skin
        view.onPress = { [weak self] onYellowFrog in self?.receiveClick(onYellowFrog: onYellowFrog) }
        view.onYellowTap = { [weak self] in self?.receiveYellowTap() }
        view.onCancelTaps = { [weak self] in self?.motion.clearTaps() }
        let menu = NSMenu()
        let skins = NSMenuItem(title: "皮肤", action: nil, keyEquivalent: "")
        for candidate in Skin.allCases {
            let item = NSMenuItem(title: candidate.title, action: #selector(selectSkin(_:)), keyEquivalent: "")
            item.target = self
            item.representedObject = candidate.rawValue
            skinMenu.addItem(item)
        }
        menu.addItem(skins)
        skins.submenu = skinMenu
        menu.addItem(.separator())
        let exit = NSMenuItem(title: "送走小跳蛙", action: #selector(quit), keyEquivalent: "")
        exit.target = self
        menu.addItem(exit)
        view.menu = menu
        updateSkinMarks()
    }

    func start() {
        window.orderFrontRegardless()
        mouseMonitor = NSEvent.addGlobalMonitorForEvents(matching: .leftMouseDown) { [weak self] _ in
            self?.receiveClick()
        }
        localMonitor = NSEvent.addLocalMonitorForEvents(matching: [.leftMouseDown, .keyDown]) { [weak self] event in
            if event.type == .leftMouseDown && event.window !== self?.window { self?.receiveClick() }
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
    private func receiveClick(onYellowFrog: Bool = false) {
        update { motion, now in
            if !onYellowFrog { motion.clearTaps() }
            motion.click(at: now)
        }
    }

    private func receiveYellowTap() {
        guard skin == .yellow else { return }
        update { motion, now in motion.tapYellowFrog(at: now) }
    }

    private func update(_ advance: (inout FrogMotion, TimeInterval) -> Void) {
        let now = ProcessInfo.processInfo.systemUptime
        let before = motion.state
        advance(&motion, now)
        if before != motion.state {
            if before == .laughing { laughPlayer.stop() }
            if motion.state == .laughing {
                activeWake?.stop()
                activeWake = nil
                laughPlayer.currentTime = 0
                laughPlayer.play()
            } else if before == .sleeping && motion.state == .waking && skin == .yellow {
                activeWake?.stop()
                let sound = wakePlayers[wakeSounds.next()]
                sound.currentTime = 0
                sound.play()
                activeWake = sound
            }
        }
        if before != motion.state || motion.state == .hopping || motion.state == .sleeping || motion.state == .laughing {
            view.display(motion, at: now)
        }
    }

    @objc private func selectSkin(_ item: NSMenuItem) {
        guard let value = item.representedObject as? String, let next = Skin(rawValue: value), next != skin else { return }
        activeWake?.stop()
        activeWake = nil
        skin = next
        view.skin = next
        UserDefaults.standard.set(next.rawValue, forKey: "Skin")
        updateSkinMarks()
        update { motion, now in
            motion.clearTaps()
            if motion.state == .laughing { motion.endLaugh(at: now) }
        }
    }

    private func updateSkinMarks() {
        for item in skinMenu.items {
            item.state = (item.representedObject as? String) == skin.rawValue ? .on : .off
        }
    }

    func verifyAssets() {
        view.verifySprites()
        precondition(skinMenu.items.count == 3)
        precondition(wakePlayers.allSatisfy { $0.duration > 0 && $0.duration < 3 })
        precondition(abs(laughPlayer.duration - Double(FrogMotion.laughFrameCount) / FrogMotion.framesPerSecond) < 0.1)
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
        app.verifyAssets()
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

        motion.tapYellowFrog(at: 14.41)
        let heldFrame = motion.frame(at: 14.41)
        motion.update(at: 14.65)
        precondition(motion.frame(at: 14.65) == heldFrame)
        for time in [15.2, 15.3, 15.4, 15.5] { motion.tapYellowFrog(at: time) }
        precondition(motion.state != .laughing)
        motion.tapYellowFrog(at: 15.6)
        precondition(motion.state == .laughing && motion.laughFrame(at: 15.6) == 0)
        motion.update(at: 29.4)
        precondition(motion.state == .laughing && motion.laughFrame(at: 29.4) >= 413)
        motion.update(at: 29.5)
        precondition(motion.state == .awake)

        var wakeSounds = WakeSounds()
        var previous: Int?
        var heard = Set<Int>()
        for _ in 0..<1024 {
            let next = wakeSounds.next()
            precondition(next != previous && (0..<4).contains(next))
            previous = next
            heard.insert(next)
        }
        precondition(heard.count == 4)
        withExtendedLifetime(app) { print("macOS assets, three skins, sleep/wake timing, five clicks, and non-repeating wake audio OK") }
    }
}
