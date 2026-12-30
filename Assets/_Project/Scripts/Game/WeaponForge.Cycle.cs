using System.Collections.Generic;
using Deadfall.Combat;
using Deadfall.Core;
using Deadfall.Net;
using Deadfall.Player;
using Deadfall.Rules.Combat;
using Deadfall.Rules.Common;
using UnityEngine;

namespace Deadfall.Game
{
    public sealed partial class WeaponForge
    {
        public const float Duration = 5f;
        public WeaponDefinition ActiveWeapon { get; private set; }
        public bool Busy => ActiveWeapon != null;
        public float Remaining => Mathf.Clamp(Duration - (float)(StationMotion.Now - _start), 0, Duration);
        public bool RigReady => _rotor && _lift && _scanner && _rear && _front;
        private Transform _rotor, _lift, _scanner, _display, _rear, _front;
        private Vector3 _rearRest, _frontRest;
        private Material _scanMaterial, _sparkMaterial;
        private ParticleSystem _sparks;
        private Light _light;
        private TextMesh _screen;
        private Vector3 _scannerRest, _liftRest;
        private Quaternion _rotation;
        private double _start;
        private PlayerWeapons _buyer;
        private WeaponMods _result;
        private bool _ready;
        private readonly List<(Renderer renderer, int index)> _lamps = new();
        private MaterialPropertyBlock _block;
        private readonly Color _heat = new Color(1,.35f,.05f);

        private void Initialize(StationMotion motion, Light light)
        {
            _light = light;
            _block = new MaterialPropertyBlock();
            enabled = false;
            if (!motion) return;
            var body = transform.Find("Model_station_weapon_forge");
            _rotor = body.Find("Rotor");
            _lift = body.Find("Elevator");
            _scanner = body.Find("Scanner");
            foreach (var r in body.GetComponentsInChildren<Renderer>())
            {
                var slots = r.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                    if (slots[i] && slots[i].name.StartsWith("Model G_FF")) _lamps.Add((r,i));
            }
            _rear = body.Find("RearSupport");
            _front = body.Find("FrontSupport");
            if (!RigReady) { Debug.LogError("Missing Forge Mk II rig"); return; }
            _rotation = _rotor.localRotation;
            _liftRest = _lift.localPosition;
            _scannerRest = _scanner.localPosition;
            _rearRest = _rear.localPosition;
            _frontRest = _front.localPosition;
            _screen = WorldText.Create(transform, "Forge status", new Vector3(0,.472f,.397f),
                TextAnchor.MiddleCenter, true, Quaternion.Euler(0,180,0));
            SetupScan();
            Status("READY", _heat);
            Pose(0);
        }

        private void SetupScan()
        {
            var shader = Resources.Load<Shader>("Shaders/ForgeScan");
            if (!shader || !shader.isSupported || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            _scanMaterial = new Material(shader);
            var go = new GameObject("Hot metal");
            go.transform.SetParent(_scanner,false);
            go.transform.localPosition = new Vector3(0,.05f,.05f);
            go.transform.localRotation = Quaternion.Euler(-90,0,0);
            _sparks = go.AddComponent<ParticleSystem>();
            _sparks.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _sparks.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.09f,.27f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.6f,1.55f);
            main.startSize = .005f;
            main.gravityModifier = .45f;
            main.maxParticles = 32;
            var emission = _sparks.emission;
            emission.rateOverTime = 70;
            var shape = _sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = .012f;
            shape.angle = 49;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.lengthScale = 3;
            r.velocityScale = .012f;
            _sparkMaterial = RuntimeMaterials.CreateEmissive(new Color(1,.54f,.1f),4f);
            r.sharedMaterial = _sparkMaterial;
        }

