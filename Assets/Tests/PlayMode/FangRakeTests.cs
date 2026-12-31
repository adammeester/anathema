using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Anathema.Abilities.Varkesh;
using Anathema.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Anathema.Tests
{
    // Varkesh's charged Rend (offline path), on his real prefab so the model, the stats file and the components are
    // the ones the game uses.
    public class FangRakeTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        readonly List<GameObject> spawned = new List<GameObject>();
        FangRake claw;
        Health nob;
        Health victim;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            var go = Object.Instantiate(Resources.Load<GameObject>("Net/Player_Varkesh"));
            spawned.Add(go);
            nob = go.GetComponent<Health>();
            claw = go.GetComponent<FangRake>();
            yield return null;
            victim = PlaceVictim(Vector3.forward * 1.8f);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in spawned) if (go != null) Object.DestroyImmediate(go);
            spawned.Clear();
        }

        Health PlaceVictim(Vector3 offset)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            spawned.Add(go);
            go.transform.position = nob.transform.position + offset + Vector3.up;
            var health = go.AddComponent<Health>();
            health.Configure(500f, 2);
            Physics.SyncTransforms();
            return health;
        }

        void SetCharge(float value) => typeof(FangRake).GetField("charge", Any).SetValue(claw, value);
        float Charge => (float)typeof(FangRake).GetField("charge", Any).GetValue(claw);

        // One whole swing, wind-up skipped, aimed straight ahead.
        void Swing()
        {
            typeof(Anathema.Player.MouseAim).GetProperty("AimDirection").SetValue(nob.GetComponent<Anathema.Player.MouseAim>(), Vector3.forward);
            typeof(FangRake).GetMethod("Activate", Any).Invoke(claw, null);
            typeof(FangRake).GetMethod("Strike", Any).Invoke(claw, null);
            typeof(Anathema.Abilities.Ability).GetMethod("EndWindup", Any).Invoke(claw, null);
        }

        [UnityTest]
        public IEnumerator ChargesOverTimeByItself()
        {
            SetCharge(0f);
            yield return new WaitForSeconds(0.4f);
            Assert.Greater(Charge, 0.02f);
            Assert.Less(Charge, 0.2f);
            Assert.IsFalse(claw.Charged);
        }

        [Test]
        public void UnchargedSwing_IsAPlainCleave()
        {
            SetCharge(0.5f);
            Swing();
            Assert.AreEqual(486f, victim.Current, 0.01f);
            Assert.IsFalse(Silenced.IsSilenced(victim.gameObject));
            Assert.AreEqual(0.5f, Charge, 0.001f);
        }

        [Test]
        public void ChargedRend_HitsSilencesAndSpendsTheCharge_WithoutHealing()
        {
            nob.TrainingWound(40f);
            float before = nob.Current;
            SetCharge(1f);
            Assert.IsTrue(claw.ShowsEmpowered);
            Swing();
            Assert.AreEqual(472f, victim.Current, 0.01f);
            Assert.IsTrue(Silenced.IsSilenced(victim.gameObject));
            Assert.AreEqual(before, nob.Current, 0.01f);
            Assert.AreEqual(0f, Charge);
        }

        [Test]
        public void CleaveAfterARend_DealsBonusDamageAndHeals()
        {
            nob.TrainingWound(60f);
            SetCharge(1f);
            Swing();
            float before = nob.Current;
            Swing();
            Assert.AreEqual(472f - 16f, victim.Current, 0.01f);
            Assert.AreEqual(before + 6f, nob.Current, 0.01f);
        }

        [UnityTest]
        public IEnumerator RivenMark_WearsOff()
        {
            Riven.Mark(victim.gameObject, nob.gameObject, 0.1f);
            Assert.IsTrue(Riven.IsMarked(victim.gameObject, nob.gameObject));
            yield return new WaitForSeconds(0.25f);
            Assert.IsTrue(victim.GetComponent<Riven>() == null);
            Swing();
            Assert.AreEqual(486f, victim.Current, 0.01f);
        }

        [Test]
        public void HealsAreOncePerSwing()
        {
            PlaceVictim(new Vector3(0.9f, 0f, 1.6f));
            nob.TrainingWound(60f);
            float before = nob.Current;
            SetCharge(1f);
            Swing();
            Assert.AreEqual(before, nob.Current, 0.01f);
            Swing();
            Assert.AreEqual(before + 6f, nob.Current, 0.01f);
        }

        [Test]
        public void MissedRend_KeepsHalfTheCharge()
        {
            victim.transform.position += Vector3.forward * 20f;
            Physics.SyncTransforms();
            SetCharge(1f);
            Swing();
            Assert.AreEqual(0.5f, Charge, 0.001f);
        }

        [Test]
        public void DevouringRoarRend_IsFreeAndPlain()
        {
            typeof(DevouringRoar).GetField("activeEnd", Any).SetValue(nob.GetComponent<DevouringRoar>(), Time.time + 60f);
            SetCharge(0.3f);
            Swing();
            Swing();
            Assert.AreEqual(500f - 14f - 22f, victim.Current, 0.01f);
            Assert.IsFalse(Silenced.IsSilenced(victim.gameObject));
            Assert.AreEqual(0.3f, Charge, 0.001f);
        }
    }
}
