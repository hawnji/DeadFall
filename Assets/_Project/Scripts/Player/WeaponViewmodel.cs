using Deadfall.Combat;
using Deadfall.Core;
using Deadfall.Rules.Combat;
using Deadfall.Rules.Common;
using UnityEngine;

namespace Deadfall.Player
{
    /// <summary>
    /// First-person weapon: the Blender model (or a primitive placeholder) posed for aiming, recoil, reload, swap,
    /// melee and sprint, held by gloved arms. Each hand sits on the
    /// weapon's grip or support point, so it follows every motion, and the forearm pivots about a fixed shoulder.
    /// </summary>
    public sealed class WeaponViewmodel : MonoBehaviour
    {
        [SerializeField] private Vector3 _hipPosition = new Vector3(0.22f, -0.2f, 0.42f);
        [SerializeField] private Vector3 _aimPosition = new Vector3(0f, -0.12f, 0.32f);
        [SerializeField] private float _kickBack = 0.05f;
        [SerializeField] private float _kickPitch = 4f;
        [SerializeField] private float _kickRecoverySharpness = 18f;
        [SerializeField] private float _swaySharpness = 12f;

        private Transform _model;
        private Transform _muzzle;
        private Renderer[] _renderers;
        private float _kick;
        private Vector3 _currentPos;
        private Quaternion _currentRot = Quaternion.identity;

        private float _aim, _equip = 1f, _reload, _melee = 1f, _move;

        private const float ArmReach = 0.55f;
        private static readonly Vector3 BackR = new Vector3(0.25f, -0.6f, -0.75f).normalized;
        private static readonly Vector3 BackL = new Vector3(-0.45f, -0.55f, -0.7f).normalized;
        private Transform _armR, _armL;
        private Vector3 _shoulderR, _shoulderL;
        private float _rollR, _rollL;

        /// <summary>Where the hands go on each kind of weapon (model space) and how the hand rolls around the forearm.</summary>
        private struct Hold
        {
            public Vector3 Grip, Support;
            public float RollR, RollL;
            public bool OneHanded;
            public Hold(Vector3 grip, float rollR, Vector3 support, float rollL, bool oneHanded = false)
            {
                Grip = grip; RollR = rollR; Support = support; RollL = rollL; OneHanded = oneHanded;
            }
        }

        /// <summary>Melee weapons are held blade-up like a real grip, not pointed at the screen like a gun.</summary>
        private enum MeleeStyle { None, OneHand, Cleaver, TwoHand }

        private static MeleeStyle StyleFor(WeaponDefinition def) =>
            def == null || def.Kind != WeaponKind.Melee ? MeleeStyle.None
            : def.ContentId != null && def.ContentId.Contains("maul") ? MeleeStyle.TwoHand
            : def.ContentId == "weapon.tether_cleaver" ? MeleeStyle.Cleaver : MeleeStyle.OneHand;

        private MeleeStyle _style;
        private float _impact;
        private Transform _tether;

        private static Hold HoldFor(WeaponDefinition def)
        {
            // Melee: the haft passes through the fist like a pistol grip (the rest pose stands it up).
            if (def.Kind == WeaponKind.Melee)
                return StyleFor(def) == MeleeStyle.TwoHand
                    ? new Hold(new Vector3(0f, 0f, 0.06f), 0f, new Vector3(0f, 0f, 0.43f), 0f)
                    : new Hold(new Vector3(0f, 0f, 0.1f), 0f, Vector3.zero, 0f, oneHanded: true);
            return def.Category switch
            {
                WeaponCategory.Pistol => new Hold(new Vector3(0f, -0.07f, 0.01f), 0f, new Vector3(-0.03f, -0.085f, 0.02f), -20f),
                WeaponCategory.SubmachineGun => new Hold(new Vector3(0f, -0.085f, 0.06f), 0f, new Vector3(0f, -0.08f, 0.3f), -10f),
                WeaponCategory.Shotgun => new Hold(new Vector3(0f, -0.085f, 0.04f), 0f, new Vector3(0f, -0.04f, 0.5f), -80f),
                WeaponCategory.LightMachineGun => new Hold(new Vector3(0f, -0.09f, 0.08f), 0f, new Vector3(0f, -0.045f, 0.5f), -80f),
                WeaponCategory.Heavy => new Hold(new Vector3(0f, -0.09f, 0.06f), 0f, new Vector3(0f, -0.06f, 0.4f), -80f),
                _ => new Hold(new Vector3(0f, -0.09f, 0.04f), 0f, new Vector3(0f, -0.04f, 0.4f), -80f),
            };
        }
        private bool _meleeing, _sprinting;

