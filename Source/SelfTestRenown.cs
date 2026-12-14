using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI.Group;

namespace BloodAndSand
{
    public static partial class SelfTestScripts
    {
        private static bool TryGetMoodThought(Pawn p, ThoughtDef def, out float offset)
        {
            offset = 0f;
            if (p?.needs?.mood?.thoughts == null) return false;
            var list = new List<Thought>();
            p.needs.mood.thoughts.GetAllMoodThoughts(list);
            Thought found = list.FirstOrDefault(t => t.def == def);
            if (found == null) return false;
            offset = found.MoodOffset();
            return true;
        }

        private static IEnumerable<Func<bool>> RenownTest()
        {
            List<Pawn> colonists = Home.mapPawns.FreeColonistsSpawned.Where(p => !p.Dead && !p.Downed).Take(2).ToList();
            if (!SelfTest.Check(colonists.Count >= 2, "at least two colonists on the home map for renown test")) yield break;
            Pawn hero = colonists[0];
            Pawn ally = colonists[1];

            // 1. Thresholds and inspect string
            SelfTest.Check(Renown.LevelOf(hero) == 0, "fresh colonist has renown level 0");
            ArenaRecord rec = Rankings.Get.Record(hero);
            rec.wins = Renown.KnownMinWins;
            rec.rating = Renown.KnownMinRating;
            Renown.InvalidateCache();
            SelfTest.Check(Renown.LevelOf(hero) == 1, "colonist meeting known thresholds has renown level 1");
            SelfTest.Check(hero.GetInspectString().Contains("Known"), "inspect string shows Known renown");

            rec.wins = Renown.TopLadderMinWins;
            rec.rating = Math.Max(Renown.KnownMinRating, Rankings.Get.All.Max(r => r.rating)) + 50f; // top of the global ladder
            Renown.InvalidateCache();
            SelfTest.Check(Renown.LevelOf(hero) == 2, "top-3 global ladder pawn with 8+ wins has renown level 2");

            Renown.GrantFeared(hero);
            SelfTest.Check(Renown.LevelOf(hero) == 2, "colonist granted feared renown has level 2");
            SelfTest.Check(hero.GetInspectString().Contains("Feared"), "inspect string shows Feared renown");

            // 2. No thoughts outside combat
            SelfTest.Check(Home.dangerWatcher.DangerRating == StoryDanger.None, "home map starts with no active threat");
            SelfTest.Check(!TryGetMoodThought(ally, BS_RenownDefOf.BS_FightingBesideLegend, out _), "ally has no legend buff out of combat");
            SelfTest.Check(!TryGetMoodThought(hero, BS_RenownDefOf.BS_FightingBesideLegend, out _), "renowned pawn does not get legend buff");
            SelfTest.Check(!TryGetMoodThought(hero, BS_RenownDefOf.BS_FacingRenownedGladiator, out _), "renowned pawn does not get facing debuff");

            // 3. Spawn hostile raider group near hero and wait for active combat + situational thoughts
            Faction enemyFaction = Find.FactionManager.AllFactions
                .Where(f => f.HostileTo(Faction.OfPlayer) && f.def.humanlikeFaction && !f.Hidden && Gladiators.FighterKinds(f).Count > 0)
                .OrderByDescending(f => f.def.permanentEnemy)
                .FirstOrDefault();
            if (!SelfTest.Check(enemyFaction != null, "a hostile humanlike faction exists")) yield break;

            PawnKindDef raiderKind = Gladiators.FighterKinds(enemyFaction).OrderBy(k => k.combatPower).First();
            var raiders = new List<Pawn>();
            for (int i = 0; i < 3; i++)
            {
                if (!CellFinder.TryFindRandomCellNear(hero.Position, Home, 24,
                        c => c.Standable(Home) && !c.Fogged(Home) && c.DistanceTo(hero.Position) >= 12f, out IntVec3 cell))
                    cell = CellFinder.RandomClosewalkCellNear(hero.Position, Home, 20);
                Pawn raider = PawnGenerator.GeneratePawn(new PawnGenerationRequest(raiderKind, enemyFaction,
                    PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true, mustBeCapableOfViolence: true));
                GenSpawn.Spawn(raider, cell, Home);
                raiders.Add(raider);
            }
            bool InRange(Pawn r) => r.Spawned && !r.Dead && (Home.dangerWatcher.DangerRating == StoryDanger.High || r.Position.InHorDistOf(hero.Position, Renown.FacingRangeCells));
            LordMaker.MakeNewLord(enemyFaction, new LordJob_AssaultColony(enemyFaction, canKidnap: false, canTimeoutOrFlee: false, canSteal: false), Home, raiders);

            FastForward();
            int startTicks = Find.TickManager.TicksGame;
            int combatDeadline = startTicks + 600;
            yield return () =>
                (Home.dangerWatcher.DangerRating != StoryDanger.None
                 && TryGetMoodThought(ally, BS_RenownDefOf.BS_FightingBesideLegend, out _)
                 && raiders.Where(InRange).All(r => TryGetMoodThought(r, BS_RenownDefOf.BS_FacingRenownedGladiator, out _)))
                || Find.TickManager.TicksGame >= combatDeadline;

            SelfTest.Info($"combat check after {Find.TickManager.TicksGame - startTicks} ticks, danger={Home.dangerWatcher.DangerRating}");
            foreach (Pawn r in raiders)
            {
                bool has = TryGetMoodThought(r, BS_RenownDefOf.BS_FacingRenownedGladiator, out float rOff);
                SelfTest.Info($"raider {r.LabelShort} spawned={r.Spawned} dead={r.Dead} downed={r.Downed} dist={r.Position.DistanceTo(hero.Position):F1} mood={r.needs?.mood != null} hasThought={has} offset={rOff}");
            }

            SelfTest.Check(Home.dangerWatcher.DangerRating != StoryDanger.None, "home map has an active threat during raid");
            SelfTest.Check(TryGetMoodThought(ally, BS_RenownDefOf.BS_FightingBesideLegend, out float allyBuff) && allyBuff == 15f,
                $"ally gets +15 Fighting beside a legend (got {allyBuff})");
            // Below high danger only raiders within FacingRangeCells of the hero feel it (see ThoughtWorker_FacingRenowned).
            List<Pawn> livingRaiders = raiders.Where(InRange).ToList();
            SelfTest.Check(livingRaiders.Count > 0 && livingRaiders.All(r => TryGetMoodThought(r, BS_RenownDefOf.BS_FacingRenownedGladiator, out float debuff) && debuff == -15f),
                "hostile raiders get -15 Facing a renowned gladiator");
            SelfTest.Check(!TryGetMoodThought(hero, BS_RenownDefOf.BS_FightingBesideLegend, out _)
                && !TryGetMoodThought(hero, BS_RenownDefOf.BS_FacingRenownedGladiator, out _),
                "renowned pawn itself gets neither thought during combat");

            // 4. Clear enemies and verify thoughts deactivate once threat ends
            foreach (Pawn r in raiders)
                if (!r.Destroyed) r.Destroy();

            int peaceDeadline = Find.TickManager.TicksGame + 600;
            yield return () =>
                (Home.dangerWatcher.DangerRating == StoryDanger.None
                 && !TryGetMoodThought(ally, BS_RenownDefOf.BS_FightingBesideLegend, out _))
                || Find.TickManager.TicksGame >= peaceDeadline;

            SelfTest.Check(Home.dangerWatcher.DangerRating == StoryDanger.None, "threat clears once enemies are gone");
            SelfTest.Check(!TryGetMoodThought(ally, BS_RenownDefOf.BS_FightingBesideLegend, out _),
                "ally loses Fighting beside a legend after combat");
            SelfTest.Check(!TryGetMoodThought(hero, BS_RenownDefOf.BS_FightingBesideLegend, out _)
                && !TryGetMoodThought(hero, BS_RenownDefOf.BS_FacingRenownedGladiator, out _),
                "renowned pawn still has neither thought after combat");

            Gladiators.HealFully(hero);
            Gladiators.HealFully(ally);
            yield return Frames(5);
        }
    }
}
