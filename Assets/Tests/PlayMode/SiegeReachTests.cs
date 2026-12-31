using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Anathema.Abilities;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Player;
using Anathema.Siege;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using A = Anathema.Siege.SiegeArtefactTuning;
using B = Anathema.Siege.SiegeBoonTuning;
using C = Anathema.Siege.SiegeItemCatalog;
using M = Anathema.Siege.SiegeEffectTuning;
using P = Anathema.Siege.SiegePassiveTuning;
using T = Anathema.Siege.SiegeTrinketTuning;

namespace Anathema.Tests
{
    // How far from the hero the effects that look for enemies by themselves may strike (SiegeReach): lightning, stars, and
    // whatever goes on from one enemy to the next.
    public class SiegeReachTests : SiegeEventRun
    {
        const float Step = 0.25f; // how far inside and outside the range the two sides of each check stand

        static readonly Vector3 Spot = new Vector3(0f, 0.1f, -9f);
        static readonly int[] Storms = M.Storms.Select(s => s.Item).ToArray();
        static readonly int[] Stars = M.Stars.Select(s => s.Item).ToArray();

        readonly List<SiegeEnemy> placed = new List<SiegeEnemy>();
        int nextEnemy = 9000;

        static float Lost(SiegeEnemy enemy) => enemy.Health.Max - enemy.Health.Current;
        static SiegeBoons Boons => Me.GetComponent<SiegeBoons>();
        static SiegeTrinkets Effects => Me.GetComponent<SiegeTrinkets>();

        // Stands where it is put, `distance` from the hero to the edge of its body, and does nothing.
        SiegeEnemy Enemy(float distance, float degrees = 0f, float health = 5000f)
        {
            SiegeEnemy enemy = SiegeEnemy.Create(++nextEnemy, SiegeEnemyKind.Swarmer, false, Me.transform.position, health, true);
            enemy.enabled = false;
            Vector3 at = Me.transform.position + Quaternion.Euler(0f, degrees, 0f) * Vector3.forward * (distance + enemy.Radius);
            enemy.transform.position = at;
            placed.Add(enemy);
            return enemy;
        }

        void Clear()
        {
            foreach (SiegeEnemy enemy in placed) if (enemy != null) UnityEngine.Object.DestroyImmediate(enemy.gameObject);
            placed.Clear();
        }

        IEnumerator Start(string champion = "Psyker")
        {
            placed.Clear();
            yield return StartRun(champion);
            SetSiege("StageEnds", float.MaxValue);
            var controller = Me.GetComponent<CharacterController>();
            controller.enabled = false; // stays where it is put
            Me.transform.position = Spot;
            Me.GetComponent<MouseAim>().enabled = false;
            Physics.SyncTransforms();
        }

        static void AimAt(Vector3 offset) => typeof(MouseAim).GetProperty("AimPoint").SetValue(Me.GetComponent<MouseAim>(), Me.transform.position + offset);

        // As if the ability on `slot` had just taken effect.
        static void Use(string slot)
        {
            Ability ability = Me.GetComponents<Ability>().First(a => SiegeBoons.SlotOf(a) == slot);
            ((Action<Ability, bool>)typeof(Ability).GetField("Used", Any | BindingFlags.Static).GetValue(null)).Invoke(ability, false);
        }

        static void Wear(params int[] items)
        {
            Hero.Items.Set(null);
            foreach (int id in items)
                if (C.Get(id).Artefact) SiegeArtefacts.Give(Hero, id);
                else Hero.Items.Put(Array.IndexOf(SiegeInventory.Places, C.Get(id).Slot), id);
            Hero.Changed();
        }

        static void Attack(int item)
        {
            for (int i = 0; i < M.Of(M.Storms, item).Every; i++) Use("LMB");
        }

        static IEnumerator Wait(float seconds)
        {
            for (float end = Time.time + seconds; Time.time < end;) yield return null;
        }

