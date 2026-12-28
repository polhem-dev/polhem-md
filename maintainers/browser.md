# Browser build

`src/PolhemMd.Browser` runs `PolhemMd.UI` in the browser: Avalonia.Browser draws it on a canvas, on WebAssembly, and
`dotnet publish` writes it out as static files, trimmed, that any web server can serve. The only server
of ours it uses is the one that signs it in to GitHub ([auth-service.md](auth-service.md)).

A window at least 900 px wide when the app starts gets the desktop layout (`WorkbenchView`), with dialogs, the settings
and the repository picker as cards over the page; a narrower one gets the single-view UI (`MainView`). The layout does
not change when the window is resized afterwards; reload the page to pick again
([#255](https://github.com/polhem-dev/polhem-md/issues/255)). The project is not in `PolhemMd.slnx`, because it needs the `wasm-tools` workload; the `browser`
job of `.github/workflows/build-ci.yml` publishes it on Linux.

The work to bring the whole app to the browser is tracked in [#197](https://github.com/polhem-dev/polhem-md/issues/197).

## Build and run

Install the workload once, with the .NET SDK the repository builds with:

```bash
sudo dotnet workload install wasm-tools
```

Publish the app, then serve the `wwwroot` folder of the output with any static server:

```bash
dotnet publish src/PolhemMd.Browser/PolhemMd.Browser.csproj --configuration Release --output artifacts/web
```

```bash
python3 -m http.server 8080 --bind 127.0.0.1 --directory artifacts/web/wwwroot
```

The app does not start from a `file:` address: the runtime downloads its files with `fetch`.

## Deployment

`.github/workflows/pages.yml` publishes the app with the download site, at <https://md.polhem.dev/app/>
([#247](https://github.com/polhem-dev/polhem-md/issues/247)). It builds the app from the latest release's tag, not from
`main`, so the site never runs unreleased code; until a release has the browser head, the site has no `/app/`. A
release rebuilds it: `release.yml` starts `pages.yml`, and a release published by hand raises its `release` event.

- The app's own files use relative addresses, so it runs under any path. The Google OAuth client's redirect address is
  the one under `/app/`.
- The build embeds the Drive picker key from the `DRIVE_PICKER_API_KEY` repository variable.
- To try the deployed layout, serve a folder that holds the `wwwroot` output as `app/`.
- The home pages link to the app between `<!-- web-app -->` markers
  ([#288](https://github.com/polhem-dev/polhem-md/issues/288)). When the latest release has no browser head,
  `tools/site/remove-web-app.py` takes those links out of the built site, so no page points at a missing `/app/`.

## Installing and starting offline

The page is a Progressive Web App ([#297](https://github.com/polhem-dev/polhem-md/issues/297)): browsers offer to
install it, and an installed app opens in a window of its own and starts without the network.

- `wwwroot/manifest.webmanifest` names the app and lists its icons, which `tools/icon/build-icon.swift` draws (see
  [app-icon.md](app-icon.md)). `index.html` links it, with the Apple touch icon and the theme colours.
- `wwwroot/sw.js`, the service worker, caches the app's files as the page fetches them. Files whose name carries a
  content hash (under `_framework/`), the fonts and the icons come from the cache first; the page, `main.js`,
  `_framework/dotnet.js` and every other file come from the network first, and from the cache only when the network
  fails. So the app always starts the release deployed last, and a release that comes out while it is open is taken at
  its next start. Requests to other sites are left to the browser. GitHub Pages lets the browser keep a file ten
  minutes, so the worker fetches those files with `cache: 'no-cache'`, and `main.js` registers it with
  `updateViaCache: 'none'`: both ask the server before using the HTTP cache (polhem-dev/polhem-md#331).
- The cache is named after the version, which the build writes into `wwwroot/sw-version.js` (target
  `WriteServiceWorkerVersion`, git ignores the file). A new release changes that file, so the browser installs the
  worker again, and the worker deletes the old release's cache.
- The page loads most of its files before the worker controls it, so `main.js` sends the worker the addresses the page
  loaded, and sends them again when a new release's worker asks.
- One service worker controls a scope, so Avalonia's own (`RegisterAvaloniaServiceWorker`, a save picker fallback)
  stays off.
- The built-in browser pane of some tools cannot register a service worker; try it in Chrome, Edge or Safari. To start
  again from nothing, unregister the worker and clear the site's storage in the browser's developer tools.

## What differs from the other front ends

- **Fonts.** A canvas cannot reach the system's fonts, so the page serves its own fonts for Chinese, Japanese and Korean
  text ([#246](https://github.com/polhem-dev/polhem-md/issues/246)). The build downloads the Traditional Chinese,
  Simplified Chinese and Japanese subsets of Noto Sans CJK into `wwwroot/fonts/`, which git ignores, and checks each
  file's SHA-256 (target `DownloadCjkFonts` in the project file). They are the static Regular weight: a variable font is
  drawn at its default instance, which for Noto Sans CJK is the thinnest. `Program.cs` downloads the interface
  language's subset before the app starts (English takes the Traditional Chinese one), and `DownloadedFonts` adds
  another when the user switches language, before the interface changes: text laid out before its font arrives keeps
  its boxes (polhem-dev/polhem-md#323). Each subset sits in a font collection of its own, because a collection
  remembers a family it did not have when it was first asked, while a collection added later is found. Korean, and the
  characters the loaded subset lacks, show as boxes, except in the language list: it names each language in its own
  script, so `Assets/LanguageNames/` carries subsets of a few kilobytes with only those names, the last CJK fallbacks
  (polhem-dev/polhem-md#328). `tools/fonts/make-language-name-fonts.sh` makes them, and `LanguageNameFontsTests`
  fails when a name in `Loc.Languages` has a character they lack. The sizes a user downloads once, compressed with Brotli: about
  4.2 MB for Traditional Chinese, 6.1 MB for Simplified Chinese and 3.4 MB for Japanese.
- **Emoji.** For the same reason the page serves Noto Color Emoji, in its COLRv1 form
  ([#293](https://github.com/polhem-dev/polhem-md/issues/293)); without it a keycap such as `1️⃣` shows as `1` and a
  stray glyph. The build downloads it from a fixed commit of `googlefonts/noto-emoji` and checks its SHA-256 (target
  `DownloadEmojiFont`), and adds `.ttf` to the files it compresses. `Program.cs` starts downloading it once the app has
  started, about 2.4 MB with Brotli, and it is the last font fallback, after the CJK families, because it also has digits.
  Text laid out before it arrives keeps its boxes until it is laid out again.
- **Font downloads in the workflows.** MSBuild's `DownloadFile` gives up at the first HTTP error such as 429 or 503, so
  `build-ci.yml` and `pages.yml` run `tools/fonts/download-fonts.sh` before they publish. It runs the project's own
  download targets again until every file has arrived.
- **Input methods.** While an input method composes, the browser still sends `keydown` for each key, and Avalonia.Browser
  types the key of an unhandled `keydown` as text. `wwwroot/main.js` stops those events (`isComposing`, or key code
  229) before Avalonia sees them; the composed text still arrives when the composition ends.
- **Emoji picker.** Ctrl+Cmd+Space opens the macOS emoji picker as the default action of its `keydown`, which
  Avalonia.Browser prevents for a key it reports as handled, so `main.js` keeps that key from Avalonia. While no input
  method composes, the picker inserts its emoji with a `beforeinput` of `insertText`, whose text Avalonia.Browser does
  not pass on; `main.js` hands text inserted with no key press of its own to Avalonia as the end of a composition
  ([#344](https://github.com/polhem-dev/polhem-md/issues/344)).
- **Languages.** The runtime loads only the resources of the browser's language unless asked for all, which `main.js`
  does, so the language can be changed while the app runs. The page's `lang` follows the interface language:
  `Program.cs` sets it at start and again when the user switches language.
- **JSON.** A trimmed build turns off reflection-based JSON, so every type serialized needs a source-generated context:
  `SettingsJsonContext` and the others for the app's data, `ToolJsonContext` for the arguments of the AI tools.
- **HTTP.** There is no `SocketsHttpHandler`; requests go through the browser's `fetch`, which follows redirects itself and
  is bound by the browser's cross-origin rules.
- **Images.** An image shows only when its server lets another site's page read it. GitHub's workflow status badges
  do not, so `BrowserApp` sets `ReadsImagesAsWebPage` and the app reads them from Shields.io, at the address
  `WorkflowBadge` gives, labeled with the workflow file's name
  ([#351](https://github.com/polhem-dev/polhem-md/issues/351)). The request to Shields.io follows the rules for images
  from other sites, and the bar that holds them back names `img.shields.io`.
- **AI.** The hosted services in the model templates answer a web page's requests. Anthropic's does only with the
  `anthropic-dangerous-direct-browser-access` header, which `ChatClientFactory` sends to it
  ([#244](https://github.com/polhem-dev/polhem-md/issues/244)). A local server answers only once it allows the page's
  origin, which the Models page says how to do for Ollama and LM Studio. Apple's on-device model is not offered.
- **Signing in to GitHub and Google.** The device flow's endpoints on `github.com` refuse cross-origin requests, and
  Google's Web application client refuses a code exchange without its secret, which a page cannot keep, so the page signs
  in to both through the service in `services/auth` ([#375](https://github.com/polhem-dev/polhem-md/issues/375),
  [auth-service.md](auth-service.md)). `WebSignIn` opens it in a popup that returns to the callback page of
  `Polhem.OAuth2.Wasm`, keeps the access token in memory, and keeps only a mark that the user is connected in
  `localStorage`, so the start asks the service nothing. `postToAuthService` in `main.js` sends the requests of each
  sign-in one at a time across the browser's tabs. A page served from this computer uses the service at
  `http://localhost:8787`, which `npm run dev` runs. `GitHubWebSession` and `DriveWebSession` are what the rest of the app
  sees. `api.github.com` and the Drive API take cross-origin requests, so everything else goes there directly.
- **Google Drive.** `DriveWebSession` also keeps the account's email address in `localStorage`, unless the user does not
  let keys be kept: an account without a sign-in is one to reconnect. Files are picked with Google Picker on the same page
  (`pickFromDrive` in `main.js`), with no popup while the service has the sign-in. WebKit (Safari,
  and every browser on iOS) keeps Google's cookies from the picker on the page, so `picksInPopup` in `main.js` has it show in
  the popup of the sign-in there, after Google's consent page each time
  ([#400](https://github.com/polhem-dev/polhem-md/issues/400)). The build takes the Picker's browser
  key from the `DRIVE_PICKER_API_KEY` environment variable; a build without it connects but cannot pick
  ([#242](https://github.com/polhem-dev/polhem-md/issues/242)). Testing the Picker locally needs an origin its key allows,
  which `https://localhost:5443` is.
- **Data.** The app's data folder (settings, recent files, drafts, chat history) lives in the runtime's in-memory file
  system. `Program.cs` puts it back from IndexedDB before the app starts, and `FolderMirror` copies what changed back
  every second, so the code that writes those files is the same as on the desktop. The last second of changes before
  the tab closes can be lost.
- **Keys.** Keys go to `localStorage` through `SiteCredentialStore`, as plain text, which is all a browser offers. The
  Models page lets the user turn that off; the keys then stay in memory for the tab only, and the sign-ins end with the
  browser session.
- **Files.** A picked file has no path; it is read and written through Avalonia's storage item (`StorageItemFile`). With
  the File System Access API (Chromium browsers) saving writes the file in place. Without it (Safari, Firefox)
  Avalonia.Browser downloads a new file instead, so `main.js` tells the app (`canSaveInPlace`), such a document is
  never auto-saved, Save asks where to download, and the status bar says so
  ([#241](https://github.com/polhem-dev/polhem-md/issues/241)).
- **No menu bar.** The wide layout's toolbar has a More actions button (`MoreActionsButton`) for what only the desktop's
  menu bar holds: Open Recent, the Drive file and folder commands, Find, Replace, Find in Folder, the formatting bar and
  the split preview. `WorkbenchView` binds the menu's keys, except Cmd+N, Cmd+W and Cmd+T, which the browser keeps
  ([#342](https://github.com/polhem-dev/polhem-md/issues/342)).
- **Loading.** Until the app draws, `index.html` shows a loading screen in the scheme's colors, with the runtime's files
  arriving as progress; `splash.js` says the app couldn't start when `main.js`, the runtime or the app fails first, in the
  browser's language as the app's settings are not read yet. `BrowserApp` takes the screen away after its first view
  ([#303](https://github.com/polhem-dev/polhem-md/issues/303)).
- **Leaving.** A tab closes without the app's own question about changes, so `main.js` asks the browser's "Leave site?"
  question while `BrowserApp.HasChangesToLose` says a document has changes nothing writes or keeps
  ([#302](https://github.com/polhem-dev/polhem-md/issues/302)). A new document, and a picked file whose handle a reload
  takes away, keep their text in the data folder as it is typed (`UnsavedTextStore`), and come back in the next run with a
  bar to save or discard it ([#304](https://github.com/polhem-dev/polhem-md/issues/304)); only auto-save's last second
  is then at risk.
- **Left out.** The assistant does not read web pages: most sites refuse another site's `fetch`, so `BrowserApp` turns
  off `ReadsWebPages` and the model is told it cannot. Apple's on-device model is not offered, because
  `AppleModelSupport` needs macOS or iOS. A single instance, the default app and the update check belong to the desktop
  front end; no app started by `SingleViewApp` offers update checks
  ([#245](https://github.com/polhem-dev/polhem-md/issues/245)).
- **Export.** With no menu bar, the toolbar has an export button for HTML and PDF. The exported file is written through
  the picked storage item, so a browser without the File System Access API downloads it.
