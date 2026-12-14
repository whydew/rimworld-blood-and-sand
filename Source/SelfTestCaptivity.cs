using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI.Group;

namespace BloodAndSand
{
    public static partial class SelfTestScripts
    {
        private static WorldObjectComp_Arena HostileArena() =>
            Arena(a => a.Host.HostileTo(Faction.OfPlayer) && a.Host.def.humanlikeFaction);

        // ---------- raid kidnap → forced bout → freedom ----------

        private static IEnumerable<Func<bool>> CaptivityScript()
        {
            WorldObjectComp_Arena arena = HostileArena();
            if (!SelfTest.Check(arena != null, "a hostile faction with an arena exists")) yield break;
            Faction captors = arena.Host;
            Pawn victim = FreeFighters(1)[0];
            Pawn kidnapper = PawnGenerator.GeneratePawn(Gladiators.FighterKinds(captors).First(), captors);
            GenSpawn.Spawn(kidnapper, CellFinder.RandomClosewalkCellNear(victim.Position, Home, 5), Home);
            HealthUtility.DamageUntilDowned(victim, allowBleedingWounds: false);
            Captivity.RaidKidnapToArenaChance = 1f;
            captors.kidnapped.Kidnap(victim, kidnapper);
            Captivity.RaidKidnapToArenaChance = 0.6f;
            kidnapper.Destroy();
            Captive captive = Captivity.Get.Of(victim);
            SelfTest.Check(captive != null && !captors.kidnapped.KidnappedPawnsListForReading.Contains(victim), "the kidnapped colonist was taken to an arena, not the kidnap list");
            SelfTest.Check(captive?.captor?.Faction == captors, "the captor is the kidnappers' faction");
            SelfTest.Check(victim.Faction == Faction.OfPlayer && !victim.Downed, "the captive is still yours, and healed");
            if (captive == null) yield break;

            captive.winsNeeded = 1;
            Captivity.DemandMoreFightsChance = 0f;
            Map map = Captivity.Get.StartForcedBout(captive.captor);
            if (!SelfTest.Check(map != null, "a forced bout starts")) yield break;
            MapComponent_ArenaBout bout = MapComponent_ArenaBout.Of(map);
            SelfTest.Check(victim.Spawned && victim.Map == map && victim.drafter != null, "the captive is on the sand and can be drafted");
            SelfTest.Check(bout.offer.forced && bout.offer.rewards.Count == 0, "a forced bout pays nothing");
            yield return Frames(30);
            ArenaDebug.DownAll(bout.opponents);
            yield return () => bout.stage != BoutStage.Fighting;
            foreach (PendingFate f in bout.pendingFates.ToList()) ArenaActions.ResolveFate(map, f.pawn, LoserFate.Release);
            yield return () => !Find.Maps.Contains(map);
            Captivity.DemandMoreFightsChance = 0.3f;
            Caravan freed = CaravanUtility.GetCaravan(victim);
            SelfTest.Check(Captivity.Get.Of(victim) == null, "after enough wins the captive is released");
            SelfTest.Check(freed != null && freed.Tile == captive.captor.Tile, "the freed colonist waits in a caravan at the captor's settlement");
            Return(freed);
            yield return Frames(5);
        }

        // ---------- total defeat → looters → the colony fights, loses, wins ----------

