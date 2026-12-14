using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI;

namespace BloodAndSand
{
    /// <summary>
    /// In-game self-test, active only when RimWorld runs with <c>-quicktest -bsSelfTest=&lt;mode&gt;</c>.
    /// It drives real bouts and logs <c>[BSTEST]</c> PASS/FAIL lines to Player.log, then quits.
    /// </summary>
    public static class SelfTest
    {
        public const string Tag = "[BSTEST]";

        public static string Mode => GenCommandLine.TryGetCommandLineArg("bsSelfTest", out string m) ? m : null;

        public static bool Enabled => Mode != null;

        public static int Passed, Failed;

        public static bool Check(bool ok, string what)
        {
            if (ok) Passed++; else Failed++;
            Log.Message($"{Tag} {(ok ? "PASS" : "FAIL")}: {what}");
            return ok;
        }

        public static void Info(string what) => Log.Message($"{Tag} INFO: {what}");
    }

    /// <summary>Runs the script one step per frame; each yielded condition is waited for.</summary>
    [HarmonyPatch(typeof(Root), nameof(Root.Update))]
    public static class SelfTestRunner
    {
        private static IEnumerator<Func<bool>> script;
        private static Func<bool> waiting;
        private static int waitStartFrame;
        private static bool finished;
        private const int TimeoutFrames = 60 * 180;

        public static void Postfix()
        {
            if (!SelfTest.Enabled || finished) return;
            try
            {
                if (script == null)
                {
                    if (Current.ProgramState != ProgramState.Playing || Find.CurrentMap == null || LongEventHandler.ShouldWaitForEvent) return;
                    SelfTest.Info($"starting mode '{SelfTest.Mode}'");
                    script = SelfTestScripts.For(SelfTest.Mode).GetEnumerator();
                }
                if (waiting != null)
                {
                    if (UnityEngine.Time.frameCount - waitStartFrame > TimeoutFrames)
                    {
                        SelfTest.Check(false, "step timed out");
                        Finish();
                        return;
                    }
                    if (LongEventHandler.ShouldWaitForEvent || !waiting()) return;
                    waiting = null;
                }
                if (!script.MoveNext())
                {
                    Finish();
                    return;
                }
                waiting = script.Current;
                waitStartFrame = UnityEngine.Time.frameCount;
            }
            catch (Exception ex)
            {
                SelfTest.Check(false, "exception: " + ex);
                Finish();
            }
        }

        private static void Finish()
        {
            finished = true;
            Log.Message($"{SelfTest.Tag} DONE mode={SelfTest.Mode} passed={SelfTest.Passed} failed={SelfTest.Failed}");
            LongEventHandler.ExecuteWhenFinished(() => LongEventHandler.QueueLongEvent(Root.Shutdown, "Shutdown", false, null));
        }
    }

    public static partial class SelfTestScripts
    {
        public static IEnumerable<Func<bool>> For(string mode) => mode switch
        {
            "layouts" => Layouts(),
            "bout" => NaturalBout(),
            "tournament" => Tournament(),
            "loss" => TeamLoss(),
            "beasts" => Beasts(),
            "renown" => RenownTest(),
            "all" => Layouts().Concat(NaturalBout()).Concat(Tournament()).Concat(TeamLoss()).Concat(Beasts()).Concat(RenownTest()),
            _ => Unknown(mode),
        };

        private static IEnumerable<Func<bool>> Unknown(string mode)
        {
            SelfTest.Check(false, $"unknown self-test mode '{mode}'");
            yield break;
        }

        private static Func<bool> Frames(int n)
        {
            int until = UnityEngine.Time.frameCount + n;
            return () => UnityEngine.Time.frameCount >= until;
        }

        private static Map Home => Find.Maps.FirstOrDefault(m => m.IsPlayerHome);

        private static WorldObjectComp_Arena Arena(Func<WorldObjectComp_Arena, bool> where = null) =>
            WorldObjectComp_Arena.All.Where(a => where == null || where(a))
                .OrderBy(a => Find.WorldGrid.ApproxDistanceInTiles(Home.Tile, a.parent.Tile)).FirstOrDefault();

        private static List<Pawn> FreeFighters(int n) =>
            Home.mapPawns.FreeColonistsSpawned.Where(ArenaActions.CanFight).Take(n).ToList();

