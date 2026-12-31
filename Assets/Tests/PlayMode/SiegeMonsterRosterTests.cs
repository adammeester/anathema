using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Anathema.Siege;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Anathema.Tests
{
    public class SiegeMonsterRosterTests
    {
        SiegeDrawing before;

        [SetUp]
        public void SetUp()
        {
            before = SiegeFigure.Drawing;
            SiegeFigure.Drawing = SiegeDrawing.Skeletal;
        }

        [TearDown]
        public void TearDown() => SiegeFigure.Drawing = before;

        // The same creature at the same size, whichever way it is drawn, and a switch in mid-run changes nothing but the picture.
        [Test]
        public void BothDrawings_ShowTheSameMonster([ValueSource(typeof(SiegeThemes), nameof(SiegeThemes.All))] SiegeTheme theme)
        {
            foreach ((SiegeEnemyKind kind, bool elite) in new[] { (SiegeEnemyKind.Swarmer, false), (SiegeEnemyKind.Marksman, false), (SiegeEnemyKind.Brute, false), (SiegeEnemyKind.Brute, true) })
                for (int id = 1; id <= 12; id++)
                {
                    SiegeFigure.Drawing = SiegeDrawing.Skeletal;
                    SiegeEnemy enemy = SiegeEnemy.Create(id, kind, elite, Vector3.zero, 100f, false, theme);
                    try
                    {
                        string model = enemy.Model, name = enemy.DisplayName;
                        float radius = enemy.Radius;
                        int components = enemy.gameObject.GetComponentCount();
                        Assert.AreEqual(model, enemy.Body.GetChild(0).name);
                        Assert.IsNull(enemy.Figure);
                        float bones = enemy.Body.GetChild(0).lossyScale.y;
                        SiegeFigure.Switch();
                        Assert.AreEqual(model, enemy.Figure.Model.name);
                        Assert.IsNull(enemy.Body.GetComponent<SiegeMonsterAnimator>());
                        float imported = Resources.Load<GameObject>("Siege/Monsters/" + model).transform.localScale.y;
                        Assert.AreEqual(bones / imported, enemy.Figure.Renderer.transform.lossyScale.y, 0.001f, model);
                        Assert.AreEqual((model, name, radius, components), (enemy.Model, enemy.DisplayName, enemy.Radius, enemy.gameObject.GetComponentCount()));
                    }
                    finally { Object.DestroyImmediate(enemy.gameObject); }
                }
        }

        [Test]
        public void EachImportedMonsterIsReachableAndHasFourBoundClips()
        {
            var names = new HashSet<string>();
            foreach (SiegeEnemyKind boss in new[] { SiegeEnemyKind.BossBreaker, SiegeEnemyKind.BossHerald, SiegeEnemyKind.BossTyrant })
                Check(boss.ToString(), body => SiegeMonsterVisuals.Build(body, boss));
            foreach (SiegeTheme theme in SiegeThemes.All)
                foreach (SiegeEnemyKind kind in new[] { SiegeEnemyKind.Swarmer, SiegeEnemyKind.Marksman, SiegeEnemyKind.Brute })
                    foreach (bool elite in new[] { false, true })
                        foreach (string model in SiegeThemes.ModelsOf(theme, kind, elite)) Check(model, body => SiegeMonsterVisuals.Show(model, 1f, elite, body));
            var models = Resources.LoadAll<GameObject>("Siege/Monsters");
            Assert.AreEqual(27, models.Length);
            CollectionAssert.AreEquivalent(models.Select(m => m.name), names);

            void Check(string what, Action<Transform> build)
            {
                var body = new GameObject("Body");
                try
                {
                    build(body.transform);
                    Assert.IsNotNull(body.GetComponent<SiegeMonsterAnimator>(), what);
                    Assert.IsEmpty(body.GetComponentsInChildren<Collider>(true));
                    var model = body.transform.GetChild(0);
                    if (!names.Add(model.name)) return;
                    var animator = model.GetComponent<Animator>();
                    Assert.IsFalse(animator.enabled || animator.applyRootMotion, model.name);
                    var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
                    Assert.IsNotNull(skin, model.name);
                    var clips = Resources.LoadAll<AnimationClip>("Siege/Monsters/" + model.name);
                    foreach (string action in new[] { "Idle", "Move", "Attack", "Death" })
                    {
                        var take = clips.Single(c => !c.name.StartsWith("__preview", StringComparison.Ordinal)
                            && c.name.EndsWith(action, StringComparison.OrdinalIgnoreCase));
                        Assert.Greater(take.length, 0f);
                        take.SampleAnimation(model.gameObject, 0f);
                        var bones = skin.bones;
                        var initial = bones.Select(b => b.localToWorldMatrix).ToArray();
                        take.SampleAnimation(model.gameObject, take.length * 0.57f);
                        Assert.IsTrue(bones.Where((b,i) => b.localToWorldMatrix != initial[i]).Any(), model.name + " " + action);
                        if (action == "Death") Assert.AreEqual(0.75f, take.length, 0.01f, model.name);
                    }
                }
                finally { Object.DestroyImmediate(body); }
            }
        }

        [TestCase(SiegeEnemyKind.Swarmer, false, 0.4f, 1.6f)]
        [TestCase(SiegeEnemyKind.Marksman, false, 0.42f, 2.1f)]
        [TestCase(SiegeEnemyKind.Brute, false, 0.8f, 2.6f)]
        [TestCase(SiegeEnemyKind.Brute, true, 1.08f, 3.51f)]
        [TestCase(SiegeEnemyKind.BossBreaker, false, 1.1f, 3.2f)]
        [TestCase(SiegeEnemyKind.BossHerald, false, 0.8f, 3.7f)]
        [TestCase(SiegeEnemyKind.BossTyrant, false, 1.2f, 4f)]
        public void ReplicasMatchServerBodiesWithoutChangingHitboxes(SiegeEnemyKind kind, bool elite, float radius, float height)
        {
            var server = SiegeEnemy.Create(72, kind, elite, Vector3.zero, 100, true);
            var client = SiegeEnemy.Create(72, kind, elite, Vector3.zero, 100, false);
            try
            {
                Assert.AreEqual(server.Body.GetChild(0).name, client.Body.GetChild(0).name);
                foreach (var enemy in new[] { server, client })
                {
                    var collider = enemy.GetComponent<CapsuleCollider>();
                    Assert.AreEqual(radius, collider.radius, .001f);
                    Assert.AreEqual(height, collider.height, .001f);
                    // Health bar quads schedule their own colliders for end-of-frame removal.
                    Assert.AreEqual(1, enemy.GetComponents<Collider>().Count(c => c.enabled));
                    Assert.IsEmpty(enemy.Body.GetComponentsInChildren<Collider>(true));
                }
            }
            finally
            {
                Object.DestroyImmediate(server.gameObject);
                Object.DestroyImmediate(client.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator OnlyTheGameplayColliderRemainsAfterTheHealthBarInitialises()
        {
            var enemy = SiegeEnemy.Create(73, SiegeEnemyKind.Swarmer, false, Vector3.zero, 100, false);
            try
            {
                yield return null;
                Assert.AreEqual(1, enemy.GetComponentsInChildren<Collider>().Count(c => c.enabled));
            }
            finally { Object.DestroyImmediate(enemy.gameObject); }
        }

        [UnityTest]
        public IEnumerator CancelOnReplicaRemovesWindupAndDeathLeavesOnlyTheVisual()
        {
            var enemy = SiegeEnemy.Create(73, SiegeEnemyKind.Swarmer, false, Vector3.zero, 100, false);
            var body = enemy.Body;
            const int id = 991;
            try
            {
                var skin = body.GetComponentInChildren<SkinnedMeshRenderer>();
                var rest = skin.bones.Select(t => t.localRotation).ToArray();
                SiegeHazard.Show(id, enemy, HazardSpec.Circle(Vector3.zero, 2, 1), null);
                enemy.ShowWindup(id, 0);
                body.GetComponent<SiegeMonsterAnimator>().Tick(false, false);
                Assert.IsTrue(skin.bones.Where((b,i) => Quaternion.Angle(rest[i], b.localRotation) > 1f).Any());
                SiegeHazard.Cancel(id);
                Assert.IsFalse(skin.bones.Where((b,i) => Quaternion.Angle(rest[i], b.localRotation) > 0.1f).Any());
                enemy.PlayDeath();
                Object.Destroy(enemy.gameObject);
                yield return null;
                Assert.IsNull(SiegeEnemy.Find(73));
                Assert.IsTrue(body != null && body.parent == null);
                Assert.IsEmpty(body.GetComponentsInChildren<Collider>(true));
                yield return new WaitForSeconds(.85f);
                Assert.IsTrue(body == null);
            }
            finally
            {
                SiegeHazard.Cancel(id);
                if (enemy != null) Object.DestroyImmediate(enemy.gameObject);
                if (body != null) Object.DestroyImmediate(body.gameObject);
            }
        }
    }
}
