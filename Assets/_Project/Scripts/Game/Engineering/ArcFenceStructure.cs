using Deadfall.Combat;
using Deadfall.Core;
using Deadfall.Enemies;
using Deadfall.Rules.Combat;
using UnityEngine;

namespace Deadfall.Game
{
    /// <summary>
    /// Arc Fence: two posts with an electric arc between them. Infected crossing it are slowed and shocked; each zap
    /// drains charge and wears the fence a little. Out of charge, the arc goes dark until refilled with Scrap.
    /// </summary>
    public sealed class ArcFenceStructure : Structure
    {
        public const string WeaponId = "structure.arc_fence";
        private const float TickSeconds = 0.1f;
        private const float HitDistance = 0.9f;
        private const float WearPerZap = 2f;
        private readonly LineRenderer[] _arcs = new LineRenderer[3];
        private readonly System.Collections.Generic.List<(Renderer renderer, int slot)> _lights = new();
        private readonly Vector3[] _points = new Vector3[27];
        private MaterialPropertyBlock _dark;
        private bool _live = true;
        private Material _arcMat;
        private float _tick;
        private float _flash;

        protected override void Build()
        {
            float half = StructureWidth * 0.5f;
            Part(PrimitiveType.Cube, transform, new Vector3(-half, 0.75f, 0f), new Vector3(0.18f, 1.5f, 0.18f), new Color(0.3f, 0.32f, 0.35f), true, tintWithHealth: true);
            Part(PrimitiveType.Cube, transform, new Vector3(half, 0.75f, 0f), new Vector3(0.18f, 1.5f, 0.18f), new Color(0.3f, 0.32f, 0.35f), true);
            Dress("eng_arc_post", transform, new Vector3(-half, 0f, 0f));
            Transform right = Dress("eng_arc_post", transform, new Vector3(half, 0f, 0f));
            if (right != null) right.localRotation = Quaternion.Euler(0f, 180f, 0f);
            HidePlaceholders();
            foreach (var renderer in GetComponentsInChildren<MeshRenderer>())
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                    if (materials[i] != null && materials[i].name.StartsWith("Model G_"))
                        _lights.Add((renderer, i));
            }
            _dark = new MaterialPropertyBlock();
            _dark.SetColor("_EmissionColor", Color.black);
            _dark.SetColor("_BaseColor", Color.gray * .2f);
            _dark.SetColor("_Color", Color.gray * .2f);
            _arcMat = RuntimeMaterials.CreateEmissive(new Color(.24f, .72f, 1f), 2f);
            for (int i = 0; i < _arcs.Length; i++)
            {
                var line = _arcs[i] = new GameObject("Arc" + i).AddComponent<LineRenderer>();
                line.transform.SetParent(transform, false);
                line.sharedMaterial = _arcMat;
                line.useWorldSpace = false;
                line.positionCount = _points.Length;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            TickVisual(0f);
        }

        private float StructureWidth => Stats.Range > 0f ? Stats.Range : 3.2f;

        protected override void TickHost(float dt)
        {
            if (Supply <= 0f || !Powered) return;
            _tick += dt;
            if (_tick < TickSeconds) return;
            _tick -= TickSeconds;
            Vector3 a = transform.position - transform.right * (StructureWidth * 0.5f);
            Vector3 b = transform.position + transform.right * (StructureWidth * 0.5f);
            int zapped = 0;
            var all = Hostiles.All;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                if (!(all[i] is Enemy e) || !e.IsAlive) continue;
                Vector3 p = e.transform.position;
                if (Mathf.Abs(p.y - transform.position.y) > 2f) continue;
                if (DistanceToSegmentXZ(p, a, b) > HitDistance + e.Definition.Radius) continue;
                e.ApplySlow(Stats.Rate, 0.5f);
                GameObject owner = OwnerObject;
                e.ApplyDamage(new DamageInfo
                {
                    Amount = Stats.Damage * TickSeconds * (1f - Mathf.Clamp01(e.DamageReduction)),
                    Zone = HitZone.Body,
                    Point = e.AimPoint,
                    Direction = transform.forward,
                    Source = owner != null ? owner : gameObject,
                    WeaponId = WeaponId,
                });
                zapped++;
            }
            if (zapped == 0) return;
            Supply = Mathf.Max(0f, Supply - TickSeconds);
            _flash = 0.15f;
            EngineeringDirector.Current?.MarkDirty();
            ApplyDamage(new DamageInfo { Amount = WearPerZap * zapped * TickSeconds * 5f, Zone = HitZone.Body, Source = gameObject });
        }

        protected override void TickVisual(float dt)
        {
            bool live = Supply > 0f && Powered;
            if (_live != live)
            {
                _live = live;
                foreach (var line in _arcs) line.enabled = live;
                foreach (var light in _lights) light.renderer.SetPropertyBlock(live ? null : _dark, light.slot);
            }
            _flash = Mathf.Max(0f, _flash - dt);
            if (!live) return;
            float span = StructureWidth - .26f;
            float pulse = 1f + _flash / .15f;
            float phase = Time.time * 34f + Id;
            for (int i = 0; i < _arcs.Length; i++)
            {
                var line = _arcs[i];
                line.widthMultiplier = (i == 0 ? .028f : i == 1 ? .012f : .008f) * pulse;
                for (int j = 0; j < _points.Length; j++)
                {
                    float u = (float)j / (_points.Length - 1);
                    float spread = (.035f + .046f * i) * pulse * (4f * u * (1f - u));
                    float a = phase + j * j * 1.73f + i * 4f;
                    _points[j] = new Vector3((u - .5f) * span, .9f + spread * Mathf.Sin(a),
                        spread * .55f * Mathf.Cos(a * .81f));
                }
                line.SetPositions(_points);
            }
        }

        protected override void OnDestroy()
        {
            if (_arcMat != null) Destroy(_arcMat);
            base.OnDestroy();
        }

        private static float DistanceToSegmentXZ(Vector3 p, Vector3 a, Vector3 b)
        {
            var p2 = new Vector2(p.x, p.z);
            var a2 = new Vector2(a.x, a.z);
            var b2 = new Vector2(b.x, b.z);
            Vector2 ab = b2 - a2;
            float t = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector2.Dot(p2 - a2, ab) / ab.sqrMagnitude) : 0f;
            return Vector2.Distance(p2, a2 + ab * t);
        }
    }
}
