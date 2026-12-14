# Export formats

| Format | What's in it |
| --- | --- |
| `.txt` | One seed per line. |
| `.json` | `{ "generator": "RBI Seedgen", "seeds": [ { "seed": "…", "from": "…" } ] }`. Seeds are strings; `from` is the text or phrase, when there is one. |
| `.csv` | `seed,from` with Windows line endings, for spreadsheets. |
| `.properties` | `level-seed=` for the first seed; the rest are commented out to swap in. For a new world only. |
| `.nbt` | Gzipped NBT, Minecraft's own data format: an unnamed compound with `generator` (string), `seeds` (list of longs) and `sources` (list of strings, empty for random seeds). Text uses Java's modified UTF-8, as NBT does. |

The website and the library write the same bytes: `spec/export-sample.*` are made by the library and checked by both test suites.
