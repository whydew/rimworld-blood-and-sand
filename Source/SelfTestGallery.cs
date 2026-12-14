using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace BloodAndSand
{
    public static partial class SelfTestScripts
    {
        /// <summary>Not a test: screenshots of bouts in progress and of the dialogs, for the Workshop page.</summary>
        private static IEnumerable<Func<bool>> Gallery()
        {
            string[] showcase =
            {
                "BS_Arena_Tribal_SunLodge", "BS_Arena_Pirate_TheFoundry", "BS_Arena_Empire_CrownOfNoon",
                "BS_Arena_Tribal_SplitOak", "BS_Arena_Pirate_Dogleg", "BS_Arena_Empire_TheSeal",
            };
            foreach (string name in showcase)
            {
                WorldObjectComp_Arena arena = Arena(a => a.Layout?.defName == name);
                if (arena == null) { SelfTest.Info($"no arena uses {name} on this world"); continue; }
                foreach (var w in ShootBout(arena, null, name)) yield return w;
            }

            // Your own arena, at home.
            ThingDef gateDef = DefDatabase<ThingDef>.GetNamed("BS_ArenaGate");
            Map home = Home;
            if (CellFinder.TryFindRandomCellNear(home.Center, home, 30,
                    c => GenAdj.OccupiedRect(c, Rot4.North, gateDef.size).ExpandedBy(1).Cells.All(x => x.InBounds(home) && x.Standable(home) && x.GetEdifice(home) == null), out IntVec3 at))
            {
                var gate = (Building_ArenaGate)GenSpawn.Spawn(ThingMaker.MakeThing(gateDef, ThingDefOf.WoodLog), at, home);
                gate.SetFaction(Faction.OfPlayer);
                Building_ArenaGate.SetLayout(gate, DefDatabase<ArenaLayoutDef>.GetNamed("BS_Arena_Colony_NightShift"));
                WorldObjectComp_Arena mine = gate.Arena;
                mine.RefreshOffers();
                foreach (var w in ShootBout(mine, home, "BS_Arena_Colony_NightShift")) yield return w;
                gate.Destroy();
            }

            // The dialogs.
            WorldObjectComp_Arena capital = Arena(a => a.IsCapital && a.HostFriendly) ?? Arena();
            List<Pawn> pawns = FreeFighters(3);
            Caravan caravan = ArenaDebug.SendToArena(pawns, capital);
            FastForward();
            yield return () => capital.offers.Count > 0;
            Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
            var dialog = new Dialog_Arena(capital, caravan);
            var chosen = (HashSet<Pawn>)typeof(Dialog_Arena).GetField("chosen", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(dialog);
            chosen.Add(pawns[0]);
            Find.WindowStack.Add(dialog);
            foreach (var w in Shot("dialog_bouts", ui: true)) yield return w;
            dialog.showRankings = true;
            dialog.scope = RankScope.Global;
            foreach (var w in Shot("dialog_rankings", ui: true)) yield return w;
            dialog.Close();
            Map map = ArenaActions.StartBoutNow(capital.Settlement, caravan, OfferIndex(capital, BoutOffer.Make(capital, BoutFormat.Handicap, 1, 1)), pawns);
            MapComponent_ArenaBout bout = MapComponent_ArenaBout.Of(map);
            Current.Game.CurrentMap = map;
            Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
            ArenaDebug.DownAll(bout.opponents);
            yield return () => bout.stage == BoutStage.AwaitingFate;
            Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
            Find.CameraDriver.SetRootPosAndSize(bout.Center.ToVector3Shifted(), 24f);
            var fate = new Dialog_LoserFate(bout);
            Find.WindowStack.Add(fate);
            foreach (var w in Shot("dialog_fate", ui: true)) yield return w;
            foreach (PendingFate f in bout.pendingFates.ToList()) ArenaActions.ResolveFate(map, f.pawn, LoserFate.Release);
            yield return () => !Find.Maps.Contains(map);
            Return(CaravanUtility.GetCaravan(pawns[0]));
            yield return Frames(5);
        }

        /// <summary>A team bout at the arena, a few hundred ticks into the fight, framed and shot without UI.</summary>
        private static IEnumerable<Func<bool>> ShootBout(WorldObjectComp_Arena arena, Map home, string name)
        {
            List<Pawn> pawns = FreeFighters(3);
            BoutOffer offer = BoutOffer.Make(arena, arena.HostFriendly ? BoutFormat.Team : BoutFormat.Handicap, 1, 1);
            offer.deathChance = 0f;
            Map map;
            Caravan caravan = null;
            if (home != null)
            {
                map = ArenaActions.StartHomeBoutNow(home, OfferIndex(arena, offer), pawns);
            }
            else
            {
                caravan = ArenaDebug.SendToArena(pawns, arena);
                map = ArenaActions.StartBoutNow(arena.Settlement, caravan, OfferIndex(arena, offer), pawns);
            }
            if (map == null) { SelfTest.Info($"{name}: bout didn't start"); yield break; }
            MapComponent_ArenaBout bout = MapComponent_ArenaBout.Of(map);
            Current.Game.CurrentMap = map;
            FastForward();
            int start = Find.TickManager.TicksGame;
            // Until blows land on both sides, so the shot shows a fight, not a walk.
            yield return () => bout.stage != BoutStage.Fighting || Find.TickManager.TicksGame - start > 3000
                || (pawns.Any(p => p.records.GetValue(RecordDefOf.DamageDealt) > 0) && bout.opponents.Any(p => p.records.GetValue(RecordDefOf.DamageDealt) > 0));
            Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
            float size = Mathf.Max(bout.layout.Width, bout.layout.Height) * 0.42f;
            Find.CameraDriver.SetRootPosAndSize(bout.Center.ToVector3Shifted(), size);
            foreach (var w in Shot(name.Replace("BS_Arena_", "bout_"), ui: false)) yield return w;
            List<Pawn> fighting = bout.SideA.Concat(bout.opponents).Where(p => p.Spawned).ToList();
            if (fighting.Count > 0)
            {
                Vector3 mid = fighting.Aggregate(Vector3.zero, (v, p) => v + p.DrawPos) / fighting.Count;
                Find.CameraDriver.SetRootPosAndSize(mid, 11f);
                foreach (var w in Shot(name.Replace("BS_Arena_", "close_"), ui: false)) yield return w;
            }
            if (bout.stage == BoutStage.Fighting) ArenaDebug.DownAll(bout.opponents);
            Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
            yield return () => bout.stage != BoutStage.Fighting;
            foreach (PendingFate f in bout.pendingFates.ToList()) ArenaActions.ResolveFate(map, f.pawn, LoserFate.Release);
            yield return () => !Find.Maps.Contains(map);
            if (home == null) Return(pawns.Select(CaravanUtility.GetCaravan).FirstOrDefault(c => c != null));
            yield return Frames(5);
        }

        private static IEnumerable<Func<bool>> Shot(string name, bool ui)
        {
            Messages.Clear();
            Find.UIRoot.screenshotMode.Active = !ui;
            yield return Frames(20);
            ScreenshotTaker.TakeNonSteamShot("bstest_gallery_" + name);
            SelfTest.Info($"screenshot bstest_gallery_{name}.png");
            yield return Frames(10);
            Find.UIRoot.screenshotMode.Active = false;
            Messages.Clear();
        }
    }
}
