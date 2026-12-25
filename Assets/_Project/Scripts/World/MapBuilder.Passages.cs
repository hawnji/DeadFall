using System.Collections.Generic;
using Deadfall.Rules.World;
using UnityEngine;

namespace Deadfall.World
{
    public sealed partial class MapBuilder
    {
        private static bool HasServiceRun(PlacedRoom room) =>
            room.Template.Role == RoomRole.Corridor && (room.Width == 1 || room.Depth2 == 1);

        // This pass never consumes a placement roll or contributes a collider.
        private void DressPassages(BuiltMap map)
        {
            var layout = map.Layout;
            var kit = new GameObject("Passages").AddComponent<PassageKit>();
            kit.transform.SetParent(map.Root, false);
            kit.Init(layout.Kit);
            foreach (var breach in map.Breaches)
                breach.Visual = new PassageKit.BoardRig(kit, breach.transform);
            foreach (var vent in map.CrawlVents)
                vent.Grate.gameObject.AddComponent<CrawlHatch>().Init(kit.Grate(vent.Grate));
            foreach (var panel in map.SecretPanels)
            {
                // Keep the visual outside the disabled hitbox so the fragments can finish falling.
                var link = layout.Connections[panel.ConnectionIndex];
                bool a = layout.Rooms[link.RoomA].Template.Role != RoomRole.Secret;
                var room = layout.Rooms[a ? link.RoomA : link.RoomB];
                int slot = a ? link.SocketA : link.SocketB;
                var facing = room.SocketFacing(slot);
                var frame = new GameObject("Secret hatch").transform;
                frame.SetParent(kit.transform, false);
                frame.SetPositionAndRotation(EdgeMid(room.SocketCell(slot), facing), Quaternion.LookRotation(-Inward(facing)));
                panel.GetComponent<Renderer>().enabled = false;
                panel.Visual = new PassageKit.PanelRig(kit, frame);
            }
            var doors = new Dictionary<int, SectorDoor>();
            foreach (var door in map.Doors) doors.Add(door.ConnectionIndex, door);
            for (int i = 0; i < layout.Connections.Count; i++)
            {
                var link = layout.Connections[i];
                if (link.Secret) continue;
                doors.TryGetValue(i, out var door);
                Frame(layout.Rooms[link.RoomA], link.SocketA, door);
                Frame(layout.Rooms[link.RoomB], link.SocketB, door);
            }

            void Frame(PlacedRoom r, int socket, SectorDoor door)
            {
                var cell = r.SocketCell(socket);
                Dir dir = r.SocketFacing(socket);
                if (OpeningAt(layout, r, cell, dir) != Opening.Door) return;
                bool corner = OpeningAt(layout, r, cell, dir.Rotate(1)) != Opening.None ||
                    OpeningAt(layout, r, cell, dir.Rotate(3)) != Opening.None;
                kit.Frame(EdgeMid(cell, dir), -Inward(dir), r.Sector, door, corner);
            }

            foreach (var room in layout.Rooms)
            {
                if (room.Template.Role != RoomRole.Corridor) continue;
                // BuildRoom adds rooms to the map in index order before closets and doors.
                Transform source = map.Root.GetChild(room.Index);
                var hardware = new List<Vector3>();
                foreach (Transform child in source)
                    if (child.name == "Model_prop_extinguisher" || child.name == "Model_prop_wall_vent" || child.name == "Model_prop_fusebox")
                        hardware.Add(child.position);
                foreach (var sw in map.Switches)
                    if (layout.Connections[sw.ConnectionIndex].SwitchRoom == room.Index) hardware.Add(sw.transform.position);
                foreach (var loot in map.Loot) if (loot.Room == room.Index) hardware.Add(loot.Position);

                Cell panelCell = default;
                Dir panelSide = default;
                bool hasPanel = false;
                if (HasServiceRun(room))
                {
                    // Prefer a gated end. Look for a free bay under the pipe bank first.
                    int end = -1;
                    for (int s = 0; s < room.Template.Sockets.Count; s++)
                    {
                        if ((room.SocketFacing(s).Dx() == 0) != (room.Width == 1)) continue;
                        if (end < 0) end = s;
                        if (!layout.IsConnected(room.Index, s, out var link) || link.Secret) continue;
                        end = s;
                        if (link.IsDoor) break;
                    }
                    if (end >= 0)
                    {
                        var start = room.SocketCell(end);
                        var axis = room.SocketFacing(end);
                        kit.Services(EdgeMid(start, axis), -Inward(axis), room.Template.CellCount);
                        for (int side = 3; side >= 1 && !hasPanel; side -= 2)
                        {
                            var normal = axis.Rotate(side);
                            var c = start;
                            for (int j = 0; j < room.Template.CellCount; j++, c = c.Step(axis.Rotate(2)))
                            {
                                if (OpeningAt(layout, room, c, normal) != Opening.None) continue;
                                Vector3 face = EdgeMid(c, normal) + Inward(normal) * (WallThickness + .01f);
                                face -= Vector3.Cross(Vector3.up, -Inward(normal)) * .23f;
                                if (hardware.Exists(p => Vector3.ProjectOnPlane(p - face, Vector3.up).sqrMagnitude < 4.41f)) continue;
                                kit.Panel(face, -Inward(normal));
                                panelCell = c;
                                panelSide = normal;
                                hasPanel = true;
                                break;
                            }
                        }
                    }
                }

                int bay = 0;
                foreach (var c in room.Cells())
                {
                    Vector3 center = new Vector3((c.X + .5f) * _cs, 0, (c.Z + .5f) * _cs);
                    for (int i = 0; i < 4; i++)
                    {
                        var d = (Dir)i;
                        var next = c.Step(d);
                        if (room.Contains(next))
                        {
                            // One transverse support per shared edge. Skip inside corners
                            // where another rib or the end of a gate would intersect it.
                            if ((d == Dir.East || d == Dir.North) &&
                               !room.Contains(c.Step(d.Rotate(1))) && !room.Contains(c.Step(d.Rotate(3))) &&
                               !room.Contains(next.Step(d.Rotate(1))) && !room.Contains(next.Step(d.Rotate(3))))
                                kit.Support(EdgeMid(c, d), -Inward(d));
                            continue;
                        }
                        if (OpeningAt(layout, room, c, d) != Opening.None) continue;
                        // Don't wrap a long side panel across a short end cap.
                        if (!room.Contains(c.Step(d.Rotate(1))) && !room.Contains(c.Step(d.Rotate(3)))) continue;
                        var outward = -Inward(d);
                        var face = center + outward * (_cs * .5f - WallThickness);
                        bool free = !(hasPanel && panelCell.Equals(c) && panelSide == d), upper = true, lower = true;
                        foreach (var item in hardware)
                        {
                            var delta = item - face;
                            float h = delta.y;
                            delta.y = 0;
                            if (Mathf.Abs(Vector3.Dot(delta, outward)) > .8f || delta.sqrMagnitude > 4.41f) continue;
                            if (h < 1.4f) lower = false;
                            if (h > 2.6f) upper = false;
                            if (delta.sqrMagnitude < 2.5f) free = false;
                        }
                        if (lower) kit.Wall(center, outward, bay, free && (((i >> 1) + bay) % 2 == 0), upper);
                    }
                    bay++;
                }
            }
        }
    }
}
