using UnityEngine;

namespace Deadfall.Game
{
    /// <summary>Articulated objective visuals. Channel poses use the same fraction as the interaction prompt.</summary>
    internal sealed class ObjectiveMotion
    {
        private readonly ObjectiveProp _prop;
        private readonly Transform[] _parts;
        private readonly Vector3[] _rest;
        private readonly Renderer _indicator;
        private readonly int _slot = -1;
        private readonly MaterialPropertyBlock _color = new MaterialPropertyBlock();
        private float _elapsed, _spin, _flow = .04f;
        private bool _finished;

        public ObjectiveMotion(ObjectiveProp prop, Transform model)
        {
            _prop = prop;
            string[] names;
            string glow;
            switch (prop.Kind)
            {
                case ObjectivePropKind.Generator:
                    names = new[] { "Motor", "Fan", "Meter0", "Meter1" };
                    glow = "G_FF2912";
                    break;
                case ObjectivePropKind.DataTerminal:
                case ObjectivePropKind.LockdownTerminal:
                    names = new[] { "Download" };
                    glow = "G_58DCF6";
                    break;
                case ObjectivePropKind.ContainmentConsole:
                    names = new[] { "SafetyCover", "Pull", "Switch0", "Switch1", "Switch2", "Switch3", "Switch4", "Switch5" };
                    glow = "G_FFA31A";
                    break;
                case ObjectivePropKind.CryoContainer:
                    names = new[] { "Scanner", "Bubbles" };
                    glow = "G_9BE672";
                    break;
                case ObjectivePropKind.ReactorValve:
                    names = new[] { "Wheel", "Pressure", "Beacon" };
                    glow = "G_FFA31A";
                    break;
                case ObjectivePropKind.SampleCase:
                    names = new[] { "Latch-1", "Latch1", "Lid", "Specimens" };
                    glow = "G_9BE672";
                    break;
                case ObjectivePropKind.Keycard:
                    names = new[] { "Card" };
                    glow = "G_9BE672";
                    break;
                default:
                    names = new[] { "Door-1", "Door1" };
                    glow = "G_FF2912";
                    break;
            }
            _parts = new Transform[names.Length];
            _rest = new Vector3[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                var part = _parts[i] = model.Find(names[i]);
                if (part != null) _rest[i] = part.localPosition;
                else Debug.LogWarning($"Missing {names[i]} on {model.name}", model);
            }
            Transform source = prop.Kind == ObjectivePropKind.SecurityLocker ? _parts[1]
                : prop.Kind == ObjectivePropKind.ReactorValve ? _parts[2] : model;
            if (source != null && source.TryGetComponent(out _indicator))
            {
                var materials = _indicator.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                    if (materials[i] != null && materials[i].name == "Model " + glow) _slot = i;
            }
            Pose();
        }

        private void Turn(int i, Vector3 axis, float degrees)
        {
            if (_parts[i] != null) _parts[i].localRotation = Quaternion.AngleAxis(degrees, axis);
        }

        private void Move(int i, Vector3 delta)
        {
            if (_parts[i] != null) _parts[i].localPosition = _rest[i] + delta;
        }

        private static float Ramp(float x, float a, float b) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        public void Pose()
        {
            float p = _prop.Done ? 1f : _prop.Progress01;
            switch (_prop.Kind)
            {
                case ObjectivePropKind.Generator:
                    Turn(2, Vector3.forward, Mathf.Lerp(-93f, 59f, p));
                    Turn(3, Vector3.forward, Mathf.Lerp(-93f, 7f, p));
                    if (p == 0f) Move(0, Vector3.zero);
                    break;
                case ObjectivePropKind.DataTerminal:
                case ObjectivePropKind.LockdownTerminal:
                    if (_parts[0] != null) _parts[0].localScale = new Vector3(Mathf.Max(.01f, p), 1, 1);
                    break;
                case ObjectivePropKind.ContainmentConsole:
                    for (int i = 0; i < 6; i++)
                        Turn(i + 2, Vector3.right, 33f - 64f * Ramp(p, .06f * i, .06f * i + .07f));
                    Turn(0, Vector3.right, 86f * Ramp(p, .38f, .61f));
                    Turn(1, Vector3.right, 52f * Ramp(p, .65f, 1f));
                    break;
                case ObjectivePropKind.CryoContainer:
                    Move(0, Vector3.up * Mathf.Lerp(-.59f, .51f, p));
                    break;
                case ObjectivePropKind.ReactorValve:
                    Turn(0, Vector3.up, 527f * p);
                    Turn(1, Vector3.forward, Mathf.Lerp(95f, -51f, p));
                    break;
            }
            UpdateIndicator();
        }

