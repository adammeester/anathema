using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Anathema.Abilities;
using Anathema.Abilities.Bullgryn;
using Anathema.Abilities.GreyKnightInterceptor;
using Anathema.Abilities.Hospitaller;
using Anathema.Abilities.OrkNob;
using Anathema.Abilities.Psyker;
using Anathema.Abilities.SanguinaryGuard;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Player;
using Anathema.Siege;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Info = Anathema.Net.CharacterSelectView.AbilityInfo;
using Object = UnityEngine.Object;

namespace Anathema.Tests
{
    // That what the ability tooltip prints during a Siege run is what happens: the damage an enemy without armour takes, the
    // health a heal restores, what a shield soaks up and how long the wait is. In a hosted solo run; a second machine isn't covered.
    public class TooltipHitTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        static readonly Vector3 Spot = new Vector3(0f, 0.1f, -8f), Ahead = Vector3.back;

        NetGame game;
        Func<float> luck;
        Func<bool> exKey;
        static FieldInfo ExKey => typeof(Ability).GetField("exKey", Any);

        static string[] Champions => Array.ConvertAll(CharacterSelectView.Roster, CharacterSelectView.KeyOf);

        object Field(string name) => typeof(NetGame).GetField(name, Any).GetValue(game);
        void SetField(string name, object value) => typeof(NetGame).GetField(name, Any).SetValue(game, value);
        void Call(string name, params object[] args) => typeof(NetGame).GetMethod(name, Any).Invoke(game, args);
        string Phase => Field("phase").ToString();

        static GameObject Me => NetPlayer.Local.gameObject;
        static SiegeHero Hero => Me.GetComponent<SiegeHero>();

        [SetUp]
        public void SetUp()
        {
            SiegeProfile.Prefix = SiegeDifficultyRuleTests.TestPrefix; // the player's own progress is never touched
            SiegeProfile.Clear();
            FieldInfo dice = typeof(SiegeHero).GetField("luck", Any);
            luck = (Func<float>)dice.GetValue(null);
            dice.SetValue(null, (Func<float>)(() => 1f)); // no critical hits: the tooltip leaves them out
            exKey = (Func<bool>)ExKey.GetValue(null);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            typeof(SiegeHero).GetField("luck", Any).SetValue(null, luck);
            ExKey.SetValue(null, exKey);
            Time.captureDeltaTime = 0f;
            SiegeProfile.Clear();
            SiegeProfile.Prefix = SiegeProfile.RealPrefix;
            if (game == null) yield break;
            game.GetComponent<NetworkManager>().Shutdown();
            yield return null;
            yield return null;
            if (game != null) Object.Destroy(game.gameObject);
            game = null;
            Scene last = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("After tooltips " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(last);
        }

        // Into a solo run whose first countdown never ends: only the test's own enemies.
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
            Time.captureDeltaTime = 0.02f;
            LogAssert.ignoreFailingMessages = true; // SiegeRunTests watches every champion for errors
        }

        // How far along the hero is: at rank 1 with nothing, at the top rank with nothing else, and with a level, equipment, the
        // card that raises all ability damage and one of each of the champion's own cards.
        public enum Growth { FirstRank, TopRank, Everything }

        static void Grow(Growth growth, string champion)
        {
            Hero.GrantRanks(growth == Growth.FirstRank ? 1 : SiegeRanks.MaxRank);
            if (growth != Growth.Everything) return;
            int xp = 0;
            for (int i = 1; i < 11; i++) xp += SiegeLevels.Cost(i);
            Hero.Award(0f, xp - Hero.Xp);
            foreach (int id in new[] { SiegeItemCatalog.TempestBlade, SiegeItemCatalog.BoneKingsCrown, SiegeItemCatalog.RingOfCommand })
                Hero.Items.Put(Array.IndexOf(SiegeInventory.Places, SiegeItemCatalog.Get(id).Slot), id);
            Hero.Changed();
            var boons = Me.GetComponent<SiegeBoons>();
            boons.Take(SiegeBoonCatalog.GlassOath);
            foreach (SiegeBoon card in SiegeBoonCatalog.All.Where(b => b.Champion == champion)) boons.Take(card.Id);
            Assert.Greater(Hero.Stats.AbilityDamage, 0.1f);
            Assert.Greater(Hero.Stats.AttackDamage, 0.1f);
        }

