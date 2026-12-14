# RBI Seed Board (VRChat)

A Minecraft seed board for VRChat worlds, built on [[E_DX Udon Core|Udon-Core]]. Install **RBI Seed Board** from VCC with the listing `https://seeds.etworks.xyz/vpm.json` (it brings Udon Core with it), then use **EDX Assets → Seed Board → Create Seed Board**. A `.unitypackage` is at [seeds.etworks.xyz/vrchat](https://seeds.etworks.xyz/vrchat/RBI-Seed-Board.unitypackage).

## On the board

- **Seed of the day**: the same seed as this website and its API, by the UTC date. Step back and forward through days.
- **Phrase**: three words from the website's own lists, and the seed Minecraft makes from them.
- **Random**: any 64-bit seed.
- **Your text**: type anything with the VRChat keyboard. A whole number is used as it is, and other text is hashed the way Minecraft: Java Edition does it.
- **UUID** and **Code**: a random UUID or a short typeable code, for anything that needs an ID.
- **Share** shows your seed on every player's board, late joiners included. **Use it** puts the shared seed on yours.

On desktop, click the result and select it to copy.

## For your own scripts

The board is `RBI.Seeds.EDXSeedBoard` (`using RBI.Seeds;`). `board.shownSeed`, `board.sharedSeed`, `board.sharedLabel` and `board.sharedBy`. `board._ShowSeed(seed, label)` shows a seed. Listeners get `_OnSeedShown` and `_OnSeedShared`.

## Tested

The board's seed rules are compiled with .NET on every push and checked against `spec/daily-vectors.tsv` and `spec/text-vectors.tsv`, the files the Java library and the website pass.