        private void UpdateIndicator()
        {
            if (_slot < 0) return;
            Color c;
            if (_prop.Done) c = new Color(.18f, 1f, .36f);
            else if (_prop.Health01 < .5f) c = Color.red;
            else if (_prop.Started) c = Color.Lerp(new Color(1, .34f, .05f), Color.yellow, _prop.Progress01);
            else if (_prop.Kind == ObjectivePropKind.LockdownTerminal) c = new Color(1f, .52f, .08f);
            else return;
            _color.SetColor("_BaseColor", c);
            _color.SetColor("_Color", c);
            _color.SetColor("_EmissionColor", c * 1.6f);
            _indicator.SetPropertyBlock(_color, _slot);
        }

        public void Tick(float dt)
        {
            if (_finished) return;
            switch (_prop.Kind)
            {
                case ObjectivePropKind.Generator:
                    float speed = _prop.Done ? 1f : Mathf.Sqrt(_prop.Progress01);
                    if (speed <= 0f) return;
                    _spin = (_spin + dt * 560f * speed) % 360f;
                    Turn(1, Vector3.forward, _spin);
                    float phase = _spin * Mathf.Deg2Rad;
                    Move(0, new Vector3(.004f * Mathf.Sin(phase * 5f), .006f * Mathf.Cos(phase * 6f), 0f) * speed);
                    break;
                case ObjectivePropKind.ReactorValve:
                    if (_prop.Done) return;
                    _spin = (_spin + dt * 230f) % 360f;
                    Turn(2, Vector3.up, -_spin);
                    break;
                case ObjectivePropKind.CryoContainer:
                    if (_prop.Done || _prop.Health01 <= 0f) return;
                    _flow = Mathf.Repeat(_flow + dt * .09f, .4f);
                    Move(1, Vector3.up * (_flow - .04f));
                    break;
                default:
                    if (_prop.Done && !_prop.IsChannel) Pickup(dt);
                    break;
            }
        }

        private void Pickup(float dt)
        {
            // Rewards and collision change on acceptance. Only the visual follow-through is timed.
            _elapsed += dt;
            float t = _elapsed;
            switch (_prop.Kind)
            {
                case ObjectivePropKind.SampleCase:
                    Turn(0, Vector3.right, 108f * Ramp(t, 0, .13f));
                    Turn(1, Vector3.right, 108f * Ramp(t, .04f, .17f));
                    Turn(2, Vector3.right, -99f * Ramp(t, .17f, .51f));
                    Move(3, Vector3.up * (.078f * Ramp(t, .5f, .72f)));
                    _finished = t >= 1.15f;
                    break;
                case ObjectivePropKind.Keycard:
                    Move(0, Vector3.up * (.235f * Ramp(t, 0, .38f)));
                    _finished = t >= .42f;
                    break;
                case ObjectivePropKind.SecurityLocker:
                    Turn(0, Vector3.up, 111f * Ramp(t, 0, .64f));
                    Turn(1, Vector3.up, -111f * Ramp(t, .08f, .72f));
                    _finished = t >= .72f;
                    return;
            }
            if (_finished) _prop.gameObject.SetActive(false);
        }
    }
}