        private static IEnumerable<Func<bool>> TotalDefeat()
        {
            WorldObjectComp_Arena arena = HostileArena();
            if (!SelfTest.Check(arena != null, "a hostile faction with an arena exists")) yield break;
            Faction raiders = arena.Host;
            Map home = Home;
            // Forced bouts take at most MaxCaptiveTeam fighters; keep the colony that small so one bout frees everyone.
            foreach (Pawn extra in home.mapPawns.FreeColonistsSpawned.Skip(Captivity.MaxCaptiveTeam).ToList()) extra.Destroy();
            List<Pawn> colonists = home.mapPawns.FreeColonistsSpawned.ToList();
            var raid = new List<Pawn>();
            for (int i = 0; i < 3; i++)
            {
                Pawn r = PawnGenerator.GeneratePawn(Gladiators.FighterKinds(raiders).First(), raiders);
                IntVec3 edge = CellFinder.RandomEdgeCell(home);
                CellFinder.TryFindRandomEdgeCellWith(c => c.Standable(home) && home.reachability.CanReachColony(c), home, CellFinder.EdgeRoadChance_Hostile, out edge);
                GenSpawn.Spawn(r, edge, home);
                raid.Add(r);
            }
            LordMaker.MakeNewLord(raiders, new LordJob_ArenaFight(home.Center), home, raid);

            SelfTest.Info($"colonists at defeat: [{colonists.Select(p => p.LabelShort).ToCommaList()}], elsewhere: [{PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists.Where(p => !colonists.Contains(p)).Select(p => $"{p.LabelShort}@{(p.MapHeld != null ? p.MapHeld.ToString() + "/" + p.MapHeld.Parent?.GetType().Name : p.ParentHolder?.ToString())} downed={p.Downed} captive={Captivity.Get.Of(p) != null}").ToCommaList()}], maps: [{Find.Maps.Select(m => m + "/" + m.Parent?.GetType().Name).ToCommaList()}]");
            ArenaDebug.DownAll(colonists);
            Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
            int defeatStart = Find.TickManager.TicksGame;
            yield return () => colonists.All(p => Captivity.Get.Of(p) != null) || Find.TickManager.TicksGame > defeatStart + 1000;
            SelfTest.Info($"defeat check: speed={Find.TickManager.CurTimeSpeed} ticks={Find.TickManager.TicksGame - defeatStart} isHome={home.IsPlayerHome} "
                + $"colonists=[{home.mapPawns.FreeColonistsSpawned.Select(p => $"{p.LabelShort} downed={p.Downed}").ToCommaList()}] "
                + $"raiders=[{raid.Select(r => $"{r.LabelShort} spawned={r.Spawned} downed={r.Downed} dead={r.Dead}").ToCommaList()}] "
                + $"watch={home.GetComponent<MapComponent_TotalDefeatWatch>() != null}");
            if (!SelfTest.Check(colonists.All(p => !p.Spawned && !p.Dead && !p.Downed), "every downed colonist was carried off and healed")) yield break;
            SelfTest.Check(colonists.All(p => Captivity.Get.Of(p).captor.Faction == raiders), "they are held at the raiders' arena");
            SelfTest.Check(Captivity.Get.fallenHome == home && Find.Maps.Contains(home), "the home map stays as it was");
            yield return Frames(60);
            SelfTest.Check(!Find.GameEnder.gameEnding, "the game does not end while the colony fights for its life");
            foreach (Pawn r in raid) if (r.Spawned) r.Destroy();

            Find.TickManager.CurTimeSpeed = TimeSpeed.Normal; // the total-defeat letter pauses the game
            float Wealth() => home.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver).Where(t => t.Spawned).Sum(t => t.MarketValue * t.stackCount);
            float wealthBefore = Wealth();
            Captivity.Get.nextLootTick = Find.TickManager.TicksGame + 1;
            int lootStart = Find.TickManager.TicksGame;
            yield return () => Captivity.Get.nextLootTick > Find.TickManager.TicksGame + 100 || Find.TickManager.TicksGame > lootStart + 1500;
            SelfTest.Info($"looters: fallenHome={Captivity.Get.fallenHome?.ToString() ?? "null"} next={Captivity.Get.nextLootTick} now={Find.TickManager.TicksGame} "
                + $"speed={Find.TickManager.CurTimeSpeed} free=[{home.mapPawns.FreeColonistsSpawned.Select(p => $"{p.LabelShort} listed={colonists.Contains(p)} captive={Captivity.Get.Of(p) != null} downed={p.Downed} spawnedTick={p.Map?.mapPawns != null} kind={p.kindDef.defName}").ToCommaList()}]");
            SelfTest.Check(Wealth() < wealthBefore, $"looters carried off goods ({wealthBefore:F0} -> {Wealth():F0} silver worth)");

            Settlement captor = Captivity.Get.Of(colonists[0]).captor;
            Map lost = Captivity.Get.StartForcedBout(captor);
            MapComponent_ArenaBout bout = MapComponent_ArenaBout.Of(lost);
            SelfTest.Check(bout.fighters.Count == colonists.Count && bout.opponents.Count == colonists.Count, "the whole colony fights together, against as many");
            bout.offer.deathChance = 0f;
            ArenaDebug.DownAll(bout.SideA); // at once: a few frames of real fighting can kill someone
            yield return () => !Find.Maps.Contains(lost);
            SelfTest.Check(colonists.All(p => Captivity.Get.Of(p) != null && !p.Dead), "after a spared loss they are still captives");
            if (!SelfTest.Check(colonists.All(p => p.Faction == Faction.OfPlayer), "captives stay yours while they wait off-map"))
                SelfTest.Info("after the loss: " + colonists.Select(p => $"{p.LabelShort}(faction={p.Faction?.Name}, guest={p.GuestStatus})").ToCommaList());

            foreach (Pawn p in colonists) Captivity.Get.Of(p).winsNeeded = Captivity.Get.Of(p).wins + 1;
            Captivity.DemandMoreFightsChance = 0f;
            Map won = Captivity.Get.StartForcedBout(captor);
            bout = MapComponent_ArenaBout.Of(won);
            ArenaDebug.DownAll(bout.opponents);
            yield return () => bout.stage != BoutStage.Fighting;
            foreach (PendingFate f in bout.pendingFates.ToList()) ArenaActions.ResolveFate(won, f.pawn, LoserFate.Execute);
            yield return () => !Find.Maps.Contains(won);
            Captivity.DemandMoreFightsChance = 0.3f;
            Caravan freed = CaravanUtility.GetCaravan(colonists[0]);
            if (!SelfTest.Check(freed != null && colonists.All(freed.ContainsPawn), "the colony won its freedom and travels together"))
                SelfTest.Info(colonists.Select(p => $"{p.LabelShort}: dead={p.Dead} captive={Captivity.Get.Of(p)?.wins}/{Captivity.Get.Of(p)?.winsNeeded} caravan={CaravanUtility.GetCaravan(p)?.Label} spawned={p.Spawned} faction={p.Faction?.Name} guest={p.GuestStatus}").ToCommaList());
            SelfTest.Check(!Captivity.Get.AnyAlive && !Find.GameEnder.gameEnding, "no captives left, and the game goes on");
            Return(freed);
            yield return Frames(5);
        }
    }
}
