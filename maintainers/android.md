# Android build

`src/PolhemMd.Android` runs the single-view UI of `PolhemMd.UI` on Android phones and tablets: `SingleViewApp` sets
`MainView` as the whole screen. As with the iOS head (`ios.md`), the project is not in `PolhemMd.slnx`, so the tests
and the desktop builds run without the Android workload. The `android` job of `.github/workflows/build-ci.yml` builds
it on Linux.

## Build and run in the emulator

Install the workload once, with the .NET SDK the repository builds with:

```bash
sudo dotnet workload install android
```

The build needs the Android SDK and JDK 17. Point `ANDROID_HOME` and `JAVA_HOME` at them when they are not where the
workload looks by default; with Homebrew's command-line tools and OpenJDK 17:

```bash
export ANDROID_HOME=/opt/homebrew/share/android-commandlinetools
export JAVA_HOME=/opt/homebrew/opt/openjdk@17/libexec/openjdk.jdk/Contents/Home
```

Start an emulator (`$ANDROID_HOME/emulator/emulator -list-avds` lists them; `avdmanager create avd` makes one from an
installed system image), wait until `adb shell getprop sys.boot_completed` prints `1`, then build, install and launch
the app with `-t:Run`:

```bash
dotnet build src/PolhemMd.Android/PolhemMd.Android.csproj -t:Run
```

`adb exec-out screencap -p > screen.png` takes a screenshot. A crash's managed exception is in
`adb logcat -d | grep -E "FATAL|JavaProxyThrowable"`.

## Where the app keeps its data

- Settings, and the chats, drafts and backups beside them, are written under .NET's application data folder, which on
  Android is in the app's private storage (`/data/data/dev.polhem.md/files`). Other apps cannot read it, and the
  manifest turns Android's backup of it off.
- Credentials (API keys, the GitHub and Google Drive tokens) are kept by `AndroidKeystoreCredentialStore` in
  `no_backup/credentials.json`, each one encrypted with AES-GCM under a key the Android Keystore holds and never hands
  out. The account name is bound to its ciphertext, and an entry that no longer decrypts (the key was lost, or the file
  changed) reads as no secret. `no_backup/` is left out of Android's backups, so the file never reaches a device whose
  Keystore lacks the key.

## Files

- Files are picked in the system's picker, which reaches every document provider on the device (local storage,
  Downloads, cloud apps). A picked file comes as a content URI with no path, so the app reads and writes it through
  `StorageItemFile` (an `IStoredFile`) rather than by path. The browser's File System Access API hands files over the
  same way.
- Picking a file takes Android's persistable permission to it. The recent list keeps the file's bookmark (its URI),
  which opens it again after a restart. A file that can no longer be read leaves the list.
- A picked folder is a tree URI with no path either. `StorageItemFolder` (an `IStoredFolder`) lists it, and
  `StoredFolderListing` applies the rules `FolderScanner` uses for a folder on disk. The folder opens as a
  `StoredFolderWorkspace`, and its files open as stored files. The recent workspaces keep the folder's bookmark, and its
  permission covers the files in it, so files opened from the folder are not kept in the recent documents on their own.
- Not yet for such a folder: new files, images pasted beside a document, and searching the folder's text.

## Google Drive

- Google offers Android clients no OAuth redirect an app can catch (no custom URI schemes for new clients, no
  loopback), so the app does not sign in through Polhem.OAuth2 here. `AndroidDriveSignIn` asks Google Identity Services'
  `AuthorizationClient` (the `Xamarin.GooglePlayServices.Auth` package) for the `drive.file` scope, which returns the
  access token on the device. The device needs Google Play services and a Google account; with none, Google's own
  screens add one.
- Google matches the request to the Android OAuth client of the project by the package name, `dev.polhem.md`, and the
  SHA-1 of the signing certificate, so the app names no client ID. The client has the debug certificate of the
  maintainer's machine. Another machine's debug certificate, or the release certificate, has to be added to the
  project's Android clients before sign-in works with it; `keytool -list -v` on the keystore gives the SHA-1.
- There is no refresh token. `DriveSession` keeps `AndroidDriveSignIn.RefreshToken` in its place, and a refresh asks
  `AuthorizationClient` again, which returns a new token without showing anything while the user's grant stands. When
  Google needs the user again, the connection asks to reconnect.
- `AuthorizationClient` has no Drive picker, so `AndroidDrivePicker` opens Google Picker on the site's
  `drive-picker.html` in the browser (polhem-dev/polhem-md#263). The access token, what to pick and a one-time state go
  in the address's fragment, which the browser never sends to a server. The page returns the picked IDs with an
  `intent://` address that names the package and the `polhemmd://drive-picked` filter on `MainActivity`, which is
  `singleTask` so the address reaches the open activity through `OnNewIntent`. A state that does not match the waiting
  picker is ignored, and coming back to the app without that address ends the pick as cancelled.
- The page's Picker key is a browser key limited to the Picker API and `https://md.polhem.dev/*`. `pages.yml` writes it
  in from the repository variable `DRIVE_PICKER_API_KEY`. Google checks the key against the referrer, so the page sends
  its origin. Testing the page anywhere else needs that origin added to the key.

## Fonts

The head adds Inter with `WithInterFont()`. Text in Chinese, Japanese and Korean falls back to Android's Noto Sans
CJK, so no CJK font is embedded. That font is variable; Avalonia draws it at the weight the platform matched from
12.2.1 on (AvaloniaUI/Avalonia#22974), while 12.2.0 draws its regular weight as empty boxes.

Android's Noto Sans CJK is one font collection for Chinese, Japanese and Korean. A family list that names two of its
languages, such as `Noto Sans CJK TC, Noto Sans CJK SC`, made Avalonia 12.2.1 draw every CJK character in the app as
empty boxes or wrong glyphs (polhem-dev/polhem-md#252); with 12.2.2 the same list drew correctly in the emulator.
`AppFonts.CjkFamilies` gives Android only the language's own Noto Sans CJK name, which is all it needs: Android picks
the face by the text's culture.

Android lists Noto Sans CJK under languages rather than under a family name, so no family name finds it, and text in a
fallback font loses bold within a line (AvaloniaUI/Avalonia#18199). `AndroidCjkFonts` asks Android for the language's
face at each weight and keeps the faces in a font collection of the app's own, and `AppFonts.Cjk` and
`AppFonts.Document` name that family. The faces are Android's own, so nothing is copied into memory. When Android
answers with no such face, the names above are used instead.
