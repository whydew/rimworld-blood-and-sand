using RimWorld;
using RimWorld.Planet;
using Verse;

namespace BloodAndSand
{
    /// <summary>Builds an arena pocket map from an <see cref="ArenaLayoutDef"/>.</summary>
    public static class ArenaMap
    {
        public const int Margin = 3;

        /// <summary>The layout the next generated arena map uses; read by <see cref="GenStep_ArenaLayout"/>.</summary>
        private static ArenaLayoutDef pending;

        public static ArenaLayoutDef Pending => pending;

        public static Map Generate(ArenaLayoutDef layout)
        {
            pending = layout;
            try
            {
                var size = new IntVec3(layout.Width + Margin * 2, 1, layout.Height + Margin * 2);
                return PocketMapUtility.GeneratePocketMap(size, BS_DefOf.BS_ArenaMap, null, null);
            }
            finally { pending = null; }
        }
    }

    public class GenStep_ArenaLayout : GenStep
    {
        public override int SeedPart => 0x0A2E7A;

        public override void Generate(Map map, GenStepParams parms)
        {
            ArenaLayoutDef layout = ArenaMap.Pending;
            if (layout == null)
            {
                Log.Error("[Blood & Sand] arena map generated without a layout");
                return;
            }
            var origin = new IntVec3((map.Size.x - layout.Width) / 2, 0, (map.Size.z - layout.Height) / 2);
            MapComponent_ArenaBout bout = MapComponent_ArenaBout.Of(map);
            bout.layout = layout;
            bout.origin = origin;
            foreach (IntVec3 c in map.AllCells) map.terrainGrid.SetTerrain(c, layout.outerTerrain);
            for (int x = 0; x < layout.Width; x++)
            {
                for (int z = 0; z < layout.Height; z++)
                {
                    IntVec3 c = origin + new IntVec3(x, 0, z);
                    char symbol = layout.SymbolAt(x, z);
                    switch (symbol)
                    {
                        case ArenaLayoutDef.Empty:
                            continue;
                        case ArenaLayoutDef.SideA:
                        case ArenaLayoutDef.SideB:
                            map.terrainGrid.SetTerrain(c, layout.floorTerrain);
                            continue;
                        case ArenaLayoutDef.Spectator:
                            map.terrainGrid.SetTerrain(c, layout.standTerrain);
                            ArenaAudience.PlaceSeat(map, c, layout.style);
                            continue;
                    }
                    ArenaGlyph glyph = layout.Glyph(symbol);
                    map.terrainGrid.SetTerrain(c, glyph.terrain ?? layout.floorTerrain);
                    if (glyph.roof) map.roofGrid.SetRoof(c, RoofDefOf.RoofConstructed);
                    if (glyph.thing != null)
                        GenSpawn.Spawn(ThingMaker.MakeThing(glyph.thing, glyph.stuff), c, map, glyph.rotation);
                }
            }
        }
    }
}
