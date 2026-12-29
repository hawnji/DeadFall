using Deadfall.Combat;
using Deadfall.Core;
using Deadfall.Net;
using Deadfall.Player;
using Deadfall.Rules.Progression;
using UnityEngine;

namespace Deadfall.Game
{
    /// <summary>
    /// End-of-run screen (M10): result, what the run counted, each player's stats and the MVP, permanent rewards banked (with the D-03 retention note
    /// on a failure), level and rank changes, challenges completed. The host returns the squad to the FOB from here.
    /// </summary>
    public sealed class RunResultsPanel : MonoBehaviour
    {
        private const string ModalId = "run_results";
        private static bool _show;
        private static RunResult _result;
        private static string _failure, _recap, _location;
        private static Vector2 _scroll;
        private static RunSummary _summary;
        private static bool _aborted;

        public static bool IsOpen => _show;

        /// <summary>
        /// A wiped squad on a map has nothing left to do there: the screen's only way out is back to the FOB (host or solo),
        /// and Esc does the same.
        /// </summary>
        private static bool WipedOnMap => _show && !_result.Won && !_aborted && !WorldControl.IsAtBase;

        public static void Show(RunResult result, RunSummary summary, bool aborted)
        {
            _result = result;
            _failure = result.Won || aborted ? null : Deadfall.Encounters.WaveManager.Current?.FailureReason;
            _recap = result.Won || aborted ? null : SquadHud.Recap;
            string map = LastRunBoard.MapName(result);
            _location = (string.IsNullOrEmpty(map) ? "" : map + "   /   ") + LastRunBoard.ModeName(result);
            _summary = summary;
            _aborted = aborted;
            _scroll = Vector2.zero;
            _show = true;
        }

        private static void Hide()
        {
            _show = false;
            UiModal.Close(ModalId);
            PlayerCursorLock c = PlayerIdentity.Local != null ? PlayerIdentity.Local.GetComponent<PlayerCursorLock>() : null;
            if (c != null) c.SetLocked(true);
        }

        private void Update()
        {
            if (!_show) return;
            // Esc relocks the cursor (PlayerCursorLock): treat it as Continue.
            if (UiModal.Owner == ModalId)
            {
                PlayerCursorLock lk = PlayerIdentity.Local != null ? PlayerIdentity.Local.GetComponent<PlayerCursorLock>() : null;
                if (lk != null && lk.IsLocked) { if (!Leave()) Hide(); return; }
                return;
            }
            // A squad wipe takes the screen even from an open menu (cache, Field Mod pick), so a dead player is never left stuck.
            if (WipedOnMap) UiModal.Take(ModalId);
            // Wait for any other modal (Field Mod pick, cache) to close, then take the cursor.
            if (UiModal.Owner == ModalId || UiModal.TryOpen(ModalId))
            {
                PlayerCursorLock c = PlayerIdentity.Local != null ? PlayerIdentity.Local.GetComponent<PlayerCursorLock>() : null;
                if (c != null) c.SetLocked(false);
            }
        }

        private void OnDisable() { if (_show) Hide(); }

        /// <summary>After a wipe on a map, the host (or a solo player) heads back to the FOB. False when that isn't theirs to do.</summary>
        private static bool Leave()
        {
            SessionService session = SessionService.Current;
            bool client = session != null && session.Role == SessionRole.Client;
            if (!WipedOnMap || client || WorldControl.ReturnToFob == null) return false;
            Hide();
            WorldControl.ReturnToFob();
            return true;
        }

        private static void SquadTable(RunStatsDirector stats, Rect area)
        {
            var rows = stats.Sorted();
            float first = area.width * 0.225f;
            float col = (area.width - first) / 8f;
            Rect Cell(int i, float y, float h) => new Rect(i == 0 ? area.x + 12f : area.x + first + (i - 1) * col,
                y, i == 0 ? first - 18f : col, h);
            string[] headers = { "OPERATOR", "KILLS", "DAMAGE", "ASSISTS", "ACCURACY", "HEADSHOTS", "REVIVES", "DOWNS", "SPENT" };
            for (int i = 0; i < headers.Length; i++)
                HudKit.Label(Cell(i, area.y, 24f), headers[i], 12, HudKit.TextDim,
                    i == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, head: true);
            float peak = 1f;
            foreach (var row in rows) peak = Mathf.Max(peak, row.Damage);
            ulong me = SessionService.Current != null ? SessionService.Current.LocalClientId : 0;
            for (int k = 0; k < rows.Count; k++)
            {
                var row = rows[k];
                bool local = row.Id == me;
                float y = area.y + 26f + 40f * k;
                var line = new Rect(area.x, y, area.width, 37f);
                HudKit.Fill(line, local ? new Color(0.24f, 0.2f, 0.11f) : k % 2 == 0 ? HudKit.GlassLight : HudKit.Glass);
                if (local) HudKit.Fill(new Rect(line.x, y, 3f, 37f), HudKit.Accent);
                HudKit.Label(Cell(0, y, 37f), local ? "You" : PlayerNames.For(row.Id), 17,
                    local ? HudKit.Accent : HudKit.Text, head: true);
                string[] values = { row.Kills.ToString("N0"), row.Damage.ToString("N0"), row.Assists.ToString("N0"),
                    row.Accuracy, row.Headshots.ToString("N0"), row.Revives.ToString(), row.Downs.ToString(), row.Spent.ToString("N0") };
                for (int i = 1; i <= values.Length; i++)
                    HudKit.Label(Cell(i, y, 37f), values[i - 1], 16, HudKit.Text, TextAnchor.MiddleCenter);
                HudKit.Fill(new Rect(Cell(2, y, 37f).x + 12f, y + 31f, (col - 24f) * row.Damage / peak, 2f),
                    local ? HudKit.Accent : HudKit.Info);
            }
        }

