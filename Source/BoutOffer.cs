using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace BloodAndSand
{
    public enum BoutFormat
    {
        /// <summary>One of yours against one gladiator.</summary>
        Duel,
        /// <summary>Several of yours against one champion.</summary>
        Handicap,
        /// <summary>Your team, filled up with the host's fighters, against a team of gladiators.</summary>
        Team,
        /// <summary>Your pawns against wild beasts.</summary>
        Beasts,
    }

    /// <summary>A bout an arena offers: who fights, for how many rounds, and what winning pays.</summary>
    public class BoutOffer : IExposable
    {
        public BoutFormat format;
        public int rounds = 1;
        public int playerSlots = 1;
        public int opponents = 1;
        /// <summary>0 novice, 1 veteran, 2 champion.</summary>
        public int tier;
        public float deathChance;
        public int silverPerRound;
        public int goodwill;
        /// <summary>A forced fight of captives: no rewards, survivors go back to their cells.</summary>
        public bool forced;
        /// <summary>An announced grand tournament: it ends in a ceremony and stays open until <see cref="expiresTick"/>.</summary>
        public bool grand;
        public int expiresTick = -1;
        public List<Thing> rewards = new List<Thing>();

        public const int MaxTier = 2;

        public bool Expired => expiresTick >= 0 && Find.TickManager.TicksGame > expiresTick;

        public string Label => (grand ? "BS_GrandPrefix".Translate().ToString() : "") + ("BS_Format_" + format).Translate().ToString() + (rounds > 1 ? " " + "BS_RoundsSuffix".Translate(rounds).ToString() : "");

        public string TierLabel => ("BS_Tier" + tier).Translate();

        /// <summary>Opponent tier for a round: tournaments climb the ladder as they go.</summary>
        public int TierForRound(int round) => Mathf.Min(MaxTier, tier + (round - 1) * 2 / Mathf.Max(1, rounds - 1));

        public string RewardsSummary()
        {
            var parts = new List<string>();
            if (rewards.Count > 0) parts.Add(rewards.Select(t => t.LabelCap.ToString()).ToCommaList());
            parts.Add("BS_SilverPerRound".Translate(silverPerRound));
            if (goodwill > 0) parts.Add("BS_GoodwillReward".Translate(goodwill));
            return parts.ToLineList("- ");
        }

        public void DestroyRewards()
        {
            foreach (Thing t in rewards) if (!t.Destroyed) t.Destroy();
            rewards.Clear();
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref format, "format");
            Scribe_Values.Look(ref rounds, "rounds", 1);
            Scribe_Values.Look(ref playerSlots, "playerSlots", 1);
            Scribe_Values.Look(ref opponents, "opponents", 1);
            Scribe_Values.Look(ref tier, "tier");
            Scribe_Values.Look(ref deathChance, "deathChance");
            Scribe_Values.Look(ref silverPerRound, "silverPerRound");
            Scribe_Values.Look(ref goodwill, "goodwill");
            Scribe_Values.Look(ref forced, "forced");
            Scribe_Values.Look(ref grand, "grand");
            Scribe_Values.Look(ref expiresTick, "expiresTick", -1);
            Scribe_Collections.Look(ref rewards, "rewards", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) rewards ??= new List<Thing>();
        }

        public static List<BoutOffer> GenerateFor(WorldObjectComp_Arena arena)
        {
            var list = new List<BoutOffer>
            {
                Make(arena, BoutFormat.Duel, Rand.RangeInclusive(0, 1), 1),
                Make(arena, arena.HostFriendly && Rand.Bool ? BoutFormat.Team : BoutFormat.Handicap, Rand.RangeInclusive(0, 2), 1),
                Make(arena, BoutFormat.Beasts, Rand.RangeInclusive(0, 1), Rand.RangeInclusive(1, 2)),
            };
            if (arena.IsCapital) list.Add(Make(arena, BoutFormat.Duel, 1, Rand.RangeInclusive(3, 5)));
            return list;
        }

        public static BoutOffer Make(WorldObjectComp_Arena arena, BoutFormat format, int tier, int rounds)
        {
            var o = new BoutOffer { format = format, tier = tier, rounds = rounds, deathChance = arena.DeathChance };
            switch (format)
            {
                case BoutFormat.Duel: o.playerSlots = 1; o.opponents = 1; break;
                case BoutFormat.Handicap: o.playerSlots = 3; o.opponents = 1; o.tier = Mathf.Max(o.tier, 1); break;
                case BoutFormat.Team: o.playerSlots = 3; o.opponents = 3; break;
                case BoutFormat.Beasts: o.playerSlots = 2; o.opponents = 0; o.deathChance = 0f; break;
            }
            float scale = (o.tier + 1) * (arena.IsCapital ? 1.5f : 1f);
            o.silverPerRound = Mathf.RoundToInt(40f * scale);
            o.goodwill = o.rounds >= 3 ? 8 : 3;
            float value = 180f * scale * o.rounds;
            o.rewards = ThingSetMakerDefOf.Reward_ItemsStandard.root.Generate(new ThingSetMakerParams
            {
                totalMarketValueRange = new FloatRange(value * 0.7f, value),
                qualityGenerator = QualityGenerator.Reward,
                makingFaction = arena.Patrons ?? arena.Host,
                countRange = new IntRange(1, 2),
            });
            return o;
        }
    }
}
