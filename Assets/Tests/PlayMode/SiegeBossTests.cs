using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Player;
using Anathema.Siege;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Anathema.Tests
{
    // What the bosses choose and how their marked ground is laid out: plain functions, no session needed.
    public class SiegeBossRuleTests
    {
        static readonly SiegeEnemyKind[] Bosses = SiegeFinalBosses.All.Prepend(SiegeEnemyKind.BossHerald).Prepend(SiegeEnemyKind.BossBreaker).ToArray();

        const float SlowestChampion = 4.8f;

        [Test]
        public void Bodies_AreBossSized_NamedApart_AndHaveNoColliders()
        {
            var names = new HashSet<string>();
            var titles = new HashSet<string>();
            foreach (SiegeEnemyKind kind in Bosses)
            {
                var root = new GameObject("Body");
                try
                {
                    float height = SiegeBosses.Build(kind, root.transform, out float radius, out string displayName);
                    Assert.That(height, Is.InRange(3f, 4f), kind.ToString());
                    Assert.That(radius, Is.InRange(0.6f, 1.4f), kind.ToString());
                    // The final bosses that came later and the gates' own are still built from primitives.
                    bool modelled = SiegeBosses.TryLook(kind, out SiegeThemes.Look look, out _);
                    Assert.AreEqual(!SiegeFinalBosses.Adds(kind) && !SiegeGateTuning.Adds(kind), modelled, kind.ToString());
                    if (modelled)
                    {
                        Assert.AreEqual(height, SiegeModels.Height(look.Model) * look.Size, 0.35f, "its model is as tall as what attacks hit");
                        Assert.AreEqual(1, root.GetComponentsInChildren<MeshRenderer>().Length);
                    }
                    foreach (Collider c in root.GetComponentsInChildren<Collider>()) Assert.IsFalse(c.enabled, "a body part would block shots");
                    Assert.IsTrue(names.Add(displayName));
                    Assert.IsTrue(titles.Add(SiegeBosses.Title(kind)));
                }
                finally { Object.DestroyImmediate(root); }
            }
        }

        [Test]
        public void EveryBoss_HasItsOwnBrain()
        {
            Assert.IsInstanceOf<BreakerBrain>(SiegeBosses.Brain(SiegeEnemyKind.BossBreaker));
            Assert.IsInstanceOf<HeraldBrain>(SiegeBosses.Brain(SiegeEnemyKind.BossHerald));
            Assert.IsInstanceOf<TyrantBrain>(SiegeBosses.Brain(SiegeEnemyKind.BossTyrant));
            Assert.IsInstanceOf<ColossusBrain>(SiegeBosses.Brain(SiegeEnemyKind.BossColossus));
            Assert.IsInstanceOf<WeaverBrain>(SiegeBosses.Brain(SiegeEnemyKind.BossWeaver));
            Assert.IsInstanceOf<TempestBrain>(SiegeBosses.Brain(SiegeEnemyKind.BossTempest));
            Assert.IsInstanceOf<MatriarchBrain>(SiegeBosses.Brain(SiegeEnemyKind.BossMatriarch));
            foreach (SiegeEnemyKind kind in Bosses) Assert.IsTrue(SiegeTuning.IsBoss(kind));
            foreach (SiegeEnemyKind kind in SiegeFinalBosses.All)
                Assert.AreEqual(SiegeTuning.HealthOf(SiegeEnemyKind.BossTyrant, SiegeTuning.WaveCount, 2), SiegeTuning.HealthOf(kind, SiegeTuning.WaveCount, 2), kind.ToString());
        }

        [Test]
        public void TheFinalBoss_IsAnother_EveryTime_AndEachOfThemComesUp()
        {
            var random = new System.Random(3);
            var first = new Dictionary<SiegeEnemyKind, int>();
            SiegeEnemyKind? last = null;
            for (int run = 0; run < 1000; run++)
            {
                List<SiegeEnemyKind> order = SiegeFinalBosses.Order(last, random);
                CollectionAssert.AreEquivalent(SiegeFinalBosses.All, order, "one is missing, or there twice");
                Assert.AreNotEqual(last, order[0], "the same final boss twice in a row");
                last = order[0];
                first[order[0]] = first.TryGetValue(order[0], out int n) ? n + 1 : 1;
            }
            Assert.AreEqual(5, first.Count);
            foreach (KeyValuePair<SiegeEnemyKind, int> f in first) Assert.That(f.Value, Is.InRange(150, 250), f.Key + " is not as likely as the others");
        }

        [Test]
        public void FinalBosses_ChooseWhatTheyAreAbout()
        {
            Assert.AreEqual(ColossusBrain.Move.Rockfall, ColossusBrain.Choose(9f, true, 0));
            Assert.AreEqual(ColossusBrain.Move.Approach, ColossusBrain.Choose(9f, false, 2));
            Assert.AreEqual(ColossusBrain.Move.Sweep, ColossusBrain.Choose(3f, false, 1));
            Assert.AreEqual(ColossusBrain.Move.Quake, ColossusBrain.Choose(3f, false, 2));

            Assert.AreEqual(WeaverBrain.Move.Walls, WeaverBrain.Choose(9f, false, true, true, true, true));
            Assert.AreEqual(WeaverBrain.Move.Lattice, WeaverBrain.Choose(9f, false, false, true, true, true));
            Assert.AreEqual(WeaverBrain.Move.Blink, WeaverBrain.Choose(2f, false, true, true, true, true));
            foreach (float distance in new[] { 2f, 9f }) // nothing else that covers the floor while a wall is on its way
                Assert.AreEqual(WeaverBrain.Move.Lance, WeaverBrain.Choose(distance, true, true, true, false, true));
            Assert.AreEqual(WeaverBrain.Move.Lance, WeaverBrain.Choose(2f, false, false, false, false, false), "the volley point blank");
            Assert.AreEqual(WeaverBrain.Move.Volley, WeaverBrain.Choose(9f, false, false, false, false, false));

            Assert.AreEqual(TempestBrain.Move.Storm, TempestBrain.Choose(9f, false, true, true, true, true));
            Assert.AreEqual(TempestBrain.Move.Dash, TempestBrain.Choose(9f, false, false, true, true, true));
            Assert.AreEqual(TempestBrain.Move.Chase, TempestBrain.Choose(2f, false, false, true, true, true));
            Assert.AreEqual(TempestBrain.Move.Gust, TempestBrain.Choose(2f, false, false, true, false, true));
            Assert.AreEqual(TempestBrain.Move.Swipe, TempestBrain.Choose(2f, true, true, true, true, true), "it would shove people out of the eye");
            Assert.AreEqual(TempestBrain.Move.Approach, TempestBrain.Choose(9f, true, true, true, true, true));

            Assert.AreEqual(MatriarchBrain.Move.Nests, MatriarchBrain.Choose(2f, 9f, true, true, true, 2));
            Assert.AreEqual(MatriarchBrain.Move.Pounce, MatriarchBrain.Choose(2f, 9f, false, true, true, 2));
            Assert.AreEqual(MatriarchBrain.Move.Spit, MatriarchBrain.Choose(2f, 2f, false, true, true, 2));
            Assert.AreEqual(MatriarchBrain.Move.Thrash, MatriarchBrain.Choose(2f, 2f, false, false, true, 2));
            Assert.AreEqual(MatriarchBrain.Move.Bite, MatriarchBrain.Choose(2f, 2f, false, false, false, 0));
        }

        [Test]
        public void TheQuake_IsMetByStandingWhereItHasJustStruck()
        {
            const float Warning = 1.4f;
            var at = new Vector3(-4f, 0f, -6f);
            for (int ring = 0; ring < 4; ring++)
                for (float r = 0f; r < ColossusBrain.QuakeStep * 5f; r += 0.25f)
                    if (Mathf.Abs(r % ColossusBrain.QuakeStep) > 0.4f)
                        Assert.AreEqual(Mathf.FloorToInt(r / ColossusBrain.QuakeStep) == ring, ColossusBrain.Ripple(at, ring, Warning).Contains(at + Vector3.right * r), $"ring {ring} at {r} m");
            // From the far side of a ring back over its near edge, once the ground there has been struck.
            Assert.Greater(ColossusBrain.QuakeInterval * SlowestChampion, ColossusBrain.QuakeStep + 0.3f);
        }

        [Test]
        public void TheLattice_StrikesOneHalfOfThePlaza_ThenTheOther()
        {
            Vector3 way = Quaternion.Euler(0f, 25f, 0f) * Vector3.forward, right = Vector3.Cross(Vector3.up, way);
            List<HazardSpec> first = SiegeArena.Lattice(way, false, 1f), second = SiegeArena.Lattice(way, true, 1f);
            var random = new System.Random(9);
            for (int i = 0; i < 2000; i++)
            {
                Vector3 p = SiegeRefuge.Turned(random) * (14f * Mathf.Sqrt((float)random.NextDouble()));
                bool one = first.Exists(s => s.Contains(p, 0f)), two = second.Exists(s => s.Contains(p, 0f));
                Assert.IsTrue(one != two, p + (one ? " is struck twice" : " is never struck"));
                // Out of any strip: to the nearer side of it.
                List<HazardSpec> mine = one ? first : second;
                Assert.IsTrue(new[] { -1f, 1f }.Any(side => !mine.Exists(s => s.Contains(p + right * (side * (SiegeArena.StripWidth * 0.5f + 0.35f))))), "no way out within half a strip of " + p);
            }
        }

        [Test]
        public void Rocks_FindEveryone_LandOnTheFloor_AndLeaveAWayBetweenThem()
        {
            var random = new System.Random(6);
            var players = new List<Vector3> { new Vector3(0f, 0f, -5f), new Vector3(9f, 0f, 3f) };
            for (int run = 0; run < 50; run++)
            {
                List<Vector3> rocks = SiegeArena.Rocks(players, 7, random);
                Assert.Greater(rocks.Count, 6);
                foreach (Vector3 p in players) Assert.IsTrue(rocks.Exists(at => Vector3.Distance(at, p) < 0.1f));
                foreach (Vector3 at in rocks)
                {
                    Assert.IsTrue(SiegeMap.Inside(at));
                    foreach (Vector3 other in rocks)
                        if (other != at) Assert.GreaterOrEqual(Vector3.Distance(at, other), (SiegeArena.RockRadius + 0.3f) * 2f, "one could be hit by both");
                }
            }
            Assert.IsEmpty(SiegeArena.Rocks(new List<Vector3>(), 7, random));
        }

        // The slowest champion, a moment after each wall can be told from the last, walks to its gap and is never touched.
        [Test]
        public void Walls_CanAlwaysBeWalkedThrough([Values(1, 2, 3, 4, 5)] int players, [Values(1f, SiegeDifficulty.FastBossTime)] float pace)
        {
            var random = new System.Random(21);
            float warning = SiegeBossBrain.WallWarning * pace, interval = SiegeArena.WallInterval * pace;
            const int Runs = 250;
            int placed = 0, reached = 0;
            for (int run = 0; run < Runs; run++)
            {
                List<Vector3> party = Party(players, random, run % 2 == 0 ? 13f : 20f); // out into the lanes, where the ends of the walls are
                if (!SiegeArena.TryWalls(party, 3, warning, interval, random, out List<HazardSpec> walls)) continue;
                placed++;
                Assert.AreEqual(3, walls.Count);
                foreach (HazardSpec wall in walls) Assert.IsFalse(wall.Contains(wall.Origin + wall.Direction * 5f), "the gap is no gap");
                foreach (Vector3 from in party)
                {
                    Vector3 at = from;
                    const float Tick = 0.02f;
                    var passed = new bool[walls.Count];
                    for (float t = 0f; t < warning + interval * 2f + walls[0].Seconds; t += Tick)
                    {
                        for (int i = 0; i < walls.Count; i++)
                        {
                            HazardSpec wall = walls[i];
                            if (passed[i]) continue;
                            float launched = i * interval + warning, ahead = Vector3.Dot(at - wall.Origin, wall.Direction), front = (t - launched) * HazardSpec.WallSpeed;
                            if (front > ahead + 0.35f && t >= launched)
                            {
                                passed[i] = true;
                                continue;
                            }
                            if (t >= launched && front >= ahead - 0.35f && wall.Contains(at))
                                Assert.Fail($"run {run}: wall {i} caught whoever began at {from}, at {at} after {t:0.0} s");
                        }
                        int next = Array.IndexOf(passed, false);
                        // The first is seen a second after it is marked. The gap of a later one is lit once the one before has gone by.
                        if (next < 0 || t < 1f || t < next * interval) continue;
                        if (!walls[next].Contains(at)) continue;
                        reached++;
                        SiegeRefuge.Nearest(new HazardSpec { Shape = HazardShape.Path, Origin = walls[next].Origin, Direction = walls[next].Direction, Length = walls[next].Length, Width = SiegeArena.GapWidth }, at, out Vector3 ground);
                        at += Vector3.ClampMagnitude(SiegeMap.Next(at, ground) - at, SlowestChampion * Tick);
                    }
                }
            }
            Debug.Log($"[report] walls, {players} players, pace {pace:0.0}: placed {placed} of {Runs}");
            Assert.Greater(placed, Runs * 0.8f, "seldom any use");
            Assert.Greater(reached, 0);
        }

        // Into the eye before the storm breaks, and with it from then on.
        [Test]
        public void TheEye_CanBeReachedAndFollowed([Values(1, 2, 3, 4, 5)] int players, [Values(3.5f, 3.5f * 0.85f * SiegeDifficulty.FastBossTime)] float warning)
        {
            var random = new System.Random(8);
            const int Runs = 100;
            int placed = 0;
            float drifted = 0f;
            for (int run = 0; run < Runs; run++)
            {
                List<Vector3> party = Party(players, random, 13f);
                if (!SiegeArena.TryEye(party, warning, random, out HazardSpec eye)) continue;
                placed++;
                drifted += eye.Length;
                Assert.IsTrue(eye.HasRefuge);
                for (float gone = 0f; gone <= eye.Length; gone += 0.5f)
                    Assert.IsTrue(SiegeMap.Inside(eye.Origin + eye.Direction * gone, 2f), "the eye leaves the floor");
                foreach (Vector3 from in party)
                {
                    Vector3 at = from;
                    const float Tick = 0.02f;
                    for (float t = 1f; t < warning + eye.Seconds; t += Tick)
                    {
                        HazardSpec now = eye;
                        now.Origin += eye.Direction * Mathf.Max(0f, t - warning) * HazardSpec.EyeSpeed;
                        if (t >= warning) Assert.IsFalse(now.Contains(at), $"run {run}: left outside at {at} after {t:0.0} s");
                        if (Vector3.Distance(at, now.Origin) > SiegeArena.EyeRadius - 1f) at += Vector3.ClampMagnitude(SiegeMap.Next(at, now.Origin) - at, SlowestChampion * Tick);
                    }
                }
            }
            Debug.Log($"[report] eye, {players} players, {warning:0.0} s: placed {placed} of {Runs}, drifts {drifted / Mathf.Max(1, placed):0.0} m");
            Assert.Greater(placed, Runs * 0.75f, "seldom any use");
        }

        // Somewhere in the plaza, within a few steps of each other.
        static List<Vector3> Party(int players, System.Random random, float within)
        {
            Vector3 middle = SiegeRefuge.Turned(random) * (3f + (within - 3f) * (float)random.NextDouble());
            var party = new List<Vector3>();
            while (party.Count < players)
            {
                Vector3 p = middle + SiegeRefuge.Turned(random) * (6f * (float)random.NextDouble());
                if (SiegeMap.Inside(p, 0.4f) && p.magnitude > SiegeShrine.Radius + 0.4f) party.Add(p);
            }
            return party;
        }

        [Test]
        public void BehindTheBoulder_IsTheOnlyShelter()
        {
            Vector3 roar = new Vector3(-9f, 0f, 2f), clear = new Vector3(3f, 0f, -5f);
            HazardSpec lee = SiegeRefuge.Lee(clear, roar, 4f);
            Vector3 away = (clear - roar).normalized;
            Assert.IsTrue(lee.HasRefuge);
            Assert.IsFalse(lee.Contains(clear));
            Assert.Less(Vector3.Distance(roar, lee.Origin), Vector3.Distance(roar, clear), "the boulder is on the wrong side");
            Assert.IsFalse(lee.Contains(lee.Origin + away * 2f));
            foreach (Vector3 p in new[] { lee.Origin - away * 1f, lee.Origin + away * (HazardSpec.LeeTo + 0.5f), clear + Vector3.Cross(Vector3.up, away) * (SiegeRefuge.LeeWidth * 0.5f + 0.1f), roar })
                Assert.IsTrue(lee.Contains(p), p + " is as good as the shelter");

            var random = new System.Random(2);
            int placed = 0;
            for (int run = 0; run < 200; run++)
            {
                List<Vector3> party = Party(1 + run % 3, random, 13f);
                if (!SiegeRefuge.TryPlace(at => Vector3.Distance(at, roar) < 6.5f ? (HazardSpec?)null : SiegeRefuge.Lee(at, roar, 4f), party, 4f, random, out HazardSpec spec)) continue;
                placed++;
                foreach (Vector3 p in party)
                {
                    float walk = SiegeRefuge.Nearest(spec, p, out Vector3 ground);
                    Assert.LessOrEqual(walk, SiegeRefuge.WalkIn(4f));
                    Assert.IsFalse(spec.Contains(ground));
                }
            }
            Assert.Greater(placed, 160, "seldom any use");
        }

        [Test]
        public void Breaker_CleavesTwiceThenSlams_AndChargesWhoeverKeepsAway()
        {
            Assert.AreEqual(BreakerBrain.Move.Cleave, BreakerBrain.Choose(2f, true, 0));
            Assert.AreEqual(BreakerBrain.Move.Cleave, BreakerBrain.Choose(2f, true, 1));
            Assert.AreEqual(BreakerBrain.Move.Slam, BreakerBrain.Choose(2f, true, 2));
            Assert.AreEqual(BreakerBrain.Move.Charge, BreakerBrain.Choose(9f, true, 2));
            Assert.AreEqual(BreakerBrain.Move.Approach, BreakerBrain.Choose(9f, false, 2));
        }

        [Test]
        public void Herald_NeverFiresTheVolleyPointBlank()
        {
            Assert.AreEqual(HeraldBrain.Move.Volley, HeraldBrain.Choose(9f, false, false, false, false));
            foreach (bool shockwave in new[] { false, true })
                foreach (bool bombard in new[] { false, true })
                    Assert.AreNotEqual(HeraldBrain.Move.Volley, HeraldBrain.Choose(2f, false, false, shockwave, bombard));
            Assert.AreEqual(HeraldBrain.Move.Channel, HeraldBrain.Choose(2f, true, true, true, true));
        }

        [Test]
        public void Herald_BacksAway_ButNotIntoTheWall()
        {
            Vector3 open = HeraldBrain.Retreat(new Vector3(8f, 0f, 0f), new Vector3(5f, 0f, 0f));
            Assert.Greater(open.x, 0.9f);

            var nearWall = new Vector3(23f, 0f, 0f);
            foreach (Vector3 from in new[] { new Vector3(20f, 0f, 0f), new Vector3(22f, 0f, 3f), new Vector3(23f, 0f, -2f), nearWall })
            {
                Vector3 way = HeraldBrain.Retreat(nearWall, from);
                Assert.AreEqual(1f, way.magnitude, 0.01f);
                Assert.Less(way.x, 0.3f, "walks into the wall");
            }
        }

        [Test]
        public void Tyrant_ChoosesByDistance()
        {
            Assert.AreEqual(TyrantBrain.Move.Cleave, TyrantBrain.Choose(2f, true, true, false, false, 0));
            Assert.AreEqual(TyrantBrain.Move.Slam, TyrantBrain.Choose(2f, true, true, false, false, 2));
            Assert.AreEqual(TyrantBrain.Move.Rings, TyrantBrain.Choose(2f, true, true, true, false, 2));
            Assert.AreEqual(TyrantBrain.Move.Charge, TyrantBrain.Choose(10f, true, true, true, false, 0));
            Assert.AreEqual(TyrantBrain.Move.Storm, TyrantBrain.Choose(10f, false, true, true, false, 0));
            Assert.AreEqual(TyrantBrain.Move.Approach, TyrantBrain.Choose(10f, false, false, true, false, 0));
            Assert.AreEqual(TyrantBrain.Move.Channel, TyrantBrain.Choose(10f, true, true, true, true, 0));
        }

        [Test]
        public void Rings_AreSteppedIntoAndThenOutOf()
        {
            var at = new Vector3(3f, 0f, -7f);
            TyrantBrain.RingPair(at, 1.6f, out HazardSpec ring, out HazardSpec circle);
            for (float r = 0f; r < TyrantBrain.RingOuter; r += 0.25f)
            {
                Vector3 p = at + Quaternion.Euler(0f, r * 100f, 0f) * Vector3.forward * r;
                Assert.IsTrue(ring.Contains(p) || circle.Contains(p), "standing still at " + r + " m is safe");
            }
            Assert.IsFalse(ring.Contains(at + Vector3.right * 3.5f), "nowhere to step in to");
            Assert.IsFalse(circle.Contains(at + Vector3.right * 4.5f), "nowhere to step out to");
            Assert.Greater((circle.Windup - ring.Windup) * SlowestChampion, circle.Length + 0.3f, "can't get out from the middle in time");
        }

        [Test]
        public void ARefuge_IsTheOnlyClearGroundInThePlaza([Values(false, true)] bool path)
        {
            var at = new Vector3(6f, 0f, -5f);
            Vector3 along = Quaternion.Euler(0f, 30f, 0f) * Vector3.forward;
            HazardSpec spec = path ? SiegeRefuge.Path(at, along, 4f) : SiegeRefuge.Spot(at, 4f);
            Assert.IsTrue(spec.HasRefuge);
            int clear = 0, struck = 0;
            for (float x = -17f; x <= 17f; x += 0.5f)
                for (float z = -17f; z <= 17f; z += 0.5f)
                {
                    var p = new Vector3(x, 0f, z);
                    if (p.magnitude > SiegeMap.PlazaRadius) continue;
                    float off = path ? Mathf.Abs(Vector3.Dot(p - at, Vector3.Cross(Vector3.up, along))) - SiegeRefuge.PathWidth * 0.5f : Vector3.Distance(p, at) - SiegeRefuge.SpotRadius;
                    if (Mathf.Abs(off) < 0.01f) continue; // right on the edge
                    Assert.AreEqual(off > 0f, spec.Contains(p), p + ", " + off + " m from the edge");
                    if (off > 0f) struck++;
                    else clear++;
                }
            Assert.Greater(clear, 50);
            Assert.Greater(struck, clear * 3, "hardly the whole arena");
            Assert.IsFalse(HazardSpec.Ring(at, TyrantBrain.RingSafe, TyrantBrain.RingOuter, 1f).HasRefuge, "an ordinary ring");
        }

        // The shortest warning there is: the last boss in its second phase, on the tiers that make bosses faster.
        const float LongestWarning = 4.5f, ShortestWarning = 4.5f * 0.85f * SiegeDifficulty.FastBossTime;

        [Test]
        public void ARefuge_IsWithinEverybodysReach_WhereverTheyStand([Values(false, true)] bool path, [Values(1, 2, 3, 4, 5)] int players, [Values(LongestWarning, ShortestWarning)] float warning)
        {
            var random = new System.Random(11);
            float Roll(float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());
            const int Runs = 120;
            int placed = 0, moved = 0;
            for (int run = 0; run < Runs; run++)
            {
                // A party in one part of the map, lanes and shop included.
                Vector3 middle;
                do middle = new Vector3(Roll(-45f, 45f), 0f, Roll(-35f, 50f));
                while (!SiegeMap.Inside(middle, 0.5f));
                var party = new List<Vector3>();
                while (party.Count < players)
                {
                    Vector3 p = middle + new Vector3(Roll(-7f, 7f), 0f, Roll(-7f, 7f));
                    if (SiegeMap.Inside(p, 0.4f) && p.magnitude > SiegeShrine.Radius + 0.4f) party.Add(p);
                }
                if (!SiegeRefuge.TryPlace(path, party, warning, random, out HazardSpec spec)) continue;
                placed++;
                bool all = true;
                foreach (Vector3 p in party)
                {
                    float walk = SiegeRefuge.Nearest(spec, p, out Vector3 ground);
                    Assert.IsTrue(SiegeMap.Inside(ground, 0.4f), "clear ground off the floor");
                    Assert.IsFalse(spec.Contains(ground));
                    if (walk < 3f) all = false;

                    // Walks there as a slow champion would, a second after it was marked.
                    Vector3 at = p;
                    float left = warning - 1f;
                    for (; left > 0f && spec.Contains(at); left -= 0.02f)
                    {
                        Vector3 way = SiegeMap.Next(at, ground) - at;
                        at += Vector3.ClampMagnitude(way, SlowestChampion * 0.02f);
                    }
                    Assert.IsFalse(spec.Contains(at), $"caught on the way from {p} to {ground}, {walk:0.0} m");
                }
                if (all) moved++;
            }
            Debug.Log($"[report] {(path ? "path" : "spot")}, {players} players, {warning:0.0} s: placed {placed} of {Runs}, everybody had to move in {moved}");
            Assert.Greater(placed, Runs * (players == 1 ? 0.95f : 0.8f), "seldom any use");
            if (players == 1) Assert.Greater(moved, placed * 0.8f, "standing still is mostly safe");
        }

        [Test]
        public void ARefuge_IsNotPlaced_WhenThePlayersAreTooFarApart()
        {
            // Far sides of the plaza, with no lane to run into: one blow reaches them both, and no one spot is in reach of both.
            var party = new List<Vector3> { new Vector3(0f, 0f, -15.5f), new Vector3(13.4f, 0f, 7.8f) };
            for (int seed = 0; seed < 20; seed++) Assert.IsFalse(SiegeRefuge.TryPlace(false, party, ShortestWarning, new System.Random(seed), out _));

            // However a party is spread over the map: whoever it would strike has time to get out.
            var random = new System.Random(5);
            int placed = 0;
            for (int run = 0; run < 300; run++)
            {
                party.Clear();
                while (party.Count < 3)
                {
                    var p = new Vector3(Mathf.Lerp(-45f, 45f, (float)random.NextDouble()), 0f, Mathf.Lerp(-35f, 50f, (float)random.NextDouble()));
                    if (SiegeMap.Inside(p, 0.4f)) party.Add(p);
                }
                if (!SiegeRefuge.TryPlace(run % 2 == 0, party, LongestWarning, random, out HazardSpec spec)) continue;
                placed++;
                foreach (Vector3 p in party)
                    if (spec.Contains(p)) Assert.LessOrEqual(SiegeRefuge.Nearest(spec, p, out _), SiegeRefuge.WalkIn(LongestWarning), p + " can't get out");
            }
            Debug.Log($"[report] three players anywhere on the map: placed {placed} of 300");
            Assert.IsFalse(SiegeRefuge.TryPlace(true, new List<Vector3>(), LongestWarning, new System.Random(1), out _), "nobody standing");
        }

        [Test]
        public void SecondVolley_FallsIntoTheGapsOfTheFirst()
        {
            Vector3[] first = SiegeBossBrain.Lanes(Vector3.forward, 5), second = SiegeBossBrain.Lanes(Vector3.forward, 4);
            Assert.AreEqual(0f, Vector3.Angle(first[2], Vector3.forward), 0.1f);
            for (int i = 0; i < second.Length; i++)
            {
                Assert.AreEqual(9f, Vector3.Angle(second[i], first[i]), 0.1f);
                Assert.AreEqual(9f, Vector3.Angle(second[i], first[i + 1]), 0.1f);
            }
        }

        [Test]
        public void Blasts_FindEveryPlayer_AndNeverOverlap()
        {
            var random = new System.Random(4);
            var players = new List<Vector3> { new Vector3(0f, 0f, -5f), new Vector3(1f, 0f, -5f), new Vector3(24f, 0f, 0f) };
            for (int run = 0; run < 50; run++)
            {
                List<Vector3> points = SiegeBossBrain.BlastPoints(players, 3, random);
                foreach (Vector3 p in players)
                    Assert.IsTrue(points.Exists(at => HazardSpec.Circle(at, SiegeBossBrain.BlastRadius, 1f).Contains(p)), "a player was left out");
                for (int i = 0; i < points.Count; i++)
                    for (int j = i + 1; j < points.Count; j++)
                        Assert.GreaterOrEqual(Vector3.Distance(points[i], points[j]), SiegeBossBrain.BlastSpacing - 0.001f);
            }
            Assert.IsEmpty(SiegeBossBrain.BlastPoints(new List<Vector3>(), 3, random), "nobody standing: nothing to aim at");
        }

        [Test]
        public void Charge_StopsShortOfTheShrineAndTheWall()
        {
            // Straight at it, past it, and away from it.
            Assert.AreEqual(7f, SiegeBossBrain.RunBefore(new Vector3(0f, 0f, -10f), Vector3.forward, 13f, Vector3.zero, 3f), 0.01f);
            Assert.AreEqual(13f, SiegeBossBrain.RunBefore(new Vector3(4f, 0f, -10f), Vector3.forward, 13f, Vector3.zero, 3f), 0.01f);
            Assert.AreEqual(13f, SiegeBossBrain.RunBefore(new Vector3(0f, 0f, -10f), Vector3.back, 13f, Vector3.zero, 3f), 0.01f);
            var nearWall = new Vector3(SiegeMap.PlazaRadius - 3f, 0f, 0f);
            Assert.AreEqual(3f, SiegeMap.Run(nearWall, Vector3.right, 13f), 0.01f);
            Assert.AreEqual(2f, SiegeMap.Run(nearWall, Vector3.right, 13f, 1f), 0.01f);
            Assert.AreEqual(13f, SiegeMap.Run(nearWall, Vector3.left, 13f), 0.01f);
        }
    }

    // The bosses fighting in a real solo run (set up as in SiegeRunTests). What another machine is shown needs a client.
    public class SiegeBossTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        NetGame game;
        NetworkManager manager;
        SiegeGame run;
        Health me;

        object Field(string name) => typeof(NetGame).GetField(name, Any).GetValue(game);
        void SetField(string name, object value) => typeof(NetGame).GetField(name, Any).SetValue(game, value);
        void Call(string name, params object[] args) => typeof(NetGame).GetMethod(name, Any).Invoke(game, args);
        string Phase => Field("phase").ToString();
        void SetSiege(string property, object value) => typeof(SiegeGame).GetProperty(property, Any).SetValue(run, value);

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            SiegeProfile.Prefix = SiegeDifficultyRuleTests.TestPrefix; // the player's own progress is never touched
            SiegeProfile.Clear();
            SceneManager.LoadScene(NetGame.MenuScene);
            yield return null;
            yield return null;
            game = NetGame.Instance;
            manager = game.GetComponent<NetworkManager>();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            SiegeProfile.Clear();
            SiegeProfile.Prefix = SiegeProfile.RealPrefix;
            if (manager != null) manager.Shutdown();
            yield return null;
            yield return null;
            if (game != null) Object.Destroy(game.gameObject);
            Scene last = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("After bosses " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(last);
        }

        IEnumerator StartRun()
        {
            Call("StartSolo");
            Assert.AreEqual("Lobby", Phase, (string)Field("notice"));
            int index = Array.FindIndex(CharacterSelectView.Roster, c => c.prefabPath.EndsWith("_Vael"));
            Assert.GreaterOrEqual(index, 0);
            Call("SetMyCharacter", index);
            yield return null;
            Call("SetMyReady", true);
            for (float end = Time.realtimeSinceStartup + 20f; Phase != "Playing" && Time.realtimeSinceStartup < end;)
            {
                if (Phase == "Prep")
                {
                    SetField("countdownEnd", 0f);
                    if ((bool)Field("prepLocked")) SetField("prepGoTime", 0f);
                }
                yield return null;
            }
            Assert.AreEqual("Playing", Phase);
            run = SiegeGame.Current;
            Assert.IsNotNull(run);
            me = NetPlayer.Local.Health;
        }

        // The boss of `wave` alone, in a wave that lasts for as long as it lives.
        SiegeEnemy Face(int wave) => Face(SiegeTuning.BossOf(wave));

        static int WaveOf(SiegeEnemyKind boss) => boss == SiegeEnemyKind.BossBreaker ? 5 : boss == SiegeEnemyKind.BossHerald ? 10 : 15;

        SiegeEnemy Face(SiegeEnemyKind kind)
        {
            SetSiege("Wave", WaveOf(kind));
            SiegeEnemy boss = run.SpawnEnemy(kind, false, Quaternion.Euler(0f, 67.5f, 0f) * Vector3.forward * 14f);
            SetSiege("Stage", SiegeStage.Wave);
            return boss;
        }

        static SiegeHazard[] Hazards => Object.FindObjectsByType<SiegeHazard>();
        static SiegeHazard Marked(HazardShape shape) => Array.Find(Hazards, h => h.Spec.Shape == shape);
        static bool Channelling => Array.Exists(Hazards, h => h.Spec.Tint == HazardSpec.Channel);

        // Loops run until a game time or a real one, never for a number of frames: headless frames are far shorter.
        static Func<bool> Within(float gameSeconds, float realSeconds)
        {
            float gameEnd = Time.time + gameSeconds, realEnd = Time.realtimeSinceStartup + realSeconds;
            return () => Time.time < gameEnd && Time.realtimeSinceStartup < realEnd;
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Boss_UsesItsAttacks_WithinTheDamageLimit([Values(SiegeEnemyKind.BossBreaker, SiegeEnemyKind.BossHerald, SiegeEnemyKind.BossTyrant, SiegeEnemyKind.BossColossus,
            SiegeEnemyKind.BossWeaver, SiegeEnemyKind.BossTempest, SiegeEnemyKind.BossMatriarch)] SiegeEnemyKind kind)
        {
            yield return StartRun();
            int wave = WaveOf(kind);
            // Sturdy enough to live through a few of its blows however far enemies' damage has grown.
            float growth = SiegeTuning.DamageGrowth(wave);
            float sturdy = me.Max * (growth - 1f);
            me.SetRunMaxHealth(sturdy);
            SiegeEnemy boss = Face(kind);
            // All but the Herald change below half health. They start just above it, so both phases are seen.
            bool changes = kind != SiegeEnemyKind.BossHerald;
            if (changes) boss.Health.Strike(Hit.Direct(boss.Health.Max * 0.45f), me.gameObject, null, true);

            float worst = 0f, nearest = float.MaxValue;
            int blows = 0, devastated = 0;
            bool shrineHurt = false;
            me.DamageTaken += (dealt, source) =>
            {
                if (boss == null || source != boss.gameObject) return;
                // The one blow that is meant to take most of a hero's health, and exactly that much of it.
                if (Mathf.Abs(dealt - me.Max * SiegeBossBrain.DevastateShare) < 0.5f)
                {
                    devastated++;
                    return;
                }
                worst = Mathf.Max(worst, dealt);
                blows++;
            };
            var seen = new HashSet<string>();
            Time.timeScale = 6f;
            float began = Time.time;
            for (Func<bool> on = Within(80f, 25f); on();)
            {
                Assert.IsNotNull(boss);
                foreach (SiegeHazard h in Hazards)
                    if (!h.Spec.OfBasic) seen.Add(h.Spec.Shape + (h.Spec.Tint == HazardSpec.Heavy ? " heavy" : h.Spec.Tint == HazardSpec.Channel ? " channel" : h.Spec.HasRefuge ? " ruin"
                        : h.Spec.Tint != HazardSpec.Danger ? " call" : ""));
                foreach (SiegeEnemy e in SiegeEnemy.All.ToArray()) // what it calls would hurt the shrine for it
                    if (e != boss && !e.Health.IsDead) e.Health.TakeDamage(100000f, null, true);
                me.SetRunMaxHealth(sturdy); // a level gained from those sets it afresh
                if (me.Current < me.Max * 0.8f && !me.IsDead) me.ResetHealth();
                if (run.Shrine.Current < run.Shrine.Max) shrineHurt = true;
                run.Shrine.Set(run.Shrine.Max);
                nearest = Mathf.Min(nearest, new Vector2(boss.transform.position.x, boss.transform.position.z).magnitude);
                if (changes && Time.time - began > 25f && boss.Health.Normalized > 0.5f)
                    boss.Health.Strike(Hit.Direct(boss.Health.Max * 0.1f), me.gameObject, null, true);
                yield return null;
            }

            string report = $"wave {wave}: {kind}, {blows} blows, worst {worst:0.0} of {me.Max:0}, {devastated} times the whole arena, marked: {string.Join(", ", seen)}";
            Debug.Log(report);
            var expected = new Dictionary<SiegeEnemyKind, string[]>
            {
                { SiegeEnemyKind.BossBreaker, new[] { "Cone", "Circle heavy", "Path ruin", "Rock" } },
                { SiegeEnemyKind.BossHerald, new[] { "Line", "Circle", "Circle channel", "Ring ruin", "Wall" } },
                { SiegeEnemyKind.BossTyrant, new[] { "Cone", "Ring", "Circle heavy", "Circle channel", "Path ruin", "Ring ruin" } },
                { SiegeEnemyKind.BossColossus, new[] { "Cone", "Circle heavy", "Ring", "Rock", "Lee ruin" } },
                { SiegeEnemyKind.BossWeaver, new[] { "Line", "Line heavy", "Wall", "Path ruin" } },
                { SiegeEnemyKind.BossTempest, new[] { "Cone", "Circle", "Line heavy", "Eye ruin", "Path ruin" } },
                { SiegeEnemyKind.BossMatriarch, new[] { "Cone", "Circle heavy", "Pool", "Circle call", "Ring ruin" } },
            }[kind];
            foreach (string attack in expected) Assert.IsTrue(seen.Contains(attack), "never used: " + attack + " (" + report + ")");
            Assert.Greater(blows, 0, report);
            Assert.LessOrEqual(worst, 36f * growth, report);
            Assert.Greater(devastated, 0, "standing still in the whole arena's blow was safe; " + report);
            Assert.IsTrue(shrineHurt, "the shrine was never threatened; " + report);
            Assert.GreaterOrEqual(nearest, SiegeShrine.Radius, "it walked into the shrine");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator WithEveryoneDown_TheShrineOutlastsARespawn([Values(SiegeEnemyKind.BossBreaker, SiegeEnemyKind.BossHerald, SiegeEnemyKind.BossTyrant, SiegeEnemyKind.BossColossus,
            SiegeEnemyKind.BossWeaver, SiegeEnemyKind.BossTempest, SiegeEnemyKind.BossMatriarch)] SiegeEnemyKind kind)
        {
            yield return StartRun();
            SiegeEnemy boss = Face(kind);
            Time.timeScale = 6f;
            for (Func<bool> on = Within(10f, 5f); !me.IsDead && on();)
            {
                me.Strike(Hit.Direct(100000f), boss.gameObject, null, true);
                yield return null;
            }
            Assert.IsTrue(me.IsDead);
            var returns = (Dictionary<ulong, float>)typeof(SiegeGame).GetField("returnsAt", Any).GetValue(run);
            returns[manager.LocalClientId] = Time.time + 100000f;

            for (Func<bool> on = Within(40f, 12f); run.Shrine.Normalized >= 1f && on();) yield return null;
            Assert.Less(run.Shrine.Normalized, 1f, "a boss with nobody to fight left the shrine alone");
            for (Func<bool> on = Within(SiegeTuning.RespawnSeconds, 12f); on();) yield return null;
            Debug.Log($"[report] {kind}: shrine at {run.Shrine.Normalized:P0} after {SiegeTuning.RespawnSeconds} s with the boss alone");
            Assert.That(run.Shrine.Normalized, Is.InRange(0.5f, 0.95f));
        }

        // The real wave, escort and all, left alone just when it is at its fullest: the worst moment for a lone player to fall.
        [UnityTest, Timeout(120000)]
        public IEnumerator WithEveryoneDown_MidWave_TheShrineOutlastsARespawn([Values(SiegeEnemyKind.BossBreaker, SiegeEnemyKind.BossHerald, SiegeEnemyKind.BossTyrant, SiegeEnemyKind.BossColossus,
            SiegeEnemyKind.BossWeaver, SiegeEnemyKind.BossTempest, SiegeEnemyKind.BossMatriarch)] SiegeEnemyKind kind)
        {
            yield return StartRun();
            int wave = WaveOf(kind);
            if (wave == 15) EndWith(kind);
            SetSiege("Wave", wave);
            SetSiege("StageEnds", 0f);
            Time.timeScale = 6f;
            for (Func<bool> on = Within(30f, 15f); on();)
            {
                me.ResetHealth();
                run.Shrine.Set(run.Shrine.Max);
                yield return null;
            }
            Assert.AreEqual(SiegeStage.Wave, run.Stage);
            for (Func<bool> on = Within(5f, 5f); !me.IsDead && on();)
            {
                me.Strike(Hit.Direct(100000f), run.Boss.gameObject, null, true);
                yield return null;
            }
            Assert.IsTrue(me.IsDead);
            Assert.AreEqual(kind, run.Boss.Kind);
            int near = SiegeEnemy.All.Count;
            for (Func<bool> on = Within(SiegeTuning.RespawnSeconds + 2f, 15f); me.IsDead && !run.Finished && on();) yield return null;
            Debug.Log($"[report] {kind}: shrine at {run.Shrine.Normalized:P0} after a respawn with {near} to {SiegeEnemy.All.Count} enemies about");
            Assert.IsFalse(run.Finished, "one fall ended the run");
            Assert.IsFalse(me.IsDead);
            Assert.GreaterOrEqual(run.Shrine.Normalized, 0.15f);
        }

        // There is nearly always a crowd about by now, and he calls all the same, as many as are worth calling.
        [UnityTest, Timeout(120000)]
        public IEnumerator TheHerald_CallsSwarmers_BesideAnEscort()
        {
            yield return StartRun();
            SiegeEnemy boss = Face(10);
            me.Invulnerable = true;
            for (int i = 0; i < 2 * SiegeTuning.PackRow; i++) run.SpawnEnemy(SiegeEnemyKind.Swarmer, false, SiegeMap.Gate(i % 3));
            yield return null;
            foreach (string other in new[] { "channelAt", "shockwaveAt", "bombardAt" }) typeof(HeraldBrain).GetField(other, Any).SetValue(boss.Brain, float.MaxValue);
            typeof(HeraldBrain).GetField("callAt", Any).SetValue(boss.Brain, 0f);
            int before = SiegeEnemy.All.Count, called = (2 + NetPlayer.All.Count) * SiegeTuning.SwarmersCalled(10);
            Time.timeScale = 4f;
            for (Func<bool> on = Within(20f, 10f); SiegeEnemy.All.Count == before && on();) yield return null;
            for (Func<bool> on = Within(1f, 5f); on();) yield return null;
            Assert.AreEqual(before + called, SiegeEnemy.All.Count);
            foreach (SiegeEnemy e in SiegeEnemy.All.Skip(before))
                Assert.IsTrue(SiegeMap.Inside(e.transform.position, 0.3f), "called into a wall at " + e.transform.position);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator StunningTheChannel_StopsIt_AndLeavesTheBossOpen()
        {
            yield return StartRun();
            SiegeEnemy boss = Face(10);
            Time.timeScale = 6f;
            for (Func<bool> on = Within(60f, 20f); !Channelling && on();)
            {
                if (me.Current < me.Max * 0.5f && !me.IsDead) me.ResetHealth();
                yield return null;
            }
            Assert.IsTrue(Channelling, "it never channelled");
            Time.timeScale = 1f;
            Stunned.Apply(boss.gameObject, 2f);
            yield return new WaitForSeconds(0.1f);
            Assert.IsTrue(boss.Staggered);
            Assert.IsFalse(Channelling, "the channel went on");
        }

        // Once standing still and once on the clear ground.
        [UnityTest, Timeout(120000)]
        public IEnumerator TheWholeArena_TakesItsShareOfWhoeverStaysInIt_AndNothingOnTheClearGround([Values(SiegeEnemyKind.BossBreaker, SiegeEnemyKind.BossHerald, SiegeEnemyKind.BossTyrant,
            SiegeEnemyKind.BossColossus, SiegeEnemyKind.BossWeaver, SiegeEnemyKind.BossTempest, SiegeEnemyKind.BossMatriarch)] SiegeEnemyKind kind, [Values(false, true)] bool goes)
        {
            yield return StartRun();
            me.Armor = 0.4f; // makes no difference to it
            SiegeEnemy boss = Face(kind);
            Time.timeScale = 6f;
            SiegeHazard blow = null;
            for (Func<bool> on = Within(70f, 25f); blow == null && on();)
            {
                if (!me.IsDead) me.ResetHealth();
                blow = Array.Find(Hazards, h => h.Spec.HasRefuge && h.Spec.Shape != HazardShape.Eye);
                yield return null;
            }
            Assert.IsNotNull(blow, "it never used it");
            Assert.AreEqual(kind == SiegeEnemyKind.BossColossus ? HazardShape.Lee : kind == SiegeEnemyKind.BossHerald || kind == SiegeEnemyKind.BossMatriarch ? HazardShape.Ring : HazardShape.Path, blow.Spec.Shape);
            // Nothing but the blow itself: no rocks, bolts or pools from before it, and nobody it has called.
            foreach (SiegeHazard other in Hazards) if (other != blow) SiegeHazard.Cancel(IdOf(other));
            foreach (Projectile shot in Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None)) Object.Destroy(shot.gameObject);
            Time.timeScale = 2f;

            Stunned.Apply(boss.gameObject, 1f);
            yield return null;
            yield return null;
            Assert.IsTrue(blow != null, "a stun stopped it");
            Transform body = me.transform;
            Vector3 inIt = body.position;
            for (int turn = 0; !blow.Spec.Contains(inIt) && turn < 36; turn++) inIt = SiegeMap.Keep(blow.Spec.Origin + Quaternion.Euler(0f, turn * 10f, 0f) * Vector3.forward * 5f, 0.5f);
            Assert.IsTrue(SiegeHazard.MustReach(inIt, out Vector3 clear), "it doesn't say where to go");
            Vector3 to = goes ? clear : inIt;
            to.y = body.position.y;
            MovementSim.Place(me.GetComponent<CharacterController>(), body, to);
            yield return null;
            Assert.AreEqual(!goes, SiegeHazard.MustReach(body.position, out _));

            me.ResetHealth();
            float before = me.Current, taken = 0f, shrine = run.Shrine.Current;
            me.DamageTaken += (dealt, _) => taken += dealt;
            for (Func<bool> on = Within(8f, 15f); blow != null && on();)
            {
                foreach (SiegeEnemy e in SiegeEnemy.All.ToArray())
                    if (e != boss && !e.Health.IsDead) e.Health.TakeDamage(100000f, null, true);
                yield return null;
            }
            Assert.IsTrue(blow == null, "it never struck");
            Assert.AreEqual(goes ? 0f : before * SiegeBossBrain.DevastateShare, taken, 0.5f);
            Assert.IsFalse(me.IsDead);
            Assert.AreEqual(shrine, run.Shrine.Current, 1f, "the shrine was struck as well"); // give or take a swarmer
            Assert.IsFalse(boss.Attacking || boss.Ready, "no opening after it");
        }

        static int IdOf(SiegeHazard hazard) => (int)typeof(SiegeHazard).GetField("id", Any).GetValue(hazard);

        // This run ends with this one.
        void EndWith(SiegeEnemyKind kind)
        {
            var order = new List<SiegeEnemyKind>(SiegeFinalBosses.All);
            order.Remove(kind);
            order.Insert(0, kind);
            typeof(SiegeGame).GetField("finalBosses", Any).SetValue(run, order);
        }

        void Stand(Vector3 at)
        {
            at.y = me.transform.position.y;
            MovementSim.Place(me.GetComponent<CharacterController>(), me.transform, at);
        }

        // The last wave with nobody in it, but one still to come that never does: an empty one would be won, and clear the floor.
        void KeepWaveOpen()
        {
            SetSiege("Wave", 15);
            ((List<SiegeSpawn>)typeof(SiegeGame).GetField("queue", Any).GetValue(run)).Add(new SiegeSpawn { Kind = SiegeEnemyKind.Swarmer });
            typeof(SiegeGame).GetField("nextSpawn", Any).SetValue(run, float.MaxValue);
            SetSiege("Stage", SiegeStage.Wave);
        }

        // One mark laid down by hand, with no boss about.
        SiegeHazard Lay(SiegeAttack attack)
        {
            int id = run.StartHazard(null, attack);
            return Array.Find(Hazards, h => IdOf(h) == id);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator AWall_StrikesWhoeverIsInItsWay_Once_AndNobodyInItsGap([Values(false, true)] bool inTheGap)
        {
            yield return StartRun();
            KeepWaveOpen();
            var wall = new HazardSpec { Shape = HazardShape.Wall, Origin = new Vector3(-6f, 0f, -20f), Direction = Vector3.forward, Length = 40f, Width = SiegeArena.GapWidth, Windup = 0.5f, Tint = HazardSpec.Danger };
            float taken = 0f;
            int times = 0;
            me.SetRunMaxHealth(1000f);
            me.ResetHealth();
            me.DamageTaken += (dealt, _) => { taken += dealt; times++; };
            Stand(new Vector3(inTheGap ? -6f : 5f, 0f, -6f));
            SiegeHazard mark = Lay(new SiegeAttack { Spec = wall, Damage = 20f });
            float ends = Time.time + wall.Windup + wall.Seconds;
            Assert.IsTrue(SiegeHazard.ArenaTaken);
            Vector3 from = mark.transform.position;
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(0, times, "struck before it came");
            Assert.AreEqual(HazardSpec.WallSpeed, mark.transform.position.z - from.z, 0.8f, "metres in its first second");
            Time.timeScale = 4f;
            for (Func<bool> on = Within(12f, 10f); mark != null && on();)
            {
                Stand(new Vector3(inTheGap ? -6f : 5f, 0f, -6f));
                yield return null;
            }
            Assert.IsTrue(mark == null, "it never ended");
            Assert.GreaterOrEqual(Time.time, ends - 0.05f, "it didn't cross the whole floor");
            Assert.AreEqual(inTheGap ? 0 : 1, times);
            if (!inTheGap) Assert.Greater(taken, 20f);
            Assert.IsFalse(SiegeHazard.ArenaTaken);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheStorm_BitesOutsideItsEye_WhereverThatHasDriftedTo([Values(false, true)] bool follows)
        {
            yield return StartRun();
            KeepWaveOpen();
            var eye = new HazardSpec { Shape = HazardShape.Eye, Origin = new Vector3(-8f, 0f, -6f), Direction = Vector3.right, Length = 16f, Width = SiegeArena.EyeRadius, Windup = 0.5f, Tint = HazardSpec.Ruin };
            int early = 0, late = 0;
            me.SetRunMaxHealth(5000f);
            me.ResetHealth();
            float began = Time.time;
            me.DamageTaken += (_, __) => { if (Time.time < began + 2f) early++; else late++; };
            Stand(eye.Origin);
            SiegeHazard mark = Lay(new SiegeAttack { Spec = eye, Damage = 4f });
            Time.timeScale = 3f;
            for (Func<bool> on = Within(12f, 10f); mark != null && on();)
            {
                Stand(follows ? mark.Now.Origin : eye.Origin);
                Assert.AreEqual(mark.Now.Contains(me.transform.position), SiegeHazard.MustReach(me.transform.position, out _));
                yield return null;
            }
            Assert.IsTrue(mark == null, "it never ended");
            Assert.GreaterOrEqual(Time.time, began + eye.Windup + eye.Seconds - 0.05f, "it broke off");
            Assert.AreEqual(0, early, "bitten inside the eye");
            if (follows) Assert.AreEqual(0, late);
            else Assert.That(late, Is.InRange(6, 14), "bites after the eye had gone");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator APool_StaysAndBites_AndTwoAreNoWorseThanOne([Values(1, 2)] int pools)
        {
            yield return StartRun();
            KeepWaveOpen();
            var at = new Vector3(7f, 0f, -5f);
            Stand(at);
            me.SetRunMaxHealth(5000f);
            me.ResetHealth();
            int bites = 0;
            me.DamageTaken += (_, __) => bites++;
            for (int i = 0; i < pools; i++)
                Lay(new SiegeAttack { Spec = new HazardSpec { Shape = HazardShape.Pool, Origin = at + Vector3.right * i, Length = 2.3f, Width = 4f, Windup = 0.5f, Tint = HazardSpec.Danger }, Damage = 4f });
            Assert.AreEqual(pools, SiegeHazard.Pools);
            Assert.IsTrue(SiegeHazard.Fouled(at + Vector3.back * 3f, 1f));
            Assert.IsFalse(SiegeHazard.ArenaTaken, "pools don't keep anything else from happening");
            Time.timeScale = 3f;
            for (Func<bool> on = Within(8f, 10f); SiegeHazard.Pools > 0 && on();)
            {
                Stand(at);
                yield return null;
            }
            Assert.AreEqual(0, SiegeHazard.Pools, "it never dried up");
            Assert.That(bites, Is.InRange(7, 9), "bites in four seconds");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ANest_IsCrushedByStandingOnIt_AndHatchesOtherwise([Values(false, true)] bool stands)
        {
            yield return StartRun();
            SiegeEnemy boss = Face(SiegeEnemyKind.BossMatriarch);
            Time.timeScale = 4f;
            SiegeHazard nest = null;
            for (Func<bool> on = Within(40f, 20f); nest == null && on();)
            {
                if (!me.IsDead) me.ResetHealth();
                nest = Array.Find(Hazards, h => h.Spec.Length == SiegeBossBrain.NestRadius);
                yield return null;
            }
            Assert.IsNotNull(nest, "it never laid any");
            HazardSpec spec = nest.Spec;
            // The first to hatch of those just laid.
            foreach (SiegeHazard h in Hazards)
                if (h.Spec.Length == SiegeBossBrain.NestRadius && h.Spec.Windup < spec.Windup) spec = (nest = h).Spec;
            Vector3 elsewhere = SiegeMap.Keep(-spec.Origin.normalized * 9f, 0.5f);
            int before = 0;
            for (Func<bool> on = Within(12f, 12f); nest != null && on();)
            {
                if (!me.IsDead) me.ResetHealth();
                Stand(stands ? spec.Origin : elsewhere);
                before = SiegeEnemy.All.Count;
                yield return null;
            }
            Assert.AreEqual(before + (stands ? 0 : 2), SiegeEnemy.All.Count);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator StaggeringTheWeaver_CallsOffItsWalls()
        {
            yield return StartRun();
            SiegeEnemy boss = Face(SiegeEnemyKind.BossWeaver);
            Time.timeScale = 4f;
            for (Func<bool> on = Within(40f, 20f); on();)
            {
                if (!me.IsDead) me.ResetHealth();
                SiegeHazard wall = Marked(HazardShape.Wall);
                if (wall != null && wall.transform.position.magnitude < SiegeMap.PlazaRadius - 4f) break; // on its way
                yield return null;
            }
            Assert.IsNotNull(Marked(HazardShape.Wall), "it never sent one");
            Time.timeScale = 1f;
            boss.Stagger();
            yield return new WaitForSeconds(0.2f);
            Assert.IsNull(Marked(HazardShape.Wall));
            Assert.IsFalse(SiegeHazard.ArenaTaken);
        }

        // The last wave as the run brings it, and the one five waves on, where the tier with two bosses brings the same one back.
        [UnityTest, Timeout(120000)]
        public IEnumerator TheRunsOwnFinalBoss_LeadsTheLastWave_AndIsRemembered()
        {
            yield return StartRun();
            var plan = new List<SiegeSpawn>();
            void Cast(int wave, int tier)
            {
                SetSiege("Wave", wave);
                plan = SiegeTuning.Plan(wave, 1, 1f, new System.Random(1));
                SiegeDifficulty.Apply(tier, wave, plan);
                typeof(SiegeGame).GetMethod("CastFinalBoss", Any).Invoke(run, new object[] { plan });
            }
            Assert.IsNull(SiegeProfile.LastFinalBoss);
            Cast(10, 5);
            Assert.AreEqual(SiegeEnemyKind.BossHerald, plan[0].Kind);
            Assert.AreEqual(SiegeEnemyKind.BossBreaker, plan[1].Kind);
            Assert.IsNull(SiegeProfile.LastFinalBoss, "a run that never got there uses none up");
            Cast(15, 5);
            SiegeEnemyKind first = run.FinalBoss(15);
            CollectionAssert.Contains(SiegeFinalBosses.All, first);
            Assert.AreEqual(first, plan[0].Kind);
            Assert.AreEqual(first, run.BossOf(15));
            Assert.AreEqual(SiegeEnemyKind.BossHerald, plan[1].Kind);
            Assert.AreEqual(first, SiegeProfile.LastFinalBoss);
            Cast(20, 5);
            Assert.AreEqual(SiegeEnemyKind.BossBreaker, plan[0].Kind);
            Assert.AreEqual(first, plan[1].Kind, "another one came back");
            var met = new HashSet<SiegeEnemyKind>();
            for (int wave = 15; wave <= 75; wave += 15) Assert.IsTrue(met.Add(run.FinalBoss(wave)), "met twice before all of them were met once");

            EndWith(SiegeEnemyKind.BossWeaver);
            SetSiege("Wave", 15);
            SetSiege("Stage", SiegeStage.Warmup);
            SetSiege("StageEnds", 0f);
            string line = null;
            void Heard(string title, string under) { if (title == "WAVE 15") line = under; }
            SiegeGame.Announced += Heard;
            for (Func<bool> on = Within(10f, 10f); run.Boss == null && on();) yield return null;
            SiegeGame.Announced -= Heard;
            Assert.AreEqual(SiegeEnemyKind.BossWeaver, run.Boss.Kind);
            Assert.AreEqual(SiegeBosses.Title(SiegeEnemyKind.BossWeaver), line);
            Assert.AreEqual("The Weaver", run.Boss.DisplayName);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator PassingThroughAHeavyBlow_StaggersTheBoss()
        {
            yield return StartRun();
            SiegeEnemy boss = Face(5);
            me.Invulnerable = true;
            Time.timeScale = 6f;
            for (Func<bool> on = Within(60f, 20f); !boss.Staggered && on();) yield return null;
            Assert.IsTrue(boss.Staggered);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Staggered_EverythingItHadMarkedIsCalledOff()
        {
            yield return StartRun();
            SiegeEnemy boss = Face(10);
            Time.timeScale = 4f;
            for (Func<bool> on = Within(40f, 15f); Hazards.Length < 3 && on();) yield return null;
            Assert.GreaterOrEqual(Hazards.Length, 3, "it never marked several places at once");
            Time.timeScale = 1f;
            boss.Stagger();
            yield return new WaitForSeconds(0.2f);
            Assert.IsEmpty(Hazards);
        }
    }
}
