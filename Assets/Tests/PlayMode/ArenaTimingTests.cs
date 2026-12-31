using System.Collections;
using System.Reflection;
using Anathema.Abilities;
using Anathema.Abilities.Haldren;
using Anathema.Abilities.Vael;
using Anathema.Combat;
using Anathema.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Anathema.Tests
{
    public class ArenaTimingTests
    {
        GameObject player;
        int uses;

        T Spawn<T>(string hero) where T : Ability
        {
            player = Object.Instantiate(Resources.Load<GameObject>("Net/Player_" + hero));
            uses = 0;
            Ability.Used += Track;
            return player.GetComponent<T>();
        }

        void Track(Ability ability, bool ex)
        {
            if (ability.gameObject == player) uses++;
        }

        [TearDown]
        public void Cleanup()
        {
            Ability.Used -= Track;
            if (player != null) Object.DestroyImmediate(player);
        }

        [UnityTest]
        public IEnumerator AttackSpeedScalesEveryPhaseAndCancelSuppressesTheStrike()
        {
            var attack = Spawn<TwinFangs>("Haldren");
            yield return null;
            Enraged.Apply(player, 2f);
            float speed = Enraged.AttackSpeedMultiplier(player);
            Assert.Greater(speed, 1f);
            attack.ReplayActivate();
            float TimeOf(string field) => (float)typeof(TwinFangs)
                .GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(attack);
            Assert.AreEqual(Time.time + 0.1f / speed, TimeOf("windupEndTime"), 0.001f);
            Assert.AreEqual(Time.time + 0.2f / speed, TimeOf("swingEndTime"), 0.001f);
            Assert.AreEqual(Time.time + 0.5f / speed, TimeOf("recoverEndTime"), 0.001f);
            attack.ReplayCancel();
            Assert.IsFalse(attack.IsWindingUp);
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(0, uses);
        }

        [UnityTest]
        public IEnumerator GatherCancelRefundsButChannelCancelKeepsTheEnergyCost()
        {
            var beam = Spawn<TempestRay>("Vael");
            yield return null;
            var energy = player.GetComponent<Energy>();
            energy.Gain(energy.Max);
            beam.ReplayActivate();
            Assert.IsTrue(beam.IsWindingUp);
            Assert.AreEqual(0f, energy.Current);
            yield return null;
            beam.ReplayCancel();
            Assert.IsFalse(beam.IsWindingUp);
            Assert.AreEqual(energy.Max, energy.Current);
            Assert.AreEqual(0, uses);

            beam.ReplayActivate();
            yield return new WaitForSeconds(0.55f);
            Assert.AreEqual(1, uses);
            Assert.IsFalse(beam.IsWindingUp);
            Assert.IsTrue(beam.RootsMovement);
            beam.ReplayCancel();
            Assert.IsFalse(beam.RootsMovement);
            Assert.AreEqual(0f, energy.Current);
        }

        [TestCase("Torvald", "RaiseShield", "Bulwark")]
        [TestCase("Ilyra", "SendDoves", "Hand_L")]
        [TestCase("Varkesh", "Reel", "Snare0_20")]
        public void ImportedActionMovesItsSocketWithoutMovingThePlayer(string hero, string take, string socket)
        {
            var source = Resources.Load<GameObject>("Net/Player_" + hero).transform.Find("Model");
            player = Object.Instantiate(source.gameObject);
            var model = player.transform;
            var bone = ArenaRig.Find(model, socket);
            Assert.NotNull(bone);
            var initial = bone.position;
            Assert.IsTrue(ArenaIdle.Sample(model, take, 0.5f));
            Assert.Greater(Vector3.Distance(initial, bone.position), 0.01f, take);
            Assert.AreEqual(Vector3.zero, model.position);
            Assert.AreEqual(Quaternion.identity, model.rotation);
        }
    }
}
