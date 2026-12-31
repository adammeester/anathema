using System;
using System.Collections;
using System.Collections.Generic;
using Anathema.Abilities;
using Anathema.Combat;
using Anathema.Player;
using Anathema.Siege;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Anathema.Tests
{
    // Maps with one, two and three lanes: the rules, with no scene.
    public class SiegeLaneRuleTests
    {
        [TearDown]
        public void TearDown() => SiegeRules.Reset();

        // Points on a lane, from just outside the plaza to its gate: its middle line and near both its walls.
        internal static IEnumerable<Vector3> Along(int lane, float beside = 4f)
        {
            IReadOnlyList<Vector3> path = SiegeMap.Path(lane);
            for (int leg = 0; leg + 1 < path.Count; leg++)
            {
                Vector3 way = path[leg + 1] - path[leg], side = Vector3.Cross(Vector3.up, way.normalized);
                for (float s = leg == 0 ? SiegeMap.PlazaRadius + 1f : 1f; s < way.magnitude - 1f; s += 1f)
                    foreach (float d in new[] { -beside, 0f, beside }) yield return path[leg] + way.normalized * s + side * d;
            }
        }

        [Test]
        public void ALaneNotInUse_IsNoFloor([Values(1, 2, 3)] int lanes)
        {
            SiegeRules.Set(lanes, true);
            Assert.AreEqual(lanes, SiegeMap.Lanes);
            for (int lane = 0; lane < SiegeMap.MaxLanes; lane++)
                foreach (Vector3 p in Along(lane))
                {
                    Assert.AreEqual(lane < lanes, SiegeMap.Inside(p), $"{SiegeMap.LaneName(lane)} at {p}");
                    foreach (float radius in new[] { 0f, 0.5f, 1.1f })
                    {
                        Vector3 kept = SiegeMap.Keep(p, radius);
                        Assert.IsTrue(SiegeMap.Inside(kept, radius), $"{p} was put at {kept}");
                        if (lane >= lanes) Assert.IsTrue(kept.magnitude <= SiegeMap.PlazaRadius + 0.01f || SiegeMap.ShopRoom.Contains(new Vector2(kept.x, kept.z)), $"{p} was put at {kept}");
                    }
                    if (lane >= lanes) Assert.IsFalse(SiegeMap.Open(SiegeMap.Path(lane)[1].normalized * 15f, p), "a way out to " + p);
                }
        }

        [Test]
        public void EveryWay_LeadsThere([Values(1, 2, 3)] int lanes, [Values(0.5f, 1.1f)] float radius)
        {
            SiegeRules.Set(lanes, true);
            var places = new List<Vector3> { SiegeMap.Shrine, SiegeMap.Shop, new Vector3(12f, 0f, -8f), new Vector3(-12f, 0f, -9f) };
            for (int lane = 0; lane < lanes; lane++) places.Add(SiegeMap.Gate(lane));
            foreach (Vector3 from in places)
                foreach (Vector3 goal in places)
                {
                    Vector3 at = from;
                    float walked = 0f;
                    for (; Vector3.Distance(at, goal) > 1f && walked < 130f; walked += 0.5f)
                        at = SiegeMap.Keep(Vector3.MoveTowards(at, SiegeMap.Next(at, goal), 0.5f), radius); // as an enemy is kept
                    Assert.Less(walked, from.magnitude + goal.magnitude + 8f, $"from {from} to {goal}: at {at}");
                }
        }

        // One gate, then two, then all, as far as there are any.
        [Test]
        public void Gates_AreOnlyThoseOfTheLanesInUse_AndEachHasItsTurn([Values(1, 2, 3)] int lanes)
        {
            SiegeRules.Set(lanes, true);
            int used = 0, all = (1 << lanes) - 1;
            for (int wave = 1; wave <= SiegeTuning.WaveCount * 3; wave++)
            {
                int mask = SiegeTuning.OpenGates(wave), count = 0;
                Assert.AreEqual(0, mask & ~all, "a gate that isn't there, on wave " + wave);
                for (int lane = 0; lane < lanes; lane++) count += mask >> lane & 1;
                Assert.AreEqual(Mathf.Min(lanes, wave == 1 ? 1 : wave < SiegeTuning.BossEvery ? 2 : 3), count, "wave " + wave);
                if (wave < SiegeTuning.BossEvery) used |= mask;
            }
            Assert.AreEqual(all, used, "one of the gates is not used before the first boss");
        }

        [Test]
        public void HoldPoint_IsInALaneInUse([Values(1, 2, 3)] int lanes)
        {
            SiegeRules.Set(lanes, true);
            var random = new System.Random(3);
            for (int mask = 0; mask < 1 << SiegeMap.MaxLanes; mask++) // one that names no lane in use too
                for (int i = 0; i < 20; i++)
                {
                    Vector3 at = SiegeMap.HoldPoint(random, mask);
                    Assert.IsTrue(SiegeMap.Inside(at, SiegeTuning.HoldRadius), at.ToString());
                    int lane = Array.FindIndex(new[] { 0, 1, 2 }, l => Vector3.Angle(at, SiegeMap.Path(l)[1]) < 1f);
                    Assert.That(lane, Is.InRange(0, lanes - 1));
                    if ((mask & (1 << lanes) - 1) != 0) Assert.AreNotEqual(0, mask & 1 << lane, $"lane {lane} of {mask}");
                }
        }

        // Fewer lanes make no smaller wave.
        [Test]
        public void AWave_IsTheSame_OnEveryMap()
        {
            for (int wave = 1; wave <= SiegeTuning.WaveCount; wave++)
            {
                SiegeRules.Reset();
                List<SiegeSpawn> full = SiegeTuning.Plan(wave, 2, 1f, new System.Random(1));
                for (int lanes = 1; lanes < SiegeMap.MaxLanes; lanes++)
                {
                    SiegeRules.Set(lanes, true);
                    CollectionAssert.AreEqual(full.ConvertAll(s => s.Kind), SiegeTuning.Plan(wave, 2, 1f, new System.Random(1)).ConvertAll(s => s.Kind));
                }
            }
        }
    }

    // The scene as it stands for each of them. That its colliders agree with the floor is tested in SiegeMapTests.
    public class SiegeLaneSceneTests
    {
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            SiegeRules.Reset();
            Scene last = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("After the lanes " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(last);
        }

        static Transform Part(string name) => Object.FindAnyObjectByType<SiegeLanes>().transform.Find(name);

        [UnityTest]
        public IEnumerator OnlyTheLanesInUse_AreThere([Values(1, 2, 3)] int lanes)
        {
            SiegeRules.Set(lanes, true);
            yield return SceneManager.LoadSceneAsync(SiegeMap.Scene);
            for (int lane = 0; lane < SiegeMap.MaxLanes; lane++)
            {
                bool used = lane < lanes;
                Transform open = Part(SiegeMap.LaneName(lane)), closed = Part("NO " + SiegeMap.LaneName(lane));
                Assert.AreEqual(used, open.gameObject.activeInHierarchy, open.name);
                Assert.Greater(open.GetComponentsInChildren<Renderer>(true).Length, 5);
                Assert.AreEqual(3, open.GetComponentsInChildren<Light>(true).Length);
                Assert.AreEqual(lane >= SiegeRules.MinLanes, closed != null, "every lane that can be left out needs something in its place");
                if (closed != null)
                {
                    Assert.AreEqual(!used, closed.gameObject.activeInHierarchy, closed.name);
                    Assert.Greater(closed.GetComponentsInChildren<Renderer>(true).Length, 1);
                    Assert.Greater(closed.GetComponentsInChildren<Collider>(true).Length, 3);
                }
                if (used) continue;

                // Nothing of it was left outside its group either: no light over it, no stone in its colours.
                foreach (Light light in Object.FindObjectsByType<Light>())
                    foreach (Vector3 p in SiegeLaneRuleTests.Along(lane))
                        if (light.type == LightType.Point) Assert.Greater(Vector3.Distance(new Vector3(light.transform.position.x, 0f, light.transform.position.z), p), 3f, light.name);
                foreach (Renderer r in Object.FindObjectsByType<Renderer>())
                    foreach (string own in new[] { "SiegeInlay", "SiegeCloth", "SiegeFlame" })
                        Assert.AreNotEqual(own + (lane + 1), r.sharedMaterial != null ? r.sharedMaterial.name : "", r.transform.parent.name);
            }
        }

        // From the plaza outwards at every height a leap or a shove may have: something solid stands right at the edge.
        [UnityTest]
        public IEnumerator AClosedMouth_IsSolid([Values(1, 2)] int lanes)
        {
            SiegeRules.Set(lanes, true);
            yield return SceneManager.LoadSceneAsync(SiegeMap.Scene);
            Physics.SyncTransforms();
            for (int lane = lanes; lane < SiegeMap.MaxLanes; lane++)
            {
                Vector3 middle = SiegeMap.Path(lane)[1].normalized;
                for (float turn = -22f; turn <= 22f; turn += 0.5f)
                    foreach (float height in new[] { 0.3f, 1f, 3f, 7f })
                    {
                        Vector3 way = Quaternion.Euler(0f, turn, 0f) * middle;
                        Assert.IsTrue(Physics.Raycast(way * 16.3f + Vector3.up * height, way, out RaycastHit hit, 2f), $"open at {way * SiegeMap.PlazaRadius}, {height} m up");
                        Assert.That(hit.distance, Is.InRange(0.65f, 0.8f), hit.collider.name);
                    }
                // And there is no room to stand anywhere on what was its floor.
                foreach (Vector3 p in SiegeLaneRuleTests.Along(lane)) Assert.IsTrue(Physics.CheckSphere(p + Vector3.up, 0.4f), "room to land at " + p);
            }
        }

        // A run may begin with other rules than the scene was loaded with.
        [UnityTest]
        public IEnumerator Show_FollowsTheRules_BothWays()
        {
            yield return SceneManager.LoadSceneAsync(SiegeMap.Scene);
            foreach (int lanes in new[] { 1, 3, 2 })
            {
                SiegeRules.Set(lanes, true);
                Object.FindAnyObjectByType<SiegeLanes>().Show();
                for (int lane = 1; lane < SiegeMap.MaxLanes; lane++)
                {
                    Assert.AreEqual(lane < lanes, Part(SiegeMap.LaneName(lane)).gameObject.activeSelf);
                    Assert.AreEqual(lane >= lanes, Part("NO " + SiegeMap.LaneName(lane)).gameObject.activeSelf);
                }
            }
        }
    }

    // A real solo run on each map.
    public class SiegeLaneRunTests : SiegeEventRun
    {
        [UnityTest, Timeout(120000)]
        public IEnumerator EnemiesComeOnlyThroughTheGatesThatAreThere([Values(1, 2, 3)] int lanes)
        {
            SiegeProfile.Lanes = lanes; // as the player's own choice: a solo run opens with it
            yield return StartRun();
            Assert.AreEqual(lanes, SiegeMap.Lanes);
            Assert.AreEqual(lanes, Siege<List<Renderer>>("gates").Count);
            Assert.AreEqual(lanes, Array.FindAll(new[] { 0, 1, 2 }, l => Object.FindAnyObjectByType<SiegeLanes>().transform.Find(SiegeMap.LaneName(l)).gameObject.activeSelf).Length);

            // The whole of the first wave with every gate open. It comes in packs, and the gates take turns with those: each lane gets
            // as many packs as the others, give or take one, however large a pack is.
            Me.Health.Invulnerable = true;
            SetSiege("Wave", SiegeTuning.BossEvery + 1);
            SetSiege("BreachMask", SiegeTuning.OpenGates(SiegeTuning.BossEvery + 1));
            CallSiege("StartWave");
            int planned = Siege<List<SiegeSpawn>>("queue").Count;
            int[] from = new int[SiegeMap.MaxLanes], packs = new int[SiegeMap.MaxLanes];
            int largest = 0;
            var seen = new HashSet<SiegeEnemy>();
            Time.timeScale = 8f;
            for (float end = Time.realtimeSinceStartup + 60f; seen.Count < planned && Time.realtimeSinceStartup < end;)
            {
                int pack = 0, through = -1; // those of one frame
                foreach (SiegeEnemy e in SiegeEnemy.All)
                {
                    if (e == null || !seen.Add(e)) continue;
                    int lane = Array.FindIndex(new[] { 0, 1, 2 }, l => Vector3.Distance(e.transform.position, SiegeMap.Gate(l)) < 5f);
                    Assert.That(lane, Is.InRange(0, lanes - 1), $"{e.Kind} came in at {e.transform.position}");
                    if (pack++ > 0) Assert.AreEqual(through, lane, "one pack through two gates");
                    through = lane;
                    from[lane]++;
                }
                if (pack > 0) packs[through]++;
                largest = Mathf.Max(largest, pack);
                KillEverything();
                yield return null;
            }
            Assert.AreEqual(planned, seen.Count);
            Debug.Log($"[report] {lanes} lanes: {string.Join("/", packs)} packs of up to {largest}, {string.Join("/", from)} enemies");
            Assert.Greater(largest, 1, "no packs at all");
            for (int lane = 0; lane < lanes; lane++)
                for (int other = 0; other < lanes; other++)
                {
                    Assert.LessOrEqual(packs[lane] - packs[other], 1, $"{SiegeMap.LaneName(lane)} against {SiegeMap.LaneName(other)}: packs");
                    Assert.LessOrEqual(from[lane] - from[other], largest, $"{SiegeMap.LaneName(lane)} against {SiegeMap.LaneName(other)}: enemies");
                }
        }

        // Where the two missing lanes would begin, whatever moves a champion ends on the plaza: leaps, blinks and shoves.
        [UnityTest, Timeout(240000)]
        public IEnumerator NothingGetsOutThroughAClosedMouth([Values("SanguinaryGuard", "Psyker", "GreyKnight", "PlagueSurgeon")] string champion)
        {
            SiegeProfile.Lanes = 1;
            yield return StartRun(champion);
            Assert.AreEqual(1, SiegeMap.Lanes);
            SetSiege("StageEnds", float.MaxValue);
            Me.Health.Invulnerable = true;
            Hero.GrantRanks(); // everything learned, at the longest reach ranks give it
            var aim = Me.GetComponent<MouseAim>();
            aim.enabled = false;
            var body = Me.GetComponent<CharacterController>();
            Time.timeScale = 5f;
            int used = 0;
            for (int lane = 1; lane < SiegeMap.MaxLanes; lane++)
                foreach (float turn in new[] { -16f, 0f, 9f })
                {
                    Vector3 outward = Quaternion.Euler(0f, turn, 0f) * SiegeMap.Path(lane)[1].normalized, at = outward * (SiegeMap.PlazaRadius - 0.7f);
                    foreach (Ability ability in Me.GetComponents<Ability>())
                    {
                        if (ability.MovementRange <= 0f) continue;
                        MovementSim.Place(body, Me.transform, at + Vector3.up * 0.1f);
                        typeof(MouseAim).GetProperty("AimDirection").SetValue(aim, outward);
                        typeof(MouseAim).GetProperty("AimPoint").SetValue(aim, at + outward * ability.MovementRange);
                        Me.transform.rotation = Quaternion.LookRotation(outward);
                        ability.ReplayActivate();
                        used++;
                        for (float until = Time.time + 1.7f; Time.time < until;) yield return null;
                        ability.ReplayCancel();
                        for (float until = Time.time + 2f * MovementSim.Dt; Time.time < until;) yield return null; // one step off the wall
                        Assert.IsTrue(SiegeMap.Inside(Me.transform.position, body.radius - 0.2f), $"{ability.GetType().Name} from {at} ended at {Me.transform.position}");
                    }
                    MovementSim.Place(body, Me.transform, at + Vector3.up * 0.1f);
                    Knockback.Force(Me.gameObject, outward, 14f, 0.4f);
                    for (float until = Time.time + 0.6f; Time.time < until;)
                    {
                        yield return null;
                        Assert.IsTrue(SiegeMap.Inside(Me.transform.position, 0.1f), $"shoved from {at} to {Me.transform.position}");
                    }
                }
            Assert.Greater(used, 0, champion + " has nothing to leap with");
        }
    }
}
