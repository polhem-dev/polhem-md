# Polhem MD — guidance for coding agents

## Language

- Everything maintained together is written in **English**: source code, XML documentation, comments, test method
  names and their `DisplayName` text, commit messages, and the files under `.claude/`.
- This overrides any personal or user-level setting that asks for another language for prose. Replies in a
  conversation may still follow the user's language.
- User documents are bilingual (`name.md` and `name.zh-TW.md`); change both files together.

## Project overview

A desktop Markdown reader and editor for macOS, Windows and Linux, built with the polhem-dev packages and shared for free:

- Avalonia, with `MarkdownEditor` and `MarkdownViewer` from Polhem.Markdown (`polhem-dev/polhem-markdown`) and
  `ChatView` from Polhem.Chat (`polhem-dev/polhem-chat`).
- The app references the published packages on nuget.org, not project references, so it only uses their public API.
  A missing API is asked for as an issue in the package's repository.
- AI help uses a model the user configures (their own API key, or a local model), which the app calls directly.
- `services/auth/` is a Cloudflare Worker in TypeScript that signs the web version in to GitHub and Google (#375), the
  only server the app has. `maintainers/auth-service.md` describes it; `npm run check` and `npm test` there check it.

## User interface

- Keep screens uncluttered: show only what the task at hand needs, and put setup (accounts, connections, models) in
  Settings rather than in the working panels.
- Prefer icon buttons (`IconButton`, `IconToggleButton`) to text buttons. Their tooltip and accessible name give the
  words, with the shortcut when there is one. Keep text on a button only where an icon cannot say what it does, such
  as a dialog's answers or the one action of an empty state.

## Download site

- `site/` is the download site. `.github/workflows/pages.yml` deploys it with GitHub Pages' Actions source, so
  nothing generated is committed.
- Release files live in this repository's GitHub Releases; the site links to them.

## Workflow

- How changes reach `main`, and who merges them, is the polhem-dev organization's contributing guide,
  <https://github.com/polhem-dev/.github/blob/main/CONTRIBUTING.md>: contributors work from a fork and open a pull
  request, and only the maintainer merges. `main` is protected, so nothing is pushed to it directly.
- Every change reaches `main` through a pull request. Agents name their branches `claude/<topic>`.
- Build and test locally before pushing when the environment allows it.
- **Never push a `v*` tag without the user's explicit consent.** Once publishing is set up it publishes the app.
- Before a release tag, run the checks `maintainers/releasing.md` describes: pull requests are not tested on arm64
  macOS, not analyzed by SonarCloud, and do not always build the iOS head.
- Never change a test or the source code just to make a check pass.
- Signing certificates and store credentials are Actions secrets only; never commit them.

## Local working documents

- `local/` at the repository root is ignored by git. Keep plans, drafts and personal notes there.
- Never commit anything under `local/`, never add it with `git add -f`, and never link to it or name a file in it from a
  committed file.
- Work other maintainers need to see belongs in a GitHub issue or pull request.
