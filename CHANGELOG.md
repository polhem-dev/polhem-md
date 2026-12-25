# Changelog

**English** | [繁體中文](CHANGELOG.zh-TW.md)

## [0.11.2] - 2026-12-25

- **Picking from Google Drive works again in Safari after you restart it.** The web version's picker could stop at
  "Can't access your Google Account", because Safari blocks the cookies it needs. In Safari, and in every browser on an
  iPhone or iPad, you now pick in Google's own window, after allowing Polhem MD there each time. Other browsers are
  unchanged.
- For this way of picking, our sign-in service passes the IDs of what you picked on to the app and does not keep them.
  The privacy policy says so.

## [0.11.1] - 2026-12-24

- **Text you undid or discarded no longer comes back in the web version.** A draft the app had removed could still be
  read until the page was reloaded, so opening the file again could bring the old text back, or say wrongly that the
  file had changed on GitHub or Google Drive. A Google Drive file could then be saved with that text.
- Moving the pointer to the window's left edge no longer shows the hidden sidebar, which used to cover the table of
  contents. Pointing at the sidebar button still does.

## [0.11.0] - 2026-12-23

- **Google Drive stays connected in the web version.** It no longer asks you to connect again every hour, and it is
  still connected after you restart the browser. You connect as before, on Google's own page in a popup.
- If you use the web version with Google Drive now, connect once more. The token the last version kept in the browser is
  removed.
- The Google sign-in goes through the same small service as the GitHub one, which stores nothing; your files still go
  straight between the browser and Google. The privacy policy describes it.

## [0.10.0] - 2026-12-23

- **Connect GitHub with a button in the web version.** Connect GitHub opens GitHub in a window of its own, where you
  allow Polhem MD; there is no access token to create and paste any more. You stay connected across restarts, and
  Disconnect ends the sign-in at GitHub too.
- If you use the web version with GitHub now, connect once more. The token you pasted is removed from the browser; you
  can delete it in your GitHub settings.
- In the web version, the repositories listed are the ones Polhem MD is installed on at GitHub, as in the desktop app.
- The sign-in goes through a small service of ours, which stores nothing; your repositories and files still go straight
  between the browser and GitHub. The privacy policy describes it.

## [0.9.0] - 2026-12-17

- **Trust image sites.** A document from the web no longer asks about the same image sites every time it opens: the
  images bar has Always Load from These Sites beside Load Images, and Settings > General lists the trusted sites, where
  one can be added or removed.
- **Expand the selection** to the word, the sentence, the paragraph, the block, the section and the whole text with
  Ctrl+Shift+Cmd+→ (Shift+Alt+→), and shrink it back with ←; the Edit menu and the editor's context menu have both.
- The Settings window is tidier: fewer notes, and the same layout on every page.
- In the web version's narrow layout, the back button is drawn with the app's own arrow, like the other buttons in
  the bar.
- Avalonia 12.2.2, with its fixes for a crash on quitting on macOS, file dialogs opened from a popup, and popups that
  kept an old style.

## [0.8.2] - 2026-12-16

- The editor shows its formatting bar by default, so new users find it; View > Show or Hide Formatting Bar still hides
  it, and the choice is kept. Settings saved by an earlier version keep the bar as they had it.
- The editor's context menu has Cut, Copy, Paste and Select All.
- Copying works on Windows.
- Emoji in the table of contents are drawn as they are in the text.

## [0.8.1] - 2026-12-16

- A document window opens maximized, so its title bar is no longer out of reach on a screen smaller than the window.
  Leaving the maximized state keeps the whole window on the screen, and a minimized window comes back the way it was.
- The web version shows GitHub workflow status badges instead of their alternative text.

## [0.8.0] - 2026-12-15

- **Reading width.** Settings > General has a Reading width: Standard, Wide, about as wide as GitHub shows a file, or
  Full, the whole pane. The preview, the reader and an exported HTML page follow it.
- **The preview is laid out with GitHub's proportions**: larger headings, a rule under the first two levels, and a line
  of space between blocks. An exported HTML page looks the same.
- **More Actions in the web version.** In the wide layout, the toolbar's More Actions menu holds what the desktop app
  has in its menu bar: Open Recent, the Google Drive commands, Find, Replace, Find in Folder, the formatting bar and the
  split preview, and the menu bar's keyboard shortcuts work.
