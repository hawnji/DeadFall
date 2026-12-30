using System.Collections.Generic;
using Deadfall.Combat;
using Deadfall.Core;
using Deadfall.Enemies;
using Deadfall.Rules.Combat;
using Deadfall.Rules.Common;
using Deadfall.Rules.Encounters;
using UnityEngine;
using UnityEngine.AI;

namespace Deadfall.Encounters
{
    /// <summary>A place enemies can appear. Points sharing a group form one arrival direction.</summary>
    public struct SpawnPoint
    {
        public Vector3 Position;
        public int Group;
        /// <summary>A sealed breach closet: no distance or sight rules, picked by <see cref="BreachSpawns"/>.</summary>
        public bool Sheltered;
        /// <summary>The closet's barricade: enemies spawned here break it first, however far the squad is.</summary>
        public IBlocker Blocker;
    }

    /// <summary>
    /// Turns a <see cref="SurgePlan"/> into enemies over time (host only). Keeps the surge's alive count under
    /// its concurrency and limits arrivals to the plan's number of directions. Open points (the sandbox) must be
    /// out of sight and at least 15 m from every player. Sheltered points (breach closets on generated maps) skip
    /// those checks and are chosen by <see cref="Deadfall.Rules.Encounters.BreachSpawns"/>: some near the squad,
    /// the rest spread over nearby breaches (T-57). It only tracks the enemies it spawned, so debug spawns never count toward a surge.
    /// </summary>
    public sealed class SpawnDirector
    {
        public const float MinPlayerDistance = 15f;
        /// <summary>Fallback when no point is 15 m away (small open areas): still never right next to a player.</summary>
        public const float CloseMinPlayerDistance = 7f;
        public const float SpawnInterval = 0.4f;
        /// <summary>When far below concurrency, up to this many spawn per interval.</summary>
        public const int MaxBurst = 3;
        /// <summary>Spawn attempts for one enemy before it is skipped (no NavMesh near any point).</summary>
        public const int MaxAttempts = 25;
        /// <summary>After an enemy appears in a breach closet, that closet waits this long (min..max) before the next.</summary>
        public const float BreachGapMin = 3.5f;
        public const float BreachGapMax = 6f;
        /// <summary>Chance a closet sends two at once instead of one.</summary>
        public const float BreachPairChance = 0.25f;
        private const float EyeHeight = 1.6f;
        private const float ChestHeight = 1.2f;

        private readonly List<SpawnPoint> _points = new List<SpawnPoint>();
        private readonly List<int> _groups = new List<int>();
        private readonly List<int> _activeGroups = new List<int>();
        private readonly HashSet<Enemy> _alive = new HashSet<Enemy>();
        private readonly List<Vector3> _players = new List<Vector3>(4);
        private readonly List<int> _candidates = new List<int>(32);
        private readonly List<float> _scores = new List<float>(32);
        private readonly Dictionary<string, EnemyDefinition> _definitions = new Dictionary<string, EnemyDefinition>();
        private readonly List<Enemy> _cullBuffer = new List<Enemy>();

        private SurgePlan _plan;
        private DeterministicRandom _rng = new DeterministicRandom(1);
        private int _next;
        private int _attempts;
        private int _groupCursor;
        private double _nextSpawnAt;

        public IReadOnlyList<SpawnPoint> Points => _points;
        public int GroupCount => _groups.Count;
        public int Alive => _alive.Count;
        public bool QueueBlocked { get; private set; }
        public bool AllSpawned => _plan == null || _next >= _plan.Spawns.Count;
        /// <summary>Enemies of this surge not yet dead: still to spawn plus alive.</summary>
        public int Remaining => (_plan == null ? 0 : Mathf.Max(0, _plan.Spawns.Count - _next)) + _alive.Count;
        /// <summary>Enemies dropped because no spawn point worked (shown on the debug overlay).</summary>
        public int Skipped { get; private set; }
        /// <summary>The groups (directions) used by the current surge.</summary>
        public IReadOnlyList<int> ActiveGroups => _activeGroups;

        public SpawnDirector(IEnumerable<EnemyDefinition> definitions)
        {
            foreach (EnemyDefinition d in definitions)
                if (d != null) _definitions[d.ContentId] = d;
        }

