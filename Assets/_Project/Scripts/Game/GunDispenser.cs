using Deadfall.Combat;
using Deadfall.Core;
using Deadfall.Rules.Combat;
using UnityEngine;

namespace Deadfall.Game
{
    /// <summary>
    /// The Gun Dispenser's body on every peer: a vending cabinet with a window where weapons cycle while it
    /// dispenses, the result waits for its buyer, and a beacon light above it. State comes from the
    /// <see cref="GunDispenserDirector"/> (host-authoritative); pressing F asks it to act.
    /// </summary>
    public sealed class GunDispenser : MonoBehaviour, IInteractable
    {
        public enum Mode : byte { Hidden, Idle, Spinning, Offering, Leaving }

        private Transform _pivot;
        private GameObject _shown;
        private WeaponDefinition _shownDef;
        private WeaponTier _shownTier;
        private Material _window;
        private Light _beacon;
        private StationMotion _motion;
        private float _extension;

        public Mode State { get; private set; } = Mode.Hidden;
        public WeaponDefinition Offer { get; private set; }
        public WeaponMods OfferMods { get; private set; }
        public ulong Buyer { get; private set; }
        public float TimeLeft { get; private set; }

        public static GunDispenser Create(Transform parent)
        {
            var root = new GameObject("Gun Dispenser");
            root.transform.SetParent(parent, false);
            var g = root.AddComponent<GunDispenser>();
            g._motion = StationMotion.Install(root, "gun_dispenser", new Vector3(0, 1.1f, 0), new Vector3(1.5f, 2.2f, .9f));
            if (!g._motion)
            {
                Part(root.transform, new Vector3(0f, 1.1f, 0f), new Vector3(1.5f, 2.2f, 0.9f), new Color(0.18f, 0.2f, 0.24f), true);     // cabinet
                Part(root.transform, new Vector3(0f, 2.28f, 0f), new Vector3(1.6f, 0.16f, 1f), new Color(0.85f, 0.55f, 0.1f), false);    // roof band
                Part(root.transform, new Vector3(0f, 0.55f, 0.47f), new Vector3(0.9f, 0.18f, 0.04f), new Color(0.08f, 0.08f, 0.08f), false);
            }
            Renderer window = Part(root.transform, g._motion ? new Vector3(0, 1.867f, .44f) : new Vector3(0, 1.35f, .46f),
                new Vector3(1.16f, g._motion ? .025f : .8f, .02f), Color.white, false);
            g._window = RuntimeMaterials.CreateEmissive(new Color(0.25f, 0.6f, 0.9f), 0.6f);
            window.sharedMaterial = g._window;

            g._pivot = new GameObject("Display").transform;
            g._pivot.SetParent(g._motion ? g._motion.Lift : root.transform, false);
            g._pivot.localPosition = g._motion ? new Vector3(0, 1.4f, .253f) : new Vector3(0, 1.35f, .75f);
            if (g._motion) g._pivot.localRotation = Quaternion.Euler(0, 90, 0);
            var beacon = new GameObject("Beacon");
            beacon.transform.SetParent(root.transform, false);
            beacon.transform.localPosition = new Vector3(0f, 3f, 0.4f);
            g._beacon = beacon.AddComponent<Light>();
            g._beacon.type = LightType.Point;
            g._beacon.range = 7f;
            g._beacon.intensity = 1.6f;
            g._beacon.color = new Color(1f, 0.7f, 0.2f);
            InteractGlow.Add(root, InteractGlow.Guns, () => g.State == Mode.Idle || g.State == Mode.Offering, detailed: g._motion);
            root.SetActive(false);
            return g;
        }

        private static Renderer Part(Transform parent, Vector3 local, Vector3 size, Color color, bool solid)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = RuntimeMaterials.CreateLit(color);
            if (!solid) Destroy(go.GetComponent<Collider>());
            return go.GetComponent<Renderer>();
        }

        public void Apply(Mode mode, Vector3 position, float yaw, ulong buyer, WeaponDefinition offer, WeaponMods mods, float timeLeft)
        {
            bool moved = (transform.position - position).sqrMagnitude > 0.01f;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            if (_motion && (moved || mode == Mode.Hidden))
            {
                _extension = 0;
                _motion.Pose(0);
            }
            State = mode;
            Buyer = buyer;
            Offer = offer;
            OfferMods = mods;
            TimeLeft = timeLeft;
            gameObject.SetActive(mode != Mode.Hidden);
            if (mode == Mode.Offering) Show(offer);
            else if (mode != Mode.Spinning || moved) Show(null);
            Color c = mode == Mode.Leaving ? new Color(1f, 0.2f, 0.15f)
                : mode == Mode.Offering && mods != null ? SupplyCacheMenu.TierColor(mods.Tier)
                : new Color(0.25f, 0.6f, 0.9f);
            RuntimeMaterials.SetColor(_window, c);
            if (_window.HasProperty("_EmissionColor")) _window.SetColor("_EmissionColor", c * .6f);
            if (_beacon != null) _beacon.color = mode == Mode.Leaving ? new Color(1f, 0.25f, 0.2f) : new Color(1f, 0.7f, 0.2f);
        }

