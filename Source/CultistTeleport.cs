using System.Linq;
using LudeonTK;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.Sound;

namespace BloodAndSand
{
    /// <summary>
    /// Anomaly-only incident: void cultists tear a colonist across the rim with a skip-flash
    /// straight into captivity at a hostile arena.
    /// </summary>
    public class IncidentWorker_CultistTeleport : IncidentWorker
    {
        protected override bool CanFireNowSub(IncidentParms parms) =>
            ModsConfig.AnomalyActive && IncidentWorker_Abduction.CanFireOnHome(parms);

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            if (!ModsConfig.AnomalyActive) return false;
            if (!IncidentWorker_Abduction.TrySelectTarget(parms, out Map map, out Pawn victim, out Faction faction, out Settlement captor))
                return false;

            IntVec3 pos = victim.PositionHeld;
            map.effecterMaintainer.AddEffecterToMaintain(EffecterDefOf.Skip_EntryNoDelay.Spawn(pos, map), pos, 60);
            SoundDefOf.Psycast_Skip_Entry.PlayOneShot(new TargetInfo(pos, map));

            if (victim.Spawned) victim.DeSpawnOrDeselect();
            Captivity.Get.Take(victim, captor, sendLetter: false);
            SendStandardLetter(
                "BS_CultistTeleportLabel".Translate(victim.LabelShort),
                "BS_CultistTeleportText".Translate(victim.Named("PAWN"), faction.Named("FACTION"), captor.Named("SETTLEMENT")),
                def.letterDef ?? LetterDefOf.ThreatSmall,
                parms,
                new LookTargets(new GlobalTargetInfo(pos, map), captor));
            return true;
        }
    }

    public static class CultistTeleportDebug
    {
        [DebugAction("Blood & Sand", "Fire cultist teleport", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void FireCultistTeleport()
        {
            if (!ModsConfig.AnomalyActive)
            {
                Messages.Message("Anomaly DLC is not active.", MessageTypeDefOf.RejectInput, false);
                return;
            }
            Map map = Find.Maps.FirstOrDefault(m => m == Find.CurrentMap && m.IsPlayerHome) ?? Find.AnyPlayerHomeMap;
            IncidentDef def = DefDatabase<IncidentDef>.GetNamedSilentFail("BS_CultistTeleport");
            if (map == null || def == null || !def.Worker.TryExecute(new IncidentParms { target = map, forced = true }))
                Messages.Message("Cannot fire cultist teleport here (need a free adult colonist and a hostile arena faction).", MessageTypeDefOf.RejectInput, false);
        }
    }
}
