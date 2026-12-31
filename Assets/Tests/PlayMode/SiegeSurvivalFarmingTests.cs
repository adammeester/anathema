using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Player;
using Anathema.Siege;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Anathema.Tests
{
    // The giant and the stragglers as numbers and bodies: no session needed.
    public class SiegeSurvivalFarmingRuleTests
    {
        static float Height(SiegeEnemyKind kind, out float radius, out Bounds bounds)
        {
            var root = new GameObject("Body");
            try
            {
                float height = SiegeTuning.IsBoss(kind) ? SiegeBosses.Build(kind, root.transform, out radius, out _)
                    : SiegeEventEnemies.Build(kind, root.transform, SiegeArenas.Common, out radius, out _);
                bounds = default;
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
                    if (bounds.size == Vector3.zero) bounds = r.bounds;
                    else bounds.Encapsulate(r.bounds);
                foreach (Collider c in root.GetComponentsInChildren<Collider>()) Assert.IsFalse(c.enabled, "a body part would block shots");
                return height;
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void TheGiant_TowersOverEveryBoss_AndStandsInItsLane()
        {
            float giant = Height(SiegeEnemyKind.Giant, out float radius, out Bounds bounds);
            foreach (SiegeEnemyKind boss in new[] { SiegeEnemyKind.BossBreaker, SiegeEnemyKind.BossHerald, SiegeEnemyKind.BossTyrant })
                Assert.Greater(giant, Height(boss, out _, out _) * 1.5f);
            Assert.That(bounds.max.y, Is.InRange(6f, 7f));
            Assert.AreEqual(giant, bounds.max.y, 0.3f);
            Assert.LessOrEqual(radius * 2f, GiantBrain.ChargeWidth);
            Assert.LessOrEqual(bounds.size.x, GiantBrain.ChargeWidth + 1f, "wider than the lane it marks");
        }

        [Test]
        public void ABlow_TakesAFifthToAQuarterOfAHero()
        {
            float hero = 270f, scale = SiegeTuning.DamageGrowth(SiegeEventTuning.SurvivalAfter + 1);
            foreach (float damage in new[] { GiantBrain.SlamDamage, GiantBrain.ChargeDamage, GiantBrain.RockDamage, GiantBrain.RingDamage, GiantBrain.CrackDamage })
                Assert.That(damage * scale / hero, Is.InRange(0.2f, 0.28f));
        }

        [Test]
        public void TheGiant_HardensInThirds()
        {
            float all = SiegeEventTuning.SurvivalSeconds;
            Assert.AreEqual(0, GiantBrain.StepAt(all));
            Assert.AreEqual(0, GiantBrain.StepAt(all * 0.7f));
            Assert.AreEqual(1, GiantBrain.StepAt(all * 0.6f));
            Assert.AreEqual(2, GiantBrain.StepAt(all * 0.3f));
            Assert.AreEqual(2, GiantBrain.StepAt(0f));
        }

        [Test]
        public void AStraggler_FallsWithinASecond([Values(1, 7, 10, 15)] int wave)
        {
            float heroDamage = Mathf.Max(15f, 40f + 5f * (wave - 7)); // a second, on one target, as measured with a bot
            Assert.Less(SiegeStraggler.HealthOn(wave), heroDamage * 1.1f);
            Assert.Less(SiegeStraggler.HealthOn(wave), SiegeTuning.HealthOf(SiegeEnemyKind.Swarmer, wave, 1) * 0.61f);
            Assert.GreaterOrEqual(SiegeEventTuning.FarmingCount(1), SiegeTuning.Plan(SiegeEventTuning.FarmingAfter, 1, 1f, new System.Random(1)).Count * 1.08f, "more than a wave");
            Assert.Less(StragglerBrain.Damage, 10f * 0.4f);
            Assert.GreaterOrEqual(StragglerBrain.Windup, 0.8f);
            Assert.Less(Height(SiegeEnemyKind.Straggler, out float radius, out _), 1.6f);
            Assert.Less(radius, 0.4f);
        }
    }

    // Both events in a real solo run.
    public class SiegeSurvivalFarmingTests : SiegeEventRun
    {
        // --- What is on the ground ---------------------------------------------------------------------------------------------

        // One mark, and the time during which it hurts: the moment it fills, or for a charge as long as the giant runs.
        struct Danger
        {
            public HazardSpec Spec;
            public float From, To;
        }

        static readonly FieldInfo Laid = typeof(SiegeHazard).GetField("active", BindingFlags.Static | BindingFlags.NonPublic);
        static readonly FieldInfo Began = typeof(SiegeHazard).GetField("start", Any), Owner = typeof(SiegeHazard).GetField("owner", Any);

        static IEnumerable<SiegeHazard> Hazards
        {
            get
            {
                foreach (SiegeHazard h in ((IDictionary)Laid.GetValue(null)).Values)
                    if (h != null) yield return h;
            }
        }

        static bool IsLane(HazardSpec spec) => spec.Shape == HazardShape.Line && spec.Tint == HazardSpec.Heavy;

        readonly HashSet<SiegeHazard> met = new HashSet<SiegeHazard>();
        readonly List<Danger> dangers = new List<Danger>();

        // Takes in what has been marked since the last frame.
        List<HazardSpec> Look()
        {
            var fresh = new List<HazardSpec>();
            foreach (SiegeHazard h in Hazards)
            {
                if (!met.Add(h)) continue;
                fresh.Add(h.Spec);
                float strikes = (float)Began.GetValue(h) + h.Spec.Windup;
                dangers.Add(new Danger { Spec = h.Spec, From = strikes, To = strikes + (IsLane(h.Spec) ? h.Spec.Length / GiantBrain.ChargeSpeed : 0f) });
            }
            dangers.RemoveAll(d => d.To < Time.time);
            return fresh;
        }

        // A place this player can walk straight to and be outside everything as it strikes, setting off after `notice`. Every place
        // the giant itself looks at is among these (GiantBrain.WayOut: steps of 0.6 m and 15 degrees), and as far as they can get:
        // from the arena's edge into a ring there may be a quarter of a metre to spare.
        bool Refuge(Vector3 from, float speed, float notice, out Vector3 refuge)
        {
            float last = Time.time;
            foreach (Danger d in dangers) last = Mathf.Max(last, d.To);
            float Gone(float at) => speed * Mathf.Max(0f, at - Time.time - notice);
            float furthest = Gone(last);
            for (int step = 0; step * 0.2f < furthest + 0.2f; step++)
                for (int turn = 0; turn < (step > 0 ? 360 : 1); turn += 5)
                {
                    float far = Mathf.Min(step * 0.2f, furthest);
                    refuge = from + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * far;
                    if (far > 0f && !SiegeMap.Inside(refuge, 0.45f)) continue;
                    bool safe = true;
                    foreach (Danger d in dangers)
                    {
                        // Too late for it, wherever they go.
                        if (d.To <= Time.time + notice) continue;
                        for (float at = Mathf.Max(d.From, Time.time + notice); safe && at <= d.To + 0.001f; at += 0.1f)
                            safe = !d.Spec.Contains(Vector3.MoveTowards(from, refuge, Gone(at)));
                        if (safe && d.To > d.From) safe = !d.Spec.Contains(Vector3.MoveTowards(from, refuge, Gone(d.To)));
                        if (!safe) break;
                    }
                    if (safe) return true;
                }
            refuge = from;
            return false;
        }

        static void StandAt(Vector3 at)
        {
            at = SiegeArenas.Keep(SiegeArenas.Common, at, 0.45f);
            at.y = 0.1f;
            Me.GetComponent<PlayerMovement>().ServerPlace(at);
        }

        static SiegeEnemy Giant => SiegeEnemy.All.Find(e => e != null && e.Kind == SiegeEnemyKind.Giant);

        // --- The giant -------------------------------------------------------------------------------------------------------------

        public enum Habit { Still, Running, Reading }

        // A whole fight against somebody who stands still, runs about without looking, or reads the ground: walks out of what is
        // marked, at the slowest champion's pace and a moment after it was marked. Whatever they do, every mark leaves them
        // a place to walk to in time, and only the one who reads the ground lives.
        [UnityTest, Timeout(120000)]
        public IEnumerator EveryMark_LeavesSomewhereToGo_AndReadingThemIsEnough([Values] Habit player, [Values(0, 4)] int tier)
        {
            const float Pace = 4.8f, Notice = 0.3f;
            yield return StartRun();
            SetSiege("Tier", tier);
            yield return IntoEvent(SiegeEventKind.Survival, 4);
            float hero = 270f, scale = Run.EnemyDamageScale, worst = 0f, least = float.MaxValue, blowAt = -10f, together = float.MaxValue, shortest = float.MaxValue, fatal = 0f, taken = 0f;
            Me.Health.SetRunMaxHealth(20000f);
            int blows = 0, marks = 0;
            float began = Time.time;
            Me.Health.DamageTaken += (dealt, source) =>
            {
                Assert.AreSame(Giant.gameObject, source);
                worst = Mathf.Max(worst, dealt);
                least = Mathf.Min(least, dealt);
                together = Mathf.Min(together, Time.time - blowAt);
                blowAt = Time.time;
                blows++;
                taken += dealt;
                if (taken >= hero && fatal == 0f) fatal = Time.time - began;
            };
            var seen = new Dictionary<string, int>();
            var stuck = new List<string>();
            Vector3 goal = Me.transform.position;
            float lookAt = float.MaxValue, turnAt = 0f;
            var random = new System.Random(5);

            Time.timeScale = 5f;
            Time.maximumDeltaTime = 0.1f; // or a stutter lands two blows in one frame that are 0.3 s apart
            for (float end = Time.realtimeSinceStartup + 40f; Run.EventFighting && Time.realtimeSinceStartup < end;)
            {
                Vector3 at = Me.transform.position;
                List<HazardSpec> fresh = Look();
                foreach (HazardSpec spec in fresh)
                {
                    marks++;
                    shortest = Mathf.Min(shortest, spec.Windup);
                    string kind = spec.Shape + (spec.Tint == HazardSpec.Heavy ? " heavy" : "") + (spec.Shape == HazardShape.Circle ? " " + spec.Length : "");
                    seen.TryGetValue(kind, out int times);
                    seen[kind] = times + 1;
                    Assert.AreEqual(SiegeArenas.Common, SiegeArenas.At(spec.Origin));
                }
                if (fresh.Count > 0)
                {
                    if (!Refuge(at, Pace, Notice, out _)) stuck.Add($"{fresh[0].Shape} at {Run.StageRemaining:0.0} s left");
                    if (lookAt == float.MaxValue) lookAt = Time.time + Notice;
                }
                if (player == Habit.Reading && Time.time >= lookAt)
                {
                    lookAt = float.MaxValue;
                    Refuge(at, Pace, 0f, out goal);
                }
                else if (player == Habit.Running && Time.time >= turnAt)
                {
                    turnAt = Time.time + 1f + (float)random.NextDouble();
                    goal = SiegeArenas.Centre(SiegeArenas.Common) + Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f) * Vector3.forward * (float)random.NextDouble() * 16f;
                }
                if (player != Habit.Still) StandAt(Vector3.MoveTowards(at, goal, Pace * Time.deltaTime));
                yield return null;
            }
            Time.timeScale = 1f;

            var kinds = new List<string>();
            foreach (KeyValuePair<string, int> k in seen) kinds.Add($"{k.Value} {k.Key}");
            string report = $"{player}, tier {tier}: {marks} marks ({string.Join(", ", kinds)}), {blows} blows of {least / hero:P0} to {worst / hero:P0}, "
                            + $"closest {together:0.00} s apart, a hero falls after {(fatal > 0f ? fatal.ToString("0") + " s" : "never")}, no way out {stuck.Count} times";
            Debug.Log("[report] " + report);
            Assert.AreEqual(SiegeEventPhase.Over, Run.EventPhase, report);
            Assert.IsEmpty(stuck, report + ": " + string.Join("; ", stuck));
            Assert.GreaterOrEqual(shortest, 0.9f, report);
            if (blows > 0)
            {
                Assert.LessOrEqual(worst, hero * 0.28f * scale / 1.6f, report);
                Assert.GreaterOrEqual(least, hero * 0.2f * scale / 1.6f, report);
                Assert.Greater(together, 0.15f, report);
            }
            if (player == Habit.Reading) Assert.LessOrEqual(blows, 2, report);
            else
            {
                Assert.That(fatal, Is.InRange(5f, 45f), report);
                foreach (string attack in new[] { "Circle heavy 5", "Circle 2.2", "Ring", "Circle 6.5", "Line", "Circle 3.7" })
                    Assert.IsTrue(seen.ContainsKey(attack), "never used: " + attack + " (" + report + ")");
                // It charges at whoever is 5 m away and has room to get out of the lane, which somebody who runs about on the
                // highest tier, among the most rocks, may never be.
                if (player == Habit.Still || tier == 0) Assert.IsTrue(seen.ContainsKey("Line heavy"), "never charged (" + report + ")");
            }
        }

        // A way out from where a hero is thrown from may be none from where they land. In the last third, when it marks the most.
        [UnityTest, Timeout(120000)]
        public IEnumerator WhileItsSlamThrowsAHero_TheGiantMarksNothing()
        {
            yield return StartRun();
            SetSiege("Tier", 4);
            yield return IntoEvent(SiegeEventKind.Survival, 4);
            Me.Health.Invulnerable = true;
            SetSiege("StageEnds", Time.time + SiegeEventTuning.SurvivalSeconds * 0.32f);
            int between = 0, throws = 0;
            float next = Time.time + 1f;
            Look();
            Time.timeScale = 3f;
            while (Run.EventFighting)
            {
                yield return null;
                bool flying = Knockback.TryGetVelocity(Me.gameObject, out _);
                int fresh = Look().Count;
                if (flying) Assert.AreEqual(0, fresh, $"marked in the middle of throw {throws}, with {Run.StageRemaining:0.0} s left");
                else between += fresh;
                if (Time.time < next) continue;
                next = Time.time + 0.7f;
                throws++;
                Knockback.Force(Me.gameObject, SiegeArenas.Centre(SiegeArenas.Common) - Me.transform.position + Vector3.right * 0.1f, 3f, 0.25f);
            }
            Assert.Greater(throws, 10);
            Assert.Greater(between, 15, "it goes on in between");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheGiant_WaitsForTheFight_AndEverythingEndsWithIt()
        {
            yield return StartRun();
            EndOfWave(4);
            CallSiege("HoldEvent", SiegeEventKind.Survival);
            yield return WaitFor(() => Run.EventPhase == SiegeEventPhase.Ready, 20f, 8f);
            Vector3 stood = Giant.transform.position;
            while (Run.EventPhase == SiegeEventPhase.Ready)
            {
                Assert.IsEmpty(Hazards);
                Assert.Less(Vector3.Distance(stood, Giant.transform.position), 0.01f);
                yield return null;
            }
            Me.Health.Invulnerable = true;
            yield return WaitFor(() => new List<SiegeHazard>(Hazards).Count >= 3, 20f, 4f);
            SetSiege("StageEnds", Time.time);
            yield return WaitFor(() => Run.EventPhase == SiegeEventPhase.Over);
            yield return null;
            Assert.IsNull(Giant);
            Assert.IsEmpty(Hazards);
            Assert.IsEmpty(Object.FindObjectsByType<SiegeHazard>());
            for (float end = Time.time + 2f; Time.time < end;) yield return null;
            Assert.IsEmpty(Object.FindObjectsByType<SiegeHazard>());
            Assert.AreEqual(SiegeEventState.Won, Run.Mine.State);
        }

        // Everything a champion can throw at it, over and over. The player passes through every blow, which would stagger a boss.
        [UnityTest, Timeout(120000)]
        public IEnumerator TheGiant_CantBeHurtOrHeld_AndNeverStops()
        {
            yield return StartRun();
            yield return IntoEvent(SiegeEventKind.Survival, 4);
            Me.Health.Invulnerable = true;
            SiegeEnemy giant = Giant;
            GameObject go = giant.gameObject;
            float health = giant.Health.Current, markedAt = Time.time, longest = 0f;
            int marks = 0;
            Vector3 was = giant.transform.position;
            Time.timeScale = 5f;
            for (float end = Time.realtimeSinceStartup + 20f; Run.StageRemaining > 15f && Time.realtimeSinceStartup < end;)
            {
                giant.Health.Strike(Hit.Direct(500f).WithStun(2f).WithKnockback(Vector3.right, 6f, 0.2f), Me.gameObject, null, true);
                Stunned.Apply(go, 3f);
                Silenced.Apply(go, 3f, true);
                Rooted.Apply(go, 3f);
                Slowed.Apply(go, 0.5f, 3f);
                Panicked.Apply(go, Me.gameObject, 3f);
                Knockback.Apply(go, Vector3.right, 6f, 0.2f);
                giant.Stagger();
                Assert.IsFalse(giant.Disabled);
                Assert.IsFalse(giant.Staggered);
                if (Look().Count > 0)
                {
                    marks++;
                    longest = Mathf.Max(longest, Time.time - markedAt);
                    markedAt = Time.time;
                }
                yield return null;
                Assert.AreEqual(health, giant.Health.Current);
                Vector3 now = giant.transform.position;
                Assert.LessOrEqual(Vector3.Distance(was, now), GiantBrain.ChargeSpeed * Time.deltaTime + 0.05f, "it was shoved");
                was = now;
            }
            Time.timeScale = 1f;
            Debug.Log($"[report] held and hit all the time: {marks} attacks marked in 45 s, at most {longest:0.0} s from one to the next");
            Assert.LessOrEqual(Run.StageRemaining, 15f);
            Assert.GreaterOrEqual(marks, 12);
            Assert.Less(longest, 8f);
        }

        // Somebody hidden is not aimed at, but the ground is still no safe place to wait on.
        [UnityTest, Timeout(120000)]
        public IEnumerator WithNobodyToBeSeen_TheGiantGoesOn_AndStragglersStroll()
        {
            yield return StartRun();
            yield return IntoEvent(SiegeEventKind.Survival, 4);
            Me.Health.Invulnerable = true;
            Stealthed.Apply(Me.gameObject, 100000f);
            yield return null;
            var shapes = new HashSet<HazardShape>();
            int marks = 0;
            yield return WaitFor(() =>
            {
                foreach (HazardSpec spec in Look())
                {
                    marks++;
                    shapes.Add(spec.Shape);
                    Assert.IsFalse(IsLane(spec), "it charged at somebody it can't see");
                }
                return Run.StageRemaining < 10f;
            }, 25f, 5f);
            Assert.GreaterOrEqual(marks, 15);
            Assert.AreEqual(3, shapes.Count);
            yield return WaitFor(() => Run.Stage != SiegeStage.Event, 20f, 10f);

            yield return IntoEvent(SiegeEventKind.Farming, 10);
            Stealthed.Apply(Me.gameObject, 100000f);
            var from = new Dictionary<SiegeEnemy, Vector3>();
            yield return WaitFor(() => Run.StageRemaining < 30f, 20f, 5f);
            foreach (SiegeEnemy e in SiegeEnemy.All) from[e] = e.transform.position;
            Assert.Greater(from.Count, 10);
            yield return WaitFor(() => Run.StageRemaining < 27f, 20f, 5f);
            int moved = 0;
            foreach (KeyValuePair<SiegeEnemy, Vector3> e in from)
            {
                Assert.IsFalse(e.Key.Attacking);
                Assert.IsTrue(SiegeMap.Inside(e.Key.transform.position, e.Key.Radius));
                if (Vector3.Distance(e.Key.transform.position, e.Value) > 0.5f) moved++;
            }
            Assert.Greater(moved, from.Count / 2);
        }

        // With two in the arena both are aimed at, wherever they stand; somebody who isn't in it is left alone.
        [UnityTest, Timeout(120000)]
        public IEnumerator EverybodyInTheArena_IsAimedAt_AndNobodyOutsideIt()
        {
            yield return StartRun();
            NetPlayer friend = AddFriend(77);
            yield return IntoEvent(SiegeEventKind.Survival, 4);
            Me.Health.Invulnerable = true;
            Vector3 centre = SiegeArenas.Centre(SiegeArenas.Common);
            int mine = 0, theirs = 0, both = 0;
            StandAt(centre + Vector3.left * 12f);
            friend.transform.position = centre + Vector3.right * 12f;
            yield return WaitFor(() =>
            {
                List<HazardSpec> fresh = Look();
                bool here = fresh.Exists(s => s.Contains(Me.transform.position)), there = fresh.Exists(s => s.Contains(friend.transform.position));
                if (here) mine++;
                if (there) theirs++;
                if (here && there) both++;
                return Run.StageRemaining < 30f;
            }, 25f, 5f);
            Debug.Log($"[report] two players in 30 s: marks on one {mine}, on the other {theirs}, on both at once {both}");
            // The order of its attacks is shuffled: 4 to 9 marks on each have been seen, and 3 to 5 on both.
            Assert.GreaterOrEqual(mine, 3);
            Assert.GreaterOrEqual(theirs, 3);
            Assert.GreaterOrEqual(both, 2);

            friend.transform.position = new Vector3(4f, 0f, 0f);
            yield return WaitFor(() =>
            {
                foreach (HazardSpec spec in Look()) Assert.AreEqual(SiegeArenas.Common, SiegeArenas.At(spec.Origin));
                return !Run.EventFighting;
            }, 25f, 5f);
        }

        // --- The stragglers ----------------------------------------------------------------------------------------------------------

        [UnityTest, Timeout(120000)]
        public IEnumerator Stragglers_ComeAtThePlayerFromEverySide_AndNeverLeaveTheArena()
        {
            yield return StartRun();
            yield return IntoEvent(SiegeEventKind.Farming, 10);
            Me.Health.SetRunMaxHealth(20000f);
            float worst = 0f, shrine = Run.Shrine.Current;
            int blows = 0;
            Me.Health.DamageTaken += (dealt, _) => { worst = Mathf.Max(worst, dealt); blows++; };
            var since = new Dictionary<SiegeEnemy, float>();
            Vector3 centre = SiegeArenas.Centre(SiegeArenas.Common);
            bool moved = false;
            yield return WaitFor(() =>
            {
                Assert.LessOrEqual(SiegeEnemy.All.Count, SiegeEventTuning.FarmingAlive);
                foreach (SiegeEnemy e in SiegeEnemy.All)
                {
                    Assert.IsTrue(SiegeMap.Inside(e.transform.position, e.Radius));
                    Assert.AreEqual(SiegeArenas.Common, SiegeArenas.At(e.transform.position));
                    if (!since.ContainsKey(e)) since[e] = Time.time;
                }
                foreach (HazardSpec spec in Look())
                {
                    Assert.GreaterOrEqual(spec.Windup, 0.8f);
                    Assert.Less(Vector3.Distance(spec.Origin, Me.transform.position), 3f, "it swung at nobody");
                }
                // Halfway the player goes to the edge, where there is less room to stand round them.
                if (!moved && Run.StageRemaining < 22f)
                {
                    Assert.Greater(SiegeEnemy.All.Count, 15);
                    AssertSpread(since, 4);
                    moved = true;
                    StandAt(centre + Vector3.right * 16f);
                }
                return Run.StageRemaining < 8f;
            }, 25f, 5f);
            AssertSpread(since, 2);
            Debug.Log($"[report] stragglers on wave 10: {blows} blows of at most {worst:0.0} in 37 s on somebody who only stands there");
            Assert.Greater(blows, 10);
            Assert.LessOrEqual(worst, 3.4f * Run.EnemyDamageScale);
            Assert.AreEqual(shrine, Run.Shrine.Current);
        }

        // Whoever has been there for a while has reached the player, and they stand beside each other, on this many sides.
        static void AssertSpread(Dictionary<SiegeEnemy, float> since, int sides)
        {
            Vector3 me = Me.transform.position;
            var quarters = new HashSet<int>();
            int heaped = 0;
            foreach (SiegeEnemy e in SiegeEnemy.All)
            {
                Vector3 to = e.transform.position - me;
                quarters.Add((to.x > 0f ? 1 : 0) + (to.z > 0f ? 2 : 0));
                if (Time.time - since[e] > 12f) Assert.Less(to.magnitude, 6f, "it is stuck somewhere");
                foreach (SiegeEnemy other in SiegeEnemy.All)
                    if (other.Id > e.Id && Vector3.Distance(other.transform.position, e.transform.position) < 0.35f) heaped++;
            }
            Assert.GreaterOrEqual(quarters.Count, sides);
            // They push each other apart, but not at once: a few of a full crowd are always just settling.
            Assert.LessOrEqual(heaped, SiegeEnemy.All.Count / 3, "they stand in a heap");
        }

        // A player who stands in the middle and lands a hit every 0.45 seconds, on one enemy or on two that stand together. Whoever
        // clears the waves by then does the latter at least.
        [UnityTest, Timeout(120000)]
        public IEnumerator HowManyAreKilled_FollowsFromTheDamage([Values(35f, 47f, 60f)] float dps, [Values(1, 2)] int targets)
        {
            const float Every = 0.45f;
            yield return StartRun();
            yield return IntoEvent(SiegeEventKind.Farming, 10);
            StandAt(SiegeArenas.Centre(SiegeArenas.Common));
            Me.Health.SetRunMaxHealth(20000f);
            float next = Time.time, taken = 0f, left = 0f;
            int alive = SiegeEventTuning.FarmingCount(1), most = 0;
            Me.Health.DamageTaken += (dealt, _) => taken += dealt;
            Time.timeScale = 6f;
            for (float end = Time.realtimeSinceStartup + 40f; Run.EventFighting && Time.realtimeSinceStartup < end;)
            {
                // Kills bring levels, and those put the maximum health of this wave back.
                Me.Health.HealPermanent(10000f, null);
                left = Run.StageRemaining;
                alive = Run.EventLeft;
                most = Mathf.Max(most, SiegeEnemy.All.Count);
                for (; Time.time >= next; next += Every)
                {
                    SiegeEnemy near = null;
                    foreach (SiegeEnemy e in SiegeEnemy.All)
                        if (!e.Health.IsDead && Vector3.Distance(e.transform.position, Me.transform.position) < 9f
                            && (near == null || (e.transform.position - Me.transform.position).sqrMagnitude < (near.transform.position - Me.transform.position).sqrMagnitude)) near = e;
                    if (near == null) continue;
                    Vector3 at = near.transform.position;
                    foreach (SiegeEnemy e in SiegeEnemy.All.Where(e => !e.Health.IsDead && Vector3.Distance(e.transform.position, at) < 2f)
                        .OrderBy(e => (e.transform.position - at).sqrMagnitude).Take(targets).ToArray()) e.Health.Strike(Hit.Direct(dps * Every), Me.gameObject, null, true);
                }
                yield return null;
            }
            Time.timeScale = 1f;
            float share = 1f - (float)alive / SiegeEventTuning.FarmingCount(1);
            Debug.Log($"[report] {dps} dps on {targets} on wave 10: {share:P0} killed, {left:0.0} s left, at most {most} alive, {taken:0} damage taken");
            Assert.That(share, Is.InRange(targets > 1 ? 0.9f : dps < 40f ? 0.4f : 0.65f, 1f));
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator EveryStraggler_PaysEveryPlayer_AndTheLastOneEndsIt()
        {
            yield return StartRun();
            NetPlayer friend = AddFriend(77);
            var theirs = friend.gameObject.AddComponent<SiegeHero>();
            yield return IntoEvent(SiegeEventKind.Farming, 10);
            int count = SiegeEventTuning.FarmingCount(2), xp = Hero.Xp, gold = Hero.Gold;
            float all = SiegeEventTuning.WavePay(9) * SiegeEventTuning.FarmingPay * Run.RewardScale;
            Assert.AreEqual(count, Run.EventLeft);
            yield return WaitFor(() => SiegeEnemy.All.Count >= 2);
            Kill(SiegeEnemy.All[0]);
            Kill(SiegeEnemy.All[0]);
            Assert.AreEqual(all * 2f / count, Hero.Gold - gold, 1.01f);
            Assert.Greater(Hero.Gold, gold);
            Assert.AreEqual(Hero.Gold - gold, theirs.Gold, "whoever landed the blow");
            Assert.AreEqual(Hero.Xp - xp, theirs.Xp);
            Object.DestroyImmediate(theirs);

            float left = 0f;
            Time.timeScale = 10f;
            for (float end = Time.realtimeSinceStartup + 20f; Run.EventFighting && Time.realtimeSinceStartup < end;)
            {
                left = Run.StageRemaining;
                KillEverything();
                yield return null;
            }
            Time.timeScale = 1f;
            Assert.AreEqual(SiegeEventPhase.Over, Run.EventPhase);
            Assert.Greater(left, 5f, "nothing was left to wait for");
            Assert.AreEqual(SiegeEventState.Won, Run.Mine.State);
            Assert.AreEqual(all, Hero.Gold - gold, 1.01f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator AFallAmongTheStragglers_StopsNobodysPay()
        {
            yield return StartRun();
            NetPlayer friend = AddFriend(77);
            yield return IntoEvent(SiegeEventKind.Farming, 10);
            yield return WaitFor(() => SiegeEnemy.All.Count >= 3);
            CallSiege("EventPlayerDied", friend);
            Assert.AreEqual(SiegeEventState.Lost, Run.EntrantOf(77).State);
            int gold = Hero.Gold;
            Kill(SiegeEnemy.All[0]);
            Kill(SiegeEnemy.All[0]);
            Assert.IsTrue(Run.EventFighting);
            Assert.Greater(Hero.Gold, gold);

            // The other way round: the one who fell is paid for what the other still kills, and nobody runs at the fallen.
            CallSiege("SetEntrant", 77UL, (SiegeEventState?)SiegeEventState.In, (int?)null);
            Fall(Me);
            Assert.IsTrue(Me.Health.IsDead);
            gold = Hero.Gold;
            yield return WaitFor(() => SiegeEnemy.All.Count >= 3);
            Assert.IsTrue(Run.EventFighting, "the other is still in it");
            Kill(SiegeEnemy.All[0]);
            Kill(SiegeEnemy.All[0]);
            Assert.Greater(Hero.Gold, gold);
            Vector3 centre = SiegeArenas.Centre(SiegeArenas.Common);
            friend.transform.position = centre + Vector3.forward * 12f;
            yield return WaitFor(() => SiegeEnemy.All.Count >= 4);
            var old = new List<SiegeEnemy>(SiegeEnemy.All);
            float until = Time.time + 10f; // from one edge to the other at their pace, and a little more
            yield return WaitFor(() => Time.time > until, 30f, 5f);
            Assert.GreaterOrEqual(old.Count, 3);
            foreach (SiegeEnemy e in old) Assert.Less(Vector3.Distance(e.transform.position, friend.transform.position), 5f, "it ran at somebody else");
        }
    }
}