        private static int OfferIndex(WorldObjectComp_Arena arena, BoutOffer offer)
        {
            arena.CurrentOffers();
            arena.offers.Insert(0, offer);
            return 0;
        }

        private static void FastForward() => Find.TickManager.CurTimeSpeed = TimeSpeed.Ultrafast;

        // ---------- layouts ----------

        private static IEnumerable<Func<bool>> Layouts()
        {
            foreach (ArenaLayoutDef layout in DefDatabase<ArenaLayoutDef>.AllDefsListForReading)
            {
                Map map = ArenaMap.Generate(layout);
                MapComponent_ArenaBout bout = MapComponent_ArenaBout.Of(map);
                List<IntVec3> a = bout.CellsOf(ArenaLayoutDef.SideA).ToList();
                List<IntVec3> b = bout.CellsOf(ArenaLayoutDef.SideB).ToList();
                List<IntVec3> s = bout.CellsOf(ArenaLayoutDef.Spectator).ToList();
                var parms = TraverseParms.For(TraverseMode.PassDoors);
                SelfTest.Check(a.Concat(b).All(c => c.Standable(map)), $"{layout.defName}: every start cell is standable");
                SelfTest.Check(map.reachability.CanReach(a[0], b[0], PathEndMode.OnCell, parms), $"{layout.defName}: sides can reach each other");
                SelfTest.Check(!map.reachability.CanReach(a[0], new IntVec3(0, 0, 0), PathEndMode.OnCell, parms), $"{layout.defName}: fighters cannot leave the pit");
                SelfTest.Check(s.All(c => !map.reachability.CanReach(a[0], c, PathEndMode.OnCell, parms)), $"{layout.defName}: fighters cannot reach the stands");
                yield return Frames(2);
                PocketMapUtility.DestroyPocketMap(map);
                yield return Frames(2);
            }
        }

        // ---------- a real, undriven duel ----------

        private static IEnumerable<Func<bool>> NaturalBout()
        {
            WorldObjectComp_Arena arena = Arena();
            if (!SelfTest.Check(arena != null, "an arena exists on the world")) yield break;
            SelfTest.Info($"arena: {arena.Settlement.Label}, {arena.Style}, {arena.Layout?.defName}");
            List<Pawn> pawns = FreeFighters(2);
            Caravan caravan = ArenaDebug.SendToArena(pawns, arena);
            SelfTest.Check(arena.CurrentOffers().Count >= 3, "arena offers at least three bouts");
            int index = OfferIndex(arena, BoutOffer.Make(arena, BoutFormat.Duel, 0, 1));
            Pawn fighter = pawns[0];
            fighter.playerSettings.hostilityResponse = HostilityResponseMode.Flee;
            Map map = ArenaActions.StartBout(arena.Settlement, caravan, index, new List<Pawn> { fighter });
            if (!SelfTest.Check(map != null, "bout starts")) yield break;
            MapComponent_ArenaBout bout = MapComponent_ArenaBout.Of(map);
            SelfTest.Check(fighter.Spawned && fighter.Map == map, "fighter is on the arena map");
            SelfTest.Check(caravan.ContainsPawn(pawns[1]) && !caravan.ContainsPawn(fighter), "the rest of the caravan waits outside");
            SelfTest.Check(bout.opponents.Count == 1 && bout.opponents[0].Spawned, "one opponent is on the sand");
            SelfTest.Check(bout.opponents[0].HostileTo(fighter), "the opponent is hostile to the fighter");
            SelfTest.Check(map.listerThings.ThingsInGroup(ThingRequestGroup.BuildingArtificial).Count > 0, "the arena was built");
                        float dealt = fighter.records.GetValue(RecordDefOf.DamageDealt);
            FastForward();
            yield return () => bout.stage != BoutStage.Fighting;
            SelfTest.Check(fighter.records.GetValue(RecordDefOf.DamageDealt) > dealt, "the undrafted fighter fought back");
            SelfTest.Info($"duel over after {Find.TickManager.TicksGame - bout.roundStartTick} ticks, player won: {bout.lastRoundWon}");
            SelfTest.Check(Find.TickManager.TicksGame - bout.roundStartTick < MapComponent_ArenaBout.RoundTimeoutTicks, "the fighters fought it out before the timeout");
            foreach (PendingFate f in bout.pendingFates.ToList()) ArenaActions.ResolveFate(map, f.pawn, LoserFate.Release);
            yield return () => !Find.Maps.Contains(map);
            SelfTest.Check(fighter.Dead || caravan.ContainsPawn(fighter), "the fighter is back in the caravan");
            SelfTest.Check(fighter.Dead || fighter.playerSettings.hostilityResponse == HostilityResponseMode.Flee, "the fighter's own hostility response is restored");
            ArenaRecord rec = Rankings.Get.Lookup(fighter);
            SelfTest.Check(rec != null && rec.wins + rec.losses == 1, "the bout is on the fighter's record");
            SelfTest.Check(Rankings.Get.Ladder(RankScope.Settlement, arena).Any(r => r.pawn == fighter) || fighter.Dead, "the fighter is on the settlement ladder");
            Return(caravan);
            yield return Frames(5);
        }

