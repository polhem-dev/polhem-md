# App icon

`tools/icon/build-icon.swift` draws the Polhem MD icon and writes the files in `src/PolhemMd/Assets/`. It runs on macOS with the
Swift that comes with Xcode or its command line tools:

```bash
swift tools/icon/build-icon.swift /tmp/polhem-md-icon
iconutil -c icns /tmp/polhem-md-icon/AppIcon.iconset -o src/PolhemMd/Assets/AppIcon.icns
cp /tmp/polhem-md-icon/AppIcon.ico src/PolhemMd/Assets/AppIcon.ico
sips -z 512 512 /tmp/polhem-md-icon/AppIcon.png --out src/PolhemMd.UI/Assets/AppIcon.png
cp /tmp/polhem-md-icon/AppIcon-iOS.png src/PolhemMd.iOS/Assets.xcassets/AppIcon.appiconset/AppIcon.png
cp /tmp/polhem-md-icon/web/*.png src/PolhemMd.Browser/wwwroot/icons/
```

- `AppIcon.icns` is the macOS bundle icon, `AppIcon.ico` the Windows executable icon, and `AppIcon.png` the window
  icon and the picture in About.
- `AppIcon-iOS.png` is the iPhone and iPad icon: the same drawing over the whole square, with no shadow and no
  transparency, because iOS rounds the corners itself.
- `web/` holds the web app's icons, which its manifest lists
  ([#297](https://github.com/polhem-dev/polhem-md/issues/297)): `icon-192.png` and `icon-512.png` as on the desktop,
  `icon-maskable-512.png` with the gradient over the whole square and the page and stars inside the circle a mask
  keeps, and `apple-touch-icon.png`, the full-bleed drawing at 180 pixels for iOS and iPadOS.
- Change the drawing in the script and run these again, rather than editing the image files.
