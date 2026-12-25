using System.Collections;
using System.Linq;
using System.Reflection;
using Deadfall.Combat;
using Deadfall.Core;
using Deadfall.Game;
using Deadfall.Player;
using Deadfall.Rules.Progression;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Deadfall.Tests.PlayMode
{
    public class HalcyonIntegrationTests
    {
        private GameObject _player;
        private Transform _root;
        private PlayerCursorLock _cursor;
        private float _timeScale;

        [SetUp]
        public void SetUp()
        {
            _timeScale = Time.timeScale;
            _root = PlayModeTestUtil.Track(new GameObject("Test station")).transform;
            _player = PlayModeTestUtil.Track(new GameObject("Operator"));
            _player.AddComponent<PlayerIdentity>();
            _cursor = _player.AddComponent<PlayerCursorLock>();
            _root.gameObject.AddComponent<SupplyCacheMenu>();
            _root.gameObject.AddComponent<FobPanel>();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = _timeScale;
            FobPanel.Close();
            SupplyCacheMenu.Close();
            UiModal.Close("Other");
            PlayModeTestUtil.Cleanup();
        }

        private FobBuilder.Built Build()
        {
            // Seed a level-one profile before Awake without reading or writing a player's save.
            var go = PlayModeTestUtil.Track(new GameObject("Temporary profile"));
            go.SetActive(false);
            var service = go.AddComponent<ProfileService>();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(ProfileService).GetField("_profile", flags).SetValue(service, new PlayerProfile());
            typeof(ProfileService).GetField("_readOnly", flags).SetValue(service, true);
            go.SetActive(true);
            return FobBuilder.Build(_root, Vector3.zero);
        }

        private static Transform Part(Transform root, string name)
        {
            var t = root.Find(name);
            Assert.IsNotNull(t, name);
            Assert.IsTrue(t.GetComponent<MeshRenderer>().enabled, name);
            return t;
        }

        private static void Angle(Transform t, float degrees)
        {
            Assert.Less(Quaternion.Angle(t.localRotation, Quaternion.Euler(degrees, 0, 0)), .15f, t.name);
        }

        [UnityTest]
        public IEnumerator AllSevenBoothsUseCorrectModelsAndExposeBoardsBeforeInteraction()
        {
            var built = Build();
            Assert.AreEqual(7, built.Terminals.Count);
            foreach (var terminal in built.Terminals)
            {
                var booth = terminal.transform.parent;
                bool wide = terminal.Facility == FacilityId.CommandCenter;
                var model = Part(booth, wide ? "Model_fob_booth_wide" : "Model_fob_booth");
                string prefix = wide ? "fob_booth_fit-" : "fob_booth-";
                Assert.AreEqual(wide ? 9 : 6, model.GetComponent<MeshFilter>().sharedMesh.bounds.size.x, .4f);
                Assert.IsNotNull(booth.GetComponentInChildren<FacilityBoard>());
                Assert.IsTrue(terminal.GetComponent<BoxCollider>().enabled);
                Assert.IsFalse(terminal.GetComponent<MeshRenderer>().enabled);
                Part(model, prefix + "Keyboard");
                Part(model, prefix + "Net");
                Angle(Part(model, prefix + "Display0"), -77);
                if (wide) Angle(Part(model, prefix + "Display1"), -77);
                for (int i = 0; i < 5; i++)
                    foreach (int sign in new[] { -1, 1 })
                        Part(model, prefix + "Shutter" + sign + "_" + i);
            }
            var locked = built.Terminals.Single(x => x.Facility == FacilityId.ResearchLab);
            var lab = locked.transform.parent.Find("Model_fob_booth");
            var shutter = Part(lab, "fob_booth-Shutter1_0");
            float rest = shutter.localPosition.y;
            _player.transform.position = locked.transform.position + locked.transform.forward * 2;
            yield return new WaitForSecondsRealtime(.78f);
            Assert.Greater(shutter.localPosition.y, 2.9f);
            Assert.IsFalse(locked.CanInteract(_player));
            locked.Interact(_player);
            Assert.IsFalse(FobPanel.IsOpen);
            Angle(Part(lab, "fob_booth-Display0"), -77);
            _player.transform.position = Vector3.zero;
            yield return new WaitForSecondsRealtime(.78f);
            Assert.AreEqual(rest, shutter.localPosition.y, .001f);
        }

        [UnityTest]
        public IEnumerator DeskTracksAcceptedMenuAndClosesOnRelockOrWalkAway()
        {
            var built = Build();
            Time.timeScale = 0;
            foreach (var terminal in built.Terminals.Where(x => x.Facility == FacilityId.Armory || x.Facility == FacilityId.CommandCenter))
            {
                bool wide = terminal.Facility == FacilityId.CommandCenter;
                string prefix = wide ? "fob_booth_fit-" : "fob_booth-";
                var model = terminal.transform.parent.Find(wide ? "Model_fob_booth_wide" : "Model_fob_booth");
                var keyboard = Part(model, prefix + "Keyboard");
                var display = Part(model, prefix + "Display0");
                float z = keyboard.localPosition.z;
                _player.transform.position = terminal.transform.position + terminal.transform.forward * 2;
                terminal.Interact(_player);
                Assert.IsTrue(FobPanel.IsOpen);
                Assert.IsFalse(_cursor.IsLocked);
                yield return new WaitForSecondsRealtime(.86f);
                Angle(display, -12);
                if (wide) Angle(Part(model, prefix + "Display1"), -12);
                Assert.AreEqual(z + .236f, keyboard.localPosition.z, .001f);
                if (wide) _player.transform.position = Vector3.zero;
                else _cursor.SetLocked(true);
                yield return new WaitForSecondsRealtime(.89f);
                Assert.IsFalse(UiModal.Active);
                Assert.IsTrue(_cursor.IsLocked);
                Assert.AreEqual(z, keyboard.localPosition.z, .001f);
                Angle(display, -77);
            }
        }

        [UnityTest]
        public IEnumerator CacheUnlatchesThenOpensThenLiftsAndReverses()
        {
            var cache = SupplyCache.Create(1, 0, 7, Vector3.zero, 90, _root);
            var other = SupplyCache.Create(2, 0, 7, Vector3.right, 0, _root);
            var model = cache.transform.Find("Model_supply_cache");
            var lid = Part(model, "Lid");
            var tray = Part(model, "SupplyLift");
            float rest = tray.localPosition.y;
            Assert.Less(lid.localPosition.z, -.39f);
            Assert.AreEqual(3, cache.Stock.Count);
            UiModal.Take("Other");
            cache.Interact(_player);
            Assert.IsFalse(SupplyCacheMenu.IsOpen);
            UiModal.Close("Other");
            cache.Interact(_player);
            other.Interact(_player);
            Assert.IsTrue(SupplyCacheMenu.IsOpen);
            yield return new WaitForSecondsRealtime(.43f);
            Angle(Part(model, "Catch-1"), 149);
            Angle(Part(model, "Catch1"), 149);
            float tilt = Quaternion.Angle(Quaternion.identity, lid.localRotation);
            Assert.Greater(tilt, 1);
            Assert.Less(tilt, 104);
            Assert.AreEqual(rest, tray.localPosition.y, .001f);
            SupplyCacheMenu.Close();
            yield return new WaitForSecondsRealtime(.14f);
            Assert.Less(Quaternion.Angle(Quaternion.identity, lid.localRotation), tilt);
            cache.Interact(_player);
            yield return new WaitForSecondsRealtime(1.05f);
            Angle(lid, -104);
            Angle(Part(other.transform.Find("Model_supply_cache"), "Lid"), 0);
            Assert.AreEqual(rest + .317f, tray.localPosition.y, .001f);
            _player.transform.position = Vector3.forward * 5;
            yield return new WaitForSecondsRealtime(1.15f);
            Assert.IsFalse(SupplyCacheMenu.IsOpen);
            Assert.IsTrue(_cursor.IsLocked);
            Angle(lid, 0);
            Angle(Part(model, "Catch1"), 0);
            Assert.AreEqual(rest, tray.localPosition.y, .001f);
        }

        [UnityTest]
        public IEnumerator CacheReleasesMenuOnDisableAndRespectsOtherModal()
        {
            var cache = SupplyCache.Create(1, 0, 7, Vector3.zero, 0, _root);
            cache.Interact(_player);
            UiModal.Take("Other");
            yield return null;
            yield return null;
            Assert.IsFalse(SupplyCacheMenu.IsOpen);
            Assert.AreEqual("Other", UiModal.Owner);
            UiModal.Close("Other");
            cache.Interact(_player);
            Assert.IsTrue(SupplyCacheMenu.IsOpen);
            cache.gameObject.SetActive(false);
            Assert.IsFalse(UiModal.Active);
        }
    }
}
