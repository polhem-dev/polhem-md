#!/usr/bin/env swift
// Draws the Polhem MD app icon and writes every file the app ships it in:
//   AppIcon.iconset/ (for iconutil, which makes the macOS .icns), AppIcon.png (1024 px), AppIcon.ico (Windows),
//   AppIcon-iOS.png (1024 px, opaque and square to the edges, as iOS masks the corners itself), and web/ for the web
//   app's manifest: icon-192.png and icon-512.png, icon-maskable-512.png and apple-touch-icon.png.
// Usage: swift tools/icon/build-icon.swift <output folder>
// The design is drawn on Apple's 1024-unit icon grid: a rounded square of 824 units with a soft shadow, a blue
// gradient, a white page with a folded corner bearing the Markdown mark, and a gold four-pointed star for the AI.
import AppKit
import Foundation

guard CommandLine.arguments.count == 2 else {
    FileHandle.standardError.write("usage: build-icon.swift <output folder>\n".data(using: .utf8)!)
    exit(2)
}
let output = URL(fileURLWithPath: CommandLine.arguments[1])
let iconset = output.appendingPathComponent("AppIcon.iconset")
try FileManager.default.createDirectory(at: iconset, withIntermediateDirectories: true)

func color(_ hex: UInt32, _ alpha: CGFloat = 1) -> CGColor {
    CGColor(srgbRed: CGFloat((hex >> 16) & 0xFF) / 255, green: CGFloat((hex >> 8) & 0xFF) / 255,
            blue: CGFloat(hex & 0xFF) / 255, alpha: alpha)
}

func linear(_ context: CGContext, _ colors: [CGColor], from: CGPoint, to: CGPoint) {
    let gradient = CGGradient(colorsSpace: CGColorSpace(name: CGColorSpace.sRGB), colors: colors as CFArray, locations: nil)!
    context.drawLinearGradient(gradient, start: from, end: to, options: [.drawsBeforeStartLocation, .drawsAfterEndLocation])
}

/// A rounded rectangle with continuous corners, close to the shape macOS gives its icons.
func squircle(_ rect: CGRect, radius: CGFloat) -> CGPath {
    let path = CGMutablePath()
    let r = radius, k: CGFloat = 1.28   // stretches the curve over more of the side, as a continuous corner does
    let (x0, y0, x1, y1) = (rect.minX, rect.minY, rect.maxX, rect.maxY)
    path.move(to: CGPoint(x: x0 + r * k, y: y0))
    path.addLine(to: CGPoint(x: x1 - r * k, y: y0))
    path.addCurve(to: CGPoint(x: x1, y: y0 + r * k), control1: CGPoint(x: x1 - r * 0.25, y: y0), control2: CGPoint(x: x1, y: y0 + r * 0.25))
    path.addLine(to: CGPoint(x: x1, y: y1 - r * k))
    path.addCurve(to: CGPoint(x: x1 - r * k, y: y1), control1: CGPoint(x: x1, y: y1 - r * 0.25), control2: CGPoint(x: x1 - r * 0.25, y: y1))
    path.addLine(to: CGPoint(x: x0 + r * k, y: y1))
    path.addCurve(to: CGPoint(x: x0, y: y1 - r * k), control1: CGPoint(x: x0 + r * 0.25, y: y1), control2: CGPoint(x: x0, y: y1 - r * 0.25))
    path.addLine(to: CGPoint(x: x0, y: y0 + r * k))
    path.addCurve(to: CGPoint(x: x0 + r * k, y: y0), control1: CGPoint(x: x0, y: y0 + r * 0.25), control2: CGPoint(x: x0 + r * 0.25, y: y0))
    path.closeSubpath()
    return path
}

