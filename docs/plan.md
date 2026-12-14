# Blood & Sand: implementation plan

The order we build [design.md](design.md) in. Each milestone ends with a self-test run that passes in the real game. Progress goes in [progress-log.md](progress-log.md).

## Decisions (2026-12-13)

These answer design open questions. All can be revisited.

- **Where bouts happen:** on a generated pocket map (`PocketMapUtility`) built from an `ArenaLayoutDef`, not on the settlement's own map. One pocket map per running bout; it's destroyed when the bout series ends.
- **Control:** your pawns on the arena map stay player pawns. Draft them, or leave them undrafted and they fight on their own.
- **Sides:** opponents belong to the hidden, always-hostile `BS_Gladiators` faction. AI teammates belong to the host faction. Animal opponents are manhunters.
- **Roster:** every arena keeps resident gladiators as world pawns. Their Elo rating feeds the rankings.
- **Rankings:** one Elo rating per pawn (vanilla `EloUtility`). The global, faction and settlement ladders filter the same ratings by where each pawn has fought.
- **Multiplayer:** every state change from the UI goes through one static class, `ArenaActions`, so we can mark its methods `[SyncMethod]`. Randomness uses `Rand`.

## Milestones

### M1: bouts at AI settlements (core loop)

1. Scaffold: csproj, About, deploy, self-test harness, debug actions.
2. Arena layouts: `ArenaLayoutDef` (ASCII grid + legend) and the pocket-map generator. Astra designs the layouts: see [arenas.md](arenas.md).
3. Arena presence: some tribal, pirate and empire settlements have an arena, chosen deterministically. The style follows the faction; capitals (faction leader's settlement) get the big layout.
4. Bout offers: a caravan at an arena settlement gets an **Arena** gizmo, which opens a dialog listing 2–4 bouts (format, rounds, opponent rank, rewards). You choose the pawns.
5. The bout: pawns leave the caravan for the arena map, opponents spawn, and the round ends when one side is all downed or dead. Between rounds, everyone heals fully.
6. Loser's fate: the host states its wish; the winner can execute, release or enslave. Matching the host's wish brings its doctors (tend all). Defying it costs goodwill.
7. Rewards and return: items, silver and goodwill go to the caravan, and the pawns rejoin it.
8. Rankings: Elo updates and a rankings tab in the arena dialog.

### M2: forced fights

Raid kidnaps into a captor's arena, total defeat (all colonists captured and fighting for survival), the merchant/event kidnap, and the Empire demand event (Royalty).

### M3: renown, teammates, event tournaments

Renown mood effects in combat, goodwill and relationships from AI teammates (with conversion and joining offers), and announced capital tournaments with a winner's ceremony.

### M4: DLC content

Ideology precept, Biotech gladiator breeding, Anomaly cultist teleport.

### M5: your own arena

A buildable arena at your colony that hosts bouts.
