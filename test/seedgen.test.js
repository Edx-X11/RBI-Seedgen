// The website's seed logic against the same spec/ files as the Java library: node --test test/
const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const zlib = require('node:zlib');
const S = require('../site/static/seedgen.js');
const spec = (f) => path.join(__dirname, '..', 'spec', f);
const rows = (f) => fs.readFileSync(spec(f), 'utf8').split('\n').filter((l) => l && !l.startsWith('#')).map((l) => l.split('\t'));
const unescape = (s) => s.replace(/\\t/g, '\t').replace(/\\s/g, ' ').replace(/\\n/g, '\n').replace(/\\u([0-9a-fA-F]{4})/g, (_, h) => String.fromCharCode(parseInt(h, 16)));

test('text seeds match Minecraft (and the Java library) for every vector', () => {
  const v = rows('text-vectors.tsv');
  assert.ok(v.length >= 30);
  for (const [raw, want] of v) {
    const got = S.fromText(unescape(raw));
    assert.equal(got === null ? 'random' : got.toString(), want, raw);
  }
});

test('the seed of the day matches the Java library', async () => {
  for (const [date, want] of rows('daily-vectors.tsv')) assert.equal((await S.daily(date)).toString(), want, date);
  assert.equal(S.todayUTC(new Date('2026-12-14T23:30:00-05:00')), '2026-12-15', 'days go by UTC');
  await assert.rejects(S.daily('14/12/2026'));
});

test('the word lists are the same as spec/words.txt', () => {
  const lines = fs.readFileSync(spec('words.txt'), 'utf8').split('\n').map((l) => l.trim()).filter((l) => l && !l.startsWith('#'));
  const a = lines.indexOf('[adjectives]'), n = lines.indexOf('[nouns]');
  assert.deepEqual(S.ADJECTIVES, lines.slice(a + 1, n));
  assert.deepEqual(S.NOUNS, lines.slice(n + 1));
});

test('phrases: two different adjectives and a noun, never read as a number', () => {
  for (let i = 0; i < 300; i++) {
    const p = S.phrase().split(' ');
    assert.equal(p.length, 3);
    assert.ok(S.ADJECTIVES.includes(p[0]) && S.ADJECTIVES.includes(p[1]) && p[0] !== p[1] && S.NOUNS.includes(p[2]));
    assert.ok(!S.isNumeric(p.join(' ')));
  }
});

test('random seeds are 64-bit and different', () => {
  const many = S.randomMany(2000);
  assert.equal(new Set(many.map(String)).size, 2000);
  assert.ok(many.every((s) => s >= -(1n << 63n) && s < (1n << 63n)));
  assert.ok(many.some((s) => s < 0n) && many.some((s) => s > 2n ** 53n), 'uses the whole range');
});

test('every export is byte for byte what the Java library writes', async () => {
  const entries = [{ seed: -4593733474930919970n, from: null }, { seed: 99162322n, from: 'Māddie said "hi"\n🐑\u0000' }, { seed: -(1n << 63n), from: 'misty quiet harbor' }];
  for (const f of ['txt', 'json', 'csv', 'properties']) {
    assert.equal(await S.exportFile(f, entries), fs.readFileSync(spec('export-sample.' + f), 'utf8'), f);
  }
  const raw = fs.readFileSync(spec('export-sample.nbt.raw'));
  assert.deepEqual(Buffer.from(S.nbtRaw(entries)), raw, 'nbt');
  const gz = await S.exportFile('nbt', entries);
  assert.deepEqual(zlib.gunzipSync(Buffer.from(gz)), raw, 'nbt is gzipped');
  assert.equal(JSON.parse(await S.exportFile('json', entries)).seeds[2].seed, '-9223372036854775808', 'json keeps every digit');
});

test('the built-in SHA-256 gives the same seed of the day as the browser\'s own', async () => {
  const crypto = require('node:crypto');
  for (const text of ['', 'abc', 'x'.repeat(55), 'x'.repeat(56), 'x'.repeat(64), 'x'.repeat(200)]) {
    assert.equal(Buffer.from(S.sha256(text)).toString('hex'), crypto.createHash('sha256').update(text).digest('hex'));
  }
  for (const [date, want] of rows('daily-vectors.tsv')) assert.equal((await S.daily(date, true)).toString(), want, date);
});
