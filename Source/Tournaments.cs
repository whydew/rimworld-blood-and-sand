using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace BloodAndSand
{
    /// <summary>Announces a grand tournament at a capital arena: a long series with a ceremony for the winners.</summary>
    public class IncidentWorker_GrandTournament : IncidentWorker
    {
        public const int Rounds = 5;
        public const int OpenDays = 15;

        internal static IEnumerable<WorldObjectComp_Arena> Candidates =>
            WorldObjectComp_Arena.All.Where(a => a.IsCapital && !a.offers.Any(o => o.grand));

        protected override bool CanFireNowSub(IncidentParms parms) => Candidates.Any();

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            WorldObjectComp_Arena arena = Candidates.RandomElementWithFallback();
            if (arena == null) return false;
            BoutOffer offer = Announce(arena);
            SendStandardLetter(def.letterLabel, def.letterText, def.letterDef, parms, arena.Settlement,
                arena.Settlement.Named("SETTLEMENT"), arena.Host.Named("FACTION"), offer.Label.Named("FORMAT"), OpenDays.Named("DAYS"));
            return true;
        }

        public static BoutOffer Announce(WorldObjectComp_Arena arena)
        {
            BoutOffer offer = BoutOffer.Make(arena, arena.HostFriendly && Rand.Bool ? BoutFormat.Team : BoutFormat.Duel, 1, Rounds);
            offer.grand = true;
            offer.goodwill = 15;
            offer.expiresTick = Find.TickManager.TicksGame + OpenDays * GenDate.TicksPerDay;
            arena.offers.Insert(0, offer);
            return offer;
        }
    }

    /// <summary>The winner's ceremony of a grand tournament.</summary>
    public static class Ceremony
    {
        public enum Gift { Spouse, Slave, Artwork }

        /// <summary>Every surviving fighter is honored and offered one gift by the host. Joining pawns and items go home with them.</summary>
        public static string Hold(Settlement host, IEnumerable<Pawn> champions, List<Pawn> joiners, List<Thing> items)
        {
            var lines = new List<string>();
            foreach (Pawn p in champions.Where(p => !p.Dead))
            {
                p.needs?.mood?.thoughts?.memories?.TryGainMemory(BS_DefOf.BS_TournamentChampion);
                Gift gift = PickGift(p);
                switch (gift)
                {
                    case Gift.Spouse:
                        Pawn spouse = Gladiators.GenerateFighter(host.Faction);
                        if (spouse == null) goto case Gift.Artwork;
                        spouse.SetFaction(Faction.OfPlayer);
                        p.relations.AddDirectRelation(PawnRelationDefOf.Spouse, spouse);
                        joiners.Add(spouse);
                        lines.Add("BS_GiftSpouse".Translate(p.LabelShort, spouse.LabelShort));
                        break;
                    case Gift.Slave:
                        Pawn slave = Gladiators.GenerateFighter(host.Faction);
                        if (slave == null) goto case Gift.Artwork;
                        slave.guest.SetGuestStatus(Faction.OfPlayer, ModsConfig.IdeologyActive ? GuestStatus.Slave : GuestStatus.Prisoner);
                        joiners.Add(slave);
                        lines.Add("BS_GiftSlave".Translate(p.LabelShort, slave.LabelShort));
                        break;
                    case Gift.Artwork:
                        Thing art = ThingMaker.MakeThing(ThingDef.Named("SculptureSmall"), ThingDefOf.BlocksGranite);
                        art.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Masterwork, ArtGenerationContext.Outsider);
                        items.Add(art.TryMakeMinified());
                        lines.Add("BS_GiftArtwork".Translate(p.LabelShort));
                        break;
                }
            }
            return lines.ToLineList("- ");
        }

        private static Gift PickGift(Pawn p)
        {
            bool canMarry = p.relations != null && !p.relations.DirectRelations.Any(r => r.def == PawnRelationDefOf.Spouse);
            var options = new List<Gift> { Gift.Slave, Gift.Artwork };
            if (canMarry) options.Add(Gift.Spouse);
            return options.RandomElement();
        }
    }
}
