// The page shows the app loading until the app draws, and says so when it cannot start (polhem-dev/polhem-md#303).
// It is a classic script, so it runs and can show the failure even when main.js or the runtime fails to load. The app's
// own language setting is not read yet, so the words follow the browser's language.
(() => {
    const texts = {
        en: { loading: 'Loading…', title: "Polhem MD couldn't start", text: "The browser may be too old, or the page didn't finish downloading.", reload: 'Reload', desktop: 'Use the desktop app', site: '' },
        'zh-TW': { loading: '載入中…', title: 'Polhem MD 無法啟動', text: '瀏覽器可能太舊，或網頁沒有下載完整。', reload: '重新載入', desktop: '改用桌面版', site: 'zh-TW/' },
        'zh-CN': { loading: '加载中…', title: 'Polhem MD 无法启动', text: '浏览器可能太旧，或网页没有下载完整。', reload: '重新加载', desktop: '改用桌面版', site: 'zh-CN/' },
        ja: { loading: '読み込み中…', title: 'Polhem MD を起動できませんでした', text: 'ブラウザーが古いか、ページを最後までダウンロードできなかった可能性があります。', reload: '再読み込み', desktop: 'デスクトップ版を使う', site: 'ja/' },
    };
    const pick = language => {
        const name = language.toLowerCase();
        if (name.startsWith('zh')) {
            return /hans|-cn|-sg/.test(name) ? texts['zh-CN'] : texts['zh-TW'];
        }
        return name.startsWith('ja') ? texts.ja : texts.en;
    };
    const t = pick(globalThis.navigator.language || 'en');
    const element = id => globalThis.document.getElementById(id);
    element('splash-text').textContent = t.loading;
    element('splash-failed-title').textContent = t.title;
    element('splash-failed-text').textContent = t.text;
    element('splash-reload').textContent = t.reload;
    element('splash-desktop').textContent = t.desktop;
    element('splash-desktop').href = `https://md.polhem.dev/${t.site}`;
    element('splash-reload').addEventListener('click', () => globalThis.location.reload());

    let started = false;
    const splash = {
        progress(share) {
            const percent = Math.round(Math.min(Math.max(share, 0), 1) * 100);
            element('splash-progress').style.width = `${percent}%`;
            element('splash-text').textContent = `${t.loading} ${percent}%`;
        },
        started() {
            started = true;
            element('splash').remove();
        },
        failed() {
            if (started) {
                return;
            }
            element('splash-name').hidden = true;
            element('splash-loading').hidden = true;
            element('splash-failed').hidden = false;
        },
    };
    globalThis.polhemSplash = splash;
    if (typeof WebAssembly !== 'object') {
        splash.failed();
    }
    // An error before the app draws, in main.js or in the runtime, means it did not start. A module that fails to load,
    // main.js or one it imports, is reported on its script element only. This script comes after that element and still
    // runs before it, as a module waits for the page to be parsed.
    element('main').addEventListener('error', () => splash.failed());
    globalThis.addEventListener('error', () => splash.failed());
    globalThis.addEventListener('unhandledrejection', () => splash.failed());
})();