        private readonly List<float> _breachDistances = new List<float>(32);
        private readonly List<int> _breachScratch = new List<int>(32);
        private int _sheltered;
        /// <summary>Per point: when its closet may send the next enemy (one at a time per barricade).</summary>
        private readonly List<double> _busyUntil = new List<double>(32);
        /// <summary>A closet sending a pair: the second enemy comes from here next, or -1.</summary>
        private int _pairPoint = -1;

        public void AddPoint(Vector3 position, int group, bool sheltered = false, IBlocker blocker = null)
        {
            _points.Add(new SpawnPoint { Position = position, Group = group, Sheltered = sheltered, Blocker = blocker });
            _busyUntil.Add(0.0);
            if (sheltered) _sheltered++;
            if (!_groups.Contains(group)) _groups.Add(group);
        }

        public void ClearPoints()
        {
            _points.Clear();
            _busyUntil.Clear();
            _pairPoint = -1;
            _groups.Clear();
            _sheltered = 0;
        }

        public bool Owns(Enemy e) => e != null && _alive.Contains(e);

        /// <summary>Stops tracking an enemy (it died or despawned). Returns true if it was one of ours.</summary>
        public bool Forget(Enemy e)
        {
            if (!e) return false;
            _tail.Remove(e);
            return _alive.Remove(e);
        }

        public void Begin(SurgePlan plan, ulong seed, double now)
        {
            _plan = plan;
            _next = 0;
            _attempts = 0;
            _groupCursor = 0;
            Skipped = 0;
            _nextSpawnAt = now;
            QueueBlocked = false;
            _tail.Clear();
            _pairPoint = -1;
            for (int i = 0; i < _busyUntil.Count; i++) _busyUntil[i] = 0.0;
            _rng = new DeterministicRandom(seed ^ ((ulong)plan.Surge * 0xD1B54A32D192ED03UL));

            // Pick this surge's arrival directions.
            _activeGroups.Clear();
            _activeGroups.AddRange(_groups);
            for (int i = _activeGroups.Count - 1; i > 0; i--)
            {
                int j = _rng.Range(0, i + 1);
                (_activeGroups[i], _activeGroups[j]) = (_activeGroups[j], _activeGroups[i]);
            }
            int keep = Mathf.Clamp(plan.Directions, 1, Mathf.Max(1, _activeGroups.Count));
            if (_activeGroups.Count > keep) _activeGroups.RemoveRange(keep, _activeGroups.Count - keep);
        }

        /// <summary>Ends the surge's spawning; enemies already alive are left alone.</summary>
        public void Stop() => _plan = null;

        /// <summary>Kills every enemy this director spawned (deadlock guard, run reset). No credits are paid.</summary>
        public void KillAll()
        {
            _cullBuffer.Clear();
            _cullBuffer.AddRange(_alive);
            _alive.Clear();
            foreach (Enemy e in _cullBuffer)
                if (e != null && e.IsAlive) e.Kill();
            _cullBuffer.Clear();
        }

        /// <summary>Kills this surge's leftovers except bosses (last-resort straggler cull). No credits are paid.</summary>
        public void KillStragglers()
        {
            _cullBuffer.Clear();
            _cullBuffer.AddRange(_alive);
            foreach (Enemy e in _cullBuffer)
            {
                if (e == null || !e.IsAlive) { _alive.Remove(e); continue; }
                if (e.Definition != null && e.Definition.IsBoss) continue;
                _alive.Remove(e);
                e.Kill();
            }
            _cullBuffer.Clear();
        }

        private readonly List<Vector3> Anchors = new List<Vector3>(4);
        private double _checkPathsAt;
        public const int TailSize = 5;
        private const float TailGrace = 12f, VerifyDelay = 5f;
        private struct TailCheck
        {
            public ushort Slot;
            public Vector3 Position;
            public int Attempts;
        }
        private readonly Dictionary<Enemy, TailCheck> _tail = new Dictionary<Enemy, TailCheck>(TailSize);

