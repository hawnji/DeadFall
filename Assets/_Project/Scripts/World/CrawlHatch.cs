using Deadfall.Core;
using Deadfall.Rules.Common;
using UnityEngine;

namespace Deadfall.World
{
    /// <summary>Only the lid moves. The grate anchor remains the navigation target.</summary>
    public sealed class CrawlHatch : MonoBehaviour
    {
        private const float Warning = .8f;
        private const float Clearance = .1f;
        private Transform _lid;
        private double _holdUntil, _liftAt;
        private float _startAngle, _angle, _liftDuration;

        internal void Init(Transform lid)
        {
            _lid = lid;
            enabled = false;
        }

        public void Dive(float sinkSeconds) => Lift(.105f, sinkSeconds);

        public void Approach(float travel, float riseSeconds)
        {
            StartCoroutine(Warn(Time.timeAsDouble + travel, riseSeconds));
        }

        private System.Collections.IEnumerator Warn(double arrival, float rise)
        {
            while (Time.timeAsDouble < arrival - Warning) yield return null;
            GameAudio.Play(SfxId.BarricadeBreak, transform.position + Vector3.up * .2f, .45f, 1.6f);
            // Complete the lift by the first frame of emergence.
            while (Time.timeAsDouble < arrival - .24f - Clearance)
            {
                if (!enabled)
                {
                    float t = (float)(Time.timeAsDouble - arrival) + Warning;
                    SetAngle(8f * Mathf.Clamp01(t / Warning) * Mathf.Pow(Mathf.Sin(t * 29), 2));
                }
                yield return null;
            }
            float left = Mathf.Max(0f, (float)(arrival - Time.timeAsDouble));
            Lift(Mathf.Max(0, left - Clearance), left + rise);
        }

        private void Lift(float duration, float hold)
        {
            _liftAt = Time.timeAsDouble;
            _liftDuration = duration;
            _startAngle = _angle;
            _holdUntil = System.Math.Max(_holdUntil, _liftAt + hold + .065);
            enabled = true;
        }

        private void LateUpdate()
        {
            float elapsed = (float)(Time.timeAsDouble - _liftAt);
            float closing = (float)(Time.timeAsDouble - _holdUntil);
            if (elapsed < _liftDuration) SetAngle(Mathf.SmoothStep(_startAngle, 73, elapsed / _liftDuration));
            else if (closing <= 0) SetAngle(73);
            else if (closing < .33f) SetAngle(73 * (1 - Mathf.Pow(closing / .33f, 2)));
            else if (closing < .65f)
            {
                float t = closing - .33f;
                SetAngle(8 * Mathf.Abs(Mathf.Sin(t * 24)) * Mathf.Exp(-t * 15));
            }
            else { SetAngle(0); enabled = false; }
        }

        private void SetAngle(float value)
        {
            _angle = value;
            _lid.localRotation = Quaternion.Euler(value, 0, 0);
        }

        public void ResetLid()
        {
            StopAllCoroutines();
            _holdUntil = 0;
            enabled = false;
            SetAngle(0);
        }
    }
}
