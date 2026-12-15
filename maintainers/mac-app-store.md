# Mac App Store build

The Mac App Store build is the same app as the macOS download, in the App Sandbox. `tools/package/macos-app.sh` lays
out `Polhem MD.app` for both; `tools/package/package.sh` signs the download with a Developer ID and has it notarized,
and `tools/package/package-appstore.sh` signs the store build and packs the `.pkg` that App Store Connect takes. The
script's header names the certificates and the provisioning profile it reads from the environment.

## What differs from the download

- **Entitlements.** `tools/package/entitlements-appstore.plist` adds the App Sandbox, and what the app needs inside
  it, to the entitlements of `tools/package/entitlements.plist`. Each entry says what it is for. An entitlement the
  app does not use is a question in App Review, so add one only with the feature that needs it.
- **No update check.** The store updates the app, and App Review does not allow an app from the store to look for its
  own updates. The build passes `PolhemMdDistribution=MacAppStore`, and `AppDistribution` leaves out the daily check,
  the Check for Updates menu item and its setting.
- **Apple silicon only.** A universal app would need every native library and the single-file executable merged from
  two builds; the on-device Apple model runs only on Apple silicon anyway.

Everything else behaves as in the download. Where the sandbox keeps the app from something the download does, the app
asks the user for it instead of doing without:

- A file opened by itself (from Finder, Open Recent or the file picker) can be read and written, but not its folder.
  Saving writes into the file instead of through a temporary file beside it (`DocumentFile.Write`), and the images
  and linked files beside it wait until the user allows the folder (`FolderAccess`).
- Folders the user picked, as a workspace or to allow, are kept as security-scoped bookmarks (`FolderBookmarks`), so a
  later run can read them again without asking.
- The sandboxed app keeps its settings in its container, `~/Library/Containers/dev.polhem.md`, not where the download
  keeps them. The two builds share the login keychain, but each asks the user once before it reads an item the other
  made, as macOS does for an app signed differently.

## Trying the store build on this Mac

An Apple Development certificate is enough to try the sandbox; no provisioning profile is needed for that:

```bash
MAS_APP_IDENTITY="Apple Development: …" tools/package/package-appstore.sh 0.5.0 artifacts
open "artifacts/Polhem MD.app"
```

`codesign -d --entitlements - "artifacts/Polhem MD.app"` lists the entitlements it was signed with. Check at least:
opening and saving a file on its own, a folder in the explorer before and after quitting the app, images beside a
document opened on its own, GitHub, Google Drive sign-in, a model with an API key, and a model on `localhost`.

## Uploading

With the Mac App Store certificates, the provisioning profile and `POLHEM_MD_GOOGLE_CLIENT_SECRET` in the
environment, the script writes `PolhemMD-<version>-appstore.pkg`. The release workflow passes that secret to the
download from an Actions secret; a local store build needs it set by hand, and the script stops without it. A build
without it has no Google Drive, so the `network.server` entitlement has nothing behind it, and App Review rejected
0.5.1 for that. Before uploading, check in a build signed with an Apple Development certificate that Settings >
Connections > Google Drive does not say "Not available".

Google shows a client's secret only when it is made. To build where the secret is not at hand, add another secret to
the Desktop client in Google Cloud; the one the release workflow uses keeps working.

Upload the `.pkg` with Apple's Transporter app, or with `xcrun altool --upload-app --type macos`. The version page in
App Store Connect must name the same version as the build's `CFBundleShortVersionString`, which is the project
version. App Review reads why the app needs `network.server` in the version's App Sandbox Information and in the notes
for App Review; keep both when making a new version.