        // Aim is the mouse seen through the camera, which means nothing in a headless run: hold it straight ahead.
        static void Stand(float reach = 1.8f)
        {
            var aim = Me.GetComponent<MouseAim>();
            aim.enabled = false;
            var controller = Me.GetComponent<CharacterController>();
            controller.enabled = false;
            Me.transform.SetPositionAndRotation(Spot, Quaternion.LookRotation(Ahead));
            controller.enabled = true;
            typeof(MouseAim).GetProperty("AimDirection").SetValue(aim, Ahead);
            typeof(MouseAim).GetProperty("AimPoint").SetValue(aim, Spot + Ahead * reach);
            Physics.SyncTransforms();
        }

        static SiegeEnemy Dummy(Vector3 at, SiegeEnemyKind kind = SiegeEnemyKind.Swarmer)
        {
            SiegeEnemy e = SiegeGame.Current.SpawnEnemy(kind, false, at);
            e.enabled = false;
            foreach (MonoBehaviour brain in e.GetComponents<MonoBehaviour>())
                if (brain.GetType().Name.EndsWith("Brain")) brain.enabled = false;
            e.Health.SetRunMaxHealth(1000000f);
            return e;
        }

        static void ClearEnemies()
        {
            foreach (SiegeEnemy e in SiegeEnemy.All.ToArray())
                if (e != null) Object.DestroyImmediate(e.gameObject);
            SiegeEnemy.All.Clear();
        }

        static IEnumerator Wait(float seconds)
        {
            for (float until = Time.time + seconds; Time.time < until;)
            {
                // Faith builds with every burn and raises the next hit: a bonus for a while, which the tooltip leaves out.
                if (Me.TryGetComponent(out Faith faith)) typeof(Faith).GetField("stacks", Any).SetValue(faith, 0);
                yield return null;
            }
        }

        static string Shown(float value) => value.ToString("0.#", CultureInfo.InvariantCulture);

        // What the HUD's tooltip says at the moment, without the colours.
        static string Tooltip(Ability ability, bool ex)
        {
            PlayerHud.AbilityTip tip = Me.GetComponent<PlayerHud>().TipFor(ability, ex);
            return Regex.Replace(tip.Stats, "</?color[^>]*>", "");
        }

        // Whatever isn't damage per second or a range of two values: those have no one hit to compare with.
        static readonly Regex perHit = new Regex(@"(?:Damage|Riposte|Detonation|rounds of|slugs x|Fire|Enemy) (\d+(?:\.\d+)?)(?![\d.]|/s|-\d| vs|% )");

        static bool Prime(Ability ability)
        {
            if (ability is Chainsword) { Me.GetComponent<Vitae>().Add(1000f); return true; }
            if (ability is BigChoppa choppa) { choppa.FillCharge(); return true; }
            if (ability is HalberdSweep sweep) { sweep.Empower(5f); return true; }
            return false;
        }

