using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Player;
using Anathema.Siege;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Anathema.Tests
{
    // What a joined player's machine is shown of the enemies' attacks, over a real connection: one Unity runs the dedicated server, a
    // second one joins it on the same computer. Every kind of every theme attacks a hero, and some are stopped in the middle; both
    // sides write down every mark, bolt and enemy, and the joined side compares.
    //
    // Two project folders of the same commit are needed, since only one Unity can have a project open. Start both with the same
    // empty folder:
    //   -testFilter Anathema.Tests.SiegeWireTests.Server -siegeWire <folder>
    //   -testFilter Anathema.Tests.SiegeWireTests.Joined -siegeWire <folder>
    [Explicit]
    public class SiegeWireTests : SiegeEventRun
    {
        const ushort Port = 17790;
        static readonly Vector3 Floor = new Vector3(0f, 0f, -9f);

        static string Folder
        {
            get
            {
                string[] args = Environment.GetCommandLineArgs();
                int at = Array.IndexOf(args, "-siegeWire");
                Assert.IsTrue(at >= 0 && at + 1 < args.Length, "-siegeWire <folder> is missing");
                Directory.CreateDirectory(args[at + 1]);
                return args[at + 1];
            }
        }

        static bool Said(string name) => File.Exists(Path.Combine(Folder, name));
        static void Say(string name, string text = "") // appears whole
        {
            File.WriteAllText(Path.Combine(Folder, name + ".part"), text);
            File.Move(Path.Combine(Folder, name + ".part"), Path.Combine(Folder, name));
        }

        static IEnumerator Until(Func<bool> done, float seconds, string what)
        {
            for (float end = Time.realtimeSinceStartup + seconds; !done(); )
            {
                Assert.Less(Time.realtimeSinceStartup, end, what);
                yield return null;
            }
        }

        static string N(float x) => x.ToString("0.000", CultureInfo.InvariantCulture);
        static string N(Vector3 v) => N(v.x) + " " + N(v.y) + " " + N(v.z);

        // Everything there is to see, by number: written once when it appears, and once more when it is gone.
        sealed class Book
        {
            public readonly Dictionary<int, string> Marks = new Dictionary<int, string>(), Enemies = new Dictionary<int, string>();
            public readonly Dictionary<int, bool> Struck = new Dictionary<int, bool>();
            public readonly Dictionary<int, Vector3> OwnerAt = new Dictionary<int, Vector3>();
            public readonly List<string> Bolts = new List<string>();
            readonly Dictionary<int, (float at, float windup, int owner)> filling = new Dictionary<int, (float, float, int)>();
            readonly HashSet<Projectile> flying = new HashSet<Projectile>();
            static readonly Dictionary<int, SiegeHazard> active = (Dictionary<int, SiegeHazard>)typeof(SiegeHazard).GetField("active", Any | BindingFlags.Static).GetValue(null);
            static readonly FieldInfo owner = typeof(SiegeHazard).GetField("owner", Any), attackId = typeof(SiegeEnemy).GetField("attackId", Any);

            public void Look()
            {
                foreach (SiegeEnemy e in SiegeEnemy.All)
                    if (e != null && !Enemies.ContainsKey(e.Id)) Enemies[e.Id] = $"{e.Kind} {e.Elite} {e.Theme} {e.Model} {N(e.Radius)} {N(e.Health.Max)}";
                foreach (KeyValuePair<int, SiegeHazard> a in active)
                {
                    if (Marks.ContainsKey(a.Key) || a.Value == null) continue;
                    HazardSpec s = a.Value.Spec;
                    var by = (SiegeEnemy)owner.GetValue(a.Value);
                    int id = by != null ? by.Id : 0;
                    // Marks beside an attack go out without an owner, or each would start its swing anew (SiegeGame.StartHazard).
                    if (by != null && by.Brain != null && (int)attackId.GetValue(by) != a.Key) id = 0;
                    Marks[a.Key] = $"{s.Shape} {N(s.Origin)} {N(s.Direction)} {N(s.Length)} {N(s.Width)} {N(s.Windup)} {s.Tint} {a.Value.Faint} {id}";
                    filling[a.Key] = (Time.time, s.Windup, id);
                }
                foreach (int id in filling.Keys.ToArray())
                {
                    if (active.ContainsKey(id)) continue;
                    (float at, float windup, int by) = filling[id];
                    Struck[id] = Time.time - at > windup - 0.1f;
                    SiegeEnemy e = SiegeEnemy.Find(by);
                    if (e != null) OwnerAt[id] = e.transform.position;
                    filling.Remove(id);
                }
                foreach (Projectile p in Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None))
                    if (p.name == "Siege Shot" && flying.Add(p)) Bolts.Add(N(p.Direction));
            }

            public string Write() => string.Join("\n",
                Enemies.Select(e => $"enemy|{e.Key}|{e.Value}")
                    .Concat(Marks.Select(m => $"mark|{m.Key}|{m.Value}"))
                    .Concat(Struck.Select(s => $"struck|{s.Key}|{s.Value}"))
                    .Concat(OwnerAt.Select(o => $"at|{o.Key}|{N(o.Value)}"))
                    .Concat(Bolts.Select(b => $"bolt|0|{b}")));
        }

        [UnityTest, Timeout(1200000)]
        public IEnumerator Server()
        {
            Call("StartDedicated", Port);
            Assert.AreEqual("Lobby", Phase);
            Say("server-ready");
            yield return Until(() => Phase == "Playing" && Run != null && NetPlayer.All.Count > 0, 600f, "nobody came");
            SetSiege("StageEnds", float.MaxValue);
            NetPlayer hero = NetPlayer.All[0];
            hero.Health.DamageScale = null;
            hero.Health.Invulnerable = false;
            hero.Health.Configure(1000000f, SiegeTuning.PlayerTeam);
            yield return new WaitForSeconds(1f);

            var book = new Book();
            foreach (SiegeTheme theme in SiegeThemes.All)
                foreach ((SiegeEnemyKind kind, bool elite) in new[] { (SiegeEnemyKind.Swarmer, false), (SiegeEnemyKind.Marksman, false), (SiegeEnemyKind.Brute, false), (SiegeEnemyKind.Brute, true) })
                {
                    SetSiege("GatesDown", (int)theme);
                    hero.GetComponent<PlayerMovement>().ServerPlace(Floor + Vector3.up * 0.1f);
                    yield return new WaitForSeconds(0.5f);
                    SiegeEnemy e = Run.SpawnEnemy(kind, elite, Floor + Vector3.left * (kind == SiegeEnemyKind.Marksman ? 8f : kind == SiegeEnemyKind.Brute ? 5f : 3f), 1000f);
                    SetSiege("Stage", SiegeStage.Wave);
                    int marks = book.Marks.Count;
                    // Whole attacks first, then one that is stopped by a stun, then one its owner dies in the middle of.
                    float began = Time.time, cutAt = 0f;
                    int cuts = 0;
                    while (cuts < 2)
                    {
                        Assert.Less(Time.time, began + 40f, $"{theme} {kind} stopped attacking");
                        Run.Shrine.Set(Run.Shrine.Max);
                        yield return null;
                        book.Look();
                        if (Time.time < began + 7f || Time.time < cutAt + 3f) continue;
                        if (!e.Attacking) { stoodSince = Time.time; continue; }
                        if (Time.time < stoodSince + 0.3f) continue;
                        cutAt = Time.time;
                        if (cuts++ == 0) Stunned.Apply(e.gameObject, 1f);
                        else e.Health.TakeDamage(1e9f, null, true);
                    }
                    SetSiege("Stage", SiegeStage.Warmup);
                    for (float end = Time.time + 1f; Time.time < end;)
                    {
                        yield return null;
                        book.Look();
                    }
                    Debug.Log($"[report] server: {theme} {kind}{(elite ? " elite" : "")}, {book.Marks.Count - marks} marks");
                }
            Say("server-book", book.Write());
            yield return Until(() => Said("joined-done"), 60f, "the other side never finished");
        }

        float stoodSince;

        [UnityTest, Timeout(1200000)]
        public IEnumerator Joined()
        {
            yield return Until(() => Said("server-ready"), 600f, "no server");
            const string address = "Anathema.ServerAddress", player = "Anathema.PlayerName";
            string addressWas = PlayerPrefs.GetString(address, null), playerWas = PlayerPrefs.GetString(player, null); // joining remembers both
            bool hadAddress = PlayerPrefs.HasKey(address), hadPlayer = PlayerPrefs.HasKey(player);
            SiegeProfile.PartySize = 1;
            SetField("joinAddress", "127.0.0.1:" + Port);
            SetField("playerName", "Joined");
            Call("HostGame", NetGame.GameMode.Siege);
            if (hadAddress) PlayerPrefs.SetString(address, addressWas); else PlayerPrefs.DeleteKey(address);
            if (hadPlayer) PlayerPrefs.SetString(player, playerWas); else PlayerPrefs.DeleteKey(player);
            yield return Until(() => Phase == "Lobby", 60f, "not let in: " + (string)Field("notice"));
            yield return new WaitForSeconds(0.5f);
            Call("SetMyReady", true);
            yield return Until(() => Phase == "Playing" && Run != null, 120f, "never began, still in " + Phase);
            Assert.IsFalse(manager.IsServer);

            var book = new Book();
            var thrown = new HashSet<(float, Vector3)>(); // the bits of a lob's arc
            var playing = (IList)typeof(SiegeFx).GetField("playing", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            float lookedFor = Time.realtimeSinceStartup;
            while (!Said("server-book"))
            {
                Assert.Less(Time.realtimeSinceStartup, lookedFor + 900f, "the server never finished");
                yield return null;
                book.Look();
                foreach (object fx in playing)
                {
                    Type t = fx.GetType();
                    var color = (Color)t.GetField("Color").GetValue(fx);
                    if ((SiegeFxKind)t.GetField("Kind").GetValue(fx) == SiegeFxKind.Beam && Mathf.Abs(color.g - 0.35f) < 0.01f && Mathf.Abs(color.b - 0.5f) < 0.01f)
                        thrown.Add(((float)t.GetField("Start").GetValue(fx), (Vector3)t.GetField("Position").GetValue(fx)));
                }
            }
            yield return new WaitForSeconds(0.5f);
            book.Look();
            Say("joined-book", book.Write());

            string[][] server = File.ReadAllLines(Path.Combine(Folder, "server-book")).Select(l => l.Split('|')).ToArray();
            Dictionary<int, string> Of(string kind) => server.Where(l => l[0] == kind).ToDictionary(l => int.Parse(l[1]), l => l[2]);
            Dictionary<int, string> marks = Of("mark"), struck = Of("struck"), enemies = Of("enemy"), at = Of("at");
            string[] bolts = server.Where(l => l[0] == "bolt").Select(l => l[2]).ToArray();
            var off = new List<(float by, int id)>();
            foreach (KeyValuePair<int, string> o in at)
            {
                if (struck[o.Key] != "True" || !book.OwnerAt.TryGetValue(o.Key, out Vector3 here)) continue;
                float[] p = o.Value.Split(' ').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
                off.Add((Vector3.Distance(here, new Vector3(p[0], p[1], p[2])), o.Key));
            }
            off.Sort();
            Debug.Log($"[report] joined: {book.Enemies.Count} of {enemies.Count} enemies, {book.Marks.Count} of {marks.Count} marks "
                      + $"({string.Join(", ", marks.Values.GroupBy(m => m.Split(' ')[0]).Select(g => g.Count() + " " + g.Key))}), {struck.Values.Count(s => s == "False")} of them called off, "
                      + $"{book.Bolts.Count} of {bolts.Length} bolts, {thrown.Count} bits of lobs; an enemy as its mark strikes is off by {off[off.Count / 2].by:0.00} m (median), at most {off[off.Count - 1].by:0.00} m "
                      + $"({marks[off[off.Count - 1].id]})");
            Say("joined-done");

            CollectionAssert.AreEquivalent(enemies.Select(e => e.Key + " " + e.Value), book.Enemies.Select(e => e.Key + " " + e.Value));
            CollectionAssert.AreEquivalent(marks.Select(m => m.Key + " " + m.Value), book.Marks.Select(m => m.Key + " " + m.Value));
            CollectionAssert.AreEquivalent(struck.Select(s => s.Key + " " + s.Value), book.Struck.Select(s => s.Key + " " + s.Value));
            CollectionAssert.AreEquivalent(bolts, book.Bolts);
            Assert.Greater(thrown.Count, 0);
            Assert.IsEmpty(SiegeEnemy.All, "enemies left behind");
            Assert.IsEmpty(Object.FindObjectsByType<SiegeHazard>(FindObjectsSortMode.None), "marks left behind");
        }
    }
}
