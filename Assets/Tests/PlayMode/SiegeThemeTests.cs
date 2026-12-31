using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Siege;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Anathema.Tests
{
    // Which creatures the common enemies are, and which enemies belong to no theme. No session needed.
    public class SiegeThemeRuleTests
    {
        static readonly SiegeEnemyKind[] Common = { SiegeEnemyKind.Swarmer, SiegeEnemyKind.Marksman, SiegeEnemyKind.Brute };

        [TestCase(0, SiegeTheme.Choir)]
        [TestCase(1, SiegeTheme.Brood)]
        [TestCase(2, SiegeTheme.Hunt)]
        [TestCase(3, SiegeTheme.Court)]
        [TestCase(4, SiegeTheme.Court)]
        public void EveryGateDestroyed_BringsTheNextTheme(int down, SiegeTheme theme) => Assert.AreEqual(theme, SiegeThemes.After(down));

        [Test]
        public void EveryTheme_HasItsModels_AndEachIsUsed()
        {
            var expected = new Dictionary<SiegeTheme, string[]> // swarmers, marksmen, brutes, elite
            {
                { SiegeTheme.Choir, new[] { "CinderKnives Tollguard", "Rotshot FrostWick", "TollBastion", "KnifeSaint" } },
                { SiegeTheme.Brood, new[] { "Briarling Coalreaver", "Riftbloom", "Undertow", "Tidecrusher BloomRegent" } },
                { SiegeTheme.Hunt, new[] { "Cindermaw Pitweaver", "Spinebile Veilskate", "Goreplough", "Rimehart Ashfang Broodspire" } },
                { SiegeTheme.Court, new[] { "KnifeSaint Ashfang TollBastion", "Rotwarden WinterOracle NightSail BileCrown", "Tidecrusher Broodspire", "BloomRegent" } },
            };
            Assert.AreEqual(4, SiegeThemes.All.Select(SiegeThemes.Name).Distinct().Count());
            foreach (SiegeTheme theme in SiegeThemes.All)
                for (int row = 0; row < 4; row++)
                {
                    SiegeEnemyKind kind = Common[Mathf.Min(row, 2)];
                    string[] models = expected[theme][row].Split(' ');
                    CollectionAssert.AreEqual(models, SiegeThemes.ModelsOf(theme, kind, row == 3));
                    // Every model gets its share, also when a kind only comes once in so many enemies.
                    foreach (int every in Enumerable.Range(1, 12))
                    {
                        var came = Enumerable.Range(1, 600).Select(n => SiegeThemes.ModelOf(theme, kind, row == 3, n * every)).ToList();
                        CollectionAssert.AreEquivalent(models, came.Distinct());
                        foreach (string model in models)
                            Assert.Greater(came.Count(m => m == model), 600 / models.Length / 2, $"{model}, one in {every}");
                    }
                    foreach (string model in models)
                    {
                        foreach (SiegeEnemyKind boss in System.Enum.GetValues(typeof(SiegeEnemyKind)))
                            if (SiegeBosses.TryLook(boss, out SiegeThemes.Look worn, out _)) Assert.AreNotEqual(worn.Model, model, "a boss's");
                        string name = SiegeThemes.NameOf(model);
                        Assert.IsTrue(name.Length > 0 && !name.Skip(1).Zip(name, (c, before) => char.IsUpper(c) && before != ' ').Any(run => run), $"'{name}' is not for players");
                    }
                }
        }

        [Test]
        public void Bosses_Wardens_AndTheEnemiesOfEvents_BelongToNoTheme()
        {
            foreach (SiegeEnemyKind kind in System.Enum.GetValues(typeof(SiegeEnemyKind)))
                foreach (SiegeTheme theme in SiegeThemes.All)
                    Assert.AreEqual(!Common.Contains(kind), SiegeThemes.ModelOf(theme, kind, false, 7) == null, kind.ToString());
        }

        [Test]
        public void AnArrival_ArrivesAsItWasSent()
        {
            foreach (SiegeTheme theme in SiegeThemes.All)
                foreach (bool elite in new[] { false, true })
                {
                    var sent = new SiegeSnapshot.Arrival { Id = 1200345, Kind = SiegeEnemyKind.Marksman, Elite = elite, Theme = theme, Position = new Vector3(-41.3f, 0f, 12.8f), Health = 97.5f };
                    using var w = new FastBufferWriter(64, Allocator.Temp);
                    sent.Write(w);
                    using var r = new FastBufferReader(w, Allocator.Temp);
                    Assert.AreEqual(sent, SiegeSnapshot.Arrival.Read(r));
                    Assert.AreEqual(w.Length, r.Position, "bytes left over");
                }
        }
    }

    // Themes in a run played alone.
    public class SiegeThemeTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        NetGame game;
        NetworkManager manager;

        object Field(string name) => typeof(NetGame).GetField(name, Any).GetValue(game);
        void SetField(string name, object value) => typeof(NetGame).GetField(name, Any).SetValue(game, value);
        void Call(string name, params object[] args) => typeof(NetGame).GetMethod(name, Any).Invoke(game, args);
        string Phase => Field("phase").ToString();
        static void SetSiege(string property, object value) => typeof(SiegeGame).GetProperty(property, Any).SetValue(Run, value);
        static SiegeGame Run => SiegeGame.Current;
        static List<SiegeSpawn> Queue => (List<SiegeSpawn>)typeof(SiegeGame).GetField("queue", Any).GetValue(Run);
        static void Break(int lane) => Run.Gates[lane].Health.Strike(Hit.Direct(1000000f), NetPlayer.Local.gameObject, null, true);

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

            Call("StartSolo");
            Assert.AreEqual("Lobby", Phase, (string)Field("notice"));
            Call("SetMyCharacter", System.Array.FindIndex(CharacterSelectView.Roster, c => c.prefabPath.EndsWith("_Vael")));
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
            NetPlayer.Local.Health.Invulnerable = true;

            SetSiege("Wave", SiegeTuning.BossEvery + 1); // an ordinary one that uses every lane
            SetSiege("BreachMask", SiegeTuning.OpenGates(SiegeTuning.BossEvery + 1));
            SetSiege("StageEnds", 0f);
            for (int i = 0; i < 5 && Run.Stage != SiegeStage.Wave; i++) yield return null;
            Assert.AreEqual(SiegeStage.Wave, Run.Stage);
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
            SceneManager.SetActiveScene(SceneManager.CreateScene("After themes " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(last);
        }

        // The next pack, on the field at once.
        IEnumerator NextPack(List<SiegeEnemy> came)
        {
            var before = new HashSet<SiegeEnemy>(SiegeEnemy.All);
            typeof(SiegeGame).GetField("nextSpawn", Any).SetValue(Run, 0f);
            yield return null;
            came.Clear();
            came.AddRange(SiegeEnemy.All.Where(e => !before.Contains(e)));
            Assert.IsNotEmpty(came);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator EachFallenGate_ChangesWhoComesNext_AndNobodyOnTheField()
        {
            var banners = new List<string>();
            void Note(string title, string line) => banners.Add(title);
            SiegeGame.Announced += Note;
            try
            {
                var all = new List<SiegeEnemy>();
                var was = new Dictionary<SiegeEnemy, (SiegeTheme, string, string)>();
                var came = new List<SiegeEnemy>();
                for (int down = 0; down <= SiegeMap.Lanes; down++)
                {
                    if (down > 0)
                    {
                        banners.Clear();
                        if (down == SiegeMap.Lanes) Queue.Add(new SiegeSpawn { Kind = SiegeEnemyKind.Brute, Elite = true }); // called out by the last gate's fall
                        var before = new HashSet<SiegeEnemy>(SiegeEnemy.All);
                        Break(down - 1);
                        Assert.AreEqual(down, Run.GatesDown);
                        CollectionAssert.Contains(banners, (down == SiegeMap.Lanes ? "ALL LANES" : SiegeMap.LaneName(down - 1)) + " CLOSED: " + SiegeThemes.Name(SiegeThemes.After(down)).ToUpperInvariant() + " ATTACKS");
                        SiegeEnemy warden = SiegeEnemy.All.Single(e => !before.Contains(e) && e.Kind == SiegeEnemyKind.GateWarden);
                        Assert.IsNull(warden.Model);
                        if (down == SiegeMap.Lanes) Assert.AreEqual("BloomRegent", SiegeEnemy.All.Single(e => !before.Contains(e) && e.Elite).Model);
                    }
                    SiegeTheme theme = SiegeThemes.After(down);
                    if (down < SiegeMap.Lanes) yield return NextPack(came);
                    else came.Clear(); // no gate is left for a pack
                    // What a boss calls in comes this way.
                    came.Add(Run.SpawnEnemy(SiegeEnemyKind.Swarmer, false, new Vector3(9f, 0f, 9f)));
                    foreach (SiegeEnemy e in came)
                    {
                        Assert.AreEqual(theme, e.Theme);
                        CollectionAssert.Contains(SiegeThemes.ModelsOf(theme, e.Kind, e.Elite), e.Model);
                        Assert.AreEqual((e.Elite ? "Hunted " : "") + SiegeThemes.NameOf(e.Model), e.DisplayName);
                        was[e] = (e.Theme, e.Model, e.DisplayName);
                        all.Add(e);
                    }
                    foreach (SiegeEnemy e in all)
                        if (e != null) Assert.AreEqual(was[e], (e.Theme, e.Model, e.DisplayName), "it changed on the field");
                }
                Assert.Greater(all.Count(e => e != null && e.Theme == SiegeTheme.Choir), 0, "nobody was left to see whether they change");

                // Rebuilt gates don't bring the first theme back.
                SetSiege("FallenMask", 0);
                Assert.AreEqual(SiegeTheme.Court, Run.SpawnEnemy(SiegeEnemyKind.Brute, false, new Vector3(-9f, 0f, 9f)).Theme);
            }
            finally { SiegeGame.Announced -= Note; }
        }

        // Later waves bring more swarmers, each of them weaker. That has to hold for every theme, or its hordes would hit much harder.
        [UnityTest, Timeout(120000)]
        public IEnumerator ASwarmersBlow_GetsLighterAsTheHordesGrow_InEveryTheme([ValueSource(typeof(SiegeThemes), nameof(SiegeThemes.All))] SiegeTheme theme)
        {
            var blows = new List<float>();
            foreach (int wave in new[] { 1, SiegeTuning.WaveCount - 1 })
            {
                foreach (SiegeEnemy e in SiegeEnemy.All.ToArray()) Object.DestroyImmediate(e.gameObject);
                Queue.Clear();
                SetSiege("Wave", wave);
                SetSiege("GatesDown", (int)theme);
                SiegeEnemy swarmer = Run.SpawnEnemy(SiegeEnemyKind.Swarmer, false, NetPlayer.Local.transform.position + Vector3.back * 1.5f, 1000f);
                Assert.AreEqual(theme, swarmer.Theme);
                for (float end = Time.time + 6f; !swarmer.Attacking && Time.time < end;) yield return null;
                Assert.IsTrue(swarmer.Attacking, "it never struck");
                blows.Add(((SiegeAttack)typeof(SiegeEnemy).GetField("attack", Any).GetValue(swarmer)).Damage);
            }
            float weaker = SiegeTuning.SwarmerStrength(SiegeTuning.WaveCount - 1);
            Assert.Less(weaker, 0.7f);
            Assert.AreEqual(weaker, blows[1] / blows[0], 0.001f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ATheme_ChangesNeitherWidthNorPay()
        {
            int id = 900000;
            foreach (SiegeEnemyKind kind in new[] { SiegeEnemyKind.Swarmer, SiegeEnemyKind.Marksman, SiegeEnemyKind.Brute })
                foreach (bool elite in new[] { false, true })
                {
                    var seen = new HashSet<string>();
                    foreach (SiegeTheme theme in SiegeThemes.All)
                        for (int i = 0; i < SiegeThemes.ModelsOf(theme, kind, elite).Count; i++)
                        {
                            SiegeEnemy e = SiegeEnemy.Create(++id, kind, elite, new Vector3(8f, 0f, 8f), 250f, true, theme);
                            var body = e.GetComponent<CapsuleCollider>();
                            seen.Add($"{e.Radius} {body.radius} {body.height} {body.center} {e.BarHeight} {e.Weight} {e.Health.Max} {e.Health.CrowdControlScale} "
                                     + $"{SiegeRewards.Gold(e.Kind, e.Elite, 6, 1)} {Run.DamageScaleOf(e)}");
                            Object.DestroyImmediate(e.gameObject);
                        }
                    Assert.AreEqual(1, seen.Count, $"{kind}, elite {elite}: " + string.Join(" | ", seen));
                }
            yield return null;
        }

        // As the players meet them: with what the fallen gates add, and in the feet of whoever really walks.
        [UnityTest, Timeout(120000)]
        public IEnumerator EachTheme_HasItsOwnHealthAndSpeed()
        {
            float[] health = { 11f, 14f, 8f, 12f }, speed = { 4.3f, 3.7f, 5.3f, 4.3f };
            foreach (SiegeTheme theme in SiegeThemes.All)
            {
                Assert.AreEqual(speed[(int)theme], SiegeTuning.SpeedOf(SiegeEnemyKind.Swarmer, theme), 0.001f);
                Assert.AreEqual(health[(int)theme], SiegeTuning.HealthOf(SiegeEnemyKind.Swarmer, 1, 1, theme), 0.001f);
                foreach (SiegeEnemyKind kind in new[] { SiegeEnemyKind.BossBreaker, SiegeEnemyKind.GateWarden, SiegeEnemyKind.Giant, SiegeEnemyKind.Straggler })
                {
                    Assert.AreEqual(SiegeTuning.SpeedOf(kind), SiegeTuning.SpeedOf(kind, theme), "belongs to no theme");
                    Assert.AreEqual(SiegeTuning.HealthOf(kind, 3, 1), SiegeTuning.HealthOf(kind, 3, 1, theme), "belongs to no theme");
                }
            }
            for (int down = 0; down <= SiegeMap.Lanes; down++)
            {
                if (down > 0) Break(down - 1);
                SiegeEnemy e = Run.SpawnEnemy(SiegeEnemyKind.Swarmer, false, new Vector3(9f, 0f, 9f));
                Assert.AreEqual(SiegeTuning.HealthOf(e.Kind, Run.Wave, 1) * health[down] / 11f * SiegeGateTuning.EnemyScale(down), e.Health.Max, 0.01f);
                Vector3 from = e.transform.position;
                e.Walk(-from.normalized);
                float went = (e.transform.position - from).magnitude;
                if (Time.deltaTime > 0f) Assert.AreEqual(speed[down] * Time.deltaTime, went, 0.02f * speed[down] * Time.deltaTime + 0.0005f, SiegeThemes.Name(e.Theme));
                Object.DestroyImmediate(e.gameObject);
            }
            yield return null;
        }

        // --- An attack of several marks (SiegePatternBrain) ---------------------------------------------------------------------

        // One attack: a blow of its own, two marks beside it that strike well after that, and something to do later still. Then
        // it only stands there.
        sealed class Pattern : SiegePatternBrain
        {
            public const float Blow = 0.3f, Filled = 0.7f, Later = 0.8f, Size = 1.37f; // a size of its own, to tell its marks from everybody else's
            public int Began, Struck, Acted;
            public System.Action OnStrike;

            protected override void Think()
            {
                if (Began > 0 || !Me.Ready) return;
                Began++;
                Me.Begin(new SiegeAttack { Spec = CircleAt(At, Size, Blow), Recovery = 0f });
                Lay();
                Lay();
                After(Later, () =>
                {
                    Acted++;
                    Lay();
                });
            }

            void Lay() => Extra(new SiegeAttack
            {
                Spec = CircleAt(At, Size, Filled),
                Struck = () =>
                {
                    Struck++;
                    OnStrike?.Invoke();
                },
            });

            // Its owner falls in the middle of what it is doing.
            public void FallThenGoOn() => After(0f, () =>
            {
                Me.Health.TakeDamage(1000000f, null, true);
                Lay();
                After(0f, () => Acted++);
            });

            public static int Marks => Object.FindObjectsByType<SiegeHazard>().Count(h => Mathf.Approximately(h.Spec.Length, Size));
        }

        static SiegeEnemy Patterned(out Pattern brain)
        {
            SiegeEnemy e = Run.SpawnEnemy(SiegeEnemyKind.Brute, false, new Vector3(9f, 0f, 9f));
            brain = new Pattern();
            typeof(SiegeEnemy).GetProperty("Brain", Any).SetValue(e, brain);
            brain.Attach(e);
            return e;
        }

        static IEnumerator For(float seconds)
        {
            for (float end = Time.time + seconds; Time.time < end;) yield return null;
        }

        public enum Cut { Nothing, Stun, Silence, Panic, Shove, Death, CalledOff, RunOver }

        // Stopped while its own blow winds up, and once that has struck and only the rest is still to come. The stun and its like
        // are over long before the rest is due.
        [UnityTest, Timeout(120000)]
        public IEnumerator WhatStopsAnEnemy_EndsItsOtherMarks_AndWhatItWasStillToDo([Values] Cut cut, [Values] bool betweenBlows)
        {
            SiegeEnemy e = Patterned(out Pattern brain);
            for (int i = 0; i < 5 && brain.Began == 0; i++) yield return null;
            Assert.AreEqual(1, brain.Began);
            Assert.AreEqual(3, Pattern.Marks);
            yield return For(betweenBlows ? Pattern.Blow + 0.1f : 0.1f);
            Assert.AreEqual(!betweenBlows, e.Attacking);
            Assert.AreEqual(betweenBlows ? 2 : 3, Pattern.Marks);

            switch (cut)
            {
                case Cut.Stun: Stunned.Apply(e.gameObject, 0.1f); break;
                case Cut.Silence: Silenced.Apply(e.gameObject, 0.1f); break;
                case Cut.Panic: Panicked.Apply(e.gameObject, NetPlayer.Local.gameObject, 0.1f); break;
                case Cut.Shove: Knockback.Apply(e.gameObject, Vector3.forward, 0.5f, 0.1f); break;
                case Cut.Death: e.Health.TakeDamage(1000000f, null, true); break;
                case Cut.CalledOff: e.CallOff(); break;
                case Cut.RunOver: typeof(SiegeGame).GetMethod("Finish", Any).Invoke(Run, new object[] { false }); break;
            }
            yield return null;
            yield return null;
            if (cut != Cut.Nothing) Assert.AreEqual(0, Pattern.Marks, "still marked");

            yield return For(Pattern.Later * 2f + 0.3f);
            Assert.AreEqual(cut == Cut.Nothing ? 3 : 0, brain.Struck, "marks that struck"); // the two, and the one it laid later
            Assert.AreEqual(cut == Cut.Nothing ? 1 : 0, brain.Acted, "what it was to do later");
            Assert.AreEqual(0, Pattern.Marks);
        }

        // Turned back on its owner, a mark can kill it while the others are due in the same frame, or while it is laying more.
        [UnityTest, Timeout(120000)]
        public IEnumerator AnEnemyThatFalls_DoesNothingMore_NotEvenInTheSameFrame()
        {
            SiegeEnemy e = Patterned(out Pattern brain);
            brain.OnStrike = () => e.Health.TakeDamage(1000000f, null, true);
            yield return For(Pattern.Later * 2f + 0.3f);
            Assert.AreEqual(1, brain.Began);
            Assert.AreEqual(1, brain.Struck, "the other one struck after its death");
            Assert.AreEqual(0, brain.Acted);
            Assert.AreEqual(0, Pattern.Marks);

            Patterned(out brain);
            for (int i = 0; i < 5 && brain.Began == 0; i++) yield return null;
            brain.FallThenGoOn();
            yield return For(Pattern.Later + 0.3f);
            Assert.AreEqual(0, brain.Struck);
            Assert.AreEqual(0, brain.Acted);
            Assert.AreEqual(0, Pattern.Marks);
        }

        // The banner is one line, as wide as the screen. The narrowest the game is played on is 4:3.
        [UnityTest, Timeout(120000)]
        public IEnumerator TheBanners_FitTheScreen()
        {
            for (int i = 0; i < 5 && Field("label") == null; i++) yield return null; // made when the interface is first drawn
            MethodInfo style = typeof(NetGame).GetMethod("SiegeStyle", Any);
            if (Field("label") == null) SetField("label", new GUIStyle()); // no window: the same font at the same size
            var banners = new List<(string title, string line)>();
            void Note(string title, string line) => banners.Add((title, line));
            SiegeGame.Announced += Note;
            try { for (int lane = 0; lane < SiegeMap.Lanes; lane++) Break(lane); }
            finally { SiegeGame.Announced -= Note; }
            Assert.AreEqual(SiegeMap.Lanes, banners.Count(b => b.title.Contains(" CLOSED: ")));
            foreach ((string title, string line) in banners)
            {
                float top = Width(title, 46, true), below = Width(line, 22, false);
                Debug.Log($"[report] {top:0} {title} / {below:0} {line}");
                Assert.Greater(top, 0f);
                Assert.Less(top, 1400f, title);
                Assert.Less(below, 1400f, line);
            }

            float Width(string text, int size, bool bold) =>
                ((GUIStyle)style.Invoke(game, new object[] { size, TextAnchor.MiddleCenter, bold, false })).CalcSize(new GUIContent(text)).x;
        }
    }
}