/// Draws the icon on a 1024-unit canvas, origin at the bottom left. With `fullBleed` the body fills the canvas, with
/// no corners, shadow or edge of its own, as iOS wants. With `maskable` the body's gradient fills the canvas too, and the
/// page and the stars shrink into the circle of 80% of the canvas that a maskable web app icon keeps whatever the mask.
func draw(_ c: CGContext, fullBleed: Bool = false, maskable: Bool = false) {
    let body = CGRect(x: 100, y: 100, width: 824, height: 824)
    let edgeless = fullBleed || maskable
    let shape = maskable ? CGPath(rect: body.insetBy(dx: -400, dy: -400), transform: nil)
        : fullBleed ? CGPath(rect: body, transform: nil) : squircle(body, radius: 185)
    if fullBleed {
        c.scaleBy(x: 1024 / body.width, y: 1024 / body.height)
        c.translateBy(x: -body.minX, y: -body.minY)
    }
    if maskable {
        c.translateBy(x: 512, y: 512)
        c.scaleBy(x: 0.86, y: 0.86)
        c.translateBy(x: -512, y: -512)
    }

    // Shadow under the body.
    if !edgeless {
    c.saveGState()
    c.setShadow(offset: CGSize(width: 0, height: -14), blur: 30, color: color(0x000000, 0.32))
    c.addPath(shape)
    c.setFillColor(color(0x0B4F94))
    c.fillPath()
    c.restoreGState()
    }

    // Body: a deep blue gradient, lighter at the top, with a soft highlight.
    c.saveGState()
    c.addPath(shape)
    c.clip()
    linear(c, [color(0x2F95EE), color(0x0A5BB0), color(0x07386F)], from: CGPoint(x: 512, y: 924), to: CGPoint(x: 512, y: 100))
    // The highlight is an ellipse cut by the body; past the body's edges, as in the maskable icon, it would show its
    // own edge, so there it spans the canvas.
    if !maskable {
        c.addEllipse(in: CGRect(x: -80, y: 560, width: 1184, height: 620))
        c.clip()
    }
    linear(c, [color(0xFFFFFF, 0.18), color(0xFFFFFF, 0.0)], from: CGPoint(x: 512, y: 1000), to: CGPoint(x: 512, y: 620))
    c.restoreGState()

    // Inner edge, a hairline of light around the body.
    if !edgeless {
    c.saveGState()
    c.addPath(squircle(body.insetBy(dx: 3, dy: 3), radius: 182))
    c.setStrokeColor(color(0xFFFFFF, 0.16))
    c.setLineWidth(6)
    c.strokePath()
    c.restoreGState()
    }

    // The page, with its top right corner folded down.
    let page = CGRect(x: 262, y: 196, width: 470, height: 600)
    let fold: CGFloat = 132
    let corner: CGFloat = 34
    let pagePath = CGMutablePath()
    pagePath.move(to: CGPoint(x: page.minX + corner, y: page.minY))
    pagePath.addLine(to: CGPoint(x: page.maxX - corner, y: page.minY))
    pagePath.addQuadCurve(to: CGPoint(x: page.maxX, y: page.minY + corner), control: CGPoint(x: page.maxX, y: page.minY))
    pagePath.addLine(to: CGPoint(x: page.maxX, y: page.maxY - fold))
    pagePath.addLine(to: CGPoint(x: page.maxX - fold, y: page.maxY))
    pagePath.addLine(to: CGPoint(x: page.minX + corner, y: page.maxY))
    pagePath.addQuadCurve(to: CGPoint(x: page.minX, y: page.maxY - corner), control: CGPoint(x: page.minX, y: page.maxY))
    pagePath.addLine(to: CGPoint(x: page.minX, y: page.minY + corner))
    pagePath.addQuadCurve(to: CGPoint(x: page.minX + corner, y: page.minY), control: CGPoint(x: page.minX, y: page.minY))
    pagePath.closeSubpath()

    c.saveGState()
    c.setShadow(offset: CGSize(width: 0, height: -18), blur: 36, color: color(0x02172F, 0.45))
    c.addPath(pagePath)
    c.setFillColor(color(0xFFFFFF))
    c.fillPath()
    c.restoreGState()
    c.saveGState()
    c.addPath(pagePath)
    c.clip()
    linear(c, [color(0xFFFFFF), color(0xE6EEF7)], from: CGPoint(x: 512, y: page.maxY), to: CGPoint(x: 512, y: page.minY))
    c.restoreGState()

    // The folded flap.
    let flap = CGMutablePath()
    flap.move(to: CGPoint(x: page.maxX - fold, y: page.maxY))
    flap.addLine(to: CGPoint(x: page.maxX - fold + 10, y: page.maxY - fold + 18))
    flap.addQuadCurve(to: CGPoint(x: page.maxX - fold + 28, y: page.maxY - fold), control: CGPoint(x: page.maxX - fold + 12, y: page.maxY - fold))
    flap.addLine(to: CGPoint(x: page.maxX, y: page.maxY - fold))
    flap.closeSubpath()
    c.saveGState()
    c.setShadow(offset: CGSize(width: -6, height: -6), blur: 14, color: color(0x02172F, 0.25))
    c.addPath(flap)
    c.setFillColor(color(0xC9D8EA))
    c.fillPath()
    c.restoreGState()

    // Two lines of text above the mark.
    c.setFillColor(color(0xB8C7D9))
    for (y, width) in [(CGFloat(640), CGFloat(210)), (CGFloat(590), CGFloat(300))] {
        c.addPath(CGPath(roundedRect: CGRect(x: page.minX + 64, y: y, width: width, height: 26), cornerWidth: 13, cornerHeight: 13, transform: nil))
        c.fillPath()
    }

    // The Markdown mark: an M and a down arrow.
    let ink = color(0x0A5BB0)
    c.setStrokeColor(ink)
    c.setLineWidth(46)
    c.setLineCap(.round)
    c.setLineJoin(.round)
    let base: CGFloat = 300, top: CGFloat = 480
    let m = CGMutablePath()
    m.move(to: CGPoint(x: 330, y: base))
    m.addLine(to: CGPoint(x: 330, y: top))
    m.addLine(to: CGPoint(x: 410, y: 390))
    m.addLine(to: CGPoint(x: 490, y: top))
    m.addLine(to: CGPoint(x: 490, y: base))
    c.addPath(m)
    c.strokePath()
    let arrow = CGMutablePath()
    arrow.move(to: CGPoint(x: 615, y: top))
    arrow.addLine(to: CGPoint(x: 615, y: base + 10))
    c.addPath(arrow)
    c.strokePath()
    c.setFillColor(ink)
    let head = CGMutablePath()
    head.move(to: CGPoint(x: 545, y: 372))
    head.addLine(to: CGPoint(x: 685, y: 372))
    head.addLine(to: CGPoint(x: 615, y: base - 22))
    head.closeSubpath()
    c.addPath(head)
    c.setLineWidth(18)
    c.setStrokeColor(ink)
    c.drawPath(using: .fillStroke)

    // The star for the AI, over the page's top right.
    func star(center: CGPoint, radius: CGFloat) -> CGPath {
        let p = CGMutablePath()
        let inner = radius * 0.2
        p.move(to: CGPoint(x: center.x, y: center.y + radius))
        p.addQuadCurve(to: CGPoint(x: center.x + radius, y: center.y), control: CGPoint(x: center.x + inner, y: center.y + inner))
        p.addQuadCurve(to: CGPoint(x: center.x, y: center.y - radius), control: CGPoint(x: center.x + inner, y: center.y - inner))
        p.addQuadCurve(to: CGPoint(x: center.x - radius, y: center.y), control: CGPoint(x: center.x - inner, y: center.y - inner))
        p.addQuadCurve(to: CGPoint(x: center.x, y: center.y + radius), control: CGPoint(x: center.x - inner, y: center.y + inner))
        p.closeSubpath()
        return p
    }
    for (center, radius) in [(CGPoint(x: 752, y: 770), CGFloat(118)), (CGPoint(x: 640, y: 858), CGFloat(44))] {
        let s = star(center: center, radius: radius)
        c.saveGState()
        c.setShadow(offset: CGSize(width: 0, height: -6), blur: 16, color: color(0x3A2200, 0.35))
        c.addPath(s)
        c.setFillColor(color(0xFFC53D))
        c.fillPath()
        c.restoreGState()
        c.saveGState()
        c.addPath(s)
        c.clip()
        linear(c, [color(0xFFF1B8), color(0xFFC53D), color(0xF59E0B)],
               from: CGPoint(x: center.x - radius, y: center.y + radius), to: CGPoint(x: center.x + radius, y: center.y - radius))
        c.restoreGState()
    }
}

