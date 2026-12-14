# Seed of the day API

One seed a day for everyone. It changes at 00:00 UTC.

```text
GET https://seeds.etworks.xyz/api/today.json
GET https://seeds.etworks.xyz/api/daily/YYYY-MM-DD.json
GET https://seeds.etworks.xyz/api/index.json
```

```json
{ "date": "2026-12-14", "seed": "1054040575952269448", "url": "https://seeds.etworks.xyz/api/daily/2026-12-14.json" }
```

- Static files on GitHub Pages: free, no key, and any website can fetch them.
- `daily/` covers 60 days back to a year ahead; `index.json` says the exact range.
- The seed is a **string**, because JavaScript numbers can't hold every 64-bit seed exactly. Use `BigInt(seed)` in JavaScript.
- The files are rebuilt every night just after midnight UTC by the Pages workflow.

## Work it out yourself

The seed for a date is the first 8 bytes of SHA-256 of the UTF-8 text `rbi-seedgen:daily:2026-12-14`, read big-endian as a signed 64-bit number. In Java: `Seeds.daily(LocalDate.of(2026, 12, 14))`. Test values are in `spec/daily-vectors.tsv`.