        /// <summary>Puts the test caravan's pawns back on the home map so the next script has colonists.</summary>
        private static void Return(Caravan caravan)
        {
            if (caravan == null || caravan.Destroyed) return;
            foreach (Pawn p in caravan.PawnsListForReading.ToList())
            {
                caravan.RemovePawn(p);
                if (p.Dead) continue;
                Gladiators.HealFully(p);
                if (p.Faction != Faction.OfPlayer) { if (!Find.WorldPawns.Contains(p)) Find.WorldPawns.PassToWorld(p); continue; }
                GenSpawn.Spawn(p, CellFinder.RandomClosewalkCellNear(Home.Center, Home, 10), Home);
            }
            caravan.Destroy();
            Current.Game.CurrentMap = Home;
        }

        // ---------- a three-round tournament, driven ----------

        private static IEnumerable<Func<bool>> Tournament()
        {
            WorldObjectComp_Arena arena = Arena();
            List<Pawn> pawns = FreeFighters(2);
            Caravan caravan = ArenaDebug.SendToArena(pawns, arena);
            BoutOffer offer = BoutOffer.Make(arena, BoutFormat.Duel, 0, 3);
            int silverPerRound = offer.silverPerRound;
            List<string> rewardDefs = offer.rewards.Select(t => t.def.defName).ToList();
            Pawn fighter = pawns[0];
            int silverBefore = CaravanInventoryUtility.AllInventoryItems(caravan).Where(t => t.def == ThingDefOf.Silver).Sum(t => t.stackCount);
            Map map = ArenaActions.StartBout(arena.Settlement, caravan, OfferIndex(arena, offer), new List<Pawn> { fighter });
            MapComponent_ArenaBout bout = MapComponent_ArenaBout.Of(map);
            var fates = new[] { LoserFate.Execute, LoserFate.Enslave, LoserFate.Release };
            var losers = new List<Pawn>();
            for (int round = 1; round <= 3; round++)
            {
                yield return () => bout.stage == BoutStage.Fighting && bout.round == round;
                SelfTest.Check(bout.opponents.Count == 1 && !losers.Contains(bout.opponents[0]), $"round {round}: a fresh opponent");
                if (round > 1) SelfTest.Check(!fighter.health.hediffSet.hediffs.Any(h => h is Hediff_Injury inj && !inj.IsPermanent()), $"round {round}: the fighter was healed between rounds");
                fighter.TakeDamage(new DamageInfo(DamageDefOf.Cut, 4f));
                ArenaDebug.DownAll(bout.opponents);
                yield return () => bout.stage != BoutStage.Fighting;
                SelfTest.Check(bout.lastRoundWon && bout.pendingFates.Count == 1, $"round {round}: won, one fate to decide");
                Pawn loser = bout.pendingFates[0].pawn;
                losers.Add(loser);
                ArenaActions.ResolveFate(map, loser, fates[round - 1]);
            }
            yield return () => !Find.Maps.Contains(map);
            Caravan home = CaravanUtility.GetCaravan(fighter);
            SelfTest.Check(home != null, "the champion is back in a caravan");
            if (home == null) yield break;
            List<Thing> items = CaravanInventoryUtility.AllInventoryItems(home);
            int silver = items.Where(t => t.def == ThingDefOf.Silver).Sum(t => t.stackCount);
            SelfTest.Check(silver - silverBefore >= silverPerRound * 3, $"paid {silver - silverBefore} silver for three rounds (expected {silverPerRound * 3})");
            SelfTest.Check(rewardDefs.All(d => items.Any(t => t.def.defName == d)), "the offered rewards are in the caravan");
            SelfTest.Check(losers[0].Dead, "the executed loser is dead");
            SelfTest.Check(home.ContainsPawn(losers[1]) && (losers[1].IsPrisonerOfColony || losers[1].IsSlaveOfColony), "the enslaved loser travels with the caravan");
            SelfTest.Check(!losers[2].Dead && !losers[2].Spawned && losers[2].Faction == GameComponent_BloodAndSand.Gladiators, "the released loser went back to the roster");
            SelfTest.Check(Rankings.Get.Lookup(fighter)?.wins >= 3, "three wins on the record");
            Return(home);
            yield return Frames(5);
        }

