import { dotnet } from './_framework/dotnet.js';

// While an input method composes, the browser still sends keydown for each key, with isComposing set or key code 229.
// Avalonia.Browser 12.x writes the key of an unhandled keydown as text, so the Latin letters typed into the input
// method would land in the editor. Those keydowns are kept from Avalonia here; the composed text still arrives through
// compositionend.
globalThis.addEventListener('keydown', event => {
    if (event.isComposing || event.keyCode === 229) {
        event.stopImmediatePropagation();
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

// The runtime loads the resources of the browser's language only, and the app switches language while it runs.
const runtime = await dotnet
    .withConfig({ loadAllSatelliteResources: true })
    .withApplicationArgumentsFromQuery()
    .create();
// The app names the document shown in the browser's tab.
// Without the File System Access API (Safari, Firefox), a picked file cannot be written back: saving downloads one.
runtime.setModuleImports('main.js', {
    setTitle: title => { globalThis.document.title = title; },
    canSaveInPlace: () => 'showSaveFilePicker' in globalThis,
    ...dataImports,
});
const config = runtime.getConfig();
// The page's width at start picks the layout: the desktop's in a wide window, the phone's in a narrow one.
await runtime.runMain(config.mainAssemblyName, [globalThis.location.href, String(globalThis.innerWidth)]);
