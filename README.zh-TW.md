# Polhem MD

[English](README.md) | **繁體中文**

[![Build CI](https://github.com/polhem-dev/polhem-md/actions/workflows/build-ci.yml/badge.svg)](https://github.com/polhem-dev/polhem-md/actions/workflows/build-ci.yml)
[![Quality Gate Status](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem-md&metric=alert_status)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem-md)
[![Bugs](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem-md&metric=bugs)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem-md)
[![Vulnerabilities](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem-md&metric=vulnerabilities)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem-md)
[![Code Smells](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem-md&metric=code_smells)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem-md)
[![Coverage](https://sonarcloud.io/api/project_badges/measure?project=polhem-dev_polhem-md&metric=coverage)](https://sonarcloud.io/project/overview?id=polhem-dev_polhem-md)

免費、開源的 Markdown 閱讀器與編輯器，支援 macOS、Windows 與 Linux。打開 `.md` 檔，可以搭配目錄閱讀，
也可以在你的電腦上，或直接在 GitHub repository 或 Google 雲端硬碟裡一邊編輯一邊預覽，並請你自己選的 AI 模型協助寫作：
用你自己的 API key、在你電腦上執行的本機模型，或在有 Apple Intelligence 的 Mac 上直接用 macOS 內建的模型。

**[下載](#下載)** macOS、Windows 或 Linux 的最新版。

![以「閱讀」模式閱讀文章，目錄固定在內文旁](docs/images/reading.zh-TW.png)

## 下載

從[最新版](https://github.com/polhem-dev/polhem-md/releases/latest)下載符合你電腦的檔案。每個檔案都是單一程式，
已經包含 .NET 在內，不需要另外安裝任何東西。

| 電腦 | 檔名結尾 |
|------|----------|
| Apple 晶片的 Mac | `osx-arm64.zip` |
| Intel 處理器的 Mac | `osx-x64.zip` |
| Windows | `win-x64.zip`（Arm 用 `win-arm64.zip`） |
| Linux | `linux-x64.tar.gz`（Arm 用 `linux-arm64.tar.gz`） |

- **macOS**：解壓縮後把 Polhem MD 移到「應用程式」。App 已經過 Apple 簽章與公證，可以直接打開。
- **Windows**：解壓縮後執行 Polhem MD.exe。目前還沒有簽章，Windows 說已保護你的電腦時，選「其他資訊 > 仍要執行」。
- **Linux**：解壓縮後執行 `./polhem-md`。

每一版的變更請看[變更紀錄](CHANGELOG.zh-TW.md)。

有新版本時 App 會告訴你：每天向 GitHub 查詢一次最新版本，有新版就顯示在狀態列右側，點開可看新版內容並前往下載。
不會傳送任何關於你或你的文件的資訊。「檢查更新…」（macOS 在 Polhem MD 選單，其他平台在「說明」選單）會立即檢查；
在「設定 > 一般」可以關閉每日檢查。新版本的安裝方式與第一次相同。

## 閱讀

- 視窗上方的**閱讀**只顯示文件，文字維持舒適的閱讀欄寬；用 Cmd+E（Ctrl+E）在「閱讀」與「編輯」之間切換。
  閱讀時一次只看一份文件：開啟的文件會取代目前這份，用上一頁、下一頁回到先前的文件。
- 邊緣的目錄軌為每個標題畫一條短線，並標出正在閱讀的段落。指向它就會展開目錄，也可以把目錄固定在內文旁，App 會記住。
- 用 Cmd+F（Ctrl+F）在預覽中**搜尋**，可區分大小寫、全字相符與規則運算式。
- 連到其他 Markdown 檔的連結會在 App 裡開啟；圖片、有語法上色的程式碼區塊、表格、工作清單、註腳、數學式與圖表，
  都照 GitHub 的方式呈現。
- Hugo、Jekyll、Docusaurus 文章開頭的 YAML 或 TOML **front matter** 有標題時，文件的視窗、「檔案 > 開啟最近
  使用的項目」與匯出都以它的標題命名；分頁仍顯示檔名，滑鼠移到分頁上會顯示標題。區塊本身預設隱藏，和發布這類文章的網站一樣；在設定中開啟**在文件開頭顯示
  front matter**（設定 > 一般），閱讀、預覽與匯出就會顯示它：標題以大標顯示，日期、作者與標籤排在標題下方一行，其餘欄位收在
  **更多**裡。
- 可以跨段落選取文字並拷貝，也能從「編輯」選單全選。
- 用「檔案 > 開啟網址…」或把網址拖到視窗上，就能**開啟網路上的文件**。GitHub、GitLab 的檔案頁面或 gist 會開啟其中的檔案；
  GitHub repository 本身的頁面則會把該 repository 開成工作區。
  狀態列會顯示文件的網址，點一下就用瀏覽器開啟。網路文件以唯讀方式顯示，「另存新檔」後就能編輯。同一網站的圖片
  直接載入；其他網站的圖片要等你選擇載入才會顯示，避免讓其他網站知道你在讀這份文件。按 **一律載入這些網站**
  會信任列出的網站，之後它們的圖片都直接載入；這些網站列在設定 › 一般。
- **「檔案 > 開啟最近使用的項目」**先列出最近開啟的十個工作區，再列出最近開啟或另存新檔的十份文件，各自最新的在最上面：
  不論用哪種方式開啟的本機檔案、GitHub 檔案、Google 雲端硬碟檔案或網路文件都會列入。工作區以資料夾或 repository 名稱顯示，旁邊以灰字標出上層資料夾，
  或 owner 與分支。每個視窗看到的都一樣，下次啟動也還在，底部的「清除選單」可以清空。已經不在的檔案或資料夾會告訴你，
  並從清單中移除。歡迎頁也會列出最近的工作區。

## 寫作

![一邊編輯一邊預覽，檔案總管列出資料夾的檔案，上方是格式列](docs/images/editing.zh-TW.png)

- **編輯**顯示編輯器，旁邊的預覽會隨輸入與捲動同步。每個分頁右上角的按鈕或 Option+Cmd+P（Ctrl+Alt+P）
  可顯示或隱藏該分頁的預覽；新分頁沿用你上次的選擇。
- 編輯器會邊寫邊為 Markdown 上色，文字維持在置中的欄內、行距寬鬆；內文用比例字型時，程式碼仍用等寬字型。
- 編輯器上方的**格式列**可以加粗體、標題、清單、連結、表格等，不需要時可從「檢視」選單隱藏。
- 編輯器裡的**尋找與取代**，可區分大小寫、全字相符與規則運算式。
- **擴大選取範圍**：按 Ctrl+Shift+Cmd+→（Shift+Alt+→）依序擴大到字詞、句子、段落、區塊、章節與全文，按 ← 逐步縮回；
  「編輯」選單與編輯器的右鍵選單也都有這兩項。
- 每個視窗開一個**工作區**：本機資料夾、GitHub repository 或 Google 雲端硬碟上的資料夾，用「檔案 > 開啟資料夾…」、
  「開啟 GitHub Repository…」或「開啟 Google 雲端硬碟資料夾…」、
  從歡迎頁，或把資料夾、repository 的 `github.com` 網址拖到視窗上開啟。側欄的檔案總管列出其中的 Markdown 檔，視窗標題與狀態列會顯示它的名稱；
  「新增檔案」可直接在其中建立。開啟另一個工作區時，前一個工作區的分頁會關閉，有未儲存的修改會先詢問；「檔案 > 關閉工作區」
  可關閉它。工作區以外的檔案照樣能開，開在自己的分頁。新視窗不帶工作區。變更會自動儲存；關閉自動儲存時用 Cmd+S。
- **搜尋**：按活動列的搜尋圖示，或「編輯 > 在資料夾中尋找…」（Cmd+Shift+F），可選擇在工作區的檔案或已開啟的分頁中尋找文字，
  尚未儲存的修改也算在內。GitHub 工作區會搜尋已開啟的分頁。結果依檔案分組並列出每筆的行號；點選一筆就會開啟該檔並跳到符合處，閱讀與編輯模式皆可。
- **「檔案 > 匯出 > HTML…」**把文件存成一個網頁，圖片也包在裡面，字型、字級、欄寬與主題和預覽相同。
  其他網站尚未載入的圖片不會放進去，連到你電腦裡檔案的連結會變成一般文字。
- **「檔案 > 匯出 > PDF…」**把文件存成和閱讀模式一樣的 PDF，用淺色、A4 或 Letter 紙張，文字可以搜尋、拷貝。網頁連結
  可以點，文件內的連結會跳到該標題所在頁。程式碼區塊與表格在紙寬內折行，換頁落在行與區塊之間。
- 把圖片**貼上或拖進**編輯器，就會存到文件旁的 `images` 資料夾，並在游標處插入連結。截圖以日期時間命名，圖片檔沿用原檔名，
  都不會蓋掉資料夾裡已有的檔案；還沒存檔的新文件會先請你存檔。GitHub 檔案的圖片會和修改一起保留、在預覽中顯示，送出時一起 commit。
- 編輯時用**分頁**在一個視窗裡開多份文件。在側欄點檔案或點內文連結，會開在**預覽分頁**（名稱為斜體），下一個點開的檔案
  會取代它。修改內文、雙擊檔案或分頁名稱，這個分頁就會保留下來。Cmd 點（Ctrl 點）、側欄檔案右鍵選單的「在新分頁開啟」、
  「檔案 > 開啟檔案…」、「開啟最近使用的項目」與拖進來的檔案，則開成保留的分頁。已經開著的檔案，會切到它所在的分頁，不論在哪個視窗。
  Cmd+1 到 Cmd+8 依位置切換分頁，Cmd+9 切到最後一個。
- 下次開 App 時，會重新開啟結束時開著的視窗與分頁：每個視窗的工作區，以及本機檔案、GitHub 檔案與網頁都會還原，
  每個視窗維持原本的閱讀或編輯模式。
  從未存檔的新文件不會保留，關閉時會先問要不要儲存。
- 每個分頁都能**上一頁、下一頁**，回到它開過的文件，捲動位置照舊；用工具列的箭頭或 Cmd+[、Cmd+]。「視窗」選單列出
  每個視窗的分頁。

## 在 GitHub 上編輯

![GitHub repository 開成工作區：檔案總管在分支選單下列出它的 Markdown 檔，其中一個開啟編輯，狀態列顯示 repository 與分支](docs/images/github.zh-TW.png)

- 用「檔案 > 開啟 GitHub Repository…」，或在視窗還沒有工作區時從檔案總管，把 **GitHub repository** 開成視窗的工作區。
  第一次使用時直接在那裡連線 GitHub 帳號，輸入 GitHub 顯示的代碼即可；「設定 > 連線 > GitHub」會列出 Polhem MD GitHub App 安裝在哪些帳號。
  接著挑一個 repository，檔案總管就會列出預設分支的 Markdown 檔，點選即可開啟編輯。點 repository 名稱下方或狀態列的分支
  可換分支：沒有修改的分頁跟著換，新分支沒有的檔案會關閉，有尚未提交修改的檔案留在原分支，分頁上會標示。
  再次開啟 repository 時會回到上次的分支。「提交…」
  （或 Cmd+S）會把變更 commit 到它的分支；分支須經 pull request 才能變更、或你沒有該 repository 的寫入權限時，
  變更會放到新分支（必要時在你的 fork 中）並開 pull request。尚未提交的變更會保留到你提交為止。以網址開啟的 GitHub
  檔案一律唯讀。
- repository 自己的圖片會顯示在預覽與匯出中，私有 repository 也一樣：以你的 GitHub 帳號讀取，帳號不會送到其他網站。

## 在 Google 雲端硬碟上編輯

- 用「檔案 > 開啟 Google 雲端硬碟檔案…」**開啟雲端硬碟上的 Markdown 檔**。瀏覽器會開啟 Google 的頁面：允許 Polhem MD 後，
  挑選一個或多個檔案，每個檔案各自在一個分頁中開啟編輯。第一次使用時也會一併連線你的 Google 帳號；「設定 > 連線」列出每個服務的連線狀態，
  點進 Google Drive 會顯示帳號，也能在那裡連線、重新連線或中斷連線。Polhem MD 只能存取你挑選的檔案與資料夾，以及它自己建立的項目，也看不到你的密碼。
- 用「檔案 > 開啟 Google 雲端硬碟資料夾…」或歡迎頁的按鈕，**把雲端硬碟上的資料夾開成工作區**，在 Google 的頁面上挑選資料夾。
  「檔案 > 新增 Google 雲端硬碟資料夾…」會建立一個：先挑選要放在哪個資料夾，取消則放在「我的雲端硬碟」，再輸入名稱。
  檔案總管會列出其中的 Markdown 檔與子資料夾，按重新整理或回到視窗時會重新列出；在那裡新增檔案會建在雲端硬碟上。
  雲端硬碟資料夾會列在最近使用中，搜尋面板也能搜尋其中的檔案：每個檔案只在內容變更後才從雲端硬碟重新讀取。
- Polhem MD 只向 Google 要求 `drive.file` 權限，只看得到它建立的項目與你挑選的項目，看不到雲端硬碟裡的其他內容，
  所以資料夾裡原有的檔案要挑選後才會列出：檔案總管的「匯入現有檔案…」
  會開啟 Google 的頁面，讓你挑選這些檔案或它們所在的子資料夾。Google 的頁面無法直接開在該資料夾；在其他地方挑到的檔案，
  或位在你沒挑選的子資料夾裡的檔案，會開在分頁中，並告訴你要挑選哪個資料夾才會列出。
- 修改會在你輸入時保存在這台電腦上，停止輸入約半分鐘、切換分頁或視窗，以及關閉檔案時上傳；按 Cmd+S 會立即上傳。
  在設定中關閉自動儲存時，只在按 Cmd+S 與關閉檔案時上傳。檔案的編碼與換行方式維持原樣。
- 如果你開啟後檔案在雲端硬碟上被改過，你的修改會存成備份檔，並開啟雲端硬碟上的版本，同時告訴你備份在哪裡。
  雲端硬碟上改過、這裡沒有修改的檔案，回到它時會顯示雲端硬碟上的版本。
- 離線或連線失效時，修改會留在這台電腦上，下次開啟檔案時會回來。Polhem MD 不會自行開啟瀏覽器：請到「設定 > 連線 > Google Drive」重新連線。
  中斷連線只會忘記這台電腦上的連線；同時提供的 Google 帳戶頁面可以在所有裝置上移除 Polhem MD 的存取權。
- 貼上或拖入雲端硬碟檔案的圖片，會上傳到檔案旁的 `images` 資料夾。Polhem MD 看不到不是它建立、也不是你挑選的 `images`
  資料夾，這時會另外建立一個同名資料夾。檔案旁 Polhem MD 能讀取的圖片會顯示在預覽中，其他圖片則顯示替代文字。
- 第一次對雲端硬碟檔案使用 AI 時，Polhem MD 會提醒你內容會送到你設定的模型。
- Polhem MD 在雲端硬碟上讀寫哪些資料、在這台電腦上保留什麼，寫在
  [隱私權政策](https://md.polhem.dev/zh-TW/privacy.html)中；「設定 > 連線 > Google Drive」也有它的連結。

## 與 AI 一起寫

![AI 對話提出修改，顯示在編輯器裡等你接受或拒絕](docs/images/ai-edits.zh-TW.png)

- **AI 對話**在文件旁（Cmd+Shift+J）。提問時會附上選取的文字或整份文件，或什麼都不附，在輸入框下方選擇。
  從側欄加入的檔案（按右鍵，選「加入 AI 對話」）也會一起送出，供模型參考。
- 用附件按鈕，或把檔案拖到對話上，就能在提問時附上圖片（PNG、JPEG、GIF、WebP）或 PDF，給能讀取它們的模型。
- 在對話中寫出網址並提問，模型就會讀取那個網頁，對話裡會顯示它讀了哪個網址。只會讀你寫出的網址，不會讀網頁裡
  提到的網址；網站拒絕程式讀取或需要登入時，會告訴你原因。
- 請它修改時，模型會提出修改，直接顯示在編輯器裡：原文劃上刪除線，下方是新的文字。可以逐一或一次全部接受、拒絕；
  在你決定之前文件不會變動，接受後按一次復原就能還原。閱讀模式下 AI 對話只摘要與討論文件，要它提出修改請切到編輯。
  從網址開啟的文件無法在這裡修改，用「另存新檔」存一份副本就能編輯。
- **用 AI 編輯**（Cmd+J）直接改寫選取的文字，或游標所在的段落：輸入指示，或選潤飾、縮短、擴寫、翻譯、
  修正文法、轉成表格等指令，再選擇接受、重試或捨棄。
- 常用的指示可以在設定裡存成自己的指令，並指定要用的模型；用 Cmd+J 或在對話中輸入 `/` 就能使用。
- AI 寫的文字會以紫色顯示，直到你修改為止，方便分辨。

### 連接模型

Polhem MD 沒有自己的伺服器：請求從你的電腦直接送到你設定的模型。在設定的「模型」頁，可以加入任何提供
OpenAI 相容 Chat Completions API 的服務，並有 OpenAI、Claude、Meta、OpenRouter、Ollama、LM Studio 的範本；在你電腦上執行的
本機模型不需要 key。不支援工具的模型仍可對話，只是無法提出修改或讀取網頁。

在有 Apple Intelligence 的 Mac 上（Apple Silicon、macOS 26 以上），「Apple Intelligence」範本使用 macOS 內建的模型：
不用安裝、不用 key，資料也不會離開電腦。它能提出修改，但不能讀取網頁或 PDF；可以讀取附加的文字檔（txt、md、csv、json），macOS 27 以上也能讀圖片；
它是 context 很短的小模型，適合摘要、詢問文件內容與小範圍修改選取的文字，不適合大幅改寫。
這個範本只在能執行它的 Mac 上出現；在 Windows、Linux 或較舊的 Mac 上，想要不用 key、資料不離開電腦的模型，可以用 Ollama 或 LM Studio。

API key 存在系統的憑證庫（macOS Keychain、Windows 認證管理員、Linux 的 Secret Service），不會寫進設定檔。
Linux 沒有密鑰環服務時，key 只在本次執行期間有效。

## 其他

- 介面有英文、繁體中文、簡體中文與日文，切換後立即生效。
- 淺色與深色主題，或跟隨系統。
- 可選文件字型（無襯線、襯線或等寬）、字級，以及閱讀寬度（標準、寬，或填滿整個窗格）。

![新視窗的歡迎頁，有「開啟資料夾…」、「開啟 GitHub Repository…」、「開啟雲端硬碟資料夾…」、「開啟檔案…」、最近的工作區與版本](docs/images/welcome.zh-TW.png)

## 快速鍵

| 動作 | macOS | Windows 與 Linux |
|------|-------|------------------|
| 閱讀／編輯 | Cmd+E | Ctrl+E |
| 在新分頁新增文件／新視窗 | Cmd+N / Cmd+Shift+N | Ctrl+N / Ctrl+Shift+N |
| 關閉分頁／視窗 | Cmd+W / Cmd+Shift+W | Ctrl+W / Ctrl+Shift+W |
| 下一個／上一個分頁 | Ctrl+Tab / Ctrl+Shift+Tab | Ctrl+Tab / Ctrl+Shift+Tab |
| 第一到第八個分頁／最後一個分頁 | Cmd+1 到 Cmd+8 / Cmd+9 | Ctrl+1 到 Ctrl+8 / Ctrl+9 |
| 分頁的上一頁／下一頁 | Cmd+[ / Cmd+] | Ctrl+[ / Ctrl+] |
| 開啟檔案／資料夾 | Cmd+O / Cmd+Shift+O | Ctrl+O / Ctrl+Shift+O |
| 開啟網址 | Cmd+L | Ctrl+L |
| 儲存／另存新檔 | Cmd+S / Cmd+Shift+S | Ctrl+S / Ctrl+Shift+S |
| 在編輯器旁顯示預覽 | Option+Cmd+P | Ctrl+Alt+P |
| 顯示或隱藏側欄 | Cmd+Shift+L | Ctrl+Shift+L |
| 尋找／取代 | Cmd+F / Option+Cmd+F | Ctrl+F / Ctrl+H |
| 在工作區或已開啟的分頁中尋找 | Cmd+Shift+F | Ctrl+Shift+F |
| 復原／重做 | Cmd+Z / Cmd+Shift+Z | Ctrl+Z / Ctrl+Shift+Z |
| 用 AI 編輯 | Cmd+J | Ctrl+J |
| 顯示或隱藏 AI 對話 | Cmd+Shift+J | Ctrl+Shift+J |
| 設定 | Cmd+, | Ctrl+, |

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

## 意見回饋

發現 bug 或有建議？歡迎到 GitHub [開 issue](https://github.com/polhem-dev/polhem-md/issues)，或在 App 裡選「說明 > 回報問題」。

## 授權

[MIT](LICENSE)
