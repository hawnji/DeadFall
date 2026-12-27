using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Deadfall.Combat;
using Deadfall.Encounters;
using Deadfall.Enemies;
using Deadfall.Game;
using Deadfall.Net;
using Deadfall.Player;
using Deadfall.Rules.Combat;
using Deadfall.Rules.Encounters;
using Deadfall.Rules.World;
using Deadfall.World;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace Deadfall.Tests.PlayMode
{
    public class CoopRegressionTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private readonly List<Member> _members = new List<Member>();
        private class Member : ISquadMember
        {
            public ulong ClientId { get; set; }
            public bool IsLocalMember => ClientId == 0;
            public LifeState Life { get; set; }
            public float BleedOut01 => 0;
            public float Health01 => Life == LifeState.Alive ? 1 : 0;
            public bool Disconnected { get; set; }
            public Transform Body { get; set; }
            public Vector3 Eye => Body.position;
        }

        [TearDown]
        public void Cleanup()
        {
            foreach (var m in _members) SquadMembers.Unregister(m);
            _members.Clear();
            PlayerNames.Clear();
            PlayModeTestUtil.Cleanup();
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void MapMessageCorrectsDriftAndPreservesStationOrder(int site)
        {
            var root = PlayModeTestUtil.Track(new GameObject("Station test"));
            var session = root.AddComponent<MapSession>();
            var ammo = root.AddComponent<AmmoStationDirector>();
            var perks = root.AddComponent<PerkMachineDirector>();
            var map = session.Build(EnvironmentCatalog.Encode(17, site));
            perks.EnsureBuilt(map);
            Assert.IsNotEmpty(ammo.Stations);
            Assert.IsNotEmpty(perks.Machines);
            Transform[] Fixtures() => ammo.Stations.Select(x => x.transform)
                .Concat(perks.Machines.Select(x => x.transform))
                .Concat(new[] { perks.Forge.transform, perks.Bench.transform }).ToArray();
            var expected = Fixtures().Select(t => new Pose(t.position, t.rotation)).ToArray();
            var kinds = perks.Machines.Select(m => m.Perk).ToArray();
            using var w = new FastBufferWriter(512, Allocator.Temp);
            w.WriteValueSafe(session.Seed);
            w.WriteValueSafe((byte)1);
            w.WriteValueSafe((byte)0);
            typeof(MapSession).Assembly.GetType("Deadfall.Game.StationLayout")
                .GetMethod("Write", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { w, map });
            foreach (var t in Fixtures()) t.position += Vector3.right * 15;
            var network = SessionService.Instance;
            var role = typeof(SessionService).GetProperty("Role");
            var previous = network.Role;
            try
            {
                role.SetValue(network, SessionRole.Client);
                using var r = new FastBufferReader(w, Allocator.Temp);
                typeof(MapSession).GetMethod("OnMapMessage", Private).Invoke(session, new object[] { 0UL, r });
                perks.EnsureBuilt(map);
                CollectionAssert.AreEqual(kinds, perks.Machines.Select(m => m.Perk));
                var actual = Fixtures();
                Assert.AreEqual(expected.Length, actual.Length);
                for (int i = 0; i < expected.Length; i++)
                {
                    Assert.Less(Vector3.Distance(expected[i].position, actual[i].position), .001f);
                    Assert.Less(Quaternion.Angle(expected[i].rotation, actual[i].rotation), .1f);
                }
            }
            finally { role.SetValue(network, previous); }
        }

        [TestCase(0)]
        [TestCase(3)]
        public void LastStandingMemberDrivesSpawnsAndPoolDoesNotKeepOldCloset(int standing)
        {
            var root = PlayModeTestUtil.Track(new GameObject("Squad test"));
            var manager = root.AddComponent<EnemyManager>();
            var session = root.AddComponent<MapSession>();
            var map = session.Build(9367487225053843668UL);
            var spawn = map.EnemySpawns[0];
            for (int i = 0; i < 4; i++)
            {
                var member = new Member { ClientId = (ulong)i, Body = root.transform,
                    Life = i == standing ? LifeState.Alive : LifeState.Downed };
                SquadMembers.Register(member);
                _members.Add(member);
            }
            var director = new SpawnDirector(new[] { PrototypeEnemies.Husk });
            director.AddPoint(spawn.Position, 0, true, map.Breaches[spawn.Breach]);
            var plan = new SurgePlan { Surge = 10, Concurrency = 1, HealthScale = 1 };
            plan.Spawns.Add(PrototypeEnemies.Husk.ContentId);
            director.Begin(plan, 17, 0);
            director.Tick(1);
            Assert.AreEqual(1, director.Alive);
            manager.DespawnAll();
            director.Tick(2);
            Assert.Zero(director.Remaining);
            var reused = manager.Spawn(PrototypeEnemies.Husk, spawn.Position, 0);
            Assert.NotNull(reused);
            Assert.IsNull(typeof(Enemy).GetField("_closet", Private).GetValue(reused));
            SquadMembers.Count(out int alive, out int down, out _);
            Assert.IsFalse(DownedRules.SquadWiped(alive, down, 0));
            _members[standing].Disconnected = true;
            SquadMembers.Count(out alive, out down, out _);
            Assert.IsTrue(DownedRules.SquadWiped(alive, down, 0));
        }

        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator FinalFiveAcrossClosedSectorsReturnToWalkablePaths()
        {
            var root = PlayModeTestUtil.Track(new GameObject("Harrow Line"));
            var manager = root.AddComponent<EnemyManager>();
            var session = root.AddComponent<MapSession>();
            var map = session.Build(9295429632185992094UL);
            // Closed doors and barricades carve the baked NavMesh asynchronously.
            yield return null;
            yield return null;
            yield return null;
            var survivor = PlayModeTestUtil.Track(new GameObject("Survivor"));
            survivor.transform.position = session.PlayerSpawn(0);
            var member = new Member { Life = LifeState.Alive, Body = survivor.transform };
            SquadMembers.Register(member);
            _members.Add(member);
            Assert.IsTrue(NavMesh.SamplePosition(member.Body.position, out var floor, 2, NavMesh.AllAreas));
            var path = new NavMeshPath();
            bool Reachable(Vector3 p) => NavMesh.CalculatePath(p, floor.position, NavMesh.AllAreas, path)
                && path.status == NavMeshPathStatus.PathComplete;
            var director = new SpawnDirector(new[] { PrototypeEnemies.Husk });
            var plan = new SurgePlan { Surge = 1, Concurrency = 5, HealthScale = 1 };
            foreach (var point in map.EnemySpawns)
            {
                if (!NavMesh.SamplePosition(point.Position, out var hit, 1, NavMesh.AllAreas) || Reachable(hit.position)) continue;
                director.AddPoint(point.Position, 0, true, map.Breaches[point.Breach]);
                plan.Spawns.Add(PrototypeEnemies.Husk.ContentId);
                if (plan.Spawns.Count == 5) break;
            }
            Assert.AreEqual(5, plan.Spawns.Count);
            director.Begin(plan, 17, 0);
            for (int t = 0; t < 8; t++) director.Tick(t);
            Assert.AreEqual(5, director.Alive);
            director.Tick(21);
            var enemies = manager.GetComponentsInChildren<Enemy>();
            Assert.AreEqual(5, enemies.Length);
            foreach (var enemy in enemies) Assert.IsTrue(Reachable(enemy.transform.position));
        }

        [Test]
        public void RemotePurchasesCheckDistanceAndChargeOnlyTheBuyer()
        {
            var root = PlayModeTestUtil.Track(new GameObject("Shop"));
            root.AddComponent<EnemyManager>(); // WaveManager otherwise creates a persistent singleton.
            var waves = root.AddComponent<WaveManager>();
            var squad = root.AddComponent<SquadLife>();
            root.AddComponent<RunEconomy>();
            var ammo = root.AddComponent<AmmoStationDirector>();
            var perks = root.AddComponent<PerkMachineDirector>();
            var map = root.AddComponent<MapSession>().Build(17);
            perks.EnsureBuilt(map);
            var buyer = PlayModeTestUtil.Track(new GameObject("Buyer"));
            buyer.AddComponent<PlayerIdentity>().SetRemote(3);
            Assert.IsTrue(waves.StartRun(17));
            waves.AwardCredits(3, 100000, "test");
            int host = waves.LocalCredits;
            void Check(Transform station, System.Action buy)
            {
                var motion = station.GetComponent<StationMotion>();
                Assert.IsFalse(motion.Cycling);
                int before = waves.CreditsOf(3);
                buyer.transform.position = station.position + Vector3.right * 10;
                buy();
                Assert.AreEqual(before, waves.CreditsOf(3));
                Assert.IsFalse(motion.Cycling, "Rejected purchase should leave the machine idle");
                buyer.transform.position = station.position + Vector3.forward;
                buy();
                Assert.IsTrue(motion.Cycling, station.name);
                Assert.Less(waves.CreditsOf(3), before, station.name);
                Assert.AreEqual(host, waves.LocalCredits);
            }
            var gun = WeaponCatalog.KestrelPdw;
            var mods = WeaponMods.Standard();
            var optic = AttachmentFit.For(gun.ContentId, gun.Category, AttachmentSlot.Optic).First();
            var next = ModBenchRules.Build(mods, new[] { optic }, gun.ContentId, gun.Category);
            Check(perks.Bench.transform, () => typeof(PerkMachineDirector).GetMethod("HandleModBuild", Private)
                .Invoke(perks, new object[] { 3UL, gun, mods, next }));
            Check(perks.Forge.transform, () => typeof(PerkMachineDirector).GetMethod("HandleForge", Private)
                .Invoke(perks, new object[] { 3UL, gun, mods }));
            foreach (var perk in perks.Machines)
                Check(perk.transform, () => typeof(PerkMachineDirector).GetMethod("HandleBuy", Private)
                    .Invoke(perks, new object[] { 3UL, perk.Index }));
            Check(ammo.Stations[0].transform, () => typeof(AmmoStationDirector).GetMethod("HandleUse", Private)
                .Invoke(ammo, new object[] { 3UL, 0 }));
            int kits = squad.Kits;
            Check(ammo.Stations[0].GetComponentInChildren<SyringeDispenser>().transform,
                () => typeof(AmmoStationDirector).GetMethod("HandleSyringe", Private).Invoke(ammo, new object[] { 3UL, 0 }));
            Assert.AreEqual(kits + 1, squad.Kits);
        }

        [Test]
        public void ClientReceivesBenchRefitAndHostCallsign()
        {
            var root = PlayModeTestUtil.Track(new GameObject("Client"));
            var economy = root.AddComponent<RunEconomy>();
            root.AddComponent<PlayerIdentity>();
            var weapons = root.AddComponent<PlayerWeapons>();
            var def = WeaponCatalog.KestrelPdw;
            weapons.ResetLoadout(new[] { new PlayerWeapons.LoadoutEntry(def) });
            var optic = AttachmentFit.For(def.ContentId, def.Category, AttachmentSlot.Optic).First();
            var bytes = ModBenchRules.Build(WeaponMods.Standard(), new[] { optic }, def.ContentId, def.Category).Encode();
            using var w = new FastBufferWriter(32 + bytes.Length, Allocator.Temp);
            w.WriteValueSafe((byte)5);
            w.WriteValueSafe((byte)WeaponCatalog.IndexOf(def));
            w.WriteValueSafe((byte)bytes.Length);
            foreach (var b in bytes) w.WriteValueSafe(b);
            var network = SessionService.Instance;
            var role = typeof(SessionService).GetProperty("Role");
            var previous = network.Role;
            try
            {
                role.SetValue(network, SessionRole.Client);
                using var r = new FastBufferReader(w, Allocator.Temp);
                typeof(RunEconomy).GetMethod("OnGrant", Private).Invoke(economy, new object[] { 0UL, r });
                CollectionAssert.Contains(weapons.ModsAt(0).Attachments, optic);
                using var name = new FastBufferWriter(32, Allocator.Temp);
                name.WriteValueSafe(0UL);
                name.WriteValueSafe((byte)3);
                foreach (char c in "Ace") name.WriteValueSafe((ushort)c);
                using var reader = new FastBufferReader(name, Allocator.Temp);
                PlayerNames.Receive(network, 2, reader);
                Assert.AreEqual("Player 0", PlayerNames.For(0));
                PlayerNames.Receive(network, 0, reader);
                Assert.AreEqual("Ace", PlayerNames.For(0));
            }
            finally { role.SetValue(network, previous); }
        }

        [Test]
        public void MercyValeBreachReportsMissionFailureWithLivingSquad()
        {
            var root = PlayModeTestUtil.Track(new GameObject("Mercy Vale"));
            root.AddComponent<EnemyManager>();
            var waves = root.AddComponent<WaveManager>();
            var session = root.AddComponent<MapSession>();
            session.Build(9367487225053843668UL);
            var director = root.AddComponent<ObjectiveDirector>();
            var update = typeof(ObjectiveDirector).GetMethod("Update", Private);
            update.Invoke(director, null);
            var member = new Member { Life = LifeState.Alive, Body = root.transform };
            SquadMembers.Register(member);
            _members.Add(member);
            Assert.IsTrue(director.StartOperation());
            var container = Object.FindFirstObjectByType<CryoContainerTarget>();
            Assert.NotNull(container);
            Assert.IsTrue(waves.IsRunning);
            container.ApplyDamage(new DamageInfo { Amount = 10000 });
            update.Invoke(director, null);
            Assert.AreEqual(RunPhase.Failed, waves.Phase);
            Assert.AreEqual("An unsealed cryo container was destroyed", waves.FailureReason);
            Assert.AreEqual(LifeState.Alive, member.Life);
        }

        [Test]
        public void QueueStallRegroupsWithoutSkippingTheRemainingSpawns()
        {
            var run = new SurgeRun(new SurgeRunSettings { FirstLullSeconds = 0 });
            run.Start(0);
            var input = new SurgeRunInput { AnyPlayerAlive = true, AllReady = true };
            run.Tick(input);
            input.Alive = 5;
            input.Now = 16;
            Assert.AreEqual(SurgeRunEvents.None, run.Tick(input));
            run.NotifyKill(16);
            input.Alive--;
            input.QueueBlocked = true;
            input.Now = 30.99;
            Assert.AreEqual(SurgeRunEvents.None, run.Tick(input));
            input.Now = 31;
            Assert.AreEqual(SurgeRunEvents.RegroupStragglers, run.Tick(input));
            input.Now = 45.99;
            Assert.AreEqual(SurgeRunEvents.None, run.Tick(input));
            input.Now = 46;
            Assert.AreEqual(SurgeRunEvents.RegroupStragglers, run.Tick(input));
            input.AllSpawned = true;
            input.Now = 85.99;
            Assert.AreEqual(SurgeRunEvents.None, run.Tick(input));
            input.Now = 86;
            Assert.AreEqual(SurgeRunEvents.CullStragglers, run.Tick(input));
        }

        [Test]
        public void DisplayNamesAreBoundedAndCannotInjectRichText()
        {
            Assert.AreEqual("Ace", PlayerNames.Clean("  A<c>e\n"));
            Assert.AreEqual("", PlayerNames.Clean("\t <> "));
            Assert.AreEqual(PlayerNames.Limit, PlayerNames.Clean(new string('a', 50)).Length);
        }
    }
}
