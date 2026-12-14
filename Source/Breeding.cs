using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using LudeonTK;
using RimWorld;
using Verse;

namespace BloodAndSand
{
    [DefOf]
    public static class BS_BiotechDefOf
    {
        [MayRequireBiotech]
        public static GeneDef BS_ArenaBlood;

        static BS_BiotechDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(BS_BiotechDefOf));
    }

    /// <summary>
    /// Biotech gladiator breeding: children born to a proven gladiator (10+ arena wins) or a
    /// carrier of <see cref="BS_BiotechDefOf.BS_ArenaBlood"/> inherit the gene as an endogene.
    /// </summary>
    public static class GladiatorBreeding
    {
        public static int ProvenGladiatorMinWins = 10;
        public const float RosterGeneChance = 0.1f;

        public static bool QualifiesAsParent(Pawn parent)
        {
            if (!ModsConfig.BiotechActive || parent == null) return false;
            GeneDef gene = BS_BiotechDefOf.BS_ArenaBlood;
            if (gene != null && parent.genes != null && parent.genes.HasActiveGene(gene))
                return true;
            ArenaRecord rec = Rankings.Get?.Lookup(parent);
            return rec != null && rec.wins >= ProvenGladiatorMinWins;
        }

        public static void GiveArenaBlood(Pawn pawn)
        {
            if (!ModsConfig.BiotechActive || pawn?.genes == null) return;
            GeneDef gene = BS_BiotechDefOf.BS_ArenaBlood;
            if (gene == null || pawn.genes.HasEndogene(gene)) return;
            pawn.genes.AddGene(gene, xenogene: false);
        }
    }

    [HarmonyPatch(typeof(PregnancyUtility), nameof(PregnancyUtility.ApplyBirthOutcome))]
    public static class PregnancyUtility_ApplyBirthOutcome_Breeding
    {
        public static void Postfix(Thing __result, Pawn geneticMother, Thing birtherThing, Pawn father)
        {
            if (!ModsConfig.BiotechActive) return;
            Pawn baby = __result as Pawn ?? (__result as Corpse)?.InnerPawn;
            if (baby == null) return;
            Pawn mother = geneticMother ?? (birtherThing as Pawn);
            if (GladiatorBreeding.QualifiesAsParent(mother) || GladiatorBreeding.QualifiesAsParent(father))
                GladiatorBreeding.GiveArenaBlood(baby);
        }
    }

    public static class BreedingDebug
    {
        [DebugAction("Blood & Sand", "Give arena blood", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void GiveArenaBloodAction()
        {
            if (!ModsConfig.BiotechActive)
            {
                Messages.Message("BS_BiotechRequired".Translate(), MessageTypeDefOf.RejectInput, false);
                return;
            }
            List<Pawn> pawns = Find.Selector.SelectedPawns.Where(p => p.RaceProps.Humanlike && !p.Dead).ToList();
            if (pawns.Count == 0)
            {
                Messages.Message("BS_SelectHumanlike".Translate(), MessageTypeDefOf.RejectInput, false);
                return;
            }
            foreach (Pawn p in pawns)
                GladiatorBreeding.GiveArenaBlood(p);
            Messages.Message("BS_GivenArenaBlood".Translate(pawns.Select(p => p.LabelShortCap).ToCommaList()), MessageTypeDefOf.NeutralEvent, false);
        }
    }
}
