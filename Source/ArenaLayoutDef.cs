using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace BloodAndSand
{
    public enum ArenaStyle
    {
        Tribal,
        Pirate,
        Empire,
        Colony,
    }

    /// <summary>One legend entry: what a character in <see cref="ArenaLayoutDef.rows"/> places.</summary>
    public class ArenaGlyph
    {
        public string symbol;
        public char Symbol => symbol[0];
        public TerrainDef terrain;
        public ThingDef thing;
        public ThingDef stuff;
        public Rot4 rotation = Rot4.North;
        public bool roof;
    }

    /// <summary>
    /// An arena drawn as text. Row 0 is the north edge. Reserved symbols:
    /// 'A' player-side start, 'B' opponent start, 'S' spectator spot, '_' empty (outerTerrain). Rows must not contain spaces.
    /// Reserved cells get <see cref="floorTerrain"/> ('S' gets <see cref="standTerrain"/>).
    /// </summary>
    public class ArenaLayoutDef : Def
    {
        public const char SideA = 'A', SideB = 'B', Spectator = 'S', Empty = '_';
        public const int MaxSize = 80, MinStartCells = 4;

        public ArenaStyle style;
        public bool capital;
        public float commonality = 1f;
        public TerrainDef floorTerrain;
        public TerrainDef standTerrain;
        public TerrainDef outerTerrain;
        public List<ArenaGlyph> legend = new List<ArenaGlyph>();
        public List<string> rows = new List<string>();

        public int Width => rows.Count == 0 ? 0 : rows.Max(r => r.Length);
        public int Height => rows.Count;

        /// <summary>The symbol at a map cell, with z flipped so row 0 is north.</summary>
        public char SymbolAt(int x, int z)
        {
            string row = rows[Height - 1 - z];
            return x < row.Length ? row[x] : Empty;
        }

        public ArenaGlyph Glyph(char symbol) => legend.FirstOrDefault(g => g.Symbol == symbol);

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string e in base.ConfigErrors()) yield return e;
            if (rows.Count == 0) { yield return "no rows"; yield break; }
            if (Width > MaxSize || Height > MaxSize) yield return $"larger than {MaxSize}x{MaxSize}";
            if (floorTerrain == null) yield return "floorTerrain missing";
            if (outerTerrain == null) yield return "outerTerrain missing";
            if (rows.Any(r => r.Length != rows[0].Length)) yield return "rows differ in length";
            if (rows.Any(r => r.Contains(' '))) yield return "rows contain spaces; use '_' for empty";
            string all = string.Concat(rows);
            if (all.Count(c => c == SideA) < MinStartCells) yield return $"fewer than {MinStartCells} '{SideA}' cells";
            if (all.Count(c => c == SideB) < MinStartCells) yield return $"fewer than {MinStartCells} '{SideB}' cells";
            if (all.Contains(Spectator) && standTerrain == null) yield return "'S' cells need standTerrain";
            foreach (char c in all.Distinct())
            {
                if (c == SideA || c == SideB || c == Spectator || c == Empty) continue;
                if (Glyph(c) == null) yield return $"symbol '{c}' has no legend entry";
            }
            foreach (ArenaGlyph g in legend)
            {
                if (g.symbol == null || g.symbol.Length != 1) { yield return $"legend symbol '{g.symbol}' must be one character"; continue; }
                if (g.Symbol == SideA || g.Symbol == SideB || g.Symbol == Spectator || g.Symbol == Empty)
                    yield return $"legend redefines reserved symbol '{g.symbol}'";
                if (g.terrain == null && g.thing == null) yield return $"legend '{g.symbol}' places nothing";
                if (g.thing != null && g.thing.MadeFromStuff && g.stuff == null) yield return $"legend '{g.symbol}': {g.thing.defName} needs stuff";
            }
        }
    }
}
