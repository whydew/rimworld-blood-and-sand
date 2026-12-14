using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace BloodAndSand
{
    /// <summary>The arena window a caravan (or your own arena gate) opens: pick a bout and your fighters, or browse the rankings.</summary>
    public class Dialog_Arena : Window
    {
        private readonly WorldObjectComp_Arena arena;
        private readonly Caravan caravan;
        private int selected;
        private readonly HashSet<Pawn> chosen = new HashSet<Pawn>();
        internal bool showRankings;
        internal RankScope scope = RankScope.Settlement;
        private Vector2 scroll;

        private const float RowHeight = 28f;

        public Dialog_Arena(WorldObjectComp_Arena arena, Caravan caravan)
        {
            this.arena = arena;
            this.caravan = caravan;
            doCloseX = true;
            forcePause = true;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = false;
        }

        public override Vector2 InitialSize => new Vector2(860f, 600f);

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width, 36f),
                "BS_DialogTitle".Translate(arena.Layout?.label ?? "", arena.Settlement.LabelCap));
            Text.Font = GameFont.Small;
            Rect tabs = new Rect(inRect.x, inRect.y + 40f, inRect.width, 30f);
            if (Widgets.ButtonText(new Rect(tabs.x, tabs.y, 160f, 30f), "BS_TabBouts".Translate())) showRankings = false;
            if (Widgets.ButtonText(new Rect(tabs.x + 170f, tabs.y, 160f, 30f), "BS_TabRankings".Translate())) showRankings = true;
            Rect body = new Rect(inRect.x, tabs.yMax + 10f, inRect.width, inRect.height - tabs.yMax - 10f);
            if (showRankings) DrawRankings(body);
            else DrawBouts(body);
        }

        private void DrawBouts(Rect rect)
        {
            List<BoutOffer> offers = arena.CurrentOffers();
            if (offers.Count == 0)
            {
                Widgets.Label(rect, "BS_NoOffers".Translate());
                return;
            }
            selected = Mathf.Clamp(selected, 0, offers.Count - 1);
            Rect list = new Rect(rect.x, rect.y, 300f, rect.height);
            for (int i = 0; i < offers.Count; i++)
            {
                Rect row = new Rect(list.x, list.y + i * 60f, list.width, 56f);
                if (i == selected) Widgets.DrawHighlightSelected(row);
                else Widgets.DrawHighlightIfMouseover(row);
                Widgets.Label(row.ContractedBy(6f), offers[i].Label + "\n" + offers[i].TierLabel);
                if (Widgets.ButtonInvisible(row) && selected != i)
                {
                    selected = i;
                    chosen.Clear();
                }
            }

            BoutOffer offer = offers[selected];
            Rect detail = new Rect(list.xMax + 16f, rect.y, rect.width - list.width - 16f, rect.height);
            string text = ("BS_FormatDesc_" + offer.format).Translate() + "\n\n"
                + "BS_DetailRounds".Translate(offer.rounds) + "\n"
                + "BS_DetailSlots".Translate(offer.playerSlots) + "\n"
                + "BS_DetailOpponents".Translate(offer.TierLabel) + "\n"
                + "BS_DetailDeath".Translate(offer.deathChance.ToStringPercent()) + "\n\n"
                + "BS_DetailRewards".Translate() + "\n" + offer.RewardsSummary();
            float textHeight = Text.CalcHeight(text, detail.width);
            Widgets.Label(new Rect(detail.x, detail.y, detail.width, textHeight), text);

            float y = detail.y + textHeight + 12f;
            Widgets.Label(new Rect(detail.x, y, detail.width, 24f), "BS_ChooseFighters".Translate(chosen.Count, offer.playerSlots));
            y += 26f;
            IEnumerable<Pawn> candidates = caravan != null
                ? caravan.PawnsListForReading.Where(p => p.IsColonist)
                : arena.Settlement.Map?.mapPawns.FreeColonistsSpawned ?? Enumerable.Empty<Pawn>();
            foreach (Pawn p in candidates)
            {
                bool can = ArenaActions.CanFight(p);
                bool on = chosen.Contains(p);
                bool was = on;
                Rect row = new Rect(detail.x, y, detail.width, RowHeight - 2f);
                Widgets.CheckboxLabeled(row, p.LabelShortCap + (can ? "" : " (" + "BS_CannotFight".Translate() + ")"), ref on, disabled: !can);
                if (on != was)
                {
                    if (on && chosen.Count < offer.playerSlots) chosen.Add(p);
                    else chosen.Remove(p);
                }
                y += RowHeight;
            }

            Rect go = new Rect(detail.xMax - 220f, rect.yMax - 40f, 220f, 40f);
            if (chosen.Count == 0) GUI.color = Color.gray;
            if (Widgets.ButtonText(go, "BS_EnterArena".Translate()) && chosen.Count > 0)
            {
                Close();
                if (caravan != null) ArenaActions.StartBout(arena.Settlement, caravan, selected, chosen.ToList());
                else ArenaActions.StartHomeBout(arena.Settlement.Map, selected, chosen.ToList());
            }
            GUI.color = Color.white;
        }

        private void DrawRankings(Rect rect)
        {
            float x = rect.x;
            foreach (RankScope s in new[] { RankScope.Settlement, RankScope.Faction, RankScope.Global })
            {
                Rect b = new Rect(x, rect.y, 150f, 28f);
                if (Widgets.ButtonText(b, ("BS_Scope_" + s).Translate())) scope = s;
                if (s == scope) Widgets.DrawBox(b, 2);
                x += 160f;
            }
            List<ArenaRecord> ladder = Rankings.Get.Ladder(scope, arena);
            Rect outRect = new Rect(rect.x, rect.y + 36f, rect.width, rect.height - 36f);
            Rect view = new Rect(0f, 0f, outRect.width - 16f, ladder.Count * RowHeight);
            Widgets.BeginScrollView(outRect, ref scroll, view);
            for (int i = 0; i < ladder.Count; i++)
            {
                ArenaRecord r = ladder[i];
                Rect row = new Rect(0f, i * RowHeight, view.width, RowHeight);
                if (r.pawn.Faction == Faction.OfPlayer) Widgets.DrawHighlightSelected(row);
                else if (i % 2 == 0) Widgets.DrawLightHighlight(row);
                Widgets.Label(new Rect(row.x + 4f, row.y + 4f, 40f, RowHeight), (i + 1).ToString());
                Widgets.Label(new Rect(row.x + 48f, row.y + 4f, 300f, RowHeight), r.Name + " (" + (r.pawn.Faction?.Name ?? "") + ")");
                Widgets.Label(new Rect(row.x + 400f, row.y + 4f, 100f, RowHeight), r.rating.ToString("F0"));
                Widgets.Label(new Rect(row.x + 500f, row.y + 4f, 120f, RowHeight), "BS_WinLoss".Translate(r.wins, r.losses));
            }
            Widgets.EndScrollView();
        }
    }

    /// <summary>After a won round: decide each beaten opponent's fate, knowing what the host wants.</summary>
    public class Dialog_LoserFate : Window
    {
        private readonly MapComponent_ArenaBout bout;

        public Dialog_LoserFate(MapComponent_ArenaBout bout)
        {
            this.bout = bout;
            forcePause = true;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = false;
            closeOnCancel = false;
            doCloseX = false;
        }

        public override Vector2 InitialSize => new Vector2(640f, 180f + 70f * Mathf.Max(1, bout.pendingFates.Count));

        public override void DoWindowContents(Rect inRect)
        {
            if (bout.stage != BoutStage.AwaitingFate || bout.pendingFates.Count == 0)
            {
                Close();
                return;
            }
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width, 36f), "BS_FateTitle".Translate());
            Text.Font = GameFont.Small;
            Widgets.Label(new Rect(inRect.x, inRect.y + 40f, inRect.width, 50f), "BS_FateIntro".Translate(bout.host.Label));
            float y = inRect.y + 96f;
            foreach (PendingFate f in bout.pendingFates.ToList())
            {
                Rect row = new Rect(inRect.x, y, inRect.width, 62f);
                Widgets.DrawLightHighlight(row);
                Widgets.Label(new Rect(row.x + 6f, row.y + 4f, row.width - 12f, 26f),
                    f.pawn.LabelShortCap + ": " + (f.hostWantsDeath ? "BS_HostWantsDeath" : "BS_HostWantsMercy").Translate(bout.host.Label));
                float bx = row.x + 6f;
                foreach (LoserFate fate in new[] { LoserFate.Execute, LoserFate.Release, LoserFate.Enslave })
                {
                    if (fate == LoserFate.Enslave && bout.offer.forced) continue;
                    string label = fate == LoserFate.Enslave && !ModsConfig.IdeologyActive ? "BS_Fate_Imprison".Translate() : ("BS_Fate_" + fate).Translate();
                    if (Widgets.ButtonText(new Rect(bx, row.y + 30f, 150f, 28f), label))
                        ArenaActions.ResolveFate(bout.map, f.pawn, fate);
                    bx += 160f;
                }
                y += 70f;
            }
        }
    }
}
