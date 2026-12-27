using System.Collections.Generic;
using Deadfall.World;
using Unity.Netcode;
using UnityEngine;

namespace Deadfall.Game
{
    // Placement queries see different colliders on each peer. Preserve the host's list
    // order as well as the poses, since purchases use list indices on the wire.
    internal sealed class StationLayout
    {
        internal readonly List<Pose> Ammo = new List<Pose>();
        internal readonly List<(PerkKind kind, Pose pose)> Perks = new List<(PerkKind, Pose)>();
        internal Pose? Forge, Bench;

        internal static void Write(FastBufferWriter w, BuiltMap map)
        {
            var ammo = AmmoStationDirector.Current;
            var perks = PerkMachineDirector.Current;
            ammo?.EnsureBuilt(map);
            perks?.EnsureBuilt(map);
            void WritePose(Transform t)
            {
                w.WriteValueSafe(t.position);
                w.WriteValueSafe(t.eulerAngles.y);
            }
            w.WriteValueSafe((byte)(ammo?.Stations.Count ?? 0));
            if (ammo) foreach (var station in ammo.Stations) WritePose(station.transform);
            w.WriteValueSafe((byte)(perks?.Machines.Count ?? 0));
            if (perks) foreach (var machine in perks.Machines)
            {
                w.WriteValueSafe((byte)machine.Perk);
                WritePose(machine.transform);
            }
            w.WriteValueSafe(perks && perks.Forge);
            if (perks && perks.Forge) WritePose(perks.Forge.transform);
            w.WriteValueSafe(perks && perks.Bench);
            if (perks && perks.Bench) WritePose(perks.Bench.transform);
        }

        internal static StationLayout Read(FastBufferReader r)
        {
            Pose ReadPose()
            {
                r.ReadValueSafe(out Vector3 p);
                r.ReadValueSafe(out float yaw);
                return new Pose(p, Quaternion.Euler(0, yaw, 0));
            }
            var layout = new StationLayout();
            r.ReadValueSafe(out byte ammo);
            for (int i = 0; i < ammo; i++) layout.Ammo.Add(ReadPose());
            r.ReadValueSafe(out byte perks);
            for (int i = 0; i < perks; i++)
            {
                r.ReadValueSafe(out byte kind);
                layout.Perks.Add(((PerkKind)kind, ReadPose()));
            }
            r.ReadValueSafe(out bool forge);
            if (forge) layout.Forge = ReadPose();
            r.ReadValueSafe(out bool bench);
            if (bench) layout.Bench = ReadPose();
            return layout;
        }

        internal void Apply(BuiltMap map)
        {
            AmmoStationDirector.Current?.ApplyLayout(map, Ammo);
            PerkMachineDirector.Current?.ApplyLayout(map, this);
        }
    }
}
