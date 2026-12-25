using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Deadfall.Combat;
using Deadfall.Game;
using Deadfall.Rules.Combat;
using Deadfall.Rules.Encounters;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.TestTools;

namespace Deadfall.Tests.PlayMode
{
    public class ObjectiveIntegrationTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private ObjectiveDirector _director;
        private ObjectiveTracker _tracker;
        private Dictionary<ushort, ObjectiveProp> _props;
        private User _user;

        private sealed class User : ICombatTarget
        {
            public Transform TargetTransform { get; set; }
            public bool IsTargetable => true;
            public IDamageable Damageable { get; set; }
        }

        private T Field<T>(string name) => (T)typeof(ObjectiveDirector).GetField(name, Private).GetValue(_director);

        [SetUp]
        public void SetUp()
        {
            _director = PlayModeTestUtil.Track(new GameObject("Mission")).AddComponent<ObjectiveDirector>();
            _tracker = Field<ObjectiveTracker>("_tracker");
            _props = Field<Dictionary<ushort, ObjectiveProp>>("_props");
            var player = PlayModeTestUtil.Track(new GameObject("Operator"));
            player.AddComponent<PlayerIdentity>();
            _user = new User { TargetTransform = player.transform, Damageable = player.AddComponent<TestTarget>() };
            CombatTargets.Register(_user);
        }

        [TearDown]
        public void TearDown()
        {
            CombatTargets.Unregister(_user);
            PlayModeTestUtil.Cleanup();
        }

        private ObjectiveProp Spawn(Objective o, ObjectivePropKind kind)
        {
            ushort id = (ushort)(_props.Count + 1);
            var prop = ObjectiveProp.Create(id, o.Id, kind, Vector3.zero, _director.transform);
            _props.Add(id, prop);
            if (prop.IsChannel) Field<Dictionary<ushort, ChannelProgress>>("_channels").Add(id, new ChannelProgress(4f));
            return prop;
        }

        private static Transform Part(Component root, string name)
        {
            var part = root.GetComponentsInChildren<Transform>(true).Single(t => t.name == name);
            Assert.IsTrue(part.GetComponent<MeshRenderer>().enabled);
            return part;
        }

        private void Tick(float seconds) =>
            typeof(ObjectiveDirector).GetMethod("TickChannels", Private).Invoke(_director, new object[] { seconds });

        [TestCase(ObjectiveKind.RestorePower, ObjectivePropKind.Generator, "Meter0")]
        [TestCase(ObjectiveKind.RetrieveDataCore, ObjectivePropKind.DataTerminal, "Download")]
        [TestCase(ObjectiveKind.DefendUplink, ObjectivePropKind.DataTerminal, "Download")]
        [TestCase(ObjectiveKind.LiftLockdown, ObjectivePropKind.LockdownTerminal, "Download")]
        [TestCase(ObjectiveKind.ShutDownBreach, ObjectivePropKind.ContainmentConsole, "SafetyCover")]
        [TestCase(ObjectiveKind.SealContainers, ObjectivePropKind.CryoContainer, "Scanner")]
        [TestCase(ObjectiveKind.VentReactor, ObjectivePropKind.ReactorValve, "Wheel")]
        public void ChannelFollowsUseDrainResumeAndCompletion(ObjectiveKind kind, ObjectivePropKind model, string part)
        {
            var o = _tracker.Add(kind, 1, false, 0);
            var p = Spawn(o, model);
            Transform moving = Part(p, part);
            Assert.IsTrue(p.CanInteract(null));
            Assert.IsTrue(p.GetComponentsInChildren<BoxCollider>().Any(c => c.enabled));
            var idle = moving.localRotation;
            var rest = moving.localPosition;
            Tick(1f);
            Assert.IsFalse(p.Started);
            p.Interact(_user.TargetTransform.gameObject);
            Assert.IsTrue(p.Started);
            Assert.IsFalse(p.CanInteract(null));
            Tick(2f);
            Assert.AreEqual(.5f, p.Progress01, .001f);
            if (part == "Download") Assert.AreEqual(.5f, moving.localScale.x, .001f);
            else if (part == "Scanner") Assert.AreEqual(.55f, moving.localPosition.y - rest.y, .001f);
            else Assert.Greater(Quaternion.Angle(idle, moving.localRotation), 10f);
            _user.TargetTransform.position = Vector3.forward * 20;
            Tick(4f);
            Assert.AreEqual(0, p.Progress01);
            Assert.Less(Quaternion.Angle(idle, moving.localRotation), .1f);
            Assert.Less(Vector3.Distance(rest, moving.localPosition), .001f);
            if (part == "Download") Assert.Less(moving.localScale.x, .02f);
            _user.TargetTransform.position = Vector3.zero;
            Tick(4f);
            Assert.IsTrue(p.Done);
            Assert.AreEqual(ObjectiveStatus.Complete, o.Status);
            Assert.IsFalse(p.transform.Find("Range Ring").gameObject.activeSelf);
            Assert.IsTrue(_props.ContainsKey(p.Id), "Final state must reach the next host snapshot");
            if (part == "Download") Assert.AreEqual(1, moving.localScale.x);
            if (part == "Wheel") Assert.Less(Quaternion.Angle(Quaternion.Euler(0,527,0), moving.localRotation), .1f);
            if (part == "SafetyCover")
            {
                Assert.IsTrue(moving.GetComponent<Renderer>().sharedMaterials.Any(m => m.renderQueue == 3000));
                Assert.AreEqual(52, Part(p, "Pull").localEulerAngles.x, .1f);
                for (int i = 0; i < 6; i++)
                    Assert.AreEqual(329, Part(p, "Switch" + i).localEulerAngles.x, .1f);
            }
        }

