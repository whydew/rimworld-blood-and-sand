# RimWorld 1.7.5005 Vanilla APIs for M2 & Core Arena Loop

Decompiled directly from `C:\Program Files (x86)\Steam\steamapps\common\RimWorld\Assembly-CSharp.dll` (1.7.5005) using `ilspycmd`.

---

## a. Kidnapping & `KidnappedPawnsTracker`

### Exact Signatures
- `RimWorld.JobGiver_Kidnap : ThinkNode_JobGiver`
  - `protected override Job TryGiveJob(Pawn pawn)` — finds exit spot via `RCellFinder.TryFindBestExitSpot(pawn, out var spot)` and victim via `KidnapAIUtility.TryFindGoodKidnapVictim(pawn, 18f, out var victim)` when `!GenAI.InDangerousCombat(pawn)`, returning `JobMaker.MakeJob(JobDefOf.Kidnap)` (`targetA = victim`, `targetB = spot`, `count = 1`).
- `RimWorld.JobDriver_Kidnap : JobDriver_TakeAndExitMap`
  - `protected Pawn Takee => (Pawn)Item;`
  - `protected override IEnumerable<Toil> MakeNewToils()` — fails if `Takee == null || (!Takee.Downed && Takee.Awake())`, then runs `JobDriver_TakeAndExitMap` toils (`GotoThing`, `StartCarryThing`, `GotoCell` exit spot calling `pawn.ExitMap(allowedToJoinOrCreateCaravan: true, ...)`).
- `RimWorld.KidnapAIUtility`
  - `public static bool TryFindGoodKidnapVictim(Pawn kidnapper, float maxDist, out Pawn victim, List<Thing> disallowed = null)` — requires `Humanlike`, `Downed`, `pawn.Faction == Faction.OfPlayer`, `pawn.Faction.HostileTo(kidnapper.Faction)`, `kidnapper.CanReserve(pawn)`, and (if Anomaly active) `!pawn.IsSubhuman`.
- `RimWorld.KidnappedPawnsTracker : IExposable` (held on `Faction.kidnapped`)
  - `public List<Pawn> KidnappedPawnsListForReading => kidnappedPawns;`
  - `public void Kidnap(Pawn pawn, Pawn kidnapper)` — calls `pawn.PreKidnapped(kidnapper)`, `pawn.DeSpawnOrDeselect()`, adds `pawn` to `kidnappedPawns`, calls `Find.WorldPawns.PassToWorld(pawn)` (default `PawnDiscardDecideMode.Decide`; note `WorldPawns.GetSituation(p)` returns `WorldPawnSituation.Kidnapped` via `PawnUtility.IsKidnappedPawn(p)` which prevents GC discarding), gives `PawnDiedOrDownedThoughtsKind.Lost` thoughts, fires `LetterDefOf.NegativeEvent`, sends `"Kidnapped"` quest signal, and calls `Find.GameEnder.CheckOrUpdateGameOver()`.
  - `public void RemoveKidnappedPawn(Pawn pawn)` — removes `pawn` from `kidnappedPawns` and calls `PawnDiedOrDownedThoughtsUtility.RemoveLostThoughts(pawn)` if `pawn.Faction == Faction.OfPlayer`.
  - `public void KidnappedPawnsTrackerTick()` — every `15051` ticks, each kidnapped pawn has `Rand.MTBEventOccurs(30f, 60000f, 15051f)` chance to convert (`SetFaction(faction)` and remove from `kidnappedPawns`).
- `Verse.Pawn`
  - `public void PreKidnapped(Pawn kidnapper)` — notifies storyteller, records `KidnappedColonist` tale, unclaims ownership, clears non-slave guest status (`guest.SetGuestStatus(null)`), notifies relations, and calls `ClearMind_NewTemp()`.
- `RimWorld.Planet.WorldPawns`
  - `public void PassToWorld(Pawn pawn, PawnDiscardDecideMode discardMode = PawnDiscardDecideMode.Decide)` — requires `!pawn.Spawned`.
  - `public void RemovePawn(Pawn p)` — removes pawn from `WorldPawns` (automatically ticking mothballed state if needed).

