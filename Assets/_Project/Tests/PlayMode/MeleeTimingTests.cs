using System.Collections;
using Deadfall.Combat;
using Deadfall.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Deadfall.Tests.PlayMode
{
    public class MeleeTimingTests
    {
        [TearDown]
        public void Cleanup() => PlayModeTestUtil.Cleanup();

        [UnityTest]
        public IEnumerator Saber() => Check(WeaponCatalog.Saber7, new Vector3(0, -.034f, .453f));

        [UnityTest]
        public IEnumerator Cleaver() => Check(WeaponCatalog.TetherCleaver, new Vector3(0, -.15f, .53f));

        [UnityTest]
        public IEnumerator Maul() => Check(WeaponCatalog.RailspikeMaul, new Vector3(0, -.274f, .963f));

        private static IEnumerator Check(WeaponDefinition def, Vector3 edge)
        {
            var player = PlayModeTestUtil.Track(new GameObject("Melee test"));
            player.transform.position = Vector3.up;
            player.SetActive(false);
            player.AddComponent<PlayerInputReader>().enabled = false;
            var vm = player.AddComponent<WeaponViewmodel>();
            var weapons = player.AddComponent<PlayerWeapons>();
            weapons.SetLoadout(new[] { def, WeaponCatalog.HalberdAR });
            var target = PlayModeTestUtil.Target(Vector3.forward * 1.5f);
            // MeleeArc prioritizes head hits. Isolate the body to check base damage.
            target.transform.Find("Sphere").gameObject.SetActive(false);
            target.Health = 1000;
            Physics.SyncTransforms();
            player.SetActive(true);
            yield return null;
            yield return new WaitUntil(() => weapons.EquipProgress >= 1);
            var model = vm.transform.Find("Model");
            Assert.IsNotNull(model.Find("Gloves"));
            Assert.IsNotNull(model.Find("ArmR"));
            Assert.AreEqual(def == WeaponCatalog.RailspikeMaul, model.Find("ArmL") != null);
            var wrist = model.Find("ArmR").localPosition;
            int hits = 0, resolvedFrame = -1;
            double resolvedTime = -1;
            weapons.MeleeResolved += count =>
            {
                hits += count;
                resolvedFrame = Time.frameCount;
                resolvedTime = Time.timeAsDouble;
            };
            double start = Time.timeAsDouble;
            Assert.IsTrue(weapons.TryMeleeNow());
            while (resolvedFrame < 0 && Time.timeAsDouble < start + 2)
            {
                Assert.AreEqual(0, target.LastDamage);
                yield return null;
            }
            Assert.AreEqual(1, hits);
            Assert.AreEqual(def.Melee.Damage, target.LastDamage, .01f);
            Assert.GreaterOrEqual(resolvedTime, start + def.Melee.WindupSeconds);
            // Resume after the resolving frame's LateUpdate, before another pose is rendered.
            yield return null;
            Assert.AreEqual(resolvedFrame + 1, Time.frameCount);
            var point = vm.transform.InverseTransformPoint(model.TransformPoint(edge));
            Assert.Greater(point.z, 0);
            Assert.Less(new Vector2(point.x, point.y).magnitude, .003f, def.ContentId);
            Assert.AreEqual(wrist, model.Find("ArmR").localPosition);
            yield return new WaitUntil(() => !weapons.IsMeleeing);
            Assert.AreEqual(1, hits);
            Assert.AreEqual(1000 - def.Melee.Damage, target.Health, .01f);
            Assert.IsTrue(weapons.TryMeleeNow());
            weapons.Equip(1);
            yield return new WaitForSeconds(def.Melee.WindupSeconds + .05f);
            Assert.AreEqual(1, hits);
        }
    }
}
