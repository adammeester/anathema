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
    }
}
