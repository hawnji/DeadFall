using System.Collections;
using System.Linq;
using Deadfall.Rules.World;
using Deadfall.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace Deadfall.Tests.PlayMode
{
    public class RoomFinishTests
    {
        [TestCase(0, 17)]
        [TestCase(0, 903)]
        [TestCase(1, 17)]
        [TestCase(1, 903)]
        [TestCase(2, 17)]
        [TestCase(2, 903)]
        public void BuildWalkableInteriors(int site, int seed)
        {
            var kit = site == 0 ? CinderRidgeKit.Create() : site == 1 ? MercyValeKit.Create() : HarrowLineKit.Create();
            var graph = site == 0 ? CinderRidgeKit.SurvivalGraph() : site == 1 ? MercyValeKit.SurvivalGraph() : HarrowLineKit.SurvivalGraph();
            var layout = LayoutGenerator.Generate(kit, graph, (ulong)seed);
            Assert.NotNull(layout);
            CollectionAssert.IsEmpty(LayoutValidator.Validate(layout));
            var root = new GameObject("Interior test");
            var nav = new RuntimeNavMesh();
            try
            {
                var builder = new MapBuilder();
                var map = builder.Build(layout, root.transform);
                Physics.SyncTransforms();
                var bounds = map.Bounds;
                bounds.Expand(2);
                Assert.IsTrue(nav.Build(bounds, ~0));
                int passages = 0;
                foreach (var link in layout.Connections)
                {
                    if (link.Secret) continue;
                    var room = layout.Rooms[link.RoomA];
                    var dir = room.SocketFacing(link.SocketA);
                    Vector3 p = builder.EdgeMid(room.SocketCell(link.SocketA), dir);
                    Vector3 off = new Vector3(dir.Dx(), 0, dir.Dz()) * .84f;
                    Assert.IsTrue(NavMesh.SamplePosition(p - off, out var a, .42f, NavMesh.AllAreas), "entry " + p);
                    Assert.IsTrue(NavMesh.SamplePosition(p + off, out var b, .42f, NavMesh.AllAreas), "exit " + p);
                    Assert.IsFalse(NavMesh.Raycast(a.position, b.position, out _, NavMesh.AllAreas), "blocked " + p);
                    passages++;
                }
                builder.BuildDoors(map);
                Assert.AreEqual(layout.Connections.Count(c => c.IsDoor && !c.Secret), map.Doors.Count);
                Assert.AreEqual(layout.Breaches.Count, map.Breaches.Count);
                var all = map.Root.GetComponentsInChildren<Transform>(true);
                var passagesRoot = map.Root.GetComponentInChildren<PassageKit>();
                Assert.NotNull(passagesRoot);
                Assert.IsEmpty(passagesRoot.GetComponentsInChildren<Collider>(true));
                Assert.IsEmpty(passagesRoot.GetComponentsInChildren<NavMeshObstacle>(true));
                int runs = layout.Rooms.Count(r => r.Template.Role == RoomRole.Corridor && (r.Width == 1 || r.Depth2 == 1));
                Assert.AreEqual(runs, all.Count(t => t.name.StartsWith("Overhead services ")));
                var panels = all.Where(t => t.name == "Service station").ToArray();
                Assert.IsNotEmpty(panels);
                Assert.AreEqual(panels.Length, all.Count(t => t.name == "Extraction impeller"));
                foreach (var panel in panels)
                {
                    Assert.NotNull(panel.Find("Extraction impeller"));
                    Assert.AreSame(panels[0].GetComponent<MeshFilter>().sharedMesh, panel.GetComponent<MeshFilter>().sharedMesh);
                    var p = panel.position;
                    var cell = new Cell(Mathf.FloorToInt(p.x / 4), Mathf.FloorToInt(p.z / 4));
                    var facing = (Dir)(Mathf.RoundToInt(panel.eulerAngles.y / 90f) % 4);
                    var room = layout.Rooms[map.RoomAt(p)];
                    Assert.IsFalse(room.Contains(cell.Step(facing)));
                    Assert.IsFalse(layout.Breaches.Any(b => b.Inner.Equals(cell) && b.Facing == facing));
                    for (int s = 0; s < room.Template.Sockets.Count; s++)
                        if (room.SocketCell(s).Equals(cell) && room.SocketFacing(s) == facing)
                            Assert.IsFalse(layout.IsConnected(room.Index, s, out _));
                }
                var frames = all.Where(t => t.name == "Door frame").ToLookup(t => t.position);
                Assert.AreEqual(passages, frames.Count);
                foreach (var link in layout.Connections)
                {
                    var r = layout.Rooms[link.RoomA];
                    var edge = builder.EdgeMid(r.SocketCell(link.SocketA), r.SocketFacing(link.SocketA));
                    var pair = frames[edge].ToArray();
                    if (link.Secret) { Assert.IsEmpty(pair); continue; }
                    Assert.AreEqual(2, pair.Length);
                    Assert.Less(Vector3.Dot(pair[0].forward, pair[1].forward), -.99f);
                    foreach (var frame in pair)
                    {
                        var lamp = FrameColor(frame);
                        Assert.IsTrue(link.IsDoor ? lamp.r > lamp.g : lamp.g > lamp.r);
                    }
                }
                Assert.IsTrue(all.Any(t => t.name == "Corridor support"));
                foreach (var wall in all.Where(t => t.name.StartsWith("Corridor wall")))
                {
                    var p = wall.position;
                    var c = new Cell(Mathf.FloorToInt(p.x / 4), Mathf.FloorToInt(p.z / 4));
                    var room = layout.Rooms[map.RoomAt(p)];
                    Assert.AreEqual(RoomRole.Corridor, room.Template.Role);
                    var dir = (Dir)(Mathf.RoundToInt(Quaternion.LookRotation(wall.right).eulerAngles.y / 90f) % 4);
                    Assert.IsFalse(room.Contains(c.Step(dir)));
                    Assert.IsFalse(layout.Breaches.Any(b => b.Inner.Equals(c) && b.Facing == dir));
                    for (int i = 0; i < room.Template.Sockets.Count; ++i)
                        if (room.SocketCell(i).Equals(c) && room.SocketFacing(i) == dir)
                            Assert.IsFalse(layout.IsConnected(room.Index, i, out _));
                }
                var props = all.Where(t => t.name.StartsWith("Model_prop_")).ToArray();
                Assert.Greater(props.Length, layout.Rooms.Count);
                string deck = new[] { "isolation", "triage", "service" }[site];
                string ceiling = new[] { "coffer", "acoustic", "soffit" }[site];
                string wallFinish = new[] { "wallpanel", "plaster", "brick" }[site];
                var tiles = all.Where(t => t.name == "Tile").ToArray();
                Assert.AreEqual(layout.Rooms.Sum(r => r.Cells().Count()), tiles.Length);
                Assert.IsTrue(tiles.All(t => t.GetComponent<Collider>() == null));
                Assert.IsTrue(all.Where(t => t.name == "Trim").All(t => !t.GetComponent<Collider>()));
                var finishes = all.Where(t => t.name == "Tile" || t.name == "Ceiling" || t.name == "Wall" || t.name == "Trim")
                    .Select(t => t.GetComponent<Renderer>()).Where(r => r != null)
                    .Select(r => r.sharedMaterial.name).Distinct().ToArray();
                foreach (var name in new[] { deck, deck + "_lane", ceiling, wallFinish, "kickplate" })
                {
                    Assert.IsTrue(finishes.Any(m => m.StartsWith("Surface_" + name + "_")), name);
                    Assert.IsNotNull(Resources.Load<Texture2D>("Textures/" + name + "_normal"), name);
                }
                var banks = map.Root.GetComponentsInChildren<CeilingLights>();
                Assert.AreEqual(site == 2 ? 0 : all.Count(t => t.name == "Model_prop_light_fixture"), banks.Length);
                Assert.AreEqual(2 * banks.Length, all.Count(t => t.name == "Light diffuser"));
                if (banks.Length > 0)
                {
                    var bank = banks[0];
                    var bulb = bank.GetComponent<Light>();
                    var panel = bank.transform.parent.Find("Light diffuser").GetComponent<Renderer>();
                    var block = new MaterialPropertyBlock();
                    float Emission()
                    {
                        bank.SendMessage("LateUpdate");
                        panel.GetPropertyBlock(block);
                        return block.GetColor("_EmissionColor").maxColorComponent;
                    }
                    float lit = Emission();
                    Assert.Greater(lit, 0);
                    bulb.enabled = false;
                    Assert.Zero(Emission());
                    bulb.enabled = true;
                    bulb.intensity *= .1f;
                    Assert.AreEqual(lit * .1f, Emission(), .001f);
                    bulb.intensity *= 10;
                    Assert.AreEqual(lit, Emission(), .001f);
                }
                var fingerprint = new Hash128();
                foreach (var t in props)
                {
                    fingerprint.Append(t.name);
                    fingerprint.Append(t.position.ToString("R"));
                    fingerprint.Append(t.rotation.ToString("R"));
                }
                foreach (var item in map.Loot) fingerprint.Append(item.Position.ToString("R"));
                foreach (var sw in map.Switches) fingerprint.Append(sw.transform.position.ToString("R"));
                Debug.Log($"InteriorCheck {site}/{seed} rooms={layout.Rooms.Count} passages={passages} props={props.Length} layout={layout.Hash()} placements={fingerprint}");
            }
            finally
            {
                nav.Clear();
                Object.DestroyImmediate(root);
            }
        }

        private static Color FrameColor(Transform frame)
        {
            var renderer = frame.GetComponent<Renderer>();
            var block = new MaterialPropertyBlock();
            for (int slot = 0; slot < renderer.sharedMaterials.Length; slot++)
            {
                renderer.GetPropertyBlock(block, slot);
                if (!block.isEmpty) return block.GetColor("_EmissionColor");
            }
            Assert.Fail("No status lamp on frame at " + frame.position);
            return default;
        }

        [UnityTest]
        public IEnumerator BothFramesTrackSlabAndReset() => CheckPowerAndDoor(0, 360);

        [UnityTest]
        public IEnumerator MercyFanAndGate() => CheckPowerAndDoor(1, 540);

        [UnityTest]
        public IEnumerator HarrowFanAndGate() => CheckPowerAndDoor(2, 180);

        private IEnumerator CheckPowerAndDoor(int site, int degreesPerSecond)
        {
            var kit = site == 0 ? CinderRidgeKit.Create() : site == 1 ? MercyValeKit.Create() : HarrowLineKit.Create();
            var graph = site == 0 ? CinderRidgeKit.SurvivalGraph() : site == 1 ? MercyValeKit.SurvivalGraph() : HarrowLineKit.SurvivalGraph();
            var layout = LayoutGenerator.Generate(kit, graph, 17);
            bool blackout = MapPropMotion.Blackout;
            var root = new GameObject("Frame timing");
            var builder = new MapBuilder();
            var map = builder.Build(layout, root.transform);
            int rate = Time.captureFramerate;
            try
            {
                builder.BuildDoors(map);
                Time.captureFramerate = 20;
                MapPropMotion.Blackout = false;
                yield return null;
                var fan = map.Root.GetComponentsInChildren<Transform>().First(t => t.name == "Extraction impeller");
                float before = fan.localEulerAngles.z;
                var door = map.Doors[0];
                var slab = door.transform.Find("Slab");
                var frames = map.Root.GetComponentsInChildren<Transform>()
                    .Where(t => t.name == "Door frame").ToLookup(t => t.position);
                var pair = frames[door.transform.position].ToArray();
                Assert.AreEqual(2, pair.Length);
                var closed = FrameColor(pair[0]);
                Assert.Greater(closed.r, closed.g);
                door.Open();
                yield return null;
                Assert.Greater(slab.localPosition.y, 1.5f);
                Assert.AreEqual(degreesPerSecond / 20f, Mathf.DeltaAngle(before, fan.localEulerAngles.z), .05f);
                MapPropMotion.Blackout = true;
                door.CloseImmediate();
                Assert.AreEqual(1.5f, slab.localPosition.y, .001f);
                Assert.IsTrue(pair.All(t => FrameColor(t) == closed));
                door.Open();
                int ticks = 0;
                while (slab.gameObject.activeSelf && ticks < 32)
                {
                    foreach (var frame in pair)
                    {
                        Color color = FrameColor(frame);
                        Assert.Greater(color.g, closed.g);
                        Assert.Greater(color.r, color.g);
                    }
                    yield return null;
                    ticks++;
                }
                Assert.IsFalse(slab.gameObject.activeSelf);
                var stopped = fan.localRotation;
                yield return null;
                Assert.AreEqual(stopped, fan.localRotation);
                MapPropMotion.Blackout = false;
                yield return null;
                Assert.Greater(Quaternion.Angle(stopped, fan.localRotation), .1f);
                Assert.AreEqual(1.4f, ticks / 20f, .06f);
                Assert.IsTrue(pair.All(t => FrameColor(t).g > FrameColor(t).r));
                Assert.IsTrue(frames[map.Doors[1].transform.position].All(t => FrameColor(t) == closed));
                door.CloseImmediate();
                Assert.IsTrue(slab.gameObject.activeSelf);
                Assert.IsTrue(pair.All(t => FrameColor(t) == closed));
            }
            finally
            {
                Time.captureFramerate = rate;
                MapPropMotion.Blackout = blackout;
                Object.DestroyImmediate(root);
            }
        }
    }
}
