using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace BloodAndSand
{
    public static partial class SelfTestScripts
    {
        private static IEnumerable<Func<bool>> BreedingScript()
        {
            if (!ModsConfig.BiotechActive)
            {
                SelfTest.Info("Biotech not active; skipping breeding self-test");
                yield break;
            }

            GeneDef gene = BS_BiotechDefOf.BS_ArenaBlood;
            if (!SelfTest.Check(gene != null, "BS_ArenaBlood gene def exists when Biotech is active")) yield break;
            SelfTest.Check(!gene.canGenerateInGeneSet && !new GeneSet().CanAddGeneDuringGeneration(gene),
                "BS_ArenaBlood is excluded from genepack generation");

            Pawn SpawnPlainAdult(Gender gender)
            {
                Pawn p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(
                    PawnKindDefOf.Colonist, Faction.OfPlayer, PawnGenerationContext.PlayerStarter,
                    forceGenerateNewPawn: true, fixedBiologicalAge: 25f, fixedGender: gender,
                    forcedXenotype: XenotypeDefOf.Baseliner));
                GenSpawn.Spawn(p, CellFinder.RandomClosewalkCellNear(Home.Center, Home, 10), Home);
                return p;
            }

            var worker = (RitualOutcomeEffectWorker_ChildBirth)RitualOutcomeEffectDefOf.ChildBirth.GetInstance();
            RitualOutcomePossibility outcome = worker.def.BestOutcome;

            Pawn mother = SpawnPlainAdult(Gender.Female);
            Pawn father = SpawnPlainAdult(Gender.Male);

            Pawn plainBaby = PregnancyUtility.ApplyBirthOutcome(
                outcome, 1f, null, null, mother, mother, father, preventLetter: true) as Pawn;
            SelfTest.Check(plainBaby != null && !plainBaby.genes.HasActiveGene(gene),
                "baby of two plain parents does not get BS_ArenaBlood");

            Rankings.Get.Record(father).wins = GladiatorBreeding.ProvenGladiatorMinWins;
            Pawn rankedBaby = PregnancyUtility.ApplyBirthOutcome(
                outcome, 1f, null, null, mother, mother, father, preventLetter: true) as Pawn;
            SelfTest.Check(rankedBaby != null && rankedBaby.genes.HasEndogene(gene) && rankedBaby.genes.HasActiveGene(gene),
                "baby of proven gladiator parent (10 wins) inherits BS_ArenaBlood as an endogene");

            Pawn mother2 = SpawnPlainAdult(Gender.Female);
            Pawn father2 = SpawnPlainAdult(Gender.Male);
            GladiatorBreeding.GiveArenaBlood(mother2);
            Pawn geneBaby = PregnancyUtility.ApplyBirthOutcome(
                outcome, 1f, null, null, mother2, mother2, father2, preventLetter: true) as Pawn;
            SelfTest.Check(geneBaby != null && geneBaby.genes.HasEndogene(gene) && geneBaby.genes.HasActiveGene(gene),
                "baby of parent carrying BS_ArenaBlood inherits it as an endogene");

            foreach (Pawn p in new[] { plainBaby, rankedBaby, geneBaby, mother, father, mother2, father2 })
                if (p != null && !p.Destroyed) p.Destroy(DestroyMode.Vanish);

            yield return Frames(2);
        }
    }
}
