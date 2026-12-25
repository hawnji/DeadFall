using UnityEngine;

namespace Deadfall.Core
{
    /// <summary>Shared by the buildable sentry and the smaller class turret. Only the visuals move.</summary>
    public sealed class SentryMotion
    {
        private readonly Transform _base, _head, _pivot, _strap;
        private readonly Transform[] _legs = new Transform[3], _slides = new Transform[2];
        private readonly Vector3[] _axes = new Vector3[3], _rest = new Vector3[2];
        private readonly float[] _kick = new float[2];
        private readonly float _scale;
        private float _age;
        private int _next;

        public SentryMotion(Transform stand, Transform head, Transform pivot, float scale)
        {
            _base = stand;
            _head = head;
            _pivot = pivot;
            _scale = scale;
            if (stand != null)
            {
                _strap = stand.Find("Ratchet");
                for (int i = 0; i < 3; i++)
                {
                    var leg = _legs[i] = stand.Find("Outrigger" + i);
                    if (leg != null) _axes[i] = Vector3.Cross(Vector3.up, leg.localPosition).normalized;
                }
            }
            if (head != null)
                for (int i = 0; i < 2; i++)
                {
                    var slide = _slides[i] = head.Find("Slide" + i);
                    if (slide != null) _rest[i] = slide.localPosition;
                }
            Tick(0f);
        }

        public void Tick(float dt)
        {
            if (_age < 1.2f && _strap != null && _head != null)
            {
                _age += dt;
                float angle = Mathf.SmoothStep(20f, 0f, _age / 1.2f);
                for (int i = 0; i < 3; i++)
                    if (_legs[i] != null) _legs[i].localRotation = Quaternion.AngleAxis(angle, _axes[i]);

                // Rotate the foot offset around its hinge and compensate for the change in height.
                float s = Mathf.Sin(angle * Mathf.Deg2Rad), c = Mathf.Cos(angle * Mathf.Deg2Rad);
                float radius = .262f * (c - 1f) - .405f * s;
                float rise = .405f * (1f - c) - .262f * s;
                float tension = 1f + radius * .42f / .258f;
                _strap.localScale = new Vector3(tension, 1f, tension);
                _strap.localPosition = Vector3.up * (.286f + .42f * rise);
                _base.localPosition = Vector3.up * ((.061f * s - rise) * _scale);
            }
            if (_base != null && _head != null && _strap != null)
                _head.position = _pivot.position + _base.parent.up * _base.localPosition.y;
            for (int i = 0; i < 2; i++)
            {
                if (_kick[i] <= 0f) continue;
                _kick[i] = Mathf.Max(0f, _kick[i] - dt / .16f);
                _slides[i].localPosition = _rest[i] - Vector3.forward * Mathf.SmoothStep(0f, .058f, _kick[i]);
            }
        }

        public Vector3 Fire()
        {
            int i = _next;
            _next ^= 1;
            Transform slide = _slides[i];
            if (slide == null) return _pivot.position + _pivot.forward * (.8f * _scale);
            Vector3 muzzle = slide.TransformPoint(Vector3.forward * .48f);
            _kick[i] = 1f;
            slide.localPosition = _rest[i] - Vector3.forward * .058f;
            return muzzle;
        }
    }
}
