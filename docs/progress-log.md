# Progress log

- 2026-12-13: Plan written ([plan.md](plan.md)): bouts on pocket maps, opponents in a hidden hostile faction, milestones M1–M5.
- 2026-12-13: Astra designed 9 arena layouts (Defs/ArenaLayouts, docs/arenas.md); Gemini wrote docs/research/ (arena mods, M2 vanilla APIs, Multiplayer API).
- 2026-12-13: M1 core loop built (Source/*.cs): arena presence, offers, pocket-map bouts, fates, rewards, Elo rankings, debug actions. `Tools/selftest.ps1 -Mode all`: 76/76 pass, no errors. Fix found in game: colonists only fight with hostility response Attack, so bouts set it and restore it.
- 2026-12-13: UI self-test (`-Mode ui`) screenshots both dialogs; MP sync added (`ArenaActions` `[SyncMethod]`s, offers rolled in world tick). Fixes: hostile hosts give no teammates, unarmed fighters get a lent gladius, dropped weapons come home.
- 2026-12-13: M2 core (Source/Captivity.cs): captivity, forced bouts, freedom, raid-kidnap diversion, total defeat + looters, game-over guard. `captivity` 9/9, `defeat` 10/10, no errors. selftest.ps1 now takes a lock and a per-run backup after two concurrent runs clobbered the user's ModsConfig.xml.
- 2026-12-13: M3 grand tournaments (Source/Tournaments.cs): announce incident at capitals, ceremony mood +30 for 30 days, one gift per champion. `grand` 8/8.
- 2026-12-13: M3 Renown built (Source/Renown.cs, Defs/Thoughts/BS_Renown.xml, Source/RenownDebug.cs, Source/SelfTestRenown.cs): cached renown tiers from Rankings, combat mood thoughts via DangerWatcher, Pawn.GetInspectString postfix, debug action, and self-test (`-Mode renown` 19/19 pass; `-Mode all` 95/95 pass, 0 errors).
- 2026-12-13: Merged Renown (Gemini). Integrated `all`: 126/126, no errors. Test fixes: quiet storyteller during self-tests, extra fighters generated when short, edge-spawned raiders, wealth-based looter check.
- 2026-12-13: M3 AI teammates (Source/Allies.cs): per-arena ally pool, +12 opinion memory and +2 goodwill per round won together, bonded allies may convert (Ideology) or join. `allies` 8/8 core, 9/9 DLC.
- 2026-12-13: M2 remaining events (Source/Abduction.cs, Source/EmpireDemand.cs, Defs/Misc/BS_Events.xml, Source/SelfTestEvents.cs): abduction incident into captivity, Royalty-gated Empire demand choice letter (silver bribe, prisoner handover to arena roster, delayed seizure + goodwill penalty on refusal/expiry) with MP `[SyncMethod]` actions and debug actions. Self-tests: `abduction` 6/6, `empire -Dlc` 21/21, `all` 132/132, `all -Dlc` 153/153, 0 errors.
- 2026-12-13: M4 Ideology arena precept (Defs/Ideology/BS_Precepts.xml): issue 'arena combat' glorious/don't care/shameful, HistoryEvent BS_FoughtInArena on voluntary series. `precept` 4/4 DLC, skips cleanly on core.
- 2026-12-13: M5 colony layouts reviewed. ArenaSite and ArenaAudience already default to 10% and wooden dining chairs. Layout tests require 100 seats per non-capital.
- 2026-12-13: Added Colony, three grids in Defs/ArenaLayouts/ArenaLayouts_Colony.xml and notes in docs/arenas.md. Release build passed with three existing warnings. Queued in-game verification.
- 2026-12-13: In-game layouts passed 60/60 with zero errors, including all 15 colony checks. See maintenance/2026-12-13/colony-layouts/Player-layouts.log.
- 2026-12-13: All layout checks passed in both full runs. Separate failures in renown (Player-all-threat.log) and natural combat (Player-all-fighter.log) prompted another unchanged run.
- 2026-12-13: Unchanged full run passed 167/167 with zero errors on RimWorld 1.7.5028. Retained Player-all.log and prior runs in maintenance/2026-12-13/colony-layouts/.
