using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace BloodAndSand
{
    public class WorldObjectCompProperties_Arena : WorldObjectCompProperties
    {
        public WorldObjectCompProperties_Arena() => compClass = typeof(WorldObjectComp_Arena);
    }

    /// <summary>
    /// The arena of one settlement: whether it has one, its layout, its resident gladiators and
    /// its current bout offers. Presence, style and layout are derived from the settlement, not stored.
    /// </summary>
    public class WorldObjectComp_Arena : WorldObjectComp
    {
        public const int RosterSize = 8;
        public const float ArenaChance = 0.5f;
        public const int OfferRefreshTicks = GenDate.TicksPerDay * 5;

        public List<Pawn> roster = new List<Pawn>();
        /// <summary>Host fighters who team up with your pawns; see <see cref="Allies"/>.</summary>
        public List<Pawn> allies = new List<Pawn>();
        public List<BoutOffer> offers = new List<BoutOffer>();
        public int offersTick = -1;

        public Settlement Settlement => (Settlement)parent;
        public Faction Host => parent.Faction;

        public ArenaStyle? Style => StyleFor(Host);

        /// <summary>A hostile host still lets you fight, but its fighters won't stand beside yours. Your own arena lends no one.</summary>
        public bool HostFriendly => Host != null && !Host.IsPlayer && !Host.HostileTo(Faction.OfPlayer);

        /// <summary>Your own arena: a home settlement with an arena gate built on its map (M5).</summary>
        public bool IsPlayerArena => Host != null && Host.IsPlayer;

        public Building_ArenaGate Gate => IsPlayerArena ? Building_ArenaGate.On(Settlement.Map) : null;

        /// <summary>
        /// Where fighters and the crowd come from. At a faction arena it's the host itself; at your own
        /// arena, travelling fighters and spectators from the first friendly humanlike faction (null if none).
        /// </summary>
        public Faction Patrons => IsPlayerArena
            ? Find.FactionManager.AllFactionsListForReading
                .Where(f => !f.IsPlayer && !f.Hidden && !f.defeated && f.def.humanlikeFaction && !f.HostileTo(Faction.OfPlayer) && Gladiators.FighterKinds(f).Count > 0)
                .OrderBy(f => f.loadID).FirstOrDefault()
            : Host;

        // Capital status scans every settlement, so it is cached for a while; settlements change rarely.
        private bool capitalCache;
        private int capitalCacheTick = -1;
        private const int CapitalCacheTicks = GenDate.TicksPerDay;

        public bool IsCapital
        {
            get
            {
                int now = Find.TickManager.TicksGame;
                if (capitalCacheTick < 0 || now - capitalCacheTick > CapitalCacheTicks || now < capitalCacheTick)
                {
                    capitalCache = Host != null && !Host.IsPlayer && Find.WorldObjects.Settlements.Where(s => s.Faction == Host).OrderBy(s => s.ID).First() == Settlement;
                    capitalCacheTick = now;
                }
                return capitalCache;
            }
        }

        public bool HasArena => IsPlayerArena
            ? Gate != null
            : Style != null && (Rand.ChanceSeeded(ArenaChance, Seed(0x5A17)) || IsCapital);

        public ArenaLayoutDef Layout
        {
            get
            {
                if (IsPlayerArena) return Gate?.Layout;
                if (Style == null) return null;
                ArenaStyle style = Style.Value;
                bool capital = IsCapital;
                List<ArenaLayoutDef> fits = DefDatabase<ArenaLayoutDef>.AllDefsListForReading
                    .Where(l => l.style == style && l.capital == capital).ToList();
                if (fits.Count == 0) fits = DefDatabase<ArenaLayoutDef>.AllDefsListForReading.Where(l => l.style == style).ToList();
                if (fits.Count == 0) return null;
                Rand.PushState(Seed(0x1A70));
                try { return fits.RandomElementByWeight(l => l.commonality); }
                finally { Rand.PopState(); }
            }
        }

        /// <summary>The chance a loser dies at this arena when the host is asked.</summary>
        public float DeathChance => Style switch
        {
            ArenaStyle.Pirate => 0.5f,
            ArenaStyle.Tribal => 0.25f,
            _ => 0.1f,
        };

        private int Seed(int salt) => Gen.HashCombineInt(Gen.HashCombineInt(parent.ID, Find.World.info.Seed), salt);

        public static ArenaStyle? StyleFor(Faction f)
        {
            if (f == null || f.IsPlayer || f.Hidden || !f.def.humanlikeFaction) return null;
            if (f.def.categoryTag == "Empire") return ArenaStyle.Empire;
            if (f.def.categoryTag == "Tribal") return ArenaStyle.Tribal;
            if (f.def.permanentEnemy) return ArenaStyle.Pirate;
            return null;
        }

        public static WorldObjectComp_Arena Of(Settlement s) => s?.GetComponent<WorldObjectComp_Arena>();

        public static IEnumerable<WorldObjectComp_Arena> All =>
            Find.WorldObjects.Settlements.Select(Of).Where(c => c != null && c.HasArena);

        public bool OffersStale => offersTick < 0 || Find.TickManager.TicksGame - offersTick > OfferRefreshTicks || offers.Count == 0;

        /// <summary>Read-only for the UI; offers are generated in the world tick so every Multiplayer client rolls the same ones.</summary>
        public List<BoutOffer> CurrentOffers() => offers;

        public override void CompTickInterval(int delta)
        {
            if (offers.Any(o => o.Expired)) RefreshOffers();
            if (OffersStale && HasArena && MapComponent_ArenaBout.Running(this) == null) RefreshOffers();
        }

        public void RefreshOffers()
        {
            List<BoutOffer> keep = offers.Where(o => o.grand && !o.Expired).ToList();
            foreach (BoutOffer o in offers.Except(keep)) o.DestroyRewards();
            offers = keep.Concat(BoutOffer.GenerateFor(this)).ToList();
            offersTick = Find.TickManager.TicksGame;
        }

        /// <summary>Drops dead or lost gladiators and recruits new ones up to <see cref="RosterSize"/>.</summary>
        public List<Pawn> Roster()
        {
            roster.RemoveAll(p => p == null || p.Dead || p.Discarded || p.Faction != GameComponent_BloodAndSand.Gladiators);
            while (roster.Count < RosterSize)
            {
                Pawn p = Gladiators.Generate(this);
                if (p == null) break;
                roster.Add(p);
            }
            return roster;
        }

        public override IEnumerable<Gizmo> GetCaravanGizmos(Caravan caravan)
        {
            if (IsPlayerArena || !HasArena || MapComponent_ArenaBout.Running(this) != null) yield break;
            yield return new Command_Action
            {
                defaultLabel = "BS_ArenaGizmo".Translate(),
                defaultDesc = "BS_ArenaGizmoDesc".Translate(Settlement.Label),
                icon = DefDatabase<ThingDef>.GetNamedSilentFail("MeleeWeapon_Gladius")?.uiIcon ?? BaseContent.BadTex,
                action = () => Find.WindowStack.Add(new Dialog_Arena(this, caravan)),
            };
        }

        public override string CompInspectStringExtra()
        {
            if (!HasArena) return null;
            string text = "BS_InspectArena".Translate(Layout?.label ?? "?", IsCapital ? "BS_Capital".Translate() : TaggedString.Empty);
            List<Captive> held = Captivity.Get.At(Settlement).ToList();
            if (held.Count > 0)
                text += "\n" + "BS_InspectCaptives".Translate(held.Select(c => $"{c.pawn.LabelShort} ({c.wins}/{c.winsNeeded})").ToCommaList());
            return text;
        }

        public override void PostExposeData()
        {
            if (Scribe.mode == LoadSaveMode.Saving) roster.RemoveAll(p => p == null || p.Discarded);
            Scribe_Collections.Look(ref roster, "bsRoster", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.Saving) allies.RemoveAll(p => p == null || p.Discarded);
            Scribe_Collections.Look(ref allies, "bsAllies", LookMode.Reference);
            Scribe_Collections.Look(ref offers, "bsOffers", LookMode.Deep);
            Scribe_Values.Look(ref offersTick, "bsOffersTick", -1);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                roster ??= new List<Pawn>();
                allies ??= new List<Pawn>();
                allies.RemoveAll(p => p == null);
                roster.RemoveAll(p => p == null);
                offers ??= new List<BoutOffer>();
            }
        }
    }

    /// <summary>Making resident gladiators and the host's AI teammates.</summary>
    public static class Gladiators
    {
        public static List<PawnKindDef> FighterKinds(Faction f) =>
            f?.def.pawnGroupMakers?
                .Where(m => m.kindDef == PawnGroupKindDefOf.Combat)
                .SelectMany(m => m.options)
                .Select(o => o.kind)
                .Where(k => k.RaceProps.Humanlike)
                .Distinct()
                .ToList() ?? new List<PawnKindDef>();

        public static Pawn GenerateFighter(Faction host)
        {
            List<PawnKindDef> kinds = FighterKinds(host);
            if (kinds.Count == 0) return null;
            PawnKindDef kind = kinds.RandomElementByWeight(k => 1f / Mathf.Max(30f, k.combatPower));
            return PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, host, PawnGenerationContext.NonPlayer,
                forceGenerateNewPawn: true, mustBeCapableOfViolence: true));
        }

        /// <summary>A new resident gladiator: a fighter of the host, owned by the arena.</summary>
        public static Pawn Generate(WorldObjectComp_Arena arena)
        {
            Faction source = arena.Patrons ?? Find.FactionManager.AllFactionsListForReading
                .FirstOrDefault(f => !f.IsPlayer && f.def.humanlikeFaction && FighterKinds(f).Count > 0);
            if (source == null) return null;
            Pawn p = GenerateFighter(source);
            if (p == null) return null;
            p.SetFaction(GameComponent_BloodAndSand.Gladiators);
            Find.WorldPawns.PassToWorld(p, PawnDiscardDecideMode.KeepForever);
            Rankings.Get.Record(p).Note(arena, initialRating: 800f + p.kindDef.combatPower * 2.5f);
            if (ModsConfig.BiotechActive && Rand.Chance(GladiatorBreeding.RosterGeneChance))
                GladiatorBreeding.GiveArenaBlood(p);
            return p;
        }

        /// <summary>Full heal used between rounds and when a gladiator goes back to the roster.</summary>
        public static void HealFully(Pawn p)
        {
            if (p == null || p.Dead) return;
            HealthUtility.HealNonPermanentInjuriesAndRestoreLegs(p);
            Hediff blood = p.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.BloodLoss);
            if (blood != null) p.health.RemoveHediff(blood);
        }

        /// <summary>The host's doctors: tend every tendable condition at once.</summary>
        public static void TendAll(Pawn p)
        {
            if (p == null || p.Dead) return;
            foreach (Hediff h in p.health.hediffSet.hediffs.Where(h => h.TendableNow()).ToList())
                h.Tended(0.85f, 1f);
        }
    }
}
