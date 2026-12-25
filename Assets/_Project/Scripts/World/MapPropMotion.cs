using Deadfall.Core;
using UnityEngine;

namespace Deadfall.World
{
    /// <summary>Local dressing only. Control state comes from DoorSwitch or the grid generator.</summary>
    public sealed class MapPropMotion : MonoBehaviour
    {
        public static bool Blackout { get; set; }
        private string _id;
        private Transform _part, _gas, _left, _right;
        private Vector3 _rest, _gasRest;
        private Light _roomLight;
        private float _intensity, _phase, _spin, _power;
        private bool _grid, _online, _restart;
        private float _progress;
        private Renderer _indicator;
        private int _slot = -1, _amber = -1, _red = -1;
        private MaterialPropertyBlock _block;
        private Color _last;
        private bool _hasColor;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPower() => Blackout = false;

        // FBX coordinates are normalized per axis for Skin. Cancel that nonuniform scale
        // at the hinge and restore it on the mesh, so rotation doesn't stretch the part.
        internal static Transform Pivot(Transform root, string name, Vector3 size)
        {
            var mesh = root.Find(name);
            if (mesh == null || size == Vector3.one) return mesh;
            var pivot = new GameObject(name + " Pivot").transform;
            pivot.SetParent(root, false);
            pivot.localPosition = mesh.localPosition;
            pivot.localScale = new Vector3(1f / size.x, 1f / size.y, 1f / size.z);
            mesh.SetParent(pivot, false);
            mesh.localPosition = Vector3.zero;
            mesh.localScale = Vector3.Scale(mesh.localScale, size);
            return pivot;
        }

        public static MapPropMotion Attach(GameObject model, string id, Light roomLight = null)
        {
            if (model == null) return null;
            Transform root = model.transform;
            Transform part;
            switch (id)
            {
                case "prop_fusebox": part = root.Find("Cover"); break;
                case "prop_wall_vent": part = root.Find("Slats"); break;
                case "prop_light_fixture": part = Pivot(root, "Pendant", new Vector3(1.4f, .14f, .5f)); break;
                case "prop_locker": part = root.Find("Locker-1"); break;
                case "prop_lab_bench": part = Pivot(root, "Turret", new Vector3(2.4f, .95f, .9f)); break;
                case "prop_tank": part = Pivot(root, "Specimen", new Vector3(1.2f, 2.4f, 1.2f)); break;
                case "prop_server_rack": part = root.Find("Activity"); break;
                case "prop_desk": part = root.Find("Cursor"); break;
                case "prop_generator": part = root.Find("Rotor"); break;
                default: return null;
            }
            if (part == null) return null;
            var m = model.AddComponent<MapPropMotion>();
            m._part = part;
            m._id = id;
            m._rest = part.localPosition;
            m._phase = Mathf.Repeat(root.position.x * .73f + root.position.z * .43f, 6.28f);
            if (id == "prop_tank")
            {
                m._gas = root.Find("Gas");
                if (m._gas != null) m._gasRest = m._gas.localPosition;
            }
            if (id == "prop_generator")
            {
                m._left = root.Find("Dial0");
                m._right = root.Find("Dial1");
                m.BindIndicator(root, "Model G_9BE672");
            }
            if (id == "prop_light_fixture")
            {
                m._roomLight = roomLight;
                m._intensity = roomLight != null ? roomLight.intensity : 1f;
                m.BindIndicator(part.Find("Pendant"), "Model G_FFB953");
            }
            m.LateUpdate();
            return m;
        }

        private void BindIndicator(Transform source, string name)
        {
            if (source == null || !source.TryGetComponent(out _indicator)) return;
            var mats = _indicator.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                if (mats[i].name == name) _slot = i;
                else if (mats[i].name == "Model G_FFA31A") _amber = i;
                else if (mats[i].name == "Model G_FF2912") _red = i;
            }
            _block = new MaterialPropertyBlock();
        }

