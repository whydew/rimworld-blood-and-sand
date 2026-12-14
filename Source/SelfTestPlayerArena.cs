using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace BloodAndSand
{
    public static partial class SelfTestScripts
    {
        /// <summary>M5: an arena gate at home hosts bouts; fighters come back out at the gate.</summary>
        private static IEnumerable<Func<bool>> PlayerArenaScript()
        {
            ThingDef def = DefDatabase<ThingDef>.GetNamed("BS_ArenaGate");
            Map home = Home;
            var arena = WorldObjectComp_Arena.Of(home.Parent as Settlement);
            if (!SelfTest.Check(arena != null && !arena.HasArena, "the home settlement has no arena before a gate is built")) yield break;
            if (!CellFinder.TryFindRandomCellNear(home.Center, home, 30,
                    c => GenAdj.OccupiedRect(c, Rot4.North, def.size).ExpandedBy(1).Cells.All(x => x.InBounds(home) && x.Standable(home) && x.GetEdifice(home) == null),
                    out IntVec3 at))
            {
                SelfTest.Check(false, "found room for the gate");
                yield break;
            }
            var gate = (Building_ArenaGate)GenSpawn.Spawn(ThingMaker.MakeThing(def, ThingDefOf.WoodLog), at, home);
            gate.SetFaction(Faction.OfPlayer);
            SelfTest.Check(arena.HasArena && arena.IsPlayerArena && arena.Layout != null, $"the gate makes the colony an arena ({arena.Layout?.defName})");
            SelfTest.Check(!def.PlaceWorkers.First().AllowsPlacing(def, home.Center, Rot4.North, home).Accepted, "a second gate can't be placed");
            SelfTest.Check(arena.Patrons != null && !arena.Patrons.IsPlayer, $"a friendly faction sends fighters and a crowd ({arena.Patrons?.Name})");
            ArenaLayoutDef other = Building_ArenaGate.Layouts.FirstOrDefault(l => l != gate.Layout);
            if (other != null)
            {
                Building_ArenaGate.SetLayout(gate, other);
                SelfTest.Check(gate.Layout == other, "the gate's ring can be changed");
            }
            FastForward();
            yield return () => arena.offers.Count > 0;
            SelfTest.Check(arena.offers.All(o => o.format != BoutFormat.Team), "your own arena offers no team bouts");
            SelfTest.Check(arena.Roster().Count > 0 && arena.roster.All(p => p.Faction == GameComponent_BloodAndSand.Gladiators), "travelling gladiators fill the roster");

            Find.WindowStack.Add(new Dialog_Arena(arena, null));
            yield return Frames(5);
            SelfTest.Check(Find.WindowStack.IsOpen<Dialog_Arena>(), "the arena dialog opens from the gate");
            Find.WindowStack.TryRemove(typeof(Dialog_Arena));

            Pawn fighter = FreeFighters(1)[0];
            int colonists = home.mapPawns.FreeColonistsSpawnedCount;
            int Silver() => home.listerThings.ThingsOfDef(ThingDefOf.Silver).Sum(t => t.stackCount);
            int silverBefore = Silver();
            BoutOffer offer = BoutOffer.Make(arena, BoutFormat.Duel, 0, 1);
            int pay = offer.silverPerRound;
            Map map = ArenaActions.StartHomeBoutNow(home, OfferIndex(arena, offer), new List<Pawn> { fighter });
            if (!SelfTest.Check(map != null, "a home bout starts")) yield break;
            MapComponent_ArenaBout bout = MapComponent_ArenaBout.Of(map);
            SelfTest.Check(fighter.Map == map && home.mapPawns.FreeColonistsSpawnedCount == colonists - 1, "the fighter stepped through the gate");
            SelfTest.Check(bout.spectators.All(p => p.Faction == arena.Patrons), $"the crowd is from the patrons, not new colonists ({bout.spectators.Count})");
            foreach (var step in WinRounds(map, bout, 1)) yield return step;
            yield return () => !Find.Maps.Contains(map);
            SelfTest.Check(fighter.Spawned && fighter.Map == home && fighter.Position.InHorDistOf(gate.InteractionCell, 8f), "the winner walks back out at the gate");
            SelfTest.Check(Silver() - silverBefore >= pay, $"the crowd paid {Silver() - silverBefore} silver (expected {pay})");

            offer = BoutOffer.Make(arena, BoutFormat.Duel, 0, 1);
            offer.deathChance = 1f;
            map = ArenaActions.StartHomeBoutNow(home, OfferIndex(arena, offer), new List<Pawn> { fighter });
            bout = MapComponent_ArenaBout.Of(map);
            yield return () => bout.stage == BoutStage.Fighting;
            ArenaDebug.DownAll(bout.SideA);
            yield return () => !Find.Maps.Contains(map);
            SelfTest.Check(!fighter.Dead && fighter.Map == home, "at your own arena nobody executes your loser");

            gate.Destroy();
            SelfTest.Check(!arena.HasArena, "without the gate the colony is no arena");
            yield return Frames(5);
        }
    }
}