        private void OnDestroy()
        {
            if (_window) Destroy(_window);
        }

        private void Show(WeaponDefinition def)
        {
            WeaponTier tier = State == Mode.Offering ? OfferMods?.Tier ?? WeaponTier.Standard : WeaponTier.Standard;
            if (def == _shownDef && tier == _shownTier) return;
            _shownTier = tier;
            if (_shown != null) { _shown.SetActive(false); Destroy(_shown); }
            _shown = null;
            _shownDef = def;
            if (def == null) return;
            GameObject model = ModelLibrary.Spawn(def.ContentId.Replace('.', '_'), _pivot, slot => ModelLibrary.SlotFromAccent(slot, def.PlaceholderColor));
            WeaponFinish.Apply(model, tier);
            if (model != null)
            {
                MeshFilter mf = model.GetComponentInChildren<MeshFilter>();
                Vector3 centre = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds.center : Vector3.zero;
                float scale = 1.4f;
                if (_motion && mf && mf.sharedMesh)
                {
                    Vector3 size = mf.sharedMesh.bounds.size;
                    scale = Mathf.Min(1.55f, 1.03f / Mathf.Max(.01f, size.z), .62f / Mathf.Max(.01f, size.y));
                }
                model.transform.localScale = Vector3.one * scale;
                model.transform.localPosition = -centre * scale;
                foreach (Collider col in model.GetComponentsInChildren<Collider>()) Destroy(col);
                _shown = model;
                return;
            }
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.SetParent(_pivot, false);
            cube.transform.localScale = def.Kind == WeaponKind.Melee ? new Vector3(0.08f, 0.08f, 0.9f) : new Vector3(0.1f, 0.18f, 0.75f);
            cube.GetComponent<Renderer>().sharedMaterial = RuntimeMaterials.CreateLit(def.PlaceholderColor);
            Destroy(cube.GetComponent<Collider>());
            _shown = cube;
        }

        private void Update()
        {
            if (TimeLeft > 0f) TimeLeft = Mathf.Max(0f, TimeLeft - Time.deltaTime);
            if (State == Mode.Spinning)
            {
                // Derive the reel from the replicated timer so late joiners see the same sequence.
                float t = 1f - Mathf.Clamp01(TimeLeft / GunDispenserRules.SpinSeconds);
                int step = Mathf.FloorToInt(42f * t - 16f * t * t);
                if (WeaponCatalog.All.Count > 0) Show(WeaponCatalog.All[step % WeaponCatalog.All.Count]);
            }
            if (_motion)
            {
                // The shutters open first. Only the rolled weapon travels out on the lift.
                if (State == Mode.Spinning)
                    _extension = Mathf.Min(.35f, (GunDispenserRules.SpinSeconds - TimeLeft) * .9f);
                else if (State == Mode.Offering)
                    _extension = Mathf.Clamp01(.36f + (GunDispenserRules.OfferSeconds - TimeLeft) * 1.8f);
                else _extension = Mathf.MoveTowards(_extension, 0f, 2f * Time.deltaTime);
                _motion.Pose(_extension);
            }
            else if (_pivot != null) _pivot.localRotation = Quaternion.Euler(0f, Time.time * (State == Mode.Spinning ? 360f : 60f), 0f);
            if (_beacon != null) _beacon.intensity = State == Mode.Idle ? 1.2f + Mathf.Sin(Time.time * 2.5f) * 0.5f : 1.6f;
        }

        public string InteractPrompt(GameObject player)
        {
            switch (State)
            {
                case Mode.Idle: return $"Use Gun Dispenser ({GunDispenserRules.Price} credits)";
                case Mode.Spinning: return "Dispensing...";
                case Mode.Leaving: return "The Gun Dispenser is moving";
                case Mode.Offering:
                    if (Offer == null) return string.Empty;
                    string extra = OfferMods != null && OfferMods.Describe().Length > 0 ? $" ({OfferMods.Describe()})" : string.Empty;
                    return IsMine(player) ? $"Take {Offer.DisplayName}{extra} ({TimeLeft:0} s)" : $"{Offer.DisplayName}{extra}: another player's pull";
            }
            return string.Empty;
        }

        public bool CanInteract(GameObject player) => State == Mode.Idle || (State == Mode.Offering && IsMine(player));

        public void Interact(GameObject player) => GunDispenserDirector.Current?.RequestUse();

        private bool IsMine(GameObject player)
        {
            PlayerIdentity id = PlayerIdentity.Of(player);
            return id != null && id.ClientId == Buyer;
        }
    }
}