        // One use in the middle of a ring of enemies, with more of them further along the aim. Notes every hit it deals.
        static IEnumerator Use(Ability ability, bool ex, List<float> hits)
        {
            ClearEnemies();
            Me.GetComponent<Health>().ResetHealth();
            Me.GetComponent<Energy>().Gain(1000f);
            Stand();
            // The Shoota's slugs fly at 1.7 m, over the head of a swarmer.
            SiegeEnemyKind near = ability is KustomShoota ? SiegeEnemyKind.Marksman : SiegeEnemyKind.Swarmer;
            for (int i = 0; i < 6; i++) Dummy(Spot + Quaternion.Euler(0f, i * 60f, 0f) * Ahead * 1.8f, near);
            foreach (float far in new[] { 4.5f, 7f }) Dummy(Spot + Ahead * far, SiegeEnemyKind.Brute);
            if (ability is Discharge) foreach (SiegeEnemy e in SiegeEnemy.All) Charged.Apply(e.gameObject);
            Physics.SyncTransforms();
            void Note(Health victim, float dealt, GameObject source) { if (source == Me && victim.TryGetComponent(out SiegeEnemy _)) hits.Add(dealt); }
            Health.DamageResolved += Note;
            Ability used = ex && ability.ExSibling != null ? ability.ExSibling : ability;
            ExKey.SetValue(null, (Func<bool>)(() => ex));
            try
            {
                if (used is Counter && !ex) used.GetType().GetMethod("OnCounterSuccess", Any).Invoke(used, new object[] { SiegeEnemy.All[0].gameObject });
                else used.ReplayActivate(ex);
                yield return Wait(3f);
                if (used is Waaagh) // which makes every second swing a free Krump; the charge would make one of its own
                    for (int i = 0; i < 2; i++)
                    {
                        typeof(BigChoppa).GetField("charge", Any).SetValue(Me.GetComponent<BigChoppa>(), 0f);
                        Me.GetComponent<BigChoppa>().ReplayActivate();
                        yield return Wait(1f);
                    }
                if (used is LivingWall) // and the shove
                {
                    used.ReplayActivate();
                    yield return Wait(1f);
                }
            }
            finally { Health.DamageResolved -= Note; }
            ExKey.SetValue(null, (Func<bool>)(() => false));
            used.ReplayCancel();
            yield return Wait(1f);
            if (Me.TryGetComponent(out Vitae vitae)) typeof(Vitae).GetProperty("Current").SetValue(vitae, 0f);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheDamageItPrints_IsWhatAHitDeals([ValueSource(nameof(Champions))] string champion, [Values] Growth growth)
        {
            yield return StartRun(champion);
            Grow(growth, champion);
            var report = new List<string>();
            var problems = new List<string>();
            int proven = 0;
            foreach (Ability ability in Me.GetComponents<Ability>())
                foreach (bool ex in new[] { false, true })
                {
                    if (!ability.ShownOnBar || ex && ability.ExSibling == null && ability.ExCost <= 0f) continue;
                    string stats = Tooltip(ability, ex);
                    float[] printed = perHit.Matches(stats).Cast<Match>().Select(m => float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).ToArray();
                    var hits = new List<float>();
                    yield return Use(ability, ex, hits);
                    // The empowered form of an attack has a number of its own.
                    bool primed = !ex && Prime(ability);
                    if (primed) yield return Use(ability, ex, hits);
                    string name = $"{champion} {ability.KeyLabel}{(ex ? " EX" : "")}";
                    float[] seen = printed.Where(p => hits.Any(h => Mathf.Abs(h - p) <= 0.051f)).ToArray();
                    if (seen.Length > 0) proven++;
                    report.Add($"{name}: printed {string.Join(", ", printed.Select(Shown))}; dealt {string.Join(", ", hits.Select(Shown).Distinct())}");
                    if ((primed ? seen.Length < printed.Length : printed.Length > 0 && seen.Length == 0)) problems.Add(report.Last() + "   " + stats.Replace("\n", " // "));
                }
            Debug.Log("[report] " + growth + "\n" + string.Join("\n", report));
            Assert.IsEmpty(problems, string.Join("\n", problems));
            Assert.GreaterOrEqual(proven, 3);
        }

        // --- Healing, shields and cooldowns ---------------------------------------------------------------------------------------

        static readonly Regex heal = new Regex(@"(?:Heal|Heals|heal) (\d+(?:\.\d+)?)(?![\d.]|%)(/s)?"), shield = new Regex(@"(?:Absorbs|Shield) (\d+(?:\.\d+)?)"),
            wait = new Regex(@"(?:Cooldown|Every) (\d+(?:\.\d+)?)s");

        static float First(Regex number, string text) => float.Parse(number.Match(text).Groups[1].Value, CultureInfo.InvariantCulture);

        // Those a hero can give itself.
        [UnityTest, Timeout(300000)]
        public IEnumerator TheHealingItPrints_IsWhatAHealRestores([Values("Hospitaller", "Sorcerer", "PlagueSurgeon", "OrkNob")] string champion, [Values] Growth growth)
        {
            yield return StartRun(champion);
            Grow(growth, champion);
            Health me = Me.GetComponent<Health>();
            int proven = 0;
            foreach (Ability ability in Me.GetComponents<Ability>())
            {
                Match printed = heal.Match(Tooltip(ability, false));
                if (!ability.ShownOnBar || !printed.Success || ability is Abilities.PlagueSurgeon.PestilentFly) continue; // a fly never tends its own master
                ClearEnemies();
                Stand(0.1f);
                SiegeEnemy enemy = Dummy(Spot + Ahead * 1.8f);
                var healed = new List<float>();
                void Note(Health who, float asked, float restored, GameObject healer) { if (who == me && healer == Me) healed.Add(asked); }
                Health.HealResolved += Note;
                me.ResetHealth();
                me.ApplyDamageLocal(me.Max * 0.5f, null);
                if (ability is BigChoppa choppa)
                {
                    choppa.FillCharge();
                    ability.ReplayActivate(); // marks the enemy, and the next swing heals
                    yield return Wait(1f);
                }
                if (ability is Counter) ability.GetType().GetMethod("OnCounterSuccess", Any).Invoke(ability, new object[] { enemy.gameObject });
                else ability.ReplayActivate();
                yield return Wait(2f);
                Health.HealResolved -= Note;
                ability.ReplayCancel();
                yield return Wait(4f);
                float expected = First(heal, Tooltip(ability, false)) * (printed.Groups[2].Success ? 0.5f : 1f); // a cloud heals twice a second
                Assert.IsTrue(healed.Any(h => Mathf.Abs(h - expected) <= 0.051f), $"{ability.GetType().Name}: printed {printed.Value}, restored {string.Join(", ", healed.Select(Shown))}");
                proven++;
            }
            Assert.GreaterOrEqual(proven, 1);
            Debug.Log($"[report] {champion}, {growth}: {proven} heals");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheShieldItPrints_IsWhatItSoaksUp([Values("Psyker", "PlagueSurgeon")] string champion, [Values] Growth growth)
        {
            yield return StartRun(champion);
            Grow(growth, champion);
            Ability ability = champion == "Psyker" ? Me.GetComponent<PsychicBarrier>() : (Ability)Me.GetComponent<Abilities.PlagueSurgeon.WardOfPlague>();
            Health me = Me.GetComponent<Health>();
            Stand();
            Me.GetComponent<Energy>().Gain(1000f);
            me.SetRunMaxHealth(100000f);
            me.ResetHealth();
            ability.ReplayActivate();
            yield return Wait(1.5f); // the ward has a wind-up
            me.DamageScale = null; // armour works on what is left for the shield and the health alike
            float before = me.Current;
            me.TakeDamage(1000f, null);
            Assert.AreEqual(First(shield, Tooltip(ability, false)), 1000f - (before - me.Current), 0.1f);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheCooldownItPrints_IsTheWait([ValueSource(nameof(Champions))] string champion, [Values] Growth growth)
        {
            yield return StartRun(champion);
            Grow(growth, champion);
            Stand();
            Me.GetComponent<Health>().ResetHealth();
            yield return Wait(0.1f);
            int proven = 0;
            foreach (Ability ability in Me.GetComponents<Ability>())
            {
                string stats = Tooltip(ability, false);
                if (!ability.ShownOnBar || !wait.IsMatch(stats)) continue;
                typeof(Ability).GetMethod("StartCooldown", Any).Invoke(ability, null);
                float left = (float)typeof(Ability).GetField("nextUseTime", Any).GetValue(ability) - Time.time;
                Assert.AreEqual(First(wait, stats), left, 0.0051f, ability.GetType().Name + ": " + stats);
                proven++;
            }
            Assert.GreaterOrEqual(proven, 3);
        }
    }
}
