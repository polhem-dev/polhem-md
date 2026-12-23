# iOS build

`src/PolhemMd.iOS` runs the single-view UI of `PolhemMd.UI` on iPhone and iPad: `SingleViewApp` sets `MainView` as the
whole screen. The project is not in `PolhemMd.slnx`, so the tests and the desktop builds run on Linux and Windows
without the iOS workload. The `ios` job of `.github/workflows/build-ci.yml` builds it on macOS: on every push to `main`,
and in a pull request when a changed file can affect this build, which the `changes` job of that workflow decides. A
project outside `src/`, or a file elsewhere, that the iOS head comes to depend on has to be added there.

## Build and run in the simulator

Install the workload once, with the .NET SDK the repository builds with:

```bash
sudo dotnet workload install ios
```

The workload asks for one Xcode version and says which when the build fails with another; select that Xcode with
`DEVELOPER_DIR` for the build instead of switching the machine's default. After a change of SDK, workload or Xcode,
remove `bin/` and `obj/` of the project before the next build.

```bash
dotnet build src/PolhemMd.iOS/PolhemMd.iOS.csproj -p:RuntimeIdentifier=iossimulator-arm64
```

Then install and launch the app with `-t:Run`, naming the simulator by its UDID (`xcrun simctl list devices`):

```bash
dotnet build src/PolhemMd.iOS/PolhemMd.iOS.csproj -t:Run -p:RuntimeIdentifier=iossimulator-arm64 -p:_DeviceName=:v2:udid=<UDID>
```

## Where the app keeps its data

- Settings, and the chats, drafts and backups beside them, are written to `Library/Application Support/Polhem MD/` in
  the app container (`xcrun simctl get_app_container <UDID> dev.polhem.md data`). `IosApp` names that folder because
  .NET's application data folder on iOS lies under `Documents`, which the Files app shows once an app shares its
  documents.
- Credentials are kept in the iOS Keychain by `KeychainCredentialStore`, the same class the macOS app uses. The app
  declares no `keychain-access-groups` entitlement, so its items go to its default access group, its application
  identifier, and no other app reads them.
- The app reads and writes documents by path, and iOS allows that for a file or folder picked in the Files app only
  while the app holds its security-scoped access. `IosFolderBookmarks` resolves the picked item's bookmark, which starts
  that access and keeps it while the app runs, and the recent list keeps the bookmark so the file opens again after a
  restart.
- iOS reports no changes to files, so a document is not reloaded when another app changes it.

## Apple's on-device model

Polhem.AI.Apple carries its native bridge as a framework for iOS devices and the simulator, which the build embeds in
the app's `Frameworks` folder. `AppleModelSupport` offers the Apple Intelligence template on iOS as on macOS, and
`AppleModelMessages` words its notes for an iPhone or iPad there (`*_iOS` strings).

To try it in the simulator, use one with the iOS 27 runtime on a Mac where Apple Intelligence is turned on. On the
iOS 26.5 simulator runtime the model reports itself available, but every answer fails inside Apple's framework; a
plain Swift program fails the same way there, so it is not the app.

## Google Drive

The app signs in to Google with its own OAuth client of type iOS, `DriveApp.IosClientId` in the Polhem MD project of
Google Cloud, registered for the bundle ID `dev.polhem.md`. An iOS client has no secret: `AppDriveSignIn` opens the
authorization page in an `ASWebAuthenticationSession` (`WebAuthentication`) and Google sends the user back to the
client ID's reversed form as a URI scheme, which the session catches without an entry in `Info.plist`. The Drive
picker opens in the same session; a folder is picked with a long press.

## App Store build

`tools/package/package-ios.sh` builds the app for devices and packs the `.ipa` that App Store Connect takes. As for the
Mac App Store build (`mac-app-store.md`), the signing comes from the environment, and the script's header names what
it reads: an Apple Distribution certificate in the keychain and an App Store provisioning profile for
`dev.polhem.md`. A development certificate with a development profile builds an `.ipa` to install on a device of the
team instead.

```bash
IOS_APP_IDENTITY="Apple Distribution: …" IOS_PROVISIONING_PROFILE=~/Downloads/….mobileprovision \
  tools/package/package-ios.sh 0.6.0 artifacts
```

`codesign -d --entitlements :- Payload/PolhemMd.iOS.app`, run in the unzipped `.ipa`, lists what the app was signed
with: the profile's application identifier, `get-task-allow` false, and the app's own keychain group.

Upload the `.ipa` with Apple's Transporter app. The app shares its App Store Connect record and bundle ID with the Mac
app, so iOS is a second platform of the same record, and the privacy labels are the same for both.

## Fonts

The head adds Inter with `WithInterFont()`. Text in Chinese, Japanese and Korean falls back to the system fonts of
iOS, so no CJK font is embedded.

## App icon

`tools/icon/build-icon.swift` also writes `AppIcon-iOS.png`, the full-bleed 1024-pixel icon without transparency that
the App Store asks for; iOS rounds the corners itself. `app-icon.md` shows where it goes.
