using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Anathema.Abilities;
using Anathema.Abilities.GreyKnightInterceptor;
using Anathema.Abilities.Hospitaller;
using Anathema.Abilities.Psyker;
using Anathema.Abilities.SkitariiRanger;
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
    // Learning abilities during a Siege run: points, the levels each rank needs, what a rank changes, and that the arena
    // knows nothing of it. Most of it runs on a champion on its own; the rest on a hosted solo run. Keys, clicks and a
    // second machine aren't covered.
    public class SiegeRankTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        const int RMB = 0, Q = 1, E = 2, R = 3, Space = 4, F = 5;

        static readonly Vector3 Spot = new Vector3(0f, 0.1f, -8f), Ahead = Vector3.back;

        NetGame game;
        readonly List<GameObject> spawned = new List<GameObject>();

        static string KeyOf(CharacterSelectView.CharacterInfo info) => info.prefabPath.Substring(info.prefabPath.LastIndexOf('_') + 1);
        static string[] Champions => Array.ConvertAll(CharacterSelectView.Roster, KeyOf);

        object Field(string name) => typeof(NetGame).GetField(name, Any).GetValue(game);
        void SetField(string name, object value) => typeof(NetGame).GetField(name, Any).SetValue(game, value);
        void Call(string name, params object[] args) => typeof(NetGame).GetMethod(name, Any).Invoke(game, args);
        string Phase => Field("phase").ToString();

        static GameObject Me => NetPlayer.Local.gameObject;

        [SetUp]
        public void SetUp()
        {
            SiegeProfile.Prefix = SiegeDifficultyRuleTests.TestPrefix; // the player's own progress is never touched
            SiegeProfile.Clear();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            Time.captureDeltaTime = 0f;
            foreach (GameObject go in spawned) if (go != null) Object.DestroyImmediate(go);
            spawned.Clear();
            SiegeProfile.Clear();
            SiegeProfile.Prefix = SiegeProfile.RealPrefix;
            if (game == null) yield break;
            game.GetComponent<NetworkManager>().Shutdown();
            yield return null;
            yield return null;
            if (game != null) Object.Destroy(game.gameObject);
            game = null;
            Scene last = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("After siege ranks " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(last);
        }

        IEnumerator StartRun(string champion)
        {
            SceneManager.LoadScene(NetGame.MenuScene);
            yield return null;
            yield return null;
            game = NetGame.Instance;
            Call("StartSolo");
            Call("SetMyCharacter", Array.IndexOf(Champions, champion));
            yield return null;
            Call("SetMyReady", true);
            yield return UntilPlaying();
        }

        // Into the first countdown, which then never ends.
        IEnumerator UntilPlaying()
        {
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
            typeof(SiegeGame).GetProperty("StageEnds", Any).SetValue(SiegeGame.Current, float.MaxValue);
        }

        // A champion outside any session.
        GameObject Champion(string name)
        {
            GameObject go = Object.Instantiate(Resources.Load<GameObject>(CharacterSelectView.Roster[Array.IndexOf(Champions, name)].prefabPath), Spot, Quaternion.LookRotation(Ahead));
            spawned.Add(go);
            return go;
        }

        SiegeHero Hero(string champion) => Champion(champion).AddComponent<SiegeHero>();

        static void SetLevel(SiegeHero hero, int level)
        {
            int xp = 0;
            for (int i = 1; i < level; i++) xp += SiegeLevels.Cost(i);
            if (xp > hero.Xp) hero.Award(0f, xp - hero.Xp);
            Assert.AreEqual(level, hero.Level);
        }

        static bool Learn(SiegeHero hero, int slot, int rank) => hero.ServerLearn(SiegeRanks.Request(slot, rank));

        static float Read(Ability on, string field) => Convert.ToSingle(SiegeRankTable.FindField(on.GetType(), field).GetValue(on));
        static void Write(Ability on, string field, float value) => SiegeRankTable.FindField(on.GetType(), field).SetValue(on, value);

        // --- Points and levels --------------------------------------------------------------------------------------------

        [Test]
        public void EachRank_OpensAtItsLevel()
        {
            var opens = new Dictionary<int, int[]>
            {
                { RMB, new[] { 1, 3, 5, 7, 9 } }, { Q, new[] { 1, 3, 5, 7, 9 } }, { E, new[] { 1, 3, 5, 7, 9 } }, { R, new[] { 1, 3, 5, 7, 9 } },
                { Space, new[] { 1, 3, 5, 7, 9 } }, { F, new[] { 6, 12, 18 } }
            };
            foreach (var pair in opens)
            {
                SiegeHero hero = Hero("Psyker");
                int slot = pair.Key;
                Assert.AreEqual(pair.Value.Length, hero.MaxRankOf(slot));
                for (int rank = hero.RankOf(slot) + 1; rank <= pair.Value.Length; rank++)
                {
                    int level = pair.Value[rank - 1];
                    if (level > 1)
                    {
                        SetLevel(hero, level - 1);
                        Assert.Greater(hero.Points, 0);
                        Assert.IsFalse(hero.CanLearn(slot), $"{SiegeRanks.Slots[slot]} rank {rank} at level {level - 1}");
                        Assert.IsFalse(Learn(hero, slot, rank));
                        SetLevel(hero, level);
                    }
                    Assert.IsTrue(Learn(hero, slot, rank), $"{SiegeRanks.Slots[slot]} rank {rank} at level {level}");
                    Assert.AreEqual(rank, hero.RankOf(slot));
                }
                SetLevel(hero, SiegeLevels.MaxLevel);
                Assert.IsFalse(hero.CanLearn(slot), "a rank beyond the last");
                Assert.IsFalse(Learn(hero, slot, pair.Value.Length + 1));
            }
        }

        [Test]
        public void OnePoint_PerLevel_AndTheEscapeIsFree()
        {
            SiegeHero hero = Hero("Psyker");
            Assert.AreEqual(1, hero.Points);
            Assert.AreEqual(1, hero.RankOf(Space));
            Assert.IsFalse(hero.HasLearned);
            foreach (int slot in new[] { RMB, Q, E, R, F }) Assert.AreEqual(0, hero.RankOf(slot));

            Assert.IsTrue(Learn(hero, Q, 1));
            Assert.IsTrue(hero.HasLearned);
            Assert.AreEqual(0, hero.Points);
            Assert.IsFalse(Learn(hero, E, 1), "learned without a point");

            // Saved points stay, and are only ever spent one at a time.
            SetLevel(hero, 5);
            Assert.AreEqual(4, hero.Points);
            Assert.IsTrue(Learn(hero, Space, 2));
            Assert.AreEqual(3, hero.Points);
            foreach (int slot in new[] { RMB, E, R }) Assert.IsTrue(Learn(hero, slot, 1));
            Assert.AreEqual(0, hero.Points);
            Assert.IsFalse(hero.CanLearn(Q));
        }

        [Test]
        public void ARequest_ThatIsLateRepeatedOrWrong_DoesNothing()
        {
            SiegeHero hero = Hero("Psyker");
            SetLevel(hero, 5);
            Assert.IsTrue(Learn(hero, Q, 1));
            Assert.IsFalse(Learn(hero, Q, 1), "the same request twice");
            Assert.IsFalse(Learn(hero, Q, 3), "a rank skipped");
            Assert.IsFalse(Learn(hero, Q, 0));
            foreach (int slot in new[] { 6, 7, 200 }) Assert.IsFalse(Learn(hero, slot, 1));
            Assert.IsFalse(hero.ServerLearn(-1));
            Assert.IsFalse(hero.ServerLearn(int.MaxValue));
            Assert.AreEqual(1, hero.RankOf(Q));
            Assert.AreEqual(4, hero.Points);

            // The Bullgryn has nothing on F; his ultimate is the wall on R.
            SiegeHero other = Hero("Bullgryn");
            SetLevel(other, 6);
            Assert.IsFalse(Learn(other, F, 1));
            Assert.AreEqual(SiegeRanks.MaxUltimateRank, other.MaxRankOf(R));
            Assert.IsTrue(Learn(other, R, 1));
            Assert.AreEqual(12, other.NextRankLevel(R));
        }

        [Test]
        public void AnotherMachinesCopy_EndsUpWithTheSameValues([ValueSource(nameof(Champions))] string champion)
        {
            SiegeHero server = Hero(champion), copy = Hero(champion);
            SetLevel(server, 9);
            foreach (int slot in new[] { RMB, Q, Space, RMB, R, RMB }) Learn(server, slot, server.RankOf(slot) + 1);
            copy.Receive(server.Xp, server.Gold, server.Items.ToArray(), server.PackedRanks, server.PackedAttributes);
            copy.Receive(server.Xp, server.Gold, server.Items.ToArray(), server.PackedRanks, server.PackedAttributes); // it is repeated every few seconds

            for (int i = 0; i < SiegeRanks.Count; i++) Assert.AreEqual(server.RankOf(i), copy.RankOf(i));
            Assert.AreEqual(server.Points, copy.Points);
            Ability[] a = server.GetComponents<Ability>(), b = copy.GetComponents<Ability>();
            for (int i = 0; i < a.Length; i++)
            {
                Assert.AreEqual(a[i].RunLocked, b[i].RunLocked);
                Assert.AreEqual(a[i].RunCooldownScale, b[i].RunCooldownScale, 0.0001f);
                if (SiegeRankTable.For(server.gameObject).Abilities.TryGetValue(a[i].GetType().Name, out var gains))
                    foreach (SiegeRankTable.Gain gain in gains) Assert.AreEqual(Read(a[i], gain.Field), Read(b[i], gain.Field), 0.0001f, gain.Field);
            }
        }

        // --- What isn't learned -------------------------------------------------------------------------------------------

        [UnityTest]
        public IEnumerator AnUnlearnedAbility_CantBeUsedInAnyForm([ValueSource(nameof(Champions))] string champion)
        {
            Time.captureDeltaTime = 0.02f;
            LogAssert.ignoreFailingMessages = true; // SiegeRunTests watches every champion for errors, with ground under it
            SiegeHero hero = Hero(champion);
            hero.GetComponent<MouseAim>().enabled = false;
            var used = new HashSet<string>();
            Action<Ability, bool> note = (a, ex) => { if (a.gameObject == hero.gameObject) used.Add(SiegeBoons.SlotOf(a)); };
            Ability.Used += note;
            try
            {
                foreach (int rank in new[] { 0, 1 })
                {
                    if (rank == 1) hero.GrantRanks(1);
                    used.Clear();
                    foreach (Ability a in hero.GetComponents<Ability>())
                    {
                        Assert.AreEqual(rank == 0 && SiegeBoons.SlotOf(a) != "LMB" && SiegeBoons.SlotOf(a) != "SPACE", a.RunLocked, a.GetType().Name);
                        if (rank == 0 && !a.RunLocked) continue;
                        foreach (bool ex in new[] { false, true })
                        {
                            hero.GetComponent<Health>().ResetHealth();
                            a.ReplayActivate(ex);
                            for (int i = 0; i < 50; i++) yield return null;
                            a.ReplayCancel();
                        }
                    }
                    if (rank == 0) Assert.IsEmpty(used);
                    else Assert.That(used.Count, Is.GreaterThanOrEqualTo(4), string.Join(",", used));
                }
            }
            finally { Ability.Used -= note; }
        }

        [UnityTest]
        public IEnumerator TheKit_DoesntSetOffWhatIsntLearned()
        {
            // The Ranger's counter answers with his charged shot, which is on the right button.
            SiegeHero ranger = Hero("SkitariiRanger");
            var attacker = new GameObject("Attacker");
            spawned.Add(attacker);
            attacker.transform.position = Spot + Ahead * 3f;
            void Counter() => typeof(RangerCounter).GetMethod("OnCounterSuccess", Any).Invoke(ranger.GetComponent<RangerCounter>(), new object[] { attacker });
            yield return null;
            Counter();
            Assert.IsNull(GameObject.Find("Transuranic Bolt"));
            Learn(ranger, RMB, 1);
            Counter();
            Assert.IsNotNull(GameObject.Find("Transuranic Bolt"));

            // The Hospitaller's circling doves are the charges of an ability on E.
            SiegeHero healer = Hero("Hospitaller");
            var doves = healer.GetComponent<HospitallerDoves>();
            yield return null;
            yield return null;
            Assert.AreEqual(0, Shown(doves));
            Learn(healer, E, 1);
            yield return null;
            yield return null;
            Assert.Greater(Shown(doves), 0);

            static int Shown(HospitallerDoves of)
            {
                int count = 0;
                foreach (object bird in (IEnumerable)typeof(HospitallerDoves).GetField("birds", Any).GetValue(of))
                    if ((bool)bird.GetType().GetField("Shown", Any).GetValue(bird)) count++;
                return count;
            }
        }

        // --- The data -----------------------------------------------------------------------------------------------------

        [Test]
        public void EveryChampionsData_NamesRealFields_OnEveryKey([ValueSource(nameof(Champions))] string champion)
        {
            SiegeHero hero = Hero(champion);
            SiegeRankTable table = SiegeRankTable.For(hero.gameObject);
            Ability[] abilities = hero.GetComponents<Ability>();
            var keys = new HashSet<string>();
            foreach (var entry in table.Abilities)
            {
                Ability ability = abilities.FirstOrDefault(a => a.GetType().Name == entry.Key);
                Assert.IsNotNull(ability, $"{champion} has no {entry.Key}");
                string slot = SiegeBoons.SlotOf(ability);
                Assert.GreaterOrEqual(SiegeRanks.IndexOf(slot), 0, $"{entry.Key} is on {slot}, which takes no ranks");
                keys.Add(slot);
                Assert.That(entry.Value.Count(g => !g.Ex), Is.LessThanOrEqualTo(3), $"{entry.Key}: too much to read");
                foreach (SiegeRankTable.Gain gain in entry.Value)
                {
                    FieldInfo field = SiegeRankTable.FindField(ability.GetType(), gain.Field);
                    Assert.IsNotNull(field, $"{entry.Key} has no field {gain.Field}");
                    Assert.That(field.FieldType, Is.EqualTo(typeof(float)).Or.EqualTo(typeof(int)));
                    float own = Read(ability, gain.Field), last = own * (1f + gain.Share * (hero.MaxRankOf(SiegeRanks.IndexOf(slot)) - 1));
                    Assert.Greater(own, 0f, $"{entry.Key}.{gain.Field} is nothing to begin with");
                    Assert.AreEqual(gain.IsCooldown, gain.Share < 0f, $"{entry.Key}.{gain.Field}: only cooldowns get smaller");
                    if (gain.IsCooldown) Assert.That(last / own, Is.InRange(0.7f, 1f), $"{entry.Key}.{gain.Field}");
                    if (gain.Field.ToLowerInvariant().Contains("stun")) Assert.LessOrEqual(last, Mathf.Max(2f, own * 1.1f), $"{entry.Key}.{gain.Field}");
                    Assert.AreNotEqual(SiegeRanks.Value(gain.Field, own), SiegeRanks.Value(gain.Field, own * (1f + gain.Share)), $"{entry.Key}.{gain.Field}: a rank that shows no difference");
                }
            }
            // Every key there is something on. Only the Bullgryn has one without: his ultimate is the wall on R, so F is empty.
            string[] expected = SiegeRanks.Slots.Where(k => abilities.Any(a => SiegeBoons.SlotOf(a) == k)).ToArray();
            CollectionAssert.AreEquivalent(expected, keys);
            Assert.AreEqual(champion == "Bullgryn" ? 5 : 6, expected.Length);
            for (int i = 0; i < SiegeRanks.Count; i++) Assert.AreEqual(expected.Contains(SiegeRanks.Slots[i]), hero.HasSlot(i), SiegeRanks.Slots[i]);

            hero.GrantRanks(1);
            Debug.Log($"[report] {champion}: " + string.Join(" | ", expected.Select(k => k + " " + hero.DescribeNext(SiegeRanks.IndexOf(k)))));
        }

        [Test]
        public void EveryRank_ChangesWhatItSays_AndNothingIsLeftBehind([ValueSource(nameof(Champions))] string champion)
        {
            GameObject go = Champion(champion);
            var before = new Dictionary<(Ability, string), float>();
            foreach (Ability a in go.GetComponents<Ability>())
                if (SiegeRankTable.For(go).Abilities.TryGetValue(a.GetType().Name, out var gains))
                    foreach (SiegeRankTable.Gain gain in gains) before[(a, gain.Field)] = Read(a, gain.Field);

            SiegeHero hero = go.AddComponent<SiegeHero>();
            Check(1);
            foreach (int rank in new[] { 1, 2, 3, 5, 2, 5 })
            {
                hero.GrantRanks(rank);
                hero.Refresh();
                Check(rank);
            }
            Object.DestroyImmediate(hero);
            Check(1);
            foreach (Ability a in go.GetComponents<Ability>())
            {
                Assert.AreEqual(1f, a.RunCooldownScale);
                Assert.IsFalse(a.RunLocked);
                Assert.IsNull(a.RunKeyTaken);
            }

            void Check(int rank)
            {
                foreach (var pair in before)
                {
                    (Ability on, string field) = pair.Key;
                    SiegeRankTable.Gain gain = SiegeRankTable.For(go).Abilities[on.GetType().Name].First(g => g.Field == field);
                    int reached = hero != null ? Mathf.Min(rank, hero.MaxRankOf(SiegeRanks.IndexOf(SiegeBoons.SlotOf(on)))) : 1;
                    float scale = 1f + gain.Share * (reached - 1);
                    string name = $"{on.GetType().Name}.{field} at rank {reached}";
                    if (gain.IsCooldown)
                    {
                        Assert.AreEqual(pair.Value, Read(on, field), 0.0001f, name);
                        if (hero != null) Assert.AreEqual(scale, on.RunCooldownScale, 0.0001f, name);
                    }
                    else Assert.AreEqual(pair.Value * scale, Read(on, field), pair.Value * 0.0001f, name);
                }
            }
        }

        [Test]
        public void ARank_CombinesWithAnythingElseOnTheSameField_InEitherOrder()
        {
            SiegeHero first = Hero("GreyKnight"), second = Hero("GreyKnight");
            Smite a = first.GetComponent<Smite>(), b = second.GetComponent<Smite>();
            float own = Read(a, "damage"), range = Read(a, "range");

            Write(a, "damage", own * 1.5f); // the upgrade, then the ranks
            first.GrantRanks(5);
            second.GrantRanks(3);           // the other way round, with ranks to come
            Write(b, "damage", Read(b, "damage") * 1.5f);
            second.GrantRanks(5);
            Assert.AreEqual(own * 1.5f * 1.6f, Read(a, "damage"), 0.01f);
            Assert.AreEqual(Read(a, "damage"), Read(b, "damage"), 0.01f);
            Assert.AreEqual(range, Read(a, "range"), "a field no rank improves");

            // Taken away with the run, the upgrade's part stays.
            Object.DestroyImmediate(second);
            Assert.AreEqual(own * 1.5f, Read(b, "damage"), 0.01f);

            // Cooldowns: the rank's share on top of an upgrade's, and the arena's own scale beside them.
            SiegeHero third = Champion("GreyKnight").AddComponent<SiegeBoons>().gameObject.AddComponent<SiegeHero>();
            TeleportStrike strike = third.GetComponent<TeleportStrike>();
            strike.CooldownScale = 0.5f;
            third.GetComponent<SiegeBoons>().Take(SiegeBoonCatalog.PractisedHands);
            float upgrade = strike.RunCooldownScale;
            Assert.Less(upgrade, 1f);
            third.GrantRanks(5);
            Assert.AreEqual(upgrade * 0.8f, strike.RunCooldownScale, 0.001f);
            Assert.AreEqual(0.5f, strike.CooldownScale);
        }

        // --- What it does in a fight --------------------------------------------------------------------------------------

        // A run has to be started for each: enemies need the arena, and the server's side of a hit is the real one.
        [UnityTest, Timeout(300000)]
        public IEnumerator RankFive_HitsHarder_AndComesBackSooner(
            [Values("GreyKnight:Smite", "KhorneBerserker:Maim", "Hospitaller:BlindingRadiance", "SkitariiRanger:NoosphericSnare", "OrkNob:Stikkbomb", "Mandrake:ShadowRend")] string which)
        {
            string champion = which.Split(':')[0], type = which.Split(':')[1];
            yield return StartRun(champion);
            Time.captureDeltaTime = 0.02f;
            LogAssert.ignoreFailingMessages = true;
            SiegeHero hero = Me.GetComponent<SiegeHero>();
            Ability ability = Me.GetComponents<Ability>().First(a => a.GetType().Name == type);
            List<SiegeRankTable.Gain> gains = SiegeRankTable.For(Me).Abilities[type];
            MethodInfo start = typeof(Ability).GetMethod("StartCooldown", Any);

            var dealt = new Dictionary<int, float>();
            var cooldown = new Dictionary<int, float>();
            foreach (int rank in new[] { 0, 1, 5 })
            {
                if (rank > 0) hero.GrantRanks(rank);
                float sum = 0f;
                void Note(Health victim, float damage, GameObject source) { if (source == Me && victim.TryGetComponent(out SiegeEnemy _)) sum += damage; }
                Stand();
                for (int i = 0; i < 6; i++) Dummy(Spot + Quaternion.Euler(0f, i * 60f, 0f) * Ahead * 1.8f);
                Physics.SyncTransforms();
                Health.DamageResolved += Note;
                ability.ReplayActivate();
                for (float until = Time.time + 2.5f; Time.time < until;) yield return null;
                Health.DamageResolved -= Note;
                ability.ReplayCancel();
                foreach (SiegeEnemy e in SiegeEnemy.All.ToArray()) if (e != null) Object.DestroyImmediate(e.gameObject);
                SiegeEnemy.All.Clear();
                dealt[rank] = sum;
                ability.ResetCooldown();
                start.Invoke(ability, null);
                cooldown[rank] = ability.CooldownRemaining;
                ability.ResetCooldown();
                for (float until = Time.time + 1f; Time.time < until;) yield return null;
            }
            Debug.Log($"[report] {which}: damage {dealt[0]:0.#} unlearned, {dealt[1]:0.#} at rank 1, {dealt[5]:0.#} at rank 5; cooldown {cooldown[1]:0.##} s, then {cooldown[5]:0.##} s");
            Assert.AreEqual(0f, dealt[0]);
            Assert.Greater(dealt[1], 0f);
            float share = gains.First(g => g.Field.ToLowerInvariant().Contains("damage")).Share;
            Assert.AreEqual(1f + 4f * share, dealt[5] / dealt[1], 0.08f);
            SiegeRankTable.Gain sooner = gains.FirstOrDefault(g => g.Field == "cooldown");
            Assert.AreEqual(1f + 4f * sooner.Share, cooldown[5] / cooldown[1], 0.01f);
        }

        // Aim is the mouse seen through the camera, which means nothing in a headless run: hold it straight ahead.
        static void Stand()
        {
            Me.GetComponent<Health>().ResetHealth();
            var aim = Me.GetComponent<MouseAim>();
            aim.enabled = false;
            var controller = Me.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false;
            Me.transform.SetPositionAndRotation(Spot, Quaternion.LookRotation(Ahead));
            if (controller != null) controller.enabled = true;
            typeof(MouseAim).GetProperty("AimDirection").SetValue(aim, Ahead);
            typeof(MouseAim).GetProperty("AimPoint").SetValue(aim, Spot + Ahead * 1.8f);
        }

        // Stands still and can't be killed, so a stronger hit isn't cut off at what health was left.
        static void Dummy(Vector3 at)
        {
            SiegeEnemy e = SiegeGame.Current.SpawnEnemy(SiegeEnemyKind.Swarmer, false, at);
            e.enabled = false;
            foreach (MonoBehaviour brain in e.GetComponents<MonoBehaviour>())
                if (brain.GetType().Name.EndsWith("Brain")) brain.enabled = false;
            e.Health.SetRunMaxHealth(1000000f);
        }

        // --- Over a run ---------------------------------------------------------------------------------------------------

        [UnityTest, Timeout(120000)]
        public IEnumerator Ranks_SurviveAFall_AndEndWithTheRun()
        {
            yield return StartRun("GreyKnight");
            SiegeHero hero = Me.GetComponent<SiegeHero>();
            float own = Read(Me.GetComponent<Smite>(), "damage");
            SetLevel(hero, 3);
            hero.AskLearn(RMB); // as a key or a click does
            hero.AskLearn(RMB);
            hero.AskLearn(Q);
            hero.AskLearn(E); // no point left
            Assert.AreEqual(0, hero.Points);
            Assert.AreEqual(0, hero.RankOf(E));
            Assert.AreEqual(own * 1.15f, Read(Me.GetComponent<Smite>(), "damage"), 0.01f);

            // Attributes too, once the abilities have all their ranks.
            int strength = SiegeAttributes.SlotOf((int)SiegeAttribute.Strength), agility = SiegeAttributes.SlotOf((int)SiegeAttribute.Agility);
            SetLevel(hero, 29);
            hero.AskLearn(strength);
            Assert.AreEqual(0, hero.RankOf(strength));
            hero.GrantRanks();
            hero.AskLearn(strength);
            Assert.AreEqual(1, hero.RankOf(strength));
            Assert.AreEqual(1, hero.Points);
            float max = Me.GetComponent<Health>().Max;

            Health health = Me.GetComponent<Health>();
            health.TakeDamage(100000f, null, true);
            Assert.IsTrue(health.IsDead);
            Time.timeScale = 8f;
            for (float end = Time.realtimeSinceStartup + 20f; health.IsDead && Time.realtimeSinceStartup < end;) yield return null;
            Time.timeScale = 1f;
            Assert.IsFalse(health.IsDead);
            Assert.AreEqual(5, hero.RankOf(RMB));
            Assert.AreEqual(5, hero.RankOf(Q));
            Assert.AreEqual(1, hero.RankOf(strength));
            Assert.AreEqual(max, health.Max, 0.01f);
            Assert.AreEqual(max, health.Current, 0.01f, "back at full health, the bought part included");
            Assert.IsFalse(Me.GetComponent<HalberdSweep>().RunLocked);

            Assert.IsTrue(hero.CanLearn(agility));
            typeof(SiegeGame).GetMethod("Finish", Any).Invoke(SiegeGame.Current, new object[] { false });
            Assert.AreEqual("Over", Phase);
            Assert.Greater(hero.Points, 0);
            Assert.IsFalse(hero.CanLearn(agility), "points are no use once the run is over");
            Call("ChooseRematch");
            yield return UntilPlaying();
            hero = Me.GetComponent<SiegeHero>();
            Assert.AreEqual(1, hero.Points);
            Assert.IsFalse(hero.HasLearned);
            Assert.AreEqual(1, hero.RankOf(Space));
            Assert.AreEqual(0, hero.RankOf(strength));
            Assert.IsTrue(Me.GetComponent<Smite>().RunLocked);
            Assert.AreEqual(own, Read(Me.GetComponent<Smite>(), "damage"), 0.001f);
        }

        [UnityTest]
        public IEnumerator OutsideARun_EverythingIsKnown()
        {
            foreach (string champion in Champions)
            {
                GameObject go = Champion(champion);
                yield return null;
                foreach (Ability a in go.GetComponents<Ability>())
                {
                    Assert.IsFalse(a.RunLocked, a.GetType().Name);
                    Assert.IsNull(a.RunKeyTaken);
                    Assert.AreEqual(1f, a.RunCooldownScale);
                }
                Assert.IsFalse(go.GetComponent<PlayerHud>().LearnButtonAt(Vector2.zero, 1920f, 1080f, out _));
                Object.DestroyImmediate(go);
            }
        }

        // --- Upgrade cards ------------------------------------------------------------------------------------------------

        [Test]
        public void Cards_ForWhatIsntLearned_ComeLast()
        {
            GameObject go = Champion("Psyker");
            var boons = go.AddComponent<SiegeBoons>();
            SiegeHero hero = go.AddComponent<SiegeHero>();
            // Nothing but the basic attack and the escape is known, and neither of hers has an EX.
            string[] keys = { "RMB", "Q", "E", "R", "F", "EX" };
            int[] others = { SiegeBoonCatalog.PractisedHands, SiegeBoonCatalog.Quickstep, SiegeBoonCatalog.KineticFlow, SiegeBoonCatalog.Momentum };
            ComeLast(id => keys.Contains(SiegeBoonCatalog.Get(id).Slot) || others.Contains(id));

            Learn(hero, E, 1); // which has an EX, and is one of the abilities the others work on
            ComeLast(id => new[] { "RMB", "Q", "R", "F" }.Contains(SiegeBoonCatalog.Get(id).Slot));
            bool offered = false;
            for (int seed = 0; seed < 30; seed++) offered |= Cards(seed).Take(3).Any(id => SiegeBoonCatalog.Get(id).Slot == "E");
            Assert.IsTrue(offered, "a learned ability's cards never came up");

            // Unknown ones still fill up what nothing else can.
            int all = SiegeBoonCatalog.Roll(boons, 1000, uint.MaxValue, false, new System.Random(1)).Length;
            hero.GrantRanks();
            Assert.AreEqual(all, SiegeBoonCatalog.Roll(boons, 1000, uint.MaxValue, false, new System.Random(1)).Length);

            int[] Cards(int seed) => SiegeBoonCatalog.Roll(boons, 1000, uint.MaxValue, false, new System.Random(seed));

            void ComeLast(Func<int, bool> unknown)
            {
                for (int seed = 0; seed < 30; seed++)
                {
                    int[] cards = Cards(seed);
                    int first = Array.FindIndex(cards, id => unknown(id));
                    Assert.Greater(first, 3);
                    Assert.IsTrue(cards.Skip(first).All(unknown), string.Join(", ", cards.Select(id => SiegeBoonCatalog.Get(id).Name)));
                }
            }
        }

        // --- What a player reads and clicks -------------------------------------------------------------------------------

        [Test]
        public void TheNextRank_IsDescribedByItsNumbers()
        {
            SiegeHero hero = Hero("GreyKnight");
            Smite smite = hero.GetComponent<Smite>();
            Write(smite, "damage", 16f);
            Write(smite, "cooldown", 5f);
            Assert.AreEqual("Rank 1: unlocks the ability.", hero.DescribeNext(RMB));
            Assert.AreEqual("Rank 1: unlocks the ultimate. Requires hero level 6.", hero.DescribeNext(F));
            Learn(hero, RMB, 1);
            Assert.AreEqual("Rank 2: damage 16 > 18.4, cooldown 5 s > 4.75 s. Requires hero level 3.", hero.DescribeNext(RMB));
            hero.GrantRanks(2);
            SetLevel(hero, 9);
            // The numbers are the tooltip's: what an enemy takes at this level, not the ability's bare value.
            float grown = 1f + hero.Stats.AbilityDamage;
            Assert.Greater(grown, 1.1f);
            Assert.AreEqual($"Rank 3: damage {SiegeRanks.Value("damage", 18.4f * grown)} > {SiegeRanks.Value("damage", 20.8f * grown)}, cooldown 4.75 s > 4.5 s.", hero.DescribeNext(RMB));
            hero.GrantRanks();
            Assert.AreEqual("Rank 5: the highest rank.", hero.DescribeNext(RMB));

            Assert.AreEqual("snare duration", SiegeRanks.Words("snareSeconds"));
            Assert.AreEqual("bleed damage per second", SiegeRanks.Words("bleedDamagePerSecond"));
            Assert.AreEqual("heal", SiegeRanks.Words("healFraction"));
            Assert.AreEqual("11%", SiegeRanks.Value("healFraction", 0.11f));
            Assert.AreEqual("4", SiegeRanks.Value("bleedDamagePerSecond", 4f));
        }

        // Six slots and seven, on a wide screen and at 4:3, in design pixels.
        static readonly bool[][] bars = { new bool[6], new[] { false, false, false, false, false, false, true } };

        [Test]
        public void ThePiecesOfTheBar_DontOverlap([ValueSource(nameof(bars))] bool[] ultimates, [Values(1920f, 1440f)] float width)
        {
            const float Height = 1080f;
            Rect[] slots = PlayerHud.SlotRects(width, Height, true, ultimates);
            Rect health = PlayerHud.HealthBarRect(width, Height, true, ultimates), xp = PlayerHud.XpRect(width, Height, ultimates);
            Rect badge = PlayerHud.BadgeRect(width, Height, ultimates), points = PlayerHud.PointsRect(width, Height, ultimates), prompt = PlayerHud.FirstPointRect(width, Height);
            float stacks = slots[0].y - 44f; // the lower edge of a passive's stacks; 7 more for the thin bar under them
            var pieces = new Dictionary<string, Rect>
            {
                ["passive's stacks"] = new Rect(width * 0.5f - 200f, stacks - 20f, 400f, 27f),
                ["experience bar"] = Grown(xp, 7f), ["level badge"] = badge, ["points"] = points, ["prompt"] = prompt,
                ["health bar"] = Grown(health, 24f),
            };
            for (int i = 0; i < slots.Length; i++)
            {
                pieces["plus " + i] = PlayerHud.PlusRect(slots[i]);
                if (i > 0) pieces["pips " + i] = PlayerHud.PipRow(slots[i], 5); // the first slot is the basic attack, which has none
                // The key plate at the frame's lower right.
                Vector2 key = slots[i].center + new Vector2(36f, 46f) * 46f / HudArt.SlotRadius;
                pieces["key " + i] = new Rect(key.x - 17f, key.y - 13f, 34f, 26f);
                Rect level = PlayerHud.LockLevelRect(slots[i]);
                Assert.IsTrue(slots[i].Contains(level.min) && slots[i].Contains(level.max));
            }
            string[] names = pieces.Keys.ToArray();
            for (int i = 0; i < names.Length; i++)
            {
                Rect a = pieces[names[i]];
                if (names[i] != "health bar") // wider than what a 4:3 screen has left for it, run or no run
                    Assert.IsTrue(a.xMin >= 0f && a.yMin >= 0f && a.xMax <= width && a.yMax <= Height, $"{names[i]} leaves the screen: {a}");
                for (int j = i + 1; j < names.Length; j++)
                    if (!(names[i] == "experience bar" && names[j] == "level badge") && !(names[i] == "level badge" && names[j] == "health bar")) // it is set into the corner between the two
                        Assert.IsFalse(a.Overlaps(pieces[names[j]]), $"{names[i]} {a} over {names[j]} {pieces[names[j]]}");
            }
            // Above the bottom 230 that the rest of the screen leaves to this bar only the first prompt rises, clear of the pointers.
            Assert.GreaterOrEqual(prompt.y, 785f);

            static Rect Grown(Rect r, float by) => new Rect(r.x - by, r.y - by, r.width + by * 2f, r.height + by * 2f);
        }

        [Test]
        public void ThePlus_IsClickedWhereItIsDrawn()
        {
            SiegeHero hero = Hero("Psyker");
            var hud = hero.GetComponent<PlayerHud>();
            foreach (Vector2 screen in new[] { new Vector2(1920f, 1080f), new Vector2(1440f, 1080f), new Vector2(2560f, 1440f), new Vector2(1280f, 960f) })
            {
                Rect[] slots = PlayerHud.SlotRects(screen.x, screen.y, true, bars[1]);
                var found = new List<int>();
                foreach (Rect slot in slots)
                {
                    if (hud.LearnButtonAt(PlayerHud.PlusRect(slot).center, screen.x, screen.y, out int at)) found.Add(at);
                    Assert.IsFalse(hud.LearnButtonAt(slot.center, screen.x, screen.y, out _), "the icon itself isn't the button");
                }
                CollectionAssert.AreEquivalent(new[] { RMB, Q, E, R }, found, "at level 1");
            }
            Learn(hero, Q, 1);
            foreach (Rect slot in PlayerHud.SlotRects(1920f, 1080f, true, bars[1]))
                Assert.IsFalse(hud.LearnButtonAt(PlayerHud.PlusRect(slot).center, 1920f, 1080f, out _), "no point left");
        }

        // Alt is held to read tooltips in a fight, so unlike Ctrl it must leave every other key to its ability.
        [Test]
        public void Alt_TakesOnlyThePressThatCanSpendAPoint()
        {
            Assert.IsTrue(SiegeHero.SpendsPoint(ctrl: false, alt: true, pressed: true, hasPoint: true, canLearn: true));
            Assert.IsFalse(SiegeHero.SpendsPoint(ctrl: false, alt: true, pressed: true, hasPoint: true, canLearn: false), "at its highest rank, or needing a higher level");
            Assert.IsFalse(SiegeHero.SpendsPoint(ctrl: false, alt: true, pressed: false, hasPoint: true, canLearn: true), "already held down when Alt was pressed");
            Assert.IsFalse(SiegeHero.SpendsPoint(ctrl: false, alt: false, pressed: true, hasPoint: true, canLearn: true), "no modifier");
            Assert.IsTrue(SiegeHero.SpendsPoint(ctrl: true, alt: false, pressed: true, hasPoint: true, canLearn: false), "Ctrl never uses the ability while there is a point");
            Assert.IsFalse(SiegeHero.SpendsPoint(ctrl: true, alt: false, pressed: true, hasPoint: false, canLearn: false), "nothing to spend");
        }

        [Test]
        public void APressThatSpendsAPoint_DoesntUseTheAbility()
        {
            SiegeHero hero = Hero("Psyker");
            Ability bolt = hero.GetComponent<WarpBolt>(), discharge = hero.GetComponent<Discharge>();
            FieldInfo held = typeof(SiegeHero).GetField("heldKeys", Any);
            Assert.IsFalse(discharge.RunKeyTaken("Q"));
            Assert.IsFalse(bolt.RunKeyTaken("LMB"));
            held.SetValue(hero, 1 << Q);
            Assert.IsTrue(discharge.RunKeyTaken("Q"), "until the key is let go of");
            Assert.IsFalse(discharge.RunKeyTaken("E"));
            held.SetValue(hero, typeof(SiegeHero).GetField("BasicBit", Any).GetRawConstantValue());
            Assert.IsTrue(bolt.RunKeyTaken("LMB"), "nor does a click on a plus attack");
            typeof(SiegeHero).GetMethod("ReadLearnKeys", Any).Invoke(hero, null); // nothing is held in a headless run
            Assert.IsFalse(bolt.RunKeyTaken("LMB"));
        }
    }
}
