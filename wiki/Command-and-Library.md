# Command and library

One jar, Java 21, no dependencies. Build it with `./build.sh` (needs a JDK), or download it from Releases once one is published.

## Command

| Command | What it does |
| --- | --- |
| `seedgen text <text…>` | The seed Minecraft makes from that text, and whether it was read as a number or hashed. |
| `seedgen phrase [count]` | Phrases and their seeds, tab-separated. |
| `seedgen random [count]` | Random seeds, all different (up to 100000). |
| `seedgen today [--date YYYY-MM-DD]` | The seed of the day (UTC date unless you give one). |
| `seedgen export <txt\|json\|csv\|properties\|nbt> [count] [--out FILE]` | Random seeds as a file. NBT needs `--out`. |
| `seedgen --version` | The version. |

Run it as `java -jar seedgen.jar …`.

## Library (`xyz.etworks.seedgen`)

| Method | Returns |
| --- | --- |
| `Seeds.fromText(String)` | The seed, or `null` for empty text. |
| `Seeds.isNumeric(String)` | Whether Minecraft reads it as a number. |
| `Seeds.random()`, `Seeds.random(int)` | Random seeds from `SecureRandom`. |
| `Seeds.phrase()`, `Seeds.phrase(Random)` | A phrase. |
| `Seeds.daily(LocalDate)` | The seed of the day. |
| `Export.write(Format, List<Entry>)` | The file's bytes. |
