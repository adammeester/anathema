using Anathema.Abilities;
using Anathema.Player;
using NUnit.Framework;
using UnityEngine;

namespace Anathema.Tests
{
    public class ArenaRigTests
    {
        Transform model;
        AnimationClip action;

        [SetUp]
        public void SetUp() => model = new GameObject("Model").transform;

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(model.gameObject);
            if (action != null) Object.DestroyImmediate(action);
        }

        static Transform Child(Transform parent, string name)
        {
            Transform child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        [TestCase("UpperLeg.L", "Thigh_L")]
        [TestCase("LowerLeg.R", "Shin_R")]
        [TestCase("Thigh.R", "Thigh_R")]
        [TestCase("Shin.L", "Shin_L")]
        [TestCase("Calf.R", "Shin_R")]
        [TestCase("Forearm.L", "Forearm_L")]
        [TestCase("LowerArm.L", "Forearm_L")]
        [TestCase("UpperArm_R", "UpperArm_R")]
        [TestCase("Wing.R", "Wing_R")]
        [TestCase("StaffCast", "StaffCast")]
        public void ResolvesArtistJointNames(string authored, string canonical)
        {
            Transform visual = Child(model, "Visual");
            Transform bone = Child(visual, authored);
            visual.gameObject.AddComponent<ArenaIdle>();
            Assert.AreSame(bone, ArenaRig.Find(model, canonical));
            Assert.AreSame(bone, ArenaRig.Find(visual, authored));
            Assert.IsNull(ArenaRig.Find(model, "Missing"));
        }

        [Test]
        public void ExistingPoseFollowsLoadoutAndRecoversOriginalBindWhenReequipped()
        {
            Transform first = Child(model, "One");
            Transform elbow = Child(first, "LowerArm.R");
            first.gameObject.AddComponent<ArenaIdle>();
            Transform second = Child(model, "Two");
            Transform other = Child(second, "Forearm.R");
            other.localRotation = Quaternion.AngleAxis(35, Vector3.up);
            second.gameObject.SetActive(false);
            second.gameObject.AddComponent<ArenaIdle>();
            Child(Child(model, "Counter Glow"), "Forearm.R");

            var pose = new LimbPose(model, "Forearm_R");
            pose.Rotate("Forearm_R", Vector3.right, 90f);
            Assert.That(Quaternion.Angle(elbow.localRotation, Quaternion.identity), Is.EqualTo(90f).Within(0.01f));
            first.gameObject.SetActive(false);
            second.gameObject.SetActive(true);
            Assert.AreSame(other, pose.Get("Forearm_R"));
            pose.Rotate("Forearm_R", Vector3.right, 60f);
            pose.Reset();
            Assert.That(Quaternion.Angle(other.localRotation, Quaternion.identity), Is.EqualTo(35f).Within(0.01f));
            second.gameObject.SetActive(false);
            first.gameObject.SetActive(true);
            pose.Reset();
            Assert.AreSame(elbow, pose.Get("Forearm_R"));
            Assert.AreEqual(Quaternion.identity, elbow.localRotation);
        }

        [Test]
        public void ActionUsesRequestedPhaseWithoutMovingRootOrOverwritingStride()
        {
            Transform visual = Child(model, "Visual");
            Transform hips = Child(visual, "Hips");
            Transform hand = Child(hips, "Hand.L");
            action = new AnimationClip { name = "Rig|Cast", legacy = true };
            foreach (string path in new[] { "", "Hips", "Hips/Hand.L" })
                action.SetCurve(path, typeof(Transform), "localPosition.x", AnimationCurve.Linear(0, 0, 2, 8));
            var idle = visual.gameObject.AddComponent<ArenaIdle>();
            idle.actions = new[] { action };
            Assert.IsTrue(ArenaIdle.Sample(model, "Cast", 0.75f));
            Assert.AreEqual(6f, hand.localPosition.x, 0.001f);
            Assert.AreEqual(0f, hips.localPosition.x);
            Assert.AreEqual(Vector3.zero, visual.localPosition);
            Assert.IsTrue(ArenaIdle.Sample(model, "Cast", 0.25f, fullBody: true));
            Assert.AreEqual(2f, hips.localPosition.x, 0.001f);
            Assert.AreEqual(2f, hand.localPosition.x, 0.001f);
            Assert.AreEqual(Vector3.zero, visual.localPosition);
            Assert.IsFalse(ArenaIdle.Sample(model, "Missing", 1f));
        }
    }
}
