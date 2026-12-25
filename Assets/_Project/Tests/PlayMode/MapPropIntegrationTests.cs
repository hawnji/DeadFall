using System.Collections;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using Deadfall.Combat;
using Deadfall.Rules.Combat;
using Deadfall.Core;
using Deadfall.Game;
using Deadfall.World;
using Deadfall.Rules.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace Deadfall.Tests.PlayMode
{
    public class MapPropIntegrationTests
    {
        private sealed class Operator : ICombatTarget
        {
            public Transform TargetTransform { get; set; }
            public bool IsTargetable => true;
            public IDamageable Damageable { get; set; }
        }
        private Operator _player;
        private Transform _root;
        private float _scale;
        private System.Func<bool> _power;
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [SetUp]
        public void Setup()
        {
            _scale = Time.timeScale;
            _power = MapSession.GridHasPower;
            _root = PlayModeTestUtil.Track(new GameObject("Prop tests")).transform;
        }

        [TearDown]
        public void Cleanup()
        {
            Time.timeScale = _scale;
            if (_player != null) CombatTargets.Unregister(_player);
            _player = null;
            PlayModeTestUtil.Cleanup();
            MapSession.GridHasPower = _power;
            BlackoutLighting.SetDark(false);
        }

        private static Transform Part(Component root, string name) =>
            root.GetComponentsInChildren<Transform>(true).Single(t => t.name == name);

        private static Color Emission(Component root, string code)
        {
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                int slot = System.Array.FindIndex(renderer.sharedMaterials, m => m && m.name == "Model G_" + code);
                if (slot < 0) continue;
                var block = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(block, slot);
                return block.GetColor("_EmissionColor");
            }
            Assert.Fail("Missing lamp " + code);
            return default;
        }

        [Test]
        public void TwentyModelsLoadWithMaterialsAndMovingParts()
        {
            const string props = "door relay switch column partition crate barrel shelf table extinguisher planter " +
                                 "fusebox wall_vent light_fixture locker lab_bench tank server_rack desk generator";
            foreach (string prop in props.Split(' '))
            {
                string id = "prop_" + prop;
                var model = ModelLibrary.Spawn(id, _root);
                Assert.IsNotNull(model, id);
                var meshes = model.GetComponentsInChildren<MeshRenderer>(true);
                Assert.IsTrue(meshes.Any(m => m.enabled), id);
                var materials = meshes.SelectMany(m => m.sharedMaterials).ToArray();
                Assert.IsTrue(materials.All(m => m && m.shader), id);
                if (prop == "tank") Assert.GreaterOrEqual(materials.Count(m => m.renderQueue >= 3000), 2);
                if (prop == "door" || prop == "relay" || prop == "switch") continue;
                MapPropMotion.Attach(model, id);
            }
            Assert.AreEqual(9, _root.GetComponentsInChildren<MapPropMotion>().Length);
            foreach (string name in new[] {"Gas", "Specimen Pivot", "Dial0", "Dial1", "Turret Pivot", "Pendant Pivot"})
                Assert.IsNotNull(Part(_root, name));
        }

        [UnityTest]
        public IEnumerator PlayerRestartsTrippedGeneratorInRange()
        {
            var session = _root.gameObject.AddComponent<MapSession>();
            var map = new BuiltMap { Layout = new Layout(), Root = _root };
            map.Layout.Rooms.Add(new PlacedRoom { Template = new RoomTemplate { Role = RoomRole.Room } });
            map.RoomBounds.Add(new Bounds(new Vector3(2, 0, 2), new Vector3(4, 3, 4)));
            typeof(MapSession).GetProperty("Map").SetValue(session, map);
            var grid = _root.gameObject.AddComponent<PowerGrid>();
            yield return null;
            Assert.AreEqual(1, grid.GeneratorCount);
            var generator = grid.Generators[0];
            Assert.AreEqual(1, grid.TripAll());
            var player = PlayModeTestUtil.Track(new GameObject("Operator"));
            player.AddComponent<PlayerIdentity>();
            _player = new Operator { TargetTransform = player.transform, Damageable = player.AddComponent<TestTarget>() };
            CombatTargets.Register(_player);
            player.transform.position = generator.transform.position;
            Time.timeScale = 2;
            generator.Interact(player);
            Assert.IsTrue(generator.Restarting);
            yield return new WaitForSeconds(1);
            Assert.IsTrue(MapPropMotion.Blackout);
            float progress = generator.Progress01;
            Assert.That(progress, Is.InRange(.2f, .45f));
            var dial = Part(generator, "Dial0");
            Assert.AreEqual(-95 + 154 * progress, Mathf.DeltaAngle(0, dial.localEulerAngles.z), 3);
            player.transform.position += Vector3.right * 30;
            yield return new WaitForSeconds(.6f);
            Assert.LessOrEqual(generator.Progress01, progress + .01f);
            Assert.Zero(Emission(generator, "9BE672").g);
            player.transform.position = generator.transform.position;
            yield return new WaitForSeconds(4.3f);
            Assert.IsTrue(generator.Online);
            Assert.IsFalse(MapPropMotion.Blackout);
            Assert.Greater(Emission(generator, "9BE672").g, 1);
        }

        [UnityTest]
        public IEnumerator FanGaugesAndLampsFollowPower()
        {
            var grid = GridGenerator.Create(0, Vector3.zero, 90, _root);
            var rotor = Part(grid, "Rotor");
            var gauge = Part(grid, "Dial0");
            var bulb = _root.gameObject.AddComponent<Light>();
            var lamp = ModelLibrary.Spawn("prop_light_fixture", _root);
            MapPropMotion.Attach(lamp, "prop_light_fixture", bulb);
            grid.SetState(false, false, 0);
            var stopped = rotor.localRotation;
            var empty = gauge.localRotation;
            Assert.IsTrue(grid.CanInteract(null));
            Assert.Greater(Emission(grid, "FF2912").r, 1);
            yield return new WaitForSeconds(.15f);
            Assert.Less(Quaternion.Angle(stopped, rotor.localRotation), .01f);
            Assert.Greater(Emission(lamp.transform, "FFB953").r, 1);
            bulb.enabled = false;
            grid.SetState(false, true, .5f);
            Assert.IsFalse(grid.CanInteract(null));
            Assert.Greater(Quaternion.Angle(empty, gauge.localRotation), 60);
            Assert.Greater(Emission(grid, "FFA31A").r, 1);
            Assert.Zero(Emission(grid, "FF2912").r);
            yield return new WaitForSeconds(.12f);
            Assert.Zero(Emission(lamp.transform, "FFB953").r);
            Assert.Greater(Quaternion.Angle(stopped, rotor.localRotation), 5);
            grid.SetState(true, false, 1);
            Assert.Greater(Emission(grid, "9BE672").g, 1);
            Assert.Zero(Emission(grid, "FFA31A").r);
            Assert.Greater(Quaternion.Angle(empty, gauge.localRotation), 145);
        }

        [UnityTest]
        public IEnumerator SwitchAndRelayFollowSessionTimingAndReset()
        {
            var session = _root.gameObject.AddComponent<MapSession>();
            var map = new BuiltMap { Layout = new Layout(), Root = _root };
            typeof(MapSession).GetProperty("Map").SetValue(session, map);
            typeof(MapSession).GetField("_doorOpen", Private).SetValue(session, new bool[2]);
            var body = RuntimeMaterials.CreateLit(Color.gray);
            for (int i = 0; i < 2; i++)
            {
                var kind = i == 0 ? DoorLock.Switch : DoorLock.Power;
                map.Layout.Connections.Add(new Connection { Lock = kind });
                var door = SectorDoor.Create(Vector3.right * i * 8, i == 0, 2.7f, 3, 0, body, _root);
                door.ConnectionIndex = i;
                door.Lock = kind;
                map.Doors.Add(door);
                map.Switches.Add(DoorSwitch.Create(i, kind, door.transform.position + Vector3.forward * 3, i * 90, body, _root));
            }
            var security = map.Switches[0];
            var relay = map.Switches[1];
            var handle = Part(security, "Handle Pivot");
            var first = Part(relay, "Breaker0 Pivot");
            var last = Part(relay, "Breaker2 Pivot");
            var slab = Part(map.Doors[0], "Slab");
            MapSession.GridHasPower = () => false;
            relay.Interact(null);
            Assert.IsFalse(relay.Used);
            Assert.IsFalse(map.Doors[1].IsOpen);
            MapSession.GridHasPower = () => true;
            Time.timeScale = 2;
            security.Interact(null);
            relay.Interact(null);
            Assert.IsTrue(map.Doors[0].IsOpen);
            Assert.IsFalse(relay.CanInteract(null));
            Assert.Greater(Emission(relay, "F08914").r, 1);
            yield return new WaitForSeconds(.55f);
            Assert.AreEqual(44, handle.localEulerAngles.x, .1f);
            Assert.Greater(slab.localPosition.y, 1.5f);
            Assert.IsTrue(slab.gameObject.activeSelf);
            yield return new WaitForSeconds(1.5f);
            Assert.IsFalse(slab.gameObject.activeSelf);
            Assert.AreEqual(38, first.localEulerAngles.x, .1f);
            Assert.AreEqual(322, last.localEulerAngles.x, .1f);
            Assert.IsFalse(map.Doors[1].IsOpen);
            yield return new WaitForSeconds(4.2f);
            Assert.IsTrue(map.Doors[1].IsOpen);
            Assert.AreEqual(38, last.localEulerAngles.x, .1f);
            Assert.Greater(Emission(relay, "F08914").g, 1);
            yield return new WaitForSeconds(1.6f);
            Assert.IsFalse(Part(map.Doors[1], "Slab").gameObject.activeSelf);
            typeof(MapSession).GetMethod("ResetDoorsAndBreaches", Private).Invoke(session, null);
            Assert.AreEqual(316, handle.localEulerAngles.x, .1f);
            Assert.AreEqual(322, first.localEulerAngles.x, .1f);
            foreach (var door in map.Doors)
            {
                Assert.IsTrue(door.GetComponent<NavMeshObstacle>().enabled);
                Assert.IsTrue(Part(door, "Slab").gameObject.activeSelf);
                Assert.IsFalse(door.IsOpen);
            }

            // Apply client snapshots for a relay in progress, a reset, and a late join.
            var switches = (List<int>)typeof(MapSession).GetField("_pendingSwitches", Private).GetValue(session);
            var doors = (List<int>)typeof(MapSession).GetField("_pendingDoors", Private).GetValue(session);
            void ApplySnapshot()
            {
                typeof(MapSession).GetField("_hasPendingDoors", Private).SetValue(session, true);
                typeof(MapSession).GetMethod("ApplyPendingState", Private).Invoke(session, null);
            }
            switches.Add(1);
            ApplySnapshot();
            yield return new WaitForSeconds(1.4f);
            ApplySnapshot();
            Assert.AreEqual(38, first.localEulerAngles.x, .1f);
            Assert.AreEqual(322, last.localEulerAngles.x, .1f);
            switches.Clear();
            ApplySnapshot();
            Assert.IsFalse(relay.Used);
            Assert.AreEqual(322, first.localEulerAngles.x, .1f);
            doors.Add(1);
            ApplySnapshot();
            Assert.IsTrue(map.Doors[1].IsOpen);
            Assert.AreEqual(38, last.localEulerAngles.x, .1f);
            Assert.Greater(Emission(relay, "F08914").g, 1);
        }
    }
}
