using System.Collections.Generic;
using HarmonyLib;
using Multiplayer.API;
using RimWorld;
using Verse;
using Verse.AI;

namespace BloodAndSand
{
    [StaticConstructorOnStartup]
    public static class BloodAndSandMod
    {
        static BloodAndSandMod()
        {
            new Harmony("matt.bloodandsand").PatchAll();
            if (MP.enabled) MP.RegisterAll();
        }
    }

    [DefOf]
    public static class BS_DefOf
    {
        public static FactionDef BS_Gladiators;
        public static MapGeneratorDef BS_ArenaMap;
        public static DutyDef BS_ArenaFight;
        public static JobDef BS_WatchBout;
        public static HistoryEventDef BS_ArenaVictory;
        public static HistoryEventDef BS_DefiedHost;
        public static HistoryEventDef BS_FoughtInArena;
        public static ThoughtDef BS_TournamentChampion;
        public static ThoughtDef BS_FoughtSideBySide;

        static BS_DefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(BS_DefOf));
    }

    /// <summary>Creates the hidden gladiator faction in worlds made before the mod, and removes finished arena maps.</summary>
    public class GameComponent_BloodAndSand : GameComponent
    {
        private readonly List<Map> mapsToDestroy = new List<Map>();

        public GameComponent_BloodAndSand(Game game) { }

        public static GameComponent_BloodAndSand Get => Current.Game.GetComponent<GameComponent_BloodAndSand>();

        public static Faction Gladiators => Find.FactionManager.FirstFactionOfDef(BS_DefOf.BS_Gladiators);

        public override void FinalizeInit()
        {
            if (Gladiators == null) FactionGenerator.CreateFactionAndAddToManager(BS_DefOf.BS_Gladiators);
        }

        /// <summary>Destroying a map from inside its own tick is unsafe, so it waits for the next game tick.</summary>
        public void QueueDestroy(Map map)
        {
            if (!mapsToDestroy.Contains(map)) mapsToDestroy.Add(map);
        }

        public override void GameComponentTick()
        {
            if (mapsToDestroy.Count == 0) return;
            foreach (Map map in mapsToDestroy)
                if (Find.Maps.Contains(map)) PocketMapUtility.DestroyPocketMap(map);
            mapsToDestroy.Clear();
        }
    }
}
