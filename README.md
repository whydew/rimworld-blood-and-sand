# Blood & Sand: Arenas of the Rim

![Blood & Sand](About/Preview.png)

A RimWorld 1.7 mod. Faction settlements host arenas: send a caravan, pick your fighters and enter bouts and tournaments for loot, goodwill, renown and a place on the rankings. Lose badly enough and you may end up fighting in someone else's arena.

Core game only is required. Royalty, Ideology, Biotech and Anomaly add content when present.

## Features

**Arenas**
- Tribal, pirate and Empire arenas, each with its own style; faction capitals get grand ones. A seated crowd of the host's people watches every bout. See [the layouts](docs/arenas.md).
- Build an **arena gate** at your colony to host bouts against travelling gladiators. Pick one of three colony rings; the crowd pays for every round you win.

**Bouts**
- Duels, handicap fights, team bouts and beast fights, over one round or a multi-round series. Wounds heal between rounds.
- See the rewards before you sign up, then choose who fights. Your pawns stay yours: draft them or let them fight on their own.
- The host decides whether the loser lives. You can execute, release or enslave regardless, but defying the host costs goodwill.
- Global, faction and settlement rankings (Elo).

**Renown, allies and tournaments**
- Famous gladiators inspire their allies and unnerve their enemies in any fight.
- Friendly hosts lend fighters for team bouts. Win together often enough and they may convert to your ideoligion or ask to join you.
- Grand tournaments are announced at capitals. The champion gets a ceremony and a gift: a spouse, a slave or a masterwork sculpture.

**Forced fights**
- Raiders may carry kidnapped colonists off to their arena, and some events abduct a colonist outright.
- If a raid downs your whole colony, the game doesn't end: the raiders drag everyone to their arena, and the colony fights for its freedom while looters pick over the empty base.

**DLC (all optional)**

| DLC | Adds |
|---|---|
| Royalty | Empire arenas; the Empire demands a fighter (bribe, hand over a prisoner, or lose a colonist) |
| Ideology | An "arena combat" precept: glorious, don't care or shameful |
| Biotech | The arena-blooded gene, passed on only by proven gladiators |
| Anomaly | Cultists teleport a colonist straight into an arena |

## Install

- **Steam Workshop:** [subscribe here](https://steamcommunity.com/sharedfiles/filedetails/?id=3856022008).
- **Manual:** download `BloodAndSand-<version>.zip` from [Releases](https://github.com/whydew/rimworld-blood-and-sand/releases) and extract it into `RimWorld/Mods`.

Requires [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077); load Blood & Sand after it. Built for RimWorld **1.7**.

**Multiplayer:** state changes go through synced actions and all randomness is deterministic, but the mod hasn't been tested in a live Multiplayer session yet.

## Playing

- Form a caravan to a tribal, pirate or Empire settlement that has an arena (the world map inspect pane says so) and use the **Arena** button.
- Build an **arena gate** (Joy tab) at your colony to host your own bouts.
- Dev mode adds a **Blood & Sand** debug-action category: send colonists to an arena, win or lose a round, fire the events.

## Development

- Design: [docs/design.md](docs/design.md). Plan and decisions: [docs/plan.md](docs/plan.md). Progress: [docs/progress-log.md](docs/progress-log.md).
- Build: `dotnet build Source/BloodAndSand.csproj -c Release`. This deploys to the local `RimWorld/Mods/BloodAndSand`; pass `-p:DeployDir=none` to only build.
- Self-tests run in the real game: `Tools/selftest.ps1 -Mode all [-Dlc] -Build` launches RimWorld with `-quicktest`, drives every feature and reports `[BSTEST]` lines from `Player.log`. Close RimWorld first; the script swaps the active mod list for the run and restores it afterwards.
- Art sources: [docs/art](docs/art) (`render.py` redraws the preview, icon and banner).
