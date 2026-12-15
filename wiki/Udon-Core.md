# E_DX Udon Core

**New in 1.1:** the [RBI Hub](RBI-Hub), one window for every E_DX package at **EDX Assets > RBI Hub**.

Building blocks for VRChat worlds written in UdonSharp. Every E_DX world tool is built on it, and you can use it in your own scripts. It installs into `Assets/EDX Assets/Core` and needs VRChat Worlds SDK 3.10.4 or newer.

Everything here is worked out inside VRChat: no server, no web requests, no accounts or keys.

## Install

In the VRChat Creator Companion: **Settings → Packages → Add Repository**, paste `https://seeds.etworks.xyz/vpm.json`, then add **E_DX Udon Core** to your project. The E_DX tools that need it list it as a dependency, so VCC adds it for you. To use Unity's importer instead, download [EDX-Udon-Core.unitypackage](https://seeds.etworks.xyz/vrchat/EDX-Udon-Core.unitypackage).

## The libraries

All of them are `static` classes in the `RBI.Core` namespace: start your script with `using RBI.Core;` and call them, with no setup. UdonSharp has no static fields, so anything with state (a random generator, a noise table) is a value you keep and pass in.

### EDXHash: SHA-256

```csharp
byte[] digest = EDXHash.Sha256Text("hello");      // text as UTF-8
string hex = EDXHash.ToHex(digest);               // "2cf24dba5fb0a30e..."
long first8 = EDXHash.ReadLong(digest, 0);        // big-endian, like Java's ByteBuffer.getLong
uint first4 = EDXHash.ReadUInt(digest, 0);
byte[] raw = EDXHash.Sha256(someBytes);
```

It gives the same bytes as Python's `hashlib`, Java and the browser, which is what lets a world agree with a website.

### EDXDaily: the same number for everyone, every day

A daily seed is SHA-256 of `"<topic>:<yyyy-mm-dd>"`. Every player in every instance, and any website that does the same sum, gets the same seed for the same topic and date. That means no syncing.

```csharp
long seed = EDXDaily.SeedToday("my-world:maze");          // by the UTC date
long other = EDXDaily.Seed("my-world:maze", 2026, 12, 25);
int n = EDXDaily.Number("my-world:prize", 2026, 12, 14, 1, 6);   // 1 to 6
int today = EDXDaily.TodayKeyUtc();                        // 20261214
```

Pick a topic that is yours (`"<your world>:<thing>"`) so two worlds don't share seeds by accident. RBI Seedgen's seed of the day is `Seed("rbi-seedgen:daily", date)`, and Daily Baa's sheep is `Number("daily-baa", date, 1, 100)`.

### EDXRandom: seeded random numbers

SplitMix64. The same seed gives the same numbers on every machine.

```csharp
long state = EDXDaily.SeedToday("my-world:loot");
int roll = EDXRandom.Range(ref state, 1, 7);     // 1 to 6
float f = EDXRandom.Value(ref state);            // 0 to 1
EDXRandom.Shuffle(ref state, myIntArray);
int[] order = EDXRandom.Order(ref state, 10);    // 0..9 in a seeded order
long stream = EDXRandom.Derive(seed, 2);         // an independent stream from the same seed
```

It's predictable by design, so don't use it for anything secret.

### EDXNoise: Perlin noise

Ken Perlin's improved noise, with his reference table: smooth wandering values for wind, flicker, bobbing or terrain.

```csharp
int[] table = EDXNoise.Table();                              // make once, keep it
float n = EDXNoise.Perlin(table, x, y, z);                   // about -1 to 1
float f = EDXNoise.Fbm(table, x, y, z, 4, 2f, 0.5f);         // 4 octaves
float u = EDXNoise.Noise01(table, Time.time * 0.5f, 0f, 0f); // 0 to 1
int[] mine = EDXNoise.SeededTable(EDXDaily.SeedToday("my-world:wind"));
```

### EDXId: UUIDs and short codes

```csharp
string id = EDXId.NameUuid("my-world", "lamp-12");   // the same UUID every time (RFC 9562 version 8, SHA-256)
string any = EDXId.NewUuid(ref state);               // a random version 4 UUID
string code = EDXId.ShortCode(ref state, 8);         // "K7MQ-2XDA"
string daily = EDXId.DailyCode("my-world:door", 2026, 12, 14, 6);
bool same = EDXId.SameCode(typed, code);             // reads o as 0 and i or l as 1
```

`NameUuidIn(EDXId.DnsNamespace, "www.example.com")` gives the RFC's own example, `5c146b14-3c52-8afd-938a-375d0df1fbf6`.

### EDXEvents: telling your scripts

Every E_DX tool has a **Listeners** list in the Inspector. Drag in any UdonBehaviour and give it a public method with the event's name:

```csharp
public void _OnSheepFound() { confetti.Play(); }
```

From your own tools: `EDXEvents.Send(listeners, "_OnSomething");`

## RBI Persistence Data Broker

Saves a world's state between visits (moved objects, switches, paint, script values) in a keeper's PlayerData, and puts it back for everyone. See [[Persistence|Persistence]].

## E_DX Rose UI shader

`E_DX/Rose UI` is for UI Images: rounded panels with a border and glow, rings that fill clockwise, and CRT scanlines. One material fits any size of panel.

## Editor UI kit

`EDXUIKit` builds world-space boards from editor code, set up the way VRChat needs them (the Default layer, VRC UI Shape, no keyboard navigation):

```csharp
GameObject root = EDXUIKit.Canvas(scene, "My Board", 1200, 800, 0.0015f);
EDXUIKit.Img(root, "Background", 0, 0, 1200, 800, EDXUIKit.Night, true, EDXUIKit.PanelMaterial("Board"));
EDXUIKit.Txt(root, "Title", 40, 30, 600, 60, "Hello", 44, EDXUIKit.Rose, TextAnchor.MiddleLeft);
EDXUIKit.Btn(root, "Go", 40, 700, 200, 70, "Go", 30, udonBehaviour, "_Go", out _, out _);
```

`EDXUIKit.CreateTool` waits for UdonSharp to register new scripts, builds a prefab and places it, which is the same flow every E_DX tool uses.

## Example: EDXDailyLayout

`Examples/EDXDailyLayout` moves a list of items to a seeded choice of spots each UTC day: daily treasure spots, a rotating gallery or a daily course, the same for everyone.

## How it's tested

Every push compiles the library with .NET and checks it against independent answers: Python's `hashlib` and `uuid`, a Python SplitMix64, a Python port of Perlin's reference code (including his known value `noise(3.14, 42, 7) = 0.136919958784`), and RBI Seedgen's own `spec/` files. Another check makes sure the world scripts use only C# that UdonSharp can compile.
