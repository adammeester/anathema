using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Anathema.Abilities;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Player;
using Anathema.Siege;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Anathema.Tests
{
    // A breakable gate as a thing to attack: when attacks find it, what they do to it, what a joined client may ask of the server,
    // and that every champion can break it from the lane. Which gates are open when is SiegeGateTests' business.
    public class SiegeGateObjectTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        const int OpenWave = SiegeTuning.BossEvery + 1; // every lane is in use, and no boss leads it
        const float Tough = 100000f;

        NetGame game;
        NetworkManager manager;
        Transform holder;

        object Field(string name) => typeof(NetGame).GetField(name, Any).GetValue(game);
        void SetField(string name, object value) => typeof(NetGame).GetField(name, Any).SetValue(game, value);
        void Call(string name, params object[] args) => typeof(NetGame).GetMethod(name, Any).Invoke(game, args);
        string Phase => Field("phase").ToString();
        static void SetSiege(string property, object value) => typeof(SiegeGame).GetProperty(property, Any).SetValue(SiegeGame.Current, value);
        static SiegeGame Run => SiegeGame.Current;
        static GameObject Me => NetPlayer.Local.gameObject;
        static string[] Champions => Array.ConvertAll(CharacterSelectView.Roster, c => c.prefabPath.Substring(c.prefabPath.LastIndexOf('_') + 1));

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
            Time.captureDeltaTime = 0f;
            if (holder != null) Object.Destroy(holder.gameObject);
            SiegeProfile.Clear();
            SiegeProfile.Prefix = SiegeProfile.RealPrefix;
            if (manager != null) manager.Shutdown();
            yield return null;
            yield return null;
            if (game != null) Object.Destroy(game.gameObject);
            Scene last = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("After gate objects " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(last);
        }

        // Into the countdown before the first wave of a run played alone, which then never ends.
        IEnumerator StartRun(string champion = "Psyker")
        {
            Call("StartSolo");
            Assert.AreEqual("Lobby", Phase, (string)Field("notice"));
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
            SetSiege("StageEnds", float.MaxValue);
            SiegeHero.Of(Me).GrantRanks(1); // every ability known
            holder = new GameObject("Test Gates").transform;
        }

        // The start of a wave that comes through all three gates, with its enemies still to come.
        static IEnumerator IntoAnOpenWave()
        {
            SetSiege("Wave", OpenWave);
            SetSiege("BreachMask", SiegeTuning.OpenGates(OpenWave));
            SetSiege("Stage", SiegeStage.Warmup);
            SetSiege("StageEnds", 0f);
            for (int i = 0; i < 10 && Run.GateState(0) != SiegeGateState.Open; i++) yield return null;
            yield return null;
            foreach (SiegeGate gate in Run.Gates) Assert.AreEqual(SiegeGateState.Open, gate.State);
        }

        // A gate of the test's own, which the run leaves alone, where the run's own one is.
        SiegeGate Gate(int lane, bool simulated = true, float health = Tough, SiegeGateState state = SiegeGateState.Open)
        {
            SiegeGate gate = SiegeGate.Build(lane, holder, simulated, health);
            gate.Show(state);
            Physics.SyncTransforms();
            return gate;
        }

        static IEnumerator Wait(float seconds)
        {
            for (float until = Time.time + seconds; Time.time < until;) yield return null;
        }

        static Vector3 End(int lane)
        {
            var path = SiegeMap.Path(lane);
            return path[path.Count - 1];
        }

        // --- The object ---------------------------------------------------------------------------------------------------

        [UnityTest, Timeout(120000)]
        public IEnumerator AttacksFindIt_OnlyWhileItIsOpen_AndNothingElseOfItIsSolid()
        {
            yield return StartRun();
            SiegeGate gate = Gate(0, state: SiegeGateState.Closed);
            Collider target = gate.Health.GetComponent<Collider>();
            foreach (float share in new[] { 1f, 0.05f })
            {
                gate.Health.SyncFromNetwork(gate.Health.Max * share, 0f, 0f, 0f);
                foreach (SiegeGateState state in Enum.GetValues(typeof(SiegeGateState)))
                {
                    gate.Show(state);
                    yield return Wait(1.2f); // until it has come to rest
                    Physics.SyncTransforms();
                    bool open = state == SiegeGateState.Open;
                    string what = $"{state} with {share:P0}";
                    Assert.AreEqual(open, gate.CanBeHurt, what);
                    Collider[] near = Physics.OverlapSphere(End(0), 6f, ~0, QueryTriggerInteraction.Collide);
                    Assert.AreEqual(open, near.Contains(target), what);
                    CollectionAssert.AreEqual(new[] { target }, holder.GetComponentsInChildren<Collider>(true), what);
                    Assert.IsEmpty(holder.GetComponentsInChildren<NetworkObject>(true), what);
                    Assert.IsEmpty(holder.GetComponentsInChildren<SiegeEnemy>(true), what);
                    foreach (Renderer r in holder.GetComponentsInChildren<Renderer>())
                        Assert.IsNotNull(r.sharedMaterial, $"{what}: {r.name}");

                    float before = gate.Health.Current;
                    gate.Health.Strike(Hit.Direct(1f), Me);
                    Assert.AreEqual(open, gate.Health.Current < before, what);
                }
            }
            // What was thrown about when it fell is gone by itself.
            yield return Wait(3f);
            Assert.IsNull(GameObject.Find("Siege Gate Debris"));
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator WoundsCount_AndControlDoesNothing()
        {
            yield return StartRun();
            SiegeGate gate = Gate(0);
            GameObject target = gate.Health.gameObject;
            Vector3 at = target.transform.position;
            var own = target.GetComponents<Component>().ToList();

            foreach (NetPlayer.StatusKind kind in new[]
            {
                NetPlayer.StatusKind.Stun, NetPlayer.StatusKind.Silence, NetPlayer.StatusKind.Maim, NetPlayer.StatusKind.Knockback, NetPlayer.StatusKind.Root,
                NetPlayer.StatusKind.Slow, NetPlayer.StatusKind.Panic, NetPlayer.StatusKind.Petrify,
            })
            {
                SiegeEnemy.ApplyStatus(target, kind, 2f, 0.5f, Vector3.right, Me);
                gate.Health.Strike(Hit.Direct(1f).With(new HitRider { Kind = (int)kind, A = 2f, B = 0.5f, Direction = Vector3.right }), Me, null, true);
                CollectionAssert.AreEquivalent(own, target.GetComponents<Component>(), kind.ToString());
                yield return null;
                CollectionAssert.AreEquivalent(own, target.GetComponents<Component>(), kind + " a frame later");
            }
            Assert.AreEqual(at, target.transform.position);

            foreach (NetPlayer.StatusKind kind in new[]
                     { NetPlayer.StatusKind.Bleed, NetPlayer.StatusKind.Burn, NetPlayer.StatusKind.Poison, NetPlayer.StatusKind.Balefire, NetPlayer.StatusKind.RubricMark })
            {
                gate.Show(SiegeGateState.Closed);
                gate.Show(SiegeGateState.Open);
                float before = gate.Health.Current;
                SiegeEnemy.ApplyStatus(target, kind, 10f, 2.5f, Vector3.right, Me);
                yield return Wait(3f);
                Assert.Less(gate.Health.Current, before - 3f, kind.ToString());
            }
        }

        // A switched-off object doesn't count time: what is left on it would go on when the gate opens again.
        [UnityTest, Timeout(60000)]
        public IEnumerator WhatIsOnIt_EndsWhenItCloses()
        {
            yield return StartRun();
            foreach (SiegeGateState next in new[] { SiegeGateState.Closed, SiegeGateState.Sealed })
            {
                SiegeGate gate = Gate(0);
                GameObject target = gate.Health.gameObject;
                int own = target.GetComponents<Component>().Length;
                for (int kind = 0; kind <= (int)Enum.GetValues(typeof(NetPlayer.StatusKind)).Cast<NetPlayer.StatusKind>().Max(); kind++)
                    SiegeEnemy.ApplyStatus(target, (NetPlayer.StatusKind)kind, 10f, 3f, Vector3.right, Me);
                yield return Wait(0.3f);
                Assert.Greater(target.GetComponents<Component>().Length, own);

                gate.Show(next);
                Assert.AreEqual(own, target.GetComponents<Component>().Length);
                Assert.AreEqual(0, target.transform.childCount);
                float left = gate.Health.Current;
                yield return Wait(1f);
                gate.Show(SiegeGateState.Open);
                yield return Wait(4f);
                Assert.AreEqual(left, gate.Health.Current, next.ToString());
                Object.Destroy(gate.gameObject);
            }
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator HurtingIt_CountsAsDamageDealt_WithTheHerosOwnBonuses_AndPaysNothing()
        {
            yield return StartRun();
            SiegeGate gate = Gate(0);
            SiegeHero hero = SiegeHero.Of(Me);
            int xp = 0;
            for (int i = 1; i < 6; i++) xp += SiegeLevels.Cost(i);
            hero.Award(0f, xp - hero.Xp);
            Assert.AreEqual(6, hero.Level);
            var dealt = (NetworkVariable<float>)typeof(NetPlayer).GetField("netDamageDealt", Any).GetValue(NetPlayer.Local);
            float credit = dealt.Value;
            int gold = hero.Gold, before = hero.Xp, hurt = 0;
            gate.Hurt += () => hurt++;

            gate.Health.Strike(Hit.Direct(100f), Me, null, true);
            float due = 100f * (1f + SiegeLevels.Stats(6, hero.Primary).AbilityDamage);
            Assert.AreEqual(Tough - due, gate.Health.Current, 0.1f);
            Assert.AreEqual(credit + due, dealt.Value, 0.1f);
            Assert.AreEqual(1, hurt);
            yield return Wait(0.5f);
            Assert.AreEqual(gold, hero.Gold);
            Assert.AreEqual(before, hero.Xp);
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator ItTakesCriticalHits_FromLmbOnly()
        {
            yield return StartRun();
            SiegeGate gate = Gate(0);
            SiegeHero hero = SiegeHero.Of(Me);
            SiegeItem band = SiegeItemCatalog.All.First(i => i.Slot == SiegeItemSlot.Ring && i.Stats.CriticalChance > 0f);
            hero.Items.Put(hero.Items.DealFor(band).Place, band.Id);
            hero.Changed();
            FieldInfo luck = typeof(SiegeHero).GetField("luck", Any);
            object real = luck.GetValue(null);
            try
            {
                float Lost(Hit hit, float roll)
                {
                    luck.SetValue(null, (Func<float>)(() => roll));
                    float before = gate.Health.Current;
                    gate.Health.Strike(hit, Me, null, true);
                    return before - gate.Health.Current;
                }
                float plain = 100f * (1f + hero.Stats.AttackDamage), ability = 100f * (1f + hero.Stats.AbilityDamage);
                Assert.AreEqual(plain, Lost(Hit.Direct(100f).AsBasic(), 1f), 0.1f);
                Assert.AreEqual(0, SiegeFx.PlayingOf(SiegeFxKind.Critical));
                Assert.AreEqual(plain * SiegeHero.CriticalDamage, Lost(Hit.Direct(100f).AsBasic(), 0f), 0.1f);
                Assert.AreEqual(1, SiegeFx.PlayingOf(SiegeFxKind.Critical), "and shows it");
                Assert.AreEqual(ability, Lost(Hit.Direct(100f), 0f), 0.1f);
            }
            finally { luck.SetValue(null, real); }
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator AnotherMaximum_KeepsTheShare_AndRebuildingMakesItWhole()
        {
            yield return StartRun();
            SiegeGate gate = Gate(0, health: 1000f);
            int fell = 0;
            gate.Fell += _ => fell++;
            gate.Health.Strike(Hit.Direct(250f), Me, null, true);
            float share = gate.Health.Normalized;
            Assert.Less(share, 0.9f);
            gate.SetMax(1800f);
            Assert.AreEqual(1800f, gate.Health.Max);
            Assert.AreEqual(share, gate.Health.Normalized, 0.001f);
            gate.SetMax(1000f);
            Assert.AreEqual(share, gate.Health.Normalized, 0.001f);

            gate.Health.Strike(Hit.Direct(100000f), Me, null, true);
            Assert.AreEqual(1, fell);
            Assert.IsFalse(gate.CanBeHurt);
            gate.SetMax(1800f);
            Assert.IsTrue(gate.Health.IsDead, "a fallen gate stays down whoever joins or leaves");
            gate.Show(SiegeGateState.Fallen);
            yield return Wait(1.5f);
            GameObject rubble = holder.GetComponentsInChildren<Transform>(true).First(t => t.name == "Rubble").gameObject;
            Assert.IsTrue(rubble.activeInHierarchy);

            gate.Rebuild();
            gate.Show(SiegeGateState.Sealed);
            yield return null;
            Assert.AreEqual(1f, gate.Health.Normalized);
            Assert.IsFalse(gate.Health.IsDead);
            Assert.IsFalse(rubble.activeInHierarchy);
            Assert.AreEqual(1, fell);
        }

        // --- A joined client and the server -----------------------------------------------------------------------------------

        // The copy a client has: it asks and shows, and decides nothing.
        [UnityTest, Timeout(60000)]
        public IEnumerator AClientsCopy_LeavesEverythingToTheServer()
        {
            yield return StartRun();
            SiegeGate gate = Gate(0, simulated: false, health: 1000f);
            int fell = 0, hurt = 0, answers = 0;
            gate.Fell += _ => fell++;
            gate.Hurt += () => hurt++;
            gate.Health.Strike(Hit.Direct(5000f), Me, landed => { if (landed) answers++; });
            Assert.AreEqual(1, answers, "the attacker's own payoffs don't wait for the server");
            Assert.AreEqual(1000f, gate.Health.Current);

            gate.Receive(400f, 1000f, 0);
            Assert.AreEqual(400f, gate.Health.Current);
            Bleeding.Apply(gate.Health.gameObject, Me, 10f, 3f); // goes to the server as well (Health.StatusRelay)
            yield return Wait(1f);
            Assert.AreEqual(400f, gate.Health.Current);

            // What burns on the server's copy is drawn here, and gone once the gate closes.
            Gate(1).Health.gameObject.name = "Server's";
            SiegeGate real = holder.GetComponentsInChildren<SiegeGate>().Last();
            Burning.Apply(real.Health.gameObject, Me, 10f, 3f);
            Poisoned.Apply(real.Health.gameObject, Me, 2, 5f, 3f);
            int flags = real.ReadFlags();
            Assert.AreNotEqual(0, flags);
            gate.Receive(390f, 1000f, flags);
            Assert.IsNotNull(gate.Health.GetComponent<Burning>());
            Assert.IsTrue(Poisoned.IsPoisoned(gate.Health.gameObject));
            yield return Wait(1f);
            Assert.AreEqual(390f, gate.Health.Current);
            gate.Show(SiegeGateState.Closed);
            Assert.IsNull(gate.Health.GetComponent<Burning>());
            gate.Health.Strike(Hit.Direct(10f), Me, landed => { if (landed) answers++; });
            Assert.AreEqual(1, answers, "it is closed");

            // It falls when the server says so.
            gate.Receive(0f, 1000f, 0);
            gate.Show(SiegeGateState.Fallen);
            yield return Wait(0.5f);
            Assert.AreEqual(0, fell);
            Assert.AreEqual(0, hurt);
        }

        void AskHit(ulong sender, int lane, Hit hit)
        {
            using var writer = new FastBufferWriter(256, Allocator.Temp);
            writer.WriteValueSafe((byte)20);
            writer.WriteValueSafe(lane);
            writer.WriteNetworkSerializable(hit);
            using var reader = new FastBufferReader(writer, Allocator.Temp);
            Call("OnSiegeAsk", sender, reader);
        }

        void AskStatus(ulong sender, int lane, NetPlayer.StatusKind kind, float a, float b)
        {
            using var writer = new FastBufferWriter(64, Allocator.Temp);
            writer.WriteValueSafe((byte)21);
            writer.WriteValueSafe(lane);
            writer.WriteValueSafe((int)kind);
            writer.WriteValueSafe(a);
            writer.WriteValueSafe(b);
            writer.WriteValueSafe(Vector3.right);
            using var reader = new FastBufferReader(writer, Allocator.Temp);
            Call("OnSiegeAsk", sender, reader);
        }

        // The messages themselves, handed to the server as if they had come from a client. What isn't covered is their way there.
        [UnityTest, Timeout(60000)]
        public IEnumerator TheServer_TakesHonestHits_AndRefusesTheRest()
        {
            yield return StartRun();
            NetPlayer.Local.Health.Invulnerable = true;
            ulong me = manager.LocalClientId;
            float Left(int lane) => Run.Gates[lane].Health.Current;

            // Not while it is closed.
            Assert.AreNotEqual(SiegeGateState.Open, Run.Gates[1].State);
            float full = Left(1);
            AskHit(me, 1, Hit.Direct(50f));
            AskStatus(me, 1, NetPlayer.StatusKind.Bleed, 10f, 3f);
            Assert.AreEqual(full, Left(1));
            Assert.IsNull(Run.Gates[1].Health.GetComponent<Bleeding>());

            yield return IntoAnOpenWave();
            full = Left(1);
            AskHit(me, 1, Hit.Direct(50f));
            Assert.AreEqual(full - 50f, Left(1), 0.5f);
            Assert.AreEqual(full, Left(0), "the lane that was named, and no other");
            Assert.AreEqual(full, Left(2));
            AskStatus(me, 1, NetPlayer.StatusKind.Bleed, 10f, 3f);
            Assert.IsNotNull(Run.Gates[1].Health.GetComponent<Bleeding>());
            Object.DestroyImmediate(Run.Gates[1].Health.GetComponent<Bleeding>());

            full = Left(1);
            foreach (int lane in new[] { -1, SiegeMap.Lanes, int.MaxValue, int.MinValue }) // a lane there isn't
            {
                AskHit(me, lane, Hit.Direct(50f));
                AskStatus(me, lane, NetPlayer.StatusKind.Bleed, 10f, 3f);
            }
            foreach (float damage in new[] { 0f, -50f, 501f, 1000000f, float.NaN, float.PositiveInfinity }) AskHit(me, 1, Hit.Direct(damage));
            AskHit(me + 7, 1, Hit.Direct(50f)); // somebody who isn't in the run
            AskStatus(me, 1, NetPlayer.StatusKind.Bleed, 1000f, 3f);
            AskStatus(me, 1, NetPlayer.StatusKind.Bleed, 10f, 1000f);
            AskStatus(me, 1, NetPlayer.StatusKind.Bleed, float.NaN, 3f);
            AskStatus(me, 1, (NetPlayer.StatusKind)9999, 10f, 3f);
            Assert.AreEqual(full, Left(1));
            Assert.IsNull(Run.Gates[1].Health.GetComponent<Bleeding>());

            // Nor from a hero who has fallen.
            NetPlayer.Local.Health.Invulnerable = false;
            NetPlayer.Local.Health.Strike(Hit.Direct(100000f), null, null, true);
            Assert.IsTrue(NetPlayer.Local.Health.IsDead);
            AskHit(me, 1, Hit.Direct(50f));
            AskStatus(me, 1, NetPlayer.StatusKind.Bleed, 10f, 3f);
            Assert.AreEqual(full, Left(1));
            Assert.IsNull(Run.Gates[1].Health.GetComponent<Bleeding>());
            Assert.AreEqual(0, Run.FallenMask);
        }

        // --- Every champion ---------------------------------------------------------------------------------------------------

        // Aim is the mouse seen through the camera, which means nothing in a headless run: hold it on the target.
        static void Stand(Vector3 at, Vector3 aimAt)
        {
            var aim = Me.GetComponent<MouseAim>();
            aim.enabled = false;
            Vector3 way = aimAt - at;
            way.y = 0f;
            var body = Me.GetComponent<CharacterController>();
            body.enabled = false;
            Me.transform.SetPositionAndRotation(at + Vector3.up * 0.1f, Quaternion.LookRotation(way));
            body.enabled = true;
            typeof(MouseAim).GetProperty("AimDirection").SetValue(aim, way.normalized);
            typeof(MouseAim).GetProperty("AimPoint").SetValue(aim, new Vector3(aimAt.x, at.y, aimAt.z));
            Physics.SyncTransforms();
        }

        // One use of an ability from `at`, and what it did to `target` until it was over. With `setUp`, together with the basic
        // attack and RMB just before it: some only do something to a target those have marked.
        static IEnumerator Use(Ability ability, Vector3 at, Health target, Action<float> done, bool setUp = false)
        {
            Me.GetComponent<Health>().ResetHealth();
            Me.GetComponent<Energy>()?.Gain(1000f);
            Stand(at, target.transform.position);
            yield return null;
            float before = target.Current;
            if (setUp)
                foreach (string key in new[] { "LMB", "RMB" })
                {
                    Ability first = Me.GetComponents<Ability>().First(a => a.KeyLabel == key);
                    first.ReplayActivate();
                    yield return Wait(1f);
                    first.ReplayCancel();
                    Stand(at, target.transform.position);
                }
            ability.ReplayActivate();
            // Not a round number: the Skitarii Ranger's volley fires again after 2.5 s, and poison ticks on whole seconds. What falls
            // on the very end of this would count once and be missed the next time.
            yield return Wait(2.7f);
            ability.ReplayCancel();
            yield return Wait(0.5f);
            done(before - target.Current);
        }

        static void ClearEnemies()
        {
            foreach (SiegeEnemy e in SiegeEnemy.All.ToArray())
                if (e != null) Object.DestroyImmediate(e.gameObject);
            SiegeEnemy.All.Clear();
        }

        // An ordinary enemy that stands still and can't be killed: what an ability does to it, it should do to a gate.
        static Health Dummy(Vector3 at)
        {
            SiegeEnemy e = Run.SpawnEnemy(SiegeEnemyKind.Brute, false, at);
            e.enabled = false;
            foreach (MonoBehaviour brain in e.GetComponents<MonoBehaviour>())
                if (brain.GetType().Name.EndsWith("Brain")) brain.enabled = false;
            e.Health.SetRunMaxHealth(Tough);
            Physics.SyncTransforms();
            return e.Health;
        }

        // Up close and from some way down the lane, at the gate and then at an enemy on the open lane. Whatever hurts the one has
        // to hurt the other, and nothing may leave its user in the wall or off the floor. Only the plain versions: whether a use is
        // the EX one is read from the keyboard.
        [UnityTest, Timeout(300000)]
        public IEnumerator WhateverHurtsAnEnemy_HurtsTheGate([ValueSource(nameof(Champions))] string champion)
        {
            yield return StartRun(champion);
            Time.captureDeltaTime = 0.02f;
            LogAssert.ignoreFailingMessages = true; // SiegeRunTests watches for errors
            NetPlayer.Local.Health.Invulnerable = true;
            int lane = Array.IndexOf(Champions, champion) % SiegeMap.Lanes;
            Vector3 down = SiegeMap.GateFacing(lane), end = End(lane);
            SiegeGate gate = Gate(lane);
            Vector3 middle = gate.Health.transform.position;

            var report = new List<string>();
            var problems = new List<string>();
            int count = Me.GetComponents<Ability>().Length;
            for (int i = 0; i < count; i++)
            {
                Ability ability = Me.GetComponents<Ability>()[i];
                string name = ability.KeyLabel + " " + ability.GetType().Name;
                var onGate = new float[3];
                var onEnemy = new float[3];
                for (int far = 0; far < 3; far++)
                {
                    bool setUp = far == 2;
                    if (setUp && onEnemy[0] + onEnemy[1] > 0f) continue;
                    float room = far == 1 ? 4.5f : 0.9f; // between them
                    gate.Show(SiegeGateState.Open);
                    yield return Use(ability, middle + down * (SiegeGate.TargetRadius + room), gate.Health, d => onGate[far] = d, setUp);
                    Vector3 at = Me.transform.position;
                    if (!SiegeMap.Inside(at, 0.3f)) problems.Add($"{name} from {room} m ends off the floor, {Vector3.Dot(at - end, down):0.00} m from the lane's end");
                    if (at.y < -0.2f || at.y > 0.6f) problems.Add($"{name} from {room} m ends at a height of {at.y:0.00}");
                    gate.Show(SiegeGateState.Closed);
                    yield return Wait(0.5f);

                    Health enemy = Dummy(end + down * 8f);
                    float radius = enemy.GetComponent<CapsuleCollider>().radius;
                    yield return Use(ability, end + down * (8f + radius + room), enemy, d => onEnemy[far] = d, setUp);
                    ClearEnemies();
                    yield return Wait(0.5f);
                    if (onEnemy[far] > 0.5f && onGate[far] < onEnemy[far] * 0.85f)
                        problems.Add($"{name} from {room} m: {onEnemy[far]:0.#} to an enemy, {onGate[far]:0.#} to the gate");
                }
                report.Add($"{name}: gate {onGate[0]:0.#} / {onGate[1]:0.#} / {onGate[2]:0.#}, enemy {onEnemy[0]:0.#} / {onEnemy[1]:0.#} / {onEnemy[2]:0.#}");
                if (ability.KeyLabel == "LMB" && onGate[0] < 1f) problems.Add($"{name} does {onGate[0]:0.#} up close");
            }
            Debug.Log($"[report] {champion}, lane {lane}: " + string.Join("; ", report));
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }
    }
}
