using System.Collections.Generic;
using Deadfall.Core;
using Deadfall.Net;
using UnityEngine;

namespace Deadfall.Game
{
    // The gun cabinet is driven by GunDispenser.Mode. All other machines run
    // a single cycle after the authoritative transaction has succeeded.
    internal enum StationUse : byte { Bench, Forge, Ammo, Syringe, Perk }

    public sealed class StationMotion : MonoBehaviour
    {
        private struct Track
        {
            public Transform Part;
            public Vector3 Rest, Travel, Turn;
            public Quaternion Rotation;
            public Vector4 Timing;
        }

        private readonly List<Track> _tracks = new List<Track>(4);
        private double _started;
        private const float Duration = 1.35f;
        public Transform Lift { get; private set; }
        public bool Cycling => _forge ? _forge.Busy : enabled && Lift == null;
        private WeaponForge _forge;
        internal static double Now => SessionService.Current != null ? SessionService.Current.HostTime : Time.timeAsDouble;

        internal static string PerkId(PerkKind perk) => perk switch
        {
            PerkKind.SwiftHands => "swift_hands",
            PerkKind.IronHide => "iron_hide",
            PerkKind.FieldMedic => "field_medic",
            _ => "fleet_foot"
        };

        internal static StationMotion Install(GameObject root, string id, Vector3 center, Vector3 size)
        {
            GameObject model = ModelLibrary.Spawn("station_" + id, root.transform);
            if (model == null) return null;
            var hit = root.AddComponent<BoxCollider>();
            hit.center = center;
            hit.size = size;
            var motion = root.AddComponent<StationMotion>();
            motion.enabled = false;
            motion.Bind(model.transform, id);
            return motion;
        }

        private void Bind(Transform model, string id)
        {
            Transform Add(string name, Vector3 travel, float a, float b, float c, float d, Vector3 turn = default)
            {
                var t = model.Find(id + "_" + name);
                if (!t)
                {
                    Debug.LogError($"Missing moving part {id}_{name}", model);
                    return null;
                }
                _tracks.Add(new Track { Part = t, Rest = t.localPosition, Rotation = t.localRotation,
                    Travel = travel, Turn = turn, Timing = new Vector4(a, b, c, d) });
                return t;
            }

            switch (id)
            {
                case "mod_bench":
                    Add("JawMinus1", Vector3.left * .077f, .12f, .43f, .72f, .96f);
                    Add("Jaw1", Vector3.right * .077f, .12f, .43f, .72f, .96f);
                    Add("Inspectioncarriage", Vector3.left * .829f, .32f, .59f, .64f, .88f);
                    break;
                case "weapon_forge":
                    _forge = GetComponent<WeaponForge>();
                    break;
                case "ammo":
                    Add("Resupplydrawer", Vector3.forward * .229f, .19f, .44f, .72f, .93f);
                    break;
                case "syringe":
                    Add("SafeguardMinus1", Vector3.zero, .06f, .27f, .82f, .99f, Vector3.up * 90f);
                    Add("Safeguard1", Vector3.zero, .06f, .27f, .82f, .99f, Vector3.down * 90f);
                    Add("Injectorcradle", new Vector3(0, .026f, .108f), .29f, .48f, .66f, .81f);
                    break;
                case "gun_dispenser":
                    Add("RollingdoorMinus1", Vector3.down * .463f, 0, .35f, 2, 3);
                    Add("Rollingdoor1", Vector3.up * .463f, 0, .35f, 2, 3);
                    Lift = Add("Lift", new Vector3(0, .021f, .379f), .36f, 1, 2, 3);
                    break;
                default:
                    Add("Dosedrawer", Vector3.forward * .175f, .411f, .556f, .843f, .992f);
                    if (id == "swift_hands")
                    {
                        Add("SpeedfeedMinus1", Vector3.down * .141f, .09f, .26f, .32f, .48f);
                        Add("Speedfeed1", Vector3.up * .141f, .09f, .26f, .32f, .48f);
                    }
                    else if (id == "iron_hide")
                    {
                        Add("Armor1", Vector3.down * .064f, .07f, .35f, .62f, .94f);
                        Add("Armor2", Vector3.down * .128f, .07f, .35f, .62f, .94f);
                    }
                    else if (id == "field_medic")
                        Add("Sterilizer", Vector3.down * .321f, .08f, .40f, .54f, .83f);
                    else Add("Turbine", Vector3.zero, .013f, .891f, 2, 3, Vector3.back * 2160f);
                    break;
            }
        }

        internal void Play(double started)
        {
            _started = started;
            enabled = true;
            Update();
        }

        private void Update()
        {
            float progress = Mathf.Clamp01((float)(Now - _started) / Duration);
            Pose(progress);
            if (progress >= 1f) enabled = false;
        }

        internal void Pose(float progress)
        {
            foreach (var track in _tracks)
            {
                Vector4 t = track.Timing;
                float u = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(t.x, t.y, progress))
                        - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(t.z, t.w, progress));
                track.Part.localPosition = track.Rest + track.Travel * u;
                track.Part.localRotation = track.Rotation * Quaternion.Euler(track.Turn * u);
            }
        }
    }
}