- On macOS, the Edit menu has Emoji & Symbols (Ctrl+Cmd+Space), and the emoji chosen goes into the editor.
- In the web version on a Mac, Ctrl+Cmd+Space opens the emoji picker, and the emoji chosen goes into the editor.

## [0.7.2] - 2026-12-15

- The reading column is counted in the document's font size, so a line holds about as many characters at any size,
  and the reader shows its text as wide and in the same place as the preview beside the editor, with more space above
  the first line.
- In the web version's wide layout, Open Folder opens a folder in Chrome and Edge, and a browser that cannot open
  folders, such as Safari or Firefox, says so instead of doing nothing.
- In the web version, a dialog has an edge and a shadow, so it stands out from the dimmed page.
- The web version asks the server before it takes its files from the browser's cache, so it starts with the latest
  version.

## [0.7.1] - 2026-12-14

- In the web version, the language list in Settings > General draws every language's name, such as 简体中文 in
  English, instead of boxes.

## [0.7.0] - 2026-12-14

- **Install the web version as an app.** Chrome and Edge offer to install https://md.polhem.dev/app/; it then opens in
  a window of its own, and starts offline once it has loaded.
- **The web version keeps text you have not saved.** A new document or a file you picked comes back after a reload or
  a closed tab, with a bar to save or discard it, and leaving the page with changes that would be lost asks first.
- The web version shows a loading screen while it starts, and a message when it cannot.
- On a Mac, the web version takes Cmd for its commands and for the editor's select all, undo, copy, cut and paste,
  and its tooltips write shortcuts as ⌘E.
- Tooltips write a shortcut with the character on its key, such as ⌘, for Settings, instead of OemComma.
- In the web version's wide layout, a blank tab shows only the welcome page, and the sidebar opens a web address.
- The first time the web version saves by download, it says where the file goes.
- Switching the web version to Simplified Chinese or Japanese while it runs shows every character, instead of boxes.
- The web page's language follows the interface language.
- The privacy policy is linked from Settings > General, About and the welcome page.
- The settings card in the web version has a close button.
- Open Recent names a document from the web by its file name and site.

## [0.6.1] - 2026-12-14

- In the web version, emoji show as emoji instead of boxes or stray marks, such as `1≣` for `1️⃣` in a heading.

## [0.6.0] - 2026-12-13

- **Polhem MD runs in your browser** at https://md.polhem.dev/app/, with nothing to install. It opens files on your
  computer, a GitHub repository or a Google Drive folder, and keeps its settings and drafts in the browser. There,
  GitHub connects with a fine-grained personal access token, Google Drive asks you to connect again after an hour, and
  a browser that cannot save a file in place, such as Safari or Firefox, downloads it instead. Apple Intelligence,
  reading web pages in the AI chat and the update check are left to the desktop app.
- **Meta's Model API** is among the model templates in Settings > Models.
- Choosing Follow system in Settings > General after another language goes back to the system's language.
- On Windows 11, Settings > General shows Polhem MD as the default app for Markdown files once you chose it, and
  Windows lists the app as Polhem MD.
- The editor shows text an input method is composing at the caret, on macOS too.
- The preview beside the editor keeps its full reading column for a short document, instead of a narrow one in the
  middle.
- The Chinese interfaces name Google Drive in full, and the buttons that open a GitHub repository or a Google Drive
  folder are shorter.
- The dialog for a folder that cannot be opened says it is a folder, not a file.

## [0.5.2] - 2026-12-09

- **Make Polhem MD the default app for Markdown files** in Settings > General. On macOS, confirm it in the dialog
  Finder shows; on Windows, choose Polhem MD on the page of Windows Settings that opens; on Linux it applies at once.
- On Windows and Linux, a Markdown file opened from the file manager while Polhem MD runs opens in a tab of the running
  app instead of starting another one, and starting the app again brings its window to the front.

## [0.5.1] - 2026-12-09

- **The download site moved to https://md.polhem.dev/**, with a new design and far less text. The welcome page, About
  and the Google Drive privacy policy link there; the old address forwards to it.
- **Check for Updates shows what changed in the interface language**, starting with the notes of this version. The
  release page on GitHub has them in English and Traditional Chinese.
