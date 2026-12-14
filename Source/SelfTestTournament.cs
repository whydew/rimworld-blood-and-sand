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
        private static IEnumerable<Func<bool>> GrandTournament()
        {
            // IncidentWorker caches CanFireNow per tick and starts with a cached false at tick 0.
            Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
            int start = Find.TickManager.TicksGame;
            yield return () => Find.TickManager.TicksGame > start + 2;
            IncidentDef def = DefDatabase<IncidentDef>.GetNamed("BS_GrandTournament");
            var parms = new IncidentParms { target = Find.World };
            SelfTest.Info($"capital arenas: {WorldObjectComp_Arena.All.Count(a => a.IsCapital)}, candidates: {IncidentWorker_GrandTournament.Candidates.Count()}, target allowed: {def.TargetAllowed(Find.World)}, arenas: {WorldObjectComp_Arena.All.Count()}");
            if (!SelfTest.Check(def.Worker.CanFireNow(parms), "a grand tournament can be announced")) yield break;
            SelfTest.Check(def.Worker.TryExecute(parms), "the incident fires");
            WorldObjectComp_Arena arena = WorldObjectComp_Arena.All.FirstOrDefault(a => a.offers.Any(o => o.grand));
            if (!SelfTest.Check(arena != null && arena.IsCapital, "a capital arena announces it")) yield break;
            BoutOffer offer = arena.offers.First(o => o.grand);
            SelfTest.Check(offer.rounds == IncidentWorker_GrandTournament.Rounds && offer.expiresTick > Find.TickManager.TicksGame, "five rounds, open for days");
            arena.RefreshOffers();
            SelfTest.Check(arena.offers.Contains(offer), "a routine offer refresh keeps the tournament");

            int prizeArt = offer.rewards.Count(t => t.GetInnerIfMinified().def.defName == "SculptureSmall");
            List<Pawn> pawns = FreeFighters(offer.playerSlots);
            Caravan caravan = ArenaDebug.SendToArena(pawns, arena);
            Map map = ArenaActions.StartBoutNow(arena.Settlement, caravan, arena.offers.IndexOf(offer), pawns);
            MapComponent_ArenaBout bout = MapComponent_ArenaBout.Of(map);
            Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
            for (int round = 1; round <= offer.rounds; round++)
            {
                yield return () => bout.stage == BoutStage.Fighting && bout.round == round;
                ArenaDebug.DownAll(bout.opponents);
                yield return () => bout.stage != BoutStage.Fighting;
                foreach (PendingFate f in bout.pendingFates.ToList()) ArenaActions.ResolveFate(map, f.pawn, LoserFate.Release);
            }
            yield return () => !Find.Maps.Contains(map);
            Caravan home = CaravanUtility.GetCaravan(pawns[0]);
            SelfTest.Check(home != null, "the champions are back in a caravan");
            SelfTest.Check(pawns.All(p => p.needs.mood.thoughts.memories.GetFirstMemoryOfDef(BS_DefOf.BS_TournamentChampion) != null), "every champion feels the glory");
            int extraPawns = home.PawnsListForReading.Count(p => !pawns.Contains(p));
            SelfTest.Info("caravan: " + home.PawnsListForReading.Select(p => $"{p.LabelShort}({p.Faction?.Name}, guest={p.GuestStatus}, champion={pawns.Contains(p)})").ToCommaList());
            int art = CaravanInventoryUtility.AllInventoryItems(home).Count(t => t.GetInnerIfMinified().def.defName == "SculptureSmall") - prizeArt;
            SelfTest.Check(extraPawns + art == pawns.Count, $"one gift per champion ({extraPawns} pawns, {art} artworks)");
            Return(home);
            yield return Frames(5);
        }
    }
}
