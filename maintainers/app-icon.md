# App icon

`tools/icon/build-icon.swift` draws the Polhem MD icon and writes the files in `src/PolhemMd/Assets/`. It runs on macOS with the
Swift that comes with Xcode or its command line tools:

```bash
swift tools/icon/build-icon.swift /tmp/polhem-md-icon
iconutil -c icns /tmp/polhem-md-icon/AppIcon.iconset -o src/PolhemMd/Assets/AppIcon.icns
cp /tmp/polhem-md-icon/AppIcon.ico src/PolhemMd/Assets/AppIcon.ico
sips -z 512 512 /tmp/polhem-md-icon/AppIcon.png --out src/PolhemMd.UI/Assets/AppIcon.png
cp /tmp/polhem-md-icon/AppIcon-iOS.png src/PolhemMd.iOS/Assets.xcassets/AppIcon.appiconset/AppIcon.png
```

- `AppIcon.icns` is the macOS bundle icon, `AppIcon.ico` the Windows executable icon, and `AppIcon.png` the window
  icon and the picture in About.
- `AppIcon-iOS.png` is the iPhone and iPad icon: the same drawing over the whole square, with no shadow and no
  transparency, because iOS rounds the corners itself.
- Change the drawing in the script and run these again, rather than editing the image files.