        // Every way of calling something down where the hero aims: the attacks or the key that does it.
        IEnumerable<(string Name, Action Call)> Called()
        {
            foreach (int item in Storms) yield return (C.Get(item).Name, () => { Wear(item); Attack(item); });
            foreach (int item in new[] { C.ThunderstepAnklet, C.Worldsplitter }) yield return (C.Get(item).Name + " on Space", () => { Wear(item); Use("SPACE"); });
            foreach (int item in Stars) yield return (C.Get(item).Name, () => { Wear(item); Rest("starReadyAt"); Use("E"); });
            yield return ("Skyfall", () =>
            {
                Wear();
                if (Boons.Count(SiegeBoonCatalog.Skyfall) == 0) Boons.Take(SiegeBoonCatalog.Skyfall);
                Boons.WaveStarted();
                Use("R");
            });
        }

        static void Rest(string timer) => typeof(SiegeTrinkets).GetField(timer, Any).SetValue(Effects, 0f);

        // --- What is called down at the aim point -----------------------------------------------------------------------------

        [UnityTest, Timeout(120000)]
        public IEnumerator WhatIsCalledDown_StrikesThoseInRange_AndNobodyBeyondIt([Values(16f, 25f, 60f)] float aimedAt)
        {
            yield return Start();
            float range = SiegeReach.Strikes;
            foreach ((string name, Action call) in Called())
            {
                AimAt(Vector3.forward * aimedAt);
                // Far enough apart that a star on the one doesn't splash the other.
                SiegeEnemy inside = Enemy(range - Step, -12f), outside = Enemy(range + Step, 12f), beyond = Enemy(aimedAt + 1f);
                call();
                Assert.Greater(Lost(inside), 0f, name + ": in range");
                Assert.AreEqual(0f, Lost(outside), name + ": out of range");
                Assert.AreEqual(0f, Lost(beyond), name + ": where the aim is, out of range");
                Clear();
                yield return null;
            }
        }

        // Wherever the aim is, on or off the map: enemies all over it, and none is struck that is further off than the range.
        [UnityTest, Timeout(300000)]
        public IEnumerator WhateverTheAim_NothingFarOffIsStruck()
        {
            yield return Start();
            float range = SiegeReach.Strikes;
            for (float d = 2f; d <= 60f; d += 2f)
                for (int i = 0; i < 12; i++) Enemy(d, i * 30f + d * 7f, 1e6f);
            int calls = 0;
            foreach ((string name, Action call) in Called())
            {
                // A star also hurts whoever stands beside the enemy it falls on.
                float most = range + (Stars.Any(s => C.Get(s).Name == name) ? M.StarRadius + placed[0].Radius * 2f : 0f);
                float furthest = 0f;
                for (float x = -60f; x <= 60f; x += 7.5f)
                    for (float z = -60f; z <= 60f; z += 7.5f)
                    {
                        AimAt(new Vector3(x, 0f, z));
                        call();
                        calls++;
                        foreach (SiegeEnemy e in placed)
                        {
                            if (Lost(e) <= 0f) continue;
                            furthest = Mathf.Max(furthest, Vector3.Distance(e.transform.position, Me.transform.position) - e.Radius);
                            e.Health.ResetHealth();
                        }
                        Assert.LessOrEqual(furthest, most + 0.01f, $"{name}, aimed at {x}, {z}");
                    }
                Assert.Greater(furthest, range - 2.5f, name + " falls short of its range");
                yield return null;
            }
            Assert.AreEqual(17 * 17 * (Storms.Length + 2 + Stars.Length + 1), calls);
        }

        // Of those in range, the ones nearest the aim.
        [UnityTest, Timeout(120000)]
        public IEnumerator Lightning_PicksThoseNearestTheAim()
        {
            yield return Start();
            Wear(C.StormChime);
            AimAt(Vector3.forward * 40f); // as good as at the edge of its range, that way
            var ahead = Enumerable.Range(0, T.ChimeTargets).Select(i => Enemy(13f - i)).ToList();
            SiegeEnemy sixth = Enemy(13f - T.ChimeTargets), behind = Enemy(3f, 180f);
            Attack(C.StormChime);
            foreach (SiegeEnemy e in ahead) Assert.Greater(Lost(e), 0f);
            Assert.AreEqual(0f, Lost(sixth) + Lost(behind));
        }

