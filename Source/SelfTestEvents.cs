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
        private static void ReturnCaptiveHome(Captive cap)
        {
            if (cap == null) return;
            Captivity.Get.captives.Remove(cap);
            if (cap.pawn == null || cap.pawn.Dead) return;
            if (Find.WorldPawns.Contains(cap.pawn)) Find.WorldPawns.RemovePawn(cap.pawn);
            if (!cap.pawn.Spawned)
                GenSpawn.Spawn(cap.pawn, CellFinder.RandomClosewalkCellNear(Home.Center, Home, 10), Home);
        }

        // ---------- abduction ----------

        private static IEnumerable<Func<bool>> AbductionTest()
        {
            Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
            int start = Find.TickManager.TicksGame;
            yield return () => Find.TickManager.TicksGame > start + 2;

            FreeFighters(3);
            IncidentDef def = DefDatabase<IncidentDef>.GetNamed("BS_Abduction");
            var parms = new IncidentParms { target = Home, forced = true };
            if (!SelfTest.Check(def.Worker.CanFireNow(parms), "abduction incident can fire on home map")) yield break;

            int lettersBefore = Find.LetterStack.LettersListForReading.Count;
            int captivesBefore = Captivity.Get.captives.Count;
            List<Pawn> colonistsBefore = Home.mapPawns.FreeColonistsSpawned.ToList();

            bool fired = def.Worker.TryExecute(parms);
            SelfTest.Check(fired, "abduction incident fires");
            SelfTest.Check(Find.LetterStack.LettersListForReading.Count == lettersBefore + 1, "abduction sends exactly one letter");

            List<Captive> added = Captivity.Get.captives.Where(c => colonistsBefore.Contains(c.pawn)).ToList();
            Captive cap = added.FirstOrDefault();
            SelfTest.Check(Captivity.Get.captives.Count == captivesBefore + 1 && added.Count == 1, "one colonist went into captivity");
            SelfTest.Check(cap != null && !cap.pawn.Spawned && cap.captor != null && cap.captor.Faction.HostileTo(Faction.OfPlayer),
                "abducted colonist is off-map at a hostile faction's arena");
            SelfTest.Check(!Find.GameEnder.gameEnding, "game is not ending after abduction");

            ReturnCaptiveHome(cap);
            yield return Frames(5);
        }

        // ---------- empire demand (Royalty) ----------

        private static IEnumerable<Func<bool>> EmpireTest()
        {
            if (!ModsConfig.RoyaltyActive)
            {
                SelfTest.Info("Royalty inactive; Empire demand test skipped");
                yield break;
            }

            Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
            int start = Find.TickManager.TicksGame;
            yield return () => Find.TickManager.TicksGame > start + 2;

            FreeFighters(3);
            Faction empire = Faction.OfEmpire;
            Settlement arenaSettlement = empire != null ? Captivity.ArenaOf(empire, Home.Tile) : null;
            if (!SelfTest.Check(empire != null && arenaSettlement != null, "Empire faction and an Empire arena exist")) yield break;

            IncidentDef def = DefDatabase<IncidentDef>.GetNamed("BS_EmpireDemand");
            var parms = new IncidentParms { target = Home, forced = true };
            if (!SelfTest.Check(def != null && def.Worker.CanFireNow(parms), "Empire demand incident can fire")) yield break;

            // (a) Bribe
            Thing silver1 = ThingMaker.MakeThing(ThingDefOf.Silver);
            silver1.stackCount = 450;
            GenSpawn.Spawn(silver1, CellFinder.RandomClosewalkCellNear(Home.Center, Home, 6), Home);
            Thing silver2 = ThingMaker.MakeThing(ThingDefOf.Silver);
            silver2.stackCount = 450;
            GenSpawn.Spawn(silver2, CellFinder.RandomClosewalkCellNear(Home.Center, Home, 6), Home);

            SelfTest.Check(def.Worker.TryExecute(parms), "Empire demand fires for bribe choice");
            ChoiceLetter_EmpireDemand letterA = Find.LetterStack.LettersListForReading.OfType<ChoiceLetter_EmpireDemand>().LastOrDefault();
            SelfTest.Check(letterA != null && letterA.bribe >= 300 && letterA.bribe <= 800,
                $"Empire demand sent choice letter with wealth-scaled bribe ({letterA?.bribe})");
            if (letterA == null) yield break;

            int silverBefore = EmpireDemandActions.HomeSilverCount(Home);
            EmpireDemandActions.PayBribe(Home, letterA.bribe, letterA.demandId);
            yield return Frames(2);
            int silverAfter = EmpireDemandActions.HomeSilverCount(Home);
            SelfTest.Check(silverBefore - silverAfter == letterA.bribe,
                $"paying bribe removed exact silver ({silverBefore} -> {silverAfter}, cost {letterA.bribe})");
            SelfTest.Check(!Find.LetterStack.LettersListForReading.Contains(letterA), "bribe letter closed once paid");
            if (silver1.Spawned && !silver1.Destroyed) silver1.Destroy();
            if (silver2.Spawned && !silver2.Destroyed) silver2.Destroy();

            // (b) Hand over a prisoner
            Faction enemy = Find.FactionManager.AllFactionsListForReading
                .FirstOrDefault(f => !f.IsPlayer && !f.Hidden && f.def.humanlikeFaction && f.HostileTo(Faction.OfPlayer) && Gladiators.FighterKinds(f).Count > 0);
            PawnKindDef kind = enemy != null ? Gladiators.FighterKinds(enemy).First() : PawnKindDefOf.Colonist;
            Pawn prisoner = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, enemy, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true));
            GenSpawn.Spawn(prisoner, CellFinder.RandomClosewalkCellNear(Home.Center, Home, 6), Home);
            prisoner.guest.CapturedBy(Faction.OfPlayer);
            SelfTest.Check(prisoner.Spawned && prisoner.IsPrisonerOfColony, "test prisoner spawned in colony");

            SelfTest.Check(def.Worker.TryExecute(parms), "Empire demand fires for prisoner choice");
            ChoiceLetter_EmpireDemand letterB = Find.LetterStack.LettersListForReading.OfType<ChoiceLetter_EmpireDemand>().LastOrDefault();
            if (!SelfTest.Check(letterB != null, "prisoner choice letter received")) yield break;

            EmpireDemandActions.HandOverPrisoner(Home, prisoner, letterB.demandId);
            yield return Frames(2);
            WorldObjectComp_Arena empireArena = WorldObjectComp_Arena.Of(arenaSettlement);
            SelfTest.Check(!prisoner.Spawned && !prisoner.IsPrisonerOfColony, "handed-over prisoner removed from the home map");
            SelfTest.Check(prisoner.Faction == GameComponent_BloodAndSand.Gladiators, "handed-over prisoner is in the gladiator faction");
            SelfTest.Check(empireArena != null && empireArena.roster.Contains(prisoner) && Find.WorldPawns.Contains(prisoner),
                "handed-over prisoner is on the Empire arena roster in WorldPawns");

            // (c) Refuse -> delayed seizure + goodwill loss
            if (empire.PlayerGoodwill <= -95) empire.TryAffectGoodwillWith(Faction.OfPlayer, 50, canSendMessage: false, canSendHostilityLetter: false);
            int goodwillBefore = empire.PlayerGoodwill;
            int captivesBefore = Captivity.Get.captives.Count;

            SelfTest.Check(def.Worker.TryExecute(parms), "Empire demand fires for refuse choice");
            ChoiceLetter_EmpireDemand letterC = Find.LetterStack.LettersListForReading.OfType<ChoiceLetter_EmpireDemand>().LastOrDefault();
            if (!SelfTest.Check(letterC != null, "refuse choice letter received")) yield break;

            EmpireDemandActions.RefuseDemand(Home, letterC.demandId);
            yield return Frames(2);
            SelfTest.Check(Captivity.Get.captives.Count == captivesBefore, "refusal waits before taking a colonist");

            Find.TickManager.CurTimeSpeed = TimeSpeed.Ultrafast;
            int deadline = Find.TickManager.TicksGame + GenDate.TicksPerHour * 4;
            yield return () => Captivity.Get.captives.Count > captivesBefore || Find.TickManager.TicksGame >= deadline;

            Captive seized = Captivity.Get.captives.Skip(captivesBefore).FirstOrDefault();
            SelfTest.Check(Captivity.Get.captives.Count == captivesBefore + 1 && seized != null && seized.captor == arenaSettlement,
                "after refusal delay, a colonist was taken into captivity at the Empire's arena");
            SelfTest.Check(empire.PlayerGoodwill < goodwillBefore,
                $"refusing Empire demand dropped goodwill ({goodwillBefore} -> {empire.PlayerGoodwill})");
            ReturnCaptiveHome(seized);

            // (d) Unanswered expiry treated as refuse
            Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
            int captivesBeforeExp = Captivity.Get.captives.Count;
            SelfTest.Check(def.Worker.TryExecute(parms), "Empire demand fires for expiry check");
            ChoiceLetter_EmpireDemand letterD = Find.LetterStack.LettersListForReading.OfType<ChoiceLetter_EmpireDemand>().LastOrDefault();
            EmpireDemandRecord recD = letterD != null ? EmpireDemandManager.Get.FindOpen(letterD.demandId) : null;
            if (!SelfTest.Check(recD != null && recD.expireTick - Find.TickManager.TicksGame > GenDate.TicksPerDay, "unanswered letter has multi-day expiry")) yield break;

            recD.expireTick = Find.TickManager.TicksGame + 2;
            int expDeadline = Find.TickManager.TicksGame + GenDate.TicksPerHour * 4;
            Find.TickManager.CurTimeSpeed = TimeSpeed.Ultrafast;
            yield return () => Captivity.Get.captives.Count > captivesBeforeExp || Find.TickManager.TicksGame >= expDeadline;

            Captive seizedExp = Captivity.Get.captives.Skip(captivesBeforeExp).FirstOrDefault();
            SelfTest.Check(Captivity.Get.captives.Count == captivesBeforeExp + 1 && seizedExp != null && seizedExp.captor == arenaSettlement,
                "expired unanswered demand was treated as refusal and seized a colonist");
            SelfTest.Check(!Find.LetterStack.LettersListForReading.Contains(letterD), "expired demand letter removed from stack");
            ReturnCaptiveHome(seizedExp);
            yield return Frames(5);
        }
    }
}
