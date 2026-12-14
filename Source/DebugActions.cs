using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace BloodAndSand
{
    public static class ArenaDebug
    {
        public static WorldObjectComp_Arena NearestArena(PlanetTile from) =>
            WorldObjectComp_Arena.All.OrderBy(a => Find.WorldGrid.ApproxDistanceInTiles(from, a.parent.Tile)).FirstOrDefault();

        /// <summary>Despawns the pawns from their map and forms them into a caravan standing at the arena.</summary>
        public static Caravan SendToArena(IEnumerable<Pawn> pawns, WorldObjectComp_Arena arena)
        {
            List<Pawn> list = pawns.ToList();
            foreach (Pawn p in list) if (p.Spawned) p.DeSpawn();
            return CaravanMaker.MakeCaravan(list, Faction.OfPlayer, arena.parent.Tile, addToWorldPawnsIfNotAlready: true);
        }

        public static MapComponent_ArenaBout CurrentBout => MapComponent_ArenaBout.Of(Find.CurrentMap);

        public static void DownAll(IEnumerable<Pawn> pawns)
        {
            foreach (Pawn p in pawns.Where(p => p.Spawned && !p.Dead && !p.Downed).ToList())
                HealthUtility.DamageUntilDowned(p, allowBleedingWounds: false);
        }

        [DebugAction("Blood & Sand", "Send colonists to nearest arena", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void SendColonists()
        {
            Map map = Find.CurrentMap;
            List<Pawn> pawns = Find.Selector.SelectedPawns.Where(p => p.IsColonist).ToList();
            if (pawns.Count == 0) pawns = map.mapPawns.FreeColonistsSpawned.Where(ArenaActions.CanFight).Take(3).ToList();
            WorldObjectComp_Arena arena = NearestArena(map.Tile);
            if (arena == null || pawns.Count == 0)
            {
                Messages.Message("No arena or no colonists.", MessageTypeDefOf.RejectInput, false);
                return;
            }
            Caravan caravan = SendToArena(pawns, arena);
            CameraJumper.TryJumpAndSelect(caravan);
            Find.WindowStack.Add(new Dialog_Arena(arena, caravan));
        }

        [DebugAction("Blood & Sand", "Win current round", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void WinRound() => DownAll(CurrentBout?.opponents ?? new List<Pawn>());

        [DebugAction("Blood & Sand", "Lose current round", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void LoseRound() => DownAll(CurrentBout?.SideA ?? Enumerable.Empty<Pawn>());

        [DebugAction("Blood & Sand", "Refresh all arena offers", allowedGameStates = AllowedGameStates.Playing)]
        private static void RefreshOffers()
        {
            foreach (WorldObjectComp_Arena a in WorldObjectComp_Arena.All) a.RefreshOffers();
        }

        [DebugAction("Blood & Sand", "Log arenas", allowedGameStates = AllowedGameStates.Playing)]
        private static void LogArenas()
        {
            foreach (WorldObjectComp_Arena a in WorldObjectComp_Arena.All)
                Log.Message($"[Blood & Sand] {a.Settlement.Label} ({a.Host.Name}): {a.Style} {(a.IsCapital ? "capital " : "")}{a.Layout?.defName}");
        }
    }
}