        [UnityTest]
        public IEnumerator PickupPaysOnceWhileLatchesOpenAndVialsRise()
        {
            var o = _tracker.Add(ObjectiveKind.RecoverSamples, 2, false, 0);
            var p = Spawn(o, ObjectivePropKind.SampleCase);
            var lid = Part(p, "Lid");
            var vials = Part(p, "Specimens");
            float y = vials.localPosition.y;
            Assert.Less(lid.localPosition.z, -.16f, "Rear hinge");
            p.Interact(null);
            p.Interact(null);
            Assert.AreEqual(1, o.Progress);
            Assert.IsFalse(p.CanInteract(null));
            Assert.IsFalse(p.GetComponentsInChildren<Collider>().Any(c => c.enabled));
            yield return new WaitForSeconds(.8f);
            Assert.IsTrue(p.gameObject.activeSelf);
            Assert.AreEqual(99f, Quaternion.Angle(lid.localRotation, Quaternion.identity), .1f);
            foreach (string latch in new[] { "Latch1", "Latch-1" })
                Assert.Less(Quaternion.Angle(Quaternion.Euler(108, 0, 0), Part(p, latch).localRotation), .1f);
            Assert.AreEqual(.078f, vials.localPosition.y - y, .001f);
            yield return new WaitForSeconds(.5f);
            Assert.IsFalse(p.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator KeycardUnlocksLockerAndRepeatedUpdatesDoNotRestartDoors()
        {
            var o = _tracker.Add(ObjectiveKind.Keycard, 2, false, 0);
            var p = Spawn(o, ObjectivePropKind.Keycard);
            var locker = Spawn(o, ObjectivePropKind.SecurityLocker);
            var card = Part(p, "Card");
            var a = Part(locker, "Door1");
            var b = Part(locker, "Door-1");
            var y = card.localPosition.y;
            locker.Interact(null);
            Assert.IsFalse(locker.Done);
            p.Interact(null);
            Assert.IsTrue(locker.CanInteract(null));
            yield return new WaitForSeconds(.2f);
            Assert.Greater(card.localPosition.y, y);
            locker.Interact(null);
            Assert.IsFalse(_director.HasKeycard);
            Assert.IsTrue(locker.Done);
            yield return new WaitForSeconds(.4f);
            Assert.IsFalse(p.gameObject.activeSelf);
            locker.SetState(1, false, true);
            yield return new WaitForSeconds(.45f);
            Assert.AreEqual(111f, b.localEulerAngles.y, .1f);
            Assert.AreEqual(249f, a.localEulerAngles.y, .1f);
            Assert.IsTrue(a.GetComponent<Renderer>().HasPropertyBlock());
            yield return new WaitForSeconds(1.3f);
            Assert.IsEmpty(_props);
        }

        [UnityTest]
        public IEnumerator RunningMachineryAndCryoIntegrity()
        {
            var gen = Spawn(_tracker.Add(ObjectiveKind.RestorePower, 2, false, 0), ObjectivePropKind.Generator);
            var valve = Spawn(_tracker.Add(ObjectiveKind.VentReactor, 2, false, 0), ObjectivePropKind.ReactorValve);
            var cryo = Spawn(_tracker.Add(ObjectiveKind.SealContainers, 2, false, 0), ObjectivePropKind.CryoContainer);
            var target = CryoContainerTarget.Attach(cryo, 100, 5);
            var motor = Part(gen, "Motor");
            var fan = Part(gen, "Fan");
            var beacon = Part(valve, "Beacon");
            var bubbles = Part(cryo, "Bubbles");
            Vector3 rest = motor.localPosition;
            float height = bubbles.localPosition.y;
            target.ApplyDamage(new DamageInfo { Amount = 70 });
            Assert.AreEqual(.3f, cryo.Health01, .001f);
            Assert.IsTrue(Part(cryo, "Model_obj_cryo").GetComponent<Renderer>().HasPropertyBlock());
            gen.Interact(null);
            cryo.Interact(null);
            yield return new WaitForSeconds(.28f);
            Assert.AreNotEqual(rest, motor.localPosition);
            Assert.Greater(Quaternion.Angle(Quaternion.identity, fan.localRotation), .1f);
            Assert.Greater(Quaternion.Angle(Quaternion.identity, beacon.localRotation), .1f);
            Assert.Greater(bubbles.localPosition.y, height);
            Tick(4);
            Assert.IsFalse(target.IsTargetable);
            Assert.AreEqual(0, target.ApplyDamage(new DamageInfo { Amount = 10 }));
        }

        private void WriteSnapshot(FastBufferWriter writer) =>
            typeof(ObjectiveDirector).GetMethod("WriteState", Private).Invoke(_director, new object[] { writer, 999ul });

        private void ReadSnapshot(FastBufferWriter writer)
        {
            using var reader = new FastBufferReader(writer, Allocator.Temp);
            typeof(ObjectiveDirector).GetMethod("OnState", Private).Invoke(_director, new object[] { 0ul, reader });
        }

        [Test]
        public void HostSnapshotsDeliverProgressAndFinalPoseWithoutReplayingOldPickups()
        {
            var terminal = Spawn(_tracker.Add(ObjectiveKind.RetrieveDataCore, 1, false, 0), ObjectivePropKind.DataTerminal);
            var sample = Spawn(_tracker.Add(ObjectiveKind.RecoverSamples, 2, false, 0), ObjectivePropKind.SampleCase);
            var card = Spawn(_tracker.Add(ObjectiveKind.Keycard, 2, false, 0), ObjectivePropKind.Keycard);
            sample.Interact(null);
            terminal.Interact(null);
            Tick(2f);
            using var half = new FastBufferWriter(1024, Allocator.Temp);
            WriteSnapshot(half);
            Tick(2f);
            card.Interact(null);
            using var complete = new FastBufferWriter(1024, Allocator.Temp);
            WriteSnapshot(complete);

            Object.DestroyImmediate(_director.gameObject);
            _director = PlayModeTestUtil.Track(new GameObject("Replica")).AddComponent<ObjectiveDirector>();
            _props = Field<Dictionary<ushort, ObjectiveProp>>("_props");
            ReadSnapshot(half);
            var bar = Part(_props[1], "Download");
            Assert.AreEqual(.5f, bar.localScale.x, 1f / 255f);
            Assert.IsFalse(_props[2].gameObject.activeSelf);
            Assert.IsTrue(_props[3].CanInteract(null));
            ReadSnapshot(complete);
            Assert.IsTrue(_props[1].Done);
            Assert.AreEqual(1f, bar.localScale.x);
            Assert.IsTrue(_props[3].Done);
            Assert.IsTrue(_props[3].gameObject.activeSelf, "A new pickup should still be animating");
            Assert.IsTrue(_director.HasKeycard);
        }

        [UnityTest]
        public IEnumerator NestPulsesOnItsHurtboxAndDiesOnce()
        {
            var nest = ObjectiveNest.Create(200, 1, Vector3.zero, 100, _director.transform);
            Assert.IsNotNull(nest.GetComponentInChildren<Hurtbox>());
            int kills = 0;
            nest.Destroyed += _ => kills++;
            yield return new WaitForSeconds(.1f);
            float a = Part(nest, "Pustule0").localScale.x;
            float b = Part(nest, "Pustule1").localScale.x;
            Assert.IsTrue(Mathf.Abs(a-1) > .01f || Mathf.Abs(b-1) > .01f);
            for (int i = 2; i < 7; i++) Part(nest, "Pustule" + i);
            nest.ApplyDamage(new DamageInfo { Amount = 100 });
            nest.ApplyDamage(new DamageInfo { Amount = 100 });
            Assert.AreEqual(1, kills);
            Assert.IsFalse(nest.gameObject.activeSelf);
        }
    }
}
