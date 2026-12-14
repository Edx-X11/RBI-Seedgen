<p align="center"><img src="docs/seedgen-icon.png" alt="RBI Seedgen icon" width="96"></p>

<h1 align="center">RBI Seedgen</h1>

<p align="center">Minecraft: Java Edition seeds made exactly the way the game makes them: from any text, as a memorable three-word phrase, at random, or the seed of the day.<br>
A website, a free JSON API, and a Java 21 library and command with no dependencies. Themed with <a href="https://github.com/Edx-X11/E_DX-Rose">E_DX Rose</a>.</p>

<p align="center">
<a href="https://github.com/Edx-X11/seedgen/actions/workflows/ci.yml"><img alt="Build" src="https://img.shields.io/github/actions/workflow/status/Edx-X11/seedgen/ci.yml?branch=main&style=for-the-badge&labelColor=160c12&color=8fd6a5&label=build"></a>
<a href="https://seeds.etworks.xyz/"><img alt="Website" src="https://img.shields.io/badge/website-seeds.etworks.xyz-e7a3ad?style=for-the-badge&labelColor=160c12"></a>
<a href="https://github.com/Edx-X11/seedgen/wiki"><img alt="Wiki" src="https://img.shields.io/badge/wiki-read%20me-f3c1c9?style=for-the-badge&labelColor=160c12"></a>
</p>

<p align="center"><b><a href="https://seeds.etworks.xyz/">seeds.etworks.xyz</a></b>: make seeds in your browser, nothing sent anywhere.</p>

![RBI Seedgen's website with the seed of the day and phrase seeds](docs/screenshot.png)

## What it does

| | |
| --- | --- |
| **From text** | The exact seed Minecraft makes from what you type in the seed box. Numbers are used as they are (from any script: `٤٢` and `１２３` count); anything else becomes its Java `String.hashCode()`. |
| **Phrases** | Three words like `misty quiet harbor`. Easy to say to a friend; type it into Minecraft and you get the same world. |
| **Random** | Cryptographically random seeds across the full 64-bit range, as many as you want, all different. |
| **Seed of the day** | One seed for everyone each day (UTC), worked out from a rule, so any day past or future is known. |
| **Exports** | `.txt`, `.json` (seeds as strings so no digits are lost), `.csv`, `server.properties`, and real gzipped **NBT** that Minecraft tools can read. |
| **Seed vault** | Save seeds with notes in your browser and download them all. |

The website and the Java library give the same answers: both are tested on every change against the files in [`spec/`](spec), which the Java library writes (text seeds, daily seeds, and every export byte for byte).

## The seed of the day API

Static JSON, free, no key, rebuilt every night just after 00:00 UTC:

```text
GET https://seeds.etworks.xyz/api/today.json
GET https://seeds.etworks.xyz/api/daily/2026-12-25.json      # 60 days ago to a year ahead
GET https://seeds.etworks.xyz/api/index.json
```

```json
{ "date": "2026-12-14", "seed": "1054040575952269448", "url": "https://seeds.etworks.xyz/api/daily/2026-12-14.json" }
```

The rule: the first 8 bytes of SHA-256 of `rbi-seedgen:daily:` + the ISO date, big-endian, as a signed 64-bit number.

## The command

```text
$ java -jar seedgen.jar text Glacier
1772835215
$ java -jar seedgen.jar phrase 3
$ java -jar seedgen.jar today --date 2026-12-25
$ java -jar seedgen.jar random 20
$ java -jar seedgen.jar export nbt 50 --out seeds.nbt
```

Download the jar from [Releases](https://github.com/Edx-X11/seedgen/releases) when one is published, or build it:

```sh
git clone https://github.com/Edx-X11/seedgen
cd seedgen && ./build.sh          # needs a Java 21 JDK; makes build/seedgen.jar and runs the tests
```

## The Java library

```java
import xyz.etworks.seedgen.*;

Long seed = Seeds.fromText("Glacier");                 // 1772835215 (null for an empty box)
String phrase = Seeds.phrase();                        // "foggy lunar orchard"
long today = Seeds.daily(java.time.LocalDate.now(java.time.ZoneOffset.UTC));
byte[] nbt = Export.write(Export.Format.NBT, List.of(new Export.Entry(seed, "Glacier")));
```

## In VRChat

Three packages for VRChat worlds, built from [`vrchat/`](vrchat) and listed for the VRChat Creator Companion at `https://seeds.etworks.xyz/vpm.json`:

| Package | What it is |
| --- | --- |
| **RBI Seed Board** | Today's seed (the same as the site and API), phrase, random and typed seeds, UUIDs and codes, and a synced Share button. |
| **E_DX Udon Core** | For your own UdonSharp scripts (`using RBI.Core;`): SHA-256, daily seeds every player shares with no networking, SplitMix64 random, Perlin noise, UUIDs and short codes, the RBI Persistence Data Broker (saved worlds), listener events, the E_DX Rose UI shader and an editor UI kit. |
| **E_DX Studio** | Toon, Glass, Water and Vape shaders, EDX Matcap Gen, EDX Normal Map Maker, and EDX Color Setter, a synced paint tool. |

Every push compiles the C# with .NET and checks it against Python's `hashlib` and `uuid`, Perlin's reference noise, numpy and this repository's `spec/` files, along with a check for C# that UdonSharp can't compile. See the wiki: [Seed Board](https://github.com/Edx-X11/seedgen/wiki/Seed-Board), [Udon Core](https://github.com/Edx-X11/seedgen/wiki/Udon-Core), [Studio](https://github.com/Edx-X11/seedgen/wiki/Studio).

## Project layout

```text
src/main/java/xyz/etworks/seedgen/   the library and command (Seeds, Export, Main)
src/test/java/                        tests, no dependencies
site/                                 seeds.etworks.xyz (site/static/seedgen.js is the browser twin of the library)
spec/                                 shared test files and the phrase word lists
tools/build-api.js                    builds the seed of the day API
build.sh                              build and test with just a JDK
```

## Licence

MIT. Made by [Maddie/Matta (E_DX)](https://maddie.etworks.xyz/) for RB Industries. Not affiliated with Mojang or Microsoft; Minecraft is their trademark.
