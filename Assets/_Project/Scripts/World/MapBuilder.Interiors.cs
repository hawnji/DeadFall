using System.Collections.Generic;
using Deadfall.Core;
using Deadfall.Rules.World;
using UnityEngine;

namespace Deadfall.World
{
    public sealed partial class MapBuilder
    {
        // Preserve room-specific furniture, sector cues and RNG consumption. The new
        // materials have their own pigment, so don't multiply them by the old dark tint.
        private static void ApplyInterior(string site, PlacedRoom room, ref Theme th)
        {
            bool hospital = site == MercyValeKit.Id;
            bool rail = site == HarrowLineKit.Id;
            th.Cladding = hospital ? Surface.Plaster : rail ? Surface.Brick : Surface.WallPanel;
            th.Deck = hospital ? Surface.Triage : rail ? Surface.Service : Surface.Isolation;
            th.Lane = hospital ? Surface.TriageLane : rail ? Surface.ServiceLane : Surface.IsolationLane;
            th.Roof = hospital ? Surface.Acoustic : rail ? Surface.Soffit : Surface.Coffer;
            th.RoofTint = Color.white;
            th.Wall = Color.Lerp(hospital ? new Color(.84f, .9f, .84f) :
                rail ? new Color(.59f, .32f, .24f) : new Color(.69f, .72f, .68f), th.Wall, .21f);
            th.Panel = hospital ? new Color(.21f, .43f, .42f) :
                rail ? new Color(.29f, .29f, .27f) : new Color(.24f, .31f, .36f);
            th.Band = hospital ? new Color(.21f, .61f, .59f) : new Color(.9f, .63f, .19f);
            if (room.Template.Role == RoomRole.Secret) return;
            Color lamp = hospital ? new Color(.75f, .92f, 1f) :
                rail ? new Color(1f, .62f, .31f) : new Color(.81f, .91f, 1f);
            th.Light = Color.Lerp(th.Light, lamp, th.Tunnel ? .91f : .62f);
        }

        private void LayFloor(Layout layout, PlacedRoom room, Transform trim, Theme th)
        {
            // Trace approaching lanes from real sockets. Stop at a notch, a junction
            // or after one landing in rooms where furniture can occupy the interior.
            var lanes = new Dictionary<Cell, int>();
            for (int i = 0; i < room.Template.Sockets.Count; i++)
            {
                if (room.Template.Sockets[i].Type != SocketTypes.Door ||
                    !layout.IsConnected(room.Index, i, out var connection) || connection.Secret) continue;
                Dir facing = room.SocketFacing(i);
                Cell cell = room.SocketCell(i);
                int axis = facing.Dx() == 0 ? 1 : 2;
                while (room.Contains(cell))
                {
                    lanes.TryGetValue(cell, out int existing);
                    lanes[cell] = existing | axis;
                    if (room.Template.Role != RoomRole.Corridor || lanes[cell] == 3) break;
                    cell = cell.Step(facing.Opposite());
                }
            }

            foreach (Cell c in room.Cells())
            {
                lanes.TryGetValue(c, out int axis);
                var finish = axis == 1 || axis == 2 ? th.Lane : th.Deck;
                Color tint = ((c.X + c.Z) & 1) == 0 ? Color.white : new Color(.966f, .97f, .973f);
                if (!SurfaceArt.Enabled) tint = th.Floor;
                var tile = Box(trim, "Tile", new Vector3((c.X + .5f) * _cs, .01f, (c.Z + .5f) * _cs),
                    new Vector3(_cs - .012f, .02f, _cs - .012f), tint, collider: false, surface: finish);
                if (axis == 2) tile.transform.rotation = Quaternion.Euler(0, 90, 0);
            }
        }

        private Material _diffuser;

        private void LightBanks(Transform trim, Light light, float ceiling, bool hospital)
        {
            // Both panels fit inside the same 4 m cell, even at a concave corner.
            // Leave the middle free for the original swinging lamp.
            var fixture = light.GetComponent<CeilingLights>();
            if (!fixture) fixture = light.gameObject.AddComponent<CeilingLights>();
            if (!_diffuser) _diffuser = RuntimeMaterials.CreateEmissive(Color.white);
            float width = hospital ? .53f : .09f;
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector3 center = light.transform.position;
                center.x += sign * 1.12f;
                center.y = ceiling - .062f;
                Box(trim, "Fixture housing", center, new Vector3(width + .11f, .124f, 1.88f), FrameDark, false);
                var panel = Box(trim.parent, "Light diffuser", center + Vector3.down * .073f,
                    new Vector3(width, .026f, 1.74f), Color.white, false);
                var renderer = panel.GetComponent<Renderer>();
                renderer.sharedMaterial = _diffuser;
                fixture.Bind(renderer);
                if (!hospital) continue;
                for (int i = -3; i <= 3; i++)
                    Box(trim, "Fixture grille", center + new Vector3(0, -.1f, i * .225f),
                        new Vector3(width + .04f, .032f, .023f), FrameDark, false);
            }
        }

        private void LooseTile(Transform trim, PlacedRoom room, float ceiling)
        {
            if (room.Index % 4 != 1) return;
            // Choose a cell without a light. Stay inside its perimeter beams.
            foreach (Cell c in room.Cells())
            {
                var p = new Vector3((c.X + .5f) * _cs, ceiling, (c.Z + .5f) * _cs);
                bool occupied = false;
                foreach (Transform child in trim.parent)
                    if (child.name == "Light" && (child.position - p).sqrMagnitude < 4f) { occupied = true; break; }
                if (occupied) continue;
                p += new Vector3(.5f, -.025f, .5f);
                Box(trim, "Ceiling recess", p, new Vector3(.99f, .046f, .99f), TrimDark, false);
                var flap = Box(trim, "Loose ceiling tile", p + Vector3.down * .19f,
                    new Vector3(.95f, .04f, .95f), new Color(.69f, .73f, .68f), false, Surface.Plaster);
                flap.transform.rotation = Quaternion.Euler(19, 0, 0);
                return;
            }
        }
    }
}
