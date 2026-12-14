#!/usr/bin/env sh
# Checks a built site folder: every local file a page refers to is there, and every script parses.
# Usage: tools/check-site.sh _site
set -eu
dir="$1"
test -f "$dir/index.html" && test -f "$dir/.nojekyll"
for page in "$dir"/*.html; do
  grep -oE '(href|src)="static/[^"#?]+' "$page" | sed -E 's/^(href|src)="//' | sort -u | while read -r f; do
    test -f "$dir/$f" || { echo "$(basename "$page") refers to missing $f"; exit 1; }
  done
done
for js in "$dir"/static/*.js; do node --check "$js"; done
echo "Site OK: $(find "$dir" -type f | wc -l) files"
