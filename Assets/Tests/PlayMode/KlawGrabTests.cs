using System.Collections;
using System.Reflection;
using Anathema.Abilities;
using Anathema.Abilities.OrkNob;
using Anathema.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Anathema.Tests
{
    // The Ork Nob's Klaw Grab (offline path), on his real prefab.
    public class KlawGrabTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        GameObject nob;
        KlawGrab klaw;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            nob = Object.Instantiate(Resources.Load<GameObject>("Net/Player_OrkNob"));
            klaw = nob.GetComponent<KlawGrab>();
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            // Lets go of the klaw, which is an object of its own.
            typeof(KlawGrab).GetMethod("Cancel", Any).Invoke(klaw, null);
            Object.DestroyImmediate(nob);
        }

        bool CanWalk => MovementSim.Gather(nob, 5f, -20f).CanSteer;

        [Test]
        public void CanWalkDuringTheWindup()
        {
            System.Action nothing = () => { };
            MethodInfo begin = typeof(Ability).GetMethod("BeginWindup", Any);
            begin.Invoke(klaw, new object[] { 0.2f, nothing, begin.GetParameters()[2].DefaultValue });
            Assert.IsTrue(klaw.IsWindingUp);
            Assert.IsTrue(CanWalk);
        }

        [Test]
        public void CanWalkWhileTheKlawIsOut()
        {
            typeof(KlawGrab).GetMethod("Activate", Any).Invoke(klaw, null);
            Assert.IsTrue(klaw.KlawOut);
            Assert.IsTrue(CanWalk);
        }
    }
}