        // With nobody to strike the lightning isn't spent: it falls with the first attack that has somebody in range.
        [UnityTest, Timeout(120000)]
        public IEnumerator Lightning_WaitsForSomebodyInRange()
        {
            yield return Start();
            foreach (int item in Storms)
            {
                Wear(item);
                int every = M.Of(M.Storms, item).Every;
                AimAt(Vector3.forward * 30f);
                SiegeEnemy far = Enemy(30f);
                for (int i = 0; i < every + 3; i++) Use("LMB");
                Assert.AreEqual(0f, Lost(far));
                Assert.AreEqual($"{every}/{every}", Effects.Readout(item));
                SiegeEnemy near = Enemy(12f);
                Use("LMB");
                float once = Lost(near);
                Assert.Greater(once, 0f, C.Get(item).Name + ": the charge was wasted");
                Assert.AreEqual($"0/{every}", Effects.Readout(item));
                for (int i = 0; i < every - 1; i++) Use("LMB");
                Assert.AreEqual(once, Lost(near), 0.001f, "too early");
                Use("LMB");
                Assert.AreEqual(once * 2f, Lost(near), 0.01f);
                Clear();
                yield return null;
            }
        }

        // --- What goes on from enemy to enemy ---------------------------------------------------------------------------------

        // Bolts that kill don't count, so a worn-down crowd would carry it across the map.
        [UnityTest, Timeout(120000)]
        public IEnumerator Skybreaker_StopsAtTheRange()
        {
            yield return Start();
            Wear(C.Skybreaker);
            float range = SiegeReach.Strikes;
            var row = new List<SiegeEnemy>();
            for (float d = 2f; d < 40f; d += 3f) row.Add(Enemy(d, 0f, 20f));
            SiegeEnemy last = Enemy(range - Step, 8f), outside = Enemy(range + Step, -8f);
            var at = row.ToDictionary(e => e, e => Vector3.Distance(e.transform.position, Me.transform.position) - e.Radius);
            row[0].Health.Strike(Hit.Direct(1f).AsBasic(), Me.gameObject);
            yield return Wait(A.SkyStep * 20f + 0.3f);
            foreach (SiegeEnemy e in row) Assert.AreEqual(at[e] <= range, e == null || e.Health.IsDead, "enemy at " + at[e]);
            Assert.Greater(Lost(last), 0f);
            Assert.AreEqual(0f, Lost(outside));
        }