func png(_ pixels: Int) -> Data {
    let rep = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: pixels, pixelsHigh: pixels, bitsPerSample: 8,
                               samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB,
                               bytesPerRow: 0, bitsPerPixel: 32)!
    let context = NSGraphicsContext(bitmapImageRep: rep)!
    let c = context.cgContext
    c.interpolationQuality = .high
    c.setShouldAntialias(true)
    c.scaleBy(x: CGFloat(pixels) / 1024, y: CGFloat(pixels) / 1024)
    draw(c)
    context.flushGraphics()
    return rep.representation(using: .png, properties: [:])!
}

/// The iOS icon: full bleed, and with no alpha channel, as the App Store takes no transparency in it. With `maskable`,
/// the web app's maskable icon, which has no transparency either.
func iOSPng(_ pixels: Int, maskable: Bool = false) -> Data {
    let c = CGContext(data: nil, width: pixels, height: pixels, bitsPerComponent: 8, bytesPerRow: 0,
                      space: CGColorSpaceCreateDeviceRGB(), bitmapInfo: CGImageAlphaInfo.noneSkipLast.rawValue)!
    c.interpolationQuality = .high
    c.setShouldAntialias(true)
    c.scaleBy(x: CGFloat(pixels) / 1024, y: CGFloat(pixels) / 1024)
    draw(c, fullBleed: !maskable, maskable: maskable)
    return NSBitmapImageRep(cgImage: c.makeImage()!).representation(using: .png, properties: [:])!
}

