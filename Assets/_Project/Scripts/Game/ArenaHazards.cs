using System.Collections.Generic;
using Deadfall.Combat;
using Deadfall.Core;
using Deadfall.Encounters;
using Deadfall.Enemies;
using Deadfall.Net;
using Deadfall.Player;
using Deadfall.Rules.Combat;
using Deadfall.Rules.Common;
using Deadfall.Rules.Encounters;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace Deadfall.Game
{
    /// <summary>
    /// Boss arena hazards: while a Specimen or the Broodmother is enraged (<see cref="ArenaHazardRules"/>), the host
    /// picks spots under the players near it and tells every peer ("df.arena"). Each peer shows the telegraph ring,
    /// burst and burning pool and damages only its own player, so health stays owner-authoritative. The host hatches a
    /// Creeper from each of the Broodmother's ruptures.
    /// </summary>
    public sealed class ArenaHazards : MonoBehaviour
    {
        private const string Msg = "df.arena";

        private readonly Dictionary<ushort, double> _nextVolley = new Dictionary<ushort, double>();
        private readonly List<(ushort Slot, RuptureZone Zone)> _zones = new List<(ushort, RuptureZone)>(4);
        private const string CancelMsg = "df.arena.cancel";
        private WaveManager _waves;
        private readonly List<Transform> _targets = new List<Transform>(4);
        private readonly List<ushort> _gone = new List<ushort>(2);
        private SessionService _session;
        private DeterministicRandom _rng = new DeterministicRandom(0xA9E4AUL);

        private bool IsAuthority => _session == null || _session.Role != SessionRole.Client;

        private void Awake()
        {
            _session = SessionService.Instance;
            _session.RegisterHandler(Msg, OnMessage);
            _session.RegisterHandler(CancelMsg, OnCancel);
            EventBus<EnemyDied>.Subscribe(OnDeath);
        }

        private void Start()
        {
            _waves = WaveManager.Current;
            if (_waves != null) _waves.PhaseChanged += OnPhaseChanged;
        }

        private void OnDestroy()
        {
            EventBus<EnemyDied>.Unsubscribe(OnDeath);
            if (_waves != null) _waves.PhaseChanged -= OnPhaseChanged;
            if (_session == null) return;
            _session.UnregisterHandler(Msg);
            _session.UnregisterHandler(CancelMsg);
        }

        private void OnPhaseChanged(RunPhase from, RunPhase to)
        {
            if (from != RunPhase.Surge) return;
            _nextVolley.Clear();
            ClearZones();
        }

        private void OnDeath(EnemyDied death)
        {
            if (IsAuthority && death.Enemy != null && death.Definition.IsBoss) Retire(death.Enemy.SlotId);
        }

        private void Retire(ushort slot)
        {
            if (!_nextVolley.Remove(slot)) return;
            ClearZones(slot);
            if (!_session.IsHost || _session.RemotePeerCount == 0) return;
            // Use the same reliable ordered channel as the volley, independent of enemy snapshots.
            using var w = new FastBufferWriter(sizeof(ushort), Allocator.Temp);
            w.WriteValueSafe(slot);
            _session.SendToRemoteClients(CancelMsg, w, NetworkDelivery.ReliableSequenced);
        }

        private void OnCancel(ulong sender, FastBufferReader r)
        {
            if (IsAuthority || sender != 0) return;
            r.ReadValueSafe(out ushort slot);
            ClearZones(slot);
        }

        private void ClearZones(ushort? slot = null)
        {
            for (int i = _zones.Count - 1; i >= 0; i--)
            {
                var entry = _zones[i];
                if (slot.HasValue && entry.Slot != slot.Value) continue;
                _zones.RemoveAt(i);
                if (entry.Zone == null) continue;
                // Destroy is deferred. Stop this frame's burst and pool tick immediately.
                entry.Zone.gameObject.SetActive(false);
                Destroy(entry.Zone.gameObject);
            }
        }

        private void Update()
        {
            _zones.RemoveAll(entry => entry.Zone == null);
            if (!IsAuthority || (_waves != null && _waves.Phase != RunPhase.Surge)) return;
            EnemyManager em = EnemyManager.Current;
            if (em == null) return;
            double now = Time.timeAsDouble;
            IReadOnlyList<Enemy> all = em.Active;
            for (int i = 0; i < all.Count; i++)
            {
                Enemy boss = all[i];
                if (boss == null || !boss.IsAlive || boss.Definition == null || !boss.Definition.IsBoss) continue;
                float interval = ArenaHazardRules.Interval(boss.Phase);
                if (interval <= 0f) continue;
                if (!_nextVolley.TryGetValue(boss.SlotId, out double at))
                {
                    _nextVolley[boss.SlotId] = now + 2.5; // a breath after the phase change roar
                    continue;
                }
                if (now < at) continue;
                _nextVolley[boss.SlotId] = now + interval;
                Volley(boss);
            }
            // Forget bosses that died or were pooled.
            _gone.Clear();
            foreach (ushort slot in _nextVolley.Keys)
            {
                Enemy owner = em.FindBySlot(slot);
                if (owner == null || !owner.IsAlive) _gone.Add(slot);
            }
            foreach (ushort slot in _gone) Retire(slot);
        }

        private void Volley(Enemy boss)
        {
            _targets.Clear();
            IReadOnlyList<ICombatTarget> all = CombatTargets.All;
            float rangeSq = ArenaHazardRules.Range * ArenaHazardRules.Range;
            for (int i = 0; i < all.Count; i++)
            {
                ICombatTarget t = all[i];
                if (t?.TargetTransform == null || t.Damageable == null || !t.Damageable.IsAlive) continue;
                if (PlayerIdentity.Of(t.TargetTransform.gameObject) == null) continue;
                if ((t.TargetTransform.position - boss.transform.position).sqrMagnitude > rangeSq) continue;
                _targets.Add(t.TargetTransform);
            }
            int count = ArenaHazardRules.Count(boss.Phase, _targets.Count);
            bool brood = boss.Definition.IsBrood;
            for (int n = 0; n < count && _targets.Count > 0; n++)
            {
                Transform target = _targets[n % _targets.Count];
                float a = _rng.Range(0f, Mathf.PI * 2f);
                float d = n < _targets.Count ? _rng.Range(0f, ArenaHazardRules.Scatter) : _rng.Range(2.5f, 4.5f); // extras land beside them
                Vector3 p = target.position + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                if (NavMesh.SamplePosition(p, out NavMeshHit hit, 2f, NavMesh.AllAreas)) p = hit.position;
                Spawn(p, brood, true, boss.SlotId);
                Send(p, brood, boss.SlotId);
            }
        }

        private void Send(Vector3 p, bool brood, ushort slot)
        {
            if (_session == null || !_session.IsHost || _session.RemotePeerCount == 0) return;
            using (var w = new FastBufferWriter(16, Allocator.Temp))
            {
                w.WriteValueSafe(p);
                w.WriteValueSafe(brood ? (byte)1 : (byte)0);
                w.WriteValueSafe(slot);
                _session.SendToRemoteClients(Msg, w, NetworkDelivery.ReliableSequenced);
            }
        }

        private void OnMessage(ulong sender, FastBufferReader r)
        {
            if (IsAuthority || sender != 0 || (_waves != null && _waves.Phase != RunPhase.Surge)) return;
            r.ReadValueSafe(out Vector3 p);
            r.ReadValueSafe(out byte brood);
            ushort slot = 0;
            if (r.Length - r.Position >= sizeof(ushort)) r.ReadValueSafe(out slot);
            Spawn(p, brood == 1, false, slot);
        }

        private void Spawn(Vector3 p, bool brood, bool authority, ushort slot)
        {
            var go = new GameObject(brood ? "Brood rupture" : "Acid rupture");
            go.transform.SetParent(transform, false);
            go.transform.position = p;
            var zone = go.AddComponent<RuptureZone>();
            zone.Init(brood, authority);
            _zones.Add((slot, zone));
        }
    }
}
