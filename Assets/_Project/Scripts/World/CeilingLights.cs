using UnityEngine;

namespace Deadfall.World
{
    /// <summary>Two diffusers share the existing bulb, including its blackout and flicker state.</summary>
    [RequireComponent(typeof(Light))]
    public sealed class CeilingLights : MonoBehaviour
    {
        private Light _bulb;
        private Renderer _left, _right;
        private float _nominal, _last = -1;
        private MaterialPropertyBlock _block;

        internal void Bind(Renderer panel)
        {
            if (!_bulb)
            {
                _block = new MaterialPropertyBlock();
                _bulb = GetComponent<Light>();
                _nominal = Mathf.Max(.01f, _bulb.intensity);
                _left = panel;
            }
            else _right = panel;
        }

        private void LateUpdate()
        {
            float level = _bulb.enabled ? Mathf.Clamp01(_bulb.intensity / _nominal) : 0f;
            if (level == _last) return;
            _last = level;
            Color tint = _bulb.color * level;
            _block.SetColor("_EmissionColor", tint * 1.5f);
            _block.SetColor("_BaseColor", tint);
            _block.SetColor("_Color", tint);
            _left.SetPropertyBlock(_block);
            _right.SetPropertyBlock(_block);
        }
    }
}
