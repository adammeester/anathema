using System;
using System.Collections;
using System.Linq;
using Anathema.Siege;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Anathema.Tests
{
    public class SiegeMonsterAnimationTests
    {
        const string Path = "Siege/Monsters/Coalreaver";
        const float Contact = 17f / 30f;
        GameObject enemy, body, reference;
        Transform visual, hand, head;
        SiegeMonsterAnimator controller;
        AnimationClip idle, move, attack, death;

        [SetUp]
        public void SetUp()
        {
            var prefab = Resources.Load<GameObject>(Path);
            Assert.IsNotNull(prefab);
            var clips = Resources.LoadAll<AnimationClip>(Path);
            AnimationClip Take(string name) => clips.Single(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal) && c.name.EndsWith(name, StringComparison.OrdinalIgnoreCase));
            idle = Take("Idle");
            move = Take("Move");
            attack = Take("Attack");
            death = Take("Death");

            enemy = new GameObject("Test enemy");
            body = new GameObject("Body");
            body.transform.SetParent(enemy.transform, false);
            visual = Object.Instantiate(prefab, body.transform, false).transform;
            visual.localPosition += Vector3.up * 0.12f;
            visual.localRotation = Quaternion.Euler(0f, 25f, 0f) * visual.localRotation;
            visual.localScale *= 1.25f;
            hand = Joint(visual, "HandHigh.R");
            head = Joint(visual, "Head");

            // A second rig lets us compare the actual pose against a specific frame of
            // the imported take, independently of the controller's internal state.
            reference = Object.Instantiate(visual.gameObject, enemy.transform, false);
            if (!reference.TryGetComponent<Animator>(out var animator)) animator = reference.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.enabled = false;
            foreach (Renderer renderer in reference.GetComponentsInChildren<Renderer>()) renderer.enabled = false;

            controller = body.AddComponent<SiegeMonsterAnimator>();
            controller.Initialise(visual, idle, move, attack, death, Contact);
        }

        [TearDown]
        public void TearDown()
        {
            if (enemy != null) Object.DestroyImmediate(enemy);
            if (body != null) Object.DestroyImmediate(body); // May have detached on death.
        }

        static Transform Joint(Transform rig, string name) =>
            rig.GetComponentsInChildren<Transform>(true).Single(t => t.name == name);

        void ExpectPose(AnimationClip clip, float seconds)
        {
            var rig = reference.transform;
            rig.GetLocalPositionAndRotation(out var position, out var rotation);
            var scale = rig.localScale;
            clip.SampleAnimation(reference, seconds);
            rig.SetLocalPositionAndRotation(position, rotation);
            rig.localScale = scale;
            foreach (var bone in new[] { hand, head })
            {
                var expected = Joint(reference.transform, bone.name);
                Assert.Less(Vector3.Distance(expected.position, bone.position), 0.001f, clip.name + " " + bone.name);
                Assert.Less(Quaternion.Angle(expected.rotation, bone.rotation), 0.1f, clip.name + " " + bone.name);
            }
        }

        [UnityTest]
        public IEnumerator WindupTracksTheWarningAndHoldsContactUntilTheMatchingStrike()
        {
            const float warning = 0.4f;
            float start = Time.time;
            float contact = attack.length * Contact;
            Vector3 atRest = hand.position;
            controller.Windup(41, warning);
            yield return new WaitForSeconds(0.12f);
            controller.Tick(false, false);
            ExpectPose(attack, contact * Mathf.Clamp01((Time.time - start) / warning));

            yield return new WaitForSeconds(warning);
            controller.Cancel(42);
            controller.Strike(42);
            yield return null;
            controller.Tick(false, false);
            ExpectPose(attack, contact);
            Assert.Greater(Vector3.Distance(hand.position, atRest), 0.01f);

            float landed = Time.time;
            controller.Strike(41);
            ExpectPose(attack, contact);
            yield return null;
            controller.Tick(false, false);
            ExpectPose(attack, contact + (Time.time - landed));
        }

        [Test]
        public void MatchingCancelClearsTheAttackAndALateStrikeCannotRestoreIt()
        {
            controller.Windup(21, 0f);
            controller.Tick(false, false);
            ExpectPose(attack, attack.length * Contact);
            Vector3 impact = hand.position;
            controller.Cancel(21);
            Assert.Greater(Vector3.Distance(hand.position, impact), 0.01f);
            Vector3 cancelled = hand.position;
            controller.Strike(21);
            Assert.Less(Vector3.Distance(hand.position, cancelled), 0.001f);
            controller.Windup(22, 1f);
            controller.Strike(22);
            ExpectPose(attack, attack.length * Contact);
        }

        [UnityTest]
        public IEnumerator TravelAdvancesTheStrideAndStaggerPreservesGameplayAlignment()
        {
            yield return null;
            controller.StrideMetres = 2f;
            float distance = Mathf.Min(Time.deltaTime, 0.12f) * controller.StrideMetres;
            Vector3 start = hand.position;
            Vector3 step = Vector3.forward * distance;
            enemy.transform.position = step;
            controller.Tick(false, false);
            ExpectPose(move, move.length * (distance / controller.StrideMetres));
            Assert.Greater(Vector3.Distance(hand.position, start + step), 0.001f);
            Assert.IsFalse(visual.GetComponent<Animator>().applyRootMotion);
            Assert.IsFalse(visual.GetComponent<Animator>().enabled);
            controller.Tick(true, false);
            Assert.Greater(Quaternion.Angle(reference.transform.localRotation, visual.localRotation), 10f);
            controller.Tick(false, false);
            Assert.AreEqual(step, enemy.transform.position);
            Assert.AreEqual(Quaternion.identity, enemy.transform.rotation);
            Assert.AreEqual(reference.transform.localPosition, visual.localPosition);
            Assert.AreEqual(reference.transform.localScale, visual.localScale);
            Assert.Less(Quaternion.Angle(reference.transform.localRotation, visual.localRotation), 0.1f);
        }

        [UnityTest]
        public IEnumerator DeathLeavesOnlyTheVisibleBodyThenRemovesIt()
        {
            enemy.transform.SetPositionAndRotation(new Vector3(4f, 1f, -6f), Quaternion.Euler(0f, 75f, 0f));
            enemy.AddComponent<CapsuleCollider>();
            var skin = body.GetComponentInChildren<SkinnedMeshRenderer>();
            Assert.IsNotNull(skin);
            var location = body.transform.position;
            controller.Windup(81, 1f);
            controller.Die();
            Assert.IsNull(body.transform.parent);
            Assert.AreEqual(location, body.transform.position);
            Assert.IsNull(body.GetComponentInChildren<Collider>());
            ExpectPose(death, 0f);
            Vector3 initial = head.position;
            Object.DestroyImmediate(enemy);
            yield return new WaitForSeconds(death.length * 0.35f);
            Assert.IsTrue(body != null && skin.gameObject.activeInHierarchy && skin.enabled && !skin.forceRenderingOff);
            Assert.Greater(Vector3.Distance(initial, head.position), 0.01f);
            yield return new WaitForSeconds(death.length);
            yield return null;
            Assert.IsTrue(body == null);
        }
    }
}
