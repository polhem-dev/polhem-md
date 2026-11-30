# Polhem MD

[English](README.md) | **繁體中文**

[![Build CI](https://github.com/polhem-dev/polhem-md/actions/workflows/build-ci.yml/badge.svg)](https://github.com/polhem-dev/polhem-md/actions/workflows/build-ci.yml)
[![Quality Gate Status](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem-md&metric=alert_status)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem-md)
[![Bugs](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem-md&metric=bugs)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem-md)
[![Vulnerabilities](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem-md&metric=vulnerabilities)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem-md)
[![Code Smells](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem-md&metric=code_smells)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem-md)
[![Coverage](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem-md&metric=coverage)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem-md)

免費、開源的 Markdown 閱讀器與編輯器，支援 macOS、Windows 與 Linux。打開 `.md` 檔，可以搭配目錄閱讀，
也可以一邊編輯一邊預覽，並請你自己選的 AI 模型協助寫作：用你自己的 API key，或在你電腦上執行的本機模型。

> **狀態：開發中。** 目前還沒有任何發行版。每個版本的下載檔會列在[下載頁](https://polhem-dev.github.io/polhem-md/)。

## 以 Polhem 打造

Polhem MD 以 polhem-dev 的套件打造，免費分享：

- [Polhem.Markdown](https://github.com/polhem-dev/polhem-markdown)：Markdown 原始碼編輯器與預覽。
  那個 repo 放的是套件，這個 repo 是用它們做出來的編輯器 App。
- [Polhem.Chat](https://github.com/polhem-dev/polhem-chat)：對話面板。

## 從原始碼建置

需要 [.NET 10 SDK](https://dotnet.microsoft.com/download)：

```bash
dotnet run --project src/PolhemMd
dotnet test PolhemMd.slnx
```

API key 存在系統的憑證庫（macOS Keychain、Windows 認證管理員、Linux 的 Secret Service），不會寫進設定檔。
Linux 沒有密鑰環服務時，key 只在本次執行期間有效。

## 授權

[MIT](LICENSE)
