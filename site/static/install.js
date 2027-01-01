// Installing RBI Seedgen as an app from the website, and playing it offline.
//   - registers the service worker (sw.js) so the game works with no connection;
//   - shows an Install button where the browser offers one (Chrome, Edge and others on Android, Windows, macOS,
//     Linux, FreeBSD and ChromeOS), and the steps for Safari on iPhone, iPad and Mac, which has no button to offer;
//   - hides the section inside the installed app and inside the downloaded apps.
(function () {
  'use strict';
  var box = document.getElementById('app');
  var inApp = !!window.__TAURI__ || !!window.__TAURI_INTERNALS__ || !!window.__EDX_APP__;      // the downloaded apps
  var nav = window.navigator;
  var standalone = nav.standalone === true || (window.matchMedia && window.matchMedia('(display-mode: standalone)').matches);

  var local = location.hostname === 'localhost' || location.hostname === '127.0.0.1';      // for the tests
  if (!inApp && nav.serviceWorker && nav.serviceWorker.register && (location.protocol === 'https:' || local)) {
    window.addEventListener('load', function () { nav.serviceWorker.register('sw.js').then(null, function () {}); });
  }
  if (!box) return;
  function gone() {
    box.hidden = true; box.style.display = 'none';
    var links = document.querySelectorAll('a[href="#app"]');
    for (var i = 0; i < links.length; i++) links[i].style.display = 'none';
  }
  if (inApp || standalone) { gone(); return; }

  var button = document.getElementById('install-btn'), how = document.getElementById('install-how');
  var ua = nav.userAgent || '';
  var apple = /iPhone|iPad|iPod/.test(ua) || (/Macintosh/.test(ua) && nav.maxTouchPoints > 1);   // iPadOS says it is a Mac
  var macSafari = /Macintosh/.test(ua) && /Safari\//.test(ua) && !/Chrome|Chromium|Edg|OPR|Firefox/.test(ua) && !apple;
  if (how) {
    if (apple) how.innerHTML = 'On iPhone and iPad: tap <b>Share</b>, then <b>Add to Home Screen</b>. In Safari this works on any version; other browsers need iOS 16.4 or newer.';
    else if (macSafari) how.innerHTML = 'In Safari on a Mac (macOS 14 or newer): <b>File</b>, then <b>Add to Dock</b>.';
    else if (/Android/.test(ua)) how.innerHTML = 'On Android: open your browser\u2019s menu and choose <b>Install app</b> or <b>Add to Home screen</b>.';
    else how.innerHTML = 'In Chrome, Edge, Brave or Vivaldi: use the install button at the end of the address bar, or the menu\u2019s <b>Install RBI Seedgen</b>.';
  }
  var offer = null;
  window.addEventListener('beforeinstallprompt', function (e) {
    e.preventDefault(); offer = e;
    if (button) button.hidden = false;
  });
  if (button) button.addEventListener('click', function () {
    if (!offer) return;
    offer.prompt();
    var done = function () { offer = null; button.hidden = true; };
    if (offer.userChoice && offer.userChoice.then) offer.userChoice.then(done, done); else done();
  });
  window.addEventListener('appinstalled', gone);
})();
