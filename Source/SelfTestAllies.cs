using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace BloodAndSand
{
    public static partial class SelfTestScripts
    {
        /// <summary>AI teammates: the host's ally pool returns, won rounds bond them with your fighter, a strong bond makes them join.</summary>
        private static IEnumerable<Func<bool>> AlliesScript()
        {
            WorldObjectComp_Arena arena = Arena(a => a.HostFriendly);
            if (arena == null) { SelfTest.Info("no friendly arena on this world; allies skipped"); yield break; }
            Faction host = arena.Host;
            Pawn fighter = FreeFighters(1)[0];
            Caravan caravan = ArenaDebug.SendToArena(new[] { fighter }, arena);
            float joinChance = Allies.JoinChance, convertChance = Allies.ConvertChance, joinOpinion = Allies.JoinOpinion, convertOpinion = Allies.ConvertOpinion;
            Allies.JoinChance = 0f;
            Allies.ConvertChance = 0f;
            int goodwillBefore = host.GoodwillWith(Faction.OfPlayer);

            // Series 1: two rounds won side by side.
            BoutOffer offer = BoutOffer.Make(arena, BoutFormat.Team, 0, 2);
            offer.deathChance = 0f;
            Map map = ArenaActions.StartBoutNow(arena.Settlement, caravan, OfferIndex(arena, offer), new List<Pawn> { fighter });
            MapComponent_ArenaBout bout = MapComponent_ArenaBout.Of(map);
            List<Pawn> mates = bout.teammates.ToList();
            SelfTest.Check(mates.Count == 2 && mates.All(m => arena.allies.Contains(m)), "the teammates come from the host's ally pool");
            foreach (var step in WinRounds(map, bout, 2)) yield return step;
            yield return () => !Find.Maps.Contains(map);
            SelfTest.Check(mates.All(m => !m.Dead && !m.Spawned && m.Faction == host && arena.allies.Contains(m)), "the allies went home to the pool");
            int memories = mates.Min(m => m.needs.mood.thoughts.memories.Memories.Count(t => t.def == BS_DefOf.BS_FoughtSideBySide && t.otherPawn == fighter));
            SelfTest.Check(memories == 2, $"each ally remembers two rounds won beside the fighter ({memories})");
            SelfTest.Check(fighter.relations.OpinionOf(mates[0]) > 0 || fighter.needs.mood.thoughts.memories.Memories.Any(t => t.def == BS_DefOf.BS_FoughtSideBySide && t.otherPawn == mates[0]), "the fighter bonded with the ally too");
            int goodwill = host.GoodwillWith(Faction.OfPlayer);
            SelfTest.Info($"goodwill {goodwillBefore} -> {goodwill}");
            SelfTest.Check(goodwill >= Math.Min(100, goodwillBefore + 2 * Allies.GoodwillPerRound + offer.goodwill), "rounds won with allies raised goodwill");

            // Series 2: the same allies return; with the bond threshold met, they convert and join.
            caravan = CaravanUtility.GetCaravan(fighter);
            Allies.JoinChance = 1f; Allies.ConvertChance = 1f; Allies.JoinOpinion = -1000f; Allies.ConvertOpinion = -1000f;
            offer = BoutOffer.Make(arena, BoutFormat.Team, 0, 1);
            offer.deathChance = 0f;
            map = ArenaActions.StartBoutNow(arena.Settlement, caravan, OfferIndex(arena, offer), new List<Pawn> { fighter });
            bout = MapComponent_ArenaBout.Of(map);
            List<Pawn> again = bout.teammates.ToList();
            SelfTest.Check(again.Intersect(mates).Any(), "known allies fight beside you again");
            foreach (var step in WinRounds(map, bout, 1)) yield return step;
            yield return () => !Find.Maps.Contains(map);
            Allies.JoinChance = joinChance; Allies.ConvertChance = convertChance; Allies.JoinOpinion = joinOpinion; Allies.ConvertOpinion = convertOpinion;
            Caravan home = CaravanUtility.GetCaravan(fighter);
            SelfTest.Check(home != null && again.All(m => m.Faction == Faction.OfPlayer && home.ContainsPawn(m)), "bonded allies joined the caravan");
            SelfTest.Check(again.All(m => !arena.allies.Contains(m)), "joined allies left the host's pool");
            if (ModsConfig.IdeologyActive)
                SelfTest.Check(again.All(m => m.Ideo == fighter.Ideo), "bonded allies took up the fighter's ideoligion");
            if (home != null) Return(home);
            yield return Frames(5);
        }

        /// <summary>Wins the bout's next rounds at once, releasing every loser.</summary>
        private static IEnumerable<Func<bool>> WinRounds(Map map, MapComponent_ArenaBout bout, int rounds)
        {
            for (int round = 1; round <= rounds; round++)
            {
                yield return () => bout.stage == BoutStage.Fighting && bout.round == round;
                ArenaDebug.DownAll(bout.opponents);
                yield return () => bout.stage != BoutStage.Fighting;
                foreach (PendingFate f in bout.pendingFates.ToList()) ArenaActions.ResolveFate(map, f.pawn, LoserFate.Release);
            }
        }
    }
}
