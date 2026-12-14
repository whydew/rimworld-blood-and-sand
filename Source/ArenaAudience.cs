using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace BloodAndSand
{
    public static class ArenaAudience
    {
        public static Rot4 Facing(IntVec3 seat, IntVec3 center)
        {
            IntVec3 delta = center - seat;
            if (System.Math.Abs(delta.x) > System.Math.Abs(delta.z))
                return delta.x > 0 ? Rot4.East : Rot4.West;
            return delta.z > 0 ? Rot4.North : Rot4.South;
        }

        public static void PlaceSeat(Map map, IntVec3 cell, ArenaStyle style)
        {
            ThingDef chair = style == ArenaStyle.Tribal ? ThingDefOf.Stool : ThingDefOf.DiningChair;
            ThingDef material = style == ArenaStyle.Pirate ? ThingDefOf.Steel : ThingDefOf.WoodLog;
            GenSpawn.Spawn(ThingMaker.MakeThing(chair, material), cell, map, Facing(cell, map.Center));
        }

        public static void SeatGuests(MapComponent_ArenaBout bout, Map map, List<Pawn> guests)
        {
            Faction host = bout.Arena.Patrons;
            if (host == null) return;
            PawnKindDef kind = host.def.basicMemberKind ?? Gladiators.FighterKinds(host)
                .OrderBy(k => k.combatPower).FirstOrDefault();
            if (kind == null) return;

            // Limit pawn simulation while spreading the crowd around the whole ring.
            int count = bout.layout.capital ? 48 : 24;
            var request = new PawnGenerationRequest(kind, host, PawnGenerationContext.NonPlayer,
                forceGenerateNewPawn: true, canGeneratePawnRelations: false, inhabitant: true,
                forbidAnyTitle: true, dontGiveWeapon: true);
            foreach (IntVec3 cell in bout.CellsOf(ArenaLayoutDef.Spectator).InRandomOrder().Take(count))
            {
                Pawn guest = PawnGenerator.GeneratePawn(request);
                GenSpawn.Spawn(guest, cell, map, Facing(cell, bout.Center));
                guests.Add(guest);
                guest.jobs.StartJob(JobMaker.MakeJob(BS_DefOf.BS_WatchBout, bout.Center), JobCondition.InterruptForced);
            }
        }
    }

    public class JobDriver_WatchBout : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed) => true;

        protected override IEnumerable<Toil> MakeNewToils()
        {
            Toil watch = ToilMaker.MakeToil();
            watch.defaultCompleteMode = ToilCompleteMode.Never;
            watch.handlingFacing = true;
            watch.tickIntervalAction = delta =>
            {
                pawn.rotationTracker.FaceCell(TargetA.Cell);
                pawn.GainComfortFromCellIfPossible(delta);
            };
            yield return watch;
        }
    }
}
