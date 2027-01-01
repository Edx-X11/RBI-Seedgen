#!/usr/bin/env sh
# Checks a built site folder: every local file a page refers to is there, every script parses, and the pieces
# that make it an installable app (the manifest, its icons, the offline file list) all point at real files.
# Usage: tools/check-site.sh _site
set -eu
dir="$1"
test -f "$dir/index.html" && test -f "$dir/.nojekyll"
for page in "$dir"/*.html; do
  grep -oE '(href|src)="(static/[^"#?]+|manifest\.webmanifest)' "$page" | sed -E 's/^(href|src)="//' | sort -u | while read -r f; do
    test -f "$dir/$f" || { echo "$(basename "$page") refers to missing $f"; exit 1; }
  done
done
for js in "$dir"/static/*.js "$dir/sw.js"; do node --check "$js"; done
node - "$dir" <<'JS'
const fs = require('fs'), path = require('path'), dir = process.argv[2];
const fail = (m) => { console.error(m); process.exit(1); };
const manifest = JSON.parse(fs.readFileSync(path.join(dir, 'manifest.webmanifest'), 'utf8'));
for (const key of ['name', 'short_name', 'start_url', 'display', 'icons']) if (!manifest[key]) fail('manifest.webmanifest has no ' + key);
const sizes = manifest.icons.map((i) => i.sizes);
if (!sizes.includes('192x192') || !sizes.includes('512x512')) fail('the manifest needs 192 and 512 pixel icons');
if (!manifest.icons.some((i) => i.purpose === 'maskable')) fail('the manifest needs a maskable icon');
const icons = manifest.icons.concat(...(manifest.shortcuts || []).map((s) => s.icons || []));
for (const icon of icons) {
  const file = path.join(dir, icon.src);
  if (!fs.existsSync(file)) fail('the manifest refers to missing ' + icon.src);
  const png = fs.readFileSync(file), w = png.readUInt32BE(16), h = png.readUInt32BE(20);
  if (icon.sizes !== w + 'x' + h) fail(icon.src + ' is ' + w + 'x' + h + ', the manifest says ' + icon.sizes);
}
// the offline list in sw.js: each file is there, and every file the page loads is on the list
const sw = fs.readFileSync(path.join(dir, 'sw.js'), 'utf8');
const list = eval(sw.slice(sw.indexOf('['), sw.indexOf('];') + 1));
for (const f of list) if (f !== './' && !fs.existsSync(path.join(dir, f))) fail('sw.js lists missing ' + f);
const page = fs.readFileSync(path.join(dir, 'index.html'), 'utf8');
const used = new Set((page.match(/(?:href|src)="(static\/[^"#?]+)/g) || []).map((m) => m.replace(/^(?:href|src)="/, '')));
for (const css of fs.readdirSync(path.join(dir, 'static')).filter((f) => f.endsWith('.css'))) {
  for (const m of fs.readFileSync(path.join(dir, 'static', css), 'utf8').matchAll(/url\(["']?([^"')]+)["']?\)/g)) {
    if (!/^(data:|https?:)/.test(m[1])) used.add(path.posix.join('static', m[1]));
  }
}
for (const f of used) if (!list.includes(f)) fail('sw.js does not keep ' + f + ' for offline play');
console.log('App pieces OK: ' + manifest.icons.length + ' icons, ' + list.length + ' files kept for offline play');
JS
echo "Site OK: $(find "$dir" -type f | wc -l) files"
