using System.Collections;
using System.Linq;
using Deadfall.Combat;
using Deadfall.Player;
using Deadfall.Rules.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Deadfall.Tests.PlayMode
{
    public class WeaponIntegrationTests
    {
        [Test]
        public void SpeedloaderIsAvailableAsASeparateModel()
        {
            Assert.IsTrue(Deadfall.Core.ModelLibrary.Has("att_speedloader"));
        }

        [UnityTest]
        public IEnumerator EveryOpticCentersAndRestoresIrons()
        {
            var go = new GameObject("Sight test");
            try
            {
                var camera = go.AddComponent<Camera>();
                camera.enabled = false;
                camera.aspect = 16f / 9f;
                var vm = go.AddComponent<WeaponViewmodel>();
                int checkedOptics = 0;
                foreach (var def in new[] { WeaponCatalog.Ranger9, WeaponCatalog.Breacher12, WeaponCatalog.WaspSmg,
                    WeaponCatalog.AnvilLmg, WeaponCatalog.MuleLauncher, WeaponCatalog.VesperDmr,
                    WeaponCatalog.Bulldog44, WeaponCatalog.Hailstorm, WeaponCatalog.KestrelPdw, WeaponCatalog.HalberdAR })
                {
                    foreach (var optic in AttachmentCatalog.All.Where(a => a.Slot == AttachmentSlot.Optic &&
                        AttachmentFit.Allows(def.ContentId, def.Category, a)))
                    {
                        var mods = WeaponMods.Standard();
                        mods.Attachments.Add(optic);
                        string kit = def.ContentId + " " + optic.Id;
                        vm.Show(def, mods);
                        vm.SetState(0, 1, 0, 1, false, false, 1);
                        yield return null;
                        camera.fieldOfView = PlayerLook.HorizontalToVerticalFov(90f *
                            WeaponSights.AimFov(def, mods, def.Firearm.AimFovMultiplier), camera.aspect);
                        vm.SetState(1, 1, 0, 1, false, false, 1);
                        yield return null;
                        var model = go.transform.Find("Model");
                        Assert.IsFalse(model.GetComponentsInChildren<Transform>().Any(t => t.name.StartsWith("Irons")), kit);
                        if (optic.Id == "att.sniper_scope")
                        {
                            Assert.IsTrue(vm.ScopeActive, kit);
                            Assert.IsTrue(model.GetComponentsInChildren<Renderer>().All(r => !r.enabled), kit);
                        }
                        else
                        {
                            var dot = model.Find(optic.Id == "att.red_dot" ? "RedDot" : "HoloDot");
                            Assert.IsNotNull(dot, kit);
                            var center = camera.WorldToViewportPoint(dot.position);
                            Assert.Greater(center.z, camera.nearClipPlane, kit);
                            Assert.AreEqual(.5f, center.x, .0001f, kit);
                            Assert.AreEqual(.5f, center.y, .0001f, kit);
                        }
                        vm.Show(def);
                        yield return null;
                        Assert.IsFalse(vm.ScopeActive, kit);
                        Assert.AreEqual(1, go.transform.childCount, kit);
                        Assert.IsTrue(go.GetComponentsInChildren<Transform>().Any(t => t.name.StartsWith("Irons")), kit);
                        Assert.IsFalse(go.GetComponentsInChildren<Transform>().Any(t => t.name.StartsWith("Att_")), kit);
                        checkedOptics++;
                    }
                }
                Assert.AreEqual(19, checkedOptics);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [UnityTest]
        public IEnumerator VesperScopeHidesWeaponOnlyWhileAiming()
        {
            var go = new GameObject("Scope test");
            try
            {
                var vm = go.AddComponent<WeaponViewmodel>();
                var mods = WeaponMods.Standard();
                mods.Attachments.Add(AttachmentCatalog.All.Single(a => a.Id == "att.sniper_scope"));
                vm.Show(WeaponCatalog.VesperDmr, mods);
                var renderers = go.GetComponentsInChildren<Renderer>();
                Assert.IsNotEmpty(renderers);
                vm.SetState(1, 1, 0, 1, false, false, 0);
                yield return null;
                Assert.IsTrue(vm.ScopeActive);
                Assert.IsTrue(renderers.All(r => !r.enabled));
                vm.SetState(0, 1, 0, 1, false, false, 0);
                yield return null;
                Assert.IsFalse(vm.ScopeActive);
                Assert.IsTrue(renderers.All(r => r.enabled));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [UnityTest]
        public IEnumerator KestrelLoadoutsSurviveBenchSwapsAndAiming()
        {
            var def = WeaponCatalog.KestrelPdw;
            var go = new GameObject("Kestrel bench swaps");
            try
            {
                var camera = go.AddComponent<Camera>();
                camera.enabled = false;
                var vm = go.AddComponent<WeaponViewmodel>();
                var current = WeaponMods.Standard();
                int tested = 0;
                AttachmentDef[] Options(AttachmentSlot slot) =>
                    AttachmentFit.For(def.ContentId, def.Category, slot).Prepend(null).ToArray();

                foreach (var optic in Options(AttachmentSlot.Optic))
                foreach (var barrel in Options(AttachmentSlot.Barrel))
                foreach (var under in Options(AttachmentSlot.Underbarrel))
                foreach (var mag in Options(AttachmentSlot.Magazine))
                {
                    var picks = new[] { optic, barrel, under, mag }.Where(a => a != null).ToArray();
                    string kit = string.Join(", ", picks.Select(a => a.Id));
                    current = ModBenchRules.Build(current, picks, def.ContentId, def.Category);
                    var mods = WeaponMods.Decode(current.Encode());
                    CollectionAssert.AreEquivalent(picks, mods.Attachments, kit);
                    vm.Show(def, mods);
                    vm.SetState(0, 1, 0, 1, false, false, 1);
                    yield return null;

                    vm.SetState(1, 1, 0, 1, false, false, 1);
                    yield return null;
                    Assert.AreEqual(1, go.transform.childCount, kit);
                    var model = go.transform.Find("Model");
                    var nodes = model.GetComponentsInChildren<Transform>();
                    var mounted = nodes.Where(t => t.name.StartsWith("Att_")).ToArray();
                    Assert.AreEqual(picks.Length, mounted.Length, kit);
                    foreach (var part in picks)
                    {
                        string asset = part.Id switch
                        {
                            "att.extended_mag" => "att_ext_mag_top",
                            "att.holo_scope" => "att_holo",
                            _ => part.Id.Replace('.', '_')
                        };
                        var mount = mounted.Single(t => t.name == "Att_" + asset);
                        Assert.IsTrue(mount.GetComponentsInChildren<Renderer>().Any(r => r.enabled), kit);
                        if (part == mag)
                        {
                            Assert.Less(Vector3.Distance(mount.localPosition, new Vector3(0, .049f, .068f)), .0001f, kit);
                            Assert.IsTrue(mount.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials)
                                .Any(m => m.renderQueue == (int)UnityEngine.Rendering.RenderQueue.Transparent), kit);
                        }
                    }
                    Assert.AreEqual(mag == null, nodes.Any(t => t.name.StartsWith("Mag")), kit);
                    Assert.AreEqual(optic == null, nodes.Any(t => t.name.StartsWith("Irons")), kit);
                    Assert.AreEqual(under?.Id == "att.laser", model.Find("LaserEmitter") != null, kit);
                    Assert.AreEqual(under?.Id == "att.foregrip", nodes.Any(t => t.name.EndsWith("_vertical_gloves")), kit);
                    if (optic != null)
                    {
                        var dot = model.Find(optic.Id == "att.red_dot" ? "RedDot" : "HoloDot");
                        var center = camera.WorldToViewportPoint(dot.position);
                        Assert.AreEqual(.5f, center.x, .0001f, kit);
                        Assert.AreEqual(.5f, center.y, .0001f, kit);
                    }
                    var stats = WeaponModder.Apply(def.Firearm, mods, out _);
                    Assert.AreEqual(mag == null ? 40 : 56, stats.MagazineSize, kit);
                    float recoil = (barrel?.Id == "att.compensator" ? .8f : 1f) * (under?.Id == "att.foregrip" ? .85f : 1f);
                    Assert.AreEqual(def.Firearm.RecoilPitch * recoil, stats.RecoilPitch, .0001f, kit);
                    float range = (barrel?.Id == "att.long_barrel" ? 1.3f : 1f) * (optic?.Id == "att.holo_scope" ? 1.15f : 1f);
                    Assert.AreEqual(def.Firearm.EffectiveRange * range, stats.EffectiveRange, .0001f, kit);
                    Assert.AreEqual(def.Firearm.HipSpread * (under == null ? 1f : under.Id == "att.laser" ? .7f : .85f),
                        stats.HipSpread, .0001f, kit);
                    Assert.AreEqual(def.Firearm.AimSpread * (optic == null ? 1f : optic.Id == "att.red_dot" ? .9f : .7f),
                        stats.AimSpread, .0001f, kit);
                    tested++;
                }
                Assert.AreEqual(54, tested);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [TestCase(false, 40)]
        [TestCase(true, 56)]
        public void KestrelFiresAndRefillsEntireMagazine(bool extended, int capacity)
        {
            var def = WeaponCatalog.KestrelPdw;
            var mods = WeaponMods.Standard();
            if (extended) mods.Attachments.Add(AttachmentCatalog.All.Single(a => a.Id == "att.extended_mag"));
            var stats = WeaponModder.Apply(def.Firearm, mods, out _);
            var gun = WeaponStateMachine.CreateFull(stats);
            gun.Equip(0);
            for (int n = 0; n < capacity; n++)
                Assert.AreEqual(1, gun.TryFire(1 + n * (double)stats.SecondsBetweenShots + n * 1e-6, n == 0, true).ShotsFired);
            Assert.IsTrue(gun.TryFire(6, true, true).DryFire);
            gun.TryFire(6.1, false, false); // Release the trigger before reloading.
            Assert.IsTrue(gun.StartReload(7));
            double end = 7 + def.Firearm.EmptyReloadSeconds / (extended ? .9f : 1f);
            gun.Tick(end - .001);
            Assert.IsTrue(gun.IsReloading);
            gun.Tick(end + .001);
            Assert.IsFalse(gun.IsReloading);
            Assert.AreEqual(capacity, gun.Magazine);
            Assert.AreEqual(stats.MaxReserve - capacity, gun.Reserve);

            Assert.AreEqual(1, gun.TryFire(11, true, true).ShotsFired);
            Assert.IsTrue(gun.StartReload(12));
            double tacticalEnd = 12 + def.Firearm.TacticalReloadSeconds / (extended ? .9f : 1f);
            gun.Tick(tacticalEnd - .001);
            Assert.IsTrue(gun.IsReloading);
            gun.Tick(tacticalEnd + .001);
            Assert.IsFalse(gun.IsReloading);
            Assert.AreEqual(capacity, gun.Magazine);
            Assert.AreEqual(stats.MaxReserve - capacity - 1, gun.Reserve);
        }

        [TestCase("weapon.bulldog_44", 4)]
        [TestCase("weapon.hailstorm", 9)]
        [TestCase("weapon.kestrel_pdw", 7)]
        [TestCase("weapon.anvil_lmg", 10)]
        [TestCase("weapon.mule_launcher", 5)]
        [TestCase("weapon.vesper_dmr", 11)]
        [TestCase("weapon.ranger_9", 6)]
        [TestCase("weapon.breacher_12", 7)]
        [TestCase("weapon.wasp_smg", 10)]
        [TestCase("weapon.halberd_ar", 11)]
        public void ViewmodelFitsCatalogParts(string id, int count)
        {
            var def = WeaponCatalog.ById(id);
            var parts = AttachmentCatalog.All.Where(a => a.Slot != AttachmentSlot.Special &&
                AttachmentFit.Allows(id, def.Category, a)).ToArray();
            Assert.AreEqual(count, parts.Length);
            Check(def);
            foreach (var part in parts) Check(def, part);
            var slots = parts.GroupBy(a => a.Slot).ToArray();
            Check(def, slots.Select(s => s.First()).ToArray());
            Check(def, slots.Select(s => s.Last()).ToArray());
        }

        private static void Check(WeaponDefinition def, params AttachmentDef[] parts)
        {
            var go = new GameObject("Weapon test");
            try
            {
                var mods = WeaponMods.Standard();
                foreach (var part in parts) mods.Attachments.Add(part);
                var vm = go.AddComponent<WeaponViewmodel>();
                vm.Show(def, mods);
                var model = go.transform.Find("Model");
                var nodes = model.GetComponentsInChildren<Transform>();
                string kit = string.Join(", ", parts.Select(a => a.Id));
                bool Has(AttachmentSlot slot) => parts.Any(a => a.Slot == slot);
                bool Visible(string name) => nodes.Any(t => t.name.StartsWith(name));

                Assert.IsNotNull(model.Find("Gloves"), kit);
                Assert.IsNotNull(model.Find("ArmL"), kit);
                Assert.IsNotNull(model.Find("ArmR"), kit);
                Assert.AreEqual(parts.Length, nodes.Count(t => t.name.StartsWith("Att_")), kit);
                Assert.AreEqual(!Has(AttachmentSlot.Optic), Visible("Irons"), kit);
                if (Has(AttachmentSlot.Stock)) Assert.IsFalse(Visible("Stock"), kit);
                if (Has(AttachmentSlot.Magazine)) Assert.IsFalse(Visible("Mag"), kit);
                Assert.AreEqual(Has(AttachmentSlot.Barrel),
                    model.Find("Muzzle").localPosition.z > WeaponViewmodel.MuzzlePoint(def).z, kit);
                if (def == WeaponCatalog.WaspSmg || def == WeaponCatalog.AnvilLmg ||
                    def == WeaponCatalog.MuleLauncher || def == WeaponCatalog.VesperDmr ||
                    def == WeaponCatalog.Hailstorm || def == WeaponCatalog.KestrelPdw)
                    Assert.AreEqual(parts.Any(a => a.Id == "att.foregrip"),
                        nodes.Any(t => t.name.EndsWith("_vertical_gloves")), kit);
                if (def == WeaponCatalog.AnvilLmg)
                    Assert.AreEqual(parts.Any(a => a.Id == "att.fast_mag"), Visible("Att_att_anvil_pull"), kit);
                if (def == WeaponCatalog.Bulldog44)
                    Assert.AreEqual(parts.Any(a => a.Id == "att.fast_mag"), Visible("Att_att_bulldog_latch"), kit);
                if (def == WeaponCatalog.Hailstorm)
                    Assert.AreEqual(parts.Any(a => a.Id == "att.fast_mag"), Visible("Att_att_hailstorm_pull"), kit);
                if (def == WeaponCatalog.KestrelPdw)
                {
                    Assert.AreEqual(parts.Any(a => a.Id == "att.extended_mag"), Visible("Att_att_ext_mag_top"), kit);
                    Assert.IsTrue(model.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials)
                        .Any(m => m.renderQueue == (int)UnityEngine.Rendering.RenderQueue.Transparent), kit);
                }
                if (Has(AttachmentSlot.Barrel))
                {
                    var device = nodes.Single(t=>t.name=="Att_att_long_barrel"||t.name=="Att_att_compensator");
                    float length = device.name=="Att_att_long_barrel" ? .12f : .05f;
                    Assert.AreEqual(device.localPosition.z + length*device.localScale.z,model.Find("Muzzle").localPosition.z,.0001f,kit);
                }
                var reticle = model.Find("RedDot") ?? model.Find("HoloDot");
                if (parts.Any(a => a.Id == "att.red_dot" || a.Id == "att.holo_scope"))
                {
                    Assert.IsNotNull(reticle, kit);
                    Assert.AreEqual(WeaponSights.LineY(def, mods), reticle.localPosition.y, .00001f, kit);
                    Assert.AreEqual(0f, reticle.localPosition.x, kit);
                }
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
