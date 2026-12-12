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
});
const config = runtime.getConfig();
// The page's width at start picks the layout: the desktop's in a wide window, the phone's in a narrow one.
await runtime.runMain(config.mainAssemblyName, [globalThis.location.href, String(globalThis.innerWidth)]);
