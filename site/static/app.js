// RBI Seedgen website: tabs, results, the vault, downloads and the release line. The seed maths is in seedgen.js.
(function () {
  'use strict';
  var S = window.Seedgen;
  var $ = function (q) { return document.querySelector(q); };
  var VAULT_KEY = 'seedgen-vault';
  var current = [];   // [{ seed: BigInt, from: string|null, label?: string }]

  function toast(text) {
    var t = $('#toast');
    t.textContent = text; t.hidden = false;
    clearTimeout(toast.timer); toast.timer = setTimeout(function () { t.hidden = true; }, 1800);
  }
  function copy(text) {
    (navigator.clipboard ? navigator.clipboard.writeText(text) : Promise.reject())
      .then(function () { toast('Copied ' + text); })
      .catch(function () { toast('Select it and copy: ' + text); });
  }
  document.addEventListener('click', function (e) {
    var b = e.target.closest('[data-copy]');
    if (b) copy($(b.dataset.copy).textContent.trim());
  });

  // ---------------------------------------------------------------- the vault (this browser only)
  function loadVault() { try { return JSON.parse(localStorage.getItem(VAULT_KEY)) || []; } catch (e) { return []; } }
  function storeVault(v) { try { localStorage.setItem(VAULT_KEY, JSON.stringify(v)); } catch (e) { toast('Your browser isn’t letting this page save.'); } }
  function save(seed, from) {
    var v = loadVault(), s = String(seed);
    if (v.some(function (x) { return x.seed === s; })) { toast('Already in your vault'); return; }
    v.unshift({ seed: s, from: from || null, note: '', saved: new Date().toISOString().slice(0, 10) });
    storeVault(v); drawVault(); toast('Saved to your vault');
  }
  function drawVault() {
    var v = loadVault(), list = $('#vault-list');
    list.textContent = '';
    v.forEach(function (x, i) {
      var li = row(x.seed, x.from ? { text: x.from, label: /^seed of the day/.test(x.from) ? '' : 'Type' } : null, [
        ['Copy', function () { copy(x.seed); }],
        ['Remove', function () { var w = loadVault(); w.splice(i, 1); storeVault(w); drawVault(); }]
      ]);
      var note = document.createElement('label');
      note.className = 'noteinput';
      note.innerHTML = '<span class="sr">Note</span>';
      var input = document.createElement('input');
      input.type = 'text'; input.placeholder = 'A note: what was there, which server…'; input.value = x.note || ''; input.maxLength = 200;
      input.addEventListener('change', function () { var w = loadVault(); if (w[i]) { w[i].note = input.value; storeVault(w); } });
      note.appendChild(input);
      li.appendChild(note);
      list.appendChild(li);
    });
    $('#vault-empty').hidden = v.length > 0;
    $('#vault-actions').hidden = v.length === 0;
  }

  // ---------------------------------------------------------------- results
  function row(seed, from, actions) {
    var li = document.createElement('li');
    var s = document.createElement('span'); s.className = 'seed'; s.textContent = String(seed); li.appendChild(s);
    var acts = document.createElement('div'); acts.className = 'acts';
    actions.forEach(function (a) {
      var b = document.createElement('button'); b.type = 'button'; b.className = 'btn btn-quiet btn-small'; b.textContent = a[0];
      b.addEventListener('click', a[1]); acts.appendChild(b);
    });
    li.appendChild(acts);
    if (from) {
      var f = document.createElement('span'); f.className = 'from';
      f.append((from.label == null ? 'Type' : from.label) + (from.label === '' ? '' : ' '));
      var c = document.createElement('code'); c.textContent = from.text; f.appendChild(c);
      li.appendChild(f);
    }
    return li;
  }
  function show(entries) {
    current = entries;
    var list = $('#results');
    list.textContent = '';
    entries.forEach(function (e) {
      list.appendChild(row(e.seed, e.from ? { text: e.from, label: e.label } : null, [
        ['Copy', function () { copy(String(e.seed)); }],
        ['Save', function () { save(e.seed, e.from); }]
      ]));
    });
    list.hidden = entries.length === 0;
    $('#export').hidden = entries.length === 0;
  }

  // ---------------------------------------------------------------- from text
  function explain() {
    var text = $('#text-in').value, seed = S.fromText(text);
    $('#props-seed').textContent = seed === null ? 'random' : String(seed);
    if (seed === null) {
      $('#text-seed').textContent = 'random';
      $('#text-why').textContent = 'An empty box: Minecraft picks a random seed.';
      return;
    }
    $('#text-seed').textContent = String(seed);
    var trimmed = S.javaStrip(text), why = $('#text-why');
    why.textContent = '';
    if (S.isNumeric(text)) why.append('A whole number, so Minecraft uses it as it is.');
    else {
      var b = document.createElement('b'); b.textContent = 'Text';
      why.append(b, ', so Minecraft uses its hash. Type it exactly: capitals, spaces and punctuation all count.');
    }
    if (trimmed !== text) why.append(' Spaces at the ends are ignored.');
    if (/[   ]/.test(trimmed)) why.append(' It has a no-break space, which changes the seed.');
  }
  $('#text-in').addEventListener('input', explain);
  $('#text-save').addEventListener('click', function () {
    var t = $('#text-in').value, s = S.fromText(t);
    if (s !== null) save(s, S.javaStrip(t));
  });

  // ---------------------------------------------------------------- phrase, random, daily
  function count(id, max) { var n = parseInt($(id).value, 10); return Math.max(1, Math.min(max, n || 1)); }
  $('#phrase-go').addEventListener('click', function () {
    var out = [];
    for (var i = 0, n = count('#phrase-n', 50); i < n; i++) { var p = S.phrase(); out.push({ seed: S.fromText(p), from: p }); }
    show(out);
  });
  $('#random-go').addEventListener('click', function () {
    show(S.randomMany(count('#random-n', 1000)).map(function (s) { return { seed: s, from: null }; }));
  });
  $('#daily-go').addEventListener('click', async function () {
    var start = $('#daily-in').value || S.todayUTC(), out = [];
    for (var n = 0; n < 7; n++) {
      var d = new Date(start + 'T00:00:00Z'); d.setUTCDate(d.getUTCDate() + n);
      var iso = d.toISOString().slice(0, 10);
      out.push({ seed: await S.daily(iso), from: iso, label: 'Seed of the day for' });
    }
    show(out);
  });

  // tabs
  var tabs = Array.prototype.slice.call(document.querySelectorAll('[role=tab]'));
  function pick(tab) {
    tabs.forEach(function (t) {
      var on = t === tab;
      t.setAttribute('aria-selected', on); t.tabIndex = on ? 0 : -1;
      document.getElementById(t.getAttribute('aria-controls')).hidden = !on;
    });
    show([]);
    if (tab.id === 't-phrase') $('#phrase-go').click();
    if (tab.id === 't-random') $('#random-go').click();
    if (tab.id === 't-daily') $('#daily-go').click();
  }
  tabs.forEach(function (t, i) {
    t.addEventListener('click', function () { pick(t); });
    t.addEventListener('keydown', function (e) {
      var d = e.key === 'ArrowRight' ? 1 : e.key === 'ArrowLeft' ? -1 : 0;
      if (d) { var n = tabs[(i + d + tabs.length) % tabs.length]; n.focus(); pick(n); }
    });
  });

  // ---------------------------------------------------------------- downloads
  async function download(format, entries, name) {
    var data = await S.exportFile(format, entries);
    var f = S.FORMATS[format];
    var url = URL.createObjectURL(new Blob([data], { type: f.type }));
    var a = document.createElement('a'); a.href = url; a.download = name + '.' + f.ext;
    document.body.appendChild(a); a.click(); a.remove();
    setTimeout(function () { URL.revokeObjectURL(url); }, 2000);
  }
  $('#dl-results').addEventListener('click', function () {
    download($('#fmt').value, current.map(function (e) { return { seed: e.seed, from: e.from }; }), 'seeds');
  });
  $('#dl-vault').addEventListener('click', function () {
    download($('#vfmt').value, loadVault().map(function (x) { return { seed: BigInt(x.seed), from: x.note ? (x.from ? x.from + ' (' + x.note + ')' : x.note) : x.from }; }), 'seed-vault');
  });

  // ---------------------------------------------------------------- seed of the day
  (async function () {
    var iso = S.todayUTC(), seed = await S.daily(iso);
    $('#today-seed').textContent = String(seed);
    $('#today-date').textContent = new Date(iso + 'T12:00:00Z').toLocaleDateString(undefined, { day: 'numeric', month: 'long', year: 'numeric', timeZone: 'UTC' });
    $('#today-save').addEventListener('click', function () { save(seed, 'seed of the day ' + iso); });
    $('#daily-in').value = iso;
  })();

  // newest release of the jar, never claiming one that isn't there
  fetch('https://api.github.com/repos/Edx-X11/RBI-Seedgen/releases/latest', { headers: { Accept: 'application/vnd.github+json' } })
    .then(function (r) { return r.status === 404 ? null : r.ok ? r.json() : Promise.reject(); })
    .then(function (rel) {
      var line = $('#release-line'), jar = rel && (rel.assets || []).find(function (a) { return /^seedgen-.*\.jar$/.test(a.name); });
      line.textContent = '';
      if (!jar) { line.textContent = 'No release has been published yet, so build it with the two lines below.'; return; }
      var a = document.createElement('a'); a.href = jar.browser_download_url; a.textContent = jar.name;
      line.append('Download ', a, ' from ' + (rel.name || rel.tag_name) + ' and run it with Java 21.');
    })
    .catch(function () { $('#release-line').innerHTML = 'Couldn’t reach GitHub just now: see <a href="https://github.com/Edx-X11/RBI-Seedgen/releases">the releases page</a>.'; });

  explain();
  drawVault();
})();
