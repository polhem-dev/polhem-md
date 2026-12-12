// Shows Google Picker for Polhem MD on Android and sends what was picked back to the app. See drive-picker.html.
'use strict';

const polhemPicker = (() => {
  // A browser key that only reaches the Picker API, and only from md.polhem.dev. Picker keys are public by design;
  // pages.yml writes it in from the repository's DRIVE_PICKER_API_KEY variable.
  const developerKey = '__DRIVE_PICKER_API_KEY__';
  // The Google Cloud project number, so the files picked are granted to Polhem MD's drive.file access.
  const appId = '342233969311';
  const markdown = 'text/markdown';
  const folder = 'application/vnd.google-apps.folder';

  // The texts' language for a language tag: Chinese by script or region, and other languages by their first part.
  function languageOf(tag) {
    if (!tag.startsWith('zh')) {
      return tag.slice(0, 2);
    }
    return /(TW|HK|MO|Hant)/i.test(tag) ? 'zh-TW' : 'zh-CN';
  }

  const texts = {
    en: { loading: 'Opening Google Drive…', picked: 'Done. Back to Polhem MD.', cancelled: 'Nothing picked.', failed: 'Google Drive could not be opened.', back: 'Back to Polhem MD' },
    'zh-TW': { loading: '正在開啟 Google 雲端硬碟…', picked: '已選好。請回到 Polhem MD。', cancelled: '沒有選取任何項目。', failed: '無法開啟 Google 雲端硬碟。', back: '回到 Polhem MD' },
    'zh-CN': { loading: '正在打开 Google 云端硬盘…', picked: '已选好。请回到 Polhem MD。', cancelled: '没有选择任何项目。', failed: '无法打开 Google 云端硬盘。', back: '回到 Polhem MD' },
    ja: { loading: 'Google ドライブを開いています…', picked: '選択しました。Polhem MD に戻ってください。', cancelled: '何も選択されませんでした。', failed: 'Google ドライブを開けませんでした。', back: 'Polhem MD に戻る' },
  };

  // The fragment is read once and taken off the address, so the token stays out of the history.
  const params = new URLSearchParams(location.hash.slice(1));
  history.replaceState(null, '', location.pathname);
  const token = params.get('token') || '';
  const pick = params.get('pick') || 'files';
  const state = params.get('state') || '';
  const lang = params.get('hl') || navigator.language || 'en';
  const text = texts[lang] || texts[languageOf(lang)] || texts.en;
  document.documentElement.lang = lang;

  function show(message, back) {
    document.getElementById('message').textContent = message;
    const link = document.getElementById('back');
    if (back) {
      link.textContent = text.back;
      link.href = back;
      link.hidden = false;
    }
  }

  // Back to the app with the outcome. The intent address names the app's package, so no other app gets it.
  function finish(result, ids) {
    const query = new URLSearchParams({ state, result });
    if (ids.length > 0) {
      query.set('ids', ids.join(','));
    }
    const back = `intent://drive-picked?${query}#Intent;scheme=polhemmd;package=dev.polhem.md;end`;
    const messages = { picked: text.picked, cancelled: text.cancelled };
    show(messages[result] || text.failed, back);
    location.href = back;
  }

  function view() {
    const docs = new google.picker.DocsView(google.picker.ViewId.DOCS).setIncludeFolders(true);
    if (pick === 'folder') {
      return docs.setMimeTypes(folder).setSelectFolderEnabled(true);
    }
    if (pick === 'filesAndFolders') {
      return docs.setMimeTypes(`${markdown},${folder}`).setSelectFolderEnabled(true);
    }
    return docs.setMimeTypes(markdown);
  }

  function open() {
    const builder = new google.picker.PickerBuilder()
      .setOAuthToken(token)
      .setDeveloperKey(developerKey)
      .setAppId(appId)
      .setOrigin(location.origin)
      .setLocale(lang)
      .addView(view())
      .setCallback((data) => {
        const action = data[google.picker.Response.ACTION];
        if (action === google.picker.Action.PICKED) {
          finish('picked', data[google.picker.Response.DOCUMENTS].map((doc) => doc[google.picker.Document.ID]));
        } else if (action === google.picker.Action.CANCEL) {
          finish('cancelled', []);
        }
      });
    if (pick !== 'folder') {
      builder.enableFeature(google.picker.Feature.MULTISELECT_ENABLED);
    }
    builder.build().setVisible(true);
  }

  show(text.loading);
  return {
    load() {
      if (!token || !state) {
        show(text.failed);
        return;
      }
      gapi.load('picker', { callback: open, onerror: () => finish('failed', []) });
    },
  };
})();
