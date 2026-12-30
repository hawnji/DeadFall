using System;
using Deadfall.Combat;
using Deadfall.Core;
using Deadfall.Game;
using Deadfall.Rules.Combat;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Deadfall.DebugTools
{
    /// <summary>
    /// How another player looks on this machine during the networking spike: a coloured capsule with a
    /// head and a gun barrel that follows their aim. It has no colliders, so it never blocks shots or
    /// movement. Positions are smoothed toward the latest state; real interpolation arrives with M11.
    /// </summary>
    public sealed class RemotePlayerProxy : MonoBehaviour, ICombatTarget, IDamageable, ISquadMember, IChannelInteractable, INearbyInteractable
    {
        private const float PositionSharpness = 18f;
        private const float RotationSharpness = 22f;
        private const float SnapDistance = 5f;
        private const float StandEye = 1.68f;
        private const float CrouchEye = 1.05f;

        private Transform _body;
        private Transform _bodyModel;
        private GameObject _weaponModel;
        private WeaponDefinition _weaponShown;
        private WeaponTier _shownTier;
        private bool _hasModels;

        /// <summary>Where the held weapon's model origin sits under the aim (matches player_head's hands).</summary>
        private static readonly Vector3 WeaponAnchor = new Vector3(0.25f, -0.27f, 0.18f);
        private Transform _aim;
        // Animation rig (player_body / player_head children): legs, torso and the arms holding the weapon.
        private Transform _thighL, _thighR, _shinL, _shinR, _torso, _arms;
        private Vector3 _armsRest;
        // Skinned player_body (generated model on the zombie skeleton): spine and chest carry the aim, the neck undoes
        // the sprint lean, and the weapon hangs from the WeaponMount empty under the Chest bone.
        private bool _skinned;
        private Transform _chest, _neck, _weaponMount;
        private Quaternion _restChest, _restNeck, _cChest, _cNeck, _mountRest;
        // Bind pose in Tools/Blender/soldier.py rig().
        private const float HoldYaw = 22f, HoldPitch = 25f, StockLength = 0.292f;
        private ArmGrip _leftGrip, _rightGrip;
        private Transform _footL, _footR;
        private Quaternion _restFootL, _restFootR, _cFootL, _cFootR;
        private Vector3 _stockRest;

        // Bind both wrists relative to the weapon, then solve each elbow with an outward pole.
        private sealed class ArmGrip
        {
            private readonly Transform _upper, _lower, _hand;
            private readonly Vector3 _wrist, _pole;
            private readonly Quaternion _rotation, _upperRest, _lowerRest;
            private readonly float _a, _b;

            public ArmGrip(Transform body, string side, float sign, Vector3 origin, Quaternion rotation)
            {
                _upper = FindChild(body, "UpperArm." + side);
                _lower = FindChild(body, "LowerArm." + side);
                _hand = FindChild(body, "Hand." + side);
                if (_upper == null || _lower == null || _hand == null) return;
                _upperRest = _upper.localRotation;
                _lowerRest = _lower.localRotation;
                _wrist = Quaternion.Inverse(rotation) * (_hand.position - origin);
                _rotation = Quaternion.Inverse(rotation) * _hand.rotation;
                _a = Vector3.Distance(_upper.position, _lower.position);
                _b = Vector3.Distance(_lower.position, _hand.position);
                _pole = new Vector3(sign * 0.75f, -1f, -0.35f);
            }

            public void Solve(Transform gun, Quaternion facing)
            {
                if (_a <= 0f || _b <= 0f) return;
                _upper.localRotation = _upperRest;
                _lower.localRotation = _lowerRest;
                Vector3 reach = gun.TransformPoint(_wrist) - _upper.position;
                Vector3 axis = reach.normalized;
                float d = Mathf.Clamp(reach.magnitude, Mathf.Abs(_a - _b) + 0.001f, _a + _b - 0.001f);
                float along = (d * d + _a * _a - _b * _b) / (2f * d);
                Vector3 bend = Vector3.ProjectOnPlane(facing * _pole, axis).normalized;
                Vector3 elbow = axis * along + bend * Mathf.Sqrt(Mathf.Max(0f, _a * _a - along * along));
                _upper.rotation = Quaternion.FromToRotation(_lower.position - _upper.position, elbow) * _upper.rotation;
                _lower.rotation = Quaternion.FromToRotation(_hand.position - _lower.position, axis * d - elbow) * _lower.rotation;
                _hand.rotation = gun.rotation * _rotation;
            }
        }
        // Per part: rest local rotation and the turn from character axes into the part's parent axes (FBX import can
        // give rig children their own axes), so poses below are written as plain pitch/yaw/roll on the character.
        private Quaternion _restThighL, _restThighR, _restShinL, _restShinR, _restTorso, _restArms;
        private Quaternion _cThighL, _cThighR, _cShinL, _cShinR, _cTorso, _cArms;
        private bool _aiming, _sprinting, _airborne;
        private Vector3 _lastPos, _velocity;
        private float _gait, _aimPose, _sprintPose, _airPose, _crouchPose;
        private Renderer[] _renderers;
        private Vector3 _targetPos;
        private float _targetYaw, _targetPitch;
        private float _yaw, _pitch;
        private bool _crouched, _dead;
        private bool _hasState;
        private float _eyeHeight = StandEye;

        public ulong ClientId { get; private set; }
        public float Health01 { get; private set; } = 1f;
        public bool IsDead => _dead;
        public bool IsDowned => _downed;

        private bool _downed;
        private float _bleed01;
        private float _ghostUntil = -1f;

        // ISquadMember (M11)
        public bool IsLocalMember => false;
        public LifeState Life => _dead ? LifeState.Eliminated : _downed ? LifeState.Downed : LifeState.Alive;
        public float BleedOut01 => _bleed01;
        /// <summary>Dropped mid-run and held for a rejoin (D-16): shown downed in place until then.</summary>
        public bool Disconnected => _ghostUntil >= 0f;
        public Transform Body => transform;
        public Vector3 Eye => transform.position + Vector3.up * (_downed || _dead ? 0.5f : _eyeHeight);
        public float GhostSecondsLeft => Disconnected ? Mathf.Max(0f, _ghostUntil - Time.time) : 0f;

        public void MarkDisconnected(float seconds)
        {
            _ghostUntil = Time.time + seconds;
            _downed = true;
            _hasState = true;
        }

        // Revive (D-01): hold Interact near a downed teammate. No colliders, so it is found by distance.
        public float ChannelSeconds => DownedRules.ReviveSeconds / Mathf.Max(0.1f, PerkMachineDirector.LocalReviveSpeed);
        public bool InReach(Vector3 feet, out float distance)
        {
            distance = Vector3.Distance(feet, transform.position);
            return _downed && !_dead && !Disconnected && distance <= DownedRules.ReviveRange;
        }
        public string InteractPrompt(GameObject interactor) => $"Revive player {ClientId}";
        public bool CanInteract(GameObject interactor) => _downed && !_dead && !Disconnected && SquadLife.Current != null;
        public void Interact(GameObject interactor)
        {
            if (SquadLife.Current != null) SquadLife.Current.RequestRevive(ClientId);
        }
        public void OnChannel(GameObject interactor, bool active)
        {
            if (SquadLife.Current != null) SquadLife.Current.SetReviving(ClientId, active);
        }

        /// <summary>Host: an enemy hit this player. The amount is sent to their machine, which applies it.</summary>
        public event Action<RemotePlayerProxy, float, Vector3, GameObject> DamageRequested;

        // Host enemies hunt remote players through these (ICombatTarget / IDamageable).
        public Transform TargetTransform => transform;
        public bool IsTargetable => _hasState && !_dead && !_downed && isActiveAndEnabled;
        public IDamageable Damageable => this;
        public bool IsAlive => !_dead && !_downed;
        public float DamageReduction => 0f; // the owner applies their own reduction

        public float ApplyDamage(in DamageInfo info)
        {
            if (_dead || _downed || info.Amount <= 0f) return 0f;
            float amount = info.Amount * DamageModifiers.For(info, gameObject);
            if (amount <= 0f) return 0f;
            DamageRequested?.Invoke(this, amount, info.Direction, info.Source);
            return amount;
        }

        private void OnEnable()
        {
            CombatTargets.Register(this);
            SquadMembers.Register(this);
            NearbyInteractables.Register(this);
        }

        private void OnDisable()
        {
            CombatTargets.Unregister(this);
            SquadMembers.Unregister(this);
            NearbyInteractables.Unregister(this);
        }
        /// <summary>Latest reported eye position (unsmoothed), used by the host to validate hit claims.</summary>
        public Vector3 EyePosition => _targetPos + Vector3.up * (_crouched ? CrouchEye : StandEye);

        public static RemotePlayerProxy Create(ulong clientId, Transform parent)
        {
            var root = new GameObject($"RemotePlayer_{clientId}");
            root.transform.SetParent(parent, false);
            Color color = ColorFor(clientId);

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Object.Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            body.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);
            SandboxBootstrap.Tint(body, color);

            var aim = new GameObject("Aim").transform;
            aim.SetParent(root.transform, false);
            aim.localPosition = new Vector3(0f, StandEye, 0f);

            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head";
            Object.Destroy(head.GetComponent<Collider>());
            head.transform.SetParent(aim, false);
            head.transform.localScale = Vector3.one * 0.34f;
            SandboxBootstrap.Tint(head, color * 0.8f);

            GameObject visor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visor.name = "Visor";
            Object.Destroy(visor.GetComponent<Collider>());
            visor.transform.SetParent(aim, false);
            visor.transform.localPosition = new Vector3(0f, 0.02f, 0.15f);
            visor.transform.localScale = new Vector3(0.26f, 0.08f, 0.08f);
            SandboxBootstrap.Tint(visor, new Color(0.1f, 0.1f, 0.12f));

            GameObject gun = GameObject.CreatePrimitive(PrimitiveType.Cube);
            gun.name = "Gun";
            Object.Destroy(gun.GetComponent<Collider>());
            gun.transform.SetParent(aim, false);
            gun.transform.localPosition = new Vector3(0.25f, -0.25f, 0.35f);
            gun.transform.localScale = new Vector3(0.08f, 0.1f, 0.6f);
            SandboxBootstrap.Tint(gun, new Color(0.2f, 0.2f, 0.22f));

            var proxy = root.AddComponent<RemotePlayerProxy>();
            proxy.ClientId = clientId;
            root.AddComponent<PlayerIdentity>().SetRemote(clientId);
            proxy._body = body.transform;
            proxy._aim = aim;
            // Blender models (T-58): the body follows crouching, the head/arms/rifle pitch with the aim.
            Color accent = color;
            GameObject bodyModel = ModelLibrary.Spawn("player_body", root.transform, slot => ModelLibrary.SlotFromAccent(slot, accent));
            bool skinned = bodyModel != null && FindChild(bodyModel.transform, "Hips") != null;
            GameObject headModel = skinned ? null : ModelLibrary.Spawn("player_head", aim, slot => ModelLibrary.SlotFromAccent(slot, accent));
            if (bodyModel != null && (skinned || headModel != null))
            {
                proxy._bodyModel = bodyModel.transform;
                proxy._hasModels = true;
                if (skinned) proxy.BindSkeleton(bodyModel.transform);
                else proxy.BindRig(bodyModel.transform, headModel.transform);
                proxy.SetWeapon(WeaponCatalog.HalberdAR); // until their first state message says otherwise
                body.GetComponent<Renderer>().enabled = false;
                head.GetComponent<Renderer>().enabled = false;
                visor.GetComponent<Renderer>().enabled = false;
                gun.GetComponent<Renderer>().enabled = false;
            }
            else
            {
                if (bodyModel != null) Object.Destroy(bodyModel);
                if (headModel != null) Object.Destroy(headModel);
            }
            proxy._renderers = root.GetComponentsInChildren<Renderer>();
            // Outlined only while downed (hold F to revive).
            InteractGlow.Add(root, InteractGlow.Objectives, () => proxy.CanInteract(null));
            return proxy;
        }

        private static Color ColorFor(ulong id)
        {
            Color[] palette =
            {
                new Color(0.25f, 0.55f, 0.95f), new Color(0.95f, 0.6f, 0.2f),
                new Color(0.6f, 0.35f, 0.9f), new Color(0.3f, 0.8f, 0.75f),
            };
            return palette[(int)(id % (ulong)palette.Length)];
        }

        /// <summary>Shows the model of the weapon this teammate is holding (null keeps the current one).</summary>
        public void SetWeapon(WeaponDefinition def, WeaponTier tier = WeaponTier.Standard)
        {
            if (!_hasModels) return;
            if (_weaponModel) _weaponModel.SetActive(def != null);
            if (def == null || (def == _weaponShown && _shownTier == tier)) return;
            _shownTier = tier;
            if (_weaponModel != null) Destroy(_weaponModel);
            _weaponShown = def;
            Transform holder = _skinned ? (_weaponMount != null ? _weaponMount : _chest) : _arms != null ? _arms : _aim;
            _weaponModel = ModelLibrary.Spawn(def.ContentId.Replace('.', '_'), holder, slot => ModelLibrary.SlotFromAccent(slot, def.PlaceholderColor));
            WeaponFinish.Apply(_weaponModel, tier);
            if (_weaponModel != null && _skinned)
            {
                // At low ready in both hands: turned left and angled down at rest (the chest then carries the aim).
                _weaponModel.transform.localRotation = _mountRest * Quaternion.Euler(HoldPitch, -HoldYaw, 0f);
                if (_weaponMount == null) _weaponModel.transform.localPosition = _mountRest * new Vector3(0.2f, -0.05f, 0.2f);
            }
            else if (_weaponModel != null && _arms != null)
            {
                // Under the arms so it moves with them; placed as if the arms were at rest.
                Quaternion restWorld = _arms.parent.rotation * _restArms;
                Vector3 restPos = _arms.parent.TransformPoint(_armsRest);
                _weaponModel.transform.localRotation = Quaternion.Inverse(restWorld) * _aim.rotation;
                _weaponModel.transform.localPosition = Quaternion.Inverse(restWorld) * (_aim.TransformPoint(WeaponAnchor) - restPos);
            }
            else if (_weaponModel != null) _weaponModel.transform.localPosition = WeaponAnchor;
            _renderers = GetComponentsInChildren<Renderer>();
        }

        private static Transform FindChild(Transform root, string childName)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == childName) return t;
            return null;
        }

        /// <summary>Finds the rig children; each shin goes under its thigh so the knee follows the hip.</summary>
        private void BindRig(Transform body, Transform head)
        {
            _thighL = FindChild(body, "ThighL");
            _thighR = FindChild(body, "ThighR");
            _shinL = FindChild(body, "ShinL");
            _shinR = FindChild(body, "ShinR");
            _torso = FindChild(body, "Torso");
            _arms = FindChild(head, "Arms");
            if (_thighL != null && _shinL != null) _shinL.SetParent(_thighL, true);
            if (_thighR != null && _shinR != null) _shinR.SetParent(_thighR, true);
            Bind(_thighL, transform, out _restThighL, out _cThighL);
            Bind(_thighR, transform, out _restThighR, out _cThighR);
            Bind(_shinL, transform, out _restShinL, out _cShinL);
            Bind(_shinR, transform, out _restShinR, out _cShinR);
            Bind(_torso, transform, out _restTorso, out _cTorso);
            Bind(_arms, _aim, out _restArms, out _cArms);
            if (_arms != null) _armsRest = _arms.localPosition;
        }

        /// <summary>Generated player_body: legs, spine, chest and neck bones of the zombie skeleton (no clips).</summary>
        private void BindSkeleton(Transform body)
        {
            _skinned = true;
            _thighL = FindChild(body, "UpperLeg.L");
            _thighR = FindChild(body, "UpperLeg.R");
            _shinL = FindChild(body, "LowerLeg.L");
            _shinR = FindChild(body, "LowerLeg.R");
            _torso = FindChild(body, "Spine");
            _chest = FindChild(body, "Chest");
            _neck = FindChild(body, "Neck");
            _weaponMount = FindChild(body, "WeaponMount");
            _footL = FindChild(body, "Foot.L");
            _footR = FindChild(body, "Foot.R");
            Bind(_footL, transform, out _restFootL, out _cFootL);
            Bind(_footR, transform, out _restFootR, out _cFootR);
            Bind(_thighL, transform, out _restThighL, out _cThighL);
            Bind(_thighR, transform, out _restThighR, out _cThighR);
            Bind(_shinL, transform, out _restShinL, out _cShinL);
            Bind(_shinR, transform, out _restShinR, out _cShinR);
            Bind(_torso, transform, out _restTorso, out _cTorso);
            Bind(_chest, transform, out _restChest, out _cChest);
            Bind(_neck, transform, out _restNeck, out _cNeck);
            Transform holder = _weaponMount != null ? _weaponMount : _chest;
            _mountRest = holder != null ? Quaternion.Inverse(holder.rotation) * transform.rotation : Quaternion.identity;
            if (_weaponMount != null)
            {
                Quaternion gun = transform.rotation * Quaternion.Euler(HoldPitch, -HoldYaw, 0f);
                Vector3 origin = _weaponMount.position;
                _stockRest = body.InverseTransformPoint(origin - gun * Vector3.forward * StockLength);
                _leftGrip = new ArmGrip(body, "L", -1f, origin, gun);
                _rightGrip = new ArmGrip(body, "R", 1f, origin, gun);
            }
            // Bones move the mesh well outside its import bounds when crouched or lying down.
            foreach (SkinnedMeshRenderer smr in body.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
        }

        private static void Bind(Transform part, Transform frame, out Quaternion rest, out Quaternion c)
        {
            rest = part != null ? part.localRotation : Quaternion.identity;
            c = part != null ? Quaternion.Inverse(part.parent.rotation) * frame.rotation : Quaternion.identity;
        }

        private static void Pose(Transform part, Quaternion rest, Quaternion c, float pitch, float yaw, float roll)
        {
            if (part == null) return;
            part.localRotation = c * Quaternion.Euler(pitch, yaw, roll) * Quaternion.Inverse(c) * rest;
        }

        /// <summary>Pose hints from the owner's state: aiming down sights, sprinting, off the ground.</summary>
        public void SetPose(bool aiming, bool sprinting, bool airborne)
        {
            _aiming = aiming;
            _sprinting = sprinting;
            _airborne = airborne;
        }

        public void SetTarget(Vector3 position, float yaw, float pitch, bool crouched, bool dead, float health01, bool downed = false, float bleed01 = 0f)
        {
            _downed = downed && !dead;
            _bleed01 = Mathf.Clamp01(bleed01);
            _targetPos = position;
            _targetYaw = yaw;
            _targetPitch = pitch;
            _crouched = crouched;
            _dead = dead;
            Health01 = Mathf.Clamp01(health01);
            if (!_hasState || (transform.position - position).sqrMagnitude > SnapDistance * SnapDistance)
            {
                transform.position = position;
                _yaw = yaw;
                _pitch = pitch;
                _hasState = true;
            }
        }

        public void Tick(float dt)
        {
            if (!_hasState) return;
            float kp = 1f - Mathf.Exp(-PositionSharpness * dt);
            float kr = 1f - Mathf.Exp(-RotationSharpness * dt);
            transform.position = Vector3.Lerp(transform.position, _targetPos, kp);
            _yaw = Mathf.LerpAngle(_yaw, _targetYaw, kr);
            _pitch = Mathf.Lerp(_pitch, _targetPitch, kr);
            _eyeHeight = Mathf.Lerp(_eyeHeight, _crouched ? CrouchEye : StandEye, kp);

            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            _aim.localPosition = new Vector3(0f, _eyeHeight, 0f);
            _aim.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            float bodyScale = _eyeHeight / StandEye;
            _body.localScale = new Vector3(0.7f, 0.9f * bodyScale, 0.7f);
            _body.localPosition = new Vector3(0f, 0.9f * bodyScale, 0f);
            if (_bodyModel != null)
            {
                if (_thighL != null && _thighR != null) Animate(dt, bodyScale);
                else _bodyModel.localScale = new Vector3(1f, bodyScale, 1f);
            }

            // Downed players sit low; eliminated (and dropped) players lie down until they come back.
            if (_dead) transform.rotation = Quaternion.Euler(-80f, _yaw, 0f);
            else if (_downed) transform.rotation = Quaternion.Euler(-35f, _yaw, 0f);
        }

        /// <summary>
        /// Procedural animation from the replicated movement: a walk or run cycle from the speed (backwards when
        /// moving backwards), knees tucked in the air, legs folded when crouched, the weapon shouldered when aiming
        /// and lowered across the chest when sprinting.
        /// </summary>
        private void Animate(float dt, float bodyScale)
        {
            Vector3 v = dt > 0f ? (transform.position - _lastPos) / dt : Vector3.zero;
            _lastPos = transform.position;
            if (v.sqrMagnitude > 20f * 20f) v = Vector3.zero; // a snap, not movement
            _velocity = Vector3.Lerp(_velocity, v, 1f - Mathf.Exp(-10f * dt));
            Vector3 flat = new Vector3(_velocity.x, 0f, _velocity.z);
            float speed = _downed || _dead ? 0f : flat.magnitude;
            float forward = Vector3.Dot(flat, transform.forward);
            float k = 1f - Mathf.Exp(-10f * dt);
            _aimPose = Mathf.Lerp(_aimPose, _aiming && !_sprinting ? 1f : 0f, k);
            _sprintPose = Mathf.Lerp(_sprintPose, _sprinting && speed > 3f ? 1f : 0f, k);
            _airPose = Mathf.Lerp(_airPose, _airborne && !_downed && !_dead ? 1f : 0f, k);
            _crouchPose = Mathf.Clamp01((StandEye - _eyeHeight) / (StandEye - CrouchEye));

            // Gait: one full stride per ~1.5 m walking, longer strides running.
            float stride = _skinned ? Mathf.Lerp(Mathf.Lerp(2.12f, 2.7f, _sprintPose), 1.2f, _crouchPose)
                                    : Mathf.Lerp(1.4f, 2.1f, _sprintPose);
            _gait += (forward < -0.2f ? -1f : 1f) * speed / stride * Mathf.PI * 2f * dt * (1f - _airPose);
            float move = Mathf.Clamp01(speed / 2f) * (1f - _airPose);
            float swing = Mathf.Lerp(26f, 46f, _sprintPose) * move * Mathf.Lerp(1f, 0.6f, _crouchPose);
            float knee = Mathf.Lerp(30f, 70f, _sprintPose) * move;
            float sl = Mathf.Sin(_gait), sr = Mathf.Sin(_gait + Mathf.PI);
            // Simple swing for the older segmented player. The skinned rig also controls the ankles.
            float thighL = -swing * sl, thighR = -swing * sr;
            float shinL = knee * Mathf.Max(0f, Mathf.Cos(_gait)) + 4f * move;
            float shinR = knee * Mathf.Max(0f, Mathf.Cos(_gait + Mathf.PI)) + 4f * move;
            // Jump: knees up. Crouch: legs folded under the hips.
            thighL = Mathf.Lerp(thighL, -40f, _airPose) - 70f * _crouchPose;
            thighR = Mathf.Lerp(thighR, -20f, _airPose) - 70f * _crouchPose;
            shinL = Mathf.Lerp(shinL, 75f, _airPose) + 105f * _crouchPose;
            shinR = Mathf.Lerp(shinR, 45f, _airPose) + 105f * _crouchPose;
            float bob = Mathf.Abs(Mathf.Cos(_gait)) * 0.035f * move;
            if (_skinned && _footL != null && _footR != null)
            {
                // Solve ankle contact through the crouch transition, including the boot pitch.
                float step = Mathf.Repeat(_gait / (2f * Mathf.PI), 1f);
                bob = -move * (1f - _crouchPose) * (0.108f + 0.045f * _sprintPose
                    + 0.028f * Mathf.Sin(2f * _gait));
                float drop = 0.4f * _crouchPose - bob;
                float travel = stride * move;
                LegPose(step, travel, drop, out thighL, out shinL, out float footL);
                LegPose(Mathf.Repeat(step + 0.5f, 1f), travel, drop, out thighR, out shinR, out float footR);
                thighL = Mathf.Lerp(thighL, -40f, _airPose);
                thighR = Mathf.Lerp(thighR, -20f, _airPose);
                shinL = Mathf.Lerp(shinL, 75f, _airPose);
                shinR = Mathf.Lerp(shinR, 45f, _airPose);
                Pose(_footL, _restFootL, _cFootL, footL, 0f, 0f);
                Pose(_footR, _restFootR, _cFootR, footR, 0f, 0f);
            }
            Pose(_thighL, _restThighL, _cThighL, thighL, 0f, 0f);
            Pose(_thighR, _restThighR, _cThighR, thighR, 0f, 0f);
            Pose(_shinL, _restShinL, _cShinL, shinL, 0f, 0f);
            Pose(_shinR, _restShinR, _cShinR, shinR, 0f, 0f);

            // Body: bob with each step, lean into a run, drop into the crouch.
            _bodyModel.localScale = Vector3.one;
            _bodyModel.localPosition = new Vector3(0f, bob - 0.4f * _crouchPose, 0f);
            float twist = Mathf.Sin(_gait) * 6f * move * (1f - _aimPose);
            float lean = 10f * _sprintPose + 4f * move + 35f * _crouchPose - 6f * _airPose;
            if (_torso != null) Pose(_torso, _restTorso, _cTorso, lean, twist, 0f);

            // Split the look between neck and spine. Rotate the rifle about the shoulder.
            if (_skinned && _chest != null)
            {
                float bend = _pitch * 0.55f;
                Pose(_chest, _restChest, _cChest, bend - lean * 0.65f, -twist * 0.6f, 0f);
                Pose(_neck, _restNeck, _cNeck, _pitch - bend - lean * 0.35f + 5f * _aimPose, -twist * 0.4f, 8f * _aimPose);
                if (_weaponModel != null && _leftGrip != null)
                {
                    Transform gun = _weaponModel.transform;
                    Quaternion facing = _bodyModel.rotation;
                    Quaternion angle = Quaternion.Euler(HoldPitch * (1f - _aimPose) + 14f * _sprintPose,
                        -HoldYaw * (1f - _aimPose) - 13f * _sprintPose, -9f * _sprintPose);
                    Vector3 stock = Vector3.Lerp(_stockRest, new Vector3(0.088f, 1.513f, 0.061f), _aimPose);
                    stock.z += 0.105f * _crouchPose;
                    Vector3 pivot = new Vector3(0f, 1.35f, 0.02f);
                    Quaternion look = Quaternion.Euler(_pitch, twist * 0.4f, 0f);
                    gun.rotation = facing * look * angle;
                    gun.position = _bodyModel.TransformPoint(pivot + look * (stock - pivot)) + gun.forward * StockLength;
                    _leftGrip.Solve(gun, facing);
                    _rightGrip.Solve(gun, facing);
                }
            }

            // Arms (with the weapon): shouldered toward the eye line when aiming, lowered and angled across the chest
            // when sprinting, with a little sway from the stride.
            if (_arms != null)
            {
                Vector3 aimShift = new Vector3(-0.13f, 0.1f, 0.05f) * _aimPose;
                Vector3 sprintShift = new Vector3(-0.05f, -0.06f, -0.04f) * _sprintPose;
                Vector3 sway = new Vector3(Mathf.Sin(_gait) * 0.015f, Mathf.Abs(Mathf.Sin(_gait)) * 0.012f, 0f) * move * (1f - _aimPose);
                _arms.localPosition = _armsRest + _cArms * (aimShift + sprintShift + sway);
                Pose(_arms, _restArms, _cArms, 30f * _sprintPose, -40f * _sprintPose, 15f * _sprintPose);
            }
        }

        private void LegPose(float phase, float stride, float drop, out float thigh, out float shin, out float foot)
        {
            // player_body bind pose in the sagittal plane: 36 cm down, 8 cm back to the knee.
            float duty = Mathf.Lerp(0.36f, 0.31f, _sprintPose) + 0.16f * _crouchPose;
            float swing = Mathf.Clamp01((phase - duty) / (1f - duty));
            float lift = Mathf.Sin(swing * Mathf.PI);
            lift *= lift * Mathf.Clamp01(stride / 2f);
            float z = stride * (0.5f * duty - phase + Mathf.SmoothStep(0f, 1f, swing)) - 0.025f;
            float y = 0.72f - drop - lift * 0.16f;
            float half = Mathf.Acos(Mathf.Clamp01(Mathf.Sqrt(z * z + y * y) / 0.736f)) * Mathf.Rad2Deg;
            thigh = -(Mathf.Atan2(z, y) * Mathf.Rad2Deg + half + 12f);
            shin = 2f * half + 21f;
            foot = -thigh - shin + lift * 22f;
        }

        private void OnGUI()
        {
            Camera cam = Camera.main;
            if (cam == null || _renderers == null) return;
            Vector3 sp = cam.WorldToScreenPoint(transform.position + Vector3.up * (_eyeHeight + 0.45f));
            if (sp.z <= 0f || sp.z > 60f) return;
            Deadfall.Classes.ClassDefinition cls = Deadfall.Classes.PrototypeClasses.ById(Deadfall.Classes.ClassRoster.ClassOf(ClientId));
            // Name plate: name and class over a small health bar, red when down.
            Deadfall.Core.HudKit.Begin();
            Vector2 p = Deadfall.Core.HudKit.FromScreen(sp);
            float fade = Mathf.Clamp01((60f - sp.z) / 15f);
            string label = $"{Deadfall.Net.PlayerNames.For(ClientId)}{(cls != null ? "  ·  " + cls.DisplayName.ToUpperInvariant() : "")}";
            Color c = cls != null ? cls.Color : Color.white;
            string state = Disconnected ? $"  ·  RECONNECTING {Mathf.CeilToInt(GhostSecondsLeft)}s" : _dead ? "  ·  OUT" : _downed ? "  ·  DOWN" : "";
            bool bad = _dead || _downed;
            Deadfall.Core.HudKit.Label(new Rect(p.x - 140f, p.y - 26f, 280f, 18f), label + state, 12,
                bad ? new Color(1f, 0.4f, 0.35f, fade) : new Color(c.r, c.g, c.b, fade), TextAnchor.MiddleCenter, head: true);
            // Downed: the bar shows the bleed-out instead of health.
            Deadfall.Core.HudKit.Bar(new Rect(p.x - 40f, p.y - 6f, 80f, 7f), _downed && !Disconnected ? _bleed01 : Health01, bad ? Deadfall.Core.HudKit.Bad : Deadfall.Core.HudKit.Good,
                0, new Color(0f, 0f, 0f, 0.5f * fade));
            if (_downed && !_dead && !Disconnected)
            {
                // Downed marker that reads from further away.
                Deadfall.Core.HudKit.Label(new Rect(p.x - 20f, p.y - 54f, 40f, 26f), "+", 26, new Color(1f, 0.35f, 0.3f, Mathf.Max(fade, 0.6f)), TextAnchor.MiddleCenter, head: true);
            }
            Deadfall.Core.HudKit.End();
        }
    }
}
