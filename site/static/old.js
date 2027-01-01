// Small stand-ins for a few newer browser features this site's scripts use, so the page also works on older
// phones and computers. Each one is only added where the browser doesn't have it. Loaded before everything else.
(function () {
  'use strict';
  if (!String.prototype.padStart) {
    String.prototype.padStart = function (length, fill) {
      var text = String(this); fill = fill === undefined ? ' ' : String(fill);
      while (text.length < length && fill) text = fill.slice(0, length - text.length) + text;
      return text;
    };
  }
  if (!String.prototype.trim) String.prototype.trim = function () { return String(this).replace(/^\s+|\s+$/g, ''); };
  if (typeof Element !== 'undefined') {
    var E = Element.prototype;
    if (!E.matches) E.matches = E.msMatchesSelector || E.webkitMatchesSelector || function () { return false; };
    if (!E.closest) {
      E.closest = function (selector) {
        var el = this;
        while (el && el.nodeType === 1) { if (el.matches(selector)) return el; el = el.parentNode; }
        return null;
      };
    }
    if (!E.append) {
      E.append = function () {
        for (var i = 0; i < arguments.length; i++) {
          var part = arguments[i];
          this.appendChild(part && part.nodeType ? part : document.createTextNode(String(part)));
        }
      };
    }
    if (!E.remove) E.remove = function () { if (this.parentNode) this.parentNode.removeChild(this); };
  }
  if (typeof NodeList !== 'undefined' && !NodeList.prototype.forEach) NodeList.prototype.forEach = Array.prototype.forEach;
  if (typeof DOMTokenList !== 'undefined') {
    // classList.toggle(name, on): old browsers ignore the second part
    var probe = document.createElement('i');
    probe.classList.toggle('x', false);
    if (probe.classList.contains('x')) {
      var toggle = DOMTokenList.prototype.toggle;
      DOMTokenList.prototype.toggle = function (name, on) {
        if (arguments.length < 2) return toggle.call(this, name);
        if (on) this.add(name); else this.remove(name);
        return !!on;
      };
    }
  }
})();