        // ---------- a lost team bout with AI teammates ----------

        private static IEnumerable<Func<bool>> TeamLoss()
        {
            WorldObjectComp_Arena arena = Arena();
            List<Pawn> pawns = FreeFighters(1);
            Caravan caravan = ArenaDebug.SendToArena(pawns, arena);
            BoutOffer offer = BoutOffer.Make(arena, BoutFormat.Team, 0, 2);
            offer.deathChance = 0f;
            Map map = ArenaActions.StartBout(arena.Settlement, caravan, OfferIndex(arena, offer), pawns);
            MapComponent_ArenaBout bout = MapComponent_ArenaBout.Of(map);
            SelfTest.Check(bout.teammates.Count == 2 && bout.teammates.All(t => t.Faction == arena.Host), "two host fighters fill the team");
            SelfTest.Check(bout.opponents.Count == 3, "three opponents");
            SelfTest.Check(!bout.teammates[0].HostileTo(pawns[0]) && bout.opponents[0].HostileTo(bout.teammates[0]), "teammates side with you against the gladiators");
            yield return Frames(30);
            ArenaDebug.DownAll(bout.SideA);
            yield return () => !Find.Maps.Contains(map);
            Pawn p = pawns[0];
            SelfTest.Check(!p.Dead && CaravanUtility.GetCaravan(p) != null, "the spared loser is back in a new caravan");
            SelfTest.Check(bout.roundsWon == 0 && bout.stage == BoutStage.Done, "the series ended after the lost first round");
            SelfTest.Check(bout.teammates.All(t => !t.Spawned), "teammates went home");
            Return(CaravanUtility.GetCaravan(p));
            yield return Frames(5);
        }

        // ---------- beasts ----------

        private static IEnumerable<Func<bool>> Beasts()
        {
            WorldObjectComp_Arena arena = Arena();
            List<Pawn> pawns = FreeFighters(2);
            Caravan caravan = ArenaDebug.SendToArena(pawns, arena);
            Map map = ArenaActions.StartBout(arena.Settlement, caravan, OfferIndex(arena, BoutOffer.Make(arena, BoutFormat.Beasts, 0, 1)), pawns);
            MapComponent_ArenaBout bout = MapComponent_ArenaBout.Of(map);
            SelfTest.Check(bout.opponents.Count > 0 && bout.opponents.All(b => b.RaceProps.Animal && b.InMentalState), "manhunting beasts are on the sand");
            SelfTest.Check(caravan.Destroyed, "an emptied caravan is gone while its fighters are inside");
            float dealt = pawns.Sum(p => p.records.GetValue(RecordDefOf.DamageDealt));
            FastForward();
            yield return () => bout.stage != BoutStage.Fighting;
            SelfTest.Check(pawns.Sum(p => p.records.GetValue(RecordDefOf.DamageDealt)) > dealt, "the fighters hurt the beasts");
            SelfTest.Info($"beast fight over, player won: {bout.lastRoundWon}");
            yield return () => !Find.Maps.Contains(map);
            Caravan home = pawns.Select(CaravanUtility.GetCaravan).FirstOrDefault(c => c != null);
            SelfTest.Check(home != null || pawns.All(p => p.Dead), "survivors formed a caravan at the settlement");
            SelfTest.Check(home == null || home.Tile == arena.parent.Tile, "the caravan stands at the arena's settlement");
            Return(home);
            yield return Frames(5);
        }
    }
}
