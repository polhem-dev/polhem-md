import { dotnet } from './_framework/dotnet.js';

// While an input method composes, the browser still sends keydown for each key, with isComposing set or key code 229.
// Avalonia.Browser 12.x writes the key of an unhandled keydown as text, so the Latin letters typed into the input
// method would land in the editor. Those keydowns are kept from Avalonia here; the composed text still arrives through
// compositionend.
let keyTask = false;
globalThis.addEventListener('keydown', event => {
    if (event.isComposing || event.keyCode === 229) {
        event.stopImmediatePropagation();
    }
    // Ctrl+Cmd+Space opens the macOS emoji picker as the keydown's default action, which Avalonia.Browser prevents for a
    // key it reports as handled. The key is kept from Avalonia so the browser opens the picker (#344).
    if (event.code === 'Space' && event.ctrlKey && event.metaKey && !event.altKey && !event.shiftKey) {
        event.stopImmediatePropagation();
    }
    // The browser inserts a typed key's text in the task that delivers its keydown, so this marks that task.
    keyTask = true;
    setTimeout(() => keyTask = false);
}, { capture: true });

// Avalonia.Browser 12.x hands .NET the kind of a beforeinput but not its text, so text the browser inserts with no key
// press of its own never reaches the app: the emoji picker inserts that way when no input method is composing (#344).
// Such an insert goes to Avalonia as the end of a composition, whose text it does insert. A key's own text, and an input
// method's, go through as before.
globalThis.addEventListener('beforeinput', event => {
    if (event.inputType === 'insertText' && event.data && !event.isComposing && !keyTask
        && event.target instanceof HTMLElement && event.target.classList.contains('avalonia-input-element')) {
        event.preventDefault();
        event.stopImmediatePropagation();
        event.target.dispatchEvent(new CompositionEvent('compositionend', { data: event.data, bubbles: true, cancelable: true }));
    }
}, { capture: true });

// The app's data folder lives in the runtime's in-memory file system, so its files are kept in IndexedDB, one record
// per file by its path in the folder, as base64. The keys and sign-ins the user lets the app keep go to localStorage.
let database;
const openDatabase = () => database ??= new Promise((resolve, reject) => {
    const request = indexedDB.open('polhem-md', 1);
    request.onupgradeneeded = () => request.result.createObjectStore('files');
    request.onsuccess = () => resolve(request.result);
    request.onerror = () => reject(request.error);
});
const inFiles = async (mode, act) => {
    const db = await openDatabase();
    return new Promise((resolve, reject) => {
        const transaction = db.transaction('files', mode);
        const result = act(transaction.objectStore('files'));
        transaction.oncomplete = () => resolve(result());
        transaction.onerror = () => reject(transaction.error);
    });
};
const dataImports = {
    loadFiles: () => inFiles('readonly', store => {
        const keys = store.getAllKeys();
        const values = store.getAll();
        return () => JSON.stringify(Object.fromEntries(keys.result.map((key, i) => [key, values.result[i]])));
    }),
    putFile: (path, base64) => inFiles('readwrite', store => { store.put(base64, path); return () => undefined; }),
    deleteFile: path => inFiles('readwrite', store => { store.delete(path); return () => undefined; }),
    getItem: key => globalThis.localStorage.getItem(key),
    setItem: (key, value) => globalThis.localStorage.setItem(key, value),
    removeItem: key => globalThis.localStorage.removeItem(key),
};

// WebKit, which is Safari and every browser on iOS, keeps Google's cookies from the frame of Google Picker, which then says
// that it cannot access the account (polhem-dev/polhem-md#400). No feature tells this, so it goes by the browser's maker.
const picksInPopup = () => globalThis.navigator.vendor === 'Apple Computer, Inc.';

// Google Picker, which picks the Drive files the app may reach with its drive.file access. Google serves its script, so
// it is loaded the first time the user picks. The promise ends with the picked IDs joined by commas, or an empty string
// when the user closed the picker.
let pickerScript;
const loadPicker = () => pickerScript ??= new Promise((resolve, reject) => {
    const script = globalThis.document.createElement('script');
    script.src = 'https://apis.google.com/js/api.js';
    script.onload = () => globalThis.gapi.load('picker', { callback: resolve, onerror: () => reject(new Error('Google Picker did not load.')) });
    script.onerror = () => { pickerScript = undefined; reject(new Error('Google Picker did not load.')); };
    globalThis.document.head.append(script);
});
const pickFromDrive = async (token, developerKey, appId, pick, locale) => {
    await loadPicker();
    const picker = globalThis.google.picker;
    const markdown = 'text/markdown';
    const folder = 'application/vnd.google-apps.folder';
    const docs = new picker.DocsView(picker.ViewId.DOCS).setIncludeFolders(true);
    if (pick === 'folder') {
        docs.setMimeTypes(folder).setSelectFolderEnabled(true);
    } else if (pick === 'filesAndFolders') {
        docs.setMimeTypes(`${markdown},${folder}`).setSelectFolderEnabled(true);
    } else {
        docs.setMimeTypes(markdown);
    }
    return new Promise(resolve => {
        const builder = new picker.PickerBuilder()
            .setOAuthToken(token)
            .setDeveloperKey(developerKey)
            .setAppId(appId)
            .setOrigin(globalThis.location.origin)
            .setLocale(locale)
            .addView(docs)
            .setCallback(data => {
                const action = data[picker.Response.ACTION];
                if (action === picker.Action.PICKED) {
                    resolve(data[picker.Response.DOCUMENTS].map(doc => doc[picker.Document.ID]).join(','));
                } else if (action === picker.Action.CANCEL) {
                    resolve('');
                }
            });
        if (pick !== 'folder') {
            builder.enableFeature(picker.Feature.MULTISELECT_ENABLED);
        }
        builder.build().setVisible(true);
    });
};

