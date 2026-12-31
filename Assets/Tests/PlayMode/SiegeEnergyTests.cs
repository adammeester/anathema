using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Anathema.Abilities;
using Anathema.Abilities.Bullgryn;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Siege;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Anathema.Tests
{
    // Energy and ultimates in a Siege run: less energy for each hit, little for every further enemy, and a long cooldown on
    // the ultimate. The arena must notice none of it. Offline: that a joined client's hits pay the same isn't covered.
    public class SiegeEnergyTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        const float Tolerance = 0.01f;

        static string[] Champions => Array.ConvertAll(CharacterSelectView.Roster, c => c.prefabPath);

        readonly List<GameObject> spawned = new List<GameObject>();
        GameObject me;
        Energy energy;
        int nextEnemy;

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in spawned) if (go != null) Object.DestroyImmediate(go);
            spawned.Clear();
        }

        IEnumerator Stand(string prefab, bool siege)
        {
            me = Object.Instantiate(Resources.Load<GameObject>(prefab));
            spawned.Add(me);
            yield return null;
            energy = me.GetComponent<Energy>();
            if (siege) me.AddComponent<SiegeHero>();
        }

        Health Enemy(float health = 500f)
        {
            SiegeEnemy enemy = SiegeEnemy.Create(++nextEnemy, SiegeEnemyKind.Swarmer, false, me.transform.position + Vector3.forward * (3f + nextEnemy), health, true);
            enemy.enabled = false;
            spawned.Add(enemy.gameObject);
            return enemy.Health;
        }

        // What a hit worth 8 energy pays, as an ability would ask for it.
        float Paid(Health target)
        {
            float before = energy.Current;
            target.Strike(Hit.Direct(1f), me, landed => { if (landed) energy.Gain(8f); });
            return energy.Current - before;
        }

        static object Call(Ability a, string method)
        {
            for (Type t = a.GetType(); t != null; t = t.BaseType)
                if (t.GetMethod(method, Any | BindingFlags.DeclaredOnly) is MethodInfo m) return m.Invoke(a, null);
            throw new MissingMethodException(method);
        }

        static Ability Ultimate(GameObject go)
        {
            string key = SiegeRankTable.For(go).Ultimate;
            return go.GetComponents<Ability>().First(a => SiegeBoons.SlotOf(a) == key);
        }

        [UnityTest]
        public IEnumerator InARun_OneEnemyPaysHalf_AndTheRestOfACrowdLittle()
        {
            yield return Stand("Net/Player_OrkNob", true);
            Health first = Enemy(), second = Enemy(), third = Enemy();
            const float Full = 8f * SiegeHero.EnergyShare, Extra = Full * SiegeHero.ExtraEnemyEnergy;
            Assert.AreEqual(Full, Paid(first), Tolerance);
            Assert.AreEqual(Extra, Paid(second), Tolerance);
            Assert.AreEqual(Extra, Paid(third), Tolerance);
            Assert.AreEqual(Full, Paid(first), Tolerance, "a beam ticking on one enemy isn't a crowd");
            yield return new WaitForSeconds(SiegeHero.ExtraEnemyWindow + 0.05f);
            Assert.AreEqual(Full, Paid(second), Tolerance, "the next swing starts over");

            float before = energy.Current;
            energy.Gain(8f); // a heal, a block or a counter
            Assert.AreEqual(Full, energy.Current - before, Tolerance);
            before = energy.Current;
            energy.Restore(35f); // a cancelled EX
            Assert.AreEqual(35f, energy.Current - before, Tolerance);
        }

        // Every ultimate that is cancelled in its wind-up gives the whole bar back.
        [UnityTest]
        public IEnumerator InARun_ACancelledUltimate_IsRefundedWhole()
        {
            yield return Stand("Net/Player_OrkNob", true);
            energy.Restore(100f);
            Ability ultimate = Ultimate(me);
            Call(ultimate, "OnWindupStart");
            Assert.AreEqual(0f, energy.Current);
            Call(ultimate, "OnWindupCancel");
            Assert.AreEqual(100f, energy.Current, Tolerance);
        }

        [UnityTest]
        public IEnumerator InARun_OnlyTheUltimate_HasTheLongCooldown_AndNothingTakesSecondsOffIt()
        {
            foreach (string champion in Champions)
            {
                yield return Stand(champion, true);
                Ability ultimate = Ultimate(me);
                foreach (Ability a in me.GetComponents<Ability>())
                    Assert.AreEqual(a == ultimate ? SiegeHero.UltimateCooldown : 0f, a.RunCooldown, champion + " " + a.GetType().Name);

                Call(ultimate, "StartCooldown");
                Assert.AreEqual(SiegeHero.UltimateCooldown, ultimate.CooldownRemaining, 0.1f, champion);
                ultimate.HastenRecharge(1000f);
                ultimate.ReduceCooldown(1000f);
                Assert.AreEqual(SiegeHero.UltimateCooldown, ultimate.CooldownRemaining, 0.1f, champion);

                ultimate.RunCooldownScale = 1f - SiegeHero.MaxCooldownReduction; // equipment's share does count
                Call(ultimate, "StartCooldown");
                Assert.AreEqual(45f, ultimate.CooldownRemaining, 0.1f, champion);
                Object.DestroyImmediate(me);
            }
        }

        // The Bullgryn presses the same key again to shove the wall he has just paid for.
        [UnityTest]
        public IEnumerator InARun_TheWallCanBeShoved_WithoutStartingTheCooldownOver()
        {
            yield return Stand("Net/Player_Bullgryn", true);
            var wall = (LivingWall)Ultimate(me);
            Call(wall, "StartCooldown"); // as the key press does
            Call(wall, "OnWindupStart");
            Call(wall, "Activate");
            Assert.IsTrue(wall.WallStanding);
            Assert.AreEqual(0f, wall.CooldownRemaining, "the shove has to wait");
            yield return new WaitForSeconds(0.5f);
            Call(wall, "StartCooldown");
            Call(wall, "Activate");
            Assert.AreEqual(SiegeHero.UltimateCooldown - 0.5f, wall.CooldownRemaining, 0.2f);
        }

        // Without a run, and again once a run has ended, everything is as it was authored.
        [UnityTest]
        public IEnumerator TheArena_IsUntouched()
        {
            FieldInfo authored = typeof(Ability).GetField("cooldown", Any);
            foreach (string champion in Champions)
                foreach (bool afterRun in new[] { false, true })
                {
                    yield return Stand(champion, afterRun);
                    if (afterRun) Object.DestroyImmediate(me.GetComponent<SiegeHero>());
                    Assert.IsFalse(energy.InRun, champion);
                    Health first = Enemy(), second = Enemy();
                    Assert.AreEqual(8f, Paid(first), Tolerance, champion);
                    Assert.AreEqual(8f, Paid(second), Tolerance, champion);

                    foreach (Ability a in me.GetComponents<Ability>()) Assert.AreEqual(0f, a.RunCooldown, champion);
                    Ability ultimate = Ultimate(me);
                    Call(ultimate, "StartCooldown");
                    Assert.AreEqual((float)authored.GetValue(ultimate), ultimate.CooldownRemaining, 0.05f, champion);
                    ultimate.ReduceCooldown(1000f);
                    Assert.AreEqual(0f, ultimate.CooldownRemaining, champion);
                    Object.DestroyImmediate(me);
                }
        }
    }
}
