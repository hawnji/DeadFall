using Deadfall.Rules.Combat;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Deadfall.Enemies
{
    /// <summary>
    /// Plays the animation clips baked into the rigged zm_* zombie models (build_models.py, "rigged zombies"): an
    /// Idle / Walk / Run blend driven by how fast the enemy actually moves, and Attack, Hit, Spit, Convulse and Death
    /// sampled from the brain state's progress, so wind-ups line up with the hit frames exactly. It reads only state and
    /// position (like <see cref="EnemyRig"/>), so client mirrors animate the same as the host's enemies.
    /// <para>
    /// Clips are sampled with a manually evaluated PlayableGraph (no Animator Controller asset): each clip's time is set
    /// directly every frame and weights cross-fade over <see cref="Fade"/> seconds.
    /// </para>
    /// </summary>
    public sealed class ZombieAnimator : MonoBehaviour, IEnemyRig
    {
        private enum Clip { Idle, Walk, Run, Attack, Hit, Spit, Convulse, Death, Charge }

        private static readonly string[] Names = { "Idle", "Walk", "Run", "Attack", "Hit", "Spit", "Convulse", "Death", "Charge" };
        private const int Count = 9;
        private const float FarSqr = 55f * 55f;
        private const float FarInterval = 0.25f;
        private const float Fade = 0.14f;
        // Ground speed each locomotion clip was authored for at the 1.8 m reference height (two steps per cycle).
        private const float WalkSpeedRef = 1.2f;
        private const float RunSpeedRef = 3.4f;
        // Where the brain's wind-ups end inside the one-shot clips (the strike / spit frame).
        private float _attackStrike = 0.42f;
        private float _walkStride, _runStride;
        private float _spitRelease = 0.6f;
        private bool _detonates, _chargeRecovery;

        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private readonly AnimationClipPlayable[] _play = new AnimationClipPlayable[Count];
        private readonly float[] _length = new float[Count];
        private readonly bool[] _has = new bool[Count];
        private readonly float[] _weight = new float[Count];
        private readonly float[] _target = new float[Count];
        private readonly float[] _time = new float[Count];

        private float _scale = 1f;
        private float _speed;
        private float _phase;
        private float _deadTime;
        private float _farTimer;
        private bool _wasAlive = true;
        private Vector3 _lastPos;
        private bool _hasLast;
        private float _seed;

        public bool HandlesPose => true;

        /// <summary>Clip name from an imported take ("zm_standard|Walk" or "Walk"), without the armature prefix.</summary>
        public static string ClipKey(string takeName)
        {
            if (string.IsNullOrEmpty(takeName)) return string.Empty;
            int bar = takeName.LastIndexOf('|');
            return bar >= 0 ? takeName.Substring(bar + 1) : takeName;
        }

        /// <summary>
        /// Adds the animator to a spawned zm_* model when its clips are there (at least Idle and Walk); returns null
        /// otherwise so the caller can fall back. <paramref name="height"/> is the definition's height: locomotion
        /// playback speed scales with it.
        /// </summary>
        public static ZombieAnimator Bind(GameObject model, string modelId, float height)
        {
            if (model == null || string.IsNullOrEmpty(modelId)) return null;
            AnimationClip[] clips = Resources.LoadAll<AnimationClip>("Models/" + modelId);
            var found = new AnimationClip[Count];
            foreach (AnimationClip c in clips)
            {
                if (c == null || c.name.StartsWith("__preview__", System.StringComparison.Ordinal)) continue;
                string key = ClipKey(c.name);
                for (int i = 0; i < Count; i++) if (key == Names[i]) found[i] = c;
            }
            if (found[(int)Clip.Idle] == null || found[(int)Clip.Walk] == null) return null;

            Animator animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // The skinned bounds come from the rest pose; the death fall leaves them, so pad them out.
            foreach (SkinnedMeshRenderer smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Bounds b = smr.localBounds;
                b.Expand(b.size.magnitude * 0.8f);
                smr.localBounds = b;
            }

            var z = model.AddComponent<ZombieAnimator>();
            z.Build(animator, found, height, modelId);
            return z;
        }

        private void Build(Animator animator, AnimationClip[] clips, float height, string modelId)
        {
            // Distances and contact key from character_motion.py. Enemy applies its
            // width/depth scale after Bind, so sample the actual scale in Locomotion.
            switch (modelId)
            {
                case "zm_standard": _walkStride = 1.02f; _runStride = 1.95f; break;
                case "zm_lean": _walkStride = 1.42f; _runStride = 2.86f; break;
                case "zm_stalker": _walkStride = 1.19f; _runStride = 2.39f; break;
                case "zm_plated": _walkStride = 1.18f; _runStride = 2.26f; break;
            }
            if (_walkStride > 0f) _attackStrike = 11f / 27f;
            // Motion.blend uses a separate contact marker for each take at 30 fps.
            switch (modelId)
            {
                case "zm_goliath": SetMotion(1.28847f, 2.33022f, 30, 66); break;
                case "zm_bloated": SetMotion(.81105f, 1.62210f, 21, 21); _detonates = true; break;
                case "zm_spitter": SetMotion(.94047f, 1.76849f, 15, 36); _spitRelease = 24f / 42f; break;
                case "zm_alpha": SetMotion(1.29077f, 2.36257f, 15, 36); break;
                case "zm_specimen": SetMotion(1.77367f, 3.24614f, 21, 48); _spitRelease = 30f / 54f; break;
                case "zm_orderly": SetMotion(1.64564f, 3.02533f, 18, 42); break;
                case "zm_crawler": SetMotion(.83606f, 1.17884f, 6, 18); break;
                case "zm_brood": SetMotion(1.61090f, 2.27137f, 24, 54); _spitRelease = 27f / 48f; break;
            }
            _scale = Mathf.Max(0.3f, height / 1.8f);
            _seed = Random.value * 10f;
            _graph = PlayableGraph.Create("Zombie " + name);
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(_graph, "Zombie", animator);
            _mixer = AnimationMixerPlayable.Create(_graph, Count);
            output.SetSourcePlayable(_mixer);
            for (int i = 0; i < Count; i++)
            {
                if (clips[i] == null) continue;
                _play[i] = AnimationClipPlayable.Create(_graph, clips[i]);
                _play[i].SetApplyFootIK(false);
                _graph.Connect(_play[i], 0, _mixer, i);
                _length[i] = Mathf.Max(0.05f, clips[i].length);
                _has[i] = true;
            }
            _graph.Play();
            Reset();
        }

        private void SetMotion(float walk, float run, int contact, int frames)
        {
            _walkStride = walk;
            _runStride = run;
            _attackStrike = (float)contact / frames;
        }

        // Resolve contact before synchronous damage and FX callbacks, even on a skipped render tick.
        internal void Contact(bool ranged)
        {
            Clip clip = ranged ? Clip.Spit : Clip.Attack;
            if (!_has[(int)clip]) return;
            for (int i = 0; i < Count; i++) _weight[i] = 0f;
            _weight[(int)clip] = 1f;
            _time[(int)clip] = (ranged ? _spitRelease : _attackStrike) * Len(clip);
            Apply();
        }

        private void OnDestroy()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }

        public void Reset()
        {
            // Unity can invoke Reset when the component is added, before Build.
            if (!_graph.IsValid()) return;
            _chargeRecovery = false;
            _speed = 0f;
            _phase = Random.value;
            _deadTime = 0f;
            _wasAlive = true;
            _hasLast = false;
            _farTimer = 0f;
            for (int i = 0; i < Count; i++) _weight[i] = _target[i] = _time[i] = 0f;
            _weight[(int)Clip.Idle] = 1f;
            Apply();
        }

        public void Tick(Vector3 position, EnemyState state, float progress, bool alive, float now, float dt, Vector3 viewer)
        {
            if (dt <= 0f || !_graph.IsValid()) return;
            if (_hasLast)
            {
                Vector3 d = position - _lastPos;
                d.y = 0f;
                float raw = d.magnitude / dt;
                if (raw > 30f) raw = 0f; // teleport or snap
                _speed = Mathf.Lerp(_speed, raw, 1f - Mathf.Exp(-10f * dt));
            }
            _lastPos = position;
            _hasLast = true;
            if (!alive)
            {
                if (_wasAlive) _deadTime = 0f;
                _deadTime += dt;
            }
            _wasAlive = alive;

            if (state != EnemyState.AttackRecover) _chargeRecovery = state == EnemyState.Charge;
            float p = Mathf.Clamp01(progress);
            for (int i = 0; i < Count; i++) _target[i] = 0f;
            if (!alive) OneShot(Clip.Death, Mathf.Min(_deadTime, Len(Clip.Death)) / Len(Clip.Death));
            else
            {
                switch (state)
                {
                    case EnemyState.AttackWindup: OneShot(Clip.Attack, _attackStrike * p); break;
                    case EnemyState.AttackRecover when _chargeRecovery: OneShot(Clip.Hit, p); break;
                    case EnemyState.AttackRecover: OneShot(Clip.Attack, _attackStrike + (1f - _attackStrike) * p); break;
                    case EnemyState.ChargeWindup:
                        if (_has[(int)Clip.Spit]) OneShot(Clip.Spit, _spitRelease * .65f * p);
                        else OneShot(Clip.Attack, _attackStrike * .55f * p);
                        break;
                    case EnemyState.RangedWindup: OneShot(Clip.Spit, _spitRelease * p); break;
                    case EnemyState.RangedRecover: OneShot(Clip.Spit, _spitRelease + (1f - _spitRelease) * p); break;
                    case EnemyState.Stagger: OneShot(Clip.Hit, p); break;
                    case EnemyState.ExplodeWindup:
                        if (_detonates) { OneShot(Clip.Attack, p); break; }
                        Clip c = Pick(Clip.Convulse);
                        _target[(int)c] = 1f;
                        _time[(int)c] = Mathf.Repeat(now * (1f + p), Len(c));
                        break;
                    default: Locomotion(state == EnemyState.Charge, dt, now); break;
                }
            }

            // Out of sight range: keep the bookkeeping, but pose only a few times a second.
            if (alive && (position - viewer).sqrMagnitude > FarSqr)
            {
                _farTimer -= dt;
                if (_farTimer > 0f) return;
                _farTimer = FarInterval;
                dt = Mathf.Max(dt, FarInterval);
            }

            float step = dt / Fade;
            for (int i = 0; i < Count; i++) _weight[i] = Mathf.MoveTowards(_weight[i], _target[i], step);
            Apply();
        }

        private void Locomotion(bool charging, float dt, float now)
        {
            float walkV = WalkSpeedRef * _scale, runV = RunSpeedRef * _scale;
            float moving = Mathf.Clamp01(_speed / (0.3f * walkV));
            float run = charging ? 1f : Mathf.Clamp01((_speed - walkV * 1.25f) / Mathf.Max(0.1f, runV * 0.75f - walkV * 1.25f));
            if (!_has[(int)Clip.Run]) run = 0f;
            float v = Mathf.Max(_speed, 0.4f * walkV);
            float walkRate = v / walkV / Len(Clip.Walk);
            float runRate = v / runV / Len(Clip.Run);
            float rate = Mathf.Lerp(walkRate, runRate, run);
            if (_walkStride > 0f)
            {
                float stride = Mathf.Lerp(_walkStride, _runStride, run) * Mathf.Abs(transform.lossyScale.z);
                rate = _speed / Mathf.Max(0.1f, stride);
            }
            _phase = Mathf.Repeat(_phase + dt * rate, 1f);

            if (charging && _has[(int)Clip.Charge])
            {
                _target[(int)Clip.Charge] = 1f;
                _time[(int)Clip.Charge] = _phase * Len(Clip.Charge);
                return;
            }
            _target[(int)Clip.Idle] += 1f - moving;
            _target[(int)Clip.Walk] += moving * (1f - run);
            if (_has[(int)Clip.Run]) _target[(int)Clip.Run] += moving * run;
            _time[(int)Clip.Idle] = Mathf.Repeat(now + _seed, Len(Clip.Idle));
            _time[(int)Clip.Walk] = _phase * Len(Clip.Walk);
            _time[(int)Clip.Run] = _phase * Len(Clip.Run);
        }

        private void OneShot(Clip clip, float normalized)
        {
            Clip c = Pick(clip);
            _target[(int)c] = 1f;
            _time[(int)c] = c == clip ? Mathf.Clamp01(normalized) * Len(c) : Mathf.Repeat(_time[(int)c], Len(c));
        }

        private Clip Pick(Clip clip) => _has[(int)clip] ? clip : Clip.Idle;

        private float Len(Clip c) => _has[(int)c] ? _length[(int)c] : 1f;

        private void Apply()
        {
            float total = 0f;
            for (int i = 0; i < Count; i++) if (_has[i]) total += _weight[i];
            if (total <= 0.0001f)
            {
                _weight[(int)Clip.Idle] = 1f;
                total = 1f;
            }
            for (int i = 0; i < Count; i++)
            {
                if (!_has[i]) continue;
                _mixer.SetInputWeight(i, _weight[i] / total);
                _play[i].SetTime(_time[i]);
            }
            _graph.Evaluate(0f);
        }
    }
}
