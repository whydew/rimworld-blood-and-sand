using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace BloodAndSand
{
    public static partial class SelfTestScripts
    {
        // ---------- cultist teleport (Anomaly) ----------

        private static IEnumerable<Func<bool>> CultistTest()
        {
            if (!ModsConfig.AnomalyActive)
            {
                SelfTest.Check(DefDatabase<IncidentDef>.GetNamedSilentFail("BS_CultistTeleport") == null,
                    "BS_CultistTeleport is absent without Anomaly");
                yield break;
            }

            Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
            int start = Find.TickManager.TicksGame;
            yield return () => Find.TickManager.TicksGame > start + 2;

            FreeFighters(3);
            IncidentDef def = DefDatabase<IncidentDef>.GetNamedSilentFail("BS_CultistTeleport");
            var parms = new IncidentParms { target = Home, forced = true };
            if (!SelfTest.Check(def != null && def.Worker.CanFireNow(parms), "cultist teleport incident can fire on home map")) yield break;

            int lettersBefore = Find.LetterStack.LettersListForReading.Count;
            int captivesBefore = Captivity.Get.captives.Count;
            List<Pawn> colonistsBefore = Home.mapPawns.FreeColonistsSpawned.ToList();

            bool fired = def.Worker.TryExecute(parms);
            SelfTest.Check(fired, "cultist teleport incident fires");
            SelfTest.Check(Find.LetterStack.LettersListForReading.Count == lettersBefore + 1, "cultist teleport sends exactly one letter");
            Letter sent = Find.LetterStack.LettersListForReading.LastOrDefault();
            SelfTest.Check(sent != null && sent.def == LetterDefOf.ThreatSmall, "cultist teleport letter is ThreatSmall");

            List<Captive> added = Captivity.Get.captives.Where(c => colonistsBefore.Contains(c.pawn)).ToList();
            Captive cap = added.FirstOrDefault();
            SelfTest.Check(Captivity.Get.captives.Count == captivesBefore + 1 && added.Count == 1, "one colonist went into captivity");
            SelfTest.Check(cap != null && !cap.pawn.Spawned && cap.captor != null && cap.captor.Faction.HostileTo(Faction.OfPlayer),
                "teleported colonist is off-map at a hostile faction's arena");
            SelfTest.Check(!Find.GameEnder.gameEnding, "game is not ending after cultist teleport");

            ReturnCaptiveHome(cap);
            yield return Frames(5);
        }
    }
}
