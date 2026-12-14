# Existing RimWorld Arena, Gladiator & Tournament Mods

Survey of existing RimWorld arena, gladiator, duel, and tournament mods (plus vanilla *Ideology* duels as the baseline reference).

> **Verification note:** For closed-source Steam Workshop mods without a public source repository found in web search, internal implementation details (such as whether combat is driven by a custom `LordJob`, `JobDriver`, or `MentalState`) could not be directly inspected in C# and are flagged as unverified where inferred from Workshop descriptions.

---

## 1. Prisoner Arena / Prisoner Arena (Continued)

- **Links:**
  - Original by Gl0b: https://steamcommunity.com/sharedfiles/filedetails/?id=1668624708
  - Continued: https://steamcommunity.com/sharedfiles/filedetails/?id=2022581505 (also referenced on Workshop as `2015096189` in older listings)
- **Game versions:** Originally 1.0; Continued version updated for RimWorld 1.4, 1.5, and 1.6 (1.7 support unverified).
- **What it does:** Adds a buildable **Arena Spot** (Misc category). Players select two prisoners (extended in later updates to slaves, animals, mechs, and mutants) to fight either until downed/yield or to the death. Wardens haul combatants to the ring, colonists gather outside the ring to watch for recreation/joy, winners can earn glory or freedom, and a scoreboard tracks winners.
- **How it stages fights:** Same colony map around the Arena Spot. Wardens haul/escort fighters into the ring; fighters auto-equip weapons lying inside the arena radius (players drop and forbid weapons inside the ring so haulers don't remove them). *Unverified from source:* exact C# driver (likely custom `JobDriver`s / `LordJob` or forced hostile targeting on the home map).
- **Copy:** Clear non-lethal vs. lethal bout rules; persistent win scoreboard; allowing spectators to gather safely outside the pit.
- **Avoid:** Relying on players manually dropping/forbidding weapons on the floor so haulers don't steal them; home-map-only prisoner brawls that lack world/faction integration.

## 2. Rim Colosseum

- **Link:** https://steamcommunity.com/sharedfiles/filedetails/?id=1837625915 (Author: Shakecataz; requires Harmony)
- **Game versions:** Older Workshop release (exact 1.5/1.6/1.7 compatibility unverified; no public GitHub source found).
- **What it does:** Lets players build a customizable arena on their colony map using an Arena Bell, Rule Flags, Red/Blue team slots, White free-for-all slots, and spectator zones. Supports colonist kumites, prisoner fight clubs, firing squads, and gun duels. Modes include **Civilized** (stop at pain threshold), **Downed**, **Fatal**, **Ritual**, and **Training**. Spectators cheer and gamble (affecting mood), and fighters gain veteran records and real-world combat bonuses on their character tabs.
- **How it stages fights:** Same colony map using placed slot buildings and rule flags; *unverified from source* whether AI targeting uses a custom `LordJob`, custom `JobDriver`, or mental-state overrides.
- **Copy:** Multi-mode stop conditions (pain threshold / downed / fatal), team + free-for-all slot support, spectator mood/gambling feedback, and per-pawn career history/reputation.
- **Avoid:** Heavy manual furniture/slot/flag micromanagement before every match; restricting arenas solely to the player's home map.

## 3. Prisoner Fight Club

- **Link:** https://steamcommunity.com/sharedfiles/filedetails/?id=3442350030 (also referenced under `3439401712`)
- **Game versions:** Modern 1.5+ Workshop release (exact version tags beyond 1.5 unverified; no public source found).
- **What it does:** Adds a buildable **Sparring Mat** for prison barracks. Two prisoners brawl until one is downed; winners gain melee XP and increased recruitment resistance, losers lose melee XP and become easier to recruit. Spectators (colonists and prisoners) gain stacking mood buffs.
- **How it does it:** Same map inside prison rooms; *unverified from source* how brawls are triggered (`SocialFight` / custom `JobDriver`).
- **Copy:** Meaningful post-bout consequences beyond loot (skill XP, morale/recruitment effects).
- **Avoid:** Prison-only scope with no external factions, rankings, or tournament structure.

## 4. RimArena - Tactical Arena Battles

- **Link:** https://steamcommunity.com/sharedfiles/filedetails/?id=3792091550 (also indexed as `3257028947`; Author: DreyLiky)
- **Game versions:** Modern Workshop release with Biotech and Odyssey integration (exact version list unverified; no public source found).
- **What it does:** Adds a separate "Rim Arena" game mode from the main menu that bypasses colony management. Players configure squad loadouts and run **Base Capturing**, **Base Defense**, or **Wave Defense** matches, earning currency per kill for an between-round Arena Shop as environmental hazards escalate.
- **How it stages fights:** Dedicated standalone map/scenario mode started from the main menu rather than integrated into an ongoing campaign's world map.
- **Copy:** Between-round progression, enemy scaling based on squad strength, and curated tactical arena layouts.
- **Avoid:** Separating the arena into a disconnected main-menu arcade mode; Blood & Sand should stay integrated into an ongoing RimWorld campaign via world settlements, caravans, and forced-fight raids.

## 5. Ludus — Gladiateurs

- **Link:** https://steamcommunity.com/sharedfiles/filedetails/?id=3644... (Author: Boogies_man; exact numeric ID from search redirect unverified — search title `Ludus — Gladiateurs` on Steam Workshop)
- **Game versions:** Recent Workshop overhaul (exact RimWorld version tag unverified; requires new game, custom scenario "The Ludus", custom storyteller "The Editor of the Games").
- **What it does:** Full total-conversion Roman gladiator school sim. Removes raids, generates a Roman city map with districts and rival AI-controlled *ludi*, and runs automated league matchdays across 5 leagues of 10 houses, *venationes* (beast hunts), and consul challenges. Includes slave training equipment, 7 custom gladiator stats, crowd/consul boxes, and post-match verdicts (spare, recruit, execute).
- **How it stages fights:** On a dedicated Roman city map with automated matchdays and AI-controlled rival schools. *Unverified from source* whether automated combat uses custom `LordJob`s or `JobDriver`s.
- **Copy:** Post-match verdicts (spare/execute/recruit with host authority), league tiers, beast hunts (*venationes*), and named rival gladiator rosters.
- **Avoid:** Total-conversion lock-in (replacing raids, requiring a specific scenario/storyteller, removing vanilla factions) and heavy custom stat bloat.

## 6. RimJoust

- **Link:** https://steamcommunity.com/sharedfiles/filedetails/?id=3267597153 (Author: BenFD; requires Giddy-Up 2)
- **Game versions:** 1.4 / 1.5 era Workshop mod (1.6/1.7 status unverified; no public source found).
- **What it does:** Medieval jousting and grand melee tournament mod with single-elimination brackets, tournament boards, opening ceremonies, rival visitors, spectator recreation, and a lethality slider.
- **How it stages fights:** Colony map with visitor factions and custom tournament scheduling. *Unverified from source* how mount/joust combat AI is driven.
- **Copy:** Single-elimination bracket structure, tournament announcement/ceremony feel, and visitor/faction participation.
- **Avoid:** Hard mod dependencies (like Giddy-Up 2) or forcing mounts/jousting mechanics when Core RimWorld melee/ranged combat works cleanly.

## 7. V-Mods Duel & Vanilla Ideology (`LordJob_Ritual_Duel`)

- **Links:**
  - V-Mods Duel: https://steamcommunity.com/sharedfiles/filedetails/?id=3368369324
  - Vanilla Ideology: `RimWorld.LordJob_Ritual_Duel` in `Assembly-CSharp.dll` (1.7.5005)
- **Game versions:** Vanilla Ideology (1.3–1.7); V-Mods Duel (1.5+, 1.7 unverified).
- **What it does / how it stages fights:**
  - Vanilla `LordJob_Ritual_Duel` (verified via `ilspycmd`) stages a 1v1 duel on the colony map using a `LordJob_Ritual` subclass. It tracks `duelists`, adds them to `pawnsDeathIgnored` (to suppress normal death penalties/reactions during ritual duels), overrides `ShouldRemovePawn` so `PawnLostCondition.Incapped` does not immediately eject the pawn from the Lord, cycles between `DuelBehaviorStage.Move` and `DuelBehaviorStage.Attack` via `LordJobTick` + `InterruptDuelistJobs()`, and drops equipped primary weapons on `ApplyOutcome`. Notably, `JobGiver_AIFightEnemy.TryGiveJob` has a specific vanilla carve-out allowing `IsColonist` pawns with `HostilityResponseMode != Attack` to still fight if their `LordJob` is `LordJob_Ritual_Duel` and `duelists.Contains(pawn)`.
  - V-Mods Duel removes the vanilla Ideology meme restriction so any colony can schedule duels repeatedly with colonists, slaves, or prisoners.
- **Copy:** Handling `PawnLostCondition.Incapped` cleanly so downed fighters stay tracked until round resolution; understanding `JobGiver_AIFightEnemy`'s `HostilityResponseMode` check (if a player pawn is left undrafted in Blood & Sand, `playerSettings.hostilityResponse` must be `Attack` or patched/overridden, otherwise `JobGiver_AIFightEnemy` returns `null`!).
- **Avoid:** Depending on Ideology DLC for core arena combat, or stripping/dropping weapons mid-tournament when multi-round bouts need pawns to keep their gear.

---

## Lessons for Blood & Sand

1. **Pocket map vs. colony map:** Existing mods almost all cram arenas onto the player's home map (creating pathing, hauler, and furniture-micromanagement headaches) or split into a disconnected main-menu mode (*RimArena*). Using a generated `PocketMapUtility` pocket map tied to world settlements gives clean arena layouts without cluttering the home map or breaking campaign continuity.
2. **Don't rely on `LordJob_Ritual_Duel`'s hardcoded exceptions:** `JobGiver_AIFightEnemy` only bypasses `HostilityResponseMode != Attack` for `LordJob_Ritual_Duel` specifically. Undrafted player pawns in Blood & Sand will refuse to fight via vanilla `JobGiver_AIFightEnemy` if their hostility response is `Flee` or `Ignore` unless handled explicitly.
3. **Clear, enforced bout end-conditions:** *Rim Colosseum* and *Prisoner Arena* show players value unambiguous win rules (downed vs. fatal) and automatic gear/medical handling without haulers interfering.
4. **Rich post-match drama without total-conversion bloat:** *Ludus*'s host verdict (execute/spare/enslave), *RimJoust*'s tournament brackets/ceremonies, and *Prisoner Arena*'s persistent leaderboards fit naturally onto vanilla pawns, world settlements, and `EloUtility` without custom stats or mandatory DLC/framework dependencies.
5. **Preserve fighter inventory/weapons:** *Prisoner Arena* required players to forbid weapons on the ground; Blood & Sand should spawn fighters with their equipped gear intact and restore them cleanly between rounds.
