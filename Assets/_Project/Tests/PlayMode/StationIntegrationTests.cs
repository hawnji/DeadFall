using System.Linq;
using System.Reflection;
using Deadfall.Combat;
using Deadfall.Core;
using Deadfall.Game;
using Deadfall.Net;
using Deadfall.Rules.Combat;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Deadfall.Tests.PlayMode
{
    public class StationIntegrationTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private Transform _root;

        [SetUp]
        public void Setup() => _root = PlayModeTestUtil.Track(new GameObject("Equipment")).transform;

        [TearDown]
        public void Cleanup() => PlayModeTestUtil.Cleanup();

        private static void Pose(Component c, float t)
        {
            var motion = c.GetComponent<StationMotion>();
            Assert.IsNotNull(motion, c.name);
            typeof(StationMotion).GetMethod("Pose", Private).Invoke(motion, new object[] { t });
        }

        private static Transform Part(Component c, string name)
        {
            return c.GetComponentsInChildren<Transform>(true).Single(t => t.name.EndsWith("_" + name));
        }

        private static void CheckGlow(Component c, Color color)
        {
            var glow = c.GetComponent<InteractGlow>();
            Assert.IsNotNull(glow);
            Assert.AreEqual(color, typeof(InteractGlow).GetField("_color", Private).GetValue(glow));
            var body = c.GetComponentsInChildren<Transform>(true).First(t => t.name.StartsWith("Model_station_"));
            foreach (var renderer in body.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (renderer.name == "Glow shell") continue;
                var shell = renderer.transform.Find("Glow shell");
                Assert.IsNotNull(shell, renderer.name);
                Assert.AreEqual(renderer.GetComponent<MeshFilter>().sharedMesh.subMeshCount,
                    shell.GetComponent<MeshRenderer>().sharedMaterials.Length, renderer.name);
            }
            Assert.NotNull(c.GetComponent<BoxCollider>());
        }

        [Test]
        public void EveryForgeFinishIsDistinctAndLeavesStandardIntact()
        {
            foreach (var def in WeaponCatalog.All)
            {
                var id = def.ContentId.Replace('.', '_');
                var original = ModelLibrary.Spawn(id, _root);
                Assert.IsNotNull(original, id);
                Material[] Slots(GameObject go) => go.GetComponentsInChildren<Renderer>(true)
                    .SelectMany(r => r.sharedMaterials).ToArray();
                var standard = Slots(original);
                foreach (var tier in new[] { WeaponTier.Refined, WeaponTier.Prototype })
                {
                    var model = ModelLibrary.Spawn(id, _root);
                    WeaponFinish.Apply(model, tier);
                    var finished = Slots(model);
                    Assert.IsTrue(finished.Any(m => m.name == $"Forge {tier} 0"), id);
                    Assert.IsTrue(finished.Any(m => m.name == $"Forge {tier} 2"), id);
                    CollectionAssert.AreEqual(standard, Slots(original), id);
                }
            }
        }

        [Test]
        public void BenchAndForgeCloseOnWorkAndReset()
        {
            var bench = ModBench.Create(_root, Vector3.zero, 0);
            var forge = WeaponForge.Create(_root, Vector3.right * 3, 0);
            CheckGlow(bench, InteractGlow.Guns);
            CheckGlow(forge, InteractGlow.PowerUps);
            var jaw = Part(bench, "Jaw1").GetComponent<Renderer>();
            var carriage = Part(bench, "Inspectioncarriage").GetComponent<Renderer>();
            float rest = jaw.bounds.center.x;
            float start = carriage.bounds.center.x;
            Pose(bench, .6f);
            Assert.AreEqual(Mathf.Abs(rest) - .077f, Mathf.Abs(jaw.bounds.center.x), .002f);
            Assert.Less(start * carriage.bounds.center.x, 0);
            Pose(bench, 1);
            Assert.AreEqual(rest, jaw.bounds.center.x, .001f);
            Assert.IsTrue(forge.RigReady);
            Assert.AreEqual(5f, WeaponForge.Duration);
            var lift = forge.transform.Find("Model_station_weapon_forge/Elevator");
            var scanner = forge.transform.Find("Model_station_weapon_forge/Scanner");
            var liftRest = lift.localPosition;
            var left = scanner.localPosition;
            void Frame(float f) => typeof(WeaponForge).GetMethod("Pose", Private).Invoke(forge, new object[] { f });
            Frame(52);
            Assert.AreEqual(liftRest.y + .123f, lift.localPosition.y, .001f);
            Frame(75);
            Assert.AreEqual(1.088f, left.x - scanner.localPosition.x, .001f);
            Frame(120);
            Assert.AreEqual(liftRest, lift.localPosition);
            Frame(0);
            Assert.AreEqual(left, scanner.localPosition);
        }

        [Test]
        public void AmmoDrawerAndHingedInjectorHaveIndependentGlowsAndTravel()
        {
            var ammo = AmmoStation.Create(_root, 0, Vector3.zero, 0);
            var syringe = ammo.GetComponentInChildren<SyringeDispenser>();
            CheckGlow(ammo, InteractGlow.PowerUps);
            CheckGlow(syringe, InteractGlow.PowerUps);
            Transform flap = Part(syringe, "Safeguard1");
            float closed = flap.GetComponent<Renderer>().bounds.center.z;
            Pose(ammo, .55f);
            Assert.AreEqual(.229f, Part(ammo, "Resupplydrawer").localPosition.z, .001f);
            Assert.AreEqual(closed, flap.GetComponent<Renderer>().bounds.center.z, .001f);
            Pose(syringe, .55f);
            Assert.Greater(flap.GetComponent<Renderer>().bounds.center.z, closed + .045f);
            Assert.AreEqual(.108f, Part(syringe, "Injectorcradle").localPosition.z, .001f);
            Pose(syringe, 1);
            Assert.AreEqual(closed, flap.GetComponent<Renderer>().bounds.center.z, .001f);
        }

        [TestCase(PerkKind.SwiftHands, "Speedfeed1")]
        [TestCase(PerkKind.IronHide, "Armor2")]
        [TestCase(PerkKind.FieldMedic, "Sterilizer")]
        [TestCase(PerkKind.FleetFoot, "Turbine")]
        public void PerkMechanismDeliversOneDoseAndResets(PerkKind kind, string name)
        {
            var m = PerkMachine.Create(_root, (int)kind, kind, Vector3.zero, 0);
            CheckGlow(m, InteractGlow.PowerUps);
            Transform part = Part(m, name);
            var rest = part.localPosition;
            var rotation = part.localRotation;
            Pose(m, .28f);
            Assert.IsTrue(Vector3.Distance(rest, part.localPosition) > .02f || Quaternion.Angle(rotation, part.localRotation) > 10f);
            Pose(m, .64f);
            Assert.AreEqual(.175f, Part(m, "Dosedrawer").localPosition.z, .001f);
            Pose(m, 1);
            Assert.AreEqual(rest, part.localPosition);
            Assert.Less(Quaternion.Angle(rotation, part.localRotation), .1f);
            Assert.AreEqual(0, Part(m, "Dosedrawer").localPosition.z, .001f);
        }

        [Test]
        public void GunGlowRespectsRangeSettingsAndDispenserState()
        {
            var camera = new GameObject("View");
            camera.transform.SetParent(_root);
            camera.tag = "MainCamera";
            camera.AddComponent<Camera>();
            var d = GunDispenser.Create(_root);
            var glow = d.GetComponent<InteractGlow>();
            bool previous = InteractGlow.Enabled;
            void Check(bool expected)
            {
                typeof(InteractGlow).GetField("_check", Private).SetValue(glow, 0f);
                typeof(InteractGlow).GetMethod("Update", Private).Invoke(glow, null);
                var shells = glow.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Glow shell").ToArray();
                Assert.IsNotEmpty(shells);
                Assert.IsTrue(shells.All(t => t.gameObject.activeInHierarchy == expected));
            }
            try
            {
                InteractGlow.Enabled = true;
                d.Apply(GunDispenser.Mode.Idle, Vector3.forward * 2, 0, 0, null, null, 0);
                Check(true);
                InteractGlow.Enabled = false;
                Check(false);
                InteractGlow.Enabled = true;
                camera.transform.position = Vector3.back * 20;
                Check(false);
                camera.transform.position = Vector3.zero;
                d.Apply(GunDispenser.Mode.Spinning, d.transform.position, 0, 0, null, null, 3);
                Check(false);
                d.Apply(GunDispenser.Mode.Offering, d.transform.position, 0, 0, WeaponCatalog.KestrelPdw, WeaponMods.Standard(), 3);
                Check(true);
                d.Apply(GunDispenser.Mode.Leaving, d.transform.position, 0, 0, null, null, 1);
                Check(false);
            }
            finally { InteractGlow.Enabled = previous; }
        }

        [Test]
        public void DispenserRestoresMidOfferAndClearsOnRelocation()
        {
            var d = GunDispenser.Create(_root);
            CheckGlow(d, InteractGlow.Guns);
            var update = typeof(GunDispenser).GetMethod("Update", Private);
            d.Apply(GunDispenser.Mode.Spinning, Vector3.zero, 0, 2, null, null, 2f);
            update.Invoke(d, null);
            var lift = d.GetComponent<StationMotion>().Lift;
            Assert.AreEqual(0, lift.localPosition.z, .001f);
            Assert.Greater(Part(d, "Rollingdoor1").localPosition.y, .45f);
            d.Apply(GunDispenser.Mode.Offering, Vector3.zero, 0, 2, WeaponCatalog.KestrelPdw, WeaponMods.Standard(), 6f);
            update.Invoke(d, null);
            Assert.AreEqual(.379f, lift.localPosition.z, .001f);
            Assert.IsNotNull(lift.Find("Display/Model_weapon_kestrel_pdw"));
            d.Apply(GunDispenser.Mode.Idle, Vector3.forward * 6, 90, 0, null, null, 0);
            Assert.Zero(lift.localPosition.z);
            Assert.Zero(Part(d, "Rollingdoor1").localPosition.y);
        }

        [Test]
        public void ClientIgnoresWrongSenderWrongMapAndWrongStation()
        {
            var ammo = _root.gameObject.AddComponent<AmmoStationDirector>();
            var session = _root.gameObject.AddComponent<MapSession>();
            ammo.EnsureBuilt(session.Build(17));
            var network = SessionService.Instance;
            var role = typeof(SessionService).GetProperty("Role");
            var previous = network.Role;
            void Deliver(ulong sender, ulong seed, byte index)
            {
                using var w = new FastBufferWriter(18, Allocator.Temp);
                w.WriteValueSafe(seed);
                w.WriteValueSafe((byte)3);
                w.WriteValueSafe(index);
                w.WriteValueSafe(network.HostTime - .75);
                using var r = new FastBufferReader(w, Allocator.Temp);
                typeof(MapSession).GetMethod("OnStationCycle", Private).Invoke(session, new object[] { sender, r });
            }
            try
            {
                role.SetValue(network, SessionRole.Client);
                var a = ammo.Stations[0];
                var syringe = a.GetComponentInChildren<SyringeDispenser>();
                Deliver(1, session.Seed, 0);
                Deliver(0, session.Seed + 1, 0);
                Deliver(0, session.Seed, 255);
                Assert.IsFalse(syringe.GetComponent<StationMotion>().Cycling);
                Deliver(0, session.Seed, 0);
                Assert.IsTrue(syringe.GetComponent<StationMotion>().Cycling);
                Assert.IsFalse(a.GetComponent<StationMotion>().Cycling);
                Assert.Greater(Part(syringe, "Injectorcradle").localPosition.z, .1f);
            }
            finally { role.SetValue(network, previous); }
        }
    }
}
