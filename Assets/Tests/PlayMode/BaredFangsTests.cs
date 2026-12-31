using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Anathema.Abilities;
using Anathema.Abilities.Varkesh;
using Anathema.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Anathema.Tests
{
    // Varkesh's counter (offline path), on his real prefab.
    public class BaredFangsTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        readonly List<GameObject> spawned = new List<GameObject>();
        Health nob;
        Health foe;
        BaredFangs guard;
        FangRake claw;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            var go = Object.Instantiate(Resources.Load<GameObject>("Net/Player_Varkesh"));
            spawned.Add(go);
            nob = go.GetComponent<Health>();
            guard = go.GetComponent<BaredFangs>();
            claw = go.GetComponent<FangRake>();
            var other = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            spawned.Add(other);
            foe = other.AddComponent<Health>();
            foe.Configure(500f, 2);
            foe.transform.position = go.transform.position + Vector3.forward * 2f;
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in spawned) if (go != null) Object.DestroyImmediate(go);
            spawned.Clear();
        }

        void Raise() => typeof(BaredFangs).GetMethod("Activate", Any).Invoke(guard, null);

        bool Hit(Hit hit)
        {
            bool result = false;
            nob.Strike(hit, foe.gameObject, landed => result = landed);
            return result;
        }

        [Test]
        public void SpaceIsTheCounter_AndRIsTheSprint()
        {
            string[] keys = nob.GetComponents<Ability>().Where(a => a.ShownOnBar).Select(a => a.KeyLabel).ToArray();
            CollectionAssert.AreEqual(new[] { "LMB", "RMB", "Space", "Q", "E", "R", "F" }, keys);
            Assert.AreEqual("R", nob.GetComponent<HuntingRush>().KeyLabel);
        }

        [Test]
        public void CaughtMeleeHit_IsNegated_ChargesTheClaw_AndSnares()
        {
            float before = nob.Current;
            Raise();
            Assert.IsFalse(Hit(Anathema.Combat.Hit.Direct(30f).WithStun(1f)));
            Assert.AreEqual(before, nob.Current, 0.01f);
            Assert.IsFalse(Stunned.IsStunned(nob.gameObject));
            Assert.IsFalse(guard.IsGuarding);
            Assert.IsTrue(claw.Charged);
            Assert.Less(Slowed.Multiplier(foe.gameObject), 0.1f);
        }

        [Test]
        public void CaughtHit_ReadiesTheVolley()
        {
            var volley = nob.GetComponent<CinderVolley>();
            typeof(Ability).GetMethod("SetCooldownRemaining", Any).Invoke(volley, new object[] { 5f });
            Assert.Greater(volley.CooldownRemaining, 4f);
            Raise();
            Hit(Anathema.Combat.Hit.Direct(30f));
            Assert.AreEqual(0f, volley.CooldownRemaining);
        }

        [Test]
        public void CaughtRangedHit_DoesNotSnareTheShooter()
        {
            foe.transform.position = nob.transform.position + Vector3.forward * 9f;
            Raise();
            Assert.IsFalse(Hit(Anathema.Combat.Hit.Direct(30f)));
            Assert.IsTrue(claw.Charged);
            Assert.AreEqual(1f, Slowed.Multiplier(foe.gameObject));
        }

        [Test]
        public void OnlyTheFirstHitIsCaught()
        {
            Raise();
            Hit(Anathema.Combat.Hit.Direct(10f));
            Assert.IsTrue(Hit(Anathema.Combat.Hit.Direct(10f)));
        }

        [UnityTest]
        public IEnumerator GuardThatCatchesNothing_GivesNothing()
        {
            Raise();
            Assert.IsTrue(guard.IsGuarding);
            yield return new WaitForSeconds(1.4f);
            Assert.IsFalse(guard.IsGuarding);
            Assert.IsFalse(claw.Charged);
        }
    }
}
