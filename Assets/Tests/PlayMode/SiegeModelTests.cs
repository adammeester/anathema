using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Anathema.Combat;
using Anathema.Siege;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Anathema.Tests
{
    // The baked enemy models, by themselves and on enemies of a real run.
    public class SiegeModelTests : SiegeEventRun
    {
        public static readonly string[] All =
        {
            "CinderKnives", "Tollguard", "Rotshot", "FrostWick", "IronAbbot", "VeilMother",
            "Briarling", "Coalreaver", "Undertow", "Riftbloom",
            "Cindermaw", "Spinebile", "Pitweaver", "Veilskate", "Goreplough", "Rimehart",
            "BloomRegent", "Tidecrusher", "FurnaceKing", "Ashfang", "BileCrown", "Broodspire", "NightSail", "KnifeSaint", "TollBastion", "Rotwarden", "WinterOracle",
        };

        // Dresses an enemy in a model, whatever it wore before.
        public static SiegeModelHandle Dress(SiegeEnemy enemy, string model, float scale = 1f)
        {
            if (enemy.Figure != null) Object.Destroy(enemy.Figure.Renderer.gameObject);
            foreach (Renderer r in enemy.Body.GetComponentsInChildren<Renderer>()) r.enabled = false;
            return enemy.Figure = SiegeModels.Show(model, enemy.Body, scale);
        }

        [Test]
        public void EveryModel_IsWhole()
        {
            foreach (string name in All)
            {
                SiegeModel model = SiegeModels.Load(name);
                Assert.IsNotNull(model, name);
                Assert.IsTrue(model.Material.enableInstancing, name);
                Assert.IsTrue(model.Material.shader.isSupported, name);
                Assert.AreEqual(1, model.Mesh.subMeshCount, name);
                Assert.LessOrEqual(model.Mesh.GetIndexCount(0) / 3, 11600, name);
                Assert.That(SiegeModels.Height(name), Is.InRange(0.5f, 3.2f), name);
                Texture bones = model.Material.GetTexture("_Bones");
                Assert.AreEqual(bones.height - 1, model.Clips.Max(c => c.Last), name);
                Assert.AreEqual(3f, model.Clips[SiegeModel.Idle].Seconds, 0.05f, name);
                Assert.AreEqual(1f, model.Clips[SiegeModel.Move].Seconds, 0.05f, name);
                Assert.AreEqual(1.25f, model.Clips[SiegeModel.Attack].Seconds, 0.05f, name);
                Assert.AreEqual(0.75f, model.Clips[SiegeModel.Death].Seconds, 0.05f, name);
            }
        }

        [Test]
        public void ABlow_LandsWhenTheWindupEnds([Values(0.45f, 0.9f, 1.1f, 2.5f)] float windup)
        {
            var body = new GameObject("Body");
            SiegeModelHandle handle = SiegeModels.Show("IronAbbot", body.transform, 1f);
            handle.Attack(windup);
            for (int i = 0; i < 50; i++) handle.Advance(windup / 50f);
            Assert.AreEqual(SiegeModel.Impact, handle.ClipTime, 0.02f);
            Assert.IsTrue(handle.Attacking);
            for (int i = 0; i < 50; i++) handle.Advance(0.02f);
            Assert.IsFalse(handle.Attacking, "and it goes on once it has followed through");
            handle.Attack(windup);
            handle.Cancel();
            Assert.IsFalse(handle.Attacking);
            Object.Destroy(body);
        }

        [Test]
        public void ItsLegs_KeepUpWithTheGround()
        {
            var body = new GameObject("Body");
            SiegeModelHandle handle = SiegeModels.Show("Goreplough", body.transform, 1f);
            float stride = handle.Model.Stride;
            handle.Move(stride); // one stride a second
            float before = handle.ClipTime;
            handle.Advance(0.25f);
            Assert.AreEqual(0.25f, Mathf.Repeat(handle.ClipTime - before, 1f), 0.01f);
            Object.Destroy(body);
        }

        [Test]
        public void AnUnknownModel_IsNone()
        {
            LogAssert.Expect(LogType.Warning, "There is no Siege model called Nobody");
            var body = new GameObject("Body");
            Assert.IsNull(SiegeModels.Show("Nobody", body.transform, 1f));
            Assert.AreEqual(0f, SiegeModels.Height("Nobody"));
            Object.Destroy(body);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator AnEnemy_Walks_Strikes_AndNeedsNoComponentOfItsOwnForIt()
        {
            yield return StartRun();
            Me.Health.Invulnerable = true;
            SiegeEnemy enemy = Run.SpawnEnemy(SiegeEnemyKind.Swarmer, false, Me.transform.position + Vector3.back * 4.5f, 100f);
            int components = enemy.gameObject.GetComponentCount();
            SiegeModelHandle figure = Dress(enemy, "Coalreaver");
            bool walked = false;
            int struck = 0;
            float landed = -1f;
            for (float end = Time.time + 8f; struck < 2 && Time.time < end;)
            {
                bool before = enemy.Attacking;
                yield return null;
                walked |= figure.Clip == SiegeModel.Move;
                if (before && !enemy.Attacking)
                {
                    struck++;
                    landed = figure.ClipTime;
                    Assert.IsTrue(figure.Attacking, $"clip {figure.Clip} at {landed:0.00}, frame of {Time.deltaTime:0.000} s, disabled {enemy.Disabled}, dead {enemy.Health.IsDead}");
                    Assert.AreEqual(SiegeModel.Impact, landed, 0.12f, "the blow and its picture belong together");
                }
            }
            Assert.IsTrue(walked);
            Assert.GreaterOrEqual(struck, 2);
            Assert.AreEqual(components, enemy.gameObject.GetComponentCount());

            Stunned.Apply(enemy.gameObject, 1f);
            yield return null;
            yield return null;
            float at = figure.ClipTime;
            yield return null;
            Assert.IsFalse(figure.Attacking);
            Assert.Less(figure.ClipTime - at, Time.deltaTime * 0.5f, "a stunned enemy hardly moves");
        }

        // --- Bosses ---------------------------------------------------------------------------------------------------------------

        [Test]
        public void ALongWindup_IsRaised_Held_AndStruckAtTheEnd([Values(0.75f, 1.3f, 4f)] float windup)
        {
            const float up = 10f / SiegeModel.Fps;
            var body = new GameObject("Body");
            SiegeModelHandle handle = SiegeModels.Show("IronAbbot", body.transform, 1f);
            handle.Attack(windup, up);
            float before = 0f, held = 0f;
            for (int i = 0; i < 100; i++)
            {
                handle.Advance(windup / 100f);
                Assert.GreaterOrEqual(handle.ClipTime, before);
                if (handle.Holding) held += windup / 100f;
                before = handle.ClipTime;
            }
            Assert.AreEqual(SiegeModel.Impact, handle.ClipTime, 0.02f);
            Assert.AreEqual(Mathf.Max(0f, windup - 0.85f), held, 0.1f);
            for (int i = 0; i < 50; i++) handle.Advance(0.02f);
            Assert.IsFalse(handle.Attacking);
            Object.Destroy(body);
        }

        static readonly (SiegeEnemyKind kind, string model, float radius, float height)[] Bosses =
        {
            (SiegeEnemyKind.BossBreaker, "IronAbbot", 1.1f, 3.2f), (SiegeEnemyKind.BossHerald, "VeilMother", 0.8f, 3.7f), (SiegeEnemyKind.BossTyrant, "FurnaceKing", 1.2f, 4f),
        };

        [UnityTest, Timeout(120000)]
        public IEnumerator Bosses_WearTheirModels_AndAreHitAsBefore()
        {
            yield return Quiet();
            int id = 910000;
            foreach ((SiegeEnemyKind kind, string model, float radius, float height) in Bosses)
                foreach (bool simulated in new[] { true, false })
                {
                    SiegeEnemy boss = SiegeEnemy.Create(++id, kind, false, new Vector3(9f, 0f, 9f), 1000f, simulated);
                    var body = boss.GetComponent<CapsuleCollider>();
                    Assert.AreEqual(model, boss.Model);
                    Assert.AreEqual(model, boss.Figure.Model.name);
                    Assert.AreEqual((radius, height, height + 0.45f), (body.radius, body.height, boss.BarHeight));
                    Assert.AreEqual(1, boss.GetComponentsInChildren<Collider>().Length);
                    Object.DestroyImmediate(boss.gameObject);
                }
            foreach (SiegeEnemyKind kind in new[] { SiegeEnemyKind.GateWarden, SiegeEnemyKind.BossGatemaster, SiegeEnemyKind.Giant })
            {
                SiegeEnemy other = SiegeEnemy.Create(++id, kind, false, new Vector3(9f, 0f, 9f), 1000f, false);
                Assert.IsNull(other.Figure);
                Object.DestroyImmediate(other.gameObject);
            }
        }

        // Where it only stands there: what it does is up to the test.
        sealed class Idler : SiegeBrain
        {
            public override void Tick() { }
        }

        // On the server's copy, and on a joined machine's, which is told of each mark by the same message as ever.
        [UnityTest, Timeout(120000)]
        public IEnumerator ABoss_SwingsForItsOwnBlow_AndNotForItsOtherMarks([Values] bool joined)
        {
            yield return Quiet();
            var at = new Vector3(0f, 0f, -9f);
            SiegeEnemy boss = SiegeEnemy.Create(920001, SiegeEnemyKind.BossTyrant, false, at, 1000f, !joined);
            if (!joined)
            {
                var brain = new Idler();
                typeof(SiegeEnemy).GetProperty("Brain", Any).SetValue(boss, brain);
                brain.Attach(boss);
            }
            SiegeModelHandle figure = boss.Figure;
            int next = 930000, mark = 0;
            void Mark(float windup, bool own)
            {
                HazardSpec spec = HazardSpec.Circle(at, 2f, windup);
                if (joined) Run.ReceiveHazard(mark = ++next, own ? boss.Id : -boss.Id, spec);
                else if (own)
                {
                    boss.Begin(new SiegeAttack { Spec = spec, Recovery = 0f });
                    mark = (int)typeof(SiegeEnemy).GetField("attackId", Any).GetValue(boss);
                }
                else mark = Run.StartHazard(boss, new SiegeAttack { Spec = spec });
            }

            Mark(0.5f, false);
            yield return null;
            Assert.IsFalse(figure.Attacking, "for a mark it only laid down");
            Mark(1f, true);
            int swing = mark;
            float began = Time.time;
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(figure.WindingUp);
            float reached = figure.ClipTime;
            Mark(2f, false);
            yield return null;
            Assert.GreaterOrEqual(figure.ClipTime, reached, "it began anew");
            while (Time.time < began + 1f) yield return null;
            yield return null;
            Assert.AreEqual(SiegeModel.Impact, figure.ClipTime, 0.12f, "the blow and its picture belong together");
            Assert.IsFalse(SiegeHazard.Pending(swing));

            // Called off: it stops swinging.
            yield return new WaitForSeconds(1f);
            Mark(2f, true);
            yield return new WaitForSeconds(0.2f);
            Assert.IsTrue(figure.WindingUp);
            if (joined) SiegeHazard.Cancel(mark);
            else boss.CallOff();
            yield return null;
            Assert.IsFalse(figure.Attacking);

            // Staggered, it slumps.
            Mark(4f, true);
            yield return new WaitForSeconds(1.2f);
            Assert.IsTrue(figure.Holding);
            if (joined) boss.ReceiveSnapshot(at, 0f, 500f, 512); // FlagStagger
            else boss.Stagger();
            Assert.IsTrue(boss.Staggered);
            yield return new WaitForSeconds(0.4f);
            Assert.IsFalse(figure.Attacking);
            Assert.Greater(boss.Body.localEulerAngles.x, 15f);
            Assert.Less(boss.Body.localEulerAngles.x, 35f);

            // Killed like that, it straightens as it falls.
            Transform model = figure.Renderer.transform;
            if (joined) Run.ReceiveDeath(boss.Id, ulong.MaxValue);
            else Kill(boss);
            Assert.AreEqual(1, Run.Fallen.Count);
            yield return new WaitForSeconds(0.35f);
            Assert.Greater(model.up.y, 0.999f);
            yield return WaitFor(() => Run.Fallen.Count == 0, 3f);
        }

        // --- Falling --------------------------------------------------------------------------------------------------------------

        static int ModelsLeft => Object.FindObjectsByType<MeshRenderer>().Count(r => r.name == "Model");

        IEnumerator Quiet()
        {
            yield return StartRun();
            SetSiege("StageEnds", Time.time + 10000f); // no wave of its own
            Me.Health.Invulnerable = true;
        }

        static SiegeEnemy Stand(SiegeEnemyKind kind, bool elite, int place)
        {
            SiegeEnemy enemy = Run.SpawnEnemy(kind, elite, Me.transform.position + Quaternion.Euler(0f, place * 137.5f, 0f) * Vector3.forward * (3f + Mathf.Sqrt(place) * 0.7f));
            enemy.enabled = false;
            return enemy;
        }

        public enum Moment { Standing, Striking, Stunned, Petrified, GameFrozen, OnAJoinedMachine }

        [UnityTest, Timeout(120000)]
        public IEnumerator AKilledEnemy_LeavesABody_ThatFallsAndGoes([Values] Moment moment, [Values] bool elite)
        {
            yield return Quiet();
            SiegeEnemy enemy = moment == Moment.OnAJoinedMachine
                ? SiegeEnemy.Create(900001, SiegeEnemyKind.Brute, elite, new Vector3(6f, 0f, 6f), 500f, false)
                : Run.SpawnEnemy(SiegeEnemyKind.Brute, elite, Me.transform.position + Vector3.back * 2f, 100f);
            SiegeModelHandle figure = enemy.Figure;
            if (moment == Moment.Striking) yield return WaitFor(() => enemy.Attacking && figure.Attacking && figure.ClipTime > 0.2f);
            else yield return null;
            if (moment == Moment.Stunned)
            {
                Stunned.Apply(enemy.gameObject, 5f);
                yield return null;
            }
            if (moment == Moment.Petrified)
            {
                Petrified.Apply(enemy.gameObject, 5f, 0f, 1f, Me.gameObject);
                yield return null;
            }
            Transform model = figure.Renderer.transform;
            Vector3 at = model.position, size = model.lossyScale;
            Quaternion facing = model.rotation;

            if (moment == Moment.OnAJoinedMachine) Run.ReceiveDeath(enemy.Id, ulong.MaxValue);
            else Kill(enemy);
            if (moment == Moment.GameFrozen) SetField("frozen", true); // nothing can be killed while it is, but bodies go on falling
            CollectionAssert.DoesNotContain(SiegeEnemy.All, enemy);
            Assert.AreEqual(1, Run.Fallen.Count);
            Assert.AreSame(figure, Run.Fallen[0]);
            Assert.AreEqual(SiegeModel.Death, figure.Clip);
            yield return null;
            Assert.IsTrue(enemy == null, "the enemy itself goes at once");
            Assert.IsTrue(figure.Renderer != null && figure.Renderer.enabled);
            Assert.AreEqual(at, model.position);
            Assert.Less(Quaternion.Angle(facing, model.rotation), 0.1f);
            Assert.Less((size - model.lossyScale).magnitude, 0.001f);
            // Nothing but its picture.
            CollectionAssert.AreEquivalent(new[] { typeof(Transform), typeof(MeshFilter), typeof(MeshRenderer) }, model.GetComponents<Component>().Select(c => c.GetType()));

            float started = Time.time, last = figure.ClipTime;
            for (; Run.Fallen.Count > 0 && Time.time - started < 3f; last = figure.ClipTime)
            {
                Assert.GreaterOrEqual(figure.ClipTime, last);
                yield return null;
            }
            Assert.AreEqual(figure.Model.Clips[SiegeModel.Death].Seconds, Time.time - started, 0.25f);
            yield return null;
            Assert.AreEqual(0, ModelsLeft);
        }

        [Test]
        public void ABodyFalls_FromTheSwingItWasIn()
        {
            var body = new GameObject("Body");
            SiegeModelHandle handle = SiegeModels.Show("Tollguard", body.transform, 1f);
            handle.Attack(0.6f);
            handle.Advance(0.4f);
            var block = new MaterialPropertyBlock();
            handle.Cancel(); // as it is in the frame of its death
            handle.Die();
            handle.Advance(0f);
            handle.Renderer.GetPropertyBlock(block);
            Vector4 pose = block.GetVector("_Pose");
            SiegeModel.Clip attack = handle.Model.Clips[SiegeModel.Attack];
            Assert.That(pose.w, Is.InRange(attack.First + 1f, attack.Last));
            Object.Destroy(body);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator WhoeverLeavesWithoutDying_LeavesNoBody()
        {
            yield return Quiet();
            // The enemies of events are the only ones ever called off. Dressed up here: they have no models yet.
            SiegeEnemy here = Run.SpawnEnemy(SiegeEnemyKind.Straggler, false, new Vector3(6f, 0f, 6f));
            SiegeEnemy joined = SiegeEnemy.Create(900002, SiegeEnemyKind.Straggler, false, new Vector3(6f, 0f, 8f), 50f, false);
            Dress(here, "Coalreaver");
            Dress(joined, "Coalreaver");
            Run.ReceiveDeath(joined.Id, ulong.MaxValue);
            CallSiege("DismissEnemies");
            Assert.IsEmpty(SiegeEnemy.All);
            Assert.AreEqual(0, Run.Fallen.Count);
            yield return null;
            Assert.AreEqual(0, ModelsLeft);

            // The run ends with some falling and some still standing.
            for (int i = 0; i < 6; i++) Stand(SiegeEnemyKind.Swarmer, false, i);
            Kill(SiegeEnemy.All[0]);
            Kill(SiegeEnemy.All[0]);
            Assert.AreEqual(2, Run.Fallen.Count);
            SiegeGame.End();
            yield return null;
            Assert.AreEqual(0, ModelsLeft);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator SixtyDeathsInOneFrame_AreAllShown_AndLeaveNothing()
        {
            yield return Quiet();
            for (int i = 0; i < 60; i++) Stand(i % 10 == 0 ? SiegeEnemyKind.Brute : i % 10 == 1 ? SiegeEnemyKind.Marksman : SiegeEnemyKind.Swarmer, i == 0, i);
            KillEverything();
            Assert.IsEmpty(SiegeEnemy.All);
            Assert.AreEqual(60, Run.Fallen.Count);
            yield return null;
            Assert.AreEqual(60, ModelsLeft);
            yield return WaitFor(() => Run.Fallen.Count == 0, 3f);
            yield return null;
            Assert.AreEqual(0, ModelsLeft);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator MoreThanTheLimit_TakesTheOldestAway_ButNeverAnElite()
        {
            yield return Quiet();
            const int early = 20;
            SiegeEnemy elite = Stand(SiegeEnemyKind.Brute, true, 0);
            for (int i = 1; i < SiegeFallen.MostAtOnce + early; i++) Stand(SiegeEnemyKind.Swarmer, false, i);
            List<SiegeModelHandle> figures = SiegeEnemy.All.Select(e => e.Figure).ToList();
            SiegeModelHandle kept = elite.Figure;
            Kill(elite);
            foreach (SiegeEnemy e in SiegeEnemy.All.Take(early).ToArray()) Kill(e);
            yield return null;
            KillEverything();
            Assert.AreEqual(SiegeFallen.MostAtOnce, Run.Fallen.Count);
            List<SiegeModelHandle> left = Enumerable.Range(0, Run.Fallen.Count).Select(i => Run.Fallen[i]).ToList();
            Assert.AreSame(kept, left[0]);
            CollectionAssert.AreEqual(figures.Skip(figures.Count - SiegeFallen.MostAtOnce + 1), left.Skip(1), "the last to fall are the ones shown");
            yield return null;
            Assert.AreEqual(SiegeFallen.MostAtOnce, ModelsLeft);

            // Only elites falling: another one is still shown, a common enemy isn't.
            yield return WaitFor(() => Run.Fallen.Count == 0, 3f);
            for (int i = 0; i <= SiegeFallen.MostAtOnce; i++) Stand(SiegeEnemyKind.Brute, true, i);
            KillEverything();
            Assert.AreEqual(SiegeFallen.MostAtOnce + 1, Run.Fallen.Count);
            Kill(Stand(SiegeEnemyKind.Swarmer, false, 1));
            Assert.AreEqual(SiegeFallen.MostAtOnce + 1, Run.Fallen.Count);
            yield return WaitFor(() => Run.Fallen.Count == 0, 3f);
            yield return null;
            Assert.AreEqual(0, ModelsLeft);
        }
    }
}
