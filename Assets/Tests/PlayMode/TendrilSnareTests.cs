using System.Collections;
using System.Reflection;
using Anathema.Abilities;
using Anathema.Abilities.Varkesh;
using Anathema.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Anathema.Tests
{
    // Varkesh's Tendril Grab (offline path), on his real prefab.
    public class TendrilSnareTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        GameObject nob;
        TendrilSnare tendril;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            nob = Object.Instantiate(Resources.Load<GameObject>("Net/Player_Varkesh"));
            tendril = nob.GetComponent<TendrilSnare>();
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            // Lets go of the tendril, which is an object of its own.
            typeof(TendrilSnare).GetMethod("Cancel", Any).Invoke(tendril, null);
            Object.DestroyImmediate(nob);
        }

        bool CanWalk => MovementSim.Gather(nob, 5f, -20f).CanSteer;

        [Test]
        public void CanWalkDuringTheWindup()
        {
            System.Action nothing = () => { };
            MethodInfo begin = typeof(Ability).GetMethod("BeginWindup", Any);
            begin.Invoke(tendril, new object[] { 0.2f, nothing, begin.GetParameters()[2].DefaultValue });
            Assert.IsTrue(tendril.IsWindingUp);
            Assert.IsTrue(CanWalk);
        }

        [Test]
        public void CanWalkWhileTheTendrilIsOut()
        {
            typeof(TendrilSnare).GetMethod("Activate", Any).Invoke(tendril, null);
            Assert.IsTrue(tendril.TendrilOut);
            Assert.IsTrue(CanWalk);
        }
    }
}
