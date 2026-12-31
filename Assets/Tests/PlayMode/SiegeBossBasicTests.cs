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
    // The bosses' basic attacks, in a real solo run against a scripted hero who walks as fast as the slowest champion and never
    // stands in marked ground as it strikes. Every frame is worth the same game time and the bosses' dice are seeded.
    public class SiegeBossBasicTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        const float Frame = 0.02f, WalkSpeed = 4.8f, Frailest = 175f;

        static readonly SiegeEnemyKind[] Bosses =
        {
            SiegeEnemyKind.BossBreaker, SiegeEnemyKind.BossHerald, SiegeEnemyKind.BossTyrant, SiegeEnemyKind.GateWarden, SiegeEnemyKind.BossGatemaster,
        };
        static readonly SiegeEnemyKind[] FinalBosses = { SiegeEnemyKind.BossBreaker, SiegeEnemyKind.BossHerald, SiegeEnemyKind.BossTyrant, SiegeEnemyKind.BossGatemaster };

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
            Health.DamageResolved -= Count;
            Time.captureDeltaTime = 0f;
            SiegeProfile.Clear();
            SiegeProfile.Prefix = SiegeProfile.RealPrefix;
            if (manager != null) manager.Shutdown();
            yield return null;
            yield return null;
            if (game != null) Object.Destroy(game.gameObject);
            Scene last = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("After boss basics " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(last);
        }

        IEnumerator StartRun()
        {
            Call("StartSolo");
            Assert.AreEqual("Lobby", Phase, (string)Field("notice"));
            Call("SetMyCharacter", Array.FindIndex(CharacterSelectView.Roster, c => c.prefabPath.EndsWith("_Psyker")));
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
            Assert.AreEqual(Frailest, me.Max, 0.1f, "the Psyker is the frailest champion");
            Time.captureDeltaTime = Frame;
            byBasics = byMarks = byShrine = 0f;
            marksThatHit = "";
            Health.DamageResolved += Count;
        }

        SiegeEnemy boss;

        // The wave each is met on.
        static int WaveOf(SiegeEnemyKind kind) =>
            kind == SiegeEnemyKind.BossBreaker ? 5 : kind == SiegeEnemyKind.GateWarden ? 8 : kind == SiegeEnemyKind.BossHerald ? 10 : 15;

        SiegeEnemy Face(SiegeEnemyKind kind, int wave, Vector3 at, bool finale = false)
        {
            if (finale) SetSiege("FinaleFrom", wave);
            SetSiege("Wave", wave);
            boss = run.SpawnEnemy(kind, false, at);
            SetSiege("Stage", SiegeStage.Wave);
            typeof(SiegeBossBrain).GetField("random", Any).SetValue(boss.Brain, new System.Random(7));
            return boss;
        }

        static Vector3 Field(SiegeEnemyKind kind) => kind == SiegeEnemyKind.GateWarden ? SiegeMap.Gate(0) : SiegeMap.Path(0)[1].normalized * 12f;

        // --- What hurt the hero ---------------------------------------------------------------------------------------------

        float byBasics, byMarks, byShrine; // what the shrine lost, as a share of its health
        string marksThatHit;

        void Count(Health victim, float dealt, GameObject source)
        {
            if (victim != me || dealt <= 0f || boss == null || source != boss.gameObject) return;
            if (victim.ResolvingBasic) byBasics += dealt;
            else
            {
                byMarks += dealt;
                marksThatHit += $" {dealt:0} at {Time.time - began:0.0} s;";
            }
        }

        // --- The scripted hero ----------------------------------------------------------------------------------------------

        static SiegeHazard[] Hazards => Object.FindObjectsByType<SiegeHazard>();
        static readonly FieldInfo HazardStart = typeof(SiegeHazard).GetField("start", Any);
        static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

        struct Danger
        {
            public HazardSpec Spec;
            public float From, Until; // game time it hurts
            public float Shot;        // when a bolt sets out down it; 0: none does
        }

        readonly List<Danger> dangers = new List<Danger>();
        readonly HashSet<SiegeHazard> met = new HashSet<SiegeHazard>();
        float began;

        void LookAtTheMarks()
        {
            dangers.RemoveAll(d => d.Until < Time.time);
            HashSet<SiegeHazard> now = new HashSet<SiegeHazard>(Hazards);
            // Called off: nothing to avoid any more.
            if (boss.Staggered) dangers.Clear();
            foreach (SiegeHazard h in now)
            {
                if (h.Spec.OfBasic || !met.Add(h)) continue;
                float at = (float)HazardStart.GetValue(h) + h.Spec.Windup;
                // Bolts fly down some lanes and the boss runs down others once the mark has filled.
                bool bolt = h.Spec.Shape == HazardShape.Line && h.Spec.Width < 1f, charge = h.Spec.Shape == HazardShape.Line && h.Spec.Tint == HazardSpec.Heavy;
                // Not at the last moment: it means to be out of there a little earlier.
                dangers.Add(new Danger { Spec = h.Spec, From = at - 0.2f, Until = at + (charge ? 1f : bolt ? 1.2f : 0.05f), Shot = bolt ? at : 0f });
            }
        }

        // A way out: straight to one spot, and from `Turn` (game time) on to another. In under a red ring first, say, and then out of
        // the circle inside it.
        struct Way
        {
            public Vector3 To, Then;
            public float Turn;

            public Vector3 At(Vector3 from, float t)
            {
                Vector3 p = Vector3.MoveTowards(from, To, WalkSpeed * (Mathf.Min(t, Mathf.Max(Turn, Time.time)) - Time.time));
                return t <= Turn ? p : Vector3.MoveTowards(p, Then, WalkSpeed * (t - Mathf.Max(Turn, Time.time)));
            }
        }

        static Way Straight(Vector3 to) => new Way { To = to, Then = to, Turn = float.MaxValue };

        // For how long somebody who goes this way and stays at its end is in danger; 0 if never.
        float HurtFor(Vector3 from, Way way)
        {
            const float Step = 0.05f;
            float hurt = 0f;
            foreach (Danger d in dangers)
                for (float t = Mathf.Max(d.From, Time.time); t <= d.Until; t += Step)
                {
                    Vector3 p = way.At(from, t);
                    float off = Flat(p, d.Spec.Origin);
                    bool inside = d.Spec.Shape == HazardShape.Ring && off < d.Spec.Width + 0.35f ? off > d.Spec.Width - 0.2f : d.Spec.Contains(p, 0.5f);
                    // Its bolt has gone past, or isn't there yet.
                    if (d.Shot > 0f && Mathf.Abs(off - 1f - 15f * (t - d.Shot)) > 3f) inside = false;
                    if (inside) hurt += Step;
                }
            return hurt;
        }

        // The cover on the plaza: nobody walks through it.
        bool CoverBetween(Vector3 a, Vector3 b)
        {
            Vector3 way = b - a, chest = a + Vector3.up;
            if (way.sqrMagnitude < 0.0001f) return false;
            foreach (RaycastHit hit in Physics.SphereCastAll(chest, 0.45f, way.normalized, way.magnitude, ~0, QueryTriggerInteraction.Ignore))
                if (hit.distance > 0f && hit.collider.GetComponentInParent<Health>() == null && hit.normal.y < 0.5f) return true;
            return false;
        }

        Way? plan;

        // One frame of walking: to the spot nearest to where it wants to be where it is out of danger, or is for the shortest time.
        void Walk(Vector3 want)
        {
            Vector3 from = me.transform.position;
            from.y = want.y = 0f;
            from = SiegeMap.Keep(from, 0.5f); // squeezed against the edge, no way would count as open
            Way best = Straight(from);
            float bestHurt = float.MaxValue, bestAway = float.MaxValue;
            void Try(Way way)
            {
                float hurt = HurtFor(from, way), away = Flat(way.Then, want);
                if (hurt > bestHurt || hurt == bestHurt && away >= bestAway) return;
                bestHurt = hurt;
                bestAway = away;
                best = way;
            }
            bool Free(Vector3 a, Vector3 b) => Fighting(b) && SiegeMap.Open(a, b) && !CoverBetween(a, b);
            // Once on its way out it sticks to it for as long as that leads out.
            if (dangers.Count > 0 && plan.HasValue && HurtFor(from, plan.Value) <= 0f) best = plan.Value;
            else
            {
                if (Free(from, want)) Try(Straight(want));
                Try(Straight(from));
                for (int turn = 0; turn < 24; turn++)
                    for (float r = 0.5f; r <= 8f; r += 0.75f)
                    {
                        Vector3 to = from + Quaternion.Euler(0f, turn * 15f, 0f) * Vector3.forward * r;
                        if (Free(from, to)) Try(Straight(to));
                    }
                // No one spot is out of all of it: two after another, turning as one of the dangers is over, or at once to get round cover.
                if (bestHurt > 0f)
                    foreach (Danger d in dangers.ToArray())
                        for (int turn = 0; turn < 12; turn++)
                            for (float r = 0f; r <= 7f; r += 1.75f)
                            {
                                Vector3 to = from + Quaternion.Euler(0f, turn * 30f, 0f) * Vector3.forward * r;
                                if (!Free(from, to)) continue;
                                for (int next = 0; next < 12; next++)
                                    for (float r2 = 2f; r2 <= 8f; r2 += 2f)
                                    {
                                        Vector3 then = to + Quaternion.Euler(0f, next * 30f, 0f) * Vector3.forward * r2;
                                        if (bestHurt <= 0f || !Free(to, then)) continue;
                                        Try(new Way { To = to, Then = then, Turn = d.Until + 0.02f });
                                        Try(new Way { To = to, Then = then, Turn = Time.time + r / WalkSpeed });
                                    }
                            }
            }
            plan = dangers.Count > 0 ? best : (Way?)null;
            Vector3 step = best.At(from, Time.time + Time.deltaTime);
            step.y = me.transform.position.y;
            MovementSim.Place(me.GetComponent<CharacterController>(), me.transform, step);
        }

        // Nobody backs into a lane or the shop, dead ends to be cornered in, unless the boss is there itself.
        bool Fighting(Vector3 at) => SiegeMap.Inside(at, 0.5f) && (new Vector2(boss.transform.position.x, boss.transform.position.z).magnitude > SiegeMap.PlazaRadius - 2f || at.magnitude < SiegeMap.PlazaRadius - 0.6f)
                                     && at.magnitude > SiegeShrine.Radius + 0.8f;

        // The nearest spot at this distance from the boss, and not between it and the shrine: there is no way out there.
        Vector3 Beside(float distance)
        {
            Vector3 centre = boss.transform.position, out_ = me.transform.position - centre;
            centre.y = out_.y = 0f;
            if (out_.sqrMagnitude < 0.01f) out_ = Vector3.forward;
            for (int turn = 0; turn <= 180; turn += 10)
                foreach (int side in new[] { 1, -1 })
                {
                    Vector3 at = centre + Quaternion.Euler(0f, turn * side, 0f) * out_.normalized * distance;
                    if (Fighting(at) && (centre.magnitude > 9f || distance > 6f || at.magnitude > centre.magnitude)) return at;
                }
            return SiegeMap.Keep(centre + out_.normalized * distance, 0.6f);
        }

        void KillTheCalled()
        {
            foreach (SiegeEnemy e in SiegeEnemy.All.ToArray())
                if (e != null && !e.IsBoss && !e.Health.IsDead) e.Health.Strike(Hit.Direct(100000f), me.gameObject, null, true);
        }

        // --- What the boss does ---------------------------------------------------------------------------------------------

        readonly Dictionary<string, int> begun = new Dictionary<string, int>();
        int lastAttack;

        static T Of<T>(object it, string name) => (T)typeof(SiegeEnemy).GetField(name, Any).GetValue(it);

        // Counts attacks as they begin, by their mark, and checks that no basic comes out of an opening.
        void WatchTheBoss()
        {
            int id = Of<int>(boss, "attackId");
            if (id == 0 || id == lastAttack) return;
            lastAttack = id;
            HazardSpec spec = Of<SiegeAttack>(boss, "attack").Spec;
            string name = spec.OfBasic ? "basic" : $"{spec.Shape} {spec.Length:0} {ColorUtility.ToHtmlStringRGB(spec.Tint)}";
            begun[name] = begun.TryGetValue(name, out int n) ? n + 1 : 1;
            if (!spec.OfBasic) return;
            Assert.GreaterOrEqual(Time.time, Of<float>(boss, "recoverUntil"), "a basic during the opening after a blow");
            Assert.GreaterOrEqual(Time.time, Of<float>(boss, "staggerUntil"), "a basic from a staggered boss");
            Assert.IsFalse(Hazards.Any(h => !h.Spec.OfBasic), "a basic on top of marked ground");
        }

        // Fights for this long. `where`: the spot the hero wants to be in.
        IEnumerator Fight(float seconds, Func<Vector3> where, Action each = null)
        {
            began = Time.time;
            dangers.Clear();
            met.Clear();
            begun.Clear();
            for (float end = Time.time + seconds; Time.time < end;)
            {
                KillTheCalled();
                byShrine += 1f - run.Shrine.Normalized;
                run.Shrine.Set(run.Shrine.Max);
                WatchTheBoss();
                LookAtTheMarks();
                // Outside the finale the light of a channel is everywhere: the only answer is to stop it.
                if (!run.InFinale && Hazards.Any(h => h.Spec.Tint == HazardSpec.Channel)) Stunned.Apply(boss.gameObject, 1f);
                Walk(where());
                each?.Invoke();
                yield return null;
            }
        }

        // --- Tests ----------------------------------------------------------------------------------------------------------

        // Before bosses had basics this hero was never hurt.
        [UnityTest, Timeout(240000)]
        public IEnumerator SteppingOutOfEveryMark_StillCostsModerateHealth([ValueSource(nameof(Bosses))] SiegeEnemyKind kind)
        {
            yield return StartRun();
            int wave = WaveOf(kind);
            const float seconds = 60f;
            // What the frailest champion has by then without any equipment (SiegeRewards says how fast heroes level).
            int level = wave == 5 ? 5 : wave == 8 ? 8 : wave == 10 ? 10 : 14;
            SiegeAttribute primary = SiegeAttribute.Intelligence;
            float health = Frailest + SiegeLevels.Stats(level, primary).Health;
            me.SetRunMaxHealth(health - Frailest);
            Face(kind, wave, Field(kind));
            float close = kind == SiegeEnemyKind.BossHerald ? 8f : 3f;
            MovementSim.Place(me.GetComponent<CharacterController>(), me.transform, SiegeMap.Keep(boss.transform.position + SiegeMap.GateFacing(0) * close, 0.6f) + Vector3.up * me.transform.position.y);
            yield return Fight(seconds, () => Beside(close), () => me.ResetHealth());

            int basics = begun.TryGetValue("basic", out int n) ? n : 0, all = begun.Values.Sum(), next = begun.Where(b => b.Key != "basic").Max(b => b.Value);
            float share = byBasics / health * 60f / seconds;
            string report = $"{kind} on wave {wave}: {basics} basics of {all} attacks a minute ({string.Join(", ", begun.Select(b => b.Value + "x " + b.Key))}); "
                            + $"{byBasics:0} damage ({byBasics / seconds:0.0} a second, {share:P0} of {health:0} health a minute) from basics, {byMarks:0} from marked blows:{marksThatHit}";
            Debug.Log("[report] " + report);
            Assert.That(basics * 60f / seconds, Is.InRange(15f, 40f), report);
            Assert.Greater(basics, next * 2, "not clearly the most frequent; " + report);
            Assert.GreaterOrEqual(basics, all * 0.45f, report); // the Gatemaster has the most other attacks, the others are above a half
            Assert.AreEqual(0f, byMarks, 0.01f, "the marked blows can no longer be avoided; " + report);
            Assert.That(share, Is.InRange(0.5f, 1.05f), report);
        }

        // Nor is a few steps' distance free. Their marked blows for somebody there come as often as they did.
        [UnityTest, Timeout(240000)]
        public IEnumerator KeepingAwayFromABossThatSwings_CostsHealthToo([Values(SiegeEnemyKind.BossBreaker, SiegeEnemyKind.BossTyrant, SiegeEnemyKind.BossGatemaster)] SiegeEnemyKind kind)
        {
            yield return StartRun();
            me.SetRunMaxHealth(10000f);
            Face(kind, WaveOf(kind), Field(kind));
            yield return Fight(60f, () => Beside(9f), () => me.ResetHealth());
            string report = $"{kind} from 9 m: {(begun.TryGetValue("basic", out int basics) ? basics : 0)} basics of {begun.Values.Sum()} attacks a minute ({string.Join(", ", begun.Select(b => b.Value + "x " + b.Key))}); {byBasics:0} damage from basics;{marksThatHit}";
            Debug.Log("[report] " + report);
            Assert.AreEqual(0f, byMarks, 0.01f, report);
            Assert.That(basics, Is.InRange(12, 40), report);
            Assert.Greater(basics, begun.Where(b => b.Key != "basic").Max(b => b.Value) * 2, report);
            Assert.Greater(byBasics, basics * 0.5f, report);
        }

        IEnumerator UntilABasic()
        {
            for (float end = Time.time + 30f; Time.time < end;)
            {
                KillTheCalled();
                run.Shrine.Set(run.Shrine.Max);
                LookAtTheMarks();
                if (Hazards.Any(h => h.Spec.OfBasic)) yield break;
                Walk(Beside(boss.Kind == SiegeEnemyKind.BossHerald ? 7f : 3f));
                yield return null;
            }
            Assert.Fail("it never used its basic attack");
        }

        public enum Answer { None, WalkingAway, Invulnerable, Counter, OutOfReach, Stun, Silence }

        // One basic, met by a hero without a scratch. What the kit offers answers it; walking away from it doesn't.
        [UnityTest, Timeout(120000)]
        public IEnumerator ABasic_IsAnsweredByTheKit_AndNotByWalking([ValueSource(nameof(Bosses))] SiegeEnemyKind kind, [Values] Answer answer)
        {
            yield return StartRun();
            me.SetRunMaxHealth(10000f);
            Face(kind, WaveOf(kind), Field(kind));
            MovementSim.Place(me.GetComponent<CharacterController>(), me.transform, SiegeMap.Keep(boss.transform.position + SiegeMap.GateFacing(0) * 4f, 0.6f) + Vector3.up * me.transform.position.y);
            yield return UntilABasic();
            byBasics = byMarks = 0f;
            bool staggered = false;
            if (answer == Answer.Counter) me.DamageModifier = (_, __) => 0f;
            if (answer == Answer.Invulnerable) me.Invulnerable = true;
            if (answer == Answer.Stun) Stunned.Apply(boss.gameObject, 3f);
            if (answer == Answer.Silence) Silenced.Apply(boss.gameObject, 3f);
            if (answer == Answer.OutOfReach)
            {
                Vector3 far = kind == SiegeEnemyKind.BossHerald ? 16f * Vector3.one : 9f * Vector3.one;
                Vector3 to = Enumerable.Range(0, 36).Select(i => boss.transform.position + Quaternion.Euler(0f, i * 10f, 0f) * Vector3.forward * far.x)
                    .First(p => SiegeMap.Inside(p, 0.5f) && p.magnitude > 4f);
                to.y = me.transform.position.y;
                MovementSim.Place(me.GetComponent<CharacterController>(), me.transform, to);
            }
            // Until the swing has landed; a bolt still has to fly.
            float flight = kind != SiegeEnemyKind.BossHerald ? 0.1f : answer == Answer.WalkingAway ? 1.5f : 0.8f;
            for (float end = Time.time + SiegeBossBrain.BasicTell + flight; Time.time < end;)
            {
                if (answer == Answer.WalkingAway) Walk(Beside(30f));
                staggered |= boss.Staggered;
                yield return null;
            }
            me.DamageModifier = null;
            me.Invulnerable = false;
            if (answer == Answer.None || answer == Answer.WalkingAway) Assert.Greater(byBasics, 0f);
            else Assert.AreEqual(0f, byBasics, 0.01f);
            Assert.IsFalse(staggered, "a basic is no heavy blow: turning it aside doesn't open the boss");
        }

        // The opening is a real one: a basic on its way is called off, and none begins until the stagger is over.
        [UnityTest, Timeout(120000)]
        public IEnumerator Staggered_ItUsesNoBasic([ValueSource(nameof(Bosses))] SiegeEnemyKind kind)
        {
            yield return StartRun();
            me.SetRunMaxHealth(10000f);
            Face(kind, WaveOf(kind), Field(kind));
            MovementSim.Place(me.GetComponent<CharacterController>(), me.transform, SiegeMap.Keep(boss.transform.position + SiegeMap.GateFacing(0) * 4f, 0.6f) + Vector3.up * me.transform.position.y);
            yield return UntilABasic();
            byBasics = 0f;
            boss.Stagger();
            for (float end = Time.time + SiegeTuning.StaggerSeconds - 0.05f; Time.time < end;)
            {
                yield return null;
                Assert.IsTrue(boss.Staggered);
                Assert.IsFalse(Hazards.Any(h => h.Spec.OfBasic));
            }
            Assert.AreEqual(0f, byBasics, 0.01f);
        }

        // Tier 4 shortens it as it does every other blow.
        [UnityTest, Timeout(120000)]
        public IEnumerator TierFour_QuickensBasics([Values(3, 4)] int tier)
        {
            yield return StartRun();
            SetSiege("Tier", tier);
            me.SetRunMaxHealth(10000f);
            Face(SiegeEnemyKind.BossBreaker, 5, Field(SiegeEnemyKind.BossBreaker));
            yield return UntilABasic();
            Assert.AreEqual(SiegeBossBrain.BasicTell * (tier < 4 ? 1f : SiegeDifficulty.FastBossTime), Hazards.First(h => h.Spec.OfBasic).Spec.Windup, 0.001f);
        }

        // --- The finale -----------------------------------------------------------------------------------------------------

        // A boss there turns on the shrine for a marked blow that landed. A basic is hard to avoid, so it doesn't count.
        [UnityTest, Timeout(240000)]
        public IEnumerator InTheFinale_BasicsDontTurnABossOnTheShrine([ValueSource(nameof(FinalBosses))] SiegeEnemyKind kind)
        {
            yield return StartRun();
            me.SetRunMaxHealth(10000f);
            Face(kind, 2, SiegeMap.FinalePlace(0), true);
            FieldInfo landed = typeof(SiegeBossBrain).GetField("landed", Any);
            yield return Fight(30f, () => Beside(kind == SiegeEnemyKind.BossHerald ? 8f : 3f), () => Assert.IsFalse((bool)landed.GetValue(boss.Brain), "after" + marksThatHit));
            Assert.Greater(byBasics, 0f);
            Assert.AreEqual(0f, byShrine, 0.0001f, "a basic or a blow at the hero hurt the shrine");
            me.Strike(Hit.Direct(50f), boss.gameObject, null, true);
            Assert.IsTrue((bool)landed.GetValue(boss.Brain), "a marked blow still does");
        }

        // They appear on the plaza, where somebody may be standing next to them. Nobody is hurt by a basic before they have seen who has come.
        [UnityTest, Timeout(120000)]
        public IEnumerator AFinalBoss_UsesNoBasic_AsItAppears([ValueSource(nameof(FinalBosses))] SiegeEnemyKind kind, [Values(2.5f, 8f)] float distance)
        {
            yield return StartRun();
            me.SetRunMaxHealth(10000f);
            for (int place = 0; place < SiegeMap.FinalePlaces; place++)
            {
                Vector3 at = SiegeMap.FinalePlace(place), across = Vector3.Cross(Vector3.up, at.normalized);
                MovementSim.Place(me.GetComponent<CharacterController>(), me.transform, SiegeMap.Keep(at + across * distance, 0.6f) + Vector3.up * me.transform.position.y);
                run.Shrine.Set(run.Shrine.Max);
                Face(kind, 4, at, true);
                byBasics = 0f;
                for (float end = Time.time + SiegeBossBrain.BasicGrace; Time.time < end;)
                {
                    Assert.IsFalse(Hazards.Any(h => h.Spec.OfBasic), $"place {place}");
                    yield return null;
                }
                Assert.AreEqual(0f, byBasics, 0.01f);
                Assert.AreEqual(1f, run.Shrine.Normalized, 0.0001f);
                yield return UntilABasic(); // but it has one
                Object.DestroyImmediate(boss.gameObject);
                SiegeHazard.ClearAll();
                dangers.Clear();
                met.Clear();
                yield return null;
            }
        }

        // The finale begun as early as it is worth trying, by the frailest champion on level 7 without equipment, who makes no mistake
        // with the marks. Skill with basics means here: a shield of 50 points whenever the kit has it ready (the Psyker's barrier, 5 s out
        // of every 10), and blinking away from one every 6 s (her Space). No healing is counted.
        // Between two of the bosses a hero gets back what a wave and the fallen boss's orbs restore.
        [UnityTest, Timeout(300000)]
        public IEnumerator InTheFinale_BasicsAreSurvivable_ForTheFrailestChampion([ValueSource(nameof(FinalBosses))] SiegeEnemyKind kind, [Values(3f, 8.5f)] float distance)
        {
            // At this rate the four fights last 16 minutes together: a hero of that level who is never hit needs 10 to 22 (Docs/Siege.md).
            const float seconds = 90f, damagePerSecond = 40f;
            yield return StartRun();
            float health = Frailest + SiegeLevels.Stats(7, SiegeAttribute.Intelligence).Health;
            me.SetRunMaxHealth(health - Frailest);
            Face(kind, 4, SiegeMap.FinalePlace(0), true);
            float worst = 0f;
            me.DamageTaken += (dealt, _) => worst = Mathf.Max(worst, dealt);
            float shield = 0f, shieldAt = 0f, shieldEnds = 0f, blinkAt = 0f, blinkEnds = 0f;
            me.BarrierAbsorber = (amount, _) =>
            {
                if (Time.time >= shieldEnds) return amount;
                float soaked = Mathf.Min(shield, amount);
                shield -= soaked;
                return amount - soaked;
            };
            bool second = false;
            yield return Fight(seconds, () => Beside(distance), () =>
            {
                me.ResetHealth();
                if (!second && Time.time - began > seconds * 0.5f)
                {
                    second = true;
                    boss.Health.Strike(Hit.Direct(boss.Health.Max * 0.55f), me.gameObject, null, true);
                }
                bool coming = Hazards.Any(h => h.Spec.OfBasic);
                if (coming && Time.time >= shieldAt)
                {
                    shield = 50f;
                    shieldAt = Time.time + 10f;
                    shieldEnds = Time.time + 5f;
                }
                else if (coming && Time.time >= shieldEnds && Time.time >= blinkAt)
                {
                    blinkAt = Time.time + 6f;
                    blinkEnds = Time.time + 1f;
                }
                me.Invulnerable = Time.time < blinkEnds;
            });
            float length = SiegeGateTuning.FinaleHealthOf(kind, 1) / damagePerSecond, cost = byBasics / seconds * length / health;
            float back = SiegeTuning.WaveHeal + SiegeTuning.BossOrbs * SiegeTuning.OrbHeal;
            string report = $"{kind} from {distance} m: {byBasics / seconds:0.00} damage a second, at most {worst:0.0} at once; over a fight of {length:0} s {cost:P0} of {health:0} health; {back:P0} come back before the next; the shrine lost {byShrine:P1};{marksThatHit}";
            Debug.Log("[report] " + report);
            Assert.AreEqual(0f, byMarks, 0.01f, report);
            Assert.AreEqual(0f, byShrine, 0.0001f, report);
            Assert.LessOrEqual(worst, health * SiegeBossBrain.FinaleBasicShare + 0.01f, report);
            Assert.Less(cost, kind == SiegeEnemyKind.BossGatemaster ? 0.9f : back, report); // nothing follows the last one
        }
    }
}
