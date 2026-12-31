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
        [Test]
        public void EachImportedMonsterIsReachableAndHasFourBoundClips()
        {
            var names = new HashSet<string>();
            foreach (SiegeEnemyKind kind in Enum.GetValues(typeof(SiegeEnemyKind)))
            {
                if (SiegeFinalBosses.Adds(kind)) continue; // built from primitives, without a model
                int count = SiegeTuning.IsBoss(kind) ? 1 : 12;
                for (int id = 1; id <= count; id++)
                {
                    Check(kind, id, false);
                    if (kind == SiegeEnemyKind.Brute) Check(kind, id, true);
                }
            }
            var models = Resources.LoadAll<GameObject>("Siege/Monsters");
            Assert.AreEqual(27, models.Length);
            CollectionAssert.AreEquivalent(models.Select(m => m.name), names);

            void Check(SiegeEnemyKind kind, int id, bool elite)
            {
                var body = new GameObject("Body");
                try
                {
                    SiegeMonsterVisuals.Build(body.transform, kind, id, elite);
                    Assert.IsNotNull(body.GetComponent<SiegeMonsterAnimator>());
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
