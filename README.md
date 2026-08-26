# Smart Chemists

Chemists fetch their own ingredients.

A mixing station that runs out of a mixer sits idle until a handler brings more. This mod
lets the chemist assigned to that station go and get it, from a storage rack on the same
property, whenever it has nothing else to do.

The point is not that it saves walking. **Every property has a hard cap on employees**, and
handlers spend a large part of their day carrying ingredients that the chemist standing
next to the station could have fetched. Move that work and the freed handler slots become
automation you could not buy any other way.

## What it does

Whenever a chemist is idle — no cook in progress, nothing already in its hands — it checks
every station assigned to it: mixing stations, chemistry stations, cauldrons and lab ovens.
If an input slot has room for something lying in its supply rack, the chemist walks over,
picks it up and puts it in.

It never needs to know what belongs where. A cauldron wants leaves and gasoline, a chemistry
station wants phosphorus, acid and pseudo — the slot itself answers whether an item fits, so
the mod just asks.

That is the whole feature. It uses the game's own delivery behaviour, so a chemist doing
this looks and moves exactly like a handler doing it.

## What decides where things go

Nothing in this mod. A mixing station already filters its own slots: the mixer slot accepts
mixing ingredients, the product slot accepts unpackaged product, and any slot filter you set
yourself narrows that further. The mod asks the station what it will accept and believes the
answer, so **the way to control it is the slot filter you can already set in the game.**

Two consequences worth knowing:

- **Packaged product cannot go in.** Jars and bricks are refused by the station, not by this
  mod. Only loose product — what comes out of a station's output — is ever accepted. That is
  why `FillProductSlot` is off by default.
- **A rack an employee cannot reach is skipped.** Lockers and safes generally have one access
  point and are unreachable; storage racks have four. With `Debug` on, a skipped route says
  so once and is then remembered for a minute.

## Settings

`UserData/MelonPreferences.cfg`, category `SmartChemist`. Press **F9** in game to re-read
them without restarting.

| Setting | Default | What it does |
|---|---|---|
| `Enabled` | true | Master switch. Off is fully vanilla. |
| `SupplyRackNameContains` | *(empty)* | Only take from racks whose name contains this text. Empty means any rack on the property. Rename a rack to "Mix supplies" and set this to `Mix` to keep chemists out of your other storage. |
| `MaxPerTrip` | 20 | Most items carried in one trip. An ingredient slot holds 20, so one trip fills it. Raise it if you run a mod that increases stack sizes. |
| `CheckIntervalSeconds` | 2 | Seconds between checks per chemist. |
| `MinPerTrip` | 5 | Never walk for fewer items than this, unless the slot is empty. Stops a chemist crossing the room to deliver the one item that still fitted. |
| `FillProductSlot` | false | Also deliver product to mixing stations. Only unpackaged product is ever accepted. |
| `FillMixingStations` | true | Keep mixing stations supplied with mixers. |
| `FillChemistryStations` | true | Keep chemistry stations supplied. |
| `FillCauldrons` | true | Keep cauldrons supplied. |
| `FillLabOvens` | **false** | See below. |
| `Debug` | false | Write every decision to the log. |

### Why lab ovens are off

A lab oven's input slot accepts almost anything, and in a normal setup it is fed by a
cauldron rather than from storage. Left on, a chemist will cheerfully carry gasoline into
an oven that was waiting for cocaine base, and block it. Set a slot filter on the oven so
it says what belongs there, then turn `FillLabOvens` on.

## Compatibility

- Requires MelonLoader. Built against Schedule I 0.4.6f13.
- Touches one game method (`Chemist.UpdateBehaviour`) with a postfix and assigns work only
  to chemists that are idle, so it does not compete with mods that change what handlers do.
- Runs alongside Smart Handlers and Smart Slot Filter.

## Credits

Built by CoolCraftBuilds. MIT licensed.
