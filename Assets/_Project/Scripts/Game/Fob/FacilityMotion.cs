using Deadfall.Net;
using Deadfall.Rules.Progression;
using UnityEngine;

namespace Deadfall.Game
{
    // The order and pivot coordinates come from Tools/Blender/facilities.py.
    internal sealed class FacilityMotion
    {
        private readonly FacilityId _id;
        private readonly Transform[] _parts;
        private readonly Vector3[] _rests;
        private readonly Quaternion[] _angles;
        private float _elapsed;

        internal FacilityMotion(Transform model, FacilityId id)
        {
            _id = id;
            var (rig, count) = id switch
            {
                FacilityId.Armory => (0, 6),
                FacilityId.ResearchLab => (1, 2),
                FacilityId.EngineeringWorkshop => (2, 3),
                FacilityId.IntelligenceCenter => (3, 4),
                FacilityId.TrainingRange => (4, 2),
                FacilityId.TrophyRoom => (5, 3),
                _ => (6, 3)
            };
            _parts = new Transform[count];
            _rests = new Vector3[count];
            _angles = new Quaternion[count];
            for (int i = 0; i < count; i++)
            {
                var part = _parts[i] = model.Find($"Rig{rig}_{i}");
                if (part == null) continue;
                _rests[i] = part.localPosition;
                _angles[i] = part.localRotation;
            }
            Pose(0);
        }

        private void Move(int i, float lift = 0, float yaw = 0, float pitch = 0, float roll = 0)
        {
            if (_parts[i] == null) return;
            _parts[i].SetLocalPositionAndRotation(_rests[i] + Vector3.up * lift,
                _angles[i] * Quaternion.Euler(pitch, yaw, roll));
        }

        internal void Pose(float desk)
        {
            _elapsed = desk == 0 ? 0 : _elapsed + Time.unscaledDeltaTime;
            var session = SessionService.Current;
            float seconds = session != null && (session.IsConnectedClient || session.IsHost)
                ? (float)(session.HostTime % 6) : _elapsed;
            float phase = seconds * (Mathf.PI / 3);
            float u = Mathf.SmoothStep(0, 1, desk);
            float sweep = Mathf.Sin(phase) * u;
            switch (_id)
            {
                case FacilityId.Armory:
                    float open = Mathf.SmoothStep(0, 88, desk / .7f);
                    for (int i = 0; i < 6; i += 3)
                    {
                        Move(i, Mathf.SmoothStep(0, .19f, (desk - .4f) / .6f));
                        Move(i + 1, yaw: open);
                        Move(i + 2, yaw: -open);
                    }
                    break;
                case FacilityId.ResearchLab:
                    Move(0, .844f * (1 - Mathf.Cos(phase)) * u);
                    Move(1, yaw: -180 * u);
                    break;
                case FacilityId.EngineeringWorkshop:
                    Move(0, yaw: -43 * sweep);
                    Move(1, .515f * u);
                    Move(2, .515f * u, -92 * u);
                    break;
                case FacilityId.IntelligenceCenter:
                    for (int i = 0; i < 2; i++)
                    {
                        Move(i, yaw: -39 * sweep);
                        Move(i + 2, roll: desk == 0 ? 0 : 120 * seconds);
                    }
                    break;
                case FacilityId.TrainingRange:
                    for (int i = 0; i < 2; i++)
                    {
                        float raised = Mathf.SmoothStep(0, 1, .5f + Mathf.Sin(phase * 2 - i * 1.6f));
                        Move(i, pitch: 76 * (1 - u * raised));
                    }
                    break;
                case FacilityId.TrophyRoom:
                    Move(0, yaw: -38 * sweep);
                    Move(1, yaw: -38 * sweep);
                    Move(2, yaw: -76 * sweep);
                    break;
                case FacilityId.CommandCenter:
                    Move(0, yaw: -43 * sweep);
                    Move(1, yaw: 43 * sweep);
                    Move(2, .11f * u, -90 * u);
                    break;
            }
        }
    }
}