        // Whoever dies burning sets fire to the next one, who may die of it in turn.
        [UnityTest, Timeout(120000)]
        public IEnumerator SpreadingFire_StopsAtTheRange()
        {
            yield return Start();
            Wear(C.PyreStaff);
            float range = SiegeReach.Strikes;
            SiegeEnemy dying = Enemy(range - 1f, 0f, 30f), inside = Enemy(range - Step, 6f), outside = Enemy(range + Step, -6f);
            dying.Health.Strike(Hit.Direct(1f), Me.gameObject);
            yield return Wait(0.2f);
            dying.Health.Strike(Hit.Direct(1000f), Me.gameObject);
            yield return Wait(M.BurnSeconds + 0.3f);
            Assert.Greater(Lost(inside), 0f);
            Assert.AreEqual(0f, Lost(outside));
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator VolatileRemains_ChainOnlyWithinTheRange()
        {
            yield return Start();
            Boons.Take(SiegeBoonCatalog.VolatileRemains);
            var row = new List<SiegeEnemy>();
            for (float d = 8f; d < 30f; d += 2f) row.Add(Enemy(d, 0f, B.RemainsDamage - 1f));
            var at = row.ToDictionary(e => e, e => Vector3.Distance(e.transform.position, Me.transform.position));
            row[0].Health.Strike(Hit.Direct(5f), Me.gameObject);
            yield return Wait(B.RemainsDelay * 14f + 0.5f);
            // The last to explode stands within the range, and takes the one or two beside it along.
            float last = at.Values.Where(d => d <= SiegeReach.Strikes).Max();
            foreach (SiegeEnemy e in row) Assert.AreEqual(at[e] <= last + B.RemainsRadius + 0.5f, e == null || e.Health.IsDead, "enemy at " + at[e]);

            // An enemy that an ability itself kills out there still explodes.
            Clear();
            SiegeEnemy distant = Enemy(24f, 0f, 5f), beside = Enemy(25.5f);
            distant.Health.Strike(Hit.Direct(50f), Me.gameObject);
            yield return Wait(B.RemainsDelay + 0.2f);
            Assert.Greater(Lost(beside), 0f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator WanderingCurse_StaysWithinTheRange()
        {
            yield return Start("Sorcerer");
            SiegePassives passives = SiegePassives.Of(Me.gameObject);
            typeof(SiegePassives).GetField("equipped", Any).SetValue(passives, new[] { SiegePassiveCatalog.WanderingCurse });
            typeof(SiegePassives).GetField("settled", Any).SetValue(passives, true);
            float range = SiegeReach.Strikes;
            SiegeEnemy first = Enemy(range - 2f), outside = Enemy(range + Step), inside = Enemy(range - Step, 14f);
            RubricMark.Apply(first.gameObject, Me.gameObject, 10f, 3.5f);
            RubricMark.Detonate(first.gameObject, Me.gameObject);
            yield return null;
            yield return null;
            Assert.IsFalse(RubricMark.IsMarked(outside.gameObject), "the nearest, but out of range");
            Assert.IsTrue(RubricMark.IsMarkedForReal(inside.gameObject));
        }

        // --- The range --------------------------------------------------------------------------------------------------------

        // No champion's lightning falls short of what they shoot at, and only who shoots further has more than the common range.
        [UnityTest, Timeout(120000)]
        public IEnumerator TheRange_IsNoLessThanAnyLmb()
        {
            foreach (var entry in CharacterSelectView.Roster)
            {
                GameObject body = UnityEngine.Object.Instantiate(Resources.Load<GameObject>(entry.prefabPath));
                yield return null;
                float lmb = 0f;
                foreach (Ability a in body.GetComponents<Ability>())
                    if (SiegeBoons.SlotOf(a) == "LMB" && a.GetType().GetField("range", Any)?.GetValue(a) is float r) lmb = Mathf.Max(lmb, r);
                Assert.Greater(lmb, 0f, entry.prefabPath);
                Assert.AreEqual(Mathf.Max(14f, lmb), SiegeReach.Of(body), 0.001f, entry.prefabPath);
                Assert.AreEqual(entry.prefabPath.EndsWith("SkitariiRanger") ? 22f : 14f, SiegeReach.Of(body), 0.001f, entry.prefabPath);
                UnityEngine.Object.DestroyImmediate(body);
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheRanger_CallsItAsFarAsSheShoots()
        {
            yield return Start("SkitariiRanger");
            Wear(C.StormChime);
            AimAt(Vector3.forward * 50f);
            SiegeEnemy inside = Enemy(22f - Step, -8f), outside = Enemy(22f + Step, 8f);
            Attack(C.StormChime);
            Assert.Greater(Lost(inside), 0f);
            Assert.AreEqual(0f, Lost(outside));
        }

        [Test]
        public void EveryText_NamesTheRange()
        {
            string range = $"{SiegeReach.Strikes.ToString(System.Globalization.CultureInfo.InvariantCulture)} m of you, LMB range if longer";
            foreach (int item in Storms.Concat(Stars).Append(C.Skybreaker).Append(C.PyreStaff)) StringAssert.Contains(range, C.Get(item).Description.Replace((char)0xA0, (char)0x20)); // items keep numbers and units on one line
            foreach (int boon in new[] { SiegeBoonCatalog.Skyfall, SiegeBoonCatalog.VolatileRemains }) StringAssert.Contains(range, SiegeBoonCatalog.Get(boon).Description);
            StringAssert.Contains(range, SiegePassiveCatalog.Get(SiegePassiveCatalog.WanderingCurse).Description);
        }
    }
}
