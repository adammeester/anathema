using System.Collections;
using System.Linq;
using Anathema.Abilities;
using Anathema.Net;
using Anathema.Player;
using Anathema.Upgrades;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Anathema.Tests
{
    public class ArenaRosterTests
    {
        static readonly string[] Joints =
        {
            "Hips", "Spine", "Head", "Thigh_L", "Shin_L", "Foot_L", "Thigh_R", "Shin_R", "Foot_R",
            "UpperArm_L", "Forearm_L", "Hand_L", "UpperArm_R", "Forearm_R", "Hand_R"
        };

        [Test]
        public void EveryLoadoutHasAnIdleAndBindsThePoseJoints()
        {
            Assert.AreEqual(11, CharacterSelectView.Roster.Length);
            foreach (var entry in CharacterSelectView.Roster)
            {
                string key = CharacterSelectView.KeyOf(entry);
                var prefab = Resources.Load<GameObject>(entry.prefabPath);
                Assert.IsNotNull(prefab, key);
                Assert.AreEqual(key, CharacterStats.Identify(prefab));
                Assert.IsNotNull(Resources.Load<TextAsset>("Stats/" + key), key);
                Assert.IsNotNull(TalentTrees.For(key), key);
                var model = prefab.transform.Find("Model");
                Assert.IsNotNull(model.GetComponent<ProceduralWalk>(), key);
                var loadouts = model.GetComponentsInChildren<ArenaIdle>(true);
                Assert.AreEqual(1, loadouts.Count(idle => idle.gameObject.activeSelf), key);
                foreach (var idle in loadouts)
                {
                    Assert.IsNotNull(idle.clip, idle.name);
                    foreach (string joint in Joints)
                        Assert.IsNotNull(ArenaRig.Find(idle.transform, joint), idle.name + " / " + joint);
                    var animator = idle.GetComponent<Animator>();
                    Assert.IsTrue(animator == null || (!animator.enabled && !animator.applyRootMotion), idle.name);
                }
            }
        }

        [UnityTest]
        public IEnumerator ArenaHeroesSpawnWithMatchingNamesIconsAndTimings()
        {
            foreach (var entry in CharacterSelectView.Roster)
            {
                var player = Object.Instantiate(Resources.Load<GameObject>(entry.prefabPath));
                try
                {
                    yield return null;
                    string key = CharacterStats.Identify(player);
                    var abilities = player.GetComponents<Ability>();
                    foreach (var ability in abilities)
                    {
                        var name = ability.DisplayName;
                        Assert.IsTrue(entry.abilities.Any(a => a.name == name) ||
                            (entry.talentAbilities?.Any(a => a.name == name) ?? false), key + " / " + name);
                        Assert.IsNotNull(Resources.Load<Texture2D>("AbilityIcons/" + key + "/" + ability.IconName),
                            key + " / " + ability.IconName);
                    }
                    // A visual clip alone cannot start an ability.
                    Assert.IsFalse(abilities.Any(a => a.IsWindingUp), key);
                }
                finally { Object.Destroy(player); }
                yield return null;
            }
        }
    }
}