### Notes for M2
To pull a kidnapped pawn out of `captorFaction.kidnapped` and spawn them onto an arena pocket map:
1. Call `captorFaction.kidnapped.RemoveKidnappedPawn(pawn)` (clears tracker + removes "lost colonist" mood thoughts).
2. If spawning onto a map, call `Find.WorldPawns.RemovePawn(pawn)` if `Find.WorldPawns.Contains(pawn)`, then `GenSpawn.Spawn(pawn, cell, arenaMap)` (note: `GenSpawn.Spawn` handles map placement, or if keeping them in `WorldPawns` while off-map, keep them out of `RemovePawn` until spawned).
3. Watch `KidnappedPawnsTrackerTick()`: every 15,051 ticks (~6 in-game hours) there is an MTB 30-day chance vanilla calls `pawn.SetFaction(faction)` and removes them from `kidnappedPawns`. If Blood & Sand stores kidnapped gladiators in `Faction.kidnapped` for long periods, either transfer them to a custom tracker or patch `KidnappedPawnsTrackerTick` for arena captives so they don't silently defect.

---

## b. Game Over (`GameEnder`)

### Exact Signatures
- `RimWorld.GameEnder : IExposable`
  - `public bool gameEnding;`
  - `private int ticksToGameOver = -1;` (`GameEndCountdownDuration = 400`, `NewWanderersDelay = 20000`)
  - `public void CheckOrUpdateGameOver()` — sets `gameEnding = false` and returns early if:
    1. `Find.TickManager.TicksGame < 300`
    2. `ShipCountdown.CountingDown`, or Odyssey gravship cutscene / `Find.CurrentGravship != null`
    3. Any `Map` in `Find.Maps` has `map.mapPawns.FreeColonistsSpawnedOrInPlayerEjectablePodsCount >= 1`
    4. Any spawned pawn on any map is carrying (`carryTracker.CarriedThing`) a `Pawn` with `IsFreeColonist`
    5. Anomaly `DeathRefusalUtility.PlayerHasCorpseWithDeathRefusal()`
    6. Any `Caravan` in `Find.WorldObjects.Caravans` satisfies `IsPlayerControlledWithFreeColonist(caravan)` (`caravan.IsPlayerControlled` and contains a pawn where `pawn.IsColonist && pawn.HostFaction == null`)
    7. Any `TravellingTransporters` has `PodsHaveAnyFreeColonist`
    8. `QuestUtility.TotalBorrowedColonistCount() > 0` (returns without clearing `gameEnding`, though normally `gameEnding` was false)
    9. Anomaly: any unspawned colonist (`IsColonist && HostFaction == null`) on a map inside `CompDevourer`
    Otherwise sets `gameEnding = true; ticksToGameOver = 400;`.
  - `public void GameEndTick()` — decrements `ticksToGameOver`; at `0` posts `LetterDefOf.GameEnded`; at `20000` ticks after game over offers "Create New Wanderers" if `CanSpawnNewWanderers()`. Note: if `gameEnding` becomes `false` again, `GameEndTick` automatically removes the `LetterDefOf.GameEnded` letter.

### Notes for M2 ("All colonists downed and carried off")
Vanilla `GameEnder.CheckOrUpdateGameOver()` returns `gameEnding = false` while a raider is carrying a downed colonist (`carryTracker.CarriedThing is Pawn { IsFreeColonist: not false }`), **but triggers `gameEnding = true` the moment the last colonist is kidnapped (`DeSpawnOrDeselect()` + `PassToWorld`) or all remaining colonists leave `Find.Maps` into `Faction.kidnapped`**, because `GameEnder` does NOT check `KidnappedPawnsTracker`!
To prevent game over on total defeat:
- **Option 1 (Patch `GameEnder.CheckOrUpdateGameOver`):** Postfix (or prefix) `GameEnder.CheckOrUpdateGameOver` (and `CanSpawnNewWanderers` if needed) so if the colony has active arena captives tracked by Blood & Sand's `WorldComponent` (or in transition to the captor's arena), `gameEnding = false`.
- **Option 2 (Keep on arena pocket map):** Once the captured colonists are spawned on the captor's arena pocket map as player colonists (`IsColonist && HostFaction == null`, `FreeColonistsSpawnedOrInPlayerEjectablePodsCount >= 1`), `CheckOrUpdateGameOver()` naturally sets `gameEnding = false` and clears any `LetterDefOf.GameEnded` letter! So patching `CheckOrUpdateGameOver` is primarily needed for the transition window between capture/kidnap and spawning into the arena (or between forced rounds if held off-map).

