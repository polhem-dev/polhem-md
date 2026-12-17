# Polhem MD

**English** | [繁體中文](README.zh-TW.md)

[![Build CI](https://github.com/polhem-dev/polhem-md/actions/workflows/build-ci.yml/badge.svg)](https://github.com/polhem-dev/polhem-md/actions/workflows/build-ci.yml)
[![Quality Gate Status](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem-md&metric=alert_status)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem-md)
[![Bugs](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem-md&metric=bugs)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem-md)
[![Vulnerabilities](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem-md&metric=vulnerabilities)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem-md)
[![Code Smells](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem-md&metric=code_smells)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem-md)
[![Coverage](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem-md&metric=coverage)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem-md)

A free, open-source Markdown reader and editor for macOS, Windows and Linux. Open a `.md` file to read it with a table of
contents, or edit it beside a live preview, on your computer or straight from a GitHub repository or Google Drive, and ask an AI model
you choose to help with the writing: your own API key, a model running on your computer, or on a Mac with Apple
Intelligence, the model built into macOS.

**[Download](#download)** the latest release for macOS, Windows or Linux.

![Reading an article in Read, with its table of contents pinned beside the text](docs/images/reading.png)

## Download

Get the file for your computer from the [latest release](https://github.com/polhem-dev/polhem-md/releases/latest). Each
is a single program with everything it needs, .NET included; there is nothing else to install.

| Computer | File name ends in |
|----------|-------------------|
| Mac with Apple silicon | `osx-arm64.zip` |
| Mac with an Intel processor | `osx-x64.zip` |
| Windows | `win-x64.zip` (`win-arm64.zip` on Arm) |
| Linux | `linux-x64.tar.gz` (`linux-arm64.tar.gz` on Arm) |

- **macOS:** unzip it and move Polhem MD to Applications. The app is signed and notarized by Apple, so it opens like
  any other.
- **Windows:** unzip it and run Polhem MD.exe. It is not signed yet, so if Windows says it protected your PC, choose
  More info > Run anyway.
- **Linux:** extract it and run `./polhem-md`.

What changed in each version is in the [changelog](CHANGELOG.md).

The app tells you when a new version is out: once a day it asks GitHub for the latest release, and a newer version
shows at the right of the status bar, with what changed in it and a link to download it. Nothing about you or your
documents is sent. Check for Updates… (in the Polhem MD menu on macOS, in Help elsewhere) checks at once, and
Settings > General turns the daily check off. A new version is installed the same way as the first.

## Read

- **Read**, at the top of the window, shows the document alone, in a column of a comfortable reading width; Cmd+E
  (Ctrl+E) switches between Read and Edit. Read shows one document at a time: whatever you open takes its place, and
  back and forward return to the ones before.
- A rail along the edge marks each heading and the section being read. Point at it to open the table of contents, or pin
  the table beside the text; the app remembers the pin.
- **Find** in the preview with Cmd+F (Ctrl+F), with match case, whole word and regular expressions.
- Links to other Markdown files open them in the app; images, code blocks with syntax colors, tables, task lists,
  footnotes, math and diagrams are drawn as on GitHub.
- **Front matter**, the YAML or TOML block at the top of a Hugo, Jekyll or Docusaurus post, names the document by its
  title in the window, File > Open Recent and an export; its tab keeps the file name, and shows the title when you point
  at it. The block itself is hidden, as the sites that publish
  such posts hide it. Turn it on in Settings > General to show it in Read, the preview and exports: the title as a
  heading, the date, author and tags on one line under it, and the other fields behind **More**.
- Select text across paragraphs and copy it, or select all of it from the Edit menu.
- **Open a document from the web** with File > Open Web Address…, or by dropping its address on the window. A GitHub or
  GitLab file page, or a gist, opens its file; a GitHub repository's own page opens the repository as the workspace. Its address shows in the status bar; click it to open it in your browser. It
  is shown to read; Save As keeps a copy to edit. Images from the document's own site load at once; those from other
  sites wait until you choose to load them, so they cannot tell other sites that you read it. **Always Load from These
  Sites** trusts the sites named, so their images load at once from then on; Settings > General lists them.
- **File > Open Recent** lists the last ten workspaces you opened, then the last ten documents you opened or saved under
  a new name, the latest first in each: files on this computer, GitHub and Google Drive files and web documents, however
  you opened them.
  A workspace is named by its folder or repository, with its parent folder, or its owner and branch, in grey. It is the
  same in every window, kept between runs, and Clear Menu at its bottom empties it. A file or folder gone since is said
  so and taken off the list. The welcome page lists the latest workspaces too.

## Write

![Editing beside the live preview, with a folder's files in the explorer and the formatting bar](docs/images/editing.png)

- **Edit** shows the editor, and the preview beside it in step as you type and scroll. The button at the top right of
  each tab, or Option+Cmd+P (Ctrl+Alt+P), shows or hides that tab's preview; a new tab follows your last choice.
- The editor colors Markdown as you write, keeps the text in a centred column with room between the lines, and draws
  code in a monospaced font even when the text is in a proportional one.
- A **formatting bar** above the editor for bold, headings, lists, links, tables and more; the View menu hides it.
- **Find and replace** in the editor, with match case, whole word and regular expressions.
- **Expand the selection** to the word, the sentence, the paragraph, the block, the section and the whole text with
  Ctrl+Shift+Cmd+→ (Shift+Alt+→), and shrink it back with ←; the Edit menu and the editor's context menu have both.
- A window works in one **workspace**: a folder on this computer, a GitHub repository or a folder on Google Drive,
  opened with File > Open Folder…, Open GitHub Repository… or Open Google Drive Folder…, from the welcome page, or by dropping a folder, or a repository's `github.com` address, on the window. The explorer in the
  sidebar lists its Markdown files, and the window's title and the status bar name it; New File creates one there.
  Opening another workspace closes the tabs of the one before, first asking about changes not yet saved, and File >
  Close Workspace closes it. Files from elsewhere still open, in tabs of their own. A new window starts without a
  workspace. Changes save on their own, or with Cmd+S when auto save is off.
- **Search** from the search icon in the activity bar, or Edit > Find in Folder… (Cmd+Shift+F): it finds a text in the
  workspace's files or in the open tabs, as you choose, including changes not yet saved. A GitHub workspace searches
  its open tabs. Results are grouped by file, with
  the line of each match; choosing one opens the file and goes to the match, in Read as well as in Edit.
- **File > Export > HTML…** saves the document as one web page with its images inside, in the preview's font, size,
  column and theme. Images held back from other sites are left out, and links to files on your computer become text.
- **File > Export > PDF…** saves the document as a PDF that looks as Read does, on light A4 or Letter paper, with
  text that can be searched and copied. Web links can be clicked, and links within the document go to the page of their
  heading. Code blocks and tables wrap to the paper, and pages end between lines and blocks.
- **Paste or drop an image** into the editor, and it is saved in the `images` folder beside the document and linked
  where the caret is. A screenshot is named by the date and time, an image file keeps its name, and neither replaces a
  file already there; a new document is saved first. In a GitHub file the image waits with your changes, shows in the
  preview, and is committed with them when you submit.
- In Edit, **tabs** keep several documents in one window. A file clicked in the sidebar or a linked document opens in
  the **preview tab**, its name in italics, and the next one clicked takes its place. Edit the text, double-click the
  file or the tab's name, and the tab is kept. Cmd-click (Ctrl-click), Open in New Tab from a file's menu in the
  sidebar, File > Open File…, Open Recent and a dropped file open a tab that is kept. A file already open is shown in its tab,
  in whichever window has it. Cmd+1 to Cmd+8 show a tab by its place, and Cmd+9 the last one.
- The next time the app starts, it opens again the windows and tabs that were open when it quit: each window's
  workspace, and files, GitHub files and web pages, each window in Read or Edit as it was. A new document never saved is not kept; it is offered to save
  when it closes.
- Each tab goes **back and forward** through the documents it showed, scrolled where you left them, with the arrows in
  the toolbar or Cmd+[ and Cmd+]. The Window menu lists the tabs of every window.

## Edit on GitHub

![A GitHub repository open as the workspace: its Markdown files in the explorer under the branch picker, one of them open to edit, and the repository and branch in the status bar](docs/images/github.png)

- **Open a GitHub repository** as the window's workspace with File > Open GitHub Repository…, or from the explorer while
  the window has none. The first time, connect your GitHub account right there, with the code GitHub shows; Settings >
  Connections > GitHub shows which accounts Polhem MD's GitHub App is installed on. Then pick a repository, and the explorer
  lists the Markdown files of its default branch; a file opens to edit. The branch under the repository's name, or in
  the status bar, switches to another branch: the tabs without changes follow it, a file the branch does not have
  closes, and a file with changes not yet submitted stays on its branch, marked in its tab. A repository opens again at
  the branch you last opened.
  Submit… (or
  Cmd+S) commits your changes to its branch; when the branch takes changes through pull requests, or you cannot write
  to the repository, they go to a new branch, in your fork if needed, with a pull request. Changes not yet submitted
  are kept until you submit them. A GitHub file opened by its address stays read only.
- The repository's own images show in the preview and in exports, a private repository's too: they are read with your
  GitHub account, which is never sent to any other site.

## Edit on Google Drive

- **Open a Markdown file on Google Drive** with File > Open Google Drive File…. Google's page opens in your browser:
  allow Polhem MD, then pick one or more files, and each opens to edit in a tab of its own. The first time, this also
  connects your Google account; Settings > Connections lists each service with how it is
  connected, and Google Drive there shows the account, and can connect, reconnect or disconnect it.
  Polhem MD can reach only the files and folders you picked and the ones it made, and never sees your password.
- **Open a folder on Google Drive as the workspace** with File > Open Google Drive Folder…, or the button on the
  welcome page, and pick the folder on Google's page. File > New Google Drive Folder… makes one: pick the folder to put it
  in, or cancel to put it in My Drive, then name it. The explorer lists its Markdown files and subfolders, and is listed
  again with Refresh and when you come back to the window; New File there makes a file on Drive. Drive folders show in
  the recent list, and the search panel searches their files, read from Drive once each time they change.
- Polhem MD asks Google only for the `drive.file` permission, which lets it see what it made and what you picked, and
  nothing else in your Drive. So the files already in the folder are not listed until you pick them: Import Existing
  Files… in the explorer opens Google's page, where you pick them or their subfolders. Google's page cannot open in the
  folder; a file you pick elsewhere, or in a subfolder you did not pick, opens in a tab, and you
  are told which folder to pick to list it.
- Your changes are kept on this computer as you type, and uploaded once you stop typing for half a minute, when you
  switch tabs or windows, and when you close the file; Cmd+S uploads them at once. With auto save off in Settings, they
  are uploaded only with Cmd+S and when you close the file. The file's encoding and line ends stay as they were.
- When the file changed on Drive since you opened it, your changes go to a backup file and Drive's version opens; you are
  told where the backup is. A file that changed on Drive and not here shows Drive's version when you come back to it.
- Offline, or when the connection stops working, your changes stay on this computer and come back with the file.
  Polhem MD never opens the browser by itself: you reconnect in Settings > Connections > Google Drive. Disconnecting forgets the
  connection on this computer only; Google's account page, which it offers, takes Polhem MD's access away everywhere.
- Images you paste or drop into a Google Drive file are uploaded to the `images` folder beside it. An `images` folder
  Polhem MD did not make and you did not pick cannot be seen, so another of that name is made. Images beside the file
  that Polhem MD may read show in the preview; the others show their alternative text.
- The first time you use AI on a Google Drive file, Polhem MD reminds you that its content goes to the model you set up.
- What Polhem MD reads and writes on Drive, and what it keeps on this computer, is in the
  [privacy policy](https://md.polhem.dev/privacy.html), which Settings > Connections > Google Drive
  links to.

## Write with AI

![The AI chat proposing an edit, shown in the editor to accept or reject](docs/images/ai-edits.png)

- **AI chat** beside the document (Cmd+Shift+J). It sends the selection or the whole document with your question, or
  nothing, as you choose under the prompt. Files you include from the sidebar (right-click, Include in AI Chat) go with
  it for the model to read.
- Attach pictures (PNG, JPEG, GIF, WebP) or PDF files to a question with the attach button, or drop them on the chat,
  for a model that reads them.
- Write a web address in the chat and ask about it: the model reads that page, and the chat shows which address it
  read. Only addresses you write are read, never ones a page mentions, and a site that refuses programs or needs a
  sign-in is reported as such.
- When you ask for a change, the model proposes edits that show in the editor, struck through with the new text below.
  Accept or reject each one, or all of them; nothing changes until you do, and one undo takes an accepted edit back.
  In Read the chat only summarizes and discusses the document; it proposes changes in Edit. A document opened from the
  web is not changed here: Save As keeps a copy to edit.
- **Edit with AI** (Cmd+J) rewrites the selection, or the paragraph at the caret, in place: type an instruction or pick
  a command such as Polish, Shorten, Expand, Translate, Fix Grammar or Make a Table, then accept, retry or discard.
- Save instructions you use often as your own commands in Settings, each with the model it runs on, and use them with
  Cmd+J or by typing `/` in the chat.
- Text the AI wrote is shown in violet until you change it, so you can tell it apart.

### Connect a model

Polhem MD has no server of its own: requests go from your computer straight to the model you set up. In Settings, under
Models, add any service with an OpenAI-compatible Chat Completions API. There are templates for OpenAI, Claude,
Meta, OpenRouter, Ollama and LM Studio; a model running on your computer needs no key. A model that takes no tools still
chats; it only cannot propose edits or read web pages.

On a Mac with Apple Intelligence (macOS 26 or later on Apple Silicon), the Apple Intelligence template uses the model
built into macOS: nothing to install, no key, and nothing leaves the computer. It can propose edits but not read web pages
or PDF files; it reads attached text files (txt, md, csv, json), and pictures on macOS 27 or later,
and it is a small model with a short context: it suits summaries, questions and small edits to a selection rather
than long rewrites. The template appears only on a Mac
that can run it. On Windows and Linux, or on an older Mac, Ollama or LM Studio is the way to a model that needs no key
and keeps everything on the computer.

API keys are kept in the system's credential store (the macOS Keychain, the Windows Credential Manager, or the Secret
Service on Linux), not in the settings file. On Linux without a keyring service, a key lasts for the session only.

## More

- The interface is in English, Traditional Chinese, Simplified Chinese and Japanese, and switches at once.
- Light and dark themes, or the system's.
- A choice of document font (sans-serif, serif or monospaced) and size, and of reading width (standard, wide, or the
  whole pane).

![The welcome page of a new window, with Open Folder…, Open GitHub Repository…, Open Google Drive Folder…, Open File…, the recent workspaces and the version](docs/images/welcome.png)

## Keyboard shortcuts

| Action | macOS | Windows and Linux |
|--------|-------|-------------------|
| Read / Edit | Cmd+E | Ctrl+E |
| New document in a tab / new window | Cmd+N / Cmd+Shift+N | Ctrl+N / Ctrl+Shift+N |
| Close the tab / the window | Cmd+W / Cmd+Shift+W | Ctrl+W / Ctrl+Shift+W |
| Next tab / previous tab | Ctrl+Tab / Ctrl+Shift+Tab | Ctrl+Tab / Ctrl+Shift+Tab |
| First to eighth tab / last tab | Cmd+1 to Cmd+8 / Cmd+9 | Ctrl+1 to Ctrl+8 / Ctrl+9 |
| Back / forward in the tab | Cmd+[ / Cmd+] | Ctrl+[ / Ctrl+] |
| Open a file / a folder | Cmd+O / Cmd+Shift+O | Ctrl+O / Ctrl+Shift+O |
| Open a web address | Cmd+L | Ctrl+L |
| Save / Save As | Cmd+S / Cmd+Shift+S | Ctrl+S / Ctrl+Shift+S |
| Preview beside the editor | Option+Cmd+P | Ctrl+Alt+P |
| Show or hide the sidebar | Cmd+Shift+L | Ctrl+Shift+L |
| Find / Replace | Cmd+F / Option+Cmd+F | Ctrl+F / Ctrl+H |
| Find in the workspace or the open tabs | Cmd+Shift+F | Ctrl+Shift+F |
| Undo / Redo | Cmd+Z / Cmd+Shift+Z | Ctrl+Z / Ctrl+Shift+Z |
| Edit with AI | Cmd+J | Ctrl+J |
| Show or hide the AI chat | Cmd+Shift+J | Ctrl+Shift+J |
| Settings | Cmd+, | Ctrl+, |

## Built with Polhem

Polhem MD is built with the polhem-dev packages and shared for free:

- [Polhem.Markdown](https://github.com/polhem-dev/polhem-markdown): the Markdown source editor and viewer. That
  repository holds the packages; this one is the editor app made with them.
- [Polhem.Chat](https://github.com/polhem-dev/polhem-chat): the chat panel.

## Build from source

With the [.NET 10 SDK](https://dotnet.microsoft.com/download):

```bash
dotnet run --project src/PolhemMd
dotnet test PolhemMd.slnx
```

## Feedback

Found a bug, or have an idea? [Open an issue](https://github.com/polhem-dev/polhem-md/issues) on GitHub, or choose
Help > Report an Issue in the app.

## License

[MIT](LICENSE)
