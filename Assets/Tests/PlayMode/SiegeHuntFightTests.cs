using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Player;
using Anathema.Siege;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Anathema.Tests
{
    // How the Wild Hunt fights: the spring, the two shots and the charge, against a hero who stands, steps aside or runs, and
    // against the shrine. In a real solo run, with game time per frame fixed so that slow machines see the same.
    public class SiegeHuntFightTests : SiegeEventRun
    {
        protected static readonly Vector3 OpenFloor = new Vector3(0f, 0f, -9f), Shop = new Vector3(-26.5f, 0f, 1f);
        const float Walking = 4.8f; // the slowest champion

        public enum Who { Swarmer, Marksman, Brute, Elite }
        static SiegeEnemyKind KindOf(Who who) => who == Who.Elite ? SiegeEnemyKind.Brute : (SiegeEnemyKind)who;
        static float StartOf(Who who) => who == Who.Swarmer ? 3f : who == Who.Marksman ? 8f : 6f;

        [UnityTearDown]
        public IEnumerator Frames()
        {
            Time.captureDeltaTime = 0f;
            yield break;
        }

        protected static void Put(Vector3 at) => MovementSim.Place(Me.GetComponent<CharacterController>(), Me.transform, at + Vector3.up * 0.1f);
        static float Flat(Vector3 a, Vector3 b)
        {
            a.y = b.y = 0f;
            return Vector3.Distance(a, b);
        }

        // A run in which the Hunt attacks and only what a test brings is there. The hero can take anything.
        protected IEnumerator Hunt(float frame = 1f / 60f, SiegeTheme theme = SiegeTheme.Hunt)
        {
            yield return StartRun();
            SetSiege("StageEnds", float.MaxValue);
            SetSiege("GatesDown", (int)theme);
            Me.GetComponent<MouseAim>().enabled = false;
            Me.Health.DamageScale = null;
            Me.Health.Configure(10000000f, SiegeTuning.PlayerTeam);
            Put(OpenFloor);
            Time.captureDeltaTime = frame;
            yield return null;
        }

        protected static SiegeEnemy Bring(Who who, Vector3 at)
        {
            SiegeEnemy e = Run.SpawnEnemy(KindOf(who), who == Who.Elite, at, 1000f);
            e.Face(Me.transform.position);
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

        static SiegeHazard[] Marks => Object.FindObjectsByType<SiegeHazard>(FindObjectsSortMode.None);

        // Measured over whole cycles: from the first blow to the last, without that one.
        static float PerSecond(List<(float at, float amount)> blows) =>
            blows.Count < 3 ? 0f : blows.Take(blows.Count - 1).Sum(b => b.amount) / (blows[blows.Count - 1].at - blows[0].at);

        // --- Threat -----------------------------------------------------------------------------------------------------------

        IEnumerator Threat(Who who, bool shrine, List<(float, float)> blows)
        {
            Clear();
            Put(shrine ? Shop : OpenFloor);
            yield return null;
            SiegeEnemy e = Bring(who, shrine ? new Vector3(0f, 0f, -8f) : OpenFloor + new Vector3(1f, 0f, 0.3f).normalized * StartOf(who));
            float scale = shrine ? SiegeTuning.ShrineDamageScale(Run.StrengthWave, false) : Run.DamageScaleOf(e);
            void Note(Health victim, float dealt, GameObject source)
            {
                if (source == e.gameObject && victim == Me.Health) blows.Add((Time.time, dealt / scale));
            }
            Health.DamageResolved += Note;
            Run.Shrine.Set(Run.Shrine.Max);
            for (float end = Time.time + 40f, had = Run.Shrine.Current; Time.time < end;)
            {
                yield return null;
                if (!shrine)
                {
                    if (Flat(Me.transform.position, OpenFloor) > 5f) Put(OpenFloor); // thrown about, but not into the scenery
                    continue;
                }
                if (Run.Shrine.Current < had - 0.001f) blows.Add((Time.time, (had - Run.Shrine.Current) / scale));
                if (Run.Shrine.Current < Run.Shrine.Max * 0.5f) Run.Shrine.Set(Run.Shrine.Max);
                had = Run.Shrine.Current;
            }
            Health.DamageResolved -= Note;
        }

        // The brutes do less than the Choir's to somebody who only stands there, the elite by a third. A charge comes from further off and
        // covers more ground than a slam, and an elite's second one follows at once, so heroes who fought and dodged were hit more often.
        [UnityTest, Timeout(300000)]
        public IEnumerator AHeroWhoStandsThere_TakesAsMuchAsIntended([Values] Who who)
        {
            yield return Hunt();
            var blows = new List<(float, float)>();
            yield return Threat(who, false, blows);
            float hunt = PerSecond(blows);
            string took = string.Join(" ", blows.Take(8).Select(b => $"{b.Item1:0.00}:{b.Item2:0.0}"));
            SetSiege("GatesDown", 0);
            blows.Clear();
            yield return Threat(who, false, blows);
            float choir = PerSecond(blows);
            Debug.Log($"[report] {who} on a hero: {hunt:0.00} a second against {choir:0.00} ({hunt / choir - 1f:+0%;-0%}); {took}");
            float expected = who == Who.Swarmer ? 4.3f / 1.3f : who == Who.Marksman ? 14f / 2.85f : who == Who.Brute ? 28f / 2.8f : 36f * SiegeTuning.EliteDamage / 4.75f;
            Assert.AreEqual(1f, hunt / expected, 0.07f);
            float usual = who == Who.Swarmer ? 4f / 1.2f : who == Who.Marksman ? 12f / 2.5f : who == Who.Brute ? 12f : 12f * SiegeTuning.EliteDamage;
            Assert.AreEqual(1f, choir / usual, 0.15f, "the measure itself");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator WithNobodyNear_TheyWearTheShrineDown_AsTheChoirDoes([Values] Who who)
        {
            yield return Hunt();
            var blows = new List<(float, float)>();
            yield return Threat(who, true, blows);
            float hunt = PerSecond(blows);
            SetSiege("GatesDown", 0);
            blows.Clear();
            yield return Threat(who, true, blows);
            float choir = PerSecond(blows);
            Debug.Log($"[report] {who} on the shrine: {hunt:0.00} a second against {choir:0.00} ({hunt / choir - 1f:+0%;-0%})");
            Assert.Greater(choir, 0f);
            Assert.AreEqual(1f, hunt / choir, 0.1f);
        }

        // --- Getting out of the way ---------------------------------------------------------------------------------------------

        // Steps aside from every lane at a walk, a quarter of a second after it appeared, to whichever side leads back to the open.
        [UnityTest, Timeout(300000)]
        public IEnumerator SteppingAside_AvoidsAllOfIt([Values] Who who, [Values(1f / 60f, 0.2f)] float frame)
        {
            yield return Hunt(frame);
            Me.GetComponent<PlayerMovement>().enabled = false;
            SiegeEnemy e = Bring(who, OpenFloor + Vector3.right * StartOf(who));
            var seen = new Dictionary<SiegeHazard, (float at, Vector3 way)>();
            int hits = 0;
            void Note(Health victim, float dealt, GameObject source) => hits += victim == Me.Health ? 1 : 0;
            Health.DamageResolved += Note;
            SiegeHazard from = null;
            for (float end = Time.time + 30f; Time.time < end;)
            {
                foreach (SiegeHazard mark in Marks)
                {
                    if (seen.ContainsKey(mark)) continue;
                    Vector3 side = Vector3.Cross(Vector3.up, mark.Spec.Direction).normalized;
                    if (mark.Spec.Shape != HazardShape.Line) side = mark.Spec.Direction.normalized; // out of a cone's reach
                    else if (Vector3.Dot(side, OpenFloor - Me.transform.position) < 0f) side = -side;
                    seen[mark] = (Time.time, side);
                    from = mark;
                }
                if (from != null)
                {
                    (float at, Vector3 way) = seen[from];
                    if (Time.time - at >= 0.25f && Time.time - at < 0.65f) Put(SiegeMap.Keep(Me.transform.position + way * Walking * Mathf.Min(Time.deltaTime, 0.4f), 0.5f));
                }
                yield return null;
            }
            Health.DamageResolved -= Note;
            Debug.Log($"[report] {who} at {1f / frame:0} frames a second: {seen.Count} marks, {hits} hits");
            Assert.Greater(seen.Count, 7);
            Assert.AreEqual(0, hits);
        }

        // A few swarmers at the heels of somebody who only walks on, down the longest way there is.
        [UnityTest, Timeout(120000)]
        public IEnumerator AHeroWhoWalksOn_ShakesOffAFewSwarmers()
        {
            yield return Hunt();
            Me.GetComponent<PlayerMovement>().enabled = false;
            Vector3 lane = SiegeMap.Path(0)[1].normalized;
            Vector3 at = lane * 5f;
            Put(at);
            for (int i = 0; i < 4; i++) Bring(Who.Swarmer, at - lane * 2.5f + Vector3.right * (i - 1.5f) * 1f);
            int hits = 0, sprang = 0;
            void Note(Health victim, float dealt, GameObject source) => hits += victim == Me.Health ? 1 : 0;
            Health.DamageResolved += Note;
            var seen = new HashSet<SiegeHazard>();
            for (float gone = 0f; gone < 20f; gone += Walking * Time.deltaTime)
            {
                yield return null;
                Put(at + lane * gone);
                foreach (SiegeHazard mark in Marks) if (seen.Add(mark)) sprang++;
            }
            Health.DamageResolved -= Note;
            float nearest = SiegeEnemy.All.Min(e => Flat(e.transform.position, Me.transform.position));
            Debug.Log($"[report] walking on for 20 m: {sprang} springs, {hits} hits, the nearest is {nearest:0.0} m behind");
            Assert.GreaterOrEqual(sprang, 2, "they never tried");
            Assert.AreEqual(0, hits);
            Assert.Greater(nearest, 5f);
        }

        // --- Moving with the blow -----------------------------------------------------------------------------------------------

        // Down the lane, never past its marked end, off the floor, into the shrine or, as a swarmer, into the hero; even when a
        // frame takes as long as the whole spring.
        [UnityTest, Timeout(300000)]
        public IEnumerator ASpringAndACharge_EndWhereTheyWereMarked([Values(Who.Swarmer, Who.Brute, Who.Elite)] Who who, [Values(1f / 60f, 0.1f, 0.2f)] float frame)
        {
            yield return Hunt(frame);
            var random = new System.Random(5);
            int began = 0, moved = 0;
            for (int turn = 0; turn < 25; turn++)
            {
                Clear();
                // All round the shrine, so scenery, the shrine and the edge all get in the way at some time.
                Vector3 hero = Quaternion.Euler(0f, turn * 77f, 0f) * Vector3.forward * (4f + turn % 5 * 2.9f);
                Put(hero);
                float start = who == Who.Swarmer ? 3f : 4f + turn % 4;
                Vector3 from = SiegeMap.Keep(hero + Quaternion.Euler(0f, random.Next(360), 0f) * Vector3.forward * start, 1.1f);
                if (from.magnitude < 3.5f) continue;
                yield return null;
                SiegeEnemy e = Bring(who, from);
                Vector3 was = e.transform.position;
                SiegeHazard mark = null;
                HazardSpec lane = default;
                Vector3 begun = default;
                for (float end = Time.time + 4f; Time.time < end;)
                {
                    yield return null;
                    SiegeHazard next = Marks.FirstOrDefault(m => m != mark && m.Spec.Shape == HazardShape.Line);
                    if (next != null)
                    {
                        mark = next;
                        lane = next.Spec;
                        begun = e.transform.position;
                        began++;
                    }
                    Vector3 at = e.transform.position;
                    Assert.IsTrue(SiegeMap.Inside(at, e.Radius - 0.05f), "off the floor at " + at);
                    Assert.Greater(at.magnitude, SiegeShrine.Radius + (who == Who.Swarmer ? 0.3f : 0.7f), "in the shrine");
                    if (lane.Length > 0f && (e.Attacking || e.Recovering) && (at - was).magnitude > 0.001f)
                    {
                        moved++;
                        float along = Vector3.Dot(at - lane.Origin, lane.Direction);
                        float aside = (at - lane.Origin - lane.Direction * along).magnitude;
                        Assert.LessOrEqual(along + e.Radius, lane.Length + 0.05f, "past the marked end");
                        Assert.Less(aside, 0.05f, "beside the lane");
                        if (who == Who.Swarmer) Assert.Greater(Flat(at, Me.transform.position), 0.98f, "in the hero");
                    }
                    was = at;
                }
            }
            Debug.Log($"[report] {who} at {1f / frame:0} frames a second: {began} lanes, {moved} frames in motion down them");
            Assert.Greater(began, 10);
            Assert.Greater(moved, 8);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ASwarmer_StopsShortOfAHeroWhoComesToMeetIt()
        {
            yield return Hunt();
            Me.GetComponent<PlayerMovement>().enabled = false;
            SiegeEnemy e = Bring(Who.Swarmer, OpenFloor + Vector3.right * 3.1f);
            yield return WaitFor(() => e.Attacking);
            Vector3 meets = e.transform.position + Vector3.left * 1.6f;
            Put(meets);
            float nearest = float.MaxValue;
            for (float end = Time.time + 1f; Time.time < end; nearest = Mathf.Min(nearest, Flat(e.transform.position, meets))) yield return null;
            Assert.AreEqual(1f, nearest, 0.05f);
        }

        // --- What stops them ------------------------------------------------------------------------------------------------------

        public enum Cut { Stun, Silence, Shove, Root, Death, CalledOff }

        [UnityTest, Timeout(120000)]
        public IEnumerator WhatStopsThem_EndsTheAttack([Values] Who who, [Values] Cut cut)
        {
            yield return Hunt();
            SiegeEnemy e = Bring(who, OpenFloor + Vector3.right * StartOf(who));
            yield return WaitFor(() => e.Attacking);
            yield return new WaitForSeconds(0.2f);
            int hits = 0;
            void Note(Health victim, float dealt, GameObject source) => hits += victim == Me.Health ? 1 : 0;
            Health.DamageResolved += Note;
            Vector3 was = e.transform.position;
            Do(e, cut);
            yield return null;
            yield return null;
            if (who == Who.Marksman && cut == Cut.Root) Assert.IsTrue(e.Attacking, "it shoots without its feet");
            else Assert.IsEmpty(Marks, "still marked");
            for (float end = Time.time + 1f; Time.time < end;)
            {
                yield return null;
                if (e == null) break;
                // Silenced or shoved it may still walk.
                Assert.Less(Flat(e.transform.position, was), SiegeTuning.SpeedOf(e.Kind, e.Theme) * Time.deltaTime * 2.5f + 0.1f, "it went on");
                was = e.transform.position;
            }
            Health.DamageResolved -= Note;
            if (who == Who.Marksman && cut == Cut.Root) yield break;
            Assert.AreEqual(0, hits);
        }

        static void Do(SiegeEnemy e, Cut cut)
        {
            switch (cut)
            {
                case Cut.Stun: Stunned.Apply(e.gameObject, 2f); break;
                case Cut.Silence: Silenced.Apply(e.gameObject, 2f); break;
                case Cut.Shove: Knockback.Apply(e.gameObject, Vector3.forward, 0.5f, 0.1f); break;
                case Cut.Root: Rooted.Apply(e.gameObject, 2f); break;
                case Cut.Death: e.Health.TakeDamage(1e9f, null, true); break;
                case Cut.CalledOff: 
                    e.CallOff();
                    e.enabled = false; // as it is, off the field
                    break;
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator WhatStopsABrute_StopsItsCharge([Values(Who.Brute, Who.Elite)] Who who, [Values] Cut cut)
        {
            yield return Hunt();
            SiegeEnemy e = Bring(who, OpenFloor + Vector3.right * 8f);
            yield return WaitFor(() => e.Attacking);
            Vector3 from = e.transform.position;
            yield return WaitFor(() => Flat(e.transform.position, from) > 2f);
            Vector3 at = e.transform.position;
            Do(e, cut);
            for (float end = Time.time + 0.6f; Time.time < end;)
            {
                yield return null;
                if (e == null) break; // fallen and gone
                Assert.Less(Flat(e.transform.position, at), 1.1f, "it ran on");
            }
            Assert.Less(Flat(Me.transform.position, OpenFloor), 0.2f, "the hero was thrown");
        }

        // Turned aside, as any heavy blow: here by a hero nothing can hurt.
        [UnityTest, Timeout(120000)]
        public IEnumerator ACounteredCharge_LeavesTheBruteStunned([Values(Who.Brute, Who.Elite)] Who who)
        {
            yield return Hunt();
            Me.Health.Invulnerable = true;
            SiegeEnemy e = Bring(who, OpenFloor + Vector3.right * 6f);
            yield return WaitFor(() => Stunned.IsStunned(e.gameObject));
            yield return null;
            Vector3 at = e.transform.position;
            Assert.Less(Flat(at, Me.transform.position), 2.5f, "it isn't next to who turned it aside");
            for (float end = Time.time + 0.5f; Time.time < end;) yield return null;
            Assert.Less(Flat(e.transform.position, at), 0.1f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ACharge_ThrowsTheHeroAside_Once_AndAnElitesComesBack([Values(Who.Brute, Who.Elite)] Who who)
        {
            yield return Hunt();
            var blows = new List<(float at, float amount)>();
            void Note(Health victim, float dealt, GameObject source) { if (victim == Me.Health) blows.Add((Time.time, dealt)); }
            Health.DamageResolved += Note;
            SiegeEnemy e = Bring(who, OpenFloor + Vector3.right * 6f);
            float scale = Run.DamageScaleOf(e);
            yield return WaitFor(() => blows.Count == 1);
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(1, blows.Count);
            Assert.AreEqual((who == Who.Elite ? 18f * SiegeTuning.EliteDamage : 28f) * scale, blows[0].amount, 0.01f);
            Assert.Greater(Mathf.Abs(Me.transform.position.z - OpenFloor.z), 2f, "not out of the lane");
            float open = 0f, hit = who == Who.Elite ? 2 : 1;
            yield return WaitFor(() => blows.Count == hit);
            // From the moment it has come to rest until its next mark.
            Vector3 was = e.transform.position;
            for (float end = Time.time + 6f; Time.time < end && !e.Attacking; was = e.transform.position)
            {
                yield return null;
                if (Flat(e.transform.position, was) < 0.001f) open += Time.deltaTime;
            }
            Health.DamageResolved -= Note;
            Debug.Log($"[report] {who} stands open for {open:0.00} s");
            Assert.Greater(open, 1.2f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TooClose_ABruteGores()
        {
            yield return Hunt();
            SiegeEnemy e = Bring(Who.Brute, OpenFloor + Vector3.right * 2f);
            yield return WaitFor(() => e.Attacking);
            Assert.AreEqual(HazardShape.Cone, Marks.Single().Spec.Shape);
            Assert.AreEqual(HazardSpec.Heavy, Marks.Single().Spec.Tint);
        }

        // --- The marksman's feet ------------------------------------------------------------------------------------------------------

        // Wherever the hero is, close up or running at it, there are always shots, in pairs, and a new place for each pair.
        [UnityTest, Timeout(300000)]
        public IEnumerator AMarksman_ShootsTwice_AndMoves_WhateverTheHeroDoes([Values] bool pressed, [Values(1, 2, 3, 4)] int seed)
        {
            yield return Hunt();
            Me.GetComponent<PlayerMovement>().enabled = !pressed;
            Random.InitState(seed); // it goes to either side
            SiegeEnemy e = Bring(Who.Marksman, OpenFloor + Vector3.right * 7f);
            var lanes = new List<(float at, Vector3 from)>();
            var seen = new HashSet<SiegeHazard>();
            for (float end = Time.time + 40f; Time.time < end;)
            {
                yield return null;
                foreach (SiegeHazard mark in Marks) if (seen.Add(mark)) lanes.Add((Time.time, mark.Spec.Origin));
                if (pressed && Flat(e.transform.position, Me.transform.position) > 1.5f)
                    Put(Me.transform.position + (e.transform.position - Me.transform.position).normalized * Walking * Time.deltaTime);
            }
            var pairs = new List<Vector3>();
            float longest = 0f;
            for (int i = 0; i + 1 < lanes.Count; i += 2)
            {
                Assert.AreEqual(0.85f, lanes[i + 1].at - lanes[i].at, 0.06f, "the second shot of pair " + i / 2);
                if (i > 0) longest = Mathf.Max(longest, lanes[i].at - lanes[i - 1].at);
                pairs.Add(lanes[i].from);
            }
            int moved = Enumerable.Range(1, pairs.Count - 1).Count(i => Flat(pairs[i], pairs[i - 1]) > 1.5f);
            Debug.Log($"[report] marksman, pressed {pressed}: {pairs.Count} pairs in 40 s, a new place for {moved}, at most {longest:0.00} s between two");
            Assert.GreaterOrEqual(pairs.Count, 11);
            Assert.GreaterOrEqual(moved, pairs.Count * 3 / 4);
            Assert.Less(longest, 3f);
        }

        // --- Crowds ---------------------------------------------------------------------------------------------------------------

        static SiegeEnemyKind KindAt(int i) => i % 15 == 3 ? SiegeEnemyKind.Brute : i % 10 == 6 ? SiegeEnemyKind.Marksman : SiegeEnemyKind.Swarmer;

        // Sixty of them out of all gates at the shrine, or twenty-four round a hero: they come to rest, nobody ends up in anybody,
        // nobody has to be freed, and the front row is as full as the Choir's.
        [UnityTest, Timeout(300000)]
        public IEnumerator ACrowd_ComesToRest([Values] bool atTheShrine, [Values(1f / 30f, 0.1f, 0.2f)] float frame)
        {
            yield return Hunt(frame);
            Put(atTheShrine ? Shop : OpenFloor);
            var crowd = new List<SiegeEnemy>();
            var was = new Dictionary<SiegeEnemy, Vector3>();
            var fought = new HashSet<SiegeEnemy>();
            int springs = 0, inEachOther = 0;
            var seen = new HashSet<SiegeHazard>();
            float walked = 0f;

            void Spawn(SiegeEnemyKind kind, Vector3 at)
            {
                SiegeEnemy e = Run.SpawnEnemy(kind, false, at, 1000f);
                SetSiege("Stage", SiegeStage.Wave);
                crowd.Add(e);
                was[e] = e.transform.position;
            }

            IEnumerator For(float seconds)
            {
                for (float end = Time.time + seconds; Time.time < end;)
                {
                    Run.Shrine.Set(Run.Shrine.Max);
                    yield return null;
                    inEachOther = 0;
                    foreach (SiegeHazard mark in Marks) if (seen.Add(mark) && mark.Faint && mark.Spec.Length > 2.2f) springs++;
                    for (int i = 0; i < crowd.Count; i++)
                    {
                        SiegeEnemy e = crowd[i];
                        Vector3 at = e.transform.position;
                        float step = Vector3.Distance(at, was[e]);
                        Assert.Less(step, 14f * Time.deltaTime + 0.1f, $"a {e.Kind} was put from {was[e]} to {at}");
                        Assert.IsTrue(SiegeMap.Inside(at, e.Radius - 0.05f), $"a {e.Kind} left the floor at {at}");
                        if (e.Kind == SiegeEnemyKind.Swarmer) walked += step;
                        was[e] = at;
                        if (e.Attacking) fought.Add(e);
                        for (int j = 0; j < i; j++)
                            if (Vector3.Distance(at, crowd[j].transform.position) < 0.7f * (e.Radius + crowd[j].Radius)) inEachOther++;
                    }
                }
            }

            if (atTheShrine)
            {
                int pack = SiegeTuning.PackSize(Run.Wave);
                for (int i = 0; i < 60;)
                {
                    int lane = i / pack % SiegeMap.Lanes;
                    Vector3 across = Vector3.Cross(Vector3.up, SiegeMap.GateFacing(lane));
                    for (int k = 0; k < pack; k++, i++)
                        Spawn(KindAt(i), SiegeMap.Gate(lane) + across * ((k - (pack - 1) * 0.5f) * SiegeTuning.PackSpacing));
                    yield return For(1f);
                }
                yield return For(28f);
            }
            else
            {
                for (int i = 0; i < 24; i++) Spawn(SiegeEnemyKind.Swarmer, OpenFloor + new Vector3(3f + i / 6 * 1.1f, 0f, (i % 6 - 2.5f) * 1.3f));
                yield return For(10f);
            }
            walked = 0f;
            int most = 0, before = springs;
            for (int i = 0; i < 10; i++)
            {
                yield return For(0.5f);
                most = Mathf.Max(most, inEachOther);
            }
            int swarmers = crowd.Count(e => e.Kind == SiegeEnemyKind.Swarmer), front = fought.Count(e => e.Kind == SiegeEnemyKind.Swarmer);
            Debug.Log($"[report] {(atTheShrine ? "shrine" : "hero")} at {1f / frame:0} frames a second: {front} of {swarmers} swarmers fought, {before} springs and {springs - before} at rest, {walked / 5f / swarmers:0.000} m/s each, {most} pairs in each other");
            Assert.GreaterOrEqual(front, atTheShrine ? 12 : 8, "the ring is not full");
            foreach (SiegeEnemyKind kind in new[] { SiegeEnemyKind.Brute, SiegeEnemyKind.Marksman })
                Assert.AreEqual(crowd.Count(e => e.Kind == kind), fought.Count(e => e.Kind == kind), $"a {kind} never got to do anything");
            Assert.GreaterOrEqual(springs, atTheShrine ? 1 : 3, "springs");
            Assert.Less(walked / 5f / swarmers, 0.15f, "metres a second each, though there is nowhere to go");
            Assert.LessOrEqual(most, !atTheShrine ? 3 : frame < 0.05f ? 6 : 9, "in each other"); // the Choir's: 8 at five frames a second
            Assert.AreEqual(crowd.Count, SiegeEnemy.All.Count);
        }

        // A whole wave as the run sends it, against a hero who only walks round the plaza and strikes nobody. Everything gets to do
        // something, and what the hero takes is reported beside the Choir's.
        [UnityTest, Timeout(300000)]
        public IEnumerator AWave_AgainstAHeroWhoKeepsWalking([Values(SiegeTheme.Choir, SiegeTheme.Hunt)] SiegeTheme theme)
        {
            yield return Hunt(1f / 30f, theme);
            Me.GetComponent<PlayerMovement>().enabled = false;
            SetSiege("Wave", 6);
            SetSiege("BreachMask", SiegeTuning.OpenGates(6));
            SetSiege("StageEnds", 0f);
            yield return WaitFor(() => Run.Stage == SiegeStage.Wave);
            float took = 0f;
            var by = new Dictionary<SiegeEnemyKind, int>();
            void Note(Health victim, float dealt, GameObject source)
            {
                if (victim != Me.Health || source == null || !source.TryGetComponent(out SiegeEnemy e)) return;
                took += dealt / Run.DamageScaleOf(e);
                by[e.Kind] = by.TryGetValue(e.Kind, out int n) ? n + 1 : 1;
            }
            Health.DamageResolved += Note;
            var idle = new Dictionary<SiegeEnemy, float>();
            float worst = 0f;
            for (float end = Time.time + 75f, angle = 0f; Time.time < end;)
            {
                Run.Shrine.Set(Run.Shrine.Max);
                yield return null;
                angle += Walking / 8f * Time.deltaTime;
                Put(new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 8f);
                foreach (SiegeEnemy e in SiegeEnemy.All)
                {
                    if (e.Kind == SiegeEnemyKind.Swarmer) continue; // those may have to wait for a place
                    if (e.Attacking || !idle.ContainsKey(e)) idle[e] = Time.time;
                    else if (e.transform.position.magnitude < 15f) worst = Mathf.Max(worst, Time.time - idle[e]);
                    else idle[e] = Time.time;
                }
            }
            Health.DamageResolved -= Note;
            Debug.Log($"[report] {theme}, a wave of {SiegeEnemy.All.Count} against somebody walking: {took:0} damage in 75 s, by "
                      + string.Join(", ", by.Select(b => $"{b.Value} {b.Key}")) + $"; longest without an attack {worst:0.0} s");
            Assert.Greater(SiegeEnemy.All.Count, 20);
            Assert.Less(worst, 25f);
        }
    }

    // Pictures of each attack while its mark fills, through the game's camera (see SiegeModelShots). Ask for it by name, without -nographics:
    // -testFilter Anathema.Tests.SiegeHuntShots -siegeShots <folder>
    [Explicit]
    public class SiegeHuntShots : SiegeHuntFightTests
    {
        static void Shoot(string name)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "-siegeShots");
            string folder = at >= 0 && at + 1 < args.Length ? args[at + 1] : Path.Combine(Application.persistentDataPath, "SiegeShots");
            Directory.CreateDirectory(folder);
            Camera camera = Camera.main;
            RenderTexture target = RenderTexture.GetTemporary(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4);
            RenderTexture before = camera.targetTexture, active = RenderTexture.active;
            camera.targetTexture = target;
            camera.Render();
            camera.targetTexture = before;
            RenderTexture.active = target;
            var picture = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0f, 0f, 1920f, 1080f), 0, 0);
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(target);
            File.WriteAllBytes(Path.Combine(folder, "Hunt-" + name + ".png"), picture.EncodeToPNG());
            Object.Destroy(picture);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Attacks()
        {
            yield return Hunt();
            for (float end = Time.time + 1.5f; Time.time < end;) yield return null; // the camera follows
            foreach (Who who in new[] { Who.Swarmer, Who.Marksman, Who.Brute, Who.Elite })
            {
                Clear();
                Put(OpenFloor);
                for (float end = Time.time + 1f; Time.time < end;) yield return null;
                int many = who == Who.Swarmer ? 6 : 1;
                for (int i = 0; i < many; i++)
                    Bring(who, OpenFloor + Quaternion.Euler(0f, 100f + i * 60f, 0f) * Vector3.forward * (who == Who.Swarmer ? 3.2f : who == Who.Marksman ? 8f : 7f));
                SiegeEnemy e = SiegeEnemy.All[0];
                yield return WaitFor(() => e.Attacking);
                for (float end = Time.time + (who == Who.Swarmer ? 0.38f : 0.55f); Time.time < end;) yield return null;
                Shoot(who.ToString());
                if (who == Who.Swarmer)
                {
                    for (float end = Time.time + 0.22f; Time.time < end;) yield return null;
                    Shoot("Swarmer-landed");
                }
                if (who < Who.Brute) continue;
                Vector3 from = e.transform.position;
                yield return WaitFor(() => Vector3.Distance(e.transform.position, from) > 4f);
                Shoot(who + "-charging");
                if (who != Who.Elite) continue;
                yield return WaitFor(() => !e.Attacking && !e.Recovering || e.Attacking);
                yield return WaitFor(() => e.Attacking);
                for (float end = Time.time + 0.5f; Time.time < end;) yield return null;
                Shoot("Elite-second");
            }

            Clear();
            Put(OpenFloor);
            for (float end = Time.time + 1f; Time.time < end;) yield return null;
            SiegeEnemy near = Bring(Who.Brute, OpenFloor + Vector3.right * 2.2f);
            yield return WaitFor(() => near.Attacking);
            for (float end = Time.time + 0.6f; Time.time < end;) yield return null;
            Shoot("Brute-gore");
        }
    }
}
