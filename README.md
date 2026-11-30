# Polhem MD

**English** | [繁體中文](README.zh-TW.md)

[![Build CI](https://github.com/polhem-dev/polhem-md/actions/workflows/build-ci.yml/badge.svg)](https://github.com/polhem-dev/polhem-md/actions/workflows/build-ci.yml)
[![Quality Gate Status](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem-md&metric=alert_status)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem-md)
[![Bugs](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem-md&metric=bugs)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem-md)
[![Vulnerabilities](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem-md&metric=vulnerabilities)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem-md)
[![Code Smells](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem-md&metric=code_smells)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem-md)
[![Coverage](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem-md&metric=coverage)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem-md)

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
