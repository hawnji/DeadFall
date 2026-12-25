using System.Collections.Generic;
using System.Linq;
using Deadfall.Combat;
using Deadfall.Enemies;
using Deadfall.Rules.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;

namespace Deadfall.Tests.PlayMode
{
    public class ZombieIntegrationTests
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

        private sealed class Victim : ICombatTarget, IDamageable
        {
            public Transform TargetTransform { get; set; }
            public bool IsTargetable => true;
            public bool IsAlive => true;
            public float DamageReduction => 0;
            public IDamageable Damageable => this;
            public System.Action OnHit;
            public int Hits;
            public float ApplyDamage(in DamageInfo info)
            {
                Assert.Greater(info.Amount, 0);
                Hits++;
                OnHit?.Invoke();
                return info.Amount;
            }
        }

        [TestCase("enemy.goliath", "zm_goliath", 30)]
        [TestCase("enemy.pyre", "zm_bloated", 21)]
        [TestCase("enemy.retcher", "zm_spitter", 15)]
        [TestCase("enemy.alpha", "zm_alpha", 15)]
        [TestCase("enemy.specimen_zero", "zm_specimen", 21)]
        [TestCase("enemy.orderly", "zm_orderly", 18)]
        [TestCase("enemy.creeper", "zm_crawler", 6)]
        [TestCase("enemy.broodmother", "zm_brood", 24)]
        [TestCase("enemy.retcher", "zm_spitter", 24, true)]
        [TestCase("enemy.broodmother", "zm_brood", 27, true)]
        [TestCase("enemy.specimen_zero", "zm_specimen", 30, true)]
        public void CombatUsesAuthoredFrame(string id, string model, int frame, bool ranged = false)
        {
            var manager = PlayModeTestUtil.Track(new GameObject("Combat test")).AddComponent<EnemyManager>();
            var def = PrototypeEnemies.All.Single(d => d.ContentId == id);
            var enemy = manager.Spawn(def, Vector3.zero, 0f);
            var rig = enemy.GetComponentInChildren<ZombieAnimator>();
            Assert.IsNotNull(rig, model);
            var skin = rig.GetComponentInChildren<SkinnedMeshRenderer>();
            Assert.AreSame(Resources.Load<Texture2D>("Textures/Models/" + model + "_albedo"), skin.sharedMaterial.mainTexture);
            Assert.IsNotNull(skin.sharedMaterial.mainTexture);
            var marker = rig.GetComponentsInChildren<Transform>().Single(t => t.name == "HeadMarker");
            Assert.AreSame(marker.parent, enemy.GetComponentsInChildren<Hurtbox>().Single(h => h.Zone == HitZone.Head).transform.parent);
            Assert.That(marker.position.y, Is.InRange(def.Height * .36f, def.Height * 1.07f), "Head height");
            var clips = Resources.LoadAll<AnimationClip>("Models/" + model)
                .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => ZombieAnimator.ClipKey(c.name));
            foreach (var key in new[] { "Idle", "Walk", "Run", "Attack", "Hit", "Convulse", "Death" })
                Assert.IsTrue(clips.ContainsKey(key), key);
            if (id == "enemy.orderly" || id == "enemy.specimen_zero") Assert.IsTrue(clips.ContainsKey("Charge"));
            if (id == "enemy.creeper" || id == "enemy.broodmother")
                Assert.AreEqual(id == "enemy.creeper" ? 4 : 6, skin.bones.Count(b => b.name.StartsWith("Claw")));
            var victim = new Victim { TargetTransform = PlayModeTestUtil.Track(new GameObject("Victim")).transform };
            victim.TargetTransform.position = Vector3.forward * (ranged ? 4.5f : 1f);
            Quaternion[] pose = null;
            int releases = 0;
            AcidGlob glob = null;
            float flight = 0;
            void Capture() => pose = skin.bones.Select(b => b.localRotation).ToArray();
            void Effect(EnemyFxKind kind, Vector3 from, Vector3 to, float radius, float seconds)
            {
                if (kind != EnemyFxKind.Glob) return;
                var mouth = rig.GetComponentsInChildren<Transform>().Single(t => t.name == "MouthMarker");
                Assert.Less(Vector3.Distance(from, mouth.position), .001f);
                flight = seconds;
                glob = Object.FindObjectsByType<AcidGlob>(FindObjectsSortMode.None)
                    .First(g => Vector3.Distance(g.transform.position, from) < .001f);
                releases++;
                Capture();
            }
            victim.OnHit = Capture;
            CombatTargets.Register(victim);
            EnemyAttacks.FxPlayed += Effect;
            try
            {
                var tick = typeof(Enemy).GetMethod("Tick", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                double start = Time.timeAsDouble + 60;
                void Step(double t) => tick.Invoke(enemy, new object[] { start + t, 1f / 60, true });
                if (ranged && id == "enemy.specimen_zero")
                {
                    // Specimen Zero unlocks its ranged attack after the exposed-core roar.
                    enemy.ApplyDamage(new DamageInfo { Amount = enemy.MaxHealth * .85f });
                    Step(-3);
                    Assert.AreEqual(EnemyState.Stagger, enemy.State);
                    Step(-1);
                }
                Step(0);
                Assert.AreEqual(ranged ? EnemyState.RangedWindup : def.Stats.CanExplode ? EnemyState.ExplodeWindup : EnemyState.AttackWindup, enemy.State);
                double duration = ranged ? def.Stats.RangedWindupSeconds : def.Stats.CanExplode ? def.Stats.ExplodeWindupSeconds : def.Stats.AttackWindupSeconds;
                for (int n = 1; n <= 30; n++) Step(duration * n / 31);
                Assert.IsNull(pose, "Early damage or release");
                Step(duration + .001);
                Assert.IsNotNull(pose, "No damage or release");
                Assert.AreEqual(ranged ? 1 : 0, releases);
                Assert.AreEqual(ranged ? 0 : 1, victim.Hits);
                var clip = clips[ranged ? "Spit" : "Attack"];
                clip.SampleAnimation(rig.gameObject, frame / 30f);
                for (int n = 0; n < pose.Length; n++)
                    Assert.Less(Quaternion.Angle(pose[n], skin.bones[n].localRotation), 1f, skin.bones[n].name);
                Step(duration + .025);
                Assert.AreEqual(ranged ? 1 : 0, releases);
                Assert.AreEqual(ranged ? 0 : 1, victim.Hits);
                if (ranged)
                {
                    // Fast-forward the real projectile to landing, without waiting on wall time.
                    var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                    typeof(AcidGlob).GetField("_age", flags).SetValue(glob, flight);
                    typeof(AcidGlob).GetMethod("Update", flags).Invoke(glob, null);
                    Assert.AreEqual(1, victim.Hits);
                }
                manager.MirrorMode = true;
                var mirror = manager.SpawnMirror(def, 1, Vector3.zero, 0);
                Assert.AreSame(enemy, mirror);
                Assert.AreSame(rig, mirror.GetComponentInChildren<ZombieAnimator>());
                var joint = skin.bones.First(b => b.name == "UpperLeg.R" || b.name == "Coxa0.R");
                var initial = joint.localRotation;
                float angle = 0;
                for (int i = 0; i < 60; i++)
                {
                    Vector3 pos = Vector3.forward * (i * .09f);
                    rig.Tick(pos, EnemyState.Chase, 0, true, i / 30f, 1f / 30, pos);
                    angle = Mathf.Max(angle, Quaternion.Angle(initial, joint.localRotation));
                }
                Assert.Greater(angle, 3f, "Locomotion after respawn");
            }
            finally
            {
                CombatTargets.Unregister(victim);
                EnemyAttacks.FxPlayed -= Effect;
                EnemyAttacks.ClearAll();
            }
        }

