using System;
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
using Object = UnityEngine.Object;

namespace Anathema.Tests
{
    // How the Rift Brood fights, in a real solo run, against what the Choir's same kind does. Time passes in even steps.
    public abstract class SiegeBroodRun : SiegeEventRun
    {
        protected const float Walk = 4.8f; // the slowest champion
        protected static readonly Vector3 Ground = new Vector3(0f, 0f, -9f), Away = new Vector3(-23f, 0f, 1.5f); // open floor; the shop

        protected struct Blow { public float At, Damage; }
        protected readonly List<Blow> blows = new List<Blow>();

        [UnityTearDown]
        public IEnumerator EvenTimeEnds()
        {
            Time.captureDeltaTime = 0f;
            yield break;
        }

        // A wave that lasts as long as whoever the test brings, and a hero sturdy enough for all of it.
        protected IEnumerator Ready(SiegeTheme theme = SiegeTheme.Brood)
        {
            blows.Clear();
            yield return StartRun();
            Me.GetComponent<MouseAim>().enabled = false;
            Me.Health.SetRunMaxHealth(100000f);
            Me.Health.DamageTaken += (dealt, source) => blows.Add(new Blow { At = Time.time, Damage = dealt });
            SetSiege("Wave", 6);
            As(theme);
            Siege<List<SiegeSpawn>>("queue").Clear();
            Time.captureDeltaTime = 1f / 60f;
        }

        protected static void As(SiegeTheme theme) => SetSiege("GatesDown", (int)theme);

        protected static SiegeEnemy Bring(SiegeEnemyKind kind, bool elite, Vector3 at)
        {
            SiegeEnemy e = Run.SpawnEnemy(kind, elite, at, 100000f);
            SetSiege("Stage", SiegeStage.Wave);
            return e;
        }

        protected static void Stand(Vector3 at) => Me.GetComponent<PlayerMovement>().ServerPlace(SiegeMap.Keep(at, 0.5f) + Vector3.up * 0.1f);
        protected static Vector3 Here { get { Vector3 p = Me.transform.position; p.y = 0f; return p; } }
        protected static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0f; return Vector3.Distance(a, b); }
        protected static SiegeHazard[] Marks => Object.FindObjectsByType<SiegeHazard>(FindObjectsSortMode.None);

        protected static IEnumerator For(float seconds)
        {
            for (float end = Time.time + seconds; Time.time < end;) yield return null;
        }

        protected static IEnumerator Until(Func<bool> done, float seconds, string what)
        {
            for (float end = Time.time + seconds; !done() && Time.time < end;) yield return null;
            Assert.IsTrue(done(), what);
        }

        // What a swarmer's blow has left on this wave, as more of them come.
        protected static float Lighter => SiegeTuning.SwarmerStrength(Run.Wave);