---

## c. Caravans & Pocket Maps

### Caravan Signatures
- `RimWorld.Planet.Caravan : WorldObject, IThingHolder, ...`
  - `public ThingOwner<Pawn> pawns;` (`List<Pawn> PawnsListForReading => pawns.InnerListForReading`)
  - `public void AddPawn(Pawn p, bool addCarriedPawnToWorldPawnsIfAny)` — despawns `p` if spawned (`p.DeSpawnOrDeselect()`), adds to `pawns`, auto-captures non-player humanlikes via `CaravanUtility.ShouldAutoCapture`. Note: `Caravan.TickInterval` calls `CheckAnyNonWorldPawns()` and **logs an error + removes any pawn where `!pawns[i].IsWorldPawn()`**, so pawns in a caravan MUST remain registered in `Find.WorldPawns`!
  - `public void RemovePawn(Pawn p)` — **literally only calls `pawns.Remove(p);`**. It does **NOT** destroy the caravan when `pawns.Count == 0`, nor does it move/drop `p.inventory`!
  - `public void RemoveAllPawns()` — calls `pawns.Clear()`.
  - `public void Notify_PawnRemoved(Pawn p)` — called by `ThingOwner<Pawn>` removal; updates colonist bar, inventory/carry/bed/baby caches.
  - `public void Notify_MemberDied(Pawn member)` — when no owner (`CaravanUtility.IsOwner(x, Faction)`) remains, loops `CaravanInventoryUtility.AllInventoryItems(this)` calling `Notify_AbandonedAtTile(Tile)`, clears `pawns`, and calls `Destroy()`.
- `RimWorld.Planet.CaravanMaker`
  - `public static Caravan MakeCaravan(IEnumerable<Pawn> pawns, Faction faction, PlanetTile startingTile, bool addToWorldPawnsIfNotAlready)` — creates `WorldObjectDefOf.Caravan`, adds to `Find.WorldObjects`, adds pawns, sets caravan name & unique ID.
- `RimWorld.Planet.CaravanEnterMapUtility`
  - `public static void Enter(Caravan caravan, Map map, CaravanEnterMode enterMode, CaravanDropInventoryMode dropInventoryMode = CaravanDropInventoryMode.DoNotDrop, bool draftColonists = false, Predicate<IntVec3> extraCellValidator = null)` — spawns every pawn from `caravan`, optionally drops inventory (`DropInstantly` / `UnloadIndividually` / `DoNotDrop`), calls `caravan.RemoveAllPawns(); if (!caravan.Destroyed) caravan.Destroy();`.
- `RimWorld.Planet.CaravanExitMapUtility`
  - `public static Caravan ExitMapAndCreateCaravan(IEnumerable<Pawn> pawns, Faction faction, PlanetTile exitFromTile, PlanetTile directionTile, PlanetTile destinationTile, bool sendMessage = true)` — creates a caravan, calls `ExitMap(false, exitDir)`, ensures all pawns are in `Find.WorldPawns`, notifies `map.Parent`.
- `RimWorld.Planet.CaravanInventoryUtility`
  - `public static List<Thing> AllInventoryItems(Caravan caravan)` — collects items from every pawn's `pawn.inventory.innerContainer` (caravans have **no separate caravan-level inventory container**; all items live in `pawn.inventory.innerContainer`!).