        public Vector3 MuzzlePosition => _muzzle != null ? _muzzle.position : transform.position;

        private Vector3 _aimLocal, _ready;
        private bool _scoped, _hiddenForScope;

        /// <summary>Aimed in with a magnified scope: the model is hidden and the HUD draws the scope view.</summary>
        public bool ScopeActive => _scoped && _aim > 0.88f;
        public bool HasScope => _scoped;

        private void Awake()
        {
            _currentPos = _ready = _hipPosition;
            _aimLocal = _aimPosition;
        }

        public void Show(WeaponDefinition def) => Show(def, null);

        public void Show(WeaponDefinition def, WeaponMods mods)
        {
            _impact = def.Kind == WeaponKind.Melee ? ContactProgress(def.Melee) : 0f;
            if (def.Kind == WeaponKind.Melee) _kick = 0f;
            _tether = null;
            _ready = def.ContentId switch
            {
                "weapon.ranger_9" => new Vector3(.15f, -.122f, .416f),
                "weapon.breacher_12" => new Vector3(.186f, -.156f, .436f),
                "weapon.anvil_lmg" => new Vector3(.214f, -.195f, .423f),
                "weapon.mule_launcher" => new Vector3(.208f, -.201f, .415f),
                "weapon.vesper_dmr" => new Vector3(.198f, -.177f, .45f),
                "weapon.bulldog_44" => new Vector3(.147f, -.124f, .381f),
                "weapon.hailstorm" => new Vector3(.212f, -.178f, .445f),
                "weapon.kestrel_pdw" => new Vector3(.188f, -.181f, .427f),
                "weapon.wasp_smg" => new Vector3(.19f, -.164f, .415f),
                _ => _hipPosition
            };
            _hiddenForScope = false;
            _scoped = WeaponSights.Scoped(def, mods);
            // Aim so the sight line (irons, built-in optic or fitted optic) sits exactly on the screen centre.
            _aimLocal = def.Kind == WeaponKind.Firearm
                ? new Vector3(0f, -WeaponSights.LineY(def, mods), _aimPosition.z)
                : _aimPosition;
            if (_model != null) Destroy(_model.gameObject);
            _model = new GameObject("Model").transform;
            _model.SetParent(transform, false);

            bool melee = def.Kind == WeaponKind.Melee;
            Vector3 muzzleAt;
            if (TryShowModel(def, mods, out muzzleAt))
            {
                _muzzle = new GameObject("Muzzle").transform;
                _muzzle.SetParent(_model, false);
                _muzzle.localPosition = muzzleAt;
                AddAttachments(def, mods);
                AddArms(def);
                _renderers = _model.GetComponentsInChildren<Renderer>();
                return;
            }
            Vector3 bodySize;
            Vector3 barrelSize;
            switch (def.Category)
            {
                case WeaponCategory.Pistol: bodySize = new Vector3(0.05f, 0.1f, 0.18f); barrelSize = new Vector3(0.03f, 0.03f, 0.06f); break;
                case WeaponCategory.Shotgun: bodySize = new Vector3(0.07f, 0.09f, 0.55f); barrelSize = new Vector3(0.045f, 0.045f, 0.25f); break;
                case WeaponCategory.LightMachineGun: bodySize = new Vector3(0.1f, 0.13f, 0.6f); barrelSize = new Vector3(0.04f, 0.04f, 0.3f); break;
                case WeaponCategory.SubmachineGun: bodySize = new Vector3(0.06f, 0.1f, 0.32f); barrelSize = new Vector3(0.03f, 0.03f, 0.1f); break;
                case WeaponCategory.Melee: bodySize = new Vector3(0.03f, 0.03f, 0.25f); barrelSize = new Vector3(0.015f, 0.08f, 0.55f); break;
                default: bodySize = new Vector3(0.07f, 0.11f, 0.45f); barrelSize = new Vector3(0.035f, 0.035f, 0.2f); break;
            }

            CreatePart("Body", bodySize, new Vector3(0f, 0f, bodySize.z * 0.5f), def.PlaceholderColor);
            Color barrelColor = melee ? new Color(0.75f, 0.78f, 0.8f) : def.PlaceholderColor * 0.6f;
            CreatePart(melee ? "Blade" : "Barrel", barrelSize, new Vector3(0f, melee ? 0f : 0.02f, bodySize.z + barrelSize.z * 0.5f), barrelColor);

            _muzzle = new GameObject("Muzzle").transform;
            _muzzle.SetParent(_model, false);
            _muzzle.localPosition = new Vector3(0f, melee ? 0f : 0.02f, bodySize.z + barrelSize.z);
            AddAttachments(def, mods);
            AddArms(def);
            _renderers = _model.GetComponentsInChildren<Renderer>();
        }