        // What reaches the hero from this enemy's blow of `damage`.
        protected static float Reaching(SiegeEnemy e, float damage) =>
            damage * Run.DamageScaleOf(e) * (e.Elite ? SiegeTuning.EliteDamage : 1f) * (1f - Me.Health.EffectiveArmor);
    }

    public class SiegeBroodFightTests : SiegeBroodRun
    {
        static float Close(SiegeEnemyKind kind) => kind == SiegeEnemyKind.Marksman ? 8f : kind == SiegeEnemyKind.Swarmer ? 1.5f : 2.3f;

        // Damage per second to a hero who is put back on the same spot every frame, over whole cycles, before growth and armour.
        IEnumerator Measure(SiegeTheme theme, SiegeEnemyKind kind, bool elite, int blowsInCycle, Action<float> told)
        {
            As(theme);
            Stand(Ground);
            blows.Clear();
            SiegeEnemy e = Bring(kind, elite, Ground + Vector3.back * Close(kind));
            float one = Reaching(e, 1f);
            for (float end = Time.time + 24f; Time.time < end;)
            {
                Stand(Ground);
                yield return null;
            }
            Object.DestroyImmediate(e.gameObject);
            SiegeHazard.ClearAll();
            yield return For(1f);
            int whole = (blows.Count - 1) / blowsInCycle * blowsInCycle;
            Assert.Greater(whole, 3, $"{theme} {kind}: hardly a blow landed");
            told(blows.Take(whole).Sum(b => b.Damage) / one / (blows[whole].At - blows[0].At));
        }

        // The lobbers and the elite do less than the Choir's to somebody who only stands there, and are meant to: a hero who fights
        // and dodges is caught by a blast at their feet, or by a slam where they were dragged, more often than by a bolt or a plain slam.
        [UnityTest, Timeout(180000)]
        public IEnumerator WhoeverDodgesNothing_IsHurtAsMuch_AsIntended()
        {
            yield return Ready();
            foreach ((SiegeEnemyKind kind, bool elite, float nominal, float intended) in new[] { (SiegeEnemyKind.Swarmer, false, 4f / 1.2f, 5f / 1.5f), (SiegeEnemyKind.Marksman, false, 12f / 2.5f, 7f / 3.1f), (SiegeEnemyKind.Brute, false, 12f, 12f), (SiegeEnemyKind.Brute, true, 12f, 39f / 3.8f) })
            {
                float choir = 0f, brood = 0f;
                yield return Measure(SiegeTheme.Choir, kind, elite, 1, d => choir = d);
                yield return Measure(SiegeTheme.Brood, kind, elite, elite ? 2 : 1, d => brood = d);
                Debug.Log($"[report] {kind}, elite {elite}: Choir {choir:0.00}, Brood {brood:0.00} a second");
                float share = kind == SiegeEnemyKind.Swarmer ? Lighter : 1f;
                Assert.AreEqual(nominal * share, choir, nominal * share * 0.05f, "the measure itself");
                Assert.AreEqual(intended * share, brood, intended * share * 0.05f, $"{kind}, elite {elite}");
            }
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator WithNobodyNear_TheShrineIsHurtAsMuch_AsByTheChoir()
        {
            yield return Ready();
            Stand(Away);
            foreach ((SiegeEnemyKind kind, bool elite) in new[] { (SiegeEnemyKind.Swarmer, false), (SiegeEnemyKind.Marksman, false), (SiegeEnemyKind.Brute, false), (SiegeEnemyKind.Brute, true) })
            {
                var rates = new float[2];
                foreach (SiegeTheme theme in new[] { SiegeTheme.Choir, SiegeTheme.Brood })
                {
                    As(theme);
                    SiegeEnemy e = Bring(kind, elite, new Vector3(kind == SiegeEnemyKind.Marksman ? 9.5f : 4f, 0f, 0f));
                    var hurt = new List<Blow>();
                    Run.Shrine.Set(Run.Shrine.Max);
                    for (float end = Time.time + 24f; Time.time < end;)
                    {
                        yield return null;
                        if (Run.Shrine.Current >= Run.Shrine.Max) continue;
                        hurt.Add(new Blow { At = Time.time, Damage = Run.Shrine.Max - Run.Shrine.Current });
                        Run.Shrine.Set(Run.Shrine.Max);
                    }
                    Object.DestroyImmediate(e.gameObject);
                    SiegeHazard.ClearAll();
                    int cycle = elite && theme == SiegeTheme.Brood ? 2 : 1, whole = (hurt.Count - 1) / cycle * cycle;
                    Assert.Greater(whole, 3, $"{theme} {kind} left the shrine alone");
                    rates[(int)theme] = hurt.Take(whole).Sum(h => h.Damage) / (hurt[whole].At - hurt[0].At);
                }
                Debug.Log($"[report] shrine, {kind}, elite {elite}: Choir {rates[0]:0.00}, Brood {rates[1]:0.00} a second");
                Assert.AreEqual(1f, rates[1] / rates[0], 0.1f, $"{kind}, elite {elite}");
            }
        }

        // Each does its own attack, for the damage it should, and whoever sees the mark and walks out of it isn't touched.
        [UnityTest, Timeout(120000)]
        public IEnumerator StandingStillIsHit_AndWalkingAwayIsNot([Values(SiegeEnemyKind.Swarmer, SiegeEnemyKind.Marksman, SiegeEnemyKind.Brute)] SiegeEnemyKind kind, [Values] bool walk)
        {
            yield return Ready();
            Stand(Ground);
            SiegeEnemy e = Bring(kind, false, Ground + Vector3.back * Close(kind));
            yield return Until(() => Marks.Length > 0, 2f, "no attack");
            HazardSpec mark = Marks.Single().Spec;
            Assert.AreEqual(kind == SiegeEnemyKind.Marksman ? HazardShape.Circle : HazardShape.Cone, mark.Shape);
            Assert.AreEqual(kind == SiegeEnemyKind.Brute ? HazardSpec.Heavy : HazardSpec.Danger, mark.Tint);
            if (kind == SiegeEnemyKind.Marksman) Assert.Less(Flat(mark.Origin, Here), 0.1f, "not at the hero's feet");
            Assert.IsTrue(mark.Contains(Here));
            float reaction = kind == SiegeEnemyKind.Swarmer ? 0.35f : 0.5f;
            for (float t = 0f; t < mark.Windup + 0.1f; t += Time.deltaTime)
            {
                if (walk && t > reaction && mark.Contains(Here)) Stand(Here + Vector3.forward * Walk * Time.deltaTime);
                yield return null;
            }
            Assert.AreEqual(walk ? 0 : 1, blows.Count);
            if (!walk) Assert.AreEqual(Reaching(e, kind == SiegeEnemyKind.Swarmer ? 5f * Lighter : kind == SiegeEnemyKind.Marksman ? 7f : 30f), blows[0].Damage, 0.1f);
            Assert.IsFalse(Stunned.IsStunned(Me.gameObject) || Rooted.IsRooted(Me.gameObject));
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheSweep_DragsWhoeverItHits_UpToTheBrute_AndNoFurther([Values] bool elite, [Values(2.2f, 1f)] float gap)
        {
            yield return Ready();
            Stand(Ground);
            SiegeEnemy e = Bring(SiegeEnemyKind.Brute, elite, Ground + Vector3.back * gap);
            yield return Until(() => e.Attacking, 1f, "no attack");
            // At the edge of its reach, a little to the side.
            Vector3 from = e.transform.position;
            if (gap > 2f) Stand(from + Quaternion.Euler(0f, 40f, 0f) * Vector3.forward * 3.9f);
            float before = Flat(Here, from);
            Vector3 side = (Here - from).normalized;
            yield return Until(() => blows.Count > 0, 2f, "missed");
            for (float end = Time.time + 0.4f; Time.time < end;)
            {
                yield return null;
                Assert.Greater(Vector3.Dot(Here - from, side), 0.5f, "dragged past it");
            }
            float stop = e.Radius + 0.6f;
            Assert.AreEqual(Mathf.Min(before, Mathf.Max(stop, before - SiegeBroodBrains.LongestDrag)), Flat(Here, from), 0.3f);
            Assert.Less(Flat(e.transform.position, from), 0.05f, "it moved meanwhile");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ADrag_StopsAtAWall()
        {
            yield return Ready();
            Stand(Ground);
            SiegeEnemy e = Bring(SiegeEnemyKind.Brute, false, Ground + Vector3.back * 2.2f);
            yield return Until(() => e.Attacking, 1f, "no attack");
            float from = e.transform.position.z;
            Stand(new Vector3(0f, 0f, from + 3.8f));
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = new Vector3(0f, 1f, from + 2.4f);
            wall.transform.localScale = new Vector3(6f, 3f, 0.3f);
            yield return Until(() => blows.Count > 0, 2f, "missed");
            yield return For(0.5f);
            Assert.Greater(Here.z, from + 2.5f, "through the wall");
            Object.Destroy(wall);
        }

        // The sweep lands and drags the hero in; the slam that follows can still be walked out of.
        [UnityTest, Timeout(120000)]
        public IEnumerator TheElite_SlamsWhereItDraggedThem([Values] bool walk)
        {
            yield return Ready();
            Stand(Ground);
            SiegeEnemy e = Bring(SiegeEnemyKind.Brute, true, Ground + Vector3.back * 2.3f);
            yield return Until(() => blows.Count > 0, 3f, "missed");
            Assert.AreEqual(Reaching(e, 15f), blows[0].Damage, 0.1f);
            yield return Until(() => Marks.Length > 0, 0.1f, "no slam");
            HazardSpec slam = Marks.Single().Spec;
            Assert.AreEqual(HazardShape.Circle, slam.Shape);
            Assert.AreEqual(HazardSpec.Heavy, slam.Tint);
            yield return For(0.7f); // the drag, and then some
            Assert.IsTrue(slam.Contains(Here), "it slams somewhere else");
            for (float t = 0.7f; t < slam.Windup + 0.1f; t += Time.deltaTime)
            {
                if (walk && slam.Contains(Here)) Stand(Here + (Here - e.transform.position).normalized * Walk * Time.deltaTime);
                yield return null;
            }
            Assert.AreEqual(walk ? 1 : 2, blows.Count);
            if (!walk) Assert.AreEqual(Reaching(e, 24f), blows[1].Damage, 0.1f);
            Assert.IsTrue(e.Recovering);
            yield return For(1.2f);
            Assert.IsEmpty(Marks, "no time to strike back");
        }

        // Turned aside, the elite is stunned and the slam doesn't come.
        [UnityTest, Timeout(120000)]
        public IEnumerator ASweepTurnedAside_IsFollowedByNoSlam()
        {
            yield return Ready();
            Stand(Ground);
            SiegeEnemy e = Bring(SiegeEnemyKind.Brute, true, Ground + Vector3.back * 2.3f);
            yield return Until(() => e.Attacking, 1f, "no attack");
            Me.Health.Invulnerable = true;
            yield return Until(() => !e.Attacking, 2f, "never struck");
            Assert.IsTrue(Stunned.IsStunned(e.gameObject));
            yield return For(0.5f);
            Assert.IsEmpty(Marks);
        }

        public enum Cut { Stun, Shove, Death, CalledOff }
        public enum Who { Swarmer, Marksman, Brute, Elite }

        [UnityTest, Timeout(120000)]
        public IEnumerator WhatStopsOne_StopsItsAttack([Values] Cut cut, [Values] Who who)
        {
            bool elite = who == Who.Elite;
            SiegeEnemyKind kind = elite ? SiegeEnemyKind.Brute : (SiegeEnemyKind)Enum.Parse(typeof(SiegeEnemyKind), who.ToString());
            yield return Ready();
            Stand(Ground);
            SiegeEnemy e = Bring(kind, elite, Ground + Vector3.back * Close(kind));
            yield return Until(() => e.Attacking, 1f, "no attack");
            if (elite) // in the slam, the second half
            {
                yield return Until(() => Marks.Any(m => m.Spec.Shape == HazardShape.Circle), 2f, "no slam");
                blows.Clear();
            }
            yield return For(0.5f);
            switch (cut)
            {
                case Cut.Stun: Stunned.Apply(e.gameObject, 3f); break;
                case Cut.Shove: Knockback.Apply(e.gameObject, Vector3.back, 0.6f, 0.3f); break;
                case Cut.Death: e.Health.TakeDamage(e.Health.Max * 10f, null, true); break;
                case Cut.CalledOff: e.CallOff(); e.enabled = false; break; // as the game does, which takes it off the field
            }
            Bring(SiegeEnemyKind.Swarmer, false, new Vector3(40f, 0f, 0f)).enabled = false; // or the wave would be over
            yield return null;
            yield return null;
            Assert.IsEmpty(Marks);
            yield return For(0.48f); // whatever was in the air has faded, and nothing new begins that soon
            Assert.IsEmpty(blows);
            if (kind == SiegeEnemyKind.Marksman && cut != Cut.Death) Assert.AreEqual(0, SiegeFx.Playing, "it still flies");
        }

        // --- Many lobs ------------------------------------------------------------------------------------------------------------

        static void CheckSpots()
        {
            List<Vector3> spots = Marks.Where(m => m.Spec.Shape == HazardShape.Circle && m.Spec.Origin.sqrMagnitude > 0.01f).Select(m => m.Spec.Origin).ToList();
            foreach (Vector3 a in spots)
            {
                Assert.LessOrEqual(spots.Count(b => Flat(a, b) < 0.1f), BroodLobberBrain.Together);
                foreach (Vector3 b in spots) Assert.IsTrue(Flat(a, b) < 0.1f || Flat(a, b) >= BroodLobberBrain.Spacing - 0.01f, $"{Flat(a, b)} m apart: no way between them");
            }
        }

        // Ten at once, as in a late wave: whoever leaves each mark by the shortest free way is never hit.
        [UnityTest, Timeout(180000)]
        public IEnumerator HoweverManyLob_ThereIsAWayOut([Values(0f, -9f, -15.8f)] float z)
        {
            yield return Ready();
            var start = new Vector3(z == 0f ? 4f : 0f, 0f, z);
            Stand(start);
            for (int i = 0; i < 10; i++) Bring(SiegeEnemyKind.Marksman, false, SiegeMap.Keep(start + Quaternion.Euler(0f, i * 36f, 0f) * Vector3.forward * 8f, 0.5f));
            float inside = 0f;
            int lobs = 0;
            var seen = new HashSet<SiegeHazard>();
            for (float end = Time.time + 25f; Time.time < end;)
            {
                CheckSpots();
                foreach (SiegeHazard m in Marks) if (seen.Add(m)) lobs++;
                SiegeHazard on = Marks.FirstOrDefault(m => m.Spec.Contains(Here));
                inside = on == null ? 0f : inside + Time.deltaTime;
                if (inside > 0.35f)
                {
                    float best = float.MaxValue;
                    Vector3 to = Here;
                    for (int turn = 0; turn < 360; turn += 10)
                    {
                        Vector3 p = on.Spec.Origin + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * 2.4f;
                        p.y = 0f;
                        if (!SiegeMap.Inside(p, 0.5f) || Flat(p, Vector3.zero) < 2.2f || Marks.Any(m => m.Spec.Contains(p)) || Flat(p, Here) >= best) continue;
                        best = Flat(p, Here);
                        to = p;
                    }
                    Assert.Less(best, 100f, "no way out");
                    Stand(Vector3.MoveTowards(Here, to, Walk * Time.deltaTime));
                }
                yield return null;
                Assert.IsEmpty(blows, "hit on the way out");
            }
            Debug.Log($"[report] ten lobbers, {lobs} lobs in 25 s");
            Assert.Greater(lobs, 50, "most of them stood idle");
        }

        // Standing still under ten of them.
        [UnityTest, Timeout(180000)]
        public IEnumerator StandingStillUnderManyLobs_IsHitAgainAndAgain()
        {
            yield return Ready();
            Stand(Ground);
            for (int i = 0; i < 10; i++) Bring(SiegeEnemyKind.Marksman, false, Ground + Quaternion.Euler(0f, i * 36f, 0f) * Vector3.forward * 7.5f);
            for (float end = Time.time + 20f; Time.time < end;)
            {
                CheckSpots();
                yield return null;
            }
            Debug.Log($"[report] ten lobbers: {blows.Count} hits on one hero in 20 s (the Choir's could land 80)");
            Assert.Greater(blows.Count, 30);
        }

        // Behind a fallen drum bolts can't reach; a lob can.
        [UnityTest, Timeout(120000)]
        public IEnumerator ALob_FliesOverCover()
        {
            yield return Ready();
            Transform cover = Object.FindObjectsByType<CapsuleCollider>(FindObjectsSortMode.None).First(c => c.name == "Cover").transform;
            Vector3 middle = cover.position;
            middle.y = 0f;
            Stand(middle.normalized * (middle.magnitude + 1.7f));
            SiegeEnemy e = Bring(SiegeEnemyKind.Marksman, false, middle.normalized * (middle.magnitude - 6f));
            Assert.IsTrue(e.Blocked((Here - e.transform.position).normalized, 7f), "nothing is in the way");
            yield return Until(() => blows.Count > 0, 4f, "never hit");
        }

        // From the far end of each lane to the shrine, whoever they are, with nobody about.
        [UnityTest, Timeout(180000)]
        public IEnumerator EachFindsItsWayToTheShrine([Values(0, 1, 2)] int lane)
        {
            yield return Ready();
            Stand(SiegeMap.Path((lane + 1) % SiegeMap.Lanes).Last()); // out of everyone's sight
            foreach ((SiegeEnemyKind kind, bool elite) in new[] { (SiegeEnemyKind.Swarmer, false), (SiegeEnemyKind.Marksman, false), (SiegeEnemyKind.Brute, false), (SiegeEnemyKind.Brute, true) })
            {
                SiegeEnemy e = Bring(kind, elite, SiegeMap.Keep(SiegeMap.Path(lane).Last(), 2f));
                Run.Shrine.Set(Run.Shrine.Max);
                for (float end = Time.time + 60f; Run.Shrine.Current >= Run.Shrine.Max && Time.time < end;)
                {
                    yield return null;
                    Assert.IsTrue(SiegeMap.Inside(e.transform.position, e.Radius - 0.05f), "off the floor");
                }
                Assert.Less(Run.Shrine.Current, Run.Shrine.Max, $"{kind}, elite {elite}, never got there");
                Object.DestroyImmediate(e.gameObject);
                SiegeHazard.ClearAll();
            }
        }
    }

    // Pictures of the attacks through the game's camera, while the mark is filling. Not part of a test run: ask for it by name,
    // without -nographics, with -siegeShots <folder>.
    [Explicit]
    public class SiegeBroodFightShots : SiegeBroodRun
    {
        static void Shoot(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-siegeShots");
            string folder = at >= 0 ? args[at + 1] : Path.Combine(Application.persistentDataPath, "SiegeShots");
            Directory.CreateDirectory(folder);
            Camera camera = Camera.main;
            RenderTexture target = RenderTexture.GetTemporary(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4), active = RenderTexture.active;
            camera.targetTexture = target;
            camera.Render();
            camera.targetTexture = null;
            RenderTexture.active = target;
            var picture = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0f, 0f, 1920f, 1080f), 0, 0);
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(target);
            File.WriteAllBytes(Path.Combine(folder, "Brood-" + name + ".png"), picture.EncodeToPNG());
            Object.Destroy(picture);
        }

        IEnumerator Take(string name, float filled, Func<SiegeHazard, bool> which, params (SiegeEnemyKind kind, bool elite, Vector3 from)[] who)
        {
            Stand(Ground);
            yield return For(1f); // the camera catches up
            foreach ((SiegeEnemyKind kind, bool elite, Vector3 from) in who) Bring(kind, elite, Ground + from);
            yield return Until(() => Marks.Any(which), 6f, "no attack");
            yield return For(Marks.First(which).Spec.Windup * filled);
            Shoot(name);
            foreach (SiegeEnemy e in SiegeEnemy.All.ToArray()) Object.DestroyImmediate(e.gameObject);
            SiegeHazard.ClearAll();
            SiegeFx.Clear();
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Attacks()
        {
            yield return Ready();
            var pack = Enumerable.Range(0, 7).Select(i => (SiegeEnemyKind.Swarmer, false, Quaternion.Euler(0f, i * 51f, 0f) * Vector3.forward * 1.6f)).ToArray();
            yield return Take("swarmer", 0.7f, m => true, pack);
            yield return Take("marksman", 0.8f, m => true, (SiegeEnemyKind.Marksman, false, new Vector3(7f, 0f, 1f)));
            yield return Take("marksmen", 0.8f, m => true, Enumerable.Range(0, 6).Select(i => (SiegeEnemyKind.Marksman, false, Quaternion.Euler(0f, i * 60f + 20f, 0f) * Vector3.forward * 7f)).ToArray());
            yield return Take("brute", 0.7f, m => true, (SiegeEnemyKind.Brute, false, new Vector3(2.2f, 0f, 1f)));
            yield return Take("elite", 0.7f, m => true, (SiegeEnemyKind.Brute, true, new Vector3(2.2f, 0f, 1f)));
            yield return Take("elite-slam", 0.6f, m => m.Spec.Shape == HazardShape.Circle, (SiegeEnemyKind.Brute, true, new Vector3(2.2f, 0f, 1f)));
            yield return Take("fight", 0.7f, m => m.Spec.Tint == HazardSpec.Heavy, pack.Select(p => (p.Item1, p.Item2, p.Item3 * 2f)).Concat(new[] {
                (SiegeEnemyKind.Marksman, false, new Vector3(-7f, 0f, 2f)), (SiegeEnemyKind.Marksman, false, new Vector3(-6f, 0f, 5f)), (SiegeEnemyKind.Brute, false, new Vector3(2.4f, 0f, 1f)) }).ToArray());
        }
    }
}
