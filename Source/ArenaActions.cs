using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Multiplayer.API;
using Verse;

namespace BloodAndSand
{
    /// <summary>
    /// Every game-state change the UI makes goes through here, so each method can be synced
    /// for Multiplayer as one call. Arguments are plain game objects with built-in sync workers.
    /// </summary>
    public static class ArenaActions
    {
        public static bool CanFight(Pawn p) =>
            p.IsColonist && !p.Downed && !p.Dead && !p.WorkTagIsDisabled(WorkTags.Violent) && !p.InMentalState;

        /// <summary>True on the client whose player clicked, so camera moves don't yank everyone's view.</summary>
        private static bool LocalPlayerActed => !MP.IsInMultiplayer || MP.IsExecutingSyncCommandIssuedBySelf;

        [SyncMethod(cancelIfAnyArgNull = true)]
        public static void StartBout(Settlement settlement, Caravan caravan, int offerIndex, List<Pawn> chosen)
        {
            Map map = StartBoutNow(settlement, caravan, offerIndex, chosen);
            if (map == null || !LocalPlayerActed) return;
            Current.Game.CurrentMap = map;
            CameraJumper.TryJump(MapComponent_ArenaBout.Of(map).Center, map);
        }

        /// <summary>Takes the chosen pawns out of the caravan and starts the bout on a new arena map.</summary>
        public static Map StartBoutNow(Settlement settlement, Caravan caravan, int offerIndex, List<Pawn> chosen)
        {
            WorldObjectComp_Arena arena = WorldObjectComp_Arena.Of(settlement);
            if (arena == null || !arena.HasArena || MapComponent_ArenaBout.Running(arena) != null) return null;
            if (offerIndex < 0 || offerIndex >= arena.offers.Count) return null;
            BoutOffer offer = arena.offers[offerIndex];
            chosen = chosen.Where(p => p != null && caravan.ContainsPawn(p) && CanFight(p)).Distinct().Take(offer.playerSlots).ToList();
            if (chosen.Count == 0) return null;
            arena.offers.RemoveAt(offerIndex);
            arena.Roster();

            foreach (Pawn p in chosen)
            {
                List<Pawn> others = caravan.PawnsListForReading.Where(o => !chosen.Contains(o)).ToList();
                if (others.Count > 0) CaravanInventoryUtility.MoveAllInventoryToSomeoneElse(p, others);
                caravan.RemovePawn(p);
            }
            var held = new List<Pawn>();
            if (!caravan.PawnsListForReading.Any(p => CaravanUtility.IsOwner(p, Faction.OfPlayer)))
            {
                held.AddRange(caravan.PawnsListForReading);
                caravan.RemoveAllPawns();
                caravan.Destroy();
                caravan = null;
            }

            Map map = ArenaMap.Generate(arena.Layout);
            MapComponent_ArenaBout bout = MapComponent_ArenaBout.Of(map);
            bout.held = held;
            bout.Begin(settlement, caravan, offer, chosen);
            return map;
        }

        [SyncMethod(cancelIfAnyArgNull = true)]
        public static void ResolveFate(Map map, Pawn loser, LoserFate fate)
        {
            MapComponent_ArenaBout.Of(map)?.ResolveFate(loser, fate);
        }
    }
}