        /// <summary>Puts a hand on the grip and one on the support point; each shoulder is fixed in camera space.</summary>
        private void AddArms(WeaponDefinition def)
        {
            _armR = _armL = null;
            Hold h = HoldFor(def);
            _style = StyleFor(def);
            // Fixed grip meshes with articulated sleeves. Wrist locations match arsenal.py, heavy.py and trio.py.
            bool vertical = _model.Find("Att_att_foregrip") != null;
            string gloves = def.ContentId switch
            {
                "weapon.saber_7" => "fp_saber_7_gloves",
                "weapon.tether_cleaver" => "fp_tether_cleaver_gloves",
                "weapon.railspike_maul" => "fp_railspike_maul_gloves",
                "weapon.halberd_ar" => "fp_halberd_gloves",
                "weapon.ranger_9" => "fp_ranger_9_gloves",
                "weapon.breacher_12" => "fp_breacher_12_gloves",
                "weapon.anvil_lmg" => vertical ? "fp_anvil_lmg_vertical_gloves" : "fp_anvil_lmg_gloves",
                "weapon.mule_launcher" => vertical ? "fp_mule_launcher_vertical_gloves" : "fp_mule_launcher_gloves",
                "weapon.vesper_dmr" => vertical ? "fp_vesper_dmr_vertical_gloves" : "fp_vesper_dmr_gloves",
                "weapon.bulldog_44" => "fp_bulldog_44_gloves",
                "weapon.hailstorm" => vertical ? "fp_hailstorm_vertical_gloves" : "fp_hailstorm_gloves",
                "weapon.kestrel_pdw" => vertical ? "fp_kestrel_pdw_vertical_gloves" : "fp_kestrel_pdw_gloves",
                "weapon.wasp_smg" => vertical ? "fp_wasp_vertical_gloves" : "fp_wasp_smg_gloves",
                _ => null
            };
            bool fitted = gloves != null && SpawnArm("Gloves", Vector3.zero, false, gloves) != null;
            if (fitted)
            {
                var right = new Vector3(.031f, -.078f, -.024f);
                h = def.ContentId switch
                {
                    "weapon.saber_7" => new Hold(new Vector3(.034f,.058f,.08f), 0, Vector3.zero, 0, true),
                    "weapon.tether_cleaver" => new Hold(new Vector3(.034f,.058f,.143f), 0, Vector3.zero, 0, true),
                    "weapon.railspike_maul" => new Hold(new Vector3(.034f,.058f,.114f), 0, new Vector3(-.034f,.058f,.368f), 0),
                    "weapon.ranger_9" => new Hold(new Vector3(.007f, -.068f, -.04f), 0, new Vector3(-.054f, -.091f, -.025f), 0),
                    "weapon.breacher_12" => new Hold(right, 0, new Vector3(-.071f, -.101f, .402f), 0),
                    "weapon.anvil_lmg" => new Hold(right, 0, vertical ? new Vector3(-.061f, -.101f, .447f) : new Vector3(-.071f, -.076f, .395f), 0),
                    "weapon.mule_launcher" => new Hold(right, 0, vertical ? new Vector3(-.061f, -.1065f, .395f) : new Vector3(-.071f, -.083f, .358f), 0),
                    "weapon.vesper_dmr" => new Hold(right, 0, vertical ? new Vector3(-.061f, -.101f, .384f) : new Vector3(-.071f, -.071f, .315f), 0),
                    "weapon.bulldog_44" => new Hold(new Vector3(.007f, -.068f, -.04f), 0, new Vector3(-.054f, -.091f, -.025f), 0),
                    "weapon.hailstorm" => new Hold(right, 0, vertical ? new Vector3(-.061f, -.109f, .22f) : new Vector3(-.071f, -.083f, .19f), 0),
                    "weapon.kestrel_pdw" => new Hold(right, 0, vertical ? new Vector3(-.061f, -.11f, .177f) : new Vector3(-.071f, -.083f, .164f), 0),
                    "weapon.wasp_smg" => new Hold(right, 0, vertical ? new Vector3(-.061f, -.092f, .267f) : new Vector3(-.071f, -.059f, .186f), 0),
                    _ => new Hold(right, 0, new Vector3(-.071f, -.059f, .234f), 0)
                };
            }
            string part = fitted ? "fp_sleeve" : "fp_arm";
            _armR = SpawnArm("ArmR", h.Grip, false, part);
            _armL = h.OneHanded ? null : SpawnArm("ArmL", h.Support, !fitted, part);
            _rollR = h.RollR;
            _rollL = h.RollL;
            // Shoulders sit behind where the hands are in the rest pose (melee stands the weapon up first).
            Vector3 restPos = _ready;
            Quaternion restRot = Quaternion.identity;
            if (_style != MeleeStyle.None)
            {
                MeleePose(1f, out var offset, out var rotation);
                restPos += offset;
                restRot = Quaternion.Euler(rotation);
                if (_style == MeleeStyle.Cleaver)
                    foreach (var child in _model.GetComponentsInChildren<Transform>())
                        if (child.name.StartsWith("Tether")) _tether = child;
            }
            _shoulderR = restPos + restRot * h.Grip + BackR * ArmReach;
            _shoulderL = restPos + restRot * h.Support + BackL * ArmReach + (fitted ? Vector3.left * .18f : Vector3.zero);
            if (_style == MeleeStyle.TwoHand)
            {
                _shoulderL = new Vector3(-.44f, -.495f, .23f);
                _shoulderR = new Vector3(.38f, -.44f, -.01f);
            }
        }