### Caravan Last-Pawn Pitfalls
1. **Items live on pawns:** A caravan has no separate inventory `ThingOwner`. If you remove the last pawn from a caravan (e.g. a 1-pawn caravan enters a 1v1 arena), **all caravan items remain inside that pawn's `pawn.inventory.innerContainer`** unless moved. If that pawn dies or loses items, or if you call `caravan.Destroy()` without transferring pawns/items, anything still inside pawns inside `caravan.pawns` is lost.
2. **Empty caravan behavior:** Calling `caravan.RemovePawn(lastPawn)` leaves an empty `Caravan` on the world map (`pawns.Count == 0`) that will likely NRE or behave weirdly in UI/pather (`AllOwnersDowned` returns `true`, `MassCapacity` = 0) if left around.
3. **Recommended M1/M2 pattern:**
   - If leaving non-combatant caravan pawns on the world map, simply `caravan.RemovePawn(fighter)` and `Find.WorldPawns.RemovePawn(fighter)` (or keep the caravan intact with the remaining pawns/animals holding inventory via `CaravanInventoryUtility.MoveAllInventoryToSomeoneElse` like `Dialog_SplitCaravan` does).
   - If **all** pawns in the caravan enter the arena (e.g., 1-pawn solo caravan), either:
     - Store a reference to the origin `PlanetTile` (and/or stash extra items/animals on an arena holding tracker or let the fighter keep their inventory) and **destroy the empty caravan** (or hide/recreate it via `CaravanMaker.MakeCaravan` on return), OR
     - Better: `CaravanEnterMapUtility.Enter(caravan, arenaMap, ...)` moves everyone in, and on exit `CaravanExitMapUtility.ExitMapAndCreateCaravan` (or `CaravanMaker.MakeCaravan` + `Find.WorldPawns.PassToWorld`) rebuilds the caravan at the settlement's `PlanetTile`. If some pawns stay outside in the caravan, only remove the fighters (`caravan.RemovePawn(p)` + `Find.WorldPawns.RemovePawn(p)` + `GenSpawn.Spawn(p, cell, arenaMap)`) and re-add them (`p.DeSpawnOrDeselect()` + `Find.WorldPawns.PassToWorld(p)` + `caravan.AddPawn(p, false)`) when the bout ends.

### Pocket Maps (`PocketMapUtility`, `PocketMapParent`, `MapDeiniter`)
- `Verse.PocketMapUtility`
  - `public static Map GeneratePocketMap(IntVec3 size, MapGeneratorDef generatorDef, IEnumerable<GenStepWithParams> extraGenStepDefs, Map sourceMap)` — creates `WorldObjectDefOf.PocketMap` (`PocketMapParent`), sets `sourceMap` and `mapGenerator`, calls `MapGenerator.GenerateMap(..., isPocketMap: true)`, and adds it to `Find.World.pocketMaps`.
  - `public static void DestroyPocketMap(Map map)` — removes `PocketMapParent` from `Find.World.pocketMaps`, calls `Current.Game.DeinitAndRemoveMap(map, notifyPlayer: true)`, and sets `Find.World.renderer.wantedMode = WorldRenderMode.None`.
- `RimWorld.Planet.PocketMapParent : MapParent`
  - Fields: `public Map sourceMap; public MapGeneratorDef mapGenerator;`
  - Does **not** override `ShouldRemoveMapNow(out bool alsoRemoveWorldObject)` (base `MapParent.ShouldRemoveMapNow` returns `false`), so a `PocketMapParent` is **never auto-removed by `MapParent.TickInterval`**. You must explicitly call `PocketMapUtility.DestroyPocketMap(map)`.
  - `sourceMap` can safely be `null`! `PocketMapParent` only scribes `sourceMap` via `Scribe_References.Look(ref sourceMap, "sourceMap")` and never dereferences it itself. (`UndercaveMapComponent` reads `SourceMap?.listerThings...` with null propagation). Passing `sourceMap: null` to `GeneratePocketMap` when launching from a world caravan is safe as long as your custom `GenStep`s / `MapComponent`s don't assume `sourceMap != null`.
- `Verse.MapDeiniter`
  - `public static void Deinit(Map map, bool notifyPlayer)` — calls `PassPawnsToWorld(map, notifyPlayer)`.
  - **CRITICAL TRAP in `PassPawnsToWorld`:** For every pawn still left on `map` when `DestroyPocketMap` runs:
    - If `pawn.IsColonist && map.ParentFaction != null && map.ParentFaction.HostileTo(Faction.OfPlayer)`, it calls `map.ParentFaction.kidnapped.Kidnap(pawn, null)`!
    - Otherwise if `pawn.Faction == Faction.OfPlayer || pawn.HostFaction == Faction.OfPlayer`, it gives `PawnDiedOrDownedThoughtsKind.Lost` and posts `"LetterLabelPawnsLostBecauseMapClosed_Home"` (`map.IsPocketMap` uses the `_Home` text!) and passes them to `WorldPawns`.
    - **Therefore:** Always evacuate/re-add all player pawns back to their `Caravan` (or target map) **before** calling `PocketMapUtility.DestroyPocketMap(arenaMap)`, and keep `PocketMapParent.Faction` `null` (or non-hostile) unless intended.