        private void OnGUI()
        {
            if (!_show || UiModal.Owner != ModalId) return;
            HudKit.Begin();
            GUI.depth = -30;
            bool gauntlet = _result.Gauntlet;
            string head = _result.Won ? (_result.Operation ? "OPERATION COMPLETE" : gauntlet ? "GAUNTLET CLEARED" : _result.Escort ? "CART DELIVERED" : "DEPLOYMENT COMPLETE") : _aborted ? "DEPLOYMENT ABORTED" : _failure != null ? "MISSION FAILED" : "SQUAD WIPED";
            Color hc = _result.Won ? HudKit.Good : HudKit.Bad;
            RunStatsDirector stats = RunStatsDirector.Current;
            int statRows = stats != null ? stats.RowCount : 0;
            float squadH = statRows > 0 ? 62f + Mathf.Min(4, statRows) * 40f : 0f;
            string context = _location;
            if (stats != null) context += $"   /   {LastRunBoard.Duration(stats.Seconds)}";
            float extra = (_summary.Reward.Retained ? 26f : 0f)
                + (_summary.OperatorLevelAfter > _summary.OperatorLevelBefore ? 28f : 0f)
                + (_summary.RankAfter > _summary.RankBefore ? 28f : 0f);
            if (_summary.Completed?.Count > 0) extra += 30f + Mathf.Min(4, _summary.Completed.Count) * 22f;
            Rect c = HudKit.Window(1000f, 360f + extra + squadH + (gauntlet ? 28f : 0f) + (_failure != null ? 30f : 0f) + (_recap != null ? 26f : 0f), head, context, hc);
            if (_failure != null)
            {
                HudKit.Label(new Rect(c.x, c.y, c.width, 24f), _failure, 16, HudKit.Text);
                c.yMin += 30f;
            }

            if (_recap != null)
            {
                HudKit.Label(new Rect(c.x, c.y, c.width, 22f), _recap, 14, HudKit.Warn);
                c.yMin += 26f;
            }

            // Stat tiles.
            // Gauntlet swaps the objectives tile for the clear time.
            int kills = _result.Kills;
            if (statRows > 0)
            {
                kills = 0;
                foreach (var member in stats.Sorted()) kills += member.Kills;
            }
            string[] labels = { "SURGES", statRows > 1 ? "SQUAD KILLS" : "KILLS", gauntlet ? "TIME" : "OBJECTIVES", "SPECIMENS" };
            string time = _result.GauntletMs > 0 ? Deadfall.Rules.Encounters.GauntletRules.Clock(_result.GauntletMs / 1000.0) : "--";
            string[] values = { _result.SurgesCleared.ToString("N0"), kills.ToString("N0"), gauntlet ? time : _result.Objectives.ToString("N0"), _result.Specimens.ToString("N0") };
            float tw = (c.width - 3 * 10f) / 4f;
            for (int i = 0; i < 4; i++)
            {
                var t = new Rect(c.x + i * (tw + 10f), c.y, tw, 70f);
                HudKit.Round(t, HudKit.GlassLight);
                HudKit.Fill(new Rect(t.x + 16f, t.y + 67f, t.width - 32f, 2f), hc);
                HudKit.Label(new Rect(t.x, t.y + 8f, t.width, 34f), values[i], 28, Color.white, TextAnchor.MiddleCenter, head: true);
                HudKit.Label(new Rect(t.x, t.y + 44f, t.width, 18f), labels[i], 11, HudKit.TextDim, TextAnchor.MiddleCenter, head: true);
            }
            float y = c.y + 86f;
            if (gauntlet)
            {
                string par = Deadfall.Rules.Encounters.GauntletRules.Clock(Deadfall.Rules.Encounters.GauntletRules.ParSeconds);
                string before = _summary.GauntletBestBefore > 0 ? Deadfall.Rules.Encounters.GauntletRules.Clock(_summary.GauntletBestBefore / 1000.0) : "none";
                string line = _summary.GauntletNewBest ? $"NEW BEST TIME!  Previous: {before}  ·  Par {par}"
                    : _result.GauntletMs > 0 ? $"Best: {before}  ·  Par {par}" : $"Not cleared  ·  Best: {before}  ·  Par {par}";
                bool underPar = _result.GauntletMs > 0 && _result.GauntletMs <= Deadfall.Rules.Encounters.GauntletRules.ParSeconds * 1000f;
                HudKit.Label(new Rect(c.x, y - 6f, c.width, 24f), line + (underPar ? "  ·  under par" : string.Empty), 15,
                    _summary.GauntletNewBest ? HudKit.Accent : HudKit.TextDim, TextAnchor.MiddleCenter, head: true);
                y += 28f;
            }

            // Per-player stats with the MVP.
            if (statRows > 0)
            {
                string mvp = stats.MvpName();
                HudKit.Section(new Rect(c.x, y, c.width - (mvp == null ? 0f : HudKit.TextWidth("MVP    " + mvp, 15, head: true) + 24f), 22f), "Squad performance");
                if (mvp != null) HudKit.Label(new Rect(c.xMax - 280f, y, 270f, 20f), "MVP    " + mvp, 15, HudKit.Warn, TextAnchor.MiddleRight, head: true);
                if (statRows > 4)
                {
                    var view = new Rect(0, 0, c.width - 20f, 26f + statRows * 40f);
                    _scroll = GUI.BeginScrollView(new Rect(c.x, y + 26f, c.width, squadH - 30f), _scroll, view);
                    SquadTable(stats, view);
                    GUI.EndScrollView();
                }
                else SquadTable(stats, new Rect(c.x, y + 26f, c.width, squadH));
                y += squadH;
                HudKit.Label(new Rect(c.x + 10f, y, c.width - 20f, 20f), "Accuracy counts bullets and pellets that hit infected. Melee and explosives are excluded.", 13, HudKit.TextDim);
                y += 30f;
            }

            RunReward r = _summary.Reward;
            HudKit.Section(new Rect(c.x, y, c.width, 22f), "Banked");
            y += 28f;
            string[] rl = { "Operator XP", "Class XP", "Requisition", "Intel" };
            long[] rv = { r.OperatorXp, r.ClassXp, r.Currency.Requisition, r.Currency.Intel };
            for (int i = 0; i < 4; i++)
            {
                float x = c.x + i * (tw + 10f);
                HudKit.Label(new Rect(x, y, tw, 19f), rl[i], 14, HudKit.TextDim, TextAnchor.MiddleCenter);
                HudKit.Label(new Rect(x, y + 18f, tw, 28f), "+" + rv[i].ToString("N0"), 22, HudKit.Accent, TextAnchor.MiddleCenter, head: true);
            }
            y += 56f;
            if (r.Retained)
            {
                HudKit.Label(new Rect(c.x, y, c.width, 20f), $"Run failed: {Mathf.RoundToInt(RunRewardRules.FailureRetention * 100f)}% of rewards kept. Challenge progress always counts.", 13, HudKit.Warn);
                y += 26f;
            }
            if (_summary.OperatorLevelAfter > _summary.OperatorLevelBefore)
            {
                HudKit.Label(new Rect(c.x, y, c.width, 24f), $"Operator level {_summary.OperatorLevelAfter}!", 17, HudKit.Good, head: true);
                y += 28f;
            }
            if (_summary.RankAfter > _summary.RankBefore)
            {
                HudKit.Label(new Rect(c.x, y, c.width, 24f), $"Class rank {_summary.RankAfter}! New skill points at the Training Range.", 17, HudKit.Good, head: true);
                y += 28f;
            }
            if (_summary.Completed != null && _summary.Completed.Count > 0)
            {
                y += 4f;
                HudKit.Section(new Rect(c.x, y, c.width, 22f), "Completed");
                y += 26f;
                foreach (ChallengeCompletion cc in _summary.Completed)
                {
                    if (y > c.yMax - 70f) break;
                    HudKit.Label(new Rect(c.x + 4f, y, c.width, 22f),
                        $"★  {cc.Def.DisplayName}{(cc.Def.Kind == ChallengeKind.Challenge ? $" {cc.Tier + 1}" : string.Empty)}{(cc.Reward.IsFree ? string.Empty : $"   +{cc.Reward}")}", 14, HudKit.Text);
                    y += 22f;
                }
            }

            SessionService session = SessionService.Current;
            bool client = session != null && session.Role == SessionRole.Client;
            var br = new Rect(c.x, c.yMax - 42f, c.width, 42f);
            bool canReturn = !client && WorldControl.ReturnToFob != null && !WorldControl.IsAtBase;
            string cont = client && !WorldControl.IsAtBase ? "CONTINUE (HOST RETURNS THE SQUAD)" : "CONTINUE";
            if (canReturn && WipedOnMap)
            {
                if (HudKit.Button(br, "RETURN TO FOB", true)) Leave();
            }
            else if (canReturn)
            {
                if (HudKit.Button(new Rect(br.x, br.y, br.width * 0.5f - 6f, br.height), "RETURN TO FOB", true)) { Hide(); WorldControl.ReturnToFob(); }
                if (HudKit.Button(new Rect(br.x + br.width * 0.5f + 6f, br.y, br.width * 0.5f - 6f, br.height), cont)) Hide();
            }
            else if (HudKit.Button(br, cont, true)) Hide();
            HudKit.End();
        }
    }
}
