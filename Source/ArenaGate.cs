using System.Collections.Generic;
using System.Linq;
using Multiplayer.API;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace BloodAndSand
{
    /// <summary>
    /// Your own arena (M5). Built at a home colony, it turns the colony's settlement into an arena host:
    /// travelling gladiators come to challenge your pawns on a colony-style pocket arena the gate picks.
    /// </summary>
    public class Building_ArenaGate : Building
    {
        private ArenaLayoutDef layout;

        public static IEnumerable<ArenaLayoutDef> Layouts =>
            DefDatabase<ArenaLayoutDef>.AllDefsListForReading.Where(l => l.style == ArenaStyle.Colony);

        public ArenaLayoutDef Layout => layout ?? Layouts.FirstOrDefault()
            ?? DefDatabase<ArenaLayoutDef>.AllDefsListForReading.FirstOrDefault(l => !l.capital);

        public static Building_ArenaGate On(Map map) =>
            map?.listerBuildings.AllBuildingsColonistOfClass<Building_ArenaGate>().FirstOrDefault();

        public WorldObjectComp_Arena Arena => WorldObjectComp_Arena.Of(Map?.Parent as Settlement);

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos()) yield return g;
            if (Faction != Faction.OfPlayer) yield break;
            WorldObjectComp_Arena arena = Arena;
            var host = new Command_Action
            {
                defaultLabel = "BS_GateHost".Translate(),
                defaultDesc = "BS_GateHostDesc".Translate(),
                icon = DefDatabase<ThingDef>.GetNamedSilentFail("MeleeWeapon_Gladius")?.uiIcon ?? BaseContent.BadTex,
                action = () => Find.WindowStack.Add(new Dialog_Arena(arena, null)),
            };
            if (arena == null || !arena.HasArena) host.Disable("BS_GateNotHome".Translate());
            else if (MapComponent_ArenaBout.Running(arena) != null) host.Disable("BS_GateBusy".Translate());
            else if (arena.Patrons == null) host.Disable("BS_GateNoPatrons".Translate());
            yield return host;
            yield return new Command_Action
            {
                defaultLabel = "BS_GateLayout".Translate(Layout?.label ?? "?"),
                defaultDesc = "BS_GateLayoutDesc".Translate(),
                icon = def.uiIcon,
                action = () => Find.WindowStack.Add(new FloatMenu(Layouts
                    .Select(l => new FloatMenuOption(l.LabelCap, () => SetLayout(this, l))).ToList())),
            };
        }

        [SyncMethod]
        public static void SetLayout(Building_ArenaGate gate, ArenaLayoutDef def)
        {
            if (gate != null && def != null && def.style == ArenaStyle.Colony) gate.layout = def;
        }

        public override string GetInspectString()
        {
            string text = base.GetInspectString();
            WorldObjectComp_Arena arena = Arena;
            if (arena == null || !arena.HasArena) return text;
            string mine = "BS_GateInspect".Translate(Layout?.label ?? "?", arena.Patrons?.Name ?? "BS_GateNoPatronsShort".Translate().ToString());
            return text.NullOrEmpty() ? mine : text + "\n" + mine;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Defs.Look(ref layout, "layout");
        }
    }
}

namespace BloodAndSand
{
    /// <summary>One arena gate per map: a colony hosts one arena.</summary>
    public class PlaceWorker_OneArenaGate : PlaceWorker
    {
        public override AcceptanceReport AllowsPlacing(BuildableDef checkingDef, IntVec3 loc, Rot4 rot, Map map, Thing thingToIgnore = null, Thing thing = null)
        {
            bool taken = Building_ArenaGate.On(map) != null
                || map.listerThings.ThingsInGroup(ThingRequestGroup.Blueprint).Concat(map.listerThings.ThingsInGroup(ThingRequestGroup.BuildingFrame))
                    .Any(t => t != thingToIgnore && t.def.entityDefToBuild == checkingDef);
            return taken ? new AcceptanceReport("BS_GateOnlyOne".Translate()) : AcceptanceReport.WasAccepted;
        }
    }
}