        [TestCase("enemy.goliath")]
        [TestCase("enemy.orderly")]
        [TestCase("enemy.specimen_zero")]
        public void ChargeOnlyHurtsOnContact(string id)
        {
            var manager = PlayModeTestUtil.Track(new GameObject("Charge test")).AddComponent<EnemyManager>();
            var def = PrototypeEnemies.All.Single(d => d.ContentId == id);
            var enemy = manager.Spawn(def, Vector3.zero, 0f);
            var victim = new Victim { TargetTransform = PlayModeTestUtil.Track(new GameObject("Victim")).transform };
            victim.TargetTransform.position = Vector3.forward * 8;
            CombatTargets.Register(victim);
            try
            {
                var tick = typeof(Enemy).GetMethod("Tick", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                double start = Time.timeAsDouble + 60;
                void Step(double t) => tick.Invoke(enemy, new object[] { start + t, 1f / 60, true });
                if (id == "enemy.specimen_zero")
                {
                    enemy.ApplyDamage(new DamageInfo { Amount = enemy.MaxHealth * .5f });
                    Step(-3);
                    Step(-1);
                }
                Step(0);
                Assert.AreEqual(EnemyState.ChargeWindup, enemy.State);
                double duration = def.Stats.ChargeWindupSeconds;
                Step(duration + .001);
                Assert.AreEqual(EnemyState.Charge, enemy.State);
                Assert.AreEqual(0, victim.Hits);
                victim.TargetTransform.position = Vector3.forward;
                Step(duration + .07);
                Assert.AreEqual(1, victim.Hits);
                Assert.AreEqual(EnemyState.AttackRecover, enemy.State);
                Step(duration + .12);
                Assert.AreEqual(1, victim.Hits);
            }
            finally { CombatTargets.Unregister(victim); }
        }

        [TestCase("enemy.husk", "zm_standard")]
        [TestCase("enemy.bolter", "zm_lean")]
        [TestCase("enemy.stalker", "zm_stalker")]
        [TestCase("enemy.bulwark", "zm_plated")]
        public void AnimatedEnemySurvivesPoolAndMirrorSpawn(string id, string model)
        {
            var manager = PlayModeTestUtil.Track(new GameObject("Enemy test")).AddComponent<EnemyManager>();
            var def = PrototypeEnemies.All.Single(d => d.ContentId == id);
            var enemy = manager.Spawn(def, Vector3.zero, 0f);
            Assert.IsNotNull(enemy);
            var rig = enemy.GetComponentInChildren<ZombieAnimator>();
            Assert.IsNotNull(rig, "Fell back to a static model");
            var skin = rig.GetComponentInChildren<SkinnedMeshRenderer>();
            Assert.IsTrue(skin.enabled);
            var albedo = Resources.Load<Texture2D>("Textures/Models/" + model + "_albedo");
            Assert.IsNotNull(albedo);
            Assert.AreSame(albedo, skin.sharedMaterial.mainTexture);
            Assert.IsNotNull(Resources.Load<Texture2D>("Textures/Models/" + model + "_normal"));
            var clips = Resources.LoadAll<AnimationClip>("Models/" + model)
                .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => ZombieAnimator.ClipKey(c.name));
            CollectionAssert.AreEquivalent(new[] { "Idle", "Walk", "Run", "Attack", "Hit", "Spit", "Convulse", "Death" }, clips.Keys);
            var marker = rig.GetComponentsInChildren<Transform>().Single(t => t.name == "HeadMarker");
            var head = enemy.GetComponentsInChildren<Hurtbox>().Single(h => h.Zone == HitZone.Head);
            Assert.AreSame(marker.parent, head.transform.parent);
            var joints = new[] { "Clavicle.L", "Clavicle.R", "Jaw", "Hand.L", "Hand.R" }
                .Select(n => skin.bones.Single(b => b.name == n)).ToArray();
            var initial = joints.Select(t => t.localRotation).ToArray();
            Vector3 pos = Vector3.zero;
            float time = 0;
            void Advance(EnemyState state, float speed = 0, bool alive = true)
            {
                const float dt = 1f / 30;
                for (int i = 1; i <= 30; i++)
                {
                    time += dt;
                    pos += Vector3.forward * (dt * speed);
                    rig.Tick(pos, state, i * dt, alive, time, dt, pos);
                    Assert.Less(Vector3.Distance(head.transform.position, marker.position), .001f);
                }
            }

            Advance(EnemyState.Chase, 1);
            Advance(EnemyState.Chase, 5);
            Advance(EnemyState.AttackWindup);
            var contact = joints.Select(t => t.localRotation).ToArray();
            clips["Attack"].SampleAnimation(rig.gameObject, 11f / 30);
            for (int i = 0; i < joints.Length; i++)
            {
                Assert.Greater(Quaternion.Angle(initial[i], contact[i]), .1f, joints[i].name);
                Assert.Less(Quaternion.Angle(contact[i], joints[i].localRotation), 1f, joints[i].name);
            }
            Advance(EnemyState.AttackRecover);
            Advance(EnemyState.Stagger);
            Advance(EnemyState.RangedWindup);
            Advance(EnemyState.RangedRecover);
            Advance(EnemyState.ExplodeWindup);
            Advance(EnemyState.Idle, alive: false);
            Advance(EnemyState.Idle, alive: false);
            Assert.Less(head.transform.position.y, def.Height * .4f);
            manager.MirrorMode = true;
            var mirror = manager.SpawnMirror(def, 1, Vector3.zero, 0);
            Assert.AreSame(enemy, mirror);
            Assert.AreSame(rig, mirror.GetComponentInChildren<ZombieAnimator>());
            Assert.Greater(head.transform.position.y, def.Height * .55f);
        }
    }
}
