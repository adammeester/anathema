using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Anathema.Abilities;
using Anathema.Abilities.Ilyra;
using Anathema.Abilities.Neth;
using Anathema.Abilities.Varkesh;
using Anathema.Abilities.Morcant;
using Anathema.Abilities.Vael;
using Anathema.Abilities.Rook;
using Anathema.Abilities.Sahar;
using Anathema.Combat;
using Anathema.Upgrades;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Anathema.Tests
{
    // What the talents do in a fight (offline path), on the real prefabs with their stats files.
    public class TalentEffectTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        readonly List<GameObject> spawned = new List<GameObject>();
        Health hero;

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in spawned) if (go != null) Object.DestroyImmediate(go);
            spawned.Clear();
            foreach (FirePool pool in Object.FindObjectsByType<FirePool>()) Object.DestroyImmediate(pool.gameObject);
        }

        T Spawn<T>(string champion, params int[] talents) where T : Component
        {
            var go = Object.Instantiate(Resources.Load<GameObject>("Net/Player_" + champion));
            spawned.Add(go);
            hero = go.GetComponent<Health>();
            // Something to stand on, or he falls out of his own fight.
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            spawned.Add(floor);
            floor.transform.localScale = new Vector3(60f, 1f, 60f);
            floor.transform.position = go.transform.position + Vector3.down * 0.55f;
            UpgradeState state = UpgradeState.EnsureOn(go);
            Assert.IsNotNull(state, "no talents on " + champion);
            state.SetMask(talents.Aggregate(0, (mask, bit) => mask | 1 << bit));
            return go.GetComponent<T>();
        }

        Health Body(Vector3 offset, int team = 2)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            spawned.Add(go);
            var h = go.AddComponent<Health>();
            h.Configure(500f, team);
            go.transform.position = hero.transform.position + Vector3.up + offset;
            Physics.SyncTransforms();
            return h;
        }

        // Straight ahead of the hero, whatever the mouse of the machine running the tests is doing.
        Vector3 Ahead(Ability a)
        {
            object aim = typeof(Ability).GetProperty("Aim", Any)?.GetValue(a) ?? typeof(Ability).GetField("Aim", Any)?.GetValue(a);
            Vector3 dir = (Vector3)aim.GetType().GetProperty("AimDirection", Any).GetValue(aim);
            dir.y = 0f;
            return dir.sqrMagnitude < 0.0001f ? a.transform.forward : dir.normalized;
        }

        static object Call(object target, string method, params object[] args)
        {
            for (System.Type t = target.GetType(); t != null; t = t.BaseType)
            {
                MethodInfo m = t.GetMethod(method, Any | BindingFlags.DeclaredOnly);
                if (m != null) return m.Invoke(target, args);
            }
            throw new System.MissingMethodException(target.GetType().Name, method);
        }

        static float Lost(Health h) => 500f - h.Current;

        // ---- Varkesh ----

        [UnityTest]
        public IEnumerator InfernalBreath_BurnsTheConeAndSetsItAlight()
        {
            var gun = Spawn<CinderVolley>("Varkesh", VarkeshUpgrade.InfernalBreath);
            yield return null;
            Vector3 ahead = Ahead(gun);
            Health front = Body(ahead * 3f), behind = Body(ahead * -3f), far = Body(ahead * 8f);
            Assert.AreEqual("Infernal Breath", gun.DisplayName);
            Call(gun, "Activate");
            Assert.IsTrue(gun.Firing);
            yield return new WaitForSeconds(0.6f);
            Assert.IsFalse(Burning.IsBurning(front.gameObject), "needs a full second in the flames");
            yield return new WaitForSeconds(1.1f);
            Assert.IsFalse(gun.Firing);
            Assert.IsTrue(Burning.IsBurning(front.gameObject));
            Assert.That(Lost(front), Is.InRange(24f, 28.1f)); // 24, and perhaps the first tick of the burn
            Assert.AreEqual(0f, Lost(behind));
            Assert.AreEqual(0f, Lost(far));
        }

        [UnityTest]
        public IEnumerator FurnaceGlob_BurstsOnTheFirstEnemy_AndHurtsThoseAround()
        {
            var gun = Spawn<CinderVolley>("Varkesh", VarkeshUpgrade.FurnaceSpit);
            yield return null;
            Vector3 ahead = Ahead(gun), side = Vector3.Cross(Vector3.up, ahead);
            Health hit = Body(ahead * 6f), near = Body(ahead * 6f + side * 1.8f), clear = Body(ahead * 6f + side * 5f);
            Call(gun, "Activate");
            yield return new WaitForSeconds(0.8f);
            Assert.AreEqual(28f, Lost(hit), 0.1f);
            Assert.AreEqual(28f, Lost(near), 0.1f);
            Assert.AreEqual(0f, Lost(clear));
        }

        [UnityTest]
        public IEnumerator FurnaceGlob_CountsDoubleAgainstShields()
        {
            var gun = Spawn<CinderVolley>("Varkesh", VarkeshUpgrade.FurnaceSpit);
            yield return null;
            Health foe = Body(Ahead(gun) * 6f);
            Barrier.Grant(foe.gameObject, 40f, 5f, 40f);
            Call(gun, "Activate");
            yield return new WaitForSeconds(0.8f);
            Assert.AreEqual(8f, Lost(foe), 0.1f); // 20 of the 28 breaks the 40-point barrier
        }

        [UnityTest]
        public IEnumerator FurnaceGlob_PointBlank_AddsDamageUpCloseOnly()
        {
            var gun = Spawn<CinderVolley>("Varkesh", VarkeshUpgrade.FurnaceSpit, VarkeshUpgrade.PointBlank);
            yield return null;
            Health foe = Body(Ahead(gun) * 2.5f);
            Call(gun, "Activate");
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(34f, Lost(foe), 0.1f);
            foe.transform.position += Ahead(gun) * 4f;
            Physics.SyncTransforms();
            Call(gun, "Activate");
            yield return new WaitForSeconds(0.8f);
            Assert.AreEqual(62f, Lost(foe), 0.1f);
        }

        [UnityTest]
        public IEnumerator RangedHitboxesRetainTheirSideOffset()
        {
            foreach ((int bit, string shot) in new[] { (VarkeshUpgrade.CinderVolley, "Cinder Shot"), (VarkeshUpgrade.FurnaceSpit, "FurnaceGlob") })
            {
                var gun = Spawn<CinderVolley>("Varkesh", bit);
                yield return null;
                Vector3 ahead = Ahead(gun), right = Vector3.Cross(Vector3.up, ahead);
                if (bit == VarkeshUpgrade.CinderVolley)
                {
                    typeof(CinderVolley).GetField("left", Any).SetValue(gun, 1);
                    Call(gun, "FireSlug");
                }
                else Call(gun, "Activate");
                GameObject fired = GameObject.Find(shot);
                Assert.IsNotNull(fired, shot);
                Vector3 from = fired.transform.position, heading = fired.transform.forward;
                Assert.Less(Vector3.Dot(from - gun.transform.position, right), -1f, shot + " keeps its left-side trajectory");
                yield return new WaitForSeconds(0.1f);
                Assert.IsTrue(fired != null, shot + " is still flying");
                Vector3 flown = fired.transform.position - from;
                Assert.Greater(flown.magnitude, 0.5f);
                Assert.Less(Vector3.Angle(heading, flown), 0.5f, shot + " flies one straight line");
                if (fired != null) Object.DestroyImmediate(fired);
            }
        }

        [UnityTest]
        public IEnumerator Volley_HitsAnEnemyRightInFrontOfHim()
        {
            var gun = Spawn<CinderVolley>("Varkesh", VarkeshUpgrade.CinderVolley);
            yield return null;
            foreach (float distance in new[] { 1.5f, 2.5f })
            {
                Health foe = Body(Ahead(gun) * distance);
                Call(gun, "Activate");
                yield return new WaitForSeconds(1.3f);
                Assert.AreEqual(36f, Lost(foe), 0.1f, distance + " m"); // all 12 slugs
                Object.DestroyImmediate(foe.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator EachGunHasItsOwnCooldown()
        {
            foreach ((int bit, float seconds) in new[] { (VarkeshUpgrade.CinderVolley, 5f), (VarkeshUpgrade.InfernalBreath, 6f), (VarkeshUpgrade.FurnaceSpit, 7f) })
            {
                var gun = Spawn<CinderVolley>("Varkesh", bit);
                yield return null;
                yield return null;
                float cooldown = (float)typeof(Ability).GetProperty("EffectiveCooldown", Any).GetValue(gun);
                Assert.AreEqual(seconds, cooldown, 0.01f);
            }
        }

        [UnityTest]
        public IEnumerator SearingBind_SlowsOnTheEighthHitOfOneBurst()
        {
            var gun = Spawn<CinderVolley>("Varkesh", VarkeshUpgrade.CinderVolley, VarkeshUpgrade.SearingBind);
            yield return null;
            Health foe = Body(Vector3.forward * 3f);
            var landed = (System.Action<Health>)Call(gun, "SlugLanded", new Dictionary<Health, int>());
            for (int i = 0; i < 7; i++) landed(foe);
            Assert.AreEqual(1f, Slowed.Multiplier(foe.gameObject));
            landed(foe);
            Assert.AreEqual(0.7f, Slowed.Multiplier(foe.gameObject), 0.01f);
        }

        [UnityTest]
        public IEnumerator SmoulderingGround_LightsOnePoolPerThrow()
        {
            var bomb = Spawn<MagmaSeed>("Varkesh", VarkeshUpgrade.InfernalBreath, VarkeshUpgrade.SmoulderingGround);
            yield return null;
            Call(bomb, "OnWindupStart");
            Call(bomb, "Activate");
            yield return new WaitForSeconds(0.9f);
            Assert.AreEqual(1, Object.FindObjectsByType<FirePool>().Length);
        }

        [UnityTest]
        public IEnumerator VarkeshDefence_ChangesPainAndTheGuard()
        {
            var pain = Spawn<RavenousScales>("Varkesh");
            yield return null;
            var guard = hero.GetComponent<BaredFangs>();
            float Guard() => (float)typeof(BaredFangs).GetProperty("GuardDuration", Any).GetValue(guard);
            Assert.AreEqual(0.2f, pain.DeferFraction, 0.001f);
            Assert.AreEqual(1.2f, Guard(), 0.001f);
            hero.GetComponent<UpgradeState>().SetMask(1 << VarkeshUpgrade.IronScales | 1 << VarkeshUpgrade.PatientPredator);
            Assert.AreEqual(0.3f, pain.DeferFraction, 0.001f);
            Assert.AreEqual(1.5f, Guard(), 0.001f);
            float before = hero.Current;
            hero.Strike(Hit.Direct(20f), Body(Vector3.forward * 3f).gameObject, null);
            Assert.AreEqual(14f, before - hero.Current, 0.1f);
            Assert.AreEqual(6f, pain.Pool, 0.1f);
        }

        // ---- Vael ----

        [UnityTest]
        public IEnumerator LingeringCharge_LengthensTheMark()
        {
            Spawn<ForkedSky>("Vael", VaelUpgrade.LingeringCharge);
            yield return null;
            Assert.AreEqual(9f, VaelUpgrade.ChargedSeconds(hero.gameObject, 6f));
            hero.GetComponent<UpgradeState>().ResetAll();
            Assert.AreEqual(6f, VaelUpgrade.ChargedSeconds(hero.gameObject, 6f));
        }

        [UnityTest]
        public IEnumerator Backlash_ThrowsEnemiesBackOnlyWhenTheBarrierBreaks()
        {
            var barrier = Spawn<GaleWard>("Vael", VaelUpgrade.Backlash);
            yield return null;
            Health near = Body(Vector3.forward * 2f), far = Body(Vector3.back * 6f);
            Call(barrier, "Activate");
            hero.Strike(Hit.Direct(1f), far.gameObject, null);
            Assert.IsNull(near.GetComponent<Knockback>());
            hero.Strike(Hit.Direct(90f), far.gameObject, null);
            Assert.IsNotNull(near.GetComponent<Knockback>());
            Assert.IsNull(far.GetComponent<Knockback>());
        }

        // ---- Shared purge ----

        [UnityTest]
        public IEnumerator Shed_RemovesOnlyTheKindsAskedFor()
        {
            Spawn<NightShroud>("Neth");
            yield return null;
            GameObject me = hero.gameObject;
            Health foe = Body(Vector3.forward * 3f);
            void Afflict()
            {
                Slowed.Apply(me, 5f, 0.5f);
                Burning.Apply(me, foe.gameObject, 1f, 5f);
                Poisoned.Apply(me, foe.gameObject, 1, 1f, 5f);
            }
            Afflict();
            Purge.Shed(me, Purge.Slows);
            yield return null;
            Assert.AreEqual(1f, Slowed.Multiplier(me));
            Assert.IsTrue(Burning.IsBurning(me));
            Afflict();
            Purge.Shed(me, Purge.Slows | Purge.DamageOverTime);
            yield return null;
            Assert.AreEqual(1f, Slowed.Multiplier(me));
            Assert.IsFalse(Burning.IsBurning(me));
            Assert.IsNotNull(me.GetComponent<Poisoned>());
        }

        // ---- Neth ----

        [UnityTest]
        public IEnumerator UnseenPassage_LengthensAVeilOnce_AndGhostStepFollowsIt()
        {
            var veil = Spawn<NightShroud>("Neth", NethUpgrade.UnseenPassage, NethUpgrade.GhostStep);
            yield return null;
            veil.OnHollowStep(); // no veil: nothing
            Assert.IsFalse(Stealthed.IsStealthed(hero.gameObject));
            Call(veil, "Activate");
            var stealth = hero.GetComponent<Stealthed>();
            float End() => (float)typeof(Stealthed).GetField("endTime", Any).GetValue(stealth);
            float end = End();
            veil.OnHollowStep();
            Assert.AreEqual(end + 1.5f, End(), 0.01f);
            veil.OnHollowStep();
            Assert.AreEqual(end + 1.5f, End(), 0.01f);

            Assert.IsFalse(Hasted.IsHasted(hero.gameObject));
            Object.DestroyImmediate(stealth);
            yield return null;
            yield return null;
            Assert.IsTrue(Hasted.IsHasted(hero.gameObject));
        }

        // ---- Rook ----

        [UnityTest]
        public IEnumerator Skirmisher_LengthensTheNextBurstOnly()
        {
            var shot = Spawn<GhostfireBurst>("Rook", RangerUpgrade.Skirmisher);
            yield return null;
            int Rounds()
            {
                Call(shot, "Activate");
                object tally = typeof(GhostfireBurst).GetField("burstTally", Any).GetValue(shot);
                return (int)tally.GetType().GetField("Rounds", Any).GetValue(tally);
            }
            int normal = Rounds();
            shot.PrimeSkirmisher();
            Assert.AreEqual(normal + 1, Rounds());
            Assert.AreEqual(normal, Rounds());
        }

        // ---- Ilyra ----

        [UnityTest]
        public IEnumerator Vows_ShieldOrHealTheAlliesSheReaches()
        {
            var grace = Spawn<ShelteringWings>("Ilyra", IlyraUpgrade.VowOfProtection);
            yield return null;
            Health ally = Body(Vector3.right * 2f, hero.Team), foe = Body(Vector3.forward * 2f);
            Call(grace, "OnCounterSuccess", foe.gameObject);
            Assert.IsTrue(Barrier.IsForReal(ally.gameObject));
            Assert.IsFalse(Barrier.IsForReal(foe.gameObject));

            hero.GetComponent<UpgradeState>().SetMask(1 << IlyraUpgrade.VowOfMercy);
            yield return new WaitForSeconds(3.2f); // the barrier has gone
            ally.Strike(Hit.Direct(20f), foe.gameObject, null);
            float hurt = ally.Current;
            Call(hero.GetComponent<ClearSkies>(), "Activate");
            Assert.AreEqual(hurt + 10f, ally.Current, 0.1f);
        }

        // ---- Morcant ----

        [UnityTest]
        public IEnumerator GiftOfFlies_RefundsHalfWhenTheFlyFindsNobody()
        {
            var fly = Spawn<SummonKnellfly>("Morcant", MorcantUpgrade.GiftOfFlies);
            yield return null;
            Call(fly, "SetCooldownRemaining", 6f);
            Call(fly, "Activate");
            yield return new WaitForSeconds(1.2f);
            Assert.AreEqual(1.8f, fly.CooldownRemaining, 0.35f); // 6s, less the 1.2s waited and 3s refunded
        }

        // ---- Sahar ----

        [UnityTest]
        public IEnumerator Dusk_RefundsPerCurse_UpToTwo()
        {
            var sands = Spawn<HourglassFall>("Sahar", SaharUpgrade.PathOfDusk);
            yield return null;
            Call(sands, "SetCooldownRemaining", 7f);
            for (int i = 0; i < 3; i++)
            {
                Health foe = Body(Vector3.forward * (3f + i * 2f));
                HourglassMark.Apply(foe.gameObject, hero.gameObject, 10f, 3.5f);
                foe.Strike(Hit.Direct(1f).With(HitRider.HourglassBurst(true)), hero.gameObject, null);
            }
            Assert.AreEqual(5f, sands.CooldownRemaining, 0.1f);
        }

        [UnityTest]
        public IEnumerator SharedFate_SpreadsToOneNearbyUncursedEnemy()
        {
            Spawn<HourglassFall>("Sahar", SaharUpgrade.SharedFate);
            yield return null;
            Health first = Body(Vector3.forward * 4f), near = Body(Vector3.forward * 6f), further = Body(Vector3.forward * 7.5f);
            HourglassMark.Apply(first.gameObject, hero.gameObject, 10f, 3.5f);
            first.Strike(Hit.Direct(1f).With(HitRider.HourglassBurst(true)), hero.gameObject, null);
            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(HourglassMark.IsMarked(first.gameObject));
            Assert.IsTrue(HourglassMark.IsMarked(near.gameObject));
            Assert.IsFalse(HourglassMark.IsMarked(further.gameObject));
        }

        [UnityTest]
        public IEnumerator BrittleGlass_CursesWhenBrokenButNotWhenItRunsOut()
        {
            Spawn<CrystalSweep>("Sahar", SaharUpgrade.BrittleGlass);
            yield return null;
            Health broken = Body(Vector3.forward * 3f), expired = Body(Vector3.back * 3f);
            Petrified.Apply(broken.gameObject, 2f, 20f, 0f, hero.gameObject);
            Petrified.Apply(expired.gameObject, 0.2f, 20f, 0f, hero.gameObject);
            yield return null;
            broken.Strike(Hit.Direct(25f), hero.gameObject, null);
            yield return new WaitForSeconds(0.4f);
            Assert.IsTrue(HourglassMark.IsMarked(broken.gameObject));
            Assert.IsFalse(HourglassMark.IsMarked(expired.gameObject));
        }
    }
}