---

## d. Healing Everything & Instant Tending

### Exact Signatures
- `Verse.HealthUtility`
  - `public static void HealNonPermanentInjuriesAndRestoreLegs(Pawn p)` — removes all `Hediff_Injury` where `!hediff.IsPermanent()`, and restores `Hediff_MissingPart` only if `BodyPartTagDefOf.MovingLimbCore`. (Does **not** remove `HediffDefOf.BloodLoss`!).
  - `public static TaggedString FixWorstHealthCondition(Pawn pawn, params HediffDef[] exclude)` — fixes one worst condition (life-threatening, lethal blood loss, brain scar, biggest missing part, etc.) via `Cure(hediff)` / `Cure(part, pawn)`.
  - `public static void AdjustSeverity(Pawn pawn, HediffDef hdDef, float sevOffset)`
- `Verse.Pawn_HealthTracker`
  - `public void RemoveHediff(Hediff hediff)` — properly fires `PreRemoved()`, removes from `hediffSet.hediffs`, dirties cache, fires `PostRemoved()`, runs `CheckForStateChange`, updates renderer.
  - `public bool HasHediffsNeedingTend(bool forAlert = false)`
- `RimWorld.TendUtility`
  - `public static void DoTend(Pawn doctor, Pawn patient, Medicine medicine)` — calls `CalculateBaseTendQuality(doctor, patient, medicine?.def)` and `GetOptimalHediffsToTendWithSingleTreatment(...)`, then calls `hediff.Tended(quality, maxQuality, i)` on one treatment batch. (Note: `WorldPawns.AddPawn` loops `while (ShouldAutoTendTo(p) && num < 30) TendUtility.DoTend(null, p, null);`).
- `Verse.Hediff`
  - `public virtual bool TendableNow(bool ignoreTimer = false)` (on `Hediff`)
  - `public virtual void Tended(float quality, float maxQuality, int batchPosition = 0)`

### Recommended Patterns
1. **Between-rounds full heal (injuries + blood loss, keeping missing parts/scars if desired, or all non-permanent wounds):**
   Iterate a copy (`var hediffs = pawn.health.hediffSet.hediffs.ToList()`):
   - Remove `Hediff_Injury inj` where `!inj.IsPermanent()` via `pawn.health.RemoveHediff(inj)` (or remove all `Hediff_Injury` if scars should heal too).
   - Remove `HediffDefOf.BloodLoss` (`var bl = pawn.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.BloodLoss); if (bl != null) pawn.health.RemoveHediff(bl);`).
   - Do **not** call `RestorePart` so missing parts stay missing as specified.
   - Note: `RemoveHediff` triggers `CheckForStateChange`, which clears downed/pain-shock state once injuries/blood loss are removed.
