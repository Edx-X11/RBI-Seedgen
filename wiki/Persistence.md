# RBI Persistence Data Broker

Part of [[E_DX Udon Core|Udon-Core]] (`using RBI.Core;`). It saves a world's state between visits: where furniture and pickups were left, which lights were on, what was painted, and values your scripts keep.

## How it works

VRChat saves data **per player** (PlayerData), not per world. So the broker picks a trusted player as the **keeper**: the world is saved in the keeper's PlayerData, and when a keeper arrives it's put back and synced to everyone.

- The **first keeper** to arrive in an instance restores the world, once. A keeper who comes later doesn't overwrite a world that's already in use.
- While a keeper is present, the world is saved every **Save Every** seconds (15 by default), but only when something has changed.
- If no keeper is in the instance, nothing is saved or restored. The world works as normal.

**Keeper Rule** says who counts:

| Rule | Keeper |
| --- | --- |
| 0: Instance owner | whoever owns the instance (the default) |
| 1: Named keepers | players whose display names are in **Keeper Names** |
| 2: CommonRBI access | players that [CommonRBI](https://github.com/Edx-X11/VideoRBI/wiki/CommonRBI)'s **AccessControl** lets in (only when CommonRBI is installed) |
| 3: Everyone | every player keeps their own copy; whoever arrives first with a save restores it |

## Set up

1. **EDX Assets → Udon Core → Persistence → Create Data Broker**, then choose the Keeper Rule.
2. Select things players move and use **Make Selected Saved**. Each gets an `RBIPersistentTransform` with a key from its place in the hierarchy.
3. Add other saved items where you need them (below), then **Gather Saved Items**. That connects them all and checks the keys: missing keys are filled in, and duplicates are renamed and reported.

**Keys must stay the same between uploads**, or a save can't find its item. Change the broker's **Save Name** to start a fresh save.

## Saved items

| Item | Saves |
| --- | --- |
| `RBIPersistentTransform` | an object's position, rotation, and on/off. Pickups with VRC Object Sync jump straight back for everyone. |
| `RBIPersistentToggles` | a row of on/off switches (lights, decorations), synced. Buttons call `_Toggle0` to `_Toggle7`; scripts call `_Set(index, on)`. |
| `RBIPersistentValues` | named values for your scripts, synced: `_SetInt("visits", n)`, `_GetInt("visits", 0)`, `_SetString` / `_GetString`. |
| `RBIPersistentPaint` (E_DX Studio) | everything painted with an EDX Color Setter. |

### Your own

```csharp
using RBI.Core;

public class MyLamp : RBIPersistentItem
{
    public override string _Capture() { return on ? "1" : "0"; }
    public override void _Restore(string value) { SetOn(value == "1"); }   // take ownership and sync as usual
}
```

If your item has its own `Start`, call `_JoinBroker()` from it.

## Per-player values

`broker._GetInt(key, fallback)`, `_SetInt`, `_GetString` and `_SetString` keep values for the local player only (their coins, their settings). They're safe to call before the player's data has arrived: you get the fallback until then.

## Events

Listeners get `_OnRestored` (on everyone, once the world has been put back) and `_OnSaved` (on the keeper's machine).

## Limits

VRChat allows about 100 KB of PlayerData per player per world. A saved object takes about 60 bytes, so thousands fit. Positions are kept to the millimetre.

## The save format

`RBIStateCodec` writes one line per item (`key`, a tab, `value`) after a `rbi1` header, with whole numbers only, so a player whose language writes 1,5 for 1.5 reads exactly what another player wrote. CI checks it against a separate Python writer on every push.

## CommonRBI

If CommonRBI (from [VideoRBI](https://github.com/Edx-X11/VideoRBI)) is installed, it sets the `COMMON_RBI` define, and the broker's Keeper Rule 2 and the Color Setter's **Access Control** field appear. Nothing depends on CommonRBI otherwise, and the `RBI.Core` names don't clash with CommonRBI's `RBI` ones.
