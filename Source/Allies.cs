using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace BloodAndSand
{
    /// <summary>
    /// AI teammates: a friendly host keeps a small pool of its own fighters who team up with your pawns.
    /// Rounds won together build goodwill with the host and opinion between the pawns; a strong bond
    /// can turn an ally to your fighter's ideoligion or make them join you.
    /// </summary>
    public static class Allies
    {
        public const int PoolSize = 4;
        public const int GoodwillPerRound = 2;
        public static float ConvertOpinion = 30f, JoinOpinion = 50f;
        public static float ConvertChance = 0.35f, JoinChance = 0.5f;

        /// <summary>Allies for a team bout: known faces first, new recruits when the pool runs short.</summary>
        public static List<Pawn> Draw(WorldObjectComp_Arena arena, int count)
        {
            Faction host = arena.Host;
            arena.allies.RemoveAll(p => p == null || p.Dead || p.Discarded || p.Faction != host);
            var picked = arena.allies.Where(p => !p.Spawned).InRandomOrder().Take(count).ToList();
            while (picked.Count < count)
            {
                Pawn p = Gladiators.GenerateFighter(host);
                if (p == null) break;
                Find.WorldPawns.PassToWorld(p, PawnDiscardDecideMode.KeepForever);
                if (arena.allies.Count < PoolSize) arena.allies.Add(p);
                picked.Add(p);
            }
            return picked;
        }

        /// <summary>A round won side by side: opinion both ways, and the host's goodwill.</summary>
        public static void Bond(Settlement host, IEnumerable<Pawn> fighters, IEnumerable<Pawn> allies)
        {
            List<Pawn> mates = allies.Where(p => !p.Dead).ToList();
            if (mates.Count == 0) return;
            foreach (Pawn ally in mates)
                foreach (Pawn fighter in fighters.Where(p => !p.Dead))
                {
                    ally.needs?.mood?.thoughts?.memories?.TryGainMemory(BS_DefOf.BS_FoughtSideBySide, fighter);
                    fighter.needs?.mood?.thoughts?.memories?.TryGainMemory(BS_DefOf.BS_FoughtSideBySide, ally);
                }
            host.Faction.TryAffectGoodwillWith(Faction.OfPlayer, GoodwillPerRound, canSendMessage: false, reason: BS_DefOf.BS_ArenaVictory);
        }

        /// <summary>After a won series: bonded allies may convert or ask to join. Returns lines for the letter.</summary>
        public static List<string> AfterSeries(WorldObjectComp_Arena arena, IEnumerable<Pawn> fighters, IEnumerable<Pawn> allies, List<Pawn> joiners)
        {
            var lines = new List<string>();
            List<Pawn> living = fighters.Where(p => !p.Dead).ToList();
            if (living.Count == 0) return lines;
            foreach (Pawn ally in allies.Where(p => !p.Dead && p.relations != null))
            {
                Pawn friend = living.OrderByDescending(f => ally.relations.OpinionOf(f)).First();
                float opinion = ally.relations.OpinionOf(friend);
                if (ModsConfig.IdeologyActive && ally.ideo != null && friend.Ideo != null && ally.Ideo != friend.Ideo
                    && opinion >= ConvertOpinion && Rand.Chance(ConvertChance))
                {
                    ally.ideo.SetIdeo(friend.Ideo);
                    lines.Add("BS_AllyConverted".Translate(ally.LabelShort, friend.LabelShort, friend.Ideo.name));
                }
                if (opinion >= JoinOpinion && Rand.Chance(JoinChance))
                {
                    arena.allies.Remove(ally);
                    ally.SetFaction(Faction.OfPlayer);
                    joiners.Add(ally);
                    lines.Add("BS_AllyJoined".Translate(ally.LabelShort, friend.LabelShort));
                }
            }
            return lines;
        }
    }
}
