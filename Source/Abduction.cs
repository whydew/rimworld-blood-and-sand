using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace BloodAndSand
{
    /// <summary>
    /// Slavers from a hostile arena faction lure an isolated colonist away and drag them into arena captivity.
    /// </summary>
    public class IncidentWorker_Abduction : IncidentWorker
    {
        private const float OutdoorsIsolationRadius = 12f;

        public static IEnumerable<Pawn> AdultColonistCandidates(Map map)
        {
            if (map == null || !map.IsPlayerHome) return Enumerable.Empty<Pawn>();
            return map.mapPawns.FreeColonistsSpawned
                .Where(p => p != null && !p.Dead && !p.Downed && !p.Drafted && p.ageTracker.Adult);
        }

        public static IEnumerable<Faction> EligibleFactions(PlanetTile tile) =>
            Find.FactionManager.AllFactionsListForReading
                .Where(f => !f.IsPlayer && !f.Hidden && f.def.humanlikeFaction
                    && f.HostileTo(Faction.OfPlayer) && Captivity.ArenaOf(f, tile) != null);

        public static Pawn PickVictim(Map map)
        {
            List<Pawn> candidates = AdultColonistCandidates(map).ToList();
            if (candidates.Count == 0) return null;
            List<Pawn> others = map.mapPawns.FreeColonistsSpawned.ToList();
            return candidates.MaxBy(p => IsolationScore(p, map, others) + Rand.Range(0f, 50f));
        }

        private static float IsolationScore(Pawn p, Map map, List<Pawn> colonists)
        {
            Room room = p.GetRoom();
            bool alone = room != null && !room.PsychologicallyOutdoors
                ? !colonists.Any(o => o != p && o.GetRoom() == room)
                : !colonists.Any(o => o != p && o.Position.InHorDistOf(p.Position, OutdoorsIsolationRadius));
            return (alone ? 10000f : 0f) + p.Position.DistanceToSquared(map.Center);
        }

        public static bool CanFireOnHome(IncidentParms parms) =>
            parms.target is Map map && map.IsPlayerHome
            && AdultColonistCandidates(map).Any()
            && EligibleFactions(map.Tile).Any();

        public static bool TrySelectTarget(IncidentParms parms, out Map map, out Pawn victim, out Faction faction, out Settlement captor)
        {
            victim = null;
            faction = null;
            captor = null;
            if (parms.target is not Map targetMap || !targetMap.IsPlayerHome)
            {
                map = null;
                return false;
            }
            map = targetMap;
            victim = PickVictim(map);
            if (victim == null) return false;

            faction = parms.faction != null
                && !parms.faction.IsPlayer
                && parms.faction.def.humanlikeFaction
                && parms.faction.HostileTo(Faction.OfPlayer)
                && Captivity.ArenaOf(parms.faction, map.Tile) != null
                ? parms.faction
                : EligibleFactions(map.Tile).RandomElementWithFallback();
            if (faction == null) return false;

            captor = Captivity.ArenaOf(faction, map.Tile);
            return captor != null;
        }

        protected override bool CanFireNowSub(IncidentParms parms) => CanFireOnHome(parms);

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            if (!TrySelectTarget(parms, out _, out Pawn victim, out Faction faction, out Settlement captor)) return false;

            if (victim.Spawned) victim.DeSpawnOrDeselect();
            Captivity.Get.Take(victim, captor, sendLetter: false);
            SendStandardLetter(parms, captor, victim.Named("PAWN"), faction.Named("FACTION"), captor.Named("SETTLEMENT"));
            return true;
        }
    }

    public static class AbductionDebug
    {
        [DebugAction("Blood & Sand", "Fire abduction", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void FireAbduction()
        {
            Map map = Find.Maps.FirstOrDefault(m => m == Find.CurrentMap && m.IsPlayerHome) ?? Find.AnyPlayerHomeMap;
            IncidentDef def = DefDatabase<IncidentDef>.GetNamed("BS_Abduction");
            if (map == null || !def.Worker.TryExecute(new IncidentParms { target = map, forced = true }))
                Messages.Message("Cannot fire abduction here (need a free adult colonist and a hostile arena faction).", MessageTypeDefOf.RejectInput, false);
        }
    }
}
