import AppKit
import CoreGraphics

struct FrogFrame {
    let image: NSImage
    let body: CGRect
    private let mask: [UInt8]
    private let width: Int
    private let height: Int

    init?(_ sprite: CGImage) {
        let width = sprite.width
        let height = sprite.height
        guard let context = CGContext(data: nil, width: width, height: height, bitsPerComponent: 8,
                                      bytesPerRow: width * 4, space: CGColorSpaceCreateDeviceRGB(),
                                      bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue |
                                          CGBitmapInfo.byteOrder32Big.rawValue),
              let bytes = context.data?.assumingMemoryBound(to: UInt8.self) else { return nil }
        let dimensions = CGSize(width: width, height: height)
        context.draw(sprite, in: CGRect(origin: .zero, size: dimensions))

        var mask = [UInt8](repeating: 0, count: width * height)
        var left = width, top = height, right = 0, bottom = 0
        for y in 0..<height {
            for x in 0..<width {
                let pixel = y * width + x
                let alpha = bytes[pixel * 4 + 3]
                mask[pixel] = alpha
                if alpha >= 96 {
                    left = min(left, x)
                    top = min(top, y)
                    right = max(right, x + 1)
                    bottom = max(bottom, y + 1)
                }
            }
        }
        guard right > left && bottom > top else { return nil }
        image = NSImage(cgImage: sprite, size: dimensions)
        body = CGRect(x: left, y: top, width: right - left, height: bottom - top)
        self.width = width
        self.height = height
        self.mask = mask
    }

    func contains(_ point: CGPoint) -> Bool {
        guard point.x >= 0, point.y >= 0, point.x < CGFloat(width), point.y < CGFloat(height) else { return false }
        return mask[Int(point.y) * width + Int(point.x)] >= 96
    }
}

struct GuitarDrawing {
    let artwork: NSImage
    private let outline = CGColor(red: 80 / 255, green: 101 / 255, blue: 35 / 255, alpha: 1)
    private let arm = CGColor(red: 136 / 255, green: 165 / 255, blue: 68 / 255, alpha: 1)
    private let hand = CGColor(red: 192 / 255, green: 215 / 255, blue: 117 / 255, alpha: 1)

    func draw(in context: CGContext, body: CGRect, elapsed: TimeInterval, canvasHeight: CGFloat) {
        let squash = min(1, max(0, (94 - body.height) / 43))
        let scale = 1 - 0.15 * squash
        let pose = CGAffineTransform(translationX: max(3, body.minX - 30) + 10 * squash,
                                    y: min(body.minY + body.height * 0.39, canvasHeight - 66 * scale))
            .rotated(by: 20 * .pi / 180)
            .scaledBy(x: scale, y: scale)
        let inverse = pose.inverted()
        let fretShoulder = CGPoint(x: body.minX + body.width * 0.27, y: body.minY + body.height * 0.69).applying(inverse)
        let strumShoulder = CGPoint(x: body.minX + body.width * 0.81, y: body.minY + body.height * 0.64).applying(inverse)
        let fret = CGFloat(2 * Double.pi * elapsed / 0.46)
        let strum = CGFloat(2 * Double.pi * elapsed / 0.21)
        let fretHand = CGPoint(x: 58 + 7 * sin(fret), y: 3.4 + 1.1 * sin(2 * fret))
        let strumHand = CGPoint(x: 106 + 1.7 * sin(2 * strum), y: -3 + 8 * sin(strum))

        context.saveGState()
        defer { context.restoreGState() }
        context.concatenate(pose)
        // The shared guitar drawing is exported with its strings at y = 30.
        artwork.draw(in: NSRect(x: 0, y: -30, width: 150, height: 60), from: .zero,
                     operation: .sourceOver, fraction: 1, respectFlipped: true, hints: nil)
        context.setLineCap(.round)
        drawArm(in: context, shoulder: fretShoulder, palm: fretHand, rx: 4.7, ry: 5.4)
        drawArm(in: context, shoulder: strumShoulder, palm: strumHand, rx: 4.6, ry: 5.2)
    }

    private func drawArm(in context: CGContext, shoulder: CGPoint, palm: CGPoint, rx: CGFloat, ry: CGFloat) {
        func line(from: CGPoint, to: CGPoint, color: CGColor, width: CGFloat) {
            context.setStrokeColor(color)
            context.setLineWidth(width)
            context.move(to: from)
            context.addLine(to: to)
            context.strokePath()
        }

        line(from: shoulder, to: palm, color: outline, width: 9)
        line(from: shoulder, to: palm, color: arm, width: 6.5)
        let fingers = CGRect(x: palm.x - rx, y: palm.y - ry, width: 2 * rx, height: 2 * ry)
        context.setFillColor(hand)
        context.fillEllipse(in: fingers)
        context.setStrokeColor(outline)
        context.setLineWidth(1.3)
        context.strokeEllipse(in: fingers)
        line(from: CGPoint(x: palm.x - 1, y: palm.y - 3),
             to: CGPoint(x: palm.x - 2, y: palm.y - 1), color: arm, width: 0.8)
        line(from: CGPoint(x: palm.x + 1.4, y: palm.y - 2.8),
             to: CGPoint(x: palm.x + 0.3, y: palm.y - 0.8), color: arm, width: 0.8)
    }
}
