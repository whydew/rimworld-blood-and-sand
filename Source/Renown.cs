using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace BloodAndSand
{
    [DefOf]
    public static class BS_RenownDefOf
    {
        public static ThoughtDef BS_FacingRenownedGladiator;
        public static ThoughtDef BS_FightingBesideLegend;

        static BS_RenownDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(BS_RenownDefOf));
    }

    /// <summary>
    /// Computes pawn arena renown (0 = none, 1 = known, 2 = feared) purely from Rankings,
    /// with short tick-based caches so situational ThoughtWorkers and inspect strings stay cheap.
    /// </summary>
    public static class Renown
    {
        public const int KnownMinWins = 5;
        public const float KnownMinRating = 1100f;
        public const int FearedMinWins = 15;
        public const float FearedMinRating = 1300f;
        public const int TopLadderRank = 3;
        public const int TopLadderMinWins = 8;

        public const float FacingRangeCells = 30f;
        public const int CacheExpiryTicks = 120;
        public const int MapCacheExpiryTicks = 60;

        private static Rankings cachedRankings;
        private static int topLadderTick = -1;
        private static readonly HashSet<Pawn> topLadderPawns = new HashSet<Pawn>();
        private static readonly Dictionary<Pawn, (int level, int tick)> levelCache = new Dictionary<Pawn, (int level, int tick)>();
        private static readonly Dictionary<Map, (List<Pawn> pawns, int tick)> mapRenownedCache = new Dictionary<Map, (List<Pawn> pawns, int tick)>();

        public static void InvalidateCache()
        {
            topLadderTick = -1;
            topLadderPawns.Clear();
            levelCache.Clear();
            mapRenownedCache.Clear();
        }

        public static string LabelOf(int level) => level switch
        {
            1 => "BS_RenownLevel1".Translate(),
            2 => "BS_RenownLevel2".Translate(),
            _ => string.Empty,
        };

        public static int LevelOf(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || pawn.Discarded || pawn.RaceProps?.Humanlike != true) return 0;
            if (Current.ProgramState != ProgramState.Playing || Find.World == null || Find.TickManager == null) return 0;
            Rankings rankings = Rankings.Get;
            if (rankings == null) return 0;
            int ticks = Find.TickManager.TicksGame;
            EnsureSameGame(rankings, ticks);

            if (levelCache.TryGetValue(pawn, out var entry) && ticks - entry.tick < CacheExpiryTicks)
                return entry.level;

            int level = ComputeLevel(pawn, rankings, ticks);
            if (levelCache.Count > 512) levelCache.Clear();
            levelCache[pawn] = (level, ticks);
            return level;
        }

        /// <summary>Cached list of standing humanlike renowned pawns on <paramref name="map"/>.</summary>
        public static List<Pawn> ActiveRenownedOn(Map map)
        {
            if (map == null || Current.ProgramState != ProgramState.Playing || Find.World == null || Find.TickManager == null)
                return new List<Pawn>();
            Rankings rankings = Rankings.Get;
            if (rankings == null) return new List<Pawn>();
            int ticks = Find.TickManager.TicksGame;
            EnsureSameGame(rankings, ticks);

            if (mapRenownedCache.TryGetValue(map, out var entry) && ticks - entry.tick < MapCacheExpiryTicks)
                return entry.pawns;

            var list = new List<Pawn>();
            IReadOnlyList<Pawn> all = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < all.Count; i++)
            {
                Pawn p = all[i];
                if (p.RaceProps.Humanlike && !p.Dead && !p.Downed && LevelOf(p) > 0)
                    list.Add(p);
            }
            if (mapRenownedCache.Count > 16) mapRenownedCache.Clear();
            mapRenownedCache[map] = (list, ticks);
            return list;
        }

        public static bool AreAlliedFighters(Pawn a, Pawn b)
        {
            if (a.Faction == null || b.Faction == null || a.IsPrisoner || b.IsPrisoner) return false;
            if (a.HostileTo(b)) return false;
            return a.Faction == b.Faction || a.Faction.RelationKindWith(b.Faction) == FactionRelationKind.Ally;
        }

        /// <summary>Used by debug actions and tests to qualify a pawn for level 2 renown.</summary>
        public static void GrantFeared(Pawn pawn)
        {
            if (pawn == null || Rankings.Get == null) return;
            ArenaRecord rec = Rankings.Get.Record(pawn);
            if (rec.wins < FearedMinWins) rec.wins = FearedMinWins;
            if (rec.rating < FearedMinRating) rec.rating = FearedMinRating;
            InvalidateCache();
        }

        private static void EnsureSameGame(Rankings rankings, int ticks)
        {
            if (cachedRankings != rankings || (topLadderTick >= 0 && ticks < topLadderTick))
            {
                InvalidateCache();
                cachedRankings = rankings;
            }
        }

        private static int ComputeLevel(Pawn pawn, Rankings rankings, int ticks)
        {
            ArenaRecord rec = rankings.Lookup(pawn);
            if (rec == null) return 0;
            if (rec.wins >= FearedMinWins && rec.rating >= FearedMinRating) return 2;
            if (rec.wins >= TopLadderMinWins && IsInGlobalTop(pawn, rankings, ticks)) return 2;
            if (rec.wins >= KnownMinWins && rec.rating >= KnownMinRating) return 1;
            return 0;
        }

        private static bool IsInGlobalTop(Pawn pawn, Rankings rankings, int ticks)
        {
            if (topLadderTick < 0 || ticks - topLadderTick >= CacheExpiryTicks)
            {
                topLadderPawns.Clear();
                foreach (ArenaRecord r in rankings.Ladder(RankScope.Global, null).Take(TopLadderRank))
                    if (r.pawn != null) topLadderPawns.Add(r.pawn);
                topLadderTick = ticks;
            }
            return topLadderPawns.Contains(pawn);
        }
    }

    /// <summary>
    /// Debuff when facing a hostile renowned gladiator during active combat on the map.
    /// Uses <see cref="Map.dangerWatcher"/> (cached active threats to colony) to detect combat cheaply.
    /// </summary>
    public class ThoughtWorker_FacingRenowned : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (!p.Spawned || p.Dead || !p.RaceProps.Humanlike) return ThoughtState.Inactive;
            Map map = p.Map;
            StoryDanger danger = map.dangerWatcher.DangerRating;
            if (danger == StoryDanger.None) return ThoughtState.Inactive;

            List<Pawn> renowned = Renown.ActiveRenownedOn(map);
            if (renowned.Count == 0) return ThoughtState.Inactive;

            int maxLevel = 0;
            for (int i = 0; i < renowned.Count; i++)
            {
                Pawn other = renowned[i];
                if (other == p || !other.Spawned || other.Map != map || other.Dead || other.Downed) continue;
                if (!other.HostileTo(p)) continue;
                if (danger != StoryDanger.High && !p.Position.InHorDistOf(other.Position, Renown.FacingRangeCells)) continue;
                int lvl = Renown.LevelOf(other);
                if (lvl > maxLevel) maxLevel = lvl;
            }
            return maxLevel > 0 ? ThoughtState.ActiveAtStage(maxLevel - 1) : ThoughtState.Inactive;
        }
    }

    /// <summary>Buff when fighting alongside a same-faction or allied renowned gladiator during combat.</summary>
    public class ThoughtWorker_BesideLegend : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (!p.Spawned || p.Dead || !p.RaceProps.Humanlike || p.IsPrisoner) return ThoughtState.Inactive;
            Map map = p.Map;
            if (map.dangerWatcher.DangerRating == StoryDanger.None) return ThoughtState.Inactive;

            List<Pawn> renowned = Renown.ActiveRenownedOn(map);
            if (renowned.Count == 0) return ThoughtState.Inactive;

            int maxLevel = 0;
            for (int i = 0; i < renowned.Count; i++)
            {
                Pawn other = renowned[i];
                if (other == p || !other.Spawned || other.Map != map || other.Dead || other.Downed) continue;
                if (!Renown.AreAlliedFighters(p, other)) continue;
                int lvl = Renown.LevelOf(other);
                if (lvl > maxLevel) maxLevel = lvl;
            }
            return maxLevel > 0 ? ThoughtState.ActiveAtStage(maxLevel - 1) : ThoughtState.Inactive;
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetInspectString))]
    public static class Pawn_GetInspectString_Renown
    {
        public static void Postfix(Pawn __instance, ref string __result)
        {
            int level = Renown.LevelOf(__instance);
            if (level <= 0) return;
            string line = "BS_InspectRenown".Translate(Renown.LabelOf(level));
            __result = __result.NullOrEmpty() ? line : __result + "\n" + line;
        }
    }
}