// The sign-in service that keeps the GitHub and the Google sign-in, each in a cookie of its own; maintainers/auth-service.md describes it.
// One request of a sign-in runs at a time across the browser's tabs, as GitHub's refresh token works once and a refresh
// that ends after a sign-out would sign the user in again. With keepalive, closing the page does not stop a refresh half way.
// A request that waited for its turn is not sent when the mark the app keeps under markKey is no longer whileMark.
const postToAuthService = (address, body, markKey, whileMark) => {
    const post = async () => {
        if (whileMark && globalThis.localStorage.getItem(markKey) !== whileMark) {
            return JSON.stringify({ status: 409, body: '' });
        }
        const response = await fetch(address, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body,
            credentials: 'include',
            keepalive: true,
            signal: AbortSignal.timeout(40_000),
        });
        return JSON.stringify({ status: response.status, body: await response.text() });
    };
    return navigator.locks ? navigator.locks.request(markKey, post) : post();
};

// The runtime loads the resources of the browser's language only, and the app switches language while it runs.
// The loading screen of index.html shows the runtime's files arriving, and the app's fonts take the rest of the bar.
const runtime = await dotnet
    .withConfig({ loadAllSatelliteResources: true })
    .withModuleConfig({ onDownloadResourceProgress: (loaded, total) => globalThis.polhemSplash?.progress(0.9 * loaded / total) })
    .withApplicationArgumentsFromQuery()
    .create();
globalThis.polhemSplash?.progress(0.9);
// The app names the document shown in the browser's tab.
// Without the File System Access API (Safari, Firefox), a picked file cannot be written back: saving downloads one.
runtime.setModuleImports('main.js', {
    setTitle: title => { globalThis.document.title = title; },
    setLanguage: language => { globalThis.document.documentElement.lang = language; },
    appStarted: () => globalThis.polhemSplash?.started(),
    canSaveInPlace: () => 'showSaveFilePicker' in globalThis,
    pickFromDrive,
    picksInPopup,
    postToAuthService,
    ...dataImports,
});
// The service worker caches the app's files, so that an installed app starts without the network (polhem-dev/polhem-md#297).
// The files this page loaded before the worker took it over are sent to it to cache, and sent again when a worker of a
// new release asks for them, as it starts with an empty cache.
if ('serviceWorker' in globalThis.navigator) {
    const workers = globalThis.navigator.serviceWorker;
    const sendLoadedFiles = worker => worker?.postMessage({
        cache: [globalThis.location.href.split('?')[0], ...globalThis.performance.getEntriesByType('resource').map(entry => entry.name)],
    });
    workers.addEventListener('message', event => {
        if (event.origin === globalThis.location.origin && event.data === 'send-loaded-files') {
            sendLoadedFiles(event.source);
        }
    });
    workers.startMessages();
    // Registering waits only for the worker's script, not for it to install, and the app starts whether or not it
    // installs. A worker that activates asks this page for its files through the message above.
    // The worker's own scripts are checked against the server, not the HTTP cache, so a release is noticed at once.
    try {
        await workers.register('./sw.js', { updateViaCache: 'none' });
    } catch (error) {
        console.warn('No service worker:', error);
    }
}
// The script of the sign-in popups is fetched early, so that the service worker has it: Polhem.OAuth2.Wasm loads it at the
// first sign-in, and does not try again when that fails (polhem-dev/polhem-oauth2#74). It is not imported here, as a
// browser may remember a failed import, and it is read to the end, or it is not among the files sent to the worker.
fetch('./_content/Polhem.OAuth2.Wasm/popup.js').then(response => response.arrayBuffer()).catch(error => console.warn('No sign-in popup:', error));
const config = runtime.getConfig();
// Leaving or reloading the page asks first while a document has changes that would be lost (polhem-dev/polhem-md#302).
const exports = await runtime.getAssemblyExports(config.mainAssemblyName);
globalThis.addEventListener('beforeunload', event => {
    if (exports.PolhemMd.BrowserApp.HasChangesToLose()) {
        event.preventDefault();
    }
});
// The page's width at start picks the layout: the desktop's in a wide window, the phone's in a narrow one. On a Mac
// the app takes Cmd for its commands rather than Ctrl (polhem-dev/polhem-md#311).
await runtime.runMain(config.mainAssemblyName, [globalThis.location.href, String(globalThis.innerWidth), String(/Mac|iPhone|iPad/.test(globalThis.navigator.platform))]);
