// RBI Seedgen core for the browser (and Node, for tests). The same results as the Java library, checked against
// the same files in spec/: text seeds as Minecraft: Java Edition reads them, phrases, the seed of the day, and exports.
(function (root) {
  'use strict';

  var ADJECTIVES = ["amber", "ancient", "arctic", "ashen", "autumn", "bright", "brisk", "calm", "cedar", "chalk", "cherry", "cinder", "clever", "cobalt", "copper", "coral", "cosy", "crimson", "crystal", "dawn", "deep", "distant", "dusky", "dusty", "early", "ember", "emerald", "faint", "feral", "fern", "foggy", "frosty", "gentle", "gilded", "glassy", "golden", "granite", "hazel", "hidden", "hollow", "honey", "icy", "indigo", "ivory", "jade", "jolly", "lantern", "late", "lilac", "lively", "lone", "lucky", "lunar", "marble", "meadow", "mellow", "misty", "mossy", "neon", "nimble", "noble", "northern", "olive", "opal", "pale", "pebble", "pine", "plum", "polar", "quiet", "rainy", "restless", "river", "rose", "rosy", "rustic", "sable", "salt", "scarlet", "secret", "shady", "shiny", "silent", "silver", "sleepy", "slow", "snowy", "soft", "solar", "spare", "starry", "still", "stormy", "sunny", "swift", "tawny", "tidal", "tiny", "twilight", "velvet", "violet", "wandering", "warm", "wild", "windy", "winter", "wispy", "woolly"];
  var NOUNS = ["acorn", "anchor", "arch", "badger", "bay", "beacon", "bell", "birch", "bramble", "bridge", "brook", "burrow", "cabin", "canyon", "castle", "cave", "cliff", "clover", "comet", "coral", "cottage", "crane", "creek", "crow", "dale", "delta", "dune", "eagle", "ember", "falcon", "fern", "field", "fjord", "forest", "fox", "garden", "glacier", "glen", "grove", "gull", "harbor", "hare", "haven", "heath", "hedge", "heron", "hill", "hollow", "island", "ivy", "kettle", "lagoon", "lake", "lantern", "lark", "ledge", "lighthouse", "lily", "loch", "marsh", "meadow", "mill", "moon", "moor", "moth", "mountain", "oak", "orchard", "otter", "owl", "peak", "pebble", "pine", "pond", "quarry", "rabbit", "raven", "reef", "ridge", "river", "robin", "rock", "sheep", "shore", "sparrow", "spire", "spring", "stag", "star", "stone", "storm", "stream", "summit", "swan", "thicket", "thistle", "tide", "tower", "trail", "tundra", "vale", "valley", "village", "volcano", "wave", "well", "willow", "wolf", "wood", "wren"];
  var MIN = -(1n << 63n), MAX = (1n << 63n) - 1n;
  var DAILY_PREFIX = 'rbi-seedgen:daily:';

  // Java's String.hashCode, over UTF-16 code units, as a signed 32-bit number.
  function javaHash(s) {
    var h = 0;
    for (var i = 0; i < s.length; i++) h = (Math.imul(31, h) + s.charCodeAt(i)) | 0;
    return h;
  }

  // Character.isWhitespace: Unicode spaces except the no-break ones, plus tab, new lines and the file separators.
  function javaWhitespace(c) {
    if (c === 0xa0 || c === 0x2007 || c === 0x202f) return false;
    if ((c >= 0x09 && c <= 0x0d) || (c >= 0x1c && c <= 0x1f)) return true;
    return /[\p{Zs}\p{Zl}\p{Zp}]/u.test(String.fromCharCode(c));
  }

  // String.strip(): whitespace off both ends, by code unit.
  function javaStrip(s) {
    var a = 0, b = s.length;
    while (a < b && javaWhitespace(s.charCodeAt(a))) a++;
    while (b > a && javaWhitespace(s.charCodeAt(b - 1))) b--;
    return s.slice(a, b);
  }

  // The value of a decimal digit in any script (Unicode keeps each script's 0 to 9 together, in order), or -1.
  var ND = /\p{Nd}/u;
  function digit(c) {
    if (c >= 0x30 && c <= 0x39) return c - 0x30;
    if (c >= 0xd800 && c <= 0xdfff) return -1;          // half of a surrogate pair: Java's Character.digit(char) says no
    if (!ND.test(String.fromCharCode(c))) return -1;
    var start = c;
    while (start > 0 && ND.test(String.fromCharCode(start - 1))) start--;
    return (c - start) % 10;
  }

  // Long.parseLong: an optional sign, then decimal digits from any script, in range. Null if it isn't one.
  function parseJavaLong(s) {
    if (!s.length) return null;
    var i = 0, neg = false;
    if (s[0] === '-' || s[0] === '+') { neg = s[0] === '-'; i = 1; if (s.length === 1) return null; }
    var v = 0n;
    for (; i < s.length; i++) {
      var d = digit(s.charCodeAt(i));
      if (d < 0) return null;
      v = v * 10n + BigInt(d);
      if (v > MAX + 1n) return null;
    }
    if (neg) v = -v;
    return v < MIN || v > MAX ? null : v;
  }

  /** The seed Minecraft: Java Edition makes from the seed box, as a BigInt, or null when it would pick a random one. */
  function fromText(text) {
    var s = javaStrip(String(text == null ? '' : text));
    if (!s) return null;
    var n = parseJavaLong(s);
    return n !== null ? n : BigInt(javaHash(s));
  }
  function isNumeric(text) { var s = javaStrip(String(text || '')); return !!s && parseJavaLong(s) !== null; }

  function randomIndex(n) {
    var limit = Math.floor(0x100000000 / n) * n, a = new Uint32Array(1);
    do { crypto.getRandomValues(a); } while (a[0] >= limit);
    return a[0] % n;
  }

  /** A random 64-bit seed from the browser's cryptographic random numbers. */
  function random() {
    var a = new BigUint64Array(1);
    crypto.getRandomValues(a);
    return BigInt.asIntN(64, a[0]);
  }
  function randomMany(count) {
    var seen = new Set();
    while (seen.size < count) seen.add(random().toString());
    return Array.from(seen, function (s) { return BigInt(s); });
  }

  /** "adjective adjective noun", two different adjectives. */
  function phrase(pick) {
    pick = pick || randomIndex;
    var a = ADJECTIVES[pick(ADJECTIVES.length)], b;
    do { b = ADJECTIVES[pick(ADJECTIVES.length)]; } while (b === a);
    return a + ' ' + b + ' ' + NOUNS[pick(NOUNS.length)];
  }

  // SHA-256 written out in plain JavaScript, used for the seed of the day where the browser's own
  // crypto.subtle is missing: on pages not served over https, and inside app web views. Takes plain ASCII text, returns 32 bytes.
  var K = [];
  (function () {
    var n = 2, found = 0;
    while (found < 64) {
      var prime = true;
      for (var d = 2; d * d <= n; d++) if (n % d === 0) { prime = false; break; }
      if (prime) { var root3 = Math.pow(n, 1 / 3); K[found++] = Math.floor((root3 - Math.floor(root3)) * 0x100000000) | 0; }
      n++;
    }
  })();
  function sha256(text) {
    var H = [0x6a09e667, 0xbb67ae85, 0x3c6ef372, 0xa54ff53a, 0x510e527f, 0x9b05688c, 0x1f83d9ab, 0x5be0cd19];
    var bytes = [], i, t;
    for (i = 0; i < text.length; i++) bytes.push(text.charCodeAt(i) & 0xff);
    var bits = bytes.length * 8;
    bytes.push(0x80);
    while (bytes.length % 64 !== 56) bytes.push(0);
    bytes.push(0, 0, 0, 0, (bits >>> 24) & 0xff, (bits >>> 16) & 0xff, (bits >>> 8) & 0xff, bits & 0xff);
    var w = [];
    for (var off = 0; off < bytes.length; off += 64) {
      for (t = 0; t < 16; t++) w[t] = (bytes[off + t * 4] << 24) | (bytes[off + t * 4 + 1] << 16) | (bytes[off + t * 4 + 2] << 8) | bytes[off + t * 4 + 3];
      for (t = 16; t < 64; t++) {
        var x = w[t - 15], y = w[t - 2];
        var s0 = ((x >>> 7) | (x << 25)) ^ ((x >>> 18) | (x << 14)) ^ (x >>> 3);
        var s1 = ((y >>> 17) | (y << 15)) ^ ((y >>> 19) | (y << 13)) ^ (y >>> 10);
        w[t] = (w[t - 16] + s0 + w[t - 7] + s1) | 0;
      }
      var a = H[0], b = H[1], c = H[2], d = H[3], e = H[4], f = H[5], g = H[6], h = H[7];
      for (t = 0; t < 64; t++) {
        var S1 = ((e >>> 6) | (e << 26)) ^ ((e >>> 11) | (e << 21)) ^ ((e >>> 25) | (e << 7));
        var t1 = (h + S1 + ((e & f) ^ (~e & g)) + K[t] + w[t]) | 0;
        var S0 = ((a >>> 2) | (a << 30)) ^ ((a >>> 13) | (a << 19)) ^ ((a >>> 22) | (a << 10));
        var t2 = (S0 + ((a & b) ^ (a & c) ^ (b & c))) | 0;
        h = g; g = f; f = e; e = (d + t1) | 0; d = c; c = b; b = a; a = (t1 + t2) | 0;
      }
      H[0] = (H[0] + a) | 0; H[1] = (H[1] + b) | 0; H[2] = (H[2] + c) | 0; H[3] = (H[3] + d) | 0;
      H[4] = (H[4] + e) | 0; H[5] = (H[5] + f) | 0; H[6] = (H[6] + g) | 0; H[7] = (H[7] + h) | 0;
    }
    var out = [];
    for (i = 0; i < 8; i++) out.push((H[i] >>> 24) & 0xff, (H[i] >>> 16) & 0xff, (H[i] >>> 8) & 0xff, H[i] & 0xff);
    return out;
  }
  /** The seed of the day for an ISO date (YYYY-MM-DD): the first 8 bytes of SHA-256, big-endian, signed. */
  async function daily(iso, plain) {
    if (!/^\d{4}-\d{2}-\d{2}$/.test(iso)) throw new Error('Use a date like 2026-12-14');
    var own = !plain && typeof crypto !== 'undefined' && crypto.subtle && typeof TextEncoder !== 'undefined';
    var h = own ? new Uint8Array(await crypto.subtle.digest('SHA-256', new TextEncoder().encode(DAILY_PREFIX + iso))) : sha256(DAILY_PREFIX + iso);
    var v = 0n;
    for (var i = 0; i < 8; i++) v = (v << 8n) | BigInt(h[i]);
    return BigInt.asIntN(64, v);
  }
  function todayUTC(d) { return (d || new Date()).toISOString().slice(0, 10); }

  // ---------------------------------------------------------------- exports, byte for byte the same as the Java library
  function quote(s) {
    var out = '"';
    for (var i = 0; i < s.length; i++) {
      var c = s.charCodeAt(i), ch = s[i];
      if (ch === '"') out += '\\"'; else if (ch === '\\') out += '\\\\';
      else if (ch === '\n') out += '\\n'; else if (ch === '\r') out += '\\r'; else if (ch === '\t') out += '\\t';
      else if (c < 0x20) out += '\\u' + c.toString(16).padStart(4, '0');
      else out += ch;
    }
    return out + '"';
  }
  function txt(entries) { return entries.map(function (e) { return e.seed + '\n'; }).join(''); }
  function json(entries) {
    var s = '{\n  "generator": "RBI Seedgen",\n  "seeds": [';
    entries.forEach(function (e, i) {
      s += (i === 0 ? '\n' : ',\n') + '    { "seed": "' + e.seed + '"';
      if (e.from != null) s += ', "from": ' + quote(e.from);
      s += ' }';
    });
    return s + (entries.length ? '\n  ]\n}\n' : ']\n}\n');
  }
  function csv(entries) {
    return 'seed,from\r\n' + entries.map(function (e) { return e.seed + ',' + (e.from != null ? '"' + e.from.replace(/"/g, '""') + '"' : '') + '\r\n'; }).join('');
  }
  function properties(entries) {
    var s = '# Minecraft server.properties seed from RBI Seedgen. Applies to a new world only.\n';
    entries.forEach(function (e, i) {
      var c = i === 0 ? '' : '#';
      if (e.from != null) s += c + '# from: ' + e.from.replace(/\n/g, ' ') + '\n';
      s += c + 'level-seed=' + e.seed + '\n';
    });
    return s;
  }
  // DataOutputStream.writeUTF: Java's "modified UTF-8", which NBT uses: no zero bytes, surrogates written one by one.
  function writeUTF(out, s) {
    var bytes = [];
    for (var i = 0; i < s.length; i++) {
      var c = s.charCodeAt(i);
      if (c >= 1 && c <= 0x7f) bytes.push(c);
      else if (c <= 0x7ff) bytes.push(0xc0 | (c >> 6), 0x80 | (c & 0x3f));
      else bytes.push(0xe0 | (c >> 12), 0x80 | ((c >> 6) & 0x3f), 0x80 | (c & 0x3f));
    }
    if (bytes.length > 65535) throw new Error('Text too long for NBT');
    out.push(bytes.length >> 8, bytes.length & 0xff);
    Array.prototype.push.apply(out, bytes);
  }
  function int32(out, n) { out.push((n >>> 24) & 255, (n >>> 16) & 255, (n >>> 8) & 255, n & 255); }
  function int64(out, v) { var u = BigInt.asUintN(64, BigInt(v)); for (var i = 56; i >= 0; i -= 8) out.push(Number((u >> BigInt(i)) & 255n)); }
  /** The NBT before gzip: compound "" { generator: string, seeds: list of long, sources: list of string }. */
  function nbtRaw(entries) {
    var o = [10];
    writeUTF(o, '');
    o.push(8); writeUTF(o, 'generator'); writeUTF(o, 'RBI Seedgen');
    o.push(9); writeUTF(o, 'seeds'); o.push(4); int32(o, entries.length);
    entries.forEach(function (e) { int64(o, e.seed); });
    o.push(9); writeUTF(o, 'sources'); o.push(8); int32(o, entries.length);
    entries.forEach(function (e) { writeUTF(o, e.from == null ? '' : e.from); });
    o.push(0);
    return new Uint8Array(o);
  }
  async function gzip(bytes) {
    var stream = new Blob([bytes]).stream().pipeThrough(new CompressionStream('gzip'));
    return new Uint8Array(await new Response(stream).arrayBuffer());
  }

  var FORMATS = {
    txt: { ext: 'txt', type: 'text/plain', make: txt },
    json: { ext: 'json', type: 'application/json', make: json },
    csv: { ext: 'csv', type: 'text/csv', make: csv },
    properties: { ext: 'properties', type: 'text/plain', make: properties },
    nbt: { ext: 'nbt', type: 'application/octet-stream', make: null }
  };
  /** The file for a format: a string, or gzipped bytes for nbt. entries: [{ seed: BigInt|string, from: string|null }] */
  async function exportFile(format, entries) {
    var f = FORMATS[format];
    if (!f) throw new Error('Unknown format ' + format);
    return f.make ? f.make(entries) : gzip(nbtRaw(entries));
  }

  var api = {
    ADJECTIVES: ADJECTIVES, NOUNS: NOUNS, DAILY_PREFIX: DAILY_PREFIX, FORMATS: FORMATS,
    javaHash: javaHash, javaStrip: javaStrip, parseJavaLong: parseJavaLong,
    fromText: fromText, isNumeric: isNumeric, random: random, randomMany: randomMany, phrase: phrase,
    daily: daily, sha256: sha256, todayUTC: todayUTC, nbtRaw: nbtRaw, exportFile: exportFile,
    formats: { txt: txt, json: json, csv: csv, properties: properties }
  };
  if (typeof module === 'object' && module.exports) module.exports = api; else root.Seedgen = api;
})(this);
