using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Player;
using Anathema.Siege;
using NUnit.Framework;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace Anathema.Tests
{
    // What the tests of all themes share: a run without waves of its own, heroes who take any number of blows, and one who gets out
    // of the way as a player would.
    public abstract class SiegeThemesRun : SiegeEventRun
    {
        protected const float Walk = 4.8f, React = 0.35f; // the slowest champion; until somebody sees a mark for what it is
        protected static readonly Vector3 Floor = new Vector3(0f, 0f, -9f);

        protected struct Blow { public NetPlayer On; public float At, Damage; public SiegeEnemy By; }
        protected readonly List<Blow> blows = new List<Blow>();

        void Note(Health victim, float dealt, GameObject source)
        {
            NetPlayer on = NetPlayer.All.FirstOrDefault(p => p != null && p.Health == victim);
            if (on != null) blows.Add(new Blow { On = on, At = Time.time, Damage = dealt, By = source != null ? source.GetComponent<SiegeEnemy>() : null });
        }

        [UnityTearDown]
        public IEnumerator Unhook()
        {
            Time.captureDeltaTime = 0f;
            Health.DamageResolved -= Note;
            yield break;
        }

        protected IEnumerator Ready(SiegeTheme theme, float frame = 1f / 60f)
        {
            blows.Clear();
            yield return StartRun();
            SetSiege("StageEnds", float.MaxValue);
            As(theme);
            Me.GetComponent<MouseAim>().enabled = false;
            Me.GetComponent<PlayerMovement>().enabled = false;
            Me.Health.DamageScale = null;
            Me.Health.Configure(10000000f, SiegeTuning.PlayerTeam);
            Me.gameObject.AddComponent<Shoved>();
            Put(Me, Floor);
            Health.DamageResolved += Note;
            Time.captureDeltaTime = frame;
            yield return null;
        }

        protected static void As(SiegeTheme theme) => SetSiege("GatesDown", (int)theme);

        // Nobody here walks by PlayerMovement, which would carry out what throws or drags them.
        sealed class Shoved : MonoBehaviour
        {
            void Update()
            {
                if (Knockback.TryGetVelocity(gameObject, out Vector3 way)) GetComponent<CharacterController>().Move(way * Time.deltaTime);
            }
        }

        // Another hero, with nobody behind them: only a body to be hit, thrown about and aimed at.
        protected NetPlayer Friend(ulong id, Vector3 at)
        {
            NetPlayer friend = AddFriend(id);
            friend.transform.position = at;
            friend.gameObject.SetActive(true);
            foreach (MonoBehaviour part in friend.GetComponentsInChildren<MonoBehaviour>(true)) if (!(part is Health)) part.enabled = false;
            if (!NetPlayer.All.Contains(friend)) NetPlayer.All.Add(friend);
            friend.gameObject.AddComponent<Shoved>();
            friend.Health.Configure(10000000f, SiegeTuning.PlayerTeam);
            Put(friend, at);
            return friend;
        }

        protected static void Put(NetPlayer p, Vector3 at) =>
            MovementSim.Place(p.GetComponent<CharacterController>(), p.transform, SiegeMap.Keep(at, 0.5f) + Vector3.up * 0.1f);

        protected static Vector3 At(NetPlayer p) => Vector3.ProjectOnPlane(p.transform.position, Vector3.up);
        protected static float Flat(Vector3 a, Vector3 b) => Vector3.ProjectOnPlane(a - b, Vector3.up).magnitude;
        protected static SiegeHazard[] Marks => Object.FindObjectsByType<SiegeHazard>(FindObjectsSortMode.None);

        protected static IEnumerator For(float seconds)
        {
            for (float end = Time.time + seconds; Time.time < end;) yield return null;
        }

        protected static SiegeEnemy Bring(SiegeEnemyKind kind, bool elite, Vector3 at)
        {
            SiegeEnemy e = Run.SpawnEnemy(kind, elite, at, 100000f);
            SetSiege("Stage", SiegeStage.Wave); // not before: a wave without enemies is over at once
            return e;
        }

        protected static void Clear()
        {
            SetSiege("Stage", SiegeStage.Warmup);
            foreach (SiegeEnemy e in SiegeEnemy.All.ToArray())
            {
                e.CallOff();
                Object.DestroyImmediate(e.gameObject);
            }
        }

        // Walks to the nearest spot that none of the marks they have seen for long enough will strike, as far as they can tell by
        // then. Stands and fights while there is nothing to get out of.
        protected sealed class Dodger
        {
            readonly NetPlayer hero;
            readonly Dictionary<SiegeHazard, float> seen = new Dictionary<SiegeHazard, float>();
            readonly List<(HazardSpec spec, float left)> known = new List<(HazardSpec, float)>();

            public bool Melee;       // goes back to the nearest enemy whenever nothing is marked
            public bool OneAtATime;  // only has eyes for the mark that came last

            public Dodger(NetPlayer hero) => this.hero = hero;

            public void Tick(SiegeHazard[] marks)
            {
                known.Clear();
                foreach (SiegeHazard m in marks)
                {
                    if (!seen.TryGetValue(m, out float at)) seen[m] = at = Time.time;
                    if (Time.time - at >= React) known.Add((m.Spec, Mathf.Max(0f, at + m.Spec.Windup - Time.time)));
                }
                if (hero.TryGetComponent(out Knockback _)) return;
                if (known.Count == 0)
                {
                    if (Melee && SiegeEnemy.All.Count > 0) Close(SiegeEnemy.All.OrderBy(e => Flat(e.transform.position, At(hero))).First());
                    return;
                }
                if (OneAtATime) known.RemoveAll(k => k.left < known.Max(other => other.left));
                Vector3 here = At(hero), best = here;
                int cost = Struck(here, here);
                for (float far = 0.4f; cost > 0 && far <= 6f; far += 0.4f)
                    for (int turn = 0; turn < 360; turn += 15)
                    {
                        Vector3 to = here + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * far;
                        if (!SiegeMap.Inside(to, 0.5f) || to.magnitude < SiegeShrine.Radius + 0.8f) continue;
                        int there = Struck(here, to);
                        if (there >= cost || Barred(here, to)) continue; // the nearest of the best
                        cost = there;
                        best = to;
                    }
                hero.GetComponent<CharacterController>().Move(Vector3.ClampMagnitude(best - here, Walk * Time.deltaTime));
            }

            void Close(SiegeEnemy enemy)
            {
                Vector3 to = Vector3.ProjectOnPlane(enemy.transform.position, Vector3.up) - At(hero);
                float far = to.magnitude - 1.8f;
                if (far > 0f) hero.GetComponent<CharacterController>().Move(to.normalized * Mathf.Min(far, Walk * Time.deltaTime));
            }

            // By scenery or another hero.
            bool Barred(Vector3 here, Vector3 to)
            {
                foreach (RaycastHit hit in Physics.SphereCastAll(here + Vector3.up, 0.45f, (to - here).normalized, Flat(here, to), ~(1 << SiegeEnemy.Layer), QueryTriggerInteraction.Ignore))
                    if (!hit.collider.transform.IsChildOf(hero.transform)) return true;
                return false;
            }

            int Struck(Vector3 here, Vector3 to)
            {
                int n = 0;
                foreach ((HazardSpec spec, float left) in known)
                {
                    Vector3 then = Vector3.MoveTowards(here, to, Walk * left);
                    HazardSpec wide = spec;
                    if (spec.Shape == HazardShape.Ring) wide.Width -= 0.1f;
                    if (wide.Contains(then, 0.4f)) n++;
                }
                return n;
            }
        }
    }

    // The themes' attacks where they meet the rest of a run: several heroes at once, and the moment something ends them.
    public class SiegeThemesTogetherTests : SiegeThemesRun
    {
        // Runs before everybody else in a frame.
        [DefaultExecutionOrder(-1000)]
        class First : MonoBehaviour
        {
            public Action Do;
            void Update() => Do?.Invoke();
        }

        public enum Cut { CalledOff, Killed, RunOver }

        // A long frame makes this likely: the mark is full, but its owner is stopped before it goes off. It rests on Unity not
        // updating an object any more once it is destroyed, though it is there until the end of the frame.
        [UnityTest, Timeout(120000)]
        public IEnumerator AMarkThatEndsAsItFills_DoesNotStrike([Values] Cut cut, [Values] bool elite)
        {
            yield return Ready(SiegeTheme.Choir);
            SiegeEnemy brute = Bring(SiegeEnemyKind.Brute, elite, Floor + Vector3.forward * 2f);
            yield return WaitFor(() => Marks.Length > 0);
            SiegeHazard mark = Marks[0];
            float laid = (float)typeof(SiegeHazard).GetField("start", Any).GetValue(mark);
            bool done = false;
            var first = new GameObject("First").AddComponent<First>();
            first.Do = () =>
            {
                if (done || (Time.time - laid) / mark.Spec.Windup < 1f) return; // as it reckons itself, to the frame
                done = true;
                if (cut == Cut.CalledOff) brute.CallOff();
                else if (cut == Cut.Killed) brute.Health.TakeDamage(1e9f, null, true);
                else CallSiege("Finish", false);
            };
            yield return For(mark.Spec.Windup + 0.1f);
            Object.Destroy(first.gameObject);
            Assert.IsTrue(done);
            Assert.IsEmpty(blows);
        }

        // --- Several heroes ---------------------------------------------------------------------------------------------------

        int HitsOn(NetPlayer p) => blows.Count(b => b.On == p);

        [UnityTest, Timeout(120000)]
        public IEnumerator ACharge_StrikesEverybodyInItsLaneOnce_AndNobodyBesideIt([Values] bool elite)
        {
            yield return Ready(SiegeTheme.Hunt);
            Put(Me, Floor);
            NetPlayer behind = Friend(77, Floor + Vector3.right * 2f), beside = Friend(78, Floor + Vector3.back * 2.6f);
            SiegeEnemy brute = Bring(SiegeEnemyKind.Brute, elite, Floor + Vector3.left * 5f);
            yield return WaitFor(() => Marks.Length > 0);
            Assert.AreEqual(HazardShape.Line, Marks[0].Spec.Shape);
            yield return WaitFor(() => brute.Recovering);
            yield return For(0.55f); // to the far end of it, before an elite's second one strikes
            Assert.AreEqual(1, HitsOn(Me));
            Assert.AreEqual(1, HitsOn(behind));
            Assert.AreEqual(0, HitsOn(beside));
            if (!elite) yield break;
            int before = blows.Count;
            yield return For(2f);
            Assert.Greater(blows.Count, before, "nobody was there for the second one");
            foreach (NetPlayer p in NetPlayer.All) Assert.LessOrEqual(HitsOn(p), 2);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator AFan_StrikesOneHeroWithEachLine_AndNobodyInAGap()
        {
            yield return Ready(SiegeTheme.Court);
            Vector3 from = Floor + Vector3.left * 5f;
            const float distance = 7f;
            float spread = CourtMarksmanBrain.Spread(distance);
            Vector3 Around(float turn, float far) => from + Quaternion.Euler(0f, turn, 0f) * Vector3.right * far;
            Put(Me, Around(0f, distance));
            NetPlayer onALine = Friend(77, Around(spread, distance + 0.3f)), inAGap = Friend(78, Around(-spread * 0.5f, distance + 0.3f));
            Bring(SiegeEnemyKind.Marksman, false, from);
            yield return WaitFor(() => Marks.Length > 0);
            Assert.AreEqual(3, Marks.Length);
            yield return For(1.6f);
            Assert.AreEqual(1, HitsOn(Me));
            Assert.AreEqual(1, HitsOn(onALine));
            Assert.AreEqual(0, HitsOn(inAGap));
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ASlamAndItsRing_StrikeEachHeroForWhereTheyStand()
        {
            yield return Ready(SiegeTheme.Court);
            SiegeEnemy brute = Bring(SiegeEnemyKind.Brute, false, Floor + Vector3.left * 2.3f);
            NetPlayer outside = Friend(77, Floor + Vector3.right * 4f), further = Friend(78, Floor + Vector3.right * 6.5f);
            yield return WaitFor(() => Marks.Length > 0);
            yield return For(CourtBruteBrain.SlamTime + CourtBruteBrain.RingTime + 0.2f);
            Assert.AreEqual(2, HitsOn(Me), "the slam throws whoever takes it into the ring");
            Assert.AreEqual(1, HitsOn(outside));
            Assert.AreEqual(0, HitsOn(further));
            Assert.IsTrue(brute.Recovering);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ASweep_DragsEverybodyItHits_AndTheSlamFollows()
        {
            yield return Ready(SiegeTheme.Brood);
            Put(Me, Floor + Vector3.right * 2f);
            NetPlayer friend = Friend(77, Floor + new Vector3(2.2f, 0f, 2.8f));
            SiegeEnemy elite = Bring(SiegeEnemyKind.Brute, true, Floor);
            yield return WaitFor(() => Marks.Length > 0);
            yield return For(1.5f);
            foreach (NetPlayer p in new[] { Me, friend })
            {
                Assert.AreEqual(1, HitsOn(p));
                Assert.Less(Flat(At(p), elite.transform.position), 2.4f);
                Assert.Greater(Flat(At(p), elite.transform.position), 1f);
            }
            yield return For(1.1f);
            Assert.AreEqual(2, HitsOn(Me));
            Assert.AreEqual(2, HitsOn(friend));
        }

        // Ten lobbers and heroes near each other: each is driven about, none is without a way out, and nobody stands idle.
        [UnityTest, Timeout(300000)]
        public IEnumerator Lobs_AtSeveralHeroes_LeaveEachOfThemAWayOut([Values(2, 3)] int heroes, [Values(3f, 6f)] float apart)
        {
            yield return Ready(SiegeTheme.Brood);
            var dodgers = new List<Dodger> { new Dodger(Me) };
            for (int i = 1; i < heroes; i++) dodgers.Add(new Dodger(Friend(76 + (ulong)i, Floor + Quaternion.Euler(0f, i * 60f, 0f) * Vector3.left * apart)));
            for (int i = 0; i < 10; i++) Bring(SiegeEnemyKind.Marksman, false, SiegeMap.Keep(Floor + Quaternion.Euler(0f, i * 36f, 0f) * Vector3.forward * 8f, 0.5f));
            var seen = new HashSet<SiegeHazard>();
            var at = new Dictionary<NetPlayer, int>();
            for (float end = Time.time + 25f; Time.time < end;)
            {
                SiegeHazard[] marks = Marks;
                foreach (SiegeHazard m in marks)
                {
                    if (!seen.Add(m)) continue;
                    NetPlayer near = NetPlayer.All.OrderBy(p => Flat(At(p), m.Spec.Origin)).First();
                    at[near] = at.TryGetValue(near, out int n) ? n + 1 : 1;
                }
                foreach (Dodger d in dodgers) d.Tick(marks);
                yield return null;
            }
            Debug.Log($"[report] ten lobbers, {heroes} heroes {apart} m apart: {seen.Count} lobs ({string.Join(" / ", at.Values)}), hits {string.Join(" / ", NetPlayer.All.Select(HitsOn))}");
            Assert.Greater(seen.Count, 50, "most of them stood idle");
            Assert.AreEqual(0, blows.Count);
        }

        // One theme after the other against heroes who all get out of the way as well as they can. Nobody stands about, and
        // nothing is left behind once the enemies are gone.
        [UnityTest, Timeout(300000)]
        public IEnumerator AMixedPack_FightsThreeHeroes_AndLeavesNoMarks([Values] SiegeTheme theme)
        {
            yield return Ready(theme, 1f / 30f);
            var dodgers = new List<Dodger> { new Dodger(Me), new Dodger(Friend(77, Floor + Vector3.left * 5f)), new Dodger(Friend(78, Floor + Vector3.right * 5f)) };
            for (int i = 0; i < 16; i++)
                Bring(i < 9 ? SiegeEnemyKind.Swarmer : i < 12 ? SiegeEnemyKind.Marksman : SiegeEnemyKind.Brute, i == 15, SiegeMap.Keep(Floor + Quaternion.Euler(0f, i * 137.5f, 0f) * Vector3.forward * 7f, 1.2f));
            var began = SiegeEnemy.All.ToDictionary(e => e, e => Time.time);
            float longest = 0f;
            for (float end = Time.time + 45f; Time.time < end;)
            {
                SiegeHazard[] marks = Marks;
                foreach (Dodger d in dodgers) d.Tick(marks);
                yield return null;
                Run.Shrine.Set(Run.Shrine.Max);
                foreach (SiegeEnemy e in SiegeEnemy.All)
                {
                    Assert.IsTrue(SiegeMap.Inside(e.transform.position, e.Radius - 0.05f), "off the floor");
                    if (e.Attacking || e.Kind == SiegeEnemyKind.Swarmer) began[e] = Time.time; // those may have to wait for a place
                    longest = Mathf.Max(longest, Time.time - began[e]);
                }
            }
            Debug.Log($"[report] {theme}, 16 enemies against three heroes: {blows.Count} hits in 45 s ({string.Join(" / ", NetPlayer.All.Select(HitsOn))}), longest without an attack {longest:0.0} s");
            Assert.Less(longest, 20f);
            foreach (SiegeEnemy e in SiegeEnemy.All.ToArray()) e.Health.TakeDamage(1e12f, null, true);
            Assert.IsEmpty(SiegeEnemy.All);
            yield return null;
            yield return null;
            Assert.IsEmpty(Marks);
            // Bolts already in the air fly on after whoever fired them has fallen, as the Choir's do.
            yield return For(1f);
            int hits = blows.Count;
            yield return For(2f);
            Assert.AreEqual(hits, blows.Count);
        }
    }

    // Court brutes at one hero take turns, for where their rings cross there is no safe ground left to read. The next one's slam
    // begins shortly before the last blow of the one before it (CourtBruteBrain.Overlap).
    public class SiegeCourtTurnTests : SiegeThemesRun
    {
        static readonly FieldInfo owner = typeof(SiegeHazard).GetField("owner", Any), id = typeof(SiegeHazard).GetField("id", Any), start = typeof(SiegeHazard).GetField("start", Any);
        // Still filling: one that has just struck is there until the end of the frame.
        static SiegeHazard[] Filling => Marks.Where(m => SiegeHazard.Pending((int)id.GetValue(m))).ToArray();
        static SiegeEnemy By(SiegeHazard mark) => (SiegeEnemy)owner.GetValue(mark);
        static bool IsSlam(SiegeHazard mark) => mark.Spec.Shape == HazardShape.Circle && mark.Spec.Length == CourtBruteBrain.Slam;

        static float Left(SiegeHazard mark) => (float)start.GetValue(mark) + mark.Spec.Windup - Time.time;
        // Until the pattern this mark belongs to is over.
        static float PatternLeft(SiegeHazard mark) =>
            Left(mark) + (IsSlam(mark) ? CourtBruteBrain.RingTime : 0f) + (By(mark).Elite && mark.Spec.Length != CourtBruteBrain.SecondSlam ? CourtBruteBrain.RingTime : 0f);

        // All within reach of the hero from the start.
        static SiegeEnemy[] Round(int count, bool anElite, Vector3 hero) => Enumerable.Range(0, count)
            .Select(i => Bring(SiegeEnemyKind.Brute, anElite && i == 0, hero + Quaternion.Euler(0f, i * 360f / count, 0f) * Vector3.left * 2.3f)).ToArray();

        // Two of them, one with its pattern begun and the other waiting beside it.
        IEnumerator OneWaits(bool elite, Action<SiegeEnemy, SiegeEnemy> who)
        {
            yield return Ready(SiegeTheme.Court);
            SiegeEnemy[] two = { Bring(SiegeEnemyKind.Brute, elite, Floor + Vector3.left * 2.3f), Bring(SiegeEnemyKind.Brute, elite, Floor + Vector3.right * 2.3f) };
            yield return WaitFor(() => two.Any(e => e.Attacking));
            yield return For(0.1f);
            Assert.AreEqual(1, two.Count(e => e.Attacking), "both at once");
            who(two.First(e => e.Attacking), two.First(e => !e.Attacking));
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator SeveralAtOneHero_StrikeInTurn_AndNobodyIsLeftOut([Values(2, 3, 4)] int count, [Values] bool anElite)
        {
            yield return Ready(SiegeTheme.Court);
            SiegeEnemy[] brutes = Round(count, anElite, Floor);
            var began = brutes.ToDictionary(e => e, e => 0);
            var seen = new HashSet<SiegeHazard>();
            const float Seconds = 60f;
            float earliest = 0f;
            for (float end = Time.time + Seconds; Time.time < end;)
            {
                Put(Me, Floor); // whatever threw them
                yield return null;
                SiegeHazard[] marks = Filling;
                foreach (SiegeHazard mark in marks)
                {
                    if (!IsSlam(mark) || !seen.Add(mark)) continue;
                    began[By(mark)]++;
                    foreach (SiegeHazard other in marks) if (By(other) != By(mark)) earliest = Mathf.Max(earliest, PatternLeft(other));
                }
            }
            Debug.Log($"[report] {count} Court brutes{(anElite ? ", one of them an elite" : "")}, slams in {Seconds} s: {string.Join(" / ", began.Values)}, at most {earliest:0.000} s before the other's end");
            Assert.AreEqual(CourtBruteBrain.Overlap, earliest, 0.04f, "how long before the end of another's pattern the next one begins"); // to a frame or two
            Assert.LessOrEqual(began.Values.Max() - began.Values.Min(), 1, string.Join(" / ", began.Values));
            float round = count * (CourtBruteBrain.SlamTime + CourtBruteBrain.RingTime - CourtBruteBrain.Overlap) + (anElite ? CourtBruteBrain.RingTime : 0f);
            Assert.GreaterOrEqual(began.Values.Min(), Mathf.FloorToInt(Seconds / Mathf.Max(round, CourtBruteBrain.EliteCycle)) - 1, "time lost between two turns");
        }

        // The slowest champion, who sees each mark late and leaves it at the last moment: they stay in the very middle of the safe
        // ground until the ring has struck, and only then walk out of the next one's slam.
        [UnityTest, Timeout(300000)]
        public IEnumerator WhoeverWaitsForEachRing_StillWalksOutOfTheNextSlam([Values(2, 3)] int count, [Values] bool anElite)
        {
            yield return Ready(SiegeTheme.Court);
            Round(count, anElite, Floor);
            var seen = new Dictionary<SiegeHazard, float>();
            int inTheMiddle = 0, hits = 0;
            var how = new List<string>();
            for (float end = Time.time + 60f; Time.time < end;)
            {
                SiegeHazard[] marks = Filling;
                foreach (SiegeHazard mark in marks) if (!seen.ContainsKey(mark)) seen[mark] = Time.time;
                for (; hits < blows.Count; hits++) // what struck is there until the end of the frame
                    how.Add(string.Join(" and ", Marks.Except(marks).Select(m => $"{m.Spec.Shape} {m.Spec.Length} seen for {Time.time - seen[m]:0.00} s, {Flat(m.Spec.Origin, At(Me)):0.00} m from its middle"))
                            + " while " + string.Join(", ", marks.Select(m => $"{m.Spec.Shape} {m.Spec.Length} strikes in {Left(m):0.00} s")));
                SiegeHazard next = marks.Where(m => Time.time - seen[m] >= React).OrderBy(Left).FirstOrDefault();
                if (next != null)
                {
                    Vector3 here = At(Me), middle = Vector3.ProjectOnPlane(next.Spec.Origin, Vector3.up), to = here;
                    if (next.Spec.Shape == HazardShape.Ring)
                    {
                        to = middle;
                        if (Flat(here, middle) < 0.05f && marks.Any(m => m != next && IsSlam(m) && m.Spec.Contains(here))) inTheMiddle++;
                    }
                    else if (next.Spec.Contains(here, 0.4f)) to = middle + (Flat(here, middle) > 0.05f ? here - middle : Floor - middle + Vector3.right * 0.01f).normalized * (next.Spec.Length + 0.45f);
                    Me.GetComponent<CharacterController>().Move(Vector3.ClampMagnitude(to - here, Walk * Time.deltaTime));
                }
                yield return null;
            }
            Debug.Log($"[report] waits for each ring, {count} brutes{(anElite ? ", one of them an elite" : "")}: {seen.Count} marks, {blows.Count} hits, {inTheMiddle} frames in the middle of a ring with the next slam on them");
            Assert.Greater(seen.Count, 40);
            if (!anElite) Assert.Greater(inTheMiddle, 0, "it never came to that"); // whoever has just left an elite's second slam may stand clear
            Assert.AreEqual(0, blows.Count, string.Join("\n", how));
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator FarEnoughApart_NobodyWaits()
        {
            yield return Ready(SiegeTheme.Court);
            const float apart = CourtBruteBrain.Outer + CourtBruteBrain.Slam + 1f;
            Put(Me, Floor + Vector3.left * apart * 0.5f);
            NetPlayer friend = Friend(77, Floor + Vector3.right * apart * 0.5f);
            SiegeEnemy one = Bring(SiegeEnemyKind.Brute, false, At(Me) + Vector3.back * 2.3f), other = Bring(SiegeEnemyKind.Brute, false, At(friend) + Vector3.back * 2.3f);
            yield return WaitFor(() => one.Attacking || other.Attacking);
            yield return For(0.1f);
            Assert.IsTrue(one.Attacking && other.Attacking);
        }

        public enum Cut { Stun, Shove, Death, CalledOff, Gone }

        // In the slam, in the ring, and in an elite's second slam.
        [UnityTest, Timeout(120000)]
        public IEnumerator WhatCutsAPatternShort_FreesTheOther([Values] Cut cut, [Values(0.5f, 1.6f, 2.8f)] float after)
        {
            SiegeEnemy first = null, second = null;
            yield return OneWaits(after > CourtBruteBrain.SlamTime + CourtBruteBrain.RingTime, (a, b) => { first = a; second = b; });
            for (float end = Time.time + after - 0.1f; Time.time < end;)
            {
                Put(Me, Floor);
                yield return null;
                Assert.IsFalse(second.Attacking, "it didn't wait");
            }
            switch (cut)
            {
                case Cut.Stun: Stunned.Apply(first.gameObject, 1f); break;
                case Cut.Shove: Knockback.Apply(first.gameObject, Vector3.forward, 1f, 0.2f); break;
                case Cut.Death: first.Health.TakeDamage(1e9f, null, true); break;
                case Cut.CalledOff: first.CallOff(); break; // it could begin again at once, but it isn't its turn
                case Cut.Gone: Object.DestroyImmediate(first.gameObject); break;
            }
            for (int frame = 0; frame < 3; frame++)
            {
                Put(Me, Floor);
                yield return null;
            }
            Assert.IsTrue(second.Attacking, "still waiting");

            // And no wave is held up by it.
            foreach (SiegeEnemy e in SiegeEnemy.All.ToArray()) e.Health.TakeDamage(1e9f, null, true);
            yield return WaitFor(() => Run.Stage != SiegeStage.Wave);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ASlamTurnedAside_FreesTheOther()
        {
            SiegeEnemy first = null, second = null;
            yield return OneWaits(false, (a, b) => { first = a; second = b; });
            Me.Health.Invulnerable = true;
            yield return WaitFor(() => Stunned.IsStunned(first.gameObject));
            yield return null;
            yield return null;
            yield return null;
            Assert.IsTrue(second.Attacking, "it waited for a ring that never came");
        }

        // Left standing with nobody to strike at, it goes for the shrine like any other.
        [UnityTest, Timeout(120000)]
        public IEnumerator WhoeverWaits_GoesForTheShrine_OnceTheHeroIsGone([Values] bool dead)
        {
            SiegeEnemy second = null;
            yield return OneWaits(false, (a, b) => second = b);
            Vector3 stood = second.transform.position;
            if (dead)
            {
                Friend(77, SiegeMap.Path(1)[1]); // somebody still stands, or the run would be over
                Me.Health.Configure(1000f, SiegeTuning.PlayerTeam);
                Fall(Me);
            }
            else Put(Me, SiegeMap.Path(1)[1]);
            yield return For(1f);
            Assert.Greater(Flat(second.transform.position, stood), 0.8f, "it stands there still");
            Run.Shrine.Set(Run.Shrine.Max);
            yield return WaitFor(() => Run.Shrine.Current < Run.Shrine.Max);
        }

        // There is no ring to read there, so nobody waits: neither for each other nor for a pattern round a hero close by.
        [UnityTest, Timeout(120000)]
        public IEnumerator AtTheShrine_NobodyWaits()
        {
            yield return Ready(SiegeTheme.Court);
            Put(Me, SiegeMap.Path(1)[1]);
            float stand = SiegeShrine.Radius + 1.3f;
            SiegeEnemy one = Bring(SiegeEnemyKind.Brute, false, Vector3.right * stand), other = Bring(SiegeEnemyKind.Brute, false, Vector3.back * stand);
            yield return For(0.3f);
            Assert.IsTrue(one.Attacking && other.Attacking);
            Assert.IsTrue(Marks.All(IsSlam));

            Clear();
            yield return null;
            Put(Me, Vector3.left * 6f);
            SiegeEnemy atHero = Bring(SiegeEnemyKind.Brute, false, Vector3.left * 3.9f);
            yield return For(0.3f);
            Assert.IsTrue(atHero.Attacking);
            SiegeEnemy atShrine = Bring(SiegeEnemyKind.Brute, false, Vector3.right * stand);
            Assert.Greater(Flat(atShrine.transform.position, At(Me)), 8f);
            yield return For(0.3f);
            Assert.IsTrue(atShrine.Attacking, "it waited");
            Vector3 struck = Marks.First(m => By(m) == atShrine).Spec.Origin, pattern = Marks.First(m => By(m) == atHero).Spec.Origin;
            Assert.Less(Flat(struck, pattern), CourtBruteBrain.Outer + CourtBruteBrain.Slam, "too far apart to prove anything");
        }
    }

    // Measured on request (-testFilter Anathema.Tests.SiegeThemeMeasures), without -nographics for the frame time.
    [Explicit]
    public class SiegeThemeMeasures : SiegeThemesRun
    {
        public enum Style { KeepsAway, Melee, MeleeOneAtATime }

        // How often somebody who gets out of the way is hit by several brutes at once.
        [UnityTest, Timeout(1200000)]
        public IEnumerator SeveralBrutes([Values(1, 2, 3)] int count, [Values] bool anElite, [Values] Style style)
        {
            yield return Ready(SiegeTheme.Choir);
            foreach (SiegeTheme theme in new[] { SiegeTheme.Choir, SiegeTheme.Court })
            {
                As(theme);
                int marks = 0, hits = 0, ground = 0;
                float dealt = 0f, scale = 1f;
                const int Goes = 6;
                const float Seconds = 60f;
                for (int go = 0; go < Goes; go++)
                {
                    Clear();
                    Put(Me, Floor);
                    yield return null;
                    var dodger = new Dodger(Me) { Melee = style != Style.KeepsAway, OneAtATime = style == Style.MeleeOneAtATime };
                    var seen = new HashSet<SiegeHazard>();
                    for (int i = 0; i < count; i++)
                    {
                        SiegeEnemy e = Bring(SiegeEnemyKind.Brute, anElite && i == 0, SiegeMap.Keep(Floor + Quaternion.Euler(0f, go * 25f + i * 360f / count, 0f) * Vector3.back * (3f + i * 0.9f + go * 0.3f), 1.2f));
                        scale = Run.DamageScaleOf(e);
                    }
                    int before = blows.Count;
                    for (float end = Time.time + Seconds; Time.time < end;)
                    {
                        SiegeHazard[] now = Marks;
                        foreach (SiegeHazard m in now) if (seen.Add(m)) marks++;
                        if (now.Length > 1) ground++;
                        dodger.Tick(now);
                        Run.Shrine.Set(Run.Shrine.Max);
                        yield return null;
                    }
                    hits += blows.Count - before;
                    dealt += blows.Skip(before).Sum(b => b.Damage) / scale;
                }
                float minutes = Goes * Seconds / 60f;
                Debug.Log($"[report] {style}: {theme}, {count} brutes{(anElite ? ", one of them an elite" : "")}: {marks / minutes:0.0} marks and {hits / minutes:0.0} hits a minute ({(float)hits / marks:P1} of the marks), "
                          + $"{dealt / Goes / Seconds:0.0} damage a second, two or more marks at once {ground / (Goes * Seconds * 60f):P0} of the time");
            }
        }

        // Frame time and memory with sixty enemies who walk after a hero and strike at them.
        [UnityTest, Timeout(1200000)]
        public IEnumerator SixtyFighting()
        {
            yield return Ready(SiegeTheme.Choir, 0f);
            var target = new RenderTexture(1920, 1080, 24) { antiAliasing = 4 };
            Camera.main.targetTexture = target;
            var pixel = new Texture2D(1, 1, TextureFormat.RGB24, false);
            using ProfilerRecorder memory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            var times = new Dictionary<string, List<float>>();
            var bytes = new Dictionary<string, List<long>>();
            var watch = new Stopwatch();
            for (int round = 0; round < 5; round++)
                for (int which = -1; which < SiegeThemes.All.Length; which++)
                {
                    var theme = (SiegeTheme)Mathf.Max(0, which);
                    string name = which < 0 ? "nobody" : theme.ToString();
                    As(theme);
                    Clear();
                    float angle = 0f;
                    Put(Me, Vector3.right * 8f);
                    for (int i = 0; which >= 0 && i < 60; i++)
                        Bring(i % 10 == 0 ? SiegeEnemyKind.Brute : i % 10 == 1 ? SiegeEnemyKind.Marksman : SiegeEnemyKind.Swarmer, i % 30 == 0,
                            SiegeMap.Keep(At(Me) + Quaternion.Euler(0f, i * 137.5f, 0f) * Vector3.forward * (2.5f + Mathf.Sqrt(i) * 0.75f), 1.2f));
                    if (!times.ContainsKey(name))
                    {
                        times[name] = new List<float>();
                        bytes[name] = new List<long>();
                    }
                    float begun = Time.time;
                    int marks = 0, frames = 0;
                    for (float end = Time.time + 10f; Time.time < end;)
                    {
                        // Two seconds on foot, two standing: half of them walk, half of them strike.
                        if ((Time.time - begun) % 4f < 2f) angle += Walk / 8f * Time.deltaTime;
                        Put(Me, new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 8f);
                        Run.Shrine.Set(Run.Shrine.Max);
                        blows.Clear();
                        watch.Restart();
                        yield return null;
                        RenderTexture.active = target;
                        pixel.ReadPixels(new Rect(0f, 0f, 1f, 1f), 0, 0); // waits for the graphics card
                        RenderTexture.active = null;
                        if (Time.time < begun + 2f) continue;
                        times[name].Add((float)watch.Elapsed.TotalMilliseconds);
                        bytes[name].Add(memory.LastValue);
                        frames++;
                        marks += SiegeEnemy.All.Count(e => e.Attacking);
                    }
                    if (which >= 0) Debug.Log($"[report] round {round}, {name}: {frames} frames, {marks / (float)Mathf.Max(1, frames):0.0} attacks at once");
                }
            Camera.main.targetTexture = null;
            foreach (string name in times.Keys)
            {
                List<float> t = times[name].OrderBy(x => x).ToList();
                List<long> b = bytes[name].OrderBy(x => x).ToList();
                Debug.Log($"[report] {name}: median {t[t.Count / 2]:0.00} ms, 90% under {t[t.Count * 9 / 10]:0.00}, 99% under {t[t.Count * 99 / 100]:0.00}; "
                          + $"memory a frame: median {b[b.Count / 2]} B, mean {b.Average():0} B, least {b[0]} B, 99% under {b[b.Count * 99 / 100]} B");
            }
        }
    }
}