- Saving a file into a folder that does not let new files be added, such as a shared folder you may only edit, now
  writes into the file instead of failing.
- A tab whose file was renamed or moved since the app last quit opens again on macOS, at the file's new place.

## [0.5.0] - 2026-12-08

- **Google Drive.** File > Open Google Drive File… and Open Google Drive Folder… open Markdown files and folders on
  Google Drive; a folder opens as a workspace, like a folder on this computer, also from the welcome page and the
  empty explorer. Changes are kept as a draft on this computer and uploaded when typing pauses, when the window or tab
  is left, on Cmd+S and on closing. A file changed on Google Drive meanwhile keeps your text in a backup and opens
  Google Drive's version. Polhem MD reaches only the files and folders you pick and the ones it makes.
- **Connections.** Settings > Connections lists each service (GitHub, Google Drive) with its status, and a row opens
  that service's details. The GitHub row names the account as soon as GitHub returns it.
- **Attach files in the AI chat**, with the attach button or by dropping them. Apple Intelligence takes the files its
  model reads: text files, and pictures on macOS 27 or later.
- **Apple Intelligence.** When the model changes a reply it has already shown, the app now says so and asks you to try
  again.
- Under the AI chat's message box, what goes with a message shows as an icon; its tooltip names the choice.
- The welcome page and Settings > General show the version you are running.
- The light theme's text is darker and easier to read.
- The download site has a privacy policy.

## [0.4.1] - 2026-12-06

- **Apple Intelligence.** A request too long for the model now shows the advice to send a selection or start a new
  conversation, also while the model can propose edits, instead of an English message from macOS.

## [0.4.0] - 2026-12-06

- **Workspaces.** A window works in one folder or one GitHub repository, listed in a single explorer. Open one with
  File > Open Folder… or Open GitHub Repository…, from the welcome page, from Open Recent, or by dropping a folder or a
  repository's address on the window. Each window opens its workspace again in the next run. The GitHub panel is gone:
  a repository opens like a folder, and the GitHub sign-in happens in the Open GitHub Repository dialog.
- **Branches.** The explorer shows a repository's branch and switches to another. Tabs without changes follow to the
  new branch; tabs with changes not yet submitted stay on theirs and are marked with it.
- **Search** the workspace's folder or the window's open tabs from the search icon in the activity bar or with
  Edit > Find in Folder… (Cmd+Shift+F, Ctrl+Shift+F elsewhere). Results are grouped by file and include changes not yet
  saved.
- **Apple Intelligence.** On a Mac with Apple Intelligence (macOS 26 or later on Apple Silicon), the Apple Intelligence
  template in Settings > Models uses the model built into macOS: nothing to install, no key, and nothing leaves the
  computer. It can propose edits; it cannot read web pages. Settings > Models also has a Claude template.
- **Preview tab.** In Edit, a file clicked in the explorer opens in a tab whose name is in italics, and the next file
  clicked takes its place. Editing it, or double-clicking it, keeps it.
- **Open Recent** in the File menu lists the recent workspaces and documents; the welcome page shows the recent
  workspaces.
- **Front matter.** A document is named by its front matter title in the window title, Open Recent and exports, and in
  a tab's tooltip. Settings > General can show the front matter (title, date, tags) at the top of a document.
- **New versions.** The app checks once a day whether a new version is out and shows it in the status bar, with its
  release notes. Check for Updates… checks at once; Settings > General turns the daily check off.
- The bars over the preview, such as Load Images, no longer run under the split button.

## [0.3.0] - 2026-12-04

- **Export to HTML and PDF.** File > Export > HTML… saves the document as one web page with its images inside, in the
  preview's font, size, column and theme. File > Export > PDF… saves it as a PDF that looks as Read does, on light A4
  or Letter paper by your region, with text that can be searched and copied. In the PDF, web links can be clicked,
  links within the document go to the page of their heading, code blocks and tables wrap to the paper, and pages end
  between lines and blocks. Images held back from other sites are left out of both.
- **Paste or drop an image** into the editor, and it is saved in the `images` folder beside the document and linked
  where the caret is. In a GitHub file the image waits with your changes and is committed with them when you submit.
- A private repository's own images show in the preview and in exports of its files, read with your GitHub account.
- GitHub no longer signs you out when a request is cancelled while the app renews its access.

