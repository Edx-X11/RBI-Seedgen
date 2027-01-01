// RBI Seedgen's service worker: keeps the site's own files on the device so the installed app opens with no
// connection. Files are served from the copy on the device and refreshed in the background, so a new version
// shows the next time the app is opened. Anything outside this list (the VRChat listing, downloads) is left alone.
var CACHE = 'rbi-seedgen-1';
var FILES = [
  './',
  'manifest.webmanifest',
  'static/img/apple-touch-icon.png',
  'static/img/favicon-32.png',
  'static/img/seedgen.svg',
  'static/fonts/Gelasio.woff',
  'static/fonts/SourceSans3.woff',
  'static/base.css',
  'static/app.css',
  'static/edx-load.css',
  'static/compat.css',
  'static/old.js',
  'static/edx-load.js',
  'static/edx-logo.png',
  'static/img/icon-64.png',
  'static/seedgen.js',
  'static/app.js',
  'static/theme.js',
  'static/install.js',
  'static/fonts/Gelasio-Italic.woff',
  'static/fonts/SourceSans3-Italic.woff',
  'static/fonts/AnonymousPro.woff',
  'static/img/icon-192.png',
  'static/img/icon-512.png',
  'static/img/maskable-512.png'
];

self.addEventListener('install', function (event) {
  event.waitUntil(caches.open(CACHE).then(function (cache) { return cache.addAll(FILES); }).then(function () { return self.skipWaiting(); }));
});

self.addEventListener('activate', function (event) {
  event.waitUntil(caches.keys().then(function (names) {
    return Promise.all(names.map(function (name) { return name !== CACHE && name.indexOf('rbi-seedgen-') === 0 ? caches.delete(name) : null; }));
  }).then(function () { return self.clients.claim(); }));
});

self.addEventListener('fetch', function (event) {
  var request = event.request;
  if (request.method !== 'GET') return;
  var url = new URL(request.url), scope = new URL(self.registration.scope);
  if (url.origin !== scope.origin) return;
  var path = url.pathname.slice(scope.pathname.length);
  var page = path === '' || path === 'index.html';
  if (!page && path !== 'manifest.webmanifest' && path.indexOf('static/') !== 0) return;
  var key = page ? scope.href : request;      // the page is kept once, whatever is after the "?"
  event.respondWith(caches.open(CACHE).then(function (cache) {
    return cache.match(key).then(function (kept) {
      var fresh = fetch(request).then(function (response) {
        if (response && response.ok) cache.put(key, response.clone());
        return response;
      });
      if (kept) { fresh.catch(function () {}); return kept; }
      return fresh;
    });
  }));
});
