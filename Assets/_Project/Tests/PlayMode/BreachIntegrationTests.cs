using System.Collections;
using System.Linq;
using System.Reflection;
using Deadfall.Combat;
using Deadfall.Enemies;
using Deadfall.Game;
using Deadfall.Net;
using Unity.Collections;
using Unity.Netcode;
using Deadfall.Rules.Combat;
using Deadfall.Rules.World;
using Deadfall.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace Deadfall.Tests.PlayMode
{
    public class BreachIntegrationTests
    {
        private sealed class Target : ICombatTarget
        {
            public Transform TargetTransform { get; set; }
            public bool IsTargetable => true;
            public IDamageable Damageable { get; set; }
        }
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private Target _target;
        private int _rate;

        [SetUp]
        public void Setup()
        {
            _rate = Time.captureFramerate;
            Time.captureFramerate = 20;
        }

        [TearDown]
        public void Cleanup()
        {
            Time.captureFramerate = _rate;
            if (_target != null) CombatTargets.Unregister(_target);
            PlayModeTestUtil.Cleanup();
        }

        [UnityTest] public IEnumerator CinderRidge() => Exercise(0);
        [UnityTest] public IEnumerator HarrowLine() => Exercise(1);
        [UnityTest] public IEnumerator MercyVale() => Exercise(2);

        private static Transform Lid(CrawlVent vent) => vent.Grate.Find("Drain rim/Crawl grille");

        [UnityTest]
        public IEnumerator ClientReceivesLiveChangesAndSilentSnapshots()
        {
            var session = PlayModeTestUtil.Track(new GameObject("Mirror session")).AddComponent<MapSession>();
            var map = session.Build(17);
            var b = map.Breaches[0];
            var panel = map.SecretPanels[0];
            var network = SessionService.Instance;
            var role = typeof(SessionService).GetProperty("Role");
            var previous = network.Role;

            void Deliver(string handler, System.Action<FastBufferWriter> write)
            {
                using var writer = new FastBufferWriter(32, Allocator.Temp);
                write(writer);
                using var reader = new FastBufferReader(writer, Allocator.Temp);
                typeof(MapSession).GetMethod(handler, Private).Invoke(session, new object[] { 0UL, reader });
            }
            void Boards(byte count, bool live) => Deliver("OnBreachMessage", w =>
            {
                w.WriteValueSafe(session.Seed);
                w.WriteValueSafe((ushort)1);
                w.WriteValueSafe((ushort)0);
                w.WriteValueSafe(count);
                w.WriteValueSafe(live);
            });
            try
            {
                role.SetValue(network, SessionRole.Client);
                Boards(3, false);
                Assert.IsFalse(b.UnderAttack);
                Assert.IsFalse(b.transform.Find("Timber 3").gameObject.activeSelf);
                Boards(2, true);
                Assert.IsTrue(b.UnderAttack);
                var board = b.transform.Find("Timber 2");
                yield return new WaitForSeconds(.18f);
                Assert.Greater(board.Find("Split 2 1").localPosition.x, .67f);
                yield return new WaitForSeconds(.7f);
                Assert.IsFalse(board.gameObject.activeSelf);
                Boards(3, true);
                Assert.Less(board.localPosition.z, -1);
                yield return new WaitForSeconds(.6f);
                Assert.AreEqual(-.597f, board.localPosition.z, .002f);

                var handle = map.Root.GetComponentsInChildren<Transform>().Where(t => t.name == "Grille handle")
                    .OrderBy(t => Vector3.Distance(t.position, panel.transform.position)).First();
                var rest = handle.localPosition;
                Deliver("OnDentMessage", w => { w.WriteValueSafe(session.Seed); w.WriteValueSafe(panel.ConnectionIndex); });
                Assert.AreNotEqual(rest, handle.localPosition);
                Deliver("OnSecretMessage", w => w.WriteValueSafe((ushort)panel.ConnectionIndex));
                Assert.IsTrue(panel.IsBroken);
                Assert.IsTrue(handle.gameObject.activeInHierarchy);
                Deliver("OnVentMessage", w => { w.WriteValueSafe(session.Seed); w.WriteValueSafe(0); w.WriteValueSafe(0f); });
                yield return new WaitForSeconds(.2f);
                Assert.Greater(Lid(map.CrawlVents[0]).localEulerAngles.x, 68);
                Boards(5, false);
                Assert.Zero(Lid(map.CrawlVents[0]).localEulerAngles.x);
                Assert.AreEqual(5, b.Boards);
                Assert.IsFalse(b.UnderAttack);
                yield return new WaitForSeconds(.8f);
                Assert.IsFalse(handle.gameObject.activeSelf);
            }
            finally { role.SetValue(network, previous); }
        }

        private IEnumerator Exercise(int site)
        {
            var session = PlayModeTestUtil.Track(new GameObject("Breach session")).AddComponent<MapSession>();
            var map = session.Build(EnvironmentCatalog.Encode(17, site));
            Assert.IsNotEmpty(map.Breaches);
            Assert.IsNotEmpty(map.SecretPanels);
            Assert.AreEqual(map.Breaches.Count, map.EnemySpawns.Count);
            foreach (var point in map.EnemySpawns)
            {
                var gate = map.Breaches[point.Breach];
                Assert.AreEqual(point.Room, gate.Room);
                Assert.IsTrue(gate.BreakableFrom(point.Position));
                Assert.NotNull(gate.transform.Find("Breach surround"));
                Assert.IsTrue(NavMesh.SamplePosition(point.Position, out _, 1, NavMesh.AllAreas));
            }
            foreach (var v in map.CrawlVents)
            {
                Assert.NotNull(Lid(v));
                Assert.IsEmpty(v.Grate.GetComponentsInChildren<Collider>());
            }
            yield return null;
            yield return null;

            // The visible panel lives beyond the disabled damage target.
            var panel = map.SecretPanels.First();
            var hatch = map.Root.GetComponentsInChildren<Transform>().Where(t => t.name == "Secret hatch")
                .OrderBy(t => Vector3.Distance(t.position, panel.transform.position)).First();
            var handle = hatch.Find("Grille handle");
            var rest = handle.localPosition;
            panel.ApplyDamage(new DamageInfo { Amount = 20 });
            Assert.IsFalse(panel.IsBroken);
            Assert.AreNotEqual(rest, handle.localPosition);
            panel.ApplyDamage(new DamageInfo { Amount = 20 });
            Assert.IsTrue(panel.IsBroken);
            Assert.IsFalse(panel.gameObject.activeSelf);
            yield return new WaitForSeconds(.2f);
            Assert.IsTrue(handle.gameObject.activeInHierarchy);
            Assert.Greater(Vector3.Distance(rest, handle.localPosition), .1f);
            yield return new WaitForSeconds(.8f);
            Assert.IsFalse(handle.gameObject.activeSelf);
            Assert.IsTrue(hatch.Find("Access lining").gameObject.activeInHierarchy);

            var manager = PlayModeTestUtil.Track(new GameObject("Breach enemies")).AddComponent<EnemyManager>();
            var spawn = map.EnemySpawns[0];
            var b = map.Breaches[spawn.Breach];
            var obstacle = b.GetComponent<NavMeshObstacle>();
            var split = b.transform.Find("Timber 4/Split 4 1");
            b.ApplyDamage(new DamageInfo { Amount = 59 });
            Assert.AreEqual(5, b.Boards);
            var husk = manager.Spawn(PrototypeEnemies.Husk, spawn.Position, 0);
            Assert.NotNull(husk);
            husk.HomeBlocker = b;
            for (int i = 0; i < 150 && b.Boards == 5; i++) yield return null;
            Assert.AreEqual(4, b.Boards, "Husk must reach and attack its own barricade");
            Assert.IsTrue(obstacle.enabled);
            yield return new WaitForSeconds(.15f);
            Assert.Greater(split.localPosition.x, .67f);
            Assert.IsFalse(b.RepairOne());
            yield return new WaitForSeconds(.65f);
            Assert.IsFalse(split.parent.gameObject.activeSelf);
            b.ApplyDamage(new DamageInfo { Amount = 300 });
            Assert.Zero(b.Boards);
            Assert.IsFalse(obstacle.enabled);
            Assert.IsFalse(b.RepairOne());
            var dummy = PlayModeTestUtil.Target(b.transform.TransformPoint(Vector3.back * 2.5f));
            _target = new Target { TargetTransform = dummy.transform, Damageable = dummy };
            CombatTargets.Register(_target);
            for (int i = 0; i < 160 && b.transform.InverseTransformPoint(husk.transform.position).z >= -.3f; i++) yield return null;
            Assert.Less(b.transform.InverseTransformPoint(husk.transform.position).z, -.3f, "Husk must exit the closet");
            manager.DespawnAll();
            yield return new WaitForSeconds(1.7f);
            for (int i = 0; i < 5; i++)
            {
                Assert.IsTrue(b.RepairOne());
                Assert.IsTrue(obstacle.enabled);
                var board = b.transform.Find("Timber " + i);
                Assert.IsTrue(board.gameObject.activeSelf);
                Assert.Less(board.localPosition.z, -1);
                yield return new WaitForSeconds(.65f);
                Assert.AreEqual(-.597f, board.localPosition.z, .003f);
                Assert.AreEqual(i + 1, b.Boards);
            }
            Assert.IsFalse(b.RepairOne());
            b.ApplyDamage(new DamageInfo { Amount = 60 });
            typeof(MapSession).GetMethod("ResetDoorsAndBreaches", Private).Invoke(session, null);
            Assert.IsFalse(b.UnderAttack);
            Assert.AreEqual(5, b.Boards);
            Assert.IsTrue(split.parent.gameObject.activeSelf);

            var near = map.CrawlVents.First(v => session.IsRoomOpen(v.Room));
            dummy.transform.position = near.Position - near.Grate.forward * 4.5f;
            var far = map.CrawlVents.Where(v => session.IsRoomOpen(v.Room))
                .OrderByDescending(v => Vector3.Distance(v.Position, dummy.transform.position)).First();
            var exit = map.CrawlVents.Where(v => session.IsRoomOpen(v.Room) &&
                Vector3.Distance(v.Position, dummy.transform.position) >= VentRules.MinExitDistance)
                .OrderBy(v => Vector3.Distance(v.Position, dummy.transform.position)).First();
            var creeper = manager.Spawn(PrototypeEnemies.Creeper, far.Position, 0);
            Assert.NotNull(creeper);
            var crawler = PlayModeTestUtil.Track(new GameObject("Vent travel")).AddComponent<VentCrawlers>();
            crawler.enabled = false;
            typeof(VentCrawlers).GetMethod("TryDive", Private).Invoke(crawler, new object[] { session, creeper, Time.timeAsDouble });
            Assert.IsTrue(creeper.InVent);
            var entryLid = Lid(far);
            var exitLid = Lid(exit);
            bool warned = false, surfaced = false;
            for (int frame = 0; creeper.InVent && frame < 145; frame++)
            {
                yield return null;
                if (frame == 4) Assert.Greater(entryLid.localEulerAngles.x, 65);
                if (creeper.transform.position.y < -2 && exitLid.localEulerAngles.x > .2f) warned = true;
                if (Vector3.Distance(creeper.transform.position, exit.Position) < 1.7f)
                {
                    Assert.Greater(exitLid.localEulerAngles.x, 68, "Lid must clear rising Creeper");
                    surfaced = true;
                }
            }
            Assert.IsTrue(warned);
            Assert.IsTrue(surfaced);
            Assert.IsFalse(creeper.InVent);
            yield return new WaitForSeconds(.95f);
            Assert.AreEqual(0, entryLid.localEulerAngles.x, .01f);
            Assert.AreEqual(0, exitLid.localEulerAngles.x, .01f);
        }
    }
}
