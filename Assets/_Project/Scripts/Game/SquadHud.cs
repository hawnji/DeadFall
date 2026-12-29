using System.Collections.Generic;
using Deadfall.Combat;
using Deadfall.Core;
using Deadfall.Player;
using Deadfall.Rules.Combat;
using UnityEngine;

namespace Deadfall.Game
{
    /// <summary>
    /// M11 squad HUD: the downed screen (bleed-out bar, self-revive kit prompt), the eliminated screen (who you
    /// are spectating, when you return), and a small squad roster on the left with each teammate's state.
    /// </summary>
    public sealed class SquadHud : MonoBehaviour
    {
        private readonly Queue<(float Time, float Damage, string Source)> _hits = new();
        private const float RecapSeconds = 6f;
        public static string Recap { get; private set; }
        private string _survivor;
        private bool _wasRunning;

        // Capture the name at impact, before a pooled enemy can be reused.
        public static string DamageSource(GameObject source)
        {
            if (source == null) return "Unknown source";
            if (source.TryGetComponent<Deadfall.Enemies.Enemy>(out var enemy))
                return enemy.Definition?.DisplayName ?? "Infected";
            if (source.TryGetComponent<RuptureZone>(out _)) return "Boss rupture";
            if (source.TryGetComponent<ToxicLeak>(out _)) return "Toxic leak";
            if (source.TryGetComponent<ContainmentBreach>(out _)) return "Containment breach";
            if (source.TryGetComponent<PlayerIdentity>(out _)) return "Player blast";
            return "Environmental damage";
        }

        private void OnEnable()
        {
            ClearRecap();
            EventBus<PlayerDamaged>.Subscribe(OnHit);
            EventBus<PlayerRevived>.Subscribe(OnRevived);
        }

        private void OnDisable()
        {
            EventBus<PlayerDamaged>.Unsubscribe(OnHit);
            EventBus<PlayerRevived>.Unsubscribe(OnRevived);
            ClearRecap();
        }

        private void ClearRecap()
        {
            _hits.Clear();
            Recap = null;
        }

        private void OnRevived(PlayerRevived e)
        {
            if (SquadLife.Current?.LocalHealth?.gameObject == e.Player) ClearRecap();
        }

        private void OnHit(PlayerDamaged e)
        {
            var life = SquadLife.Current;
            if (life == null || !life.InRun || life.LocalHealth == null || e.Player != life.LocalHealth.gameObject) return;
            float now = Time.time;
            while (_hits.Count > 0 && _hits.Peek().Time < now - RecapSeconds) _hits.Dequeue();
            string source = e.SourceLabel ?? DamageSource(e.Source);
            _hits.Enqueue((now, e.Amount, source));
            if (e.HealthNormalized > 0f) return;
            float total = 0f, fromSource = 0f;
            foreach (var hit in _hits)
            {
                total += hit.Damage;
                if (hit.Source == source) fromSource += hit.Damage;
            }
            Recap = $"Downed by {source}  ·  {fromSource:0.#} of {total:0.#} damage in {RecapSeconds:0}s";
            _hits.Clear();
        }

        private void Update()
        {
            var life = SquadLife.Current;
            bool running = life != null && life.InRun;
            if (running != _wasRunning) ClearRecap();
            _wasRunning = running;
            _survivor = null;
            if (!running) return;
            ISquadMember last = null;
            int others = 0;
            foreach (var member in SquadMembers.All)
            {
                if (member == null || (member is Object o && o == null) || member.Disconnected) continue;
                if (member.Life != LifeState.Alive) { others++; continue; }
                if (last != null) return;
                last = member;
            }
            if (last != null && others > 0)
                _survivor = last.IsLocalMember ? "YOU ARE THE LAST SURVIVOR" : $"LAST SURVIVOR  ·  {Deadfall.Net.PlayerNames.For(last.ClientId)}";
        }

        private void OnGUI()
        {
            SquadLife life = SquadLife.Current;
            if (life == null || life.LocalHealth == null) return;
            HudKit.Begin();
            float w = HudKit.W, h = HudKit.H;
            PlayerHealth hp = life.LocalHealth;

            if (hp.IsDowned) DrawDowned(life, hp, w, h);
            else if (hp.IsEliminated) DrawEliminated(life, w, h);
            if (!hp.IsAlive && Recap != null)
            {
                var recap = new Rect(w * 0.5f - 260f, hp.IsDowned ? h * 0.24f + 116f : 192f, 520f, 30f);
                HudKit.Panel(recap, 0.94f);
                HudKit.Label(recap, Recap, 14, HudKit.Text, TextAnchor.MiddleCenter);
            }
            if (_survivor != null)
            {
                var warning = new Rect(28f, h * 0.42f - 62f, 290f, 34f);
                HudKit.AccentPanel(warning, HudKit.Warn);
                HudKit.Label(warning, _survivor, 13, HudKit.Warn, TextAnchor.MiddleCenter, head: true);
            }
            DrawRoster(life, h);
            HudKit.End();
        }