let iconsetSizes: [(String, Int)] = [
    ("icon_16x16.png", 16), ("icon_16x16@2x.png", 32), ("icon_32x32.png", 32), ("icon_32x32@2x.png", 64),
    ("icon_128x128.png", 128), ("icon_128x128@2x.png", 256), ("icon_256x256.png", 256), ("icon_256x256@2x.png", 512),
    ("icon_512x512.png", 512), ("icon_512x512@2x.png", 1024),
]
for (name, pixels) in iconsetSizes {
    try png(pixels).write(to: iconset.appendingPathComponent(name))
}
try png(1024).write(to: output.appendingPathComponent("AppIcon.png"))
try iOSPng(1024).write(to: output.appendingPathComponent("AppIcon-iOS.png"))

// The web app's icons: the icon as on the desktop, a maskable one for the platforms that cut their own shape, and the
// full-bleed one for iOS and iPadOS, which round its corners and would fill transparent ones with black.
let web = output.appendingPathComponent("web")
try FileManager.default.createDirectory(at: web, withIntermediateDirectories: true)
try png(192).write(to: web.appendingPathComponent("icon-192.png"))
try png(512).write(to: web.appendingPathComponent("icon-512.png"))
try iOSPng(512, maskable: true).write(to: web.appendingPathComponent("icon-maskable-512.png"))
try iOSPng(180).write(to: web.appendingPathComponent("apple-touch-icon.png"))

// A Windows icon holding PNG images, as Windows Vista and later read them.
let icoSizes = [16, 24, 32, 48, 64, 128, 256]
let images = icoSizes.map { png($0) }
var ico = Data()
func le16(_ v: Int) { var x = UInt16(v).littleEndian; ico.append(Data(bytes: &x, count: 2)) }
func le32(_ v: Int) { var x = UInt32(v).littleEndian; ico.append(Data(bytes: &x, count: 4)) }
le16(0); le16(1); le16(icoSizes.count)
var offset = 6 + 16 * icoSizes.count
for (size, image) in zip(icoSizes, images) {
    ico.append(UInt8(size >= 256 ? 0 : size)); ico.append(UInt8(size >= 256 ? 0 : size))
    ico.append(0); ico.append(0)
    le16(1); le16(32); le32(image.count); le32(offset)
    offset += image.count
}
for image in images { ico.append(image) }
try ico.write(to: output.appendingPathComponent("AppIcon.ico"))