## [0.2.0] - 2026-12-03

- **Edit Markdown files on GitHub.** Connect your GitHub account in Settings > Connections, then pick a repository from
  the GitHub icon in the activity bar: the sidebar lists its Markdown files, and a file opens to edit. Submit… (Cmd+S)
  commits your changes to the branch, or to a new branch with a pull request when the branch takes changes that way or
  you cannot write to it. Changes not yet submitted are kept until you submit them. The branch in the status bar
  switches to another branch.
- **Tabs.** In Edit, a window keeps several documents in tabs, and each tab goes back and forward through the documents
  it showed. The Window menu lists the tabs of every window.
- **Read and Edit** at the top of the window switch the whole window; the preview beside the editor is chosen per tab.
- **The app opens again the windows and tabs that were open when it quit**: files, GitHub files and web pages, each
  window in Read or Edit as it was.
- A web document's address shows in the status bar; click it to open it in your browser. A raw GitHub, GitLab or gist
  file shows and opens its page.
- In Read, and for a document from the web, the AI chat summarizes and discusses the document rather than proposing
  edits, and says how to change it, naming the commands as the interface shows them. It answers Chinese in the script
  you write, Traditional or Simplified.
- On macOS, files opened from Finder, the Dock or `open` open in the app, and the application menu's Services, Hide,
  Show All and Quit are in the interface language.
- The settings button sits at the bottom of the activity bar on macOS too.
- Long names in the folder list end before its scroll bar.
- The AI chat no longer shows the hint to connect a model for a moment while the model's key is read.

## [0.1.3] - 2026-12-02

- **Mermaid diagrams of every common kind are drawn**, in the preview and in AI chat replies: class, state, ER, Gantt,
  pie, mindmap and more, not only flowcharts and sequence diagrams. Diagrams look different from before, and a block
  with a statement that cannot be drawn, such as `click`, shows as code.
- The download site links the new version as soon as it is released.

## [0.1.2] - 2026-12-02

- **The AI chat sends the document once per request.** Each prompt still attaches the document or selection, but
  earlier prompts' copies now go to the model by their labels alone, so a local model's context window lasts many more
  turns and a hosted model is not billed for the same text again.
- While the sidebar is not pinned, pointing at its toolbar toggle or the window's left edge shows it floating over the
  document. The toggle and Cmd+Shift+L (Ctrl+Shift+L) pin it, and the menu item is now View > Pin Sidebar.
- File > Open URL… is now Cmd+L (Ctrl+L) on every platform; on Linux the old shortcut was taken by the input method.
- Escape closes Settings on every page.
- On macOS, the folder shown in the sidebar is found again in a new window after it was moved or renamed.
- The editor keeps its place when the preview takes new text.
- The download site has a button for each system and processor, and pages in Simplified Chinese and Japanese.

## [0.1.1] - 2026-12-01

- **The Mac app is signed and notarized by Apple**, so it opens without a warning, and macOS no longer asks again
  after each update for the API keys in the Keychain or for the folders it shows.
- The window opens at once even while macOS asks for access to the Keychain or to a folder.
- Links to other Markdown files beside a document open them, as do links to a part of a file or to a name with spaces.
  A link or image can never reach a share on another computer, and a link to another kind of file is not run.
- Block formulas follow a change of theme, and unchecked task boxes show clearly in the dark theme.
- Help > Report an Issue opens the project's issues on GitHub.

## [0.1.0] - 2026-11-30

The first release of Polhem MD, a Markdown reader and editor for macOS, Windows and Linux.

- **Read:** Preview Only with a table of contents, find in the preview, links between Markdown files, and documents
  opened from the web, whose images from other sites wait until you load them.
- **Write:** an editor beside a live preview, with a formatting bar, find and replace, a folder sidebar and auto save.
- **Write with AI:** a chat beside the document that proposes edits for you to accept or reject, Edit with AI (Cmd+J)
  for a selection, your own commands, and web pages read from addresses you write. It uses any OpenAI-compatible
  service, with your own key kept in the system's credential store.
- **More:** English, Traditional Chinese, Simplified Chinese and Japanese; light and dark themes; a choice of font.

The downloads are not signed yet, so the system asks once before opening the app. The README's Download section says
what to do.