        private static void DrawDowned(SquadLife life, PlayerHealth hp, float w, float h)
        {
            float t = hp.BleedOut01;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (3f + (1f - t) * 6f));
            HudKit.Vignette(new Color(0.6f, 0f, 0f, 0.45f + 0.25f * pulse));
            var card = new Rect(w * 0.5f - 230f, h * 0.24f, 460f, 112f);
            HudKit.AccentPanel(card, HudKit.Bad);
            HudKit.Label(new Rect(card.x, card.y + 8f, card.width, 36f), "YOU'RE DOWN", 30, HudKit.Bad, TextAnchor.MiddleCenter, head: true);
            string sub = life.BeingRevived ? "A teammate is reviving you" : life.InRun ? "Crawl to cover. Sidearm only" : "Getting back up";
            HudKit.Label(new Rect(card.x, card.y + 44f, card.width, 22f), sub, 14, life.BeingRevived ? HudKit.Good : HudKit.TextDim, TextAnchor.MiddleCenter);
            HudKit.Bar(new Rect(card.x + 24f, card.y + 76f, card.width - 48f, 12f), t, life.BeingRevived ? HudKit.Good : HudKit.Bad);
            HudKit.Label(new Rect(card.x + 24f, card.y + 88f, card.width - 48f, 20f),
                life.BeingRevived ? "Bleed-out paused" : $"Bleeding out  {Mathf.CeilToInt(hp.BleedOutLeft)}s  ·  down {hp.DownCount}", 12, HudKit.TextDim, TextAnchor.MiddleCenter);

            if (!life.InRun) return;
            if (life.Kits > 0)
                HudKit.Prompt(w * 0.5f, h * 0.5f + 130f, "F", $"Hold  ·  Use self-revive kit  ({life.Kits} left for the squad)", true, life.SelfReviveProgress);
            else
                HudKit.Prompt(w * 0.5f, h * 0.5f + 130f, null, "No self-revive kits left. Wait for a teammate", false);
        }

        private static void DrawEliminated(SquadLife life, float w, float h)
        {
            var card = new Rect(w * 0.5f - 260f, 104f, 520f, 84f);
            HudKit.AccentPanel(card, HudKit.Warn);
            HudKit.Label(new Rect(card.x, card.y + 6f, card.width, 34f), "ELIMINATED", 26, HudKit.Warn, TextAnchor.MiddleCenter, head: true);
            HudKit.Label(new Rect(card.x, card.y + 40f, card.width, 20f), "You return at the end of this surge, or at the next objective", 13, HudKit.TextDim, TextAnchor.MiddleCenter);
            SpectatorCamera spec = SpectatorCamera.Current;
            string watching = spec != null && spec.Target != null ? $"Spectating player {spec.Target.ClientId}  ·  click to switch" : "No teammate to watch";
            HudKit.Label(new Rect(card.x, card.y + 60f, card.width, 20f), watching, 12, HudKit.Text, TextAnchor.MiddleCenter);
        }

        private static readonly List<ISquadMember> Sorted = new List<ISquadMember>(4);

        /// <summary>Teammates on the left edge: state, health or bleed-out.</summary>
        private static void DrawRoster(SquadLife life, float h)
        {
            Sorted.Clear();
            IReadOnlyList<ISquadMember> all = SquadMembers.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && !(all[i] is Object o && o == null) && !all[i].IsLocalMember) Sorted.Add(all[i]);
            if (Sorted.Count == 0) return;
            Sorted.Sort((a, b) => a.ClientId.CompareTo(b.ClientId));
            float y = h * 0.42f;
            HudKit.Label(new Rect(28f, y - 22f, 240f, 20f), life.InRun ? $"SQUAD  ·  {life.Kits} KITS" : "SQUAD", 12, HudKit.TextDim, TextAnchor.MiddleLeft, head: true);
            foreach (ISquadMember m in Sorted)
            {
                Color c = m.Disconnected ? HudKit.TextDim : m.Life == LifeState.Alive ? HudKit.Good : m.Life == LifeState.Downed ? HudKit.Bad : HudKit.Warn;
                // Hex badge with the player number, then a slim card with the name, state and a bar.
                var r = new Rect(28f + 26f, y + 2f, 240f - 26f, 36f);
                HudKit.Panel(r, 0.9f);
                var hex = new Rect(28f, y - 1f, 36f, 42f);
                HudKit.Hex(hex, new Color(HudKit.Glass.r, HudKit.Glass.g, HudKit.Glass.b, 0.95f), c);
                HudKit.Label(hex, m.ClientId.ToString(), 15, Color.white, TextAnchor.MiddleCenter, head: true);
                string state = m.Disconnected ? "RECONNECTING" : m.Life == LifeState.Alive ? "" : m.Life == LifeState.Downed ? "DOWN" : "OUT";
                HudKit.Label(new Rect(r.x + 18f, r.y + 1f, 150f, 20f), Deadfall.Net.PlayerNames.For(m.ClientId), 13, HudKit.Text, TextAnchor.MiddleLeft, head: true);
                HudKit.Label(new Rect(r.x + 90f, r.y + 1f, r.width - 102f, 20f), state, 12, c, TextAnchor.MiddleRight, head: true);
                float bar = m.Life == LifeState.Downed && !m.Disconnected ? m.BleedOut01 : m.Life == LifeState.Alive ? m.Health01 : 0f;
                HudKit.Bar(new Rect(r.x + 18f, r.y + 22f, r.width - 30f, 6f), bar, c);
                y += 46f;
            }
        }
    }
}