        private void Indicator(Color color)
        {
            if (_slot < 0 || (_hasColor && _last == color)) return;
            _last = color;
            _hasColor = true;
            if (_id == "prop_generator")
            {
                SetLight(_slot, color == Color.green ? color : Color.black);
                SetLight(_amber, color == Color.yellow ? color : Color.black);
                SetLight(_red, color == Color.red ? color : Color.black);
            }
            else SetLight(_slot, color);
        }

        private void SetLight(int slot, Color color)
        {
            if (slot < 0) return;
            _block.SetColor("_BaseColor", color);
            _block.SetColor("_Color", color);
            _block.SetColor("_EmissionColor", color * 1.6f);
            _indicator.SetPropertyBlock(_block, slot);
        }

        public void SetGenerator(bool online, bool restarting, float progress)
        {
            _grid = true;
            _online = online;
            _restart = restarting;
            _progress = Mathf.Clamp01(progress);
            _power = online ? 1f : restarting ? _progress : 0f;
            Generator(0);
        }

        private void Generator(float dt)
        {
            if (!_grid) _power = Mathf.MoveTowards(_power, Blackout ? 0 : 1, dt * .85f);
            _spin = Mathf.Repeat(_spin + 560f * _power * dt, 360);
            _part.localRotation = Quaternion.Euler(0, 0, _spin);
            float vibration = _power * 2f * Mathf.Sin(Time.time * 9f);
            if (_left != null) _left.localRotation = Quaternion.Euler(0, 0, -95 + 154 * _power + vibration);
            if (_right != null) _right.localRotation = Quaternion.Euler(0, 0, -95 + 86 * _power - vibration);
            bool running = _grid ? _online : !Blackout;
            Indicator(running ? Color.green : _restart ? Color.yellow : Color.red);
        }

        private void LateUpdate()
        {
            float t = Time.time + _phase;
            switch (_id)
            {
                case "prop_generator": Generator(Time.deltaTime); break;
                case "prop_light_fixture":
                    _part.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(2.7f * t) * 4);
                    float light = _roomLight == null ? 1 : _roomLight.enabled ?
                        Mathf.Clamp01(_roomLight.intensity / Mathf.Max(.01f, _intensity)) : 0;
                    Indicator(new Color(light, light * .62f, light * .21f));
                    break;
                case "prop_locker":
                    _part.localRotation = Quaternion.Euler(0, 67 + Mathf.Sin(t * 1.3f) * 11, 0);
                    break;
                case "prop_fusebox":
                    _part.localRotation = Quaternion.Euler(0, 29 + Mathf.Sin(t * 1.5f) * 8, 0);
                    break;
                case "prop_wall_vent":
                    float hit = Mathf.Repeat(t, 8);
                    _part.localRotation = Quaternion.Euler(-Mathf.Abs(Mathf.Sin(10 * hit)) * 11 * Mathf.Exp(-3 * hit), 0, 0);
                    break;
                case "prop_lab_bench":
                    float step = Mathf.Repeat(t, 15) / 5;
                    _part.localRotation = Quaternion.Euler(0, -120 * (Mathf.Floor(step) + Mathf.SmoothStep(0, 1, Mathf.Repeat(step, 1) * 6)), 0);
                    break;
                case "prop_tank":
                    _part.localPosition = _rest + Vector3.up * (.045f / 2.4f * Mathf.Sin(t * 1.57f));
                    _part.localRotation = Quaternion.Euler(0, 0, 5 * Mathf.Sin(t * 1.57f));
                    if (_gas != null) _gas.localPosition = _gasRest + Vector3.up * ((Mathf.Repeat(t, 4) * .0875f - .04f) / 2.4f);
                    break;
                case "prop_server_rack":
                case "prop_desk":
                    bool on = !Blackout && Mathf.Repeat(t * (_id == "prop_desk" ? 1 : 3), 1) < .5f;
                    if (_part.gameObject.activeSelf != on) _part.gameObject.SetActive(on);
                    break;
            }
        }
    }
}
