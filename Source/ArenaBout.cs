using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace BloodAndSand
{
    public enum BoutStage
    {
        Fighting,
        AwaitingFate,
        Done,
    }

    public enum LoserFate
    {
        Execute,
        Release,
        Enslave,
    }

    /// <summary>A beaten opponent waiting for the winner's call, and what the host wants.</summary>
    public class PendingFate : IExposable
    {
        public Pawn pawn;
        public bool hostWantsDeath;

        public void ExposeData()
        {
            Scribe_References.Look(ref pawn, "pawn");
            Scribe_Values.Look(ref hostWantsDeath, "hostWantsDeath");
        }
    }

    /// <summary>
    /// Runs a bout series on its arena map: spawns each round, detects its end, applies the loser's
    /// fate, heals between rounds, then pays out and sends everyone back to the caravan.
    /// </summary>
    public class MapComponent_ArenaBout : CustomMapComponent
    {
        public const int CheckInterval = 60;
        public const int RoundTimeoutTicks = GenDate.TicksPerHour * 12;
        public const int DefyGoodwill = -15;

        public ArenaLayoutDef layout;
        public IntVec3 origin;
        public Settlement host;
        public Caravan caravan;
        public BoutOffer offer;
        public BoutStage stage;
        public int round = 1;
        public int roundsWon;
        public int roundStartTick;
        public bool lastRoundWon;
        public List<Pawn> fighters = new List<Pawn>();
        public List<Pawn> spectators = new List<Pawn>();
        public List<Pawn> teammates = new List<Pawn>();
        public List<Pawn> opponents = new List<Pawn>();
        public List<Pawn> captives = new List<Pawn>();
        /// <summary>Caravan members (animals, prisoners) waiting in the host's pens because no owner stayed with them.</summary>
        public List<Pawn> held = new List<Pawn>();
        public List<PendingFate> pendingFates = new List<PendingFate>();
        /// <summary>Each fighter's own hostility response, restored when they leave; in the arena they must attack.</summary>
        public List<HostilityResponseMode> savedResponses = new List<HostilityResponseMode>();
        /// <summary>Weapons the host lent to fighters who came unarmed; taken back when they leave.</summary>
        public List<Thing> loaned = new List<Thing>();
        /// <summary>Weapons fighters brought; a downed pawn drops theirs on the sand, so it is handed back on the way out.</summary>
        public List<Thing> ownWeapons = new List<Thing>();

        public MapComponent_ArenaBout(Map map) : base(map) { }

        public static MapComponent_ArenaBout Of(Map map) => map?.GetComponent<MapComponent_ArenaBout>();

        public bool Active => host != null && stage != BoutStage.Done;

        public WorldObjectComp_Arena Arena => WorldObjectComp_Arena.Of(host);

        public static MapComponent_ArenaBout Running(WorldObjectComp_Arena arena) =>
            Find.Maps.Select(Of).FirstOrDefault(b => b != null && b.Active && b.host == arena.Settlement);

        public IEnumerable<IntVec3> CellsOf(char symbol)
        {
            for (int x = 0; x < layout.Width; x++)
                for (int z = 0; z < layout.Height; z++)
                    if (layout.SymbolAt(x, z) == symbol) yield return origin + new IntVec3(x, 0, z);
        }

        public IntVec3 Center => origin + new IntVec3(layout.Width / 2, 0, layout.Height / 2);

        public IEnumerable<Pawn> SideA => fighters.Concat(teammates);

        private static bool Standing(Pawn p) => p.Spawned && !p.Dead && !p.Downed;

        // ---------- series flow ----------

        public void Begin(Settlement host, Caravan caravan, BoutOffer offer, List<Pawn> chosen)
        {
            this.host = host;
            this.caravan = caravan;
            this.offer = offer;
            fighters = chosen.ToList();
            List<IntVec3> starts = CellsOf(ArenaLayoutDef.SideA).InRandomOrder().ToList();
            int i = 0;
            foreach (Pawn p in fighters)
            {
                GenSpawn.Spawn(p, starts[i++ % starts.Count], map);
                savedResponses.Add(p.playerSettings.hostilityResponse);
                p.playerSettings.hostilityResponse = HostilityResponseMode.Attack;
                if (p.equipment?.Primary != null) ownWeapons.Add(p.equipment.Primary);
                LendWeaponIfUnarmed(p);
            }
            if (offer.format == BoutFormat.Team && Arena.HostFriendly)
            {
                foreach (Pawn mate in Allies.Draw(Arena, offer.playerSlots - fighters.Count))
                {
                    teammates.Add(mate);
                    GenSpawn.Spawn(mate, starts[i++ % starts.Count], map);
                }
            }
            ArenaAudience.SeatGuests(this, map, spectators);
            StartRound();
        }

        private void LendWeaponIfUnarmed(Pawn p)
        {
            if (p.equipment == null || p.equipment.Primary != null) return;
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("MeleeWeapon_Gladius");
            if (def == null) return;
            var weapon = (ThingWithComps)ThingMaker.MakeThing(def, ThingDefOf.Steel);
            p.equipment.AddEquipment(weapon);
            loaned.Add(weapon);
        }

        private void StartRound()
        {
            opponents = PickOpponents();
            List<IntVec3> starts = CellsOf(ArenaLayoutDef.SideB).InRandomOrder().ToList();
            for (int i = 0; i < opponents.Count; i++)
            {
                Pawn p = opponents[i];
                GenSpawn.Spawn(p, starts[i % starts.Count], map);
                if (p.RaceProps.Animal)
                    p.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, forced: true);
            }
            MakeLords();
            stage = BoutStage.Fighting;
            roundStartTick = Find.TickManager.TicksGame;
            Messages.Message("BS_RoundStarts".Translate(round, offer.rounds, host.Label), new LookTargets(fighters), MessageTypeDefOf.NeutralEvent, historical: false);
        }

        private List<Pawn> PickOpponents()
        {
            int tier = offer.TierForRound(round);
            if (offer.format == BoutFormat.Beasts) return MakeBeasts(tier);
            List<Pawn> pool = Arena.Roster().Where(p => !p.Spawned && !captives.Contains(p)).OrderBy(p => Rankings.Get.Record(p).rating).ToList();
            if (pool.Count == 0) return new List<Pawn>();
            int count = Mathf.Min(offer.opponents, pool.Count);
            // Tier picks a third of the ladder; the champion handicap fight takes the very top.
            int third = Mathf.Max(1, pool.Count / 3);
            int start = Mathf.Clamp(tier * third, 0, pool.Count - count);
            List<Pawn> window = pool.Skip(start).Take(Mathf.Max(count, tier == BoutOffer.MaxTier ? pool.Count - start : third)).ToList();
            List<Pawn> picked = offer.format == BoutFormat.Handicap
                ? window.OrderByDescending(p => Rankings.Get.Record(p).rating).Take(count).ToList()
                : window.InRandomOrder().Take(count).ToList();
            foreach (Pawn p in picked) Gladiators.HealFully(p);
            return picked;
        }

        private List<Pawn> MakeBeasts(int tier)
        {
            float points = 90f * (tier + 1) * Mathf.Max(1, fighters.Count);
            List<PawnKindDef> kinds = DefDatabase<PawnKindDef>.AllDefsListForReading
                .Where(k => k.RaceProps.Animal && k.RaceProps.predator && k.combatPower <= points && k.combatPower >= 40f && !k.RaceProps.Dryad)
                .ToList();
            if (kinds.Count == 0) kinds = new List<PawnKindDef> { PawnKindDefOf.Thrumbo };
            PawnKindDef kind = kinds.RandomElementByWeight(k => k.combatPower);
            int count = Mathf.Clamp(Mathf.FloorToInt(points / kind.combatPower), 1, 4);
            var beasts = new List<Pawn>();
            for (int i = 0; i < count; i++) beasts.Add(PawnGenerator.GeneratePawn(kind));
            return beasts;
        }

        private void MakeLords()
        {
            RemoveLords();
            IntVec3 center = Center;
            var groups = new List<(Faction faction, List<Pawn> pawns)>
            {
                (Faction.OfPlayer, fighters.Where(Standing).ToList()),
                (host.Faction, teammates.Where(Standing).ToList()),
                (GameComponent_BloodAndSand.Gladiators, opponents.Where(p => Standing(p) && p.Faction == GameComponent_BloodAndSand.Gladiators).ToList()),
            };
            foreach (var (faction, pawns) in groups)
                if (pawns.Count > 0) LordMaker.MakeNewLord(faction, new LordJob_ArenaFight(center), map, pawns);
        }

        private void RemoveLords()
        {
            foreach (Lord lord in map.lordManager.lords.Where(l => l.LordJob is LordJob_ArenaFight).ToList())
                map.lordManager.RemoveLord(lord);
        }

        public override void MapComponentTick()
        {
            if (stage != BoutStage.Fighting || Find.TickManager.TicksGame % CheckInterval != 0) return;
            KeepUndraftedFightersInLord();
            bool aStanding = SideA.Any(Standing);
            bool bStanding = opponents.Any(Standing);
            if (!bStanding) EndRound(playerWon: true);
            else if (!aStanding) EndRound(playerWon: false);
            else if (Find.TickManager.TicksGame - roundStartTick > RoundTimeoutTicks)
            {
                Messages.Message("BS_RoundTimeout".Translate(), MessageTypeDefOf.NeutralEvent, historical: false);
                EndRound(playerWon: false, timedOut: true);
            }
        }

        /// <summary>A drafted pawn leaves its lord; when undrafted again it should go back to fighting on its own.</summary>
        private void KeepUndraftedFightersInLord()
        {
            Lord lord = map.lordManager.lords.FirstOrDefault(l => l.faction == Faction.OfPlayer && l.LordJob is LordJob_ArenaFight);
            foreach (Pawn p in fighters)
            {
                if (!Standing(p) || p.Drafted || p.GetLord() != null) continue;
                if (lord == null) lord = LordMaker.MakeNewLord(Faction.OfPlayer, new LordJob_ArenaFight(Center), map, new[] { p });
                else lord.AddPawn(p);
            }
        }

        public void EndRound(bool playerWon, bool timedOut = false)
        {
            RemoveLords();
            lastRoundWon = playerWon;
            if (playerWon) { roundsWon++; Allies.Bond(host, fighters, teammates); }
            Rankings.Get.RecordRound(Arena, SideA.Where(p => p.RaceProps.Humanlike), opponents.Where(p => p.RaceProps.Humanlike), playerWon);
            pendingFates.Clear();
            if (playerWon)
            {
                foreach (Pawn p in opponents.Where(p => p.Spawned && p.Downed && p.RaceProps.Humanlike))
                    pendingFates.Add(new PendingFate { pawn = p, hostWantsDeath = Rand.Chance(offer.deathChance) });
            }
            else if (!timedOut && !Arena.IsPlayerArena)
            {
                ApplyHostVerdictOnSideA();
            }
            else if (!timedOut)
            {
                foreach (Pawn p in SideA.Where(p => p.Spawned && p.Downed)) Gladiators.TendAll(p);
            }
            stage = BoutStage.AwaitingFate;
            if (pendingFates.Count == 0) AfterFates();
        }

        /// <summary>When your side loses, the AI winners do what the host wants with every downed pawn of yours.</summary>
        private void ApplyHostVerdictOnSideA()
        {
            Pawn executioner = opponents.FirstOrDefault(p => Standing(p) && p.RaceProps.Humanlike);
            foreach (Pawn p in SideA.Where(p => p.Spawned && p.Downed).ToList())
            {
                if (Rand.Chance(offer.deathChance))
                {
                    Execute(p, executioner);
                    Find.LetterStack.ReceiveLetter("BS_ExecutedLabel".Translate(p.LabelShort), "BS_ExecutedText".Translate(p.LabelShort, host.Label), LetterDefOf.NegativeEvent, new LookTargets(p.Corpse));
                }
                else
                {
                    Gladiators.TendAll(p);
                    Messages.Message("BS_Spared".Translate(p.LabelShort, host.Label), p, MessageTypeDefOf.NeutralEvent);
                }
            }
        }

        public void ResolveFate(Pawn loser, LoserFate fate)
        {
            PendingFate pending = pendingFates.FirstOrDefault(f => f.pawn == loser);
            if (pending == null || stage != BoutStage.AwaitingFate) return;
            pendingFates.Remove(pending);
            bool matches = (fate == LoserFate.Execute) == pending.hostWantsDeath;
            switch (fate)
            {
                case LoserFate.Execute:
                    Execute(loser, SideA.FirstOrDefault(Standing));
                    break;
                case LoserFate.Enslave:
                    captives.Add(loser);
                    Arena.roster.Remove(loser);
                    loser.guest.SetGuestStatus(Faction.OfPlayer, ModsConfig.IdeologyActive ? GuestStatus.Slave : GuestStatus.Prisoner);
                    break;
            }
            if (Arena.IsPlayerArena)
            {
                Gladiators.TendAll(loser);
            }
            else if (matches)
            {
                Gladiators.TendAll(loser);
                foreach (Pawn p in SideA) Gladiators.TendAll(p);
                Messages.Message("BS_HostPleased".Translate(host.Label), MessageTypeDefOf.PositiveEvent, historical: false);
            }
            else
            {
                host.Faction.TryAffectGoodwillWith(Faction.OfPlayer, DefyGoodwill, reason: BS_DefOf.BS_DefiedHost);
                Messages.Message("BS_HostDefied".Translate(host.Label), MessageTypeDefOf.NegativeEvent, historical: false);
            }
            if (pendingFates.Count == 0) AfterFates();
        }

        private static void Execute(Pawn victim, Pawn executioner)
        {
            if (victim.Dead) return;
            if (executioner != null) ExecutionUtility.DoExecutionByCut(executioner, victim);
            else victim.Kill(null);
        }

        private void AfterFates()
        {
            ClearOpponents();
            bool anyFighterAlive = fighters.Any(p => !p.Dead);
            if (lastRoundWon && round < offer.rounds && anyFighterAlive)
            {
                foreach (Pawn p in SideA) Gladiators.HealFully(p);
                round++;
                StartRound();
                return;
            }
            Finish(won: lastRoundWon && roundsWon == offer.rounds);
        }

        /// <summary>Beaten or standing opponents leave the sand: gladiators back to the roster, beasts away.</summary>
        private void ClearOpponents()
        {
            foreach (Pawn p in opponents)
            {
                if (p.Dead || captives.Contains(p) || !p.Spawned) continue;
                p.DeSpawn();
                if (p.RaceProps.Animal) { p.Destroy(); continue; }
                Gladiators.HealFully(p);
                Find.WorldPawns.PassToWorld(p, PawnDiscardDecideMode.KeepForever);
            }
            opponents.Clear();
        }

        private void Finish(bool won)
        {
            stage = BoutStage.Done;
            foreach (Pawn guest in spectators.Where(p => p.Spawned))
            {
                guest.DeSpawn();
                Find.WorldPawns.PassToWorld(guest);
            }
            spectators.Clear();
            foreach (Pawn mate in teammates.Where(p => p.Spawned))
            {
                mate.DeSpawn();
                Gladiators.HealFully(mate);
                Find.WorldPawns.PassToWorld(mate, PawnDiscardDecideMode.KeepForever);
            }
            var payout = new List<Thing>();
            RestoreFighters(payout);
            if (offer.forced)
            {
                foreach (Thing t in payout) if (!t.Destroyed) t.Destroy();
                Captivity.Get.AfterForcedBout(host, fighters, lastRoundWon);
                GameComponent_BloodAndSand.Get.QueueDestroy(map);
                return;
            }
            var silver = ThingMaker.MakeThing(ThingDefOf.Silver);
            silver.stackCount = roundsWon * offer.silverPerRound;
            if (silver.stackCount > 0) payout.Add(silver);
            if (won)
            {
                payout.AddRange(offer.rewards);
                offer.rewards = new List<Thing>();
                if (!host.Faction.IsPlayer) host.Faction.TryAffectGoodwillWith(Faction.OfPlayer, offer.goodwill, reason: BS_DefOf.BS_ArenaVictory);
            }
            offer.DestroyRewards();
            var joiners = new List<Pawn>();
            string gifts = won && offer.grand ? Ceremony.Hold(host, fighters, joiners, payout) : null;
            List<string> bonds = won ? Allies.AfterSeries(Arena, fighters, teammates, joiners) : new List<string>();
            Caravan home = ReturnHome(payout, joiners);
            // After the return, so caravan mates count as witnesses for Ideology precepts.
            foreach (Pawn p in fighters.Where(p => !p.Dead))
                Find.HistoryEventsManager.RecordEvent(new HistoryEvent(BS_DefOf.BS_FoughtInArena, p.Named(HistoryEventArgsNames.Doer)));
            string summary = (won ? "BS_SeriesWon" : "BS_SeriesLost").Translate(host.Label, roundsWon, offer.rounds);
            if (!gifts.NullOrEmpty()) summary += "\n\n" + "BS_Ceremony".Translate(host.Label) + "\n" + gifts;
            if (bonds.Count > 0) summary += "\n\n" + "BS_AllyBonds".Translate() + "\n" + bonds.ToLineList("- ");
            List<Thing> earned = payout.Where(t => !(t is Corpse)).ToList();
            if (earned.Count > 0) summary += "\n\n" + "BS_Payout".Translate() + "\n" + earned.Select(t => t.LabelCap.ToString()).ToLineList("- ");
            Find.LetterStack.ReceiveLetter(won ? "BS_SeriesWonLabel".Translate() : "BS_SeriesLostLabel".Translate(), summary,
                won ? LetterDefOf.PositiveEvent : LetterDefOf.NeutralEvent, home != null ? new LookTargets(home) : new LookTargets(Arena.Gate));
            GameComponent_BloodAndSand.Get.QueueDestroy(map);
        }

        /// <summary>Gives fighters their own settings and weapons back and takes back what the host lent.</summary>
        private void RestoreFighters(List<Thing> payout)
        {
            for (int i = 0; i < fighters.Count && i < savedResponses.Count; i++)
                if (fighters[i].playerSettings != null) fighters[i].playerSettings.hostilityResponse = savedResponses[i];
            foreach (Thing weapon in loaned)
                if (!weapon.Destroyed) weapon.Destroy();
            loaned.Clear();
            foreach (Thing weapon in ownWeapons.Where(w => w.Spawned && w.Map == map))
            {
                Pawn owner = fighters.FirstOrDefault(p => !p.Dead && p.equipment?.Primary == null) ?? fighters.FirstOrDefault(p => !p.Dead);
                weapon.DeSpawn();
                if (owner == null) payout.Add(weapon);
                else if (owner.equipment.Primary == null) owner.equipment.AddEquipment((ThingWithComps)weapon);
                else owner.inventory.innerContainer.TryAdd(weapon);
            }
            ownWeapons.Clear();
        }

        /// <summary>Living fighters, captives and the fallen go back to the caravan, or form a new one at the settlement.</summary>
        private Caravan ReturnHome(List<Thing> payout, List<Pawn> joiners)
        {
            if (Arena.IsPlayerArena && host.Map != null) { WalkHome(payout, joiners); return null; }
            var pawns = new List<Pawn>(joiners);
            var things = new List<Thing>(payout);
            foreach (Pawn p in fighters.Concat(captives))
            {
                if (p.Dead)
                {
                    Corpse corpse = p.Corpse;
                    if (corpse != null && corpse.Spawned) { corpse.DeSpawn(); things.Add(corpse); }
                    continue;
                }
                if (p.Spawned) p.DeSpawn();
                pawns.Add(p);
            }
            pawns.AddRange(held);
            held.Clear();
            if (!pawns.Any(p => CaravanUtility.IsOwner(p, Faction.OfPlayer)))
            {
                if (caravan != null && !caravan.Destroyed) pawns.AddRange(caravan.PawnsListForReading.Where(p => !pawns.Contains(p)));
                if (!pawns.Any(p => CaravanUtility.IsOwner(p, Faction.OfPlayer)))
                {
                    // Nobody of yours walked out: captives go free, the rest is lost.
                    foreach (Pawn p in pawns.Where(p => !p.Dead && p.Faction != Faction.OfPlayer)) Find.WorldPawns.PassToWorld(p);
                    foreach (Thing t in things) t.Destroy();
                    return null;
                }
            }
            Caravan target = caravan;
            if (target == null || target.Destroyed || target.Tile != host.Tile)
                target = CaravanMaker.MakeCaravan(pawns, Faction.OfPlayer, host.Tile, addToWorldPawnsIfNotAlready: true);
            else
                foreach (Pawn p in pawns)
                {
                    if (target.ContainsPawn(p)) continue;
                    target.AddPawn(p, addCarriedPawnToWorldPawnsIfAny: true);
                    if (!Find.WorldPawns.Contains(p)) Find.WorldPawns.PassToWorld(p);
                }
            foreach (Thing t in things) CaravanInventoryUtility.GiveThing(target, t);
            caravan = target;
            return target;
        }

        /// <summary>Your own arena: everyone and everything comes back out at the arena gate on the home map.</summary>
        private void WalkHome(List<Thing> payout, List<Pawn> joiners)
        {
            Map home = host.Map;
            IntVec3 gate = Arena.Gate?.InteractionCell ?? home.Center;
            foreach (Pawn p in fighters.Concat(captives).Concat(joiners).Concat(held))
            {
                if (p.Dead)
                {
                    Corpse corpse = p.Corpse;
                    if (corpse != null && corpse.Spawned) { corpse.DeSpawn(); GenPlace.TryPlaceThing(corpse, gate, home, ThingPlaceMode.Near); }
                    continue;
                }
                if (p.Spawned) p.DeSpawn();
                if (Find.WorldPawns.Contains(p)) Find.WorldPawns.RemovePawn(p);
                GenSpawn.Spawn(p, CellFinder.RandomClosewalkCellNear(gate, home, 4), home);
            }
            held.Clear();
            foreach (Thing t in payout) GenPlace.TryPlaceThing(t, gate, home, ThingPlaceMode.Near);
        }

        public override void MapComponentUpdate()
        {
            if (stage == BoutStage.AwaitingFate && pendingFates.Count > 0 && !SelfTest.Enabled && !Find.WindowStack.IsOpen<Dialog_LoserFate>())
                Find.WindowStack.Add(new Dialog_LoserFate(this));
        }

        public override void ExposeData()
        {
            Scribe_Defs.Look(ref layout, "layout");
            Scribe_Values.Look(ref origin, "origin");
            Scribe_References.Look(ref host, "host");
            Scribe_References.Look(ref caravan, "caravan");
            Scribe_Deep.Look(ref offer, "offer");
            Scribe_Values.Look(ref stage, "stage");
            Scribe_Values.Look(ref round, "round", 1);
            Scribe_Values.Look(ref roundsWon, "roundsWon");
            Scribe_Values.Look(ref roundStartTick, "roundStartTick");
            Scribe_Values.Look(ref lastRoundWon, "lastRoundWon");
            Scribe_Collections.Look(ref fighters, "fighters", LookMode.Reference);
            Scribe_Collections.Look(ref spectators, "spectators", LookMode.Reference);
            Scribe_Collections.Look(ref teammates, "teammates", LookMode.Reference);
            Scribe_Collections.Look(ref opponents, "opponents", LookMode.Reference);
            Scribe_Collections.Look(ref captives, "captives", LookMode.Reference);
            Scribe_Collections.Look(ref held, "held", LookMode.Reference);
            Scribe_Collections.Look(ref pendingFates, "pendingFates", LookMode.Deep);
            Scribe_Collections.Look(ref savedResponses, "savedResponses", LookMode.Value);
            Scribe_Collections.Look(ref loaned, "loaned", LookMode.Reference);
            Scribe_Collections.Look(ref ownWeapons, "ownWeapons", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                spectators ??= new List<Pawn>();
                spectators.RemoveAll(p => p == null);
                // Older saves used smaller margins around the same centered fighting floor.
                if (layout != null) origin = map.Center - new IntVec3(layout.Width / 2, 0, layout.Height / 2);
                fighters ??= new List<Pawn>(); teammates ??= new List<Pawn>(); opponents ??= new List<Pawn>();
                captives ??= new List<Pawn>(); held ??= new List<Pawn>(); pendingFates ??= new List<PendingFate>();
                savedResponses ??= new List<HostilityResponseMode>();
                loaned ??= new List<Thing>();
                loaned.RemoveAll(t => t == null);
                ownWeapons ??= new List<Thing>();
                ownWeapons.RemoveAll(t => t == null);
            }
        }
    }

    public class LordJob_ArenaFight : LordJob
    {
        private IntVec3 center;

        public LordJob_ArenaFight() { }

        public LordJob_ArenaFight(IntVec3 center) => this.center = center;

        public override bool AddFleeToil => false;

        public override StateGraph CreateGraph()
        {
            var graph = new StateGraph();
            graph.AddToil(new LordToil_ArenaFight(center));
            return graph;
        }

        public override void ExposeData() => Scribe_Values.Look(ref center, "center");
    }

    public class LordToil_ArenaFight : LordToil
    {
        private readonly IntVec3 center;

        public LordToil_ArenaFight(IntVec3 center) => this.center = center;

        public override void UpdateAllDuties()
        {
            foreach (Pawn p in lord.ownedPawns) p.mindState.duty = new PawnDuty(BS_DefOf.BS_ArenaFight, center);
        }
    }
}
