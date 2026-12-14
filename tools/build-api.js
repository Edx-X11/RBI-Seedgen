// Builds the static seed-of-the-day API into a folder (default _site/api): node tools/build-api.js [out] [today]
// today.json, a file per day from 60 days ago to a year ahead, and index.json saying what's there.
const fs = require('node:fs');
const path = require('node:path');
const S = require('../site/static/seedgen.js');

(async () => {
  const out = process.argv[2] || '_site/api';
  const today = process.argv[3] || S.todayUTC();
  const base = 'https://seeds.etworks.xyz/api';
  fs.mkdirSync(path.join(out, 'daily'), { recursive: true });
  const day = (iso, n) => { const d = new Date(iso + 'T00:00:00Z'); d.setUTCDate(d.getUTCDate() + n); return d.toISOString().slice(0, 10); };
  const entry = async (iso) => ({ date: iso, seed: (await S.daily(iso)).toString(), url: `${base}/daily/${iso}.json` });
  let first, last;
  for (let n = -60; n <= 366; n++) {
    const iso = day(today, n);
    first ??= iso; last = iso;
    fs.writeFileSync(path.join(out, 'daily', iso + '.json'), JSON.stringify(await entry(iso), null, 2) + '\n');
  }
  const t = await entry(today);
  fs.writeFileSync(path.join(out, 'today.json'), JSON.stringify({ ...t, note: 'Changes at 00:00 UTC. The seed is a string so no digits are lost.' }, null, 2) + '\n');
  fs.writeFileSync(path.join(out, 'index.json'), JSON.stringify({
    name: 'RBI Seedgen seed of the day', today: `${base}/today.json`, daily: `${base}/daily/{YYYY-MM-DD}.json`,
    from: first, to: last, rule: 'First 8 bytes of SHA-256("' + S.DAILY_PREFIX + '" + date), big-endian, as a signed 64-bit number.',
    source: 'https://github.com/Edx-X11/RBI-Seedgen',
  }, null, 2) + '\n');
  console.log(`API for ${first} to ${last}, today ${today}: ${t.seed}`);
})();
