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

        /// <summary>Your own arena: the chosen colonists step through the gate on the home map.</summary>
        [SyncMethod(cancelIfAnyArgNull = true)]
        public static void StartHomeBout(Map home, int offerIndex, List<Pawn> chosen)
        {
            Map map = StartHomeBoutNow(home, offerIndex, chosen);
            if (map == null || !LocalPlayerActed) return;
            Current.Game.CurrentMap = map;
            CameraJumper.TryJump(MapComponent_ArenaBout.Of(map).Center, map);
        }

        public static Map StartHomeBoutNow(Map home, int offerIndex, List<Pawn> chosen)
        {
            WorldObjectComp_Arena arena = WorldObjectComp_Arena.Of(home.Parent as Settlement);
            if (arena == null || !arena.IsPlayerArena || !TryTakeOffer(arena, offerIndex, out BoutOffer offer)) return null;
            chosen = chosen.Where(p => p != null && p.Spawned && p.Map == home && CanFight(p)).Distinct().Take(offer.playerSlots).ToList();
            if (chosen.Count == 0) { arena.offers.Insert(offerIndex, offer); return null; }
            foreach (Pawn p in chosen) p.DeSpawn();
            Map map = ArenaMap.Generate(arena.Layout);
            MapComponent_ArenaBout.Of(map).Begin(arena.Settlement, null, offer, chosen);
            return map;
        }

        private static bool TryTakeOffer(WorldObjectComp_Arena arena, int offerIndex, out BoutOffer offer)
        {
            offer = null;
            if (!arena.HasArena || MapComponent_ArenaBout.Running(arena) != null) return false;
            if (offerIndex < 0 || offerIndex >= arena.offers.Count) return false;
            offer = arena.offers[offerIndex];
            arena.offers.RemoveAt(offerIndex);
            arena.Roster();
            return true;
        }

        /// <summary>Takes the chosen pawns out of the caravan and starts the bout on a new arena map.</summary>
        public static Map StartBoutNow(Settlement settlement, Caravan caravan, int offerIndex, List<Pawn> chosen)
        {
            WorldObjectComp_Arena arena = WorldObjectComp_Arena.Of(settlement);
            if (arena == null || arena.IsPlayerArena) return null;
            if (offerIndex < 0 || offerIndex >= arena.offers.Count) return null;
            int slots = arena.offers[offerIndex].playerSlots;
            chosen = chosen.Where(p => p != null && caravan.ContainsPawn(p) && CanFight(p)).Distinct().Take(slots).ToList();
            if (chosen.Count == 0 || !TryTakeOffer(arena, offerIndex, out BoutOffer offer)) return null;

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
