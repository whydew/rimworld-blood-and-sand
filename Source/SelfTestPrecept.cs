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
        /// <summary>Ideology arena precept: a voluntary series gives the fighter and their fellow believers a mood memory.</summary>
        private static IEnumerable<Func<bool>> PreceptScript()
        {
            if (!ModsConfig.IdeologyActive)
            {
                SelfTest.Check(DefDatabase<PreceptDef>.GetNamedSilentFail("BS_ArenaCombat_Glorious") == null, "without Ideology the arena precepts don't load");
                yield break;
            }
            WorldObjectComp_Arena arena = Arena();
            List<Pawn> pawns = FreeFighters(2);
            Pawn fighter = pawns[0], believer = pawns[1];
            Ideo ideo = fighter.Ideo;
            believer.ideo.SetIdeo(ideo);
            foreach (string precept in new[] { "BS_ArenaCombat_Glorious", "BS_ArenaCombat_Shameful" })
            {
                foreach (Precept old in ideo.PreceptsListForReading.Where(p => p.def.issue?.defName == "BS_ArenaCombat").ToList()) ideo.RemovePrecept(old);
                ideo.AddPrecept(PreceptMaker.MakePrecept(DefDatabase<PreceptDef>.GetNamed(precept)));
                string self = precept.Replace("BS_ArenaCombat_", "BS_FoughtInArena_"), know = precept.Replace("BS_ArenaCombat_", "BS_FoughtInArena_Know_");
                Caravan caravan = ArenaDebug.SendToArena(pawns, arena);
                BoutOffer offer = BoutOffer.Make(arena, BoutFormat.Duel, 0, 1);
                Map map = ArenaActions.StartBoutNow(arena.Settlement, caravan, OfferIndex(arena, offer), new List<Pawn> { fighter });
                MapComponent_ArenaBout bout = MapComponent_ArenaBout.Of(map);
                foreach (var step in WinRounds(map, bout, 1)) yield return step;
                yield return () => !Find.Maps.Contains(map);
                SelfTest.Check(HasMemory(fighter, self), $"{precept}: the fighter gained '{self}'");
                SelfTest.Check(HasMemory(believer, know), $"{precept}: a fellow believer in the caravan gained '{know}'");
                Caravan home = CaravanUtility.GetCaravan(fighter);
                if (home != null) Return(home);
                yield return Frames(5);
            }
        }

        private static bool HasMemory(Pawn p, string def) =>
            p.needs?.mood?.thoughts?.memories?.Memories.Any(t => t.def.defName == def) == true;
    }
}
