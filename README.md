# Polhem MD

**English** | [繁體中文](README.zh-TW.md)

A free, open-source Markdown reader and editor for macOS, Windows and Linux. Open a `.md` file to read it with a table of
contents, or edit it beside a live preview, and ask an AI model you choose to help with the writing: your own API key, or
a model running on your computer.

> **Status: in development.** There is no release yet. Downloads for every version will be listed on the
> [download page](https://polhem-dev.github.io/polhem-md/).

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

API keys are kept in the system's credential store (the macOS Keychain, the Windows Credential Manager, or the
Secret Service on Linux), never in the settings file. On Linux without a keyring service, a key lasts for the session
only.

## License

[MIT](LICENSE)
