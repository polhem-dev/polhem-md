// The service worker that makes the web app installable and lets it start without the network (polhem-dev/polhem-md#297).
//
// - Files whose name carries a hash of their content (the runtime and the assemblies under _framework/), the fonts and
//   the icons are taken from the cache first: a release that changes one gives it another name, and the fonts are
//   pinned to a SHA-256 by the build.
// - Every other file of the app (the page, main.js, _framework/dotnet.js, which lists the hashed files) comes from the
//   network first, and from the cache only when the network fails. So the app starts the version deployed last, and a
//   new release reaches an installed app at its next start. The browser is asked to check its HTTP cache with the
//   server, as GitHub Pages lets it keep a file ten minutes (polhem-dev/polhem-md#331).
// - Requests to other sites (Google, GitHub, AI models) are left to the browser.
//
// The cache is named after the release, which sw-version.js, written by the build, gives. A new release changes that
// file, so the browser installs this worker again, and the old release's cache is deleted.
importScripts('./sw-version.js');

const cacheName = `polhem-md-${self.appVersion}`;
const scope = self.registration.scope;
const hashed = /\/_framework\/.+\.[a-z0-9]{8,}\.[a-z]+$/;
const pinned = /\/(fonts|icons)\//;
// Where a sign-in's popup ends. Its address holds what the user picked on Google Drive, so it is not to be stored.
const callback = /\/callback\.html$/;

self.addEventListener('install', () => self.skipWaiting());

self.addEventListener('activate', event => {
    event.waitUntil((async () => {
        const names = await caches.keys();
        await Promise.all(names.filter(name => name.startsWith('polhem-md-') && name !== cacheName).map(name => caches.delete(name)));
        await self.clients.claim();
        // The pages of the release before have their files in the cache just deleted; they send their addresses again.
        for (const client of await self.clients.matchAll({ type: 'window' })) {
            client.postMessage('send-loaded-files');
        }
    })());
});

const store = async (request, response) => {
    if (response.ok && response.type === 'basic') {
        const cache = await caches.open(cacheName);
        await cache.put(request, response.clone());
    }
    return response;
};

const cacheFirst = async request => (await caches.match(request)) ?? store(request, await fetch(request));

// A navigation cannot be fetched again with options of its own, so it is fetched by its address.
const revalidate = request => fetch(request.mode === 'navigate' ? request.url : request, { cache: 'no-cache' });

const networkFirst = async request => {
    try {
        return await store(request, await revalidate(request));
    } catch (error) {
        // The page is opened with the arguments in its query, which a page from the cache may not have had.
        const cached = await caches.match(request, { ignoreSearch: request.mode === 'navigate' });
        if (cached) {
            return cached;
        }
        throw error;
    }
};

self.addEventListener('fetch', event => {
    const request = event.request;
    if (request.method !== 'GET' || !request.url.startsWith(scope)) {
        return;
    }
    const path = new URL(request.url).pathname;
    if (callback.test(path)) {
        return;
    }
    event.respondWith(hashed.test(path) || pinned.test(path) ? cacheFirst(request) : networkFirst(request));
});

// The page loads most of its files before this worker controls it, the first time it opens; it sends their addresses
// once the worker is ready, and when the worker asks for them, so they are in the cache for a start without the network.
self.addEventListener('message', event => {
    // Only the app's own pages send this; their origin is the worker's.
    if (event.origin !== self.location.origin || !Array.isArray(event.data?.cache)) {
        return;
    }
    event.waitUntil(Promise.all(event.data.cache
        .filter(url => typeof url === 'string' && url.startsWith(scope))
        .map(async url => {
            if (await caches.match(url)) {
                return;
            }
            try {
                // The files are in the browser's HTTP cache already, so this rarely reaches the network.
                await store(new Request(url), await fetch(url));
            } catch {
                // A file that cannot be fetched now is cached when the page asks for it next.
            }
        })));
});