        // Use one plane in world space across the stock, receiver and mag, including rotated stations.
        private void ScanFinish(GameObject model, WeaponTier tier)
        {
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name == "Irons") continue;
                var materials = r.sharedMaterials;
                for (int i=0; i<materials.Length; i++)
                {
                    var original = materials[i];
                    Material next = WeaponFinish.Resolve(original,_result.Tier);
                    if (next == original) continue;
                    var current = WeaponFinish.Resolve(original,tier);
                    _block.Clear();
                    _block.SetColor("_Before",current.color);
                    _block.SetColor("_After",next.color);
                    r.SetPropertyBlock(_block,i);
                    materials[i] = _scanMaterial;
                }
                r.sharedMaterials = materials;
            }
        }

        private void Status(string text, Color color)
        {
            WorldText.Set(_screen,text,.053f,.53f,color);
            // A teal point light turns the gold finish green. Keep the work light warm under the teal ring.
            _light.color = color == WeaponFinish.Energy(WeaponTier.Refined) ? new Color(1f,.85f,.64f) : color;
            _block.Clear();
            if (color != _heat)
            {
                _block.SetColor("_BaseColor",color);
                _block.SetColor("_EmissionColor",color * 1.8f);
            }
            foreach (var lamp in _lamps) lamp.renderer.SetPropertyBlock(_block,lamp.index);
        }

        internal void Play(double start, ulong buyer, WeaponDefinition def, WeaponMods before, WeaponMods after)
        {
            if (!def || after == null || before == null || start <= _start && Busy) return;
            if (Busy) Finish();
            _start = start;
            ActiveWeapon = def;
            _result = after;
            _ready = false;
            if (buyer == (SessionService.Current?.LocalClientId ?? 0UL) && PlayerIdentity.Local)
            {
                _buyer = PlayerIdentity.Local.GetComponent<PlayerWeapons>();
                _buyer?.BeginForge(def);
            }
            enabled = true;
            GameAudio.Play(SfxId.DoorOpening, transform.position, .4f);
            Status("LOADING", _heat);
            if (RigReady) Display(def,before);
            Update();
        }

        private void Display(WeaponDefinition def, WeaponMods mods)
        {
            if (_display) { _display.gameObject.SetActive(false); Destroy(_display.gameObject); }
            _display = new GameObject("Forge workpiece").transform;
            _display.SetParent(transform,false);
            var holder = new GameObject("Mount").transform;
            holder.SetParent(_display,false);
            var model = ModelLibrary.Spawn(WeaponViewmodel.ModelId(def), holder);
            if (!model) return;
            if (!_ready && _scanMaterial) ScanFinish(model,mods.Tier);
            else WeaponFinish.Apply(model, mods.Tier);
            WeaponDresser.Fit(holder,def,mods,WeaponViewmodel.MuzzlePoint(def),0);
            // Fit all visible meshes (including extended stocks, optics and magazines) in station space.
            Bounds bounds = default;
            bool first = true;
            foreach (var r in holder.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                var b = r.localBounds;
                var toLocal = holder.worldToLocalMatrix * r.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var p = toLocal.MultiplyPoint3x4(new Vector3((i&1)==0?b.min.x:b.max.x,
                        (i&2)==0?b.min.y:b.max.y,(i&4)==0?b.min.z:b.max.z));
                    if (first) { bounds = new Bounds(p, Vector3.zero); first = false; }
                    else bounds.Encapsulate(p);
                }
            }
            float radius = new Vector2(bounds.extents.x,bounds.extents.y).magnitude;
            float scale = Mathf.Min(1.01f / Mathf.Max(.01f,bounds.size.z), .194f / Mathf.Max(.01f,radius));
            holder.localPosition = -bounds.center;
            // Bring the two independent saddles in for compact weapons.
            float span = Mathf.Clamp(bounds.extents.z*scale*.62f,.095f,.311f);
            // Heights of the underside at the two contact points, in authored model space.
            Vector2 contact = def.ContentId switch
            {
                "weapon.anvil_lmg" => new Vector2(-.024f,-.026f),
                "weapon.breacher_12" => new Vector2(-.14f,-.049f),
                "weapon.bulldog_44" => new Vector2(-.139f,.041f),
                "weapon.hailstorm" => new Vector2(-.216f,-.034f),
                "weapon.kestrel_pdw" => new Vector2(-.11f,-.035f),
                "weapon.mule_launcher" => new Vector2(.001f,-.039f),
                "weapon.railspike_maul" => new Vector2(-.024f,-.274f),
                "weapon.ranger_9" => new Vector2(-.123f,-.022f),
                "weapon.saber_7" => new Vector2(-.066f,-.034f),
                "weapon.tether_cleaver" => new Vector2(-.026f,-.093f),
                "weapon.vesper_dmr" => new Vector2(-.017f,-.018f),
                "weapon.wasp_smg" => new Vector2(0,-.017f),
                _ => new Vector2(-.019f,-.005f)
            };
            _rearRest.x = span;
            _frontRest.x = -span;
            _rear.localScale = new Vector3(1, Mathf.Clamp((.292f + (contact.x-bounds.center.y)*scale)/.326f,.32f,1.45f),1);
            _front.localScale = new Vector3(1, Mathf.Clamp((.292f + (contact.y-bounds.center.y)*scale)/.358f,.32f,1.45f),1);
            _display.localScale = Vector3.one*scale;
            _display.localRotation = Quaternion.Euler(0,-90,0);
        }

        private static float Ease(float frame,float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,frame));

        private void Pose(float f)
        {
            if (!RigReady) return;
            float lift = .123f*(Ease(f,26,42)-Ease(f,76,91));
            float travel = Ease(f,42,75);
            _lift.localPosition = _liftRest + Vector3.up*lift;
            _rear.localPosition = _rearRest + Vector3.up*lift;
            _front.localPosition = _frontRest + Vector3.up*lift;
            _rotor.localRotation = Quaternion.AngleAxis(360*Ease(f,26,88),Vector3.forward)*_rotation;
            _scanner.localPosition = _scannerRest + Vector3.right * Mathf.Lerp(.544f,-.544f,travel);
            if (_scanMaterial && _display && !_ready)
            {
                Vector3 axis = transform.right;
                _scanMaterial.SetVector("_Plane",new Vector4(axis.x,axis.y,axis.z,-Vector3.Dot(axis,_scanner.position)));
            }
            if (_sparks)
            {
                bool active = f > 46 && f < 72;
                if (active && !_sparks.isPlaying) _sparks.Play();
                if (!active && _sparks.isPlaying) _sparks.Stop();
            }
            float away = 1-Ease(f,0,21)+Ease(f,101,120);
            if (_display) _display.localPosition = new Vector3(0,1.237f+lift+.29f*away,.14f+.93f*away);
            _light.intensity = .18f + (Ease(f,36,50)-Ease(f,75,88))*1.25f;
        }

        private void Update()
        {
            float f = (Duration - Remaining)*24f;
            if (f >= 120) { Finish(); return; }
            if (f >= 75 && !_ready)
            {
                _ready = true;
                if (RigReady) Display(ActiveWeapon,_result);
                Status(_result.Tier == WeaponTier.Refined ? "REFINED / 02" : "PROTOTYPE / 03",WeaponFinish.Energy(_result.Tier));
                GameAudio.Play(SfxId.Pickup, transform.position, .65f);
            }
            else if (f >= 25 && !_ready && _screen && _screen.text == "LOADING")
            {
                Status("REFINING", _heat);
                GameAudio.Play(SfxId.Reload, transform.position, .7f);
            }
            Pose(f);
        }

        private void Finish()
        {
            if (_buyer && _buyer.EndForge(_result))
            {
                RunToasts.Show($"{ActiveWeapon.DisplayName} / {_result.Tier}",WeaponFinish.Energy(_result.Tier));
            }
            if (_display) { _display.gameObject.SetActive(false); Destroy(_display.gameObject); }
            _display = null;
            _buyer = null;
            ActiveWeapon = null;
            enabled = false;
            Status("READY",_heat);
            Pose(0);
        }

        private void OnDestroy()
        {
            if (_buyer) _buyer.EndForge(null);
            if (_scanMaterial) Destroy(_scanMaterial);
            if (_sparkMaterial) Destroy(_sparkMaterial);
        }
    }
}
