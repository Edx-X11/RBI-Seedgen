// ---------------------------------------------------------------- the theme button: E_DX Rose (dark) or Rose Dawn (light)
// Follows the browser's light/dark setting until the visitor picks; picking the same as the browser goes back to following it.
(function () {
  var root = document.documentElement, KEY = 'edx-theme';
  var media = window.matchMedia ? window.matchMedia('(prefers-color-scheme: light)') : null;
  function system() { return media && media.matches ? 'light' : 'dark'; }
  function each(fn) { Array.prototype.forEach.call(document.querySelectorAll('.theme-toggle'), fn); }
  function current() { return root.getAttribute('data-theme') || system(); }
  function paint() {
    var light = current() === 'light';
    each(function (b) {
      if (light) b.classList.add('is-light'); else b.classList.remove('is-light');
      b.setAttribute('aria-label', light ? 'Switch to the dark theme' : 'Switch to the light theme');
      b.title = light ? 'Rose Dawn (light). Switch to dark' : 'E_DX Rose (dark). Switch to light';
    });
  }
  each(function (b) {
    b.addEventListener('click', function () {
      var next = current() === 'light' ? 'dark' : 'light';
      try {
        if (next === system()) { root.removeAttribute('data-theme'); localStorage.removeItem(KEY); }
        else { root.setAttribute('data-theme', next); localStorage.setItem(KEY, next); }
      } catch (e) { root.setAttribute('data-theme', next); }
      paint();
    });
  });
  if (media && media.addEventListener) media.addEventListener('change', paint);
  else if (media && media.addListener) media.addListener(paint);
  paint();
})();