        private bool CanReachSquad(Vector3 position, NavMeshPath path)
        {
            foreach (var anchor in Anchors)
                if (NavMesh.CalculatePath(position, anchor, NavMesh.AllAreas, path)
                    && path.status == NavMeshPathStatus.PathComplete) return true;
            return false;
        }

        /// <summary>
        /// Finds reachable positions near living players. Never move a boss with a valid path,
        /// or pull an enemy away from a player already fighting it.
        /// </summary>
        public int RegroupStragglers(bool unreachableOnly = false)
        {
            return Regroup(unreachableOnly, false);
        }

        private void CollectAnchors()
        {
            Anchors.Clear();
            IReadOnlyList<ISquadMember> squad = SquadMembers.All;
            for (int i = 0; i < squad.Count; i++)
            {
                ISquadMember m = squad[i];
                if (m == null || (m is UnityEngine.Object o && !o) || m.Disconnected || m.Life != LifeState.Alive || !m.Body) continue;
                if (NavMesh.SamplePosition(m.Body.position, out var floor, 2f, NavMesh.AllAreas)) Anchors.Add(floor.position);
            }
        }

        private int Regroup(bool unreachableOnly, bool verifyTail)
        {
            CollectAnchors();
            if (Anchors.Count == 0) return 0;
            var path = new NavMeshPath();
            int moved = 0;
            _cullBuffer.Clear();
            _cullBuffer.AddRange(_alive);
            foreach (Enemy e in _cullBuffer)
            {
                if (e == null || !e.IsAlive || e.InVent) continue;
                bool boss = e.Definition != null && e.Definition.IsBoss;
                Vector3 pos = e.transform.position;
                bool reachable = NavMesh.SamplePosition(pos, out var start, 1f, NavMesh.AllAreas)
                    && CanReachSquad(start.position, path);
                bool nearby = false;
                foreach (var p in Anchors)
                    if ((p - pos).sqrMagnitude < 25f) { nearby = true; break; }

                // Warp success alone does not mean the agent resumed pursuit. Check the same
                // life of this pooled enemy, independently of other kills and their timers.
                bool tracked = _tail.TryGetValue(e, out var prior) && prior.Slot == e.SlotId;
                bool stalled = tracked && (pos - prior.Position).sqrMagnitude < 1f &&
                    (e.State == EnemyState.Chase || e.State == EnemyState.Idle);
                if (reachable && (nearby || boss || (unreachableOnly && !(verifyTail && stalled))))
                {
                    if (verifyTail) Track(e, 0);
                    continue;
                }
                if (verifyTail && tracked && prior.Attempts >= 2 && !boss && (!reachable || stalled))
                {
                    // No player kill, credits or splitting variants on a failed recovery.
                    GameLog.Warn("Waves", $"Removing stranded {e.Definition.ContentId} after two failed recoveries at {pos}.");
                    Forget(e);
                    e.Kill();
                    continue;
                }
                int first = Random.Range(0, Anchors.Count);
                for (int t = 0; t < 32; t++)
                {
                    Vector3 anchor = Anchors[(first + t) % Anchors.Count];
                    float a = Random.value * Mathf.PI * 2f;
                    float d = verifyTail ? Random.Range(6f, 10f) : t < 12 ? Random.Range(12f, 22f) : Random.Range(6f, 12f);
                    float minDistance = !verifyTail && t < 12 ? 9f : 5f;
                    Vector3 p = anchor + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                    if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 2.5f, NavMesh.AllAreas)) continue;
                    if (Mathf.Abs(hit.position.y - anchor.y) > 3f) continue; // same floor
                    bool tooClose = false;
                    foreach (Vector3 q in Anchors) if ((q - hit.position).sqrMagnitude < minDistance * minDistance) { tooClose = true; break; }
                    if (tooClose) continue;
                    // Must be able to walk to the squad from there (not another sealed closet or a closed sector).
                    if (!NavMesh.CalculatePath(hit.position, anchor, NavMesh.AllAreas, path)
                        || path.status != NavMeshPathStatus.PathComplete) continue;
                    if (verifyTail && t < 20 && NavMesh.Raycast(hit.position, anchor, out _, NavMesh.AllAreas)) continue;
                    if (e.Relocate(hit.position)) { moved++; break; }
                }
                if (verifyTail) Track(e, tracked ? prior.Attempts + 1 : 1);
            }
            _cullBuffer.Clear();
            return moved;
        }

        private void Track(Enemy e, int attempts) =>
            _tail[e] = new TailCheck { Slot = e.SlotId, Position = e.transform.position, Attempts = attempts };

        public void Tick(double now)
        {
            // A map teardown can return enemies to the pool without awarding a kill.
            _alive.RemoveWhere(e => !e || !e.isActiveAndEnabled || !e.IsAlive);
            if (_plan == null) return;
            if (AllSpawned)
            {
                if (Alive == 0 || Alive > TailSize) _tail.Clear();
                else if (_tail.Count == 0)
                {
                    foreach (Enemy enemy in _alive) Track(enemy, 0);
                    _checkPathsAt = now + TailGrace;
                }
                else if (now >= _checkPathsAt)
                {
                    _checkPathsAt = now + VerifyDelay;
                    int moved = Regroup(unreachableOnly: true, verifyTail: true);
                    if (moved > 0) GameLog.Info("Waves", $"Relocated {moved} of {Alive} remaining. Verifying pursuit in {VerifyDelay} s.");
                }
                return;
            }
            if (now < _nextSpawnAt) return;
            EnemyManager manager = EnemyManager.Current;
            if (manager == null || _points.Count == 0) return;
            CollectPlayers();
            if (_players.Count == 0) return; // nobody to fight; wait

            _nextSpawnAt = now + SpawnInterval;
            int room = Mathf.Min(_plan.Concurrency - _alive.Count, manager.MaxAlive - manager.AliveCount);
            QueueBlocked = room <= 0;
            int burst = Mathf.Clamp(room / 8 + 1, 0, MaxBurst);
            for (int i = 0; i < burst && room > 0 && !AllSpawned; i++)
            {
                if (!TrySpawnNext(manager, now)) break;
                room--;
            }
        }

        private bool TrySpawnNext(EnemyManager manager, double now)
        {
            string id = _plan.Spawns[_next];
            if (!_definitions.TryGetValue(id, out EnemyDefinition def))
            {
                GameLog.Warn("Waves", $"unknown enemy '{id}' in plan, skipped.");
                SkipCurrent();
                return true;
            }

            int point;
            bool pairSecond = false;
            if (_sheltered > 0)
            {
                pairSecond = _pairPoint >= 0 && _pairPoint < _points.Count;
                point = pairSecond ? _pairPoint : PickBreach(now);
                if (point < 0) return false; // every closet near the squad just sent one; wait for the next tick
            }
            else
            {
                int group = _activeGroups.Count > 0 ? _activeGroups[_groupCursor++ % _activeGroups.Count] : int.MinValue;
                point = PickPoint(group, MinPlayerDistance);
                if (point < 0) point = PickPoint(int.MinValue, MinPlayerDistance); // this direction has nothing usable; try any
                // Small open areas: accept closer points rather than skipping enemies.
                if (point < 0) point = PickPoint(int.MinValue, CloseMinPlayerDistance);
            }
            Enemy enemy = null;
            if (point >= 0)
            {
                Vector3 pos = _points[point].Position;
                // The second of a pair stands beside the first.
                if (pairSecond) pos += new Vector3(_rng.Range(-0.7f, 0.7f), 0f, _rng.Range(-0.7f, 0.7f));
                Vector3 toPlayer = NearestPlayer(pos) - pos;
                float yaw = toPlayer.sqrMagnitude > 0.01f ? Mathf.Atan2(toPlayer.x, toPlayer.z) * Mathf.Rad2Deg : 0f;
                float health = _plan.HealthScale;
                // Specimens and hunters are one enemy for the whole squad, so they get tougher per player instead.
                if (def.Role == EnemyRole.Boss || def.Role == EnemyRole.Hunter) health *= SpecimenRules.PlayerHealthScale(_players.Count);
                // Closets are 4 m cells behind a wall: a small search radius keeps an enemy from being snapped
                // through the wall into the room when the closet has no NavMesh.
                enemy = manager.Spawn(def, pos, yaw, health, _plan.TraitsAt(_next),
                    def.IsBoss ? _plan.BossModifiers : SpecimenModifiers.None, _points[point].Sheltered ? 1.2f : 3f);
            }
            if (enemy == null)
            {
                if (++_attempts >= MaxAttempts)
                {
                    GameLog.Warn("Waves", $"could not place '{id}' after {MaxAttempts} tries, skipped.");
                    SkipCurrent();
                }
                return false;
            }
            enemy.Alert(); // surge enemies come for the squad, however far away they spawn
            SpawnPoint sp = _points[point];
            if (sp.Sheltered)
            {
                enemy.HomeBlocker = sp.Blocker;
                // One at a time per barricade, sometimes two, then the closet rests a few seconds.
                _busyUntil[point] = now + _rng.Range(BreachGapMin, BreachGapMax);
                _pairPoint = !pairSecond && _rng.NextFloat() < BreachPairChance ? point : -1;
            }
            _alive.Add(enemy);
            _next++;
            _attempts = 0;
            return true;
        }

        /// <summary>
        /// Spawns extra enemies around <paramref name="center"/> that count toward the surge (Specimen summons,
        /// Splitting variants). Ignores the surge's concurrency but not the global cap. Returns how many spawned.
        /// </summary>
        public int SpawnNear(EnemyDefinition def, Vector3 center, int count, float minRadius = 1f, float maxRadius = 4f,
            List<Enemy> spawnedInto = null, bool requireRoute = false)
        {
            NavMeshPath path = null;
            if (requireRoute)
            {
                CollectAnchors();
                if (Anchors.Count == 0) return 0;
                path = new NavMeshPath();
            }
            EnemyManager manager = EnemyManager.Current;
            if (manager == null || def == null) return 0;
            float health = _plan != null ? _plan.HealthScale : 1f;
            int spawned = 0;
            for (int i = 0; i < count; i++)
            {
                float angle = _rng.Range(0f, Mathf.PI * 2f);
                float dist = _rng.Range(minRadius, maxRadius);
                Vector3 pos = center + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);
                if (requireRoute)
                {
                    if (!NavMesh.SamplePosition(pos, out var hit, 3f, NavMesh.AllAreas)) continue;
                    if (!CanReachSquad(hit.position, path)) continue;
                    pos = hit.position;
                }
                Enemy e = manager.Spawn(def, pos, angle * Mathf.Rad2Deg, health);
                if (e == null) continue;
                e.Alert();
                _alive.Add(e);
                spawnedInto?.Add(e);
                spawned++;
            }
            return spawned;
        }

        /// <summary>
        /// Lull ambush: spawns at the closest spawn points the squad can't see (breach closets on generated maps), at
        /// least <see cref="CloseMinPlayerDistance"/> away. They count toward the coming surge. Returns how many spawned.
        /// </summary>
        public int SpawnAmbush(EnemyDefinition def, int count, List<Enemy> spawnedInto = null, bool requireRoute = false)
        {
            NavMeshPath path = null;
            if (requireRoute)
            {
                CollectAnchors();
                if (Anchors.Count == 0) return 0;
                path = new NavMeshPath();
            }
            EnemyManager manager = EnemyManager.Current;
            if (manager == null || def == null || _points.Count == 0) return 0;
            CollectPlayers();
            int spawned = 0;
            for (int i = 0; i < count; i++)
            {
                int index = PickPoint(int.MinValue, CloseMinPlayerDistance);
                if (index < 0) break;
                Vector3 jitter = new Vector3(_rng.Range(-0.8f, 0.8f), 0f, _rng.Range(-0.8f, 0.8f));
                Vector3 pos = _points[index].Position + jitter;
                Vector3 toward = NearestPlayer(pos) - pos;
                float yaw = Mathf.Atan2(toward.x, toward.z) * Mathf.Rad2Deg;
                Enemy e = manager.Spawn(def, pos, yaw, _plan != null ? _plan.HealthScale : 1f);
                if (e == null) continue;
                e.Alert();
                e.HomeBlocker = _points[index].Blocker;
                _alive.Add(e);
                spawnedInto?.Add(e);
                spawned++;
            }
            return spawned;
        }

        private void SkipCurrent()
        {
            _pairPoint = -1;
            _next++;
            _attempts = 0;
            Skipped++;
        }

        /// <summary>
        /// Best point in <paramref name="group"/> (any group for int.MinValue): far enough from every player,
        /// hidden from them if possible, and otherwise as close to the action as allowed. A little randomness
        /// among the top three keeps enemies from queueing on a single spot.
        /// </summary>
        private int PickPoint(int group, float minDistance)
        {
            _candidates.Clear();
            _scores.Clear();
            float minSq = minDistance * minDistance;
            for (int i = 0; i < _points.Count; i++)
            {
                SpawnPoint p = _points[i];
                if (group != int.MinValue && p.Group != group) continue;
                float nearestSq = float.MaxValue;
                bool seen = false;
                for (int k = 0; k < _players.Count; k++)
                {
                    float sq = (_players[k] - p.Position).sqrMagnitude;
                    if (sq < nearestSq) nearestSq = sq;
                }
                if (nearestSq < minSq) continue;
                for (int k = 0; k < _players.Count && !seen; k++)
                    seen = !Physics.Linecast(_players[k] + Vector3.up * EyeHeight, p.Position + Vector3.up * ChestHeight,
                        ~(1 << 2), QueryTriggerInteraction.Ignore);
                // Lower is better: distance, plus a large penalty for being in plain view.
                _candidates.Add(i);
                _scores.Add(Mathf.Sqrt(nearestSq) + (seen ? 1000f : 0f));
            }
            if (_candidates.Count == 0) return -1;

            // Partial selection sort for the best three.
            int top = Mathf.Min(3, _candidates.Count);
            for (int a = 0; a < top; a++)
            {
                int best = a;
                for (int b = a + 1; b < _candidates.Count; b++)
                    if (_scores[b] < _scores[best]) best = b;
                (_scores[a], _scores[best]) = (_scores[best], _scores[a]);
                (_candidates[a], _candidates[best]) = (_candidates[best], _candidates[a]);
            }
            // Only pick among the top entries that share the best one's visibility.
            bool bestSeen = _scores[0] >= 1000f;
            int usable = 1;
            while (usable < top && (_scores[usable] >= 1000f) == bestSeen) usable++;
            return _candidates[_rng.Range(0, usable)];
        }

        /// <summary>Generated maps: a resting breach closet near the squad (see <see cref="BreachSpawns"/>), or -1 while all near ones are busy.</summary>
        private int PickBreach(double now)
        {
            _breachDistances.Clear();
            for (int i = 0; i < _points.Count; i++)
            {
                SpawnPoint p = _points[i];
                if (!p.Sheltered || now < _busyUntil[i]) { _breachDistances.Add(-1f); continue; }
                float nearest = float.MaxValue;
                for (int k = 0; k < _players.Count; k++)
                {
                    Vector3 d = _players[k] - p.Position;
                    d.y = 0f;
                    nearest = Mathf.Min(nearest, d.magnitude);
                }
                _breachDistances.Add(nearest);
            }
            return BreachSpawns.Pick(_breachDistances, _rng, _breachScratch);
        }

        private void CollectPlayers()
        {
            _players.Clear();
            foreach (ISquadMember m in SquadMembers.All)
            {
                if (m == null || (m is UnityEngine.Object o && !o) || m.Disconnected || m.Life != LifeState.Alive || !m.Body) continue;
                _players.Add(m.Body.position);
            }
            if (SquadMembers.All.Count != 0) return;
            IReadOnlyList<ICombatTarget> targets = CombatTargets.All;
            for (int i = 0; i < targets.Count; i++)
            {
                ICombatTarget t = targets[i];
                if (t == null || !t.IsTargetable || t.TargetTransform == null) continue;
                _players.Add(t.TargetTransform.position);
            }
        }

        private Vector3 NearestPlayer(Vector3 from)
        {
            Vector3 best = from;
            float bestSq = float.MaxValue;
            foreach (Vector3 p in _players)
            {
                float sq = (p - from).sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    best = p;
                }
            }
            return best;
        }
    }
}