        private Transform SpawnArm(string armName, Vector3 at, bool mirrored, string part)
        {
            var anchor = new GameObject(armName).transform;
            anchor.SetParent(_model, false);
            anchor.localPosition = at;
            GameObject arm = ModelLibrary.Spawn(part, anchor);
            if (arm == null) { Destroy(anchor.gameObject); return null; }
            if (mirrored) arm.transform.localScale = new Vector3(-1f, 1f, 1f);
            foreach (Transform t in anchor.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = gameObject.layer;
            foreach (Renderer r in anchor.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return anchor;
        }

        internal static float ContactProgress(MeleeStats stats) =>
            Mathf.Clamp01(stats.WindupSeconds / Mathf.Max(.01f, stats.RecoverySeconds));

        // Key the cutting arc to the damage event, then follow through and recover.
        private void MeleePose(float p, out Vector3 pos, out Vector3 euler)
        {
            bool maul = _style == MeleeStyle.TwoHand;
            bool cleaver = _style == MeleeStyle.Cleaver;
            Vector3 rest = maul ? new Vector3(.175f,-.267f,.403f) : cleaver ? new Vector3(.209f,-.201f,.411f) : new Vector3(.216f,-.219f,.393f);
            Vector3 ready = maul ? new Vector3(-34,-47,-38) : cleaver ? new Vector3(-51,12,-39) : new Vector3(-56,12,-36);
            Vector3 draw = maul ? new Vector3(.215f,-.168f,.437f) : new Vector3(.249f,-.09f,.35f);
            Vector3 wind = maul ? new Vector3(-63,-29,-36) : cleaver ? new Vector3(-69,26,-32) : new Vector3(-65,39,-62);
            Vector3 finish = maul ? new Vector3(.058f,-.244f,.49f) : cleaver ? new Vector3(.017f,-.204f,.506f) : new Vector3(-.072f,-.16f,.5f);
            Vector3 end = maul ? new Vector3(21,8,-15) : cleaver ? new Vector3(19,-45,-32) : new Vector3(9,-78,-67);
            float lift = _impact * .48f, stop = Mathf.Min(1f, _impact * 1.52f);
            if (p < lift)
            {
                float t = Mathf.SmoothStep(0,1,p/lift);
                pos = Vector3.Lerp(rest,draw,t);
                euler = Vector3.Lerp(ready,wind,t);
            }
            else if (p < stop)
            {
                float t = Mathf.SmoothStep(0,1,Mathf.InverseLerp(lift,stop,p));
                pos = Vector3.Lerp(draw,finish,t);
                pos.z += .091f*Mathf.Sin(t*Mathf.PI);
                // Each cutting edge (or the centre spike) crosses the aim ray halfway through the cut.
                Vector3 contact = maul ? new Vector3(-26.36f,-1.09f,-25.5f)
                    : cleaver ? new Vector3(-29.14f,-5.90f,-32f) : new Vector3(-17.86f,-7.66f,-64.5f);
                euler = Vector3.Lerp(wind,end,t);
                euler += (contact - (wind + end) * .5f) * (4f*t*(1f-t));
            }
            else
            {
                float t = Mathf.SmoothStep(0,1,Mathf.InverseLerp(stop,1f,p));
                pos = Vector3.Lerp(finish,rest,t);
                pos.y -= .055f*Mathf.Sin(t*Mathf.PI);
                euler = Vector3.Lerp(end,ready,t);
                euler.z += 28f*Mathf.Sin(t*Mathf.PI);
            }
            pos -= _ready;
        }

        private void AimArms()
        {
            AimArm(_armR, _shoulderR, _rollR);
            AimArm(_armL, _shoulderL, _rollL);
        }

        private void AimArm(Transform arm, Vector3 shoulderLocal, float roll)
        {
            if (arm == null) return;
            Vector3 shoulder = transform.TransformPoint(shoulderLocal);
            Vector3 dir = arm.position - shoulder;
            if (dir.sqrMagnitude < 1e-6f) return;
            arm.rotation = Quaternion.LookRotation(dir, transform.up) * Quaternion.Euler(0f, 0f, roll);
        }

        /// <summary>
        /// The weapon's Blender model (T-58), named after its content id ("weapon.halberd_ar" -> "weapon_halberd_ar").
        /// </summary>
        private bool TryShowModel(WeaponDefinition def, WeaponMods mods, out Vector3 muzzle)
        {
            muzzle = Vector3.zero;
            GameObject model = ModelLibrary.Spawn(ModelId(def), _model, slot => ModelLibrary.SlotFromAccent(slot, def.PlaceholderColor));
            if (model == null) return false;
            WeaponFinish.Apply(model, mods?.Tier ?? WeaponTier.Standard);
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = gameObject.layer;
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            muzzle = MuzzlePoint(def);
            return true;
        }

        /// <summary>Bare muzzle in model space, shared by the viewmodel and mod bench.</summary>
        public static Vector3 MuzzlePoint(WeaponDefinition def)
        {
            if (def?.ContentId == "weapon.bulldog_44") return new Vector3(0f, .028f, .266f);
            if (def?.ContentId == "weapon.mule_launcher") return new Vector3(0f, .043f, .572f);
            return new Vector3(0f, def?.Kind == WeaponKind.Melee ? 0f : .02f, def?.ContentId switch
            {
                "weapon.ranger_9" => .201f,
                "weapon.breacher_12" => .758f,
                "weapon.anvil_lmg" => .813f,
                "weapon.vesper_dmr" => .801f,
                "weapon.hailstorm" => .579f,
                "weapon.kestrel_pdw" => .383f,
                "weapon.wasp_smg" => .405f,
                _ => MuzzleDistance(def != null ? def.Category : WeaponCategory.AssaultRifle)
            });
        }

        /// <summary>Model id for a weapon: its content id with the dot replaced.</summary>
        public static string ModelId(WeaponDefinition def) => def != null && def.ContentId != null ? def.ContentId.Replace('.', '_') : null;

        /// <summary>Default muzzle distance for models without an individual offset.</summary>
        private static float MuzzleDistance(WeaponCategory c) => c switch
        {
            WeaponCategory.Pistol => 0.24f,
            WeaponCategory.Shotgun => 0.8f,
            WeaponCategory.LightMachineGun => 0.9f,
            WeaponCategory.SubmachineGun => 0.42f,
            WeaponCategory.Melee => 0.8f,
            _ => 0.65f,
        };

        // ---------------------------------------------------------------- attachments

        /// <summary>The fitted attachments' models (<see cref="WeaponDresser"/>); muzzle devices move the muzzle point forward.</summary>
        private void AddAttachments(WeaponDefinition def, WeaponMods mods)
        {
            if (mods == null || def.Kind != WeaponKind.Firearm) return;
            Vector3 muzzle = _muzzle != null ? _muzzle.localPosition : new Vector3(0f, 0.02f, MuzzleDistance(def.Category));
            float extend = WeaponDresser.Fit(_model, def, mods, muzzle, gameObject.layer);
            if (extend > 0f) ExtendMuzzle(extend);
        }

        private void ExtendMuzzle(float by)
        {
            if (_muzzle != null) _muzzle.localPosition += new Vector3(0f, 0f, by);
        }

        private void CreatePart(string partName, Vector3 size, Vector3 localPos, Color color)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = partName;
            Object.Destroy(part.GetComponent<Collider>());
            part.layer = gameObject.layer;
            part.transform.SetParent(_model, false);
            part.transform.localScale = size;
            part.transform.localPosition = localPos;
            var r = part.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sharedMaterial = RuntimeMaterials.CreateLit(color);
        }

        public void Kick(float multiplier) => _kick = Mathf.Min(1.5f, _kick + multiplier);

        public void SetState(float aim, float equip, float reload, float melee, bool meleeing, bool sprinting, float moveFactor)
        {
            _aim = aim;
            _equip = equip;
            _reload = reload;
            _melee = melee;
            _meleeing = meleeing;
            _sprinting = sprinting;
            _move = moveFactor;
        }

        private void LateUpdate()
        {
            if (_model == null) return;
            float dt = Time.deltaTime;
            _kick = Mathf.Lerp(_kick, 0f, MotionMath.ExpBlend(_kickRecoverySharpness, dt));

            bool swinging = _meleeing && _style != MeleeStyle.None;
            Vector3 pos = swinging ? _ready : Vector3.Lerp(_ready, _aimLocal, _aim);
            Vector3 euler = Vector3.zero;

            // Equip: rise from below.
            float lowered = 1f - Mathf.SmoothStep(0f, 1f, _equip);
            pos += new Vector3(0f, -0.25f * lowered, 0f);
            euler.x += 30f * lowered;

            // Reload: dip and roll in the middle of the reload.
            float r = Mathf.Sin(Mathf.Clamp01(_reload) * Mathf.PI);
            pos += new Vector3(0f, -0.12f * r, 0f);
            euler += new Vector3(15f * r, 0f, 35f * r);

            // Sprint: lower and tilt.
            if (_sprinting && !swinging)
            {
                pos += new Vector3(-0.05f, -0.06f, -0.04f);
                euler += new Vector3(10f, -25f, 10f);
            }

            // Melee: blade-up rest pose; a swing winds up, cuts across (one hand) or chops down (two hands), recovers.
            if (_style != MeleeStyle.None)
            {
                MeleePose(_meleeing ? Mathf.Clamp01(_melee) : 1f, out Vector3 mp, out Vector3 me);
                pos += mp;
                euler += me;
            }
            else if (_meleeing)
            {
                float m = Mathf.Sin(Mathf.Clamp01(_melee) * Mathf.PI);
                pos += new Vector3(-0.15f * m, 0.05f * m, 0.12f * m);
                euler += new Vector3(-10f * m, -50f * m, -20f * m);
            }

            // Recoil kick.
            pos += new Vector3(0f, 0f, -_kickBack * _kick * Mathf.Lerp(1f, 0.5f, _aim));
            euler.x -= _kickPitch * _kick * Mathf.Lerp(1f, 0.4f, _aim);

            // Subtle movement sway (reduced while aiming).
            float sway = swinging ? 0f : Mathf.Clamp01(_move) * (1f - _aim) * 0.006f;
            pos += new Vector3(Mathf.Sin(Time.time * 7f) * sway, Mathf.Abs(Mathf.Cos(Time.time * 7f)) * sway, 0f);

            float t = swinging ? 1f : MotionMath.ExpBlend(_swaySharpness, dt);
            // Aim is already timed by PlayerWeapons. Finish settling on the same frame as ADS.
            if (_style == MeleeStyle.None && !_meleeing)
                t = Mathf.Lerp(t, 1f, Mathf.SmoothStep(0f, 1f, _aim));
            _currentPos = Vector3.Lerp(_currentPos, pos, t);
            _currentRot = Quaternion.Slerp(_currentRot, Quaternion.Euler(euler), t);
            // Kick and aim should feel immediate, so bypass smoothing for those components.
            _model.localPosition = _currentPos + new Vector3(0f, 0f, -_kickBack * _kick * 0.5f);
            _model.localRotation = _currentRot;
            if (_tether != null)
            {
                float p = _meleeing ? Mathf.Clamp01(_melee) : 1;
                float lag = Mathf.Sin(p * Mathf.PI) * Mathf.Sin((p - _impact) * 10);
                _tether.localRotation = Quaternion.Euler(-24f + 16f * lag, 12f + 21f * lag, 0);
            }
            AimArms();
            // Looking through a scope: the scope view replaces the weapon on screen.
            bool hide = ScopeActive;
            if (hide != _hiddenForScope && _renderers != null)
            {
                _hiddenForScope = hide;
                foreach (Renderer rend in _renderers) if (rend != null) rend.enabled = !hide;
            }
        }
    }
}
