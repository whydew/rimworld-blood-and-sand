# Blood & Sand: implementation plan

The order we build [design.md](design.md) in. Each milestone ends with a self-test run that passes in the real game. Progress goes in [progress-log.md](progress-log.md).

## Decisions (2026-12-13)

These answer design open questions. All can be revisited.

- **Where bouts happen:** on a generated pocket map (`PocketMapUtility`) built from an `ArenaLayoutDef`, not on the settlement's own map. One pocket map per running bout; it's destroyed when the bout series ends.
- **Control:** your pawns on the arena map stay player pawns. Draft them, or leave them undrafted and they fight on their own.
- **Sides:** opponents belong to the hidden, always-hostile `BS_Gladiators` faction. AI teammates belong to the host faction. Animal opponents are manhunters.
- **Roster:** every arena keeps resident gladiators as world pawns. Their Elo rating feeds the rankings.
- **Rankings:** one Elo rating per pawn (vanilla `EloUtility`). The global, faction and settlement ladders filter the same ratings by where each pawn has fought.
- **Multiplayer:** every state change from the UI goes through `ArenaActions`, whose methods are `[SyncMethod]`s (Multiplayer API 0.6.0, shipped in `Assemblies`). Offers are rolled in the world tick, never in the UI. Randomness uses `Rand`.
- **Hostile hosts** (pirates, hostile tribes) still run bouts for your caravans, but never lend teammates: team bouts are only offered by friendly hosts.
- **Unarmed fighters** get a steel gladius on loan for the bout. Weapons a downed fighter drops are handed back on the way out.
- **Captivity (M2):** captives stay your colonists and wait off-map as world pawns. Every half day to two days, all captives at one arena fight a forced bout together against as many gladiators. Each needs 2–4 wins; on reaching it the host frees them (a caravan at its settlement) or, 30% of the time, demands 1–2 more. A living captive keeps the game from ending.
- **Raid kidnaps:** 60% of vanilla kidnappings by a faction that has an arena go to that arena instead of the kidnap list.
- **Total defeat:** when every free colonist you have is downed on a home map with standing raiders of an arena faction, all of them are carried to that faction's nearest arena and healed. Looters take 3–8 valuable stacks from the empty home every 3–6 days.

## Milestones

### M1: bouts at AI settlements (core loop) — done

1. Scaffold: csproj, About, deploy, self-test harness, debug actions.
2. Arena layouts: `ArenaLayoutDef` (ASCII grid + legend) and the pocket-map generator. Astra designs the layouts: see [arenas.md](arenas.md).
3. Arena presence: some tribal, pirate and empire settlements have an arena, chosen deterministically. The style follows the faction; capitals (faction leader's settlement) get the big layout.
4. Bout offers: a caravan at an arena settlement gets an **Arena** gizmo, which opens a dialog listing 2–4 bouts (format, rounds, opponent rank, rewards). You choose the pawns.
5. The bout: pawns leave the caravan for the arena map, opponents spawn, and the round ends when one side is all downed or dead. Between rounds, everyone heals fully.
6. Loser's fate: the host states its wish; the winner can execute, release or enslave. Matching the host's wish brings its doctors (tend all). Defying it costs goodwill.
7. Rewards and return: items, silver and goodwill go to the caravan, and the pawns rejoin it.
8. Rankings: Elo updates and a rankings tab in the arena dialog.

### M2: forced fights — done

1. Captivity core, forced bouts, freedom, game-over guard. *Done.*
2. Raid kidnaps into a captor's arena. *Done.*
3. Total defeat and looters. *Done.*
4. Abduction event (events kidnap a pawn). *Done; the merchant variant was skipped.*
5. Empire demand event (Royalty): bribe, hand over a prisoner, or lose a pawn by force. *Done.*

### M3: renown, teammates, event tournaments — done

Renown mood effects in combat, goodwill and relationships from AI teammates (with conversion and joining offers), and announced capital tournaments with a winner's ceremony.

### M4: DLC content — done

Ideology precept, Biotech gladiator breeding, Anomaly cultist teleport.

### M5: your own arena — done

A buildable arena at your colony that hosts bouts.

Decision (2026-12-13, revisable): an **arena gate** building at a home colony. Its gizmo opens the usual arena dialog with your colony as host; challengers are travelling gladiators (`BS_Gladiators`), so no teammates and no host verdict (you decide every fate). Bouts run on a pocket map from one of three `Colony`-style layouts the player picks at the gate. Fighters go out from and come back to the home map, not a caravan. Spectators pay silver per round instead of the host.
