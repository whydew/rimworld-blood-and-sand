using System;
using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using Multiplayer.API;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace BloodAndSand
{
    [DefOf]
    public static class BS_EventsDefOf
    {
        [MayRequireRoyalty]
        public static LetterDef BS_EmpireDemandLetter;

        [MayRequireRoyalty]
        public static HistoryEventDef BS_RefusedEmpireDemand;

        static BS_EventsDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(BS_EventsDefOf));
    }

    public enum EmpireDemandState
    {
        Open,
        Refused,
        Done,
    }

    public class EmpireDemandRecord : IExposable
    {
        public int id;
        public Map map;
        public Faction empire;
        public Settlement captor;
        public int bribe;
        public int expireTick;
        public int seizeAtTick = -1;
        public EmpireDemandState state;

        public void ExposeData()
        {
            Scribe_Values.Look(ref id, "id");
            Scribe_References.Look(ref map, "map");
            Scribe_References.Look(ref empire, "empire");
            Scribe_References.Look(ref captor, "captor");
            Scribe_Values.Look(ref bribe, "bribe");
            Scribe_Values.Look(ref expireTick, "expireTick");
            Scribe_Values.Look(ref seizeAtTick, "seizeAtTick", -1);
            Scribe_Values.Look(ref state, "state");
        }
    }

    /// <summary>Tracks active Empire gladiator demands, unanswered expirations, and delayed forcible seizures.</summary>
    public class EmpireDemandManager : WorldComponent
    {
        public const int ExpireTicks = GenDate.TicksPerDay * 2;
        public const int RefuseDelayMinTicks = GenDate.TicksPerHour;
        public const int RefuseDelayMaxTicks = GenDate.TicksPerHour * 3;
        public const int RefuseGoodwillLoss = -5;

        public List<EmpireDemandRecord> records = new List<EmpireDemandRecord>();
        private int nextId = 1;

        public EmpireDemandManager(World world) : base(world) { }

        public static EmpireDemandManager Get => Find.World?.GetComponent<EmpireDemandManager>();

        public EmpireDemandRecord Create(Map map, Faction empire, Settlement captor, int bribe)
        {
            var rec = new EmpireDemandRecord
            {
                id = nextId++,
                map = map,
                empire = empire,
                captor = captor,
                bribe = bribe,
                expireTick = Find.TickManager.TicksGame + ExpireTicks,
                state = EmpireDemandState.Open,
            };
            records.Add(rec);
            return rec;
        }

        public EmpireDemandRecord FindRecord(int id) => records.FirstOrDefault(r => r.id == id);

        public EmpireDemandRecord FindOpen(int id) => records.FirstOrDefault(r => r.id == id && r.state == EmpireDemandState.Open);

        public bool IsOpen(int id) => FindOpen(id) != null;

        public void BeginRefusal(EmpireDemandRecord r, int now)
        {
            if (r == null || r.state != EmpireDemandState.Open) return;
            r.state = EmpireDemandState.Refused;
            r.seizeAtTick = now + Rand.RangeInclusive(RefuseDelayMinTicks, RefuseDelayMaxTicks);
        }

        public override void WorldComponentTick()
        {
            if (!ModsConfig.RoyaltyActive || records.Count == 0) return;
            int now = Find.TickManager.TicksGame;
            for (int i = records.Count - 1; i >= 0; i--)
            {
                EmpireDemandRecord r = records[i];
                if (r.state == EmpireDemandState.Open && now >= r.expireTick)
                    BeginRefusal(r, now);
                else if (r.state == EmpireDemandState.Refused && now >= r.seizeAtTick)
                    ExecuteSeizure(r);

                if (r.state == EmpireDemandState.Done)
                    records.RemoveAt(i);
            }
        }

        private void ExecuteSeizure(EmpireDemandRecord r)
        {
            r.state = EmpireDemandState.Done;
            Faction empire = r.empire ?? Faction.OfEmpire;
            if (empire == null) return;

            Map targetMap = r.map != null && Find.Maps.Contains(r.map) && r.map.IsPlayerHome
                ? r.map
                : Find.Maps.FirstOrDefault(m => m.IsPlayerHome);
            Settlement captor = r.captor != null && !r.captor.Destroyed
                ? r.captor
                : Captivity.ArenaOf(empire, targetMap?.Tile ?? PlanetTile.Invalid);
            if (captor == null) return;

            List<Pawn> candidates = IncidentWorker_Abduction.AdultColonistCandidates(targetMap).ToList();
            if (candidates.Count == 0)
                candidates = Find.Maps.Where(m => m.IsPlayerHome).SelectMany(IncidentWorker_Abduction.AdultColonistCandidates).ToList();
            if (candidates.Count == 0) return;

            Pawn victim = candidates.RandomElement();
            if (victim.Spawned) victim.DeSpawnOrDeselect();
            Captivity.Get.Take(victim, captor, sendLetter: false);
            Find.LetterStack.ReceiveLetter(
                "BS_EmpireSeizedLabel".Translate(victim.LabelShort),
                "BS_EmpireSeizedText".Translate(empire.Name, victim.LabelShort, captor.Label),
                LetterDefOf.ThreatSmall,
                captor,
                empire);
            empire.TryAffectGoodwillWith(
                Faction.OfPlayer,
                RefuseGoodwillLoss,
                canSendMessage: true,
                canSendHostilityLetter: true,
                reason: BS_EventsDefOf.BS_RefusedEmpireDemand,
                lookTarget: captor);
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref records, "records", LookMode.Deep);
            Scribe_Values.Look(ref nextId, "nextId", 1);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                records ??= new List<EmpireDemandRecord>();
                records.RemoveAll(r => r == null);
            }
        }
    }

    /// <summary>Choice letter for the Empire's demand: pay silver, hand over a prisoner, or refuse.</summary>
    public class ChoiceLetter_EmpireDemand : ChoiceLetter
    {
        public Map map;
        public Settlement captor;
        public int bribe;
        public int demandId;

        public override bool CanDismissWithRightClick => false;

        public override bool CanShowInLetterStack
        {
            get
            {
                if (!base.CanShowInLetterStack || !ModsConfig.RoyaltyActive) return false;
                if (map == null || !Find.Maps.Contains(map)) return false;
                return EmpireDemandManager.Get?.IsOpen(demandId) == true;
            }
        }

        public override IEnumerable<DiaOption> Choices
        {
            get
            {
                if (ArchivedOnly)
                {
                    yield return Option_Close;
                    yield break;
                }

                var bribeOption = new DiaOption("BS_EmpireBribeOption".Translate(bribe));
                bribeOption.action = () =>
                {
                    EmpireDemandActions.PayBribe(map, bribe, demandId);
                    Find.LetterStack.RemoveLetter(this);
                };
                bribeOption.resolveTree = true;
                if (!EmpireDemandActions.HasEnoughSilver(bribe, map))
                    bribeOption.Disable("BS_EmpireNeedSilver".Translate(bribe));
                yield return bribeOption;

                List<Pawn> prisoners = EmpireDemandActions.EligiblePrisoners(map);
                var prisonerOption = new DiaOption("BS_EmpirePrisonerOption".Translate());
                if (prisoners.Count == 0)
                {
                    prisonerOption.Disable("BS_EmpireNoPrisoners".Translate());
                }
                else if (prisoners.Count == 1)
                {
                    Pawn chosen = prisoners[0];
                    prisonerOption.action = () =>
                    {
                        EmpireDemandActions.HandOverPrisoner(chosen.Map ?? map, chosen, demandId);
                        Find.LetterStack.RemoveLetter(this);
                    };
                }
                else
                {
                    prisonerOption.action = () =>
                    {
                        List<FloatMenuOption> opts = prisoners.Select(p =>
                            new FloatMenuOption(p.LabelCap, () =>
                            {
                                EmpireDemandActions.HandOverPrisoner(p.Map ?? map, p, demandId);
                                Find.LetterStack.RemoveLetter(this);
                            })).ToList();
                        Find.WindowStack.Add(new FloatMenu(opts));
                    };
                }
                prisonerOption.resolveTree = true;
                yield return prisonerOption;

                var refuseOption = new DiaOption("BS_EmpireRefuseOption".Translate());
                refuseOption.action = () =>
                {
                    EmpireDemandActions.RefuseDemand(map, demandId);
                    Find.LetterStack.RemoveLetter(this);
                };
                refuseOption.resolveTree = true;
                yield return refuseOption;

                yield return Option_Postpone;
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref map, "map");
            Scribe_References.Look(ref captor, "captor");
            Scribe_Values.Look(ref bribe, "bribe");
            Scribe_Values.Look(ref demandId, "demandId");
        }
    }

    /// <summary>Multiplayer-synced state changes for Empire demand choices.</summary>
    public static class EmpireDemandActions
    {
        public static IEnumerable<Map> HomeMaps(Map preferred = null)
        {
            if (preferred != null && preferred.IsPlayerHome && Find.Maps.Contains(preferred))
                yield return preferred;
            foreach (Map m in Find.Maps)
                if (m.IsPlayerHome && m != preferred)
                    yield return m;
        }

        public static IEnumerable<Thing> SilverStacks(Map preferred = null) =>
            HomeMaps(preferred).SelectMany(m =>
                m.listerThings.ThingsOfDef(ThingDefOf.Silver)
                    .Where(t => t.Spawned && !t.Position.Fogged(m)));

        public static int HomeSilverCount(Map preferred = null) => SilverStacks(preferred).Sum(t => t.stackCount);

        public static bool HasEnoughSilver(int amount, Map preferred = null) => HomeSilverCount(preferred) >= amount;

        public static List<Pawn> EligiblePrisoners(Map preferred = null) =>
            HomeMaps(preferred)
                .SelectMany(m => m.mapPawns.PrisonersOfColonySpawned)
                .Where(p => p != null && !p.Dead && p.RaceProps.Humanlike)
                .ToList();

        [SyncMethod(cancelIfAnyArgNull = true)]
        public static void PayBribe(Map map, int silverCost, int demandId)
        {
            if (!ModsConfig.RoyaltyActive) return;
            EmpireDemandRecord rec = EmpireDemandManager.Get?.FindOpen(demandId);
            if (rec == null || silverCost < 0 || !HasEnoughSilver(silverCost, map)) return;

            // LaunchSilver-style stack removal across home maps so colonies without trade beacons can still pay.
            int remaining = silverCost;
            foreach (Thing stack in SilverStacks(map).ToList())
            {
                if (remaining <= 0) break;
                int take = Math.Min(remaining, stack.stackCount);
                stack.SplitOff(take).Destroy();
                remaining -= take;
            }
            rec.state = EmpireDemandState.Done;
            Messages.Message("BS_EmpireBribePaid".Translate(silverCost, rec.empire?.Name ?? "Empire"),
                rec.captor, MessageTypeDefOf.PositiveEvent);
        }

        [SyncMethod(cancelIfAnyArgNull = true)]
        public static void HandOverPrisoner(Map map, Pawn prisoner, int demandId)
        {
            if (!ModsConfig.RoyaltyActive) return;
            EmpireDemandRecord rec = EmpireDemandManager.Get?.FindOpen(demandId);
            if (rec == null || prisoner.Dead || !prisoner.IsPrisonerOfColony) return;

            Settlement captor = rec.captor ?? Captivity.ArenaOf(rec.empire ?? Faction.OfEmpire, map.Tile);
            WorldObjectComp_Arena arena = WorldObjectComp_Arena.Of(captor);
            if (captor == null || arena == null) return;

            if (prisoner.Spawned) prisoner.DeSpawnOrDeselect();
            Faction gladiators = GameComponent_BloodAndSand.Gladiators;
            if (gladiators == null) return;
            if (prisoner.Faction != gladiators)
                prisoner.SetFaction(gladiators);
            else
                prisoner.guest?.SetGuestStatus(null);
            Gladiators.HealFully(prisoner);
            Gladiators.TendAll(prisoner);
            if (!Find.WorldPawns.Contains(prisoner))
                Find.WorldPawns.PassToWorld(prisoner, PawnDiscardDecideMode.KeepForever);
            if (!arena.roster.Contains(prisoner))
                arena.roster.Add(prisoner);
            Rankings.Get.Record(prisoner).Note(arena);

            rec.state = EmpireDemandState.Done;
            Messages.Message("BS_EmpirePrisonerHandedOver".Translate(prisoner.LabelShort, captor.Label),
                captor, MessageTypeDefOf.NeutralEvent);
        }

        [SyncMethod(cancelIfAnyArgNull = true)]
        public static void RefuseDemand(Map map, int demandId)
        {
            if (!ModsConfig.RoyaltyActive) return;
            EmpireDemandManager manager = EmpireDemandManager.Get;
            EmpireDemandRecord rec = manager?.FindOpen(demandId);
            if (rec == null) return;
            manager.BeginRefusal(rec, Find.TickManager.TicksGame);
        }
    }

    /// <summary>Royalty-only incident: the Empire demands silver, a prisoner, or takes a colonist by force.</summary>
    public class IncidentWorker_EmpireDemand : IncidentWorker
    {
        public static int CalculateBribe(Map map)
        {
            float t = Mathf.InverseLerp(10000f, 150000f, map.wealthWatcher.WealthTotal);
            return Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(300f, 800f, t) / 10f) * 10, 300, 800);
        }

        protected override bool CanFireNowSub(IncidentParms parms)
        {
            if (!ModsConfig.RoyaltyActive) return false;
            if (parms.target is not Map map || !map.IsPlayerHome) return false;
            Faction empire = Faction.OfEmpire;
            if (empire == null || Captivity.ArenaOf(empire, map.Tile) == null) return false;
            return IncidentWorker_Abduction.AdultColonistCandidates(map).Any();
        }

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            if (!ModsConfig.RoyaltyActive) return false;
            if (parms.target is not Map map || !map.IsPlayerHome) return false;
            Faction empire = Faction.OfEmpire;
            if (empire == null) return false;
            Settlement captor = Captivity.ArenaOf(empire, map.Tile);
            if (captor == null) return false;

            int bribe = CalculateBribe(map);
            EmpireDemandRecord rec = EmpireDemandManager.Get.Create(map, empire, captor, bribe);

            var letter = (ChoiceLetter_EmpireDemand)LetterMaker.MakeLetter(
                "BS_EmpireDemandLabel".Translate(),
                "BS_EmpireDemandText".Translate(empire.Named("FACTION"), bribe.Named("BRIBE"), captor.Named("SETTLEMENT")),
                BS_EventsDefOf.BS_EmpireDemandLetter);
            letter.title = "BS_EmpireDemandTitle".Translate(map.Parent.Label);
            letter.radioMode = true;
            letter.relatedFaction = empire;
            letter.lookTargets = captor;
            letter.map = map;
            letter.captor = captor;
            letter.bribe = bribe;
            letter.demandId = rec.id;
            letter.StartTimeout(EmpireDemandManager.ExpireTicks);
            Find.LetterStack.ReceiveLetter(letter);
            return true;
        }
    }

    public static class EmpireDemandDebug
    {
        [DebugAction("Blood & Sand", "Fire Empire demand", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void FireEmpireDemand()
        {
            if (!ModsConfig.RoyaltyActive)
            {
                Messages.Message("Royalty DLC is not active.", MessageTypeDefOf.RejectInput, false);
                return;
            }
            Map map = Find.Maps.FirstOrDefault(m => m == Find.CurrentMap && m.IsPlayerHome) ?? Find.AnyPlayerHomeMap;
            IncidentDef def = DefDatabase<IncidentDef>.GetNamedSilentFail("BS_EmpireDemand");
            if (map == null || def == null || !def.Worker.TryExecute(new IncidentParms { target = map, forced = true }))
                Messages.Message("Cannot fire Empire demand here (need the Empire faction with an arena and a free adult colonist).", MessageTypeDefOf.RejectInput, false);
        }
    }
}
