using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Anathema.Abilities;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Player;
using Anathema.Siege;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Anathema.Tests
{
    // The duels' opponents as numbers: how sturdy they are, what each blow costs and how long it is marked first.
    public class SiegeDuelRuleTests
    {
        public static readonly string[] Roster = CharacterSelectView.Roster.Select(c => c.prefabPath.Substring(c.prefabPath.LastIndexOf('_') + 1)).ToArray();

        // A hero's health when the second duel is held, measured over whole runs.
        const int MirrorWave = 13;
        const float MirrorHero = 460f;

        static float Share(float damage) => damage * SiegeTuning.DamageGrowth(MirrorWave) / MirrorHero;

        [Test]
        public void Health_GrowsWithTheWave_AndLastsHalfAMinute()
        {
            for (int wave = 2; wave <= SiegeTuning.WaveCount; wave++)
            {
                Assert.GreaterOrEqual(SiegeDuelist.HealthOn(wave), SiegeDuelist.HealthOn(wave - 1));
                Assert.GreaterOrEqual(SiegeMirror.HealthOn(wave), SiegeMirror.HealthOn(wave - 1));
                Assert.That(SiegeDuelist.HealthOn(wave) / SiegeDuelist.HeroDamage(wave), Is.InRange(25f, 45f));
                Assert.That(SiegeMirror.HealthOn(wave) / SiegeDuelist.HeroDamage(wave), Is.InRange(25f, 45f));
            }
        }

        [Test]
        public void EveryChampion_HasAnImageOfItsOwn()
        {
            Assert.AreEqual(Roster.Length, MirrorKits.All.Count);
            var seen = new HashSet<string>();
            foreach (string champion in Roster)
            {
                MirrorKit kit = MirrorKits.Of(champion);
                Assert.AreEqual(champion, kit.Champion);
                Assert.AreEqual(3, kit.Moves.Length, champion);
                Assert.AreEqual(3, kit.Moves.Select(m => m.Kind + (m.Heavy ? "+" : "")).Distinct().Count(), champion + " has two moves alike");
                Assert.IsTrue(seen.Add(string.Join(" ", new[] { kit.Attack }.Concat(kit.Moves).Select(m => $"{m.Kind}{m.Count}{m.Heavy}{m.Effect}"))), champion + " fights like another");
                Assert.IsTrue(kit.Moves.Any(m => m.From == 0f || m.From < 4f), champion + " has nothing for up close");
            }
        }

        // A renamed ability or a changed reach shows up here rather than in play.
        [Test]
        public void EveryImage_IsLikeItsChampion([ValueSource(nameof(Roster))] string champion)
        {
            MirrorKit kit = MirrorKits.Of(champion);
            GameObject player = Resources.Load<GameObject>("Net/Player_" + champion);
            string[] abilities = player.GetComponents<Ability>().Select(a => a.GetType().Name).ToArray();
            CollectionAssert.Contains(abilities, kit.Basic);
            foreach (MirrorMove m in kit.Moves) CollectionAssert.Contains(abilities, m.Like);

            var stats = (Dictionary<string, object>)MiniJson.Parse(Resources.Load<TextAsset>("Stats/" + champion).text);
            var basic = (Dictionary<string, object>)((Dictionary<string, object>)stats["abilities"])[kit.Basic];
            Assert.AreEqual((float)(double)basic["range"], MirrorKits.OwnReach(kit), 0.001f);
            Assert.AreEqual(kit.Ranged, MirrorKits.OwnReach(kit) > 5f);
        }

        [Test]
        public void EveryBlowOfAnImage_IsMarkedLongEnough_AndWithinItsBudget([ValueSource(nameof(Roster))] string champion)
        {
            MirrorKit kit = MirrorKits.Of(champion);
            foreach (MirrorMove m in kit.Moves.Concat(new[] { kit.Attack }))
            {
                string name = champion + " " + (m.Like ?? kit.Basic);
                Assert.GreaterOrEqual(m.Windup * SiegeDifficulty.FastBossTime, m.Heavy ? 0.8f : 0.5f, name);
                if (m.Kind == MirrorKind.Mend)
                {
                    Assert.LessOrEqual(m.Damage, 0.05f, name);
                    continue;
                }
                if (m.Heavy) Assert.That(Share(m.Damage), Is.InRange(0.18f, 0.27f), name);
                else
                {
                    Assert.LessOrEqual(Share(m.Damage), 0.14f, name);
                    Assert.That(Share(m.Damage * m.Count), Is.InRange(0.07f, 0.6f), name + " in all");
                }
                if (m.Kind == MirrorKind.Dash || m.Kind == MirrorKind.Leap || m.Kind == MirrorKind.Blink) Assert.IsTrue(m.Heavy, name + " can't be turned aside");
            }
        }

        [Test]
        public void TheChampion_ChoosesByDistance_AndPunishesStandingStill()
        {
            Assert.AreEqual(DuelistBrain.Move.Cuts, DuelistBrain.Choose(2.5f, false, true, true, false, false, 0));
            Assert.AreEqual(DuelistBrain.Move.Spin, DuelistBrain.Choose(2.5f, false, true, true, false, false, 2), "after two chains");
            Assert.AreEqual(DuelistBrain.Move.Spin, DuelistBrain.Choose(2.5f, false, true, true, false, true, 0), "against somebody who stands there");
            Assert.AreEqual(DuelistBrain.Move.Cuts, DuelistBrain.Choose(2.5f, false, true, false, false, true, 2));
            Assert.AreEqual(DuelistBrain.Move.Dash, DuelistBrain.Choose(8f, false, true, true, false, false, 0));
            Assert.AreEqual(DuelistBrain.Move.Approach, DuelistBrain.Choose(8f, false, false, true, false, false, 0));
            Assert.AreEqual(DuelistBrain.Move.Throw, DuelistBrain.Choose(9f, false, false, true, true, false, 0));
            Assert.AreEqual(DuelistBrain.Move.Flurry, DuelistBrain.Choose(6f, true, true, true, false, false, 0));
            Assert.AreEqual(DuelistBrain.Move.Approach, DuelistBrain.Choose(12f, true, false, true, false, false, 0));
        }

        [Test]
        public void TheChampion_IsTallerThanAnyGrunt_AndHasNoColliders()
        {
            var root = new GameObject("Body");
            try
            {
                Assert.That(SiegeDuelist.Build(root.transform, out float radius, out string displayName), Is.InRange(2.4f, 2.9f));
                Assert.That(radius, Is.InRange(0.5f, 0.8f));
                Assert.AreEqual("The Champion", displayName);
                Assert.Greater(root.GetComponentsInChildren<Renderer>().Length, 8);
                Assert.IsFalse(root.GetComponentsInChildren<Collider>().Any(c => c.enabled));
            }
            finally { Object.DestroyImmediate(root); }
        }

        // The model alone, darkened: nothing of the player's comes with it, and the prefab stays as it is.
        [UnityTest]
        public IEnumerator TheImage_WearsTheModelOfEveryChampion([ValueSource(nameof(Roster))] string champion)
        {
            var root = new GameObject("Body");
            Assert.That(SiegeMirror.Build(root.transform, champion, out float radius, out string displayName), Is.InRange(2f, 2.8f));
            Assert.That(radius, Is.InRange(0.4f, 0.8f));
            Assert.AreEqual("Your Image", displayName);
            yield return null; // scripts are gone at the end of the frame
            Transform model = root.transform.Find("Model");
            Assert.IsNotNull(model);
            Assert.IsEmpty(root.GetComponentsInChildren<NetworkBehaviour>(true));
            Assert.IsEmpty(root.GetComponentsInChildren<Ability>(true));
            foreach (MonoBehaviour script in root.GetComponentsInChildren<MonoBehaviour>(true)) Assert.IsTrue(script is ProceduralWalk || script is MirrorLook, script.GetType().Name);
            Assert.IsFalse(root.GetComponentsInChildren<Collider>(true).Any(c => c.enabled));

            Transform original = Resources.Load<GameObject>("Net/Player_" + champion).transform.Find("Model");
            var before = new HashSet<Material>(original.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials));
            var own = new HashSet<Material>();
            Bounds size = default;
            bool any = false;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
            {
                if (any) size.Encapsulate(r.bounds);
                else size = r.bounds;
                any = true;
                foreach (Material m in r.sharedMaterials)
                {
                    Assert.IsFalse(before.Contains(m), "shares a material with the players");
                    own.Add(m);
                    if (m.HasProperty("_Color")) Assert.Less(m.color.maxColorComponent, 0.3f, m.name);
                    if (m.HasProperty("_EmissionColor")) Assert.Greater(m.GetColor("_EmissionColor").maxColorComponent, 0.05f, m.name);
                }
            }
            Assert.IsTrue(any, "nothing to see");
            Assert.That(size.max.y, Is.InRange(1.7f, 5.2f), "weapons included");
            Assert.Greater(size.min.y, -0.3f);

            Object.Destroy(root);
            yield return null;
            yield return null;
            foreach (Material m in own) Assert.IsTrue(m == null, "a material was left behind");
        }

        [Test]
        public void WithNobodyToCopy_TheImageIsAPlainFigure()
        {
            foreach (string champion in new[] { null, "Nobody" })
            {
                var root = new GameObject("Body");
                try
                {
                    Assert.Greater(SiegeMirror.Build(root.transform, champion, out _, out string displayName), 2f);
                    Assert.AreEqual("Your Image", displayName);
                    Assert.Greater(root.GetComponentsInChildren<Renderer>().Length, 5);
                    Assert.IsFalse(root.GetComponentsInChildren<Collider>().Any(c => c.enabled));
                }
                finally { Object.DestroyImmediate(root); }
            }
            Assert.IsNotNull(MirrorKits.Of(null).Attack);
        }
    }

    // What both opponents have to keep to in a real fight. Each of them runs these on its own (see below).
    public abstract class SiegeDuelRun : SiegeEventRun
    {
        protected abstract SiegeEventKind Kind { get; }
        protected int Wave => Kind == SiegeEventKind.Duel ? 7 : 13;
        // A hero's health on that wave, measured over whole runs. The tests' own hero is a fresh one with far less.
        float HeroHealth => Kind == SiegeEventKind.Duel ? 350f : 460f;

        protected static SiegeEnemy Foe => SiegeEnemy.All.Find(e => e != null && SiegeArenas.At(e.transform.position) == Run.Mine.Arena);
        protected static SiegeHazard[] Hazards => Object.FindObjectsByType<SiegeHazard>();

        protected IEnumerator IntoDuel(string champion = "Psyker")
        {
            yield return StartRun(champion);
            yield return IntoEvent(Kind, Wave);
            SetSiege("StageEnds", Time.time + 10000f);
        }

        protected static void Stand(Vector3 at) => Me.GetComponent<PlayerMovement>().ServerPlace(SiegeMap.Keep(at, 0.6f) + Vector3.up * 0.1f);

        // Loops run until a game time or a real one, never for a number of frames: headless frames are far shorter.
        protected static Func<bool> Within(float gameSeconds, float realSeconds)
        {
            float gameEnd = Time.time + gameSeconds, realEnd = Time.realtimeSinceStartup + realSeconds;
            return () => Time.time < gameEnd && Time.realtimeSinceStartup < realEnd;
        }

        // Takes an opponent out of the duel as the game does: what it was about to do goes with it.
        static void Remove(SiegeEnemy e)
        {
            e.CallOff();
            Object.DestroyImmediate(e.gameObject);
        }

        // Watches it fight for so long and checks every place it marks. The player stands now close, now further away, or as
        // far off as `where` says. Returns how many places that were.
        protected IEnumerator Watch(SiegeEnemy foe, float gameSeconds, float realSeconds, Action<int> done, Func<bool> enough = null, Func<float> where = null)
        {
            int arena = SiegeArenas.At(foe.transform.position);
            var seen = new HashSet<SiegeHazard>();
            float[] distances = { 2.2f, 7f, 3f, 11f, 4.5f };
            float nextMove = 0f;
            int stands = 0;
            for (Func<bool> on = Within(gameSeconds, realSeconds); on() && foe != null && !foe.Health.IsDead;)
            {
                Me.Health.ResetHealth();
                if (Time.time >= nextMove)
                {
                    nextMove = Time.time + 2.2f;
                    Vector3 way = SiegeArenas.Centre(arena) - foe.transform.position;
                    way.y = 0f;
                    Stand(foe.transform.position + (way.magnitude > 0.5f ? way.normalized : Vector3.forward) * (where != null ? where() : distances[stands++ % distances.Length]));
                }
                foreach (SiegeHazard h in Hazards)
                {
                    if (!seen.Add(h)) continue;
                    bool heavy = h.Spec.Tint == HazardSpec.Heavy;
                    Assert.GreaterOrEqual(h.Spec.Windup, heavy ? 0.8f : 0.4f, $"{h.Spec.Shape} {h.Spec.Length}");
                    Assert.AreEqual(arena, SiegeArenas.At(h.Spec.Origin));
                    Assert.Less(Vector3.Distance(SiegeArenas.Centre(arena), h.Spec.Origin), SiegeArenas.DuelRadius + 0.1f);
                    Assert.LessOrEqual(h.Spec.Length, 26f);
                }
                Assert.GreaterOrEqual(SiegeArenas.Room(arena, foe.transform.position), foe.Radius - 0.1f, "it left its arena");
                Assert.AreEqual(0f, foe.transform.position.y, 0.3f);
                if (enough != null && enough()) break;
                yield return null;
            }
            done(seen.Count);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator BeforeTheFight_ItWaits()
        {
            yield return StartRun();
            EndOfWave(Wave);
            CallSiege("HoldEvent", Kind);
            if (Run.ChoosingPrize) Run.ChoosePrize(0);
            yield return WaitFor(() => Run.EventPhase == SiegeEventPhase.Ready, 20f, 8f);
            SiegeEnemy foe = Foe;
            Vector3 start = foe.transform.position;
            while (Run.EventPhase == SiegeEventPhase.Ready)
            {
                Assert.IsEmpty(Hazards);
                Assert.Less(Vector3.Distance(start, foe.transform.position), 0.1f);
                yield return null;
            }
            Assert.IsTrue(Run.EventFighting);
            Me.Health.Invulnerable = true;
            yield return WaitFor(() => Hazards.Length > 0, 15f, 4f);
        }

        // The other player's opponent is gone here, so whatever still hurt them would have come from this one.
        [UnityTest, Timeout(120000)]
        public IEnumerator EveryBlowIsMarked_WithinItsBudget_AndStaysInTheArena()
        {
            yield return StartRun();
            NetPlayer friend = AddFriend(77);
            yield return IntoEvent(Kind, Wave);
            SetSiege("StageEnds", Time.time + 10000f);
            SiegeEnemy foe = Foe;
            foreach (SiegeEnemy e in SiegeEnemy.All.ToArray()) if (e != foe) Remove(e);
            Assert.IsFalse(friend.Health.IsDead);

            float worst = 0f;
            Me.Health.DamageTaken += (dealt, source) => worst = Mathf.Max(worst, dealt);
            Me.Health.SetRunMaxHealth(1000f); // so that no blow is cut short by its end
            Me.Health.ResetHealth();
            float friendHad = friend.Health.Current;
            int marked = 0;
            Time.timeScale = 6f;
            yield return Watch(foe, 35f, 12f, n => marked = n);
            foe.Health.Strike(Hit.Direct(foe.Health.Max * 0.55f), Me.gameObject, null, true); // the Champion's better half
            yield return Watch(foe, 40f, 14f, n => marked += n);
            Time.timeScale = 1f;
            Assert.Greater(marked, 12);
            Assert.AreEqual(friendHad, friend.Health.Current);
            Assert.That(worst / HeroHealth, Is.InRange(0.07f, 0.27f), "the worst of it");
        }

        // One whose player can't be found looks at nobody else's.
        [UnityTest, Timeout(120000)]
        public IEnumerator WithNobodyInItsArena_ItLeavesTheOthersAlone()
        {
            yield return StartRun();
            NetPlayer friend = AddFriend(77);
            yield return IntoEvent(Kind, Wave);
            SetSiege("StageEnds", Time.time + 10000f);
            SiegeEnemy mine = Foe, theirs = SiegeEnemy.All.Find(e => e != mine);
            Remove(mine); // it can be mid-blow already: an image that shoots has the player in reach from the start
            friend.transform.position = SiegeMap.Shrine;
            yield return null;
            Time.timeScale = 6f;
            for (Func<bool> on = Within(12f, 6f); on();)
            {
                Assert.IsEmpty(Hazards);
                yield return null;
            }
            Assert.AreEqual(Run.EntrantOf(77).Arena, SiegeArenas.At(theirs.transform.position));
            Assert.AreEqual(Me.Health.Max, Me.Health.Current, 0.01f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TurningAsideAHeavyBlow_StaggersIt()
        {
            yield return IntoDuel();
            SiegeEnemy foe = Foe;
            Me.Health.Invulnerable = true; // blows pass through, as they do through a counter
            Time.timeScale = 6f;
            float nextMove = 0f;
            int stands = 0;
            for (Func<bool> on = Within(90f, 25f); !foe.Staggered && on();)
            {
                if (Time.time >= nextMove)
                {
                    nextMove = Time.time + 3f;
                    Vector3 way = SiegeArenas.Centre(Run.Mine.Arena) - foe.transform.position;
                    way.y = 0f;
                    Stand(foe.transform.position + (way.magnitude > 0.5f ? way.normalized : Vector3.forward) * (stands++ % 2 == 0 ? 7f : 2.2f));
                }
                yield return null;
            }
            Assert.IsTrue(foe.Staggered);
            Time.timeScale = 1f;
            yield return null;
            Assert.IsEmpty(Hazards, "what it had marked goes with it");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Stunned_ItStops()
        {
            yield return IntoDuel();
            SiegeEnemy foe = Foe;
            Me.Health.Invulnerable = true;
            Stand(foe.transform.position + Vector3.back * 2.2f);
            yield return WaitFor(() => foe.Attacking && Hazards.All(h => h.Spec.Tint != HazardSpec.Heavy), 25f, 3f);
            Stunned.Apply(foe.gameObject, 2f); // lasts for half of it
            yield return new WaitForSeconds(0.1f);
            Assert.IsTrue(foe.Disabled);
            Assert.IsFalse(foe.Attacking);
            Vector3 at = foe.transform.position;
            for (float end = Time.time + 0.6f; Time.time < end;)
            {
                Assert.IsEmpty(Hazards);
                Assert.Less(Vector3.Distance(at, foe.transform.position), 0.1f);
                yield return null;
            }
            yield return WaitFor(() => foe.Attacking, 20f, 3f); // and then goes on
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ItFalls_AndTheDuelIsWon()
        {
            yield return IntoDuel();
            SiegeEnemy foe = Foe;
            float health = foe.Health.Max;
            Assert.AreEqual(Kind == SiegeEventKind.Duel ? SiegeDuelist.HealthOn(Wave) : SiegeMirror.HealthOn(Wave), health, 1f);
            for (int blows = 0; foe != null && !foe.Health.IsDead && blows < 200; blows++)
            {
                foe.Health.Strike(Hit.Direct(health * 0.02f), Me.gameObject, null, true);
                Me.Health.ResetHealth();
                yield return null;
            }
            yield return null;
            Assert.AreEqual(SiegeEventState.Won, Run.Mine.State);
            Assert.AreEqual(SiegeEventPhase.Over, Run.EventPhase);
            Assert.IsEmpty(Hazards);
        }
    }

    public class SiegeChampionDuelTests : SiegeDuelRun
    {
        protected override SiegeEventKind Kind => SiegeEventKind.Duel;
    }

    public class SiegeMirrorDuelTests : SiegeDuelRun
    {
        protected override SiegeEventKind Kind => SiegeEventKind.Mirror;

        [UnityTest, Timeout(120000)]
        public IEnumerator ItIsTheImageOfWhoeverItFaces([Values("KhorneBerserker", "Sorcerer")] string champion)
        {
            yield return IntoDuel(champion);
            Assert.AreEqual(champion, SiegeMirror.ChampionIn(Run.Mine.Arena));
            Assert.AreEqual(champion, ((MirrorBrain)Foe.Brain).Kit.Champion);
            Assert.IsNotNull(Foe.Body.Find("Model"));
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Rooted_ItCantLeap([Values("SanguinaryGuard", "Mandrake")] string champion)
        {
            yield return IntoDuel();
            SiegeEnemy foe = Foe;
            var brain = (MirrorBrain)foe.Brain;
            brain.Use(MirrorKits.Of(champion));
            Me.Health.Invulnerable = true;
            bool Leaping() => foe.Attacking && Hazards.Any(h => h.Spec.Shape == HazardShape.Circle && h.Spec.Tint == HazardSpec.Heavy);
            float nextMove = 0f;
            Time.timeScale = 3f;
            for (Func<bool> on = Within(40f, 25f); !Leaping() && on();)
            {
                if (Time.time >= nextMove)
                {
                    nextMove = Time.time + 2f;
                    Vector3 way = SiegeArenas.Centre(Run.Mine.Arena) - foe.transform.position;
                    way.y = 0f;
                    Stand(foe.transform.position + (way.magnitude > 0.5f ? way.normalized : Vector3.forward) * 8f);
                }
                yield return null;
            }
            Assert.IsTrue(Leaping(), "it never leapt");
            Time.timeScale = 1f;
            Vector3 at = foe.transform.position;
            Rooted.Apply(foe.gameObject, 4f);
            yield return new WaitForSeconds(1.5f);
            Assert.Less(Vector3.Distance(at, foe.transform.position), 0.2f);
            Assert.IsFalse(Leaping());
        }

        // Every image goes through its whole table, half of the roster in one run. The player stands where the next blow it
        // hasn't used yet is meant for: on a fixed round of distances a blow can miss its turn every time.
        [UnityTest, Timeout(240000)]
        public IEnumerator EveryKit_FightsByTheRules([Values(0, 1)] int half)
        {
            yield return IntoDuel();
            SiegeEnemy foe = Foe;
            Me.Health.SetRunMaxHealth(1000f);
            var brain = (MirrorBrain)foe.Brain;
            Time.timeScale = 8f;
            foreach (MirrorKit kit in MirrorKits.All.Where((_, i) => i % 2 == half))
            {
                brain.Use(kit);
                var ready = (float[])typeof(MirrorBrain).GetField("ready", Any).GetValue(brain);
                float[] first = ready.ToArray();
                var used = new bool[ready.Length];
                foe.Health.Strike(Hit.Direct(foe.Health.Max * 0.1f), Me.gameObject, null, true); // something to mend
                int marked = 0;
                yield return Watch(foe, 30f, 9f, n => marked = n, () =>
                {
                    for (int i = 0; i < used.Length; i++) used[i] |= ready[i] != first[i] && ready[i] > Time.time + 2f; // on its cooldown
                    return used.All(u => u);
                }, () =>
                {
                    MirrorMove next = kit.Moves[Math.Max(0, Array.IndexOf(used, false))];
                    return next.To < 40f ? Mathf.Max(next.From, next.To * 0.7f) : next.From + 2f;
                });
                Assert.Greater(marked, 3, kit.Champion);
                Assert.IsTrue(used.All(u => u), kit.Champion + " never used " + string.Join(", ", kit.Moves.Where((_, i) => !used[i]).Select(m => m.Like)));
                foe.Health.ResetHealth();
            }
        }
    }
}