2. **Instant tend all hediffs (host's doctors tending after a bout):**
   Either loop `DoTend` with a doctor pawn (up to e.g. 50 iterations while `pawn.health.HasHediffsNeedingTend()`, passing `medicine: null` or high-potency values), **or** directly compute quality via `TendUtility.CalculateBaseTendQuality(doctor, patient, medicineDef)` and call `hediff.Tended(quality, maxQuality, i)` for every `hediff` in `patient.health.hediffSet.hediffs.ToList()` where `hediff.TendableNow()`. Calling `Tended(...)` directly guarantees 100% of bleeding/tendable wounds are tended in one pass without consuming item stacks or missing multi-injury batches when `medicine == null`.

---

## e. Lords & AI-vs-AI Combat on One Map

### Exact Signatures
- `Verse.AI.Group.LordJob_DefendPoint : LordJob`
  - `public LordJob_DefendPoint(IntVec3 point, float? wanderRadius = null, float? defendRadius = null, bool isCaravanSendable = false, bool addFleeToil = true)`
  - Creates `LordToil_DefendPoint` assigning `DutyDefOf.Defend` (`Duties_Misc.xml`: runs `JobGiver_AIDefendPoint` with `targetAcquireRadius = 65`, `targetKeepRadius = 72`, then `JobGiver_WanderNearDutyLocation`). `LordJob_DefendPoint` has **no flee/timeout/kidnap transitions** of its own (`addFleeToil` only governs whether `LordMaker.MakeNewLord` appends a panic-flee transition if applicable).
- `RimWorld.LordJob_AssaultThings : LordJob`
  - `public LordJob_AssaultThings(Faction assaulterFaction, List<Thing> things, float damageFraction = 1f, bool useAvoidGridSmart = false)`
  - Assigns `DutyDefOf.AssaultThing` targeting specific `Thing` instances in `things` (`JobGiver_AIFightEnemies` with `targetAcquireRadius = 20`, then `JobGiver_AITrashDutyFocus`), transitioning to `LordToil_ExitMapAndDefendSelf` once `Trigger_ThingsDamageTaken` reaches `damageFraction`.
- `RimWorld.LordJob_AssaultColony : LordJob, ILordAvoidTraps`
  - `public LordJob_AssaultColony(Faction assaulterFaction, bool canKidnap = true, bool canTimeoutOrFlee = true, bool sappers = false, bool useAvoidGridSmart = false, bool canSteal = true, bool breachers = false, bool canPickUpOpportunisticWeapons = false)`
  - Assigns `DutyDefOf.AssaultColony` (`Duties_Misc.xml`: `JobGiver_AIFightEnemies` acquire 65 / keep 72 -> `JobGiver_AITrashColonyClose` -> `JobGiver_AITrashBuildingsDistant` -> `JobGiver_AIGotoNearestHostile` -> `JobGiver_AISapper`).

### Behavior When No Player-Faction Targets Exist & AI-vs-AI Targeting
1. **How AI pawns pick targets:** Both `JobGiver_AIFightEnemies` (`AssaultColony` / `AssaultThing`) and `JobGiver_AIDefendPoint` (`Defend`) inherit `JobGiver_AIFightEnemy` -> `AttackTargetFinder.BestAttackTarget(...)` -> `Map.attackTargetsCache.GetPotentialTargetsFor(pawn)`.
   - `AttackTargetsCache.GetPotentialTargetsFor(IAttackTargetSearcher th)` collects:
     - All `IAttackTarget`s in `TargetsHostileToFaction(thing.Faction)` where `thing.HostileTo(item.Thing)` (`GenHostility.HostileTo`),
     - Plus `pawnsInAggroMentalState` and `factionlessHumanlikes` where `thing.HostileTo(...)`.
   - `JobGiver_AIGotoNearestHostile` also iterates `pawn.Map.attackTargetsCache.GetPotentialTargetsFor(pawn)` directly—it is **not** limited to `Faction.OfPlayer`!
   - Therefore, **two non-player AI groups whose factions are hostile (`factionA.HostileTo(factionB)` or `GenHostility.HostileTo(pawnA, pawnB)`) WILL acquire and attack each other** under `LordJob_DefendPoint`, `LordJob_AssaultColony`, or `LordJob_AssaultThings` even with zero player pawns on the map!
2. **Traps in `LordJob_AssaultColony` when used for arenas:**
   - `LordJob_AssaultColony` attaches `Trigger_BecameNonHostileToPlayer` (exits map if `assaulterFaction` is not hostile to `Faction.OfPlayer`!), `JobGiver_AITrashColonyClose` (checks `pawn.HostileTo(Faction.OfPlayer)` and bashes player buildings), and `Trigger_FractionColonyDamageTaken` / `Trigger_KidnapVictimPresent` / `Trigger_HighValueThingsAround` unless `canTimeoutOrFlee: false, canKidnap: false, canSteal: false`.
   - Crucially, if an AI teammate faction (e.g. host faction) is **neutral/allied to the player**, giving them `LordJob_AssaultColony` will immediately trigger `Trigger_BecameNonHostileToPlayer` and make them **exit the map**!
   - **Recommendation:** Use `LordJob_DefendPoint(arenaCenter, wanderRadius: ..., defendRadius: ..., addFleeToil: false)` or a **custom `LordJob_ArenaCombat`** with a `LordToil` assigning `DutyDefOf.AssaultColony` / `DutyDefOf.Defend` (or custom `DutyDef` with `JobGiver_AIFightEnemies` + `JobGiver_AIGotoNearestHostile` without `AITrashColonyClose` / `AISapper` / `ExitMap` triggers). Also check `JobGiver_AIFightEnemy.TryGiveJob`: undrafted player pawns (`pawn.IsColonist`) return `null` unless `pawn.playerSettings.hostilityResponse == HostilityResponseMode.Attack`!

---

## f. Executing, Releasing or Enslaving a Downed Hostile Pawn from Code

### Exact Signatures
- **Execute:** `RimWorld.ExecutionUtility`
  - `public static void DoExecutionByCut(Pawn executioner, Pawn victim, int bloodPerWeight = 8, bool spawnBlood = true)` — drops blood filth, records `SlaughteredAnimal` if animal, cuts `ExecuteCutPart(victim)` (handles Biotech `GeneDefOf.Deathless` by targeting brain with 9999 damage), calls `victim.Kill(damageInfo)` if still alive, plays `SoundDefOf.Execute_Cut`.
  - `RimWorld.ThoughtUtility`
    - `public static void GiveThoughtsForPawnExecuted(Pawn victim, Pawn executioner, PawnExecutionKind kind)` — records `HistoryEventDefOf.ExecutedPrisoner` (only if `victim.IsPrisoner`) / colonist execution thoughts. (Call only if you want execution mood/ideo events; skip or pass `PawnExecutionKind.GenericBrutal` as designed).
- **Enslave:** `RimWorld.GenGuest` *(Note: `RimWorld.SlaveUtility` does **not** exist in 1.7.5005; slave helpers live in `GenGuest` and `SlaveRebellionUtility`)*
  - `public static void EnslavePrisoner(Pawn warden, Pawn prisoner)`
  - `public static bool TryEnslavePrisoner(Pawn warden, Pawn prisoner)` — checks `!prisoner.IsSlave`, handles creepjoiners, clears hidden faction (`if (prisoner.Faction != null && prisoner.Faction.def.hidden) prisoner.SetFactionDirect(null)`), calls `prisoner.guest.SetGuestStatus(warden.Faction, GuestStatus.Slave)`, sends message, records `HistoryEventDefOf.EnslavedPrisoner` / `EnslavedPrisonerNotPreviouslyEnslaved`, and calls `prisoner.apparel.UnlockAll()`.
  - **Caveat on downed non-prisoner hostiles:** `TryEnslavePrisoner` calls `prisoner.guest.SetGuestStatus(warden.Faction, GuestStatus.Slave)` directly (which sets `pawn.SetFaction(newHost)` and `guestStatusInt = GuestStatus.Slave`, `hostFactionInt = null`, `slaveFactionInt = originalFaction`). It does **not** require `prisoner.IsPrisoner` first, though clearing `pawn.Faction` if `hidden` (`BS_Gladiators`) sets `slaveFactionInt = null` (or if you want them to remember no former faction, `SetFactionDirect(null)` or leaving their origin faction first is clean). Note: `GuestStatus.Slave` requires Ideology DLC semantics to function fully as a slave; verify `ModsConfig.IdeologyActive` before offering enslavement (or recruit/imprison when Ideology is inactive).
- **Release:** `RimWorld.GenGuest` & `RimWorld.Faction`
  - `public static void PrisonerRelease(Pawn p)` — adds `WasImprisoned` thought if player/wild, restores `SlaveFaction` if set, calls `GuestRelease(p)` (sets `p.guest.Released = true`, finds exit cell via `RCellFinder.TryFindBestExitSpot(p, out spot)` and assigns `JobDefOf.Goto` with `exitMapOnArrival = true`, calls `p.Notify_Released()`).
  - **Caveat for downed hostiles on an arena map:** A downed pawn cannot walk to an exit spot via `JobDefOf.Goto`, and a hostile `BS_Gladiators` pawn is not a prisoner (`p.guest.Released` only stops warden capture logic). For releasing a defeated arena opponent from code: remove from map (`p.DeSpawnOrDeselect()`), heal/tend if applicable, return to world/resident roster (`Find.WorldPawns.PassToWorld(p)`), and apply any goodwill/reputation change via `hostFaction.TryAffectGoodwillWith(Faction.OfPlayer, delta, ...)` (`RimWorld.Faction.TryAffectGoodwillWith(Faction other, int goodwillChange, bool canSendMessage = true, bool canSendHostilityLetter = true, HistoryEventDef reason = null, GlobalTargetInfo? lookTarget = null)`).
