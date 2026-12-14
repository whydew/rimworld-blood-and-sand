using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using RimWorld;
using Verse;

namespace BloodAndSand
{
    public static class RenownDebug
    {
        [DebugAction("Blood & Sand", "Make selected pawn renowned (level 2)", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void MakeSelectedRenowned()
        {
            List<Pawn> pawns = Find.Selector.SelectedPawns.Where(p => p.RaceProps.Humanlike && !p.Dead).ToList();
            if (pawns.Count == 0)
            {
                Messages.Message("Select a humanlike pawn first.", MessageTypeDefOf.RejectInput, false);
                return;
            }
            foreach (Pawn p in pawns)
                Renown.GrantFeared(p);
            Messages.Message($"Made {pawns.Select(p => p.LabelShortCap).ToCommaList()} renowned (level 2).", MessageTypeDefOf.NeutralEvent, false);
        }
    }
}
