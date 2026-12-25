using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Deadfall.Classes;
using Deadfall.Game;
using Deadfall.Rules.Engineering;
using Deadfall.Enemies;
using Deadfall.Rules.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;

namespace Deadfall.Tests.PlayMode
{
    public class EngineeringIntegrationTests
    {
        private NavMeshData _floor;
        private NavMeshDataInstance _instance;

        [SetUp]
        public void SetUp()
        {
            var ground = new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Box,
                size = new Vector3(12f, 1f, 12f),
                transform = Matrix4x4.Translate(Vector3.down * .5f)
            };
            _floor = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByIndex(0),
                new List<NavMeshBuildSource> { ground }, new Bounds(Vector3.zero, Vector3.one * 16f),
                Vector3.zero, Quaternion.identity);
            _instance = NavMesh.AddNavMeshData(_floor);
        }

        [TearDown]
        public void TearDown()
        {
            PlayModeTestUtil.Cleanup();
            if (_instance.valid) _instance.Remove();
            if (_floor != null) Object.DestroyImmediate(_floor);
        }

        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private ushort _id;

        private Structure Spawn(StructureKind kind, Vector3 position = default, bool mirror = false)
        {
            var director = EngineeringDirector.Current ??
                PlayModeTestUtil.Track(new GameObject("Engineering")).AddComponent<EngineeringDirector>();
            return (Structure)typeof(EngineeringDirector).GetMethod("Spawn", Private).Invoke(director,
                new object[] { ++_id, kind, 999ul, true, position, 0f, mirror });
        }

        private static Enemy Husk(Vector3 position)
        {
            var manager = PlayModeTestUtil.Track(new GameObject("Enemies")).AddComponent<EnemyManager>();
            var enemy = manager.Spawn(PrototypeEnemies.Husk, position, 0f);
            Physics.SyncTransforms();
            return enemy;
        }

        private static void Tick(Structure s, float dt, string method = "TickVisual") =>
            s.GetType().GetMethod(method, Private).Invoke(s, new object[] { dt });

        private static Transform Part(Component root, string name)
        {
            var part = root.GetComponentsInChildren<Transform>().Single(t => t.name == name);
            Assert.IsTrue(part.GetComponent<MeshRenderer>().enabled);
            return part;
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SentryDeploysTracksAndRecoilsOnlyUnderPower(bool mirror)
        {
            var s = Spawn(StructureKind.Sentry, mirror: mirror);
            var leg = Part(s, "Outrigger0");
            Assert.Greater(Quaternion.Angle(leg.localRotation, Quaternion.identity), 15f);
            Assert.Less(Part(s, "Ratchet").localScale.x, 1f);
            var slide = Part(s, "Slide0");
            Assert.AreEqual(.32f, slide.localPosition.z, .002f);
            var enemy = Husk(new Vector3(2, 0, 4));
            s.Powered = false;
            Tick(s, 1.3f);
            for (int i = 0; i < 3; i++)
                Assert.Less(Quaternion.Angle(Part(s, "Outrigger" + i).localRotation, Quaternion.identity), .1f);
            Assert.AreEqual(s.SupplyMax, s.Supply);
            Assert.AreEqual(enemy.MaxHealth, enemy.Health);
            s.Powered = true;
            Tick(s, .2f);
            Assert.Greater(s.transform.Find("Head").forward.x, .2f);
            Assert.AreEqual(.262f, slide.localPosition.z, .002f);
            Assert.AreEqual(.32f, Part(s, "Slide1").localPosition.z, .002f);
            Assert.AreEqual(s.SupplyMax - (mirror ? 0 : 1), s.Supply);
            Assert.AreEqual(!mirror, enemy.Health < enemy.MaxHealth);
            s.Powered = false;
            Tick(s, .2f);
            Assert.AreEqual(.32f, slide.localPosition.z, .002f);
        }

        [Test]
        public void SentryReleasesDestroyedTargetBeforeNextShot()
        {
            var sentry = Spawn(StructureKind.Sentry);
            var enemy = Husk(Vector3.forward * 4);
            Tick(sentry, .2f);
            Assert.Less(sentry.Supply, sentry.SupplyMax);
            Object.DestroyImmediate(enemy.transform.GetComponentInParent<EnemyManager>().gameObject);
            Assert.IsFalse(Deadfall.Combat.Hostiles.All.Contains(enemy));
            Tick(sentry, .1f);
        }

        [Test]
        public void ClassTurretUsesScaledRig()
        {
            var turret = SentryTurret.Create(Vector3.zero, Quaternion.identity, 30, 20, 15, 5, 300, null, 999, true);
            PlayModeTestUtil.Track(turret.gameObject);
            var slide = Part(turret, "Slide0");
            Assert.AreEqual(.72f, slide.lossyScale.x, .001f);
            Assert.Less(Part(turret, "Ratchet").localScale.x, 1f);
            var motion = (Deadfall.Core.SentryMotion)typeof(SentryTurret).GetField("_motion", Private).GetValue(turret);
            motion.Tick(2f);
            var first = motion.Fire();
            var second = motion.Fire();
            Assert.AreEqual(.8f * .72f, first.z, .002f);
            Assert.AreEqual(.218f * .72f, Mathf.Abs(first.x - second.x), .002f);
        }

        [Test]
        public void BarricadeBracesDeployWithoutChangingBlocker()
        {
            var s = Spawn(StructureKind.Barricade);
            var a = Part(s, "Brace0");
            var b = Part(s, "Brace1");
            Tick(s, .45f);
            Assert.Greater(a.localScale.y, b.localScale.y);
            Tick(s, .6f);
            Assert.AreEqual(1f, b.localScale.y, .001f);
            Assert.Less(Quaternion.Angle(a.localRotation, Quaternion.identity), .1f);
            Assert.IsTrue(s.GetComponent<NavMeshObstacle>().carving);
            Assert.AreEqual(3f, s.GetComponentInChildren<BoxCollider>().transform.lossyScale.x);
        }

        [Test]
        public void ArcShockConsumesChargeAndPowerControlsBothPosts()
        {
            var s = Spawn(StructureKind.ArcFence);
            var posts = s.GetComponentsInChildren<Transform>().Where(t => t.name == "Model_eng_arc_post").ToArray();
            Assert.AreEqual(2, posts.Length);
            var lines = s.GetComponentsInChildren<LineRenderer>();
            Assert.AreEqual(3, lines.Length);
            var enemy = Husk(Vector3.zero);
            s.Powered = false;
            Tick(s, .1f, "TickHost");
            Tick(s, .1f);
            Assert.IsTrue(lines.All(l => !l.enabled));
            Assert.AreEqual(enemy.MaxHealth, enemy.Health);
            Assert.IsTrue(posts.All(p => p.GetComponentInChildren<MeshRenderer>().HasPropertyBlock()));
            s.Powered = true;
            Tick(s, .1f, "TickHost");
            Tick(s, .01f);
            Assert.Less(enemy.Health, enemy.MaxHealth);
            Assert.Less(s.Health01, 1f);
            Assert.Less(s.Supply01, 1f);
            Assert.IsTrue(lines.All(l => l.enabled && l.positionCount == 27));
            Assert.Greater(lines[0].widthMultiplier, .028f);
            s.ApplySynced(1, 1, 0, DroneMode.Attack);
            Tick(s, .2f);
            Assert.IsTrue(lines.All(l => !l.enabled));
            s.Refill();
            Tick(s, .1f);
            Assert.IsTrue(lines.All(l => l.enabled));
        }

        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator DeploymentAndPowerFollowUnityFrames()
        {
            var owner = PlayModeTestUtil.Track(new GameObject("Drone owner"));
            owner.AddComponent<Deadfall.Combat.PlayerIdentity>().SetRemote(999);
            var drone = Spawn(StructureKind.Drone, Vector3.up * 2f);
            var sentry = Spawn(StructureKind.Sentry, Vector3.left * 3f);
            var wall = Spawn(StructureKind.Barricade, Vector3.back * 3f);
            var fence = Spawn(StructureKind.ArcFence, Vector3.forward * 3f);
            var body = drone.transform.Find("Body");
            var line = fence.GetComponentInChildren<LineRenderer>();
            fence.Powered = false;
            yield return null;
            yield return null;
            Assert.IsFalse(line.enabled);
            Assert.Less(body.position.y, 2f);
            owner.transform.position = Vector3.right * 2f;
            fence.Powered = true;
            yield return new WaitForSeconds(1.3f);
            Assert.Greater(body.position.y, 1.9f);
            Assert.AreEqual(2.9f, body.position.x, .06f);
            Assert.AreEqual(1f, Part(sentry, "Ratchet").localScale.x, .001f);
            Assert.AreEqual(1f, Part(wall, "Brace1").localScale.y, .001f);
            Assert.IsTrue(line.enabled);
            var middle = line.GetPosition(13);
            yield return new WaitForSeconds(.05f);
            Assert.AreNotEqual(middle, line.GetPosition(13));
        }

        [Test]
        public void DroneSpinsAndSwitchesBetweenCombatAndRepair()
        {
            var drone = Spawn(StructureKind.Drone, Vector3.up * 2);
            var wall = Spawn(StructureKind.Barricade, Vector3.back * 2);
            wall.ApplySynced(1, .5f, 1, DroneMode.Attack);
            var enemy = Husk(Vector3.forward * 4);
            drone.Mode = DroneMode.Attack;
            Tick(drone, .1f);
            Assert.Less(enemy.Health, enemy.MaxHealth);
            for (int i = 0; i < 4; i++)
                Assert.AreEqual(i % 2 == 0 ? 28.8f : -28.8f,
                    Mathf.DeltaAngle(0, Part(drone, "Rotor" + i).localEulerAngles.y), .1f);
            drone.Mode = DroneMode.Repair;
            Tick(drone, .1f);
            var beam = drone.GetComponentInChildren<LineRenderer>();
            Assert.IsTrue(beam.enabled);
            Assert.Greater(wall.Health01, .5f);
            Assert.AreEqual(wall.transform.position + Vector3.up * .8f, beam.GetPosition(1));
            drone.Mode = DroneMode.Attack;
            Tick(drone, .1f);
            Assert.IsFalse(beam.enabled);
        }
    }
}
