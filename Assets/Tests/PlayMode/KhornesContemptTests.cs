using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Anathema.Abilities;
using Anathema.Abilities.KhorneBerserker;
using Anathema.Combat;
using Anathema.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Anathema.Tests
{
    // The Berserker's Khorne's Contempt (offline path), on his real prefab: it once had code, stats, icon and tooltip
    // but was missing from the prefab, so R did nothing.
    public class KhornesContemptTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        readonly List<GameObject> spawned = new List<GameObject>();
        Health berserker;
        KhornesContempt contempt;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            berserker = SpawnBerserker(Vector3.zero);
            contempt = berserker.GetComponent<KhornesContempt>();
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in spawned) if (go != null) Object.DestroyImmediate(go);
            spawned.Clear();
        }

        Health SpawnBerserker(Vector3 position)
        {
            var go = Object.Instantiate(Resources.Load<GameObject>("Net/Player_KhorneBerserker"), position, Quaternion.identity);
            spawned.Add(go);
            return go.GetComponent<Health>();
        }

        Health PlaceVictim(Vector3 offset)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            spawned.Add(go);
            go.transform.position = berserker.transform.position + offset + Vector3.up;
            var health = go.AddComponent<Health>();
            health.Configure(500f, 2);
            Physics.SyncTransforms();
            return health;
        }

        // The roar itself, wind-up skipped, aimed straight ahead.
        void Roar()
        {
            typeof(MouseAim).GetProperty("AimDirection").SetValue(berserker.GetComponent<MouseAim>(), Vector3.forward);
            typeof(KhornesContempt).GetMethod("Activate", Any).Invoke(contempt, null);
        }

        [Test]
        public void IsOnThePrefab_AfterTheOtherAbilities()
        {
            Assert.IsNotNull(contempt);
            Ability[] abilities = berserker.GetComponents<Ability>();
            Assert.AreSame(contempt, abilities[abilities.Length - 1]);
        }

        [Test]
        public void Roar_DamagesSilencesAndGivesEnergy()
        {
            Health victim = PlaceVictim(Vector3.forward * 3f);
            float energy = berserker.GetComponent<Energy>().Current;
            Roar();
            Assert.AreEqual(494f, victim.Current, 0.01f);
            Assert.IsTrue(Silenced.IsSilenced(victim.gameObject));
            Assert.AreEqual(energy + 8f, berserker.GetComponent<Energy>().Current, 0.01f);
        }

        [Test]
        public void Roar_MissesOutsideTheCone()
        {
            Health behind = PlaceVictim(Vector3.back * 3f);
            Health far = PlaceVictim(Vector3.forward * 9f);
            Roar();
            Assert.AreEqual(500f, behind.Current, 0.01f);
            Assert.AreEqual(500f, far.Current, 0.01f);
            Assert.IsFalse(Silenced.IsSilenced(behind.gameObject));
        }

        [UnityTest]
        public IEnumerator Roar_CutsOffACast()
        {
            Health enemy = SpawnBerserker(Vector3.forward * 3f);
            yield return null;
            enemy.Configure(500f, 2);
            Physics.SyncTransforms();
            var cast = enemy.GetComponent<KhornesContempt>();
            cast.ReplayActivate();
            Assert.IsTrue(cast.IsWindingUp);
            Roar();
            Assert.IsFalse(cast.IsWindingUp);
        }

        [Test]
        public void CancelledWindup_RefundsTheCooldown()
        {
            Health victim = PlaceVictim(Vector3.forward * 3f);
            typeof(Ability).GetMethod("StartCooldown", Any).Invoke(contempt, null);
            contempt.ReplayActivate();
            Assert.Greater(contempt.CooldownRemaining, 10f);
            contempt.ReplayCancel();
            Assert.IsFalse(contempt.IsWindingUp);
            Assert.AreEqual(0f, contempt.CooldownRemaining);
            Assert.AreEqual(500f, victim.Current, 0.01f);
        }
    }
}
