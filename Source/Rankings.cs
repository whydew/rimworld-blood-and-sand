using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace BloodAndSand
{
    public enum RankScope
    {
        Settlement,
        Faction,
        Global,
    }

    /// <summary>One fighter's standing: an Elo rating plus where they have fought.</summary>
    public class ArenaRecord : IExposable
    {
        public const float StartRating = 1000f;

        public Pawn pawn;
        public string name;
        public float rating = StartRating;
        public int wins, losses;
        public List<Faction> factions = new List<Faction>();
        public List<int> settlements = new List<int>();

        public bool Alive => pawn != null && !pawn.Dead && !pawn.Discarded;

        public string Name => pawn?.LabelShortCap ?? name ?? "?";

        public ArenaRecord Note(WorldObjectComp_Arena arena, float? initialRating = null)
        {
            if (initialRating.HasValue && wins + losses == 0 && settlements.Count == 0) rating = initialRating.Value;
            if (arena == null) return this;
            if (!settlements.Contains(arena.parent.ID)) settlements.Add(arena.parent.ID);
            if (arena.Host != null && !factions.Contains(arena.Host)) factions.Add(arena.Host);
            return this;
        }

        public void ExposeData()
        {
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                if (pawn != null) name = pawn.LabelShortCap;
                // Dead and discarded pawns may not survive the save, so keep only their name.
                if (pawn != null && (pawn.Dead || pawn.Discarded)) pawn = null;
                factions.RemoveAll(f => f == null);
            }
            Scribe_References.Look(ref pawn, "pawn");
            Scribe_Values.Look(ref name, "name");
            Scribe_Values.Look(ref rating, "rating", StartRating);
            Scribe_Values.Look(ref wins, "wins");
            Scribe_Values.Look(ref losses, "losses");
            Scribe_Collections.Look(ref factions, "factions", LookMode.Reference);
            Scribe_Collections.Look(ref settlements, "settlements", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                factions ??= new List<Faction>();
                factions.RemoveAll(f => f == null);
                settlements ??= new List<int>();
            }
        }
    }

    /// <summary>The three ladders (global, faction, settlement) are views over one rating per pawn.</summary>
    public class Rankings : WorldComponent
    {
        public const float KFactor = 32f;

        private List<ArenaRecord> records = new List<ArenaRecord>();

        public Rankings(World world) : base(world) { }

        public static Rankings Get => Find.World.GetComponent<Rankings>();

        public IReadOnlyList<ArenaRecord> All => records;

        public ArenaRecord Record(Pawn p)
        {
            ArenaRecord r = records.FirstOrDefault(x => x.pawn == p);
            if (r == null)
            {
                r = new ArenaRecord { pawn = p, name = p.LabelShortCap };
                records.Add(r);
            }
            return r;
        }

        public ArenaRecord Lookup(Pawn p) => records.FirstOrDefault(x => x.pawn == p);

        /// <summary>Team Elo: each side's average rating, and every member moves by the side's change.</summary>
        public void RecordRound(WorldObjectComp_Arena arena, IEnumerable<Pawn> sideA, IEnumerable<Pawn> sideB, bool aWon)
        {
            List<ArenaRecord> a = sideA.Select(p => Record(p).Note(arena)).ToList();
            List<ArenaRecord> b = sideB.Select(p => Record(p).Note(arena)).ToList();
            if (a.Count == 0 || b.Count == 0) return;
            float ra = a.Average(r => r.rating), rb = b.Average(r => r.rating);
            float na = ra, nb = rb;
            EloUtility.Update(ref na, ref nb, EloUtility.CalculateExpectation(ra, rb), aWon ? 1f : 0f, KFactor);
            foreach (ArenaRecord r in a) { r.rating += na - ra; if (aWon) r.wins++; else r.losses++; }
            foreach (ArenaRecord r in b) { r.rating += nb - rb; if (aWon) r.losses++; else r.wins++; }
        }

        public List<ArenaRecord> Ladder(RankScope scope, WorldObjectComp_Arena arena)
        {
            IEnumerable<ArenaRecord> q = records.Where(r => r.Alive);
            if (scope == RankScope.Settlement) q = q.Where(r => r.settlements.Contains(arena.parent.ID));
            else if (scope == RankScope.Faction) q = q.Where(r => r.factions.Contains(arena.Host));
            return q.OrderByDescending(r => r.rating).ToList();
        }

        public int RankOf(Pawn p, RankScope scope, WorldObjectComp_Arena arena)
        {
            int i = Ladder(scope, arena).FindIndex(r => r.pawn == p);
            return i < 0 ? -1 : i + 1;
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref records, "records", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) records ??= new List<ArenaRecord>();
        }
    }
}
