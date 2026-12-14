using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace BloodAndSand
{
    /// <summary>One of your pawns held as a gladiator at a captor's arena.</summary>
    public class Captive : IExposable
    {
        public Pawn pawn;
        public Settlement captor;
        public int wins;
        public int winsNeeded;

        public bool Alive => pawn != null && !pawn.Dead && !pawn.Discarded;

        public void ExposeData()
        {
            Scribe_References.Look(ref pawn, "pawn");
            Scribe_References.Look(ref captor, "captor");
            Scribe_Values.Look(ref wins, "wins");
            Scribe_Values.Look(ref winsNeeded, "winsNeeded");
        }
    }

    /// <summary>
    /// Forced fights: your pawns held at captors' arenas, the bouts they're made to fight,
    /// their release, and the looting of a fallen colony while its people are away.
    /// Captives stay your colonists; between bouts they wait off-map as world pawns.
    /// </summary>
    public class Captivity : WorldComponent
    {
        public static float RaidKidnapToArenaChance = 0.6f;
        public static float DemandMoreFightsChance = 0.3f;
        public static readonly IntRange WinsNeededRange = new IntRange(2, 4);
        public static readonly IntRange TicksBetweenBouts = new IntRange(GenDate.TicksPerDay / 2, GenDate.TicksPerDay * 2);
        public static readonly IntRange TicksBetweenLooters = new IntRange(GenDate.TicksPerDay * 3, GenDate.TicksPerDay * 6);
        private const int CheckInterval = 250;
        public const int MaxCaptiveTeam = 5;

        public List<Captive> captives = new List<Captive>();
        public Dictionary<int, int> nextBoutTick = new Dictionary<int, int>();
        /// <summary>The home a total defeat left empty; looters visit it until someone comes back.</summary>
        public Map fallenHome;
        public int nextLootTick = -1;

        public Captivity(World world) : base(world) { }

        public static Captivity Get => Find.World.GetComponent<Captivity>();

        public bool AnyAlive => captives.Any(c => c.Alive);

        public Captive Of(Pawn p) => captives.FirstOrDefault(c => c.pawn == p);

        public IEnumerable<Captive> At(Settlement s) => captives.Where(c => c.Alive && c.captor == s);

        /// <summary>The arena a faction takes its captives to: the one nearest to where they were taken.</summary>
        public static Settlement ArenaOf(Faction f, PlanetTile near) =>
            WorldObjectComp_Arena.All.Where(a => a.Host == f)
                .OrderBy(a => near.Valid ? Find.WorldGrid.ApproxDistanceInTiles(near, a.parent.Tile) : 0f)
                .Select(a => a.Settlement).FirstOrDefault();

        /// <summary>Takes a pawn (already off any map) into captivity at <paramref name="captor"/>.</summary>
        public void Take(Pawn pawn, Settlement captor, bool sendLetter = true)
        {
            // Registered first, so the pawn is already held (not "free") when it passes to the world.
            if (Of(pawn) == null) captives.Add(new Captive { pawn = pawn, captor = captor, winsNeeded = WinsNeededRange.RandomInRange });
            if (pawn.Spawned) pawn.DeSpawn();
            if (!Find.WorldPawns.Contains(pawn)) Find.WorldPawns.PassToWorld(pawn, PawnDiscardDecideMode.KeepForever);
            Gladiators.HealFully(pawn);
            Gladiators.TendAll(pawn);
            int id = captor.ID;
            if (!nextBoutTick.ContainsKey(id)) nextBoutTick[id] = Find.TickManager.TicksGame + TicksBetweenBouts.RandomInRange;
            if (sendLetter)
                Find.LetterStack.ReceiveLetter("BS_CapturedLabel".Translate(pawn.LabelShort), "BS_CapturedText".Translate(pawn.LabelShort, captor.Label, captor.Faction.Name),
                    LetterDefOf.NegativeEvent, captor);
            Find.GameEnder.CheckOrUpdateGameOver();
        }

        public override void WorldComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (now % CheckInterval != 0) return;
            captives.RemoveAll(c => !c.Alive || c.captor == null || c.captor.Destroyed);
            foreach (Settlement s in captives.Select(c => c.captor).Distinct().ToList())
            {
                if (!nextBoutTick.TryGetValue(s.ID, out int due)) nextBoutTick[s.ID] = due = now + TicksBetweenBouts.RandomInRange;
                if (now < due || MapComponent_ArenaBout.Running(WorldObjectComp_Arena.Of(s)) != null) continue;
                StartForcedBout(s);
                nextBoutTick[s.ID] = now + TicksBetweenBouts.RandomInRange;
            }
            TickLooters(now);
        }

        /// <summary>Every captive held at this arena fights together, against as many gladiators.</summary>
        public Map StartForcedBout(Settlement s)
        {
            WorldObjectComp_Arena arena = WorldObjectComp_Arena.Of(s);
            List<Pawn> team = At(s).Select(c => c.pawn).Take(MaxCaptiveTeam).ToList();
            if (arena == null || team.Count == 0) return null;
            BoutOffer offer = BoutOffer.Make(arena, team.Count == 1 ? BoutFormat.Duel : BoutFormat.Team, 1, 1);
            offer.forced = true;
            offer.playerSlots = team.Count;
            offer.opponents = team.Count;
            offer.silverPerRound = 0;
            offer.goodwill = 0;
            offer.DestroyRewards();
            arena.Roster();
            foreach (Pawn p in team) Gladiators.HealFully(p);
            Map map = ArenaMap.Generate(arena.Layout);
            MapComponent_ArenaBout.Of(map).Begin(s, null, offer, team);
            Find.LetterStack.ReceiveLetter("BS_ForcedBoutLabel".Translate(), "BS_ForcedBoutText".Translate(team.Select(p => p.LabelShort).ToCommaList(true), s.Label),
                LetterDefOf.ThreatSmall, new LookTargets(team));
            return map;
        }

        /// <summary>Called when a forced bout ends: survivors go back to their cells, winners may earn freedom.</summary>
        public void AfterForcedBout(Settlement s, List<Pawn> fighters, bool won)
        {
            var freed = new List<Pawn>();
            foreach (Pawn p in fighters)
            {
                Captive c = Of(p);
                if (c == null) continue;
                if (p.Dead) { captives.Remove(c); continue; }
                if (p.Spawned) p.DeSpawn();
                if (!Find.WorldPawns.Contains(p)) Find.WorldPawns.PassToWorld(p, PawnDiscardDecideMode.KeepForever);
                Gladiators.HealFully(p);
                Gladiators.TendAll(p);
                if (!won) continue;
                c.wins++;
                if (c.wins < c.winsNeeded) continue;
                if (Rand.Chance(DemandMoreFightsChance))
                {
                    c.winsNeeded += Rand.RangeInclusive(1, 2);
                    Messages.Message("BS_MoreFightsDemanded".Translate(p.LabelShort, s.Label), MessageTypeDefOf.NegativeEvent);
                    continue;
                }
                captives.Remove(c);
                freed.Add(p);
            }
            if (freed.Count == 0) return;
            Caravan caravan = CaravanMaker.MakeCaravan(freed, Faction.OfPlayer, s.Tile, addToWorldPawnsIfNotAlready: true);
            Find.LetterStack.ReceiveLetter("BS_FreedLabel".Translate(), "BS_FreedText".Translate(freed.Select(p => p.LabelShort).ToCommaList(true), s.Label),
                LetterDefOf.PositiveEvent, caravan);
            if (fallenHome != null && PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists.Any()) nextLootTick = -1;
        }

        // ---------- total defeat ----------

        /// <summary>
        /// If raiders have downed every colonist you have, they carry the whole colony off to their arena
        /// instead of the game ending. Returns the captor settlement, or null if this isn't a total defeat.
        /// </summary>
        public Settlement TryTotalDefeat(Map map)
        {
            List<Pawn> colonists = map.mapPawns.FreeColonistsSpawned.ToList();
            if (colonists.Count == 0 || colonists.Any(p => !p.Downed)) return null;
            bool othersFree = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists.Any(p => !colonists.Contains(p) && !p.Downed);
            if (othersFree) return null;
            Faction raiders = map.mapPawns.AllPawnsSpawned
                .Where(p => !p.Downed && !p.Dead && p.RaceProps.Humanlike && p.Faction != null && p.Faction.HostileTo(Faction.OfPlayer) && ArenaOf(p.Faction, map.Tile) != null)
                .GroupBy(p => p.Faction).OrderByDescending(g => g.Count()).FirstOrDefault()?.Key;
            if (raiders == null) return null;
            Settlement captor = ArenaOf(raiders, map.Tile);
            foreach (Pawn p in colonists) Take(p, captor, sendLetter: false);
            fallenHome = map;
            nextLootTick = Find.TickManager.TicksGame + TicksBetweenLooters.RandomInRange;
            Find.LetterStack.ReceiveLetter("BS_TotalDefeatLabel".Translate(), "BS_TotalDefeatText".Translate(raiders.Name, captor.Label, colonists.Select(p => p.LabelShort).ToCommaList(true)),
                LetterDefOf.ThreatBig, captor);
            return captor;
        }

        private void TickLooters(int now)
        {
            if (fallenHome == null || nextLootTick < 0 || now < nextLootTick) return;
            if (!Find.Maps.Contains(fallenHome) || fallenHome.mapPawns.FreeColonistsSpawned.Any())
            {
                fallenHome = null;
                nextLootTick = -1;
                return;
            }
            nextLootTick = now + TicksBetweenLooters.RandomInRange;
            List<Thing> loot = fallenHome.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver)
                .Where(t => t.Spawned && !t.Position.Fogged(fallenHome) && t.MarketValue * t.stackCount > 20f && !(t is Corpse))
                .OrderByDescending(t => t.MarketValue * t.stackCount).Take(Rand.RangeInclusive(3, 8)).ToList();
            if (loot.Count == 0) return;
            string list = loot.Select(t => t.LabelCap.ToString()).ToLineList("- ");
            foreach (Thing t in loot) t.Destroy();
            Find.LetterStack.ReceiveLetter("BS_LootersLabel".Translate(), "BS_LootersText".Translate(fallenHome.Parent.Label, list), LetterDefOf.NegativeEvent);
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref captives, "captives", LookMode.Deep);
            Scribe_Collections.Look(ref nextBoutTick, "nextBoutTick", LookMode.Value, LookMode.Value);
            Scribe_References.Look(ref fallenHome, "fallenHome");
            Scribe_Values.Look(ref nextLootTick, "nextLootTick", -1);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                captives ??= new List<Captive>();
                captives.RemoveAll(c => c.pawn == null);
                nextBoutTick ??= new Dictionary<int, int>();
            }
        }
    }

    /// <summary>Raiders who kidnap your people may take them to their arena instead.</summary>
    [HarmonyPatch(typeof(KidnappedPawnsTracker), nameof(KidnappedPawnsTracker.Kidnap))]
    public static class Patch_Kidnap_ToArena
    {
        public static void Postfix(Pawn pawn, Faction ___faction)
        {
            if (pawn == null || pawn.Dead || !pawn.RaceProps.Humanlike || ___faction == null) return;
            if (!___faction.kidnapped.KidnappedPawnsListForReading.Contains(pawn)) return;
            Settlement captor = Captivity.ArenaOf(___faction, pawn.Tile);
            if (captor == null || !Rand.Chance(Captivity.RaidKidnapToArenaChance)) return;
            ___faction.kidnapped.RemoveKidnappedPawn(pawn);
            Captivity.Get.Take(pawn, captor);
        }
    }

    /// <summary>
    /// A captive waits off-map as a world pawn. Vanilla treats a "free" player world pawn as lost: it hands it a
    /// random faction (Pawn.Notify_PassedToWorld) and may reuse it for other factions' pawns. Captives are held
    /// by their captor, so they count as kidnapped.
    /// </summary>
    [HarmonyPatch(typeof(WorldPawns), nameof(WorldPawns.GetSituation))]
    public static class Patch_WorldPawns_CaptivesAreHeld
    {
        public static void Postfix(Pawn p, ref WorldPawnSituation __result)
        {
            if (__result == WorldPawnSituation.Free && Find.World?.GetComponent<Captivity>()?.Of(p) != null) __result = WorldPawnSituation.Kidnapped;
        }
    }

    /// <summary>Living captives keep the colony going: they can still win their freedom.</summary>
    [HarmonyPatch(typeof(GameEnder), nameof(GameEnder.CheckOrUpdateGameOver))]
    public static class Patch_GameEnder_Captives
    {
        public static void Postfix(GameEnder __instance)
        {
            if (__instance.gameEnding && Find.World?.GetComponent<Captivity>()?.AnyAlive == true) __instance.gameEnding = false;
        }
    }

    /// <summary>Watches player homes for a total defeat.</summary>
    public class MapComponent_TotalDefeatWatch : MapComponent
    {
        public MapComponent_TotalDefeatWatch(Map map) : base(map) { }

        public override void MapComponentTick()
        {
            if (Find.TickManager.TicksGame % 250 != 0 || !map.IsPlayerHome) return;
            Captivity.Get.TryTotalDefeat(map);
        }
    }
}
