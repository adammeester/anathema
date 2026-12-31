using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Anathema.Abilities;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Player;
using Anathema.Siege;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Info = Anathema.Net.CharacterSelectView.AbilityInfo;
using Object = UnityEngine.Object;

namespace Anathema.Tests
{
    // The numbers in ability texts: the arena's stay what the stats JSON says, and a Siege run's tooltip gives what the hero's
    // ranks, cards and equipment have made of them. That a printed number is what a hit deals is in TooltipHitTests.
    public class TooltipNumberTests
    {
        const string Texts = "/Tests/PlayMode/Data/RosterTexts.txt";

        readonly List<GameObject> spawned = new List<GameObject>();

        static string[] Champions => Array.ConvertAll(CharacterSelectView.Roster, CharacterSelectView.KeyOf);
        static CharacterSelectView.CharacterInfo Entry(string champion) => CharacterSelectView.Roster[Array.IndexOf(Champions, champion)];
        static string Named(Info a) => $"{a.character} [{a.key}] {a.name}";

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in spawned) if (go != null) Object.DestroyImmediate(go);
            spawned.Clear();
        }

        SiegeHero Hero(string champion)
        {
            GameObject go = Object.Instantiate(Resources.Load<GameObject>(Entry(champion).prefabPath));
            spawned.Add(go);
            go.AddComponent<SiegeBoons>();
            return go.AddComponent<SiegeHero>();
        }

        // What the HUD shows for each slot, in both versions, with the colour of changed numbers left in.
        static Dictionary<string, PlayerHud.AbilityTip> Tips(SiegeHero hero)
        {
            var hud = hero.GetComponent<PlayerHud>() ?? hero.gameObject.AddComponent<PlayerHud>();
            var tips = new Dictionary<string, PlayerHud.AbilityTip>();
            foreach (Ability a in hero.GetComponents<Ability>())
                foreach (bool ex in new[] { false, true })
                    if (a.ShownOnBar && (!ex || a.ExSibling != null || a.ExCost > 0f)) tips[(ex && a.ExSibling != null ? a.ExSibling : a).GetType().Name + (ex ? " EX" : "")] = hud.TipFor(a, ex);
            return tips;
        }

        static string Whole(PlayerHud.AbilityTip tip) => tip.Description + "\n" + tip.Stats;
        static string Plain(string text) => Regex.Replace(text, "</?color[^>]*>", "");

        static float Read(Component on, string field) => Convert.ToSingle(SiegeRankTable.FindField(on.GetType(), field).GetValue(on));

        // Every number an ability's texts ask for, with the lines that only show once a card has changed something.
        static List<KitNumbers.Reading> Readings(Info a, SiegeHero hero)
        {
            var all = new List<KitNumbers.Reading>();
            a.Write(hero != null ? KitNumbers.Live(hero, a.character, a.ability, (now, own) => now, all.Add, true) : KitNumbers.Own(a.character, a.ability, null, all.Add, true), out _, out _);
            return all;
        }

        // --- The arena and champion select ----------------------------------------------------------------------------------

        // The file holds the texts as they read in the arena. A balance change is meant to show up here: check the difference and put
        // the new text in the file.
        [Test]
        public void OutsideSiege_EveryText_ReadsAsWritten()
        {
            var now = new List<string>();
            foreach (var info in CharacterSelectView.Roster)
            {
                var all = new List<Info>();
                if (info.passive != null) all.Add(info.passive);
                all.AddRange(info.AllAbilities);
                foreach (Info a in all) now.Add($"{info.name} | {a.key} | {a.name}\n{a.description}\n{a.stats}");
            }
            string[] was = File.ReadAllText(Application.dataPath + Texts).Replace("\r", "").Split(new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries).Select(t => t.Trim()).ToArray();
            Assert.Greater(was.Length, 100);
            for (int i = 0; i < Mathf.Min(was.Length, now.Count); i++) Assert.AreEqual(was[i], now[i]);
            Assert.AreEqual(was.Length, now.Count);
        }

        [Test]
        public void OutsideSiege_TheHud_ShowsTheSameTexts([ValueSource(nameof(Champions))] string champion)
        {
            GameObject go = Object.Instantiate(Resources.Load<GameObject>(Entry(champion).prefabPath));
            spawned.Add(go);
            var hud = go.GetComponent<PlayerHud>() ?? go.AddComponent<PlayerHud>();
            Info[] known = Entry(champion).AllAbilities.ToArray();
            foreach (Ability a in go.GetComponents<Ability>())
            {
                if (!a.ShownOnBar) continue;
                PlayerHud.AbilityTip tip = hud.TipFor(a, false);
                Assert.IsTrue(known.Any(k => k.ability == a.GetType() && k.description == tip.Description && k.stats == tip.Stats), a.GetType().Name + ": " + tip.Stats);
                Assert.IsEmpty(tip.Ranks);
            }
        }

        // --- No number written by hand ----------------------------------------------------------------------------------------

        // Words for numbers that no field stands behind: (ability, word) and why it may stay.
        static readonly Dictionary<string, string> allowed = new Dictionary<string, string>
        {
            { "Brood Fly: a second", "another fly" },
            { "Brood Fly: two", "the fly and the one that splits off" },
            { "Sanctified Tether: two", "one per charge, said again" },
            { "Golden Dove: two", "an example" },
            { "Glimmersteel Blade: three", "the chain has three cuts" },
            { "Glimmersteel Blade: two", "all but the last of them" },
            { "Shadow Cross: twice", "once per line of the cross" },
            { "Slab Maul: third", "SlabMaul's streak, which nothing changes" },
            { "Slab Maul: 1", "the first round of a match" },
            { "Brace: 1", "damage and stamina are the same points" },
            { "Mending Sands: a second", "another heal" },
            { "Kine Shield: half", "a half circle; no rank or card changes the arc" },
            { "Burna: a second", "damage per second" },
        };

        static readonly Regex numbers = new Regex(@"\d+(\.\d+)?|\b(two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|third|fourth|fifth|half|halved|quarter|twice|thrice|double|doubled|triple|tenth|a second)\b", RegexOptions.IgnoreCase);

        // A new ability text with "Damage 12" in it fails here: write {n.Damage("damage")} instead (KitNumbers).
        [Test]
        public void NoAbilityText_HasANumberWrittenByHand()
        {
            var found = new List<string>();
            var unused = new HashSet<string>(allowed.Keys);
            foreach (var info in CharacterSelectView.Roster)
                foreach (Info a in info.AllAbilities)
                {
                    if (a.passive) continue;
                    a.Write(KitNumbers.Own(a.character, a.ability, (now, own) => "#", null, true), out string description, out string stats);
                    foreach (Match m in numbers.Matches(description + "\n" + stats))
                    {
                        string key = $"{a.name}: {m.Value.ToLowerInvariant()}";
                        unused.Remove(key);
                        if (!allowed.ContainsKey(key)) found.Add($"{Named(a)}: \"{m.Value}\"");
                    }
                }
            Assert.IsEmpty(found, "numbers that no field stands behind:\n" + string.Join("\n", found));
            Assert.IsEmpty(unused, "allowed but not there");
        }

        // --- During a run -----------------------------------------------------------------------------------------------------

        // With some of everything that scales a number: a level, items and a card that raises all ability damage.
        static void Strengthen(SiegeHero hero)
        {
            int xp = 0;
            for (int i = 1; i < 11; i++) xp += SiegeLevels.Cost(i);
            hero.Award(0f, xp - hero.Xp);
            Equip(hero);
            hero.GetComponent<SiegeBoons>().Take(SiegeBoonCatalog.GlassOath);
            hero.Changed();
        }

        // Something for each number an item can raise, whatever the shop sells: the best for it that has no effect of its own.
        // The Ring of Command is the one item that always raises everything the hero does.
        public static void Equip(SiegeHero hero)
        {
            var worn = new HashSet<SiegeItemSlot>();
            void Wear(SiegeItem item)
            {
                worn.Add(item.Slot);
                hero.Items.Put(Array.IndexOf(SiegeInventory.Places, item.Slot), item.Id);
            }
            Wear(SiegeItemCatalog.Get(SiegeItemCatalog.RingOfCommand));
            foreach (Func<SiegeStats, float> stat in new Func<SiegeStats, float>[] { s => s.AttackDamage, s => s.AbilityDamage, s => s.CooldownReduction, s => s.AttackSpeed + s.Agility })
            {
                SiegeItem best = SiegeItemCatalog.All.Where(i => i.Effect == "" && !worn.Contains(i.Slot)).OrderByDescending(i => stat(i.Stats)).First();
                Assert.Greater(stat(best.Stats), 0f, "no plain item raises one of the numbers");
                Wear(best);
            }
            hero.Changed();
            foreach (float raised in new[] { hero.Stats.AttackDamage, hero.Stats.AbilityDamage, hero.Stats.CooldownReduction, hero.Stats.AttackSpeed })
                Assert.Greater(raised, 0f);
        }

        static float Expected(SiegeHero hero, Ability on, KitNumbers.Reading r)
        {
            float value = Read(on, r.Field), oath = hero.GetComponent<SiegeBoons>().Count(SiegeBoonCatalog.GlassOath) > 0 ? 1f + SiegeBoonTuning.OathDealt : 1f;
            float ring = hero.Items.Wears(SiegeItemCatalog.RingOfCommand) ? 1f + SiegeArtefactTuning.CommandDamage : 1f;
            float ability = 1f + hero.Stats.AbilityDamage;
            switch (r.Kind)
            {
                case KitNumbers.Kind.Basic: return value * (1f + hero.Stats.AttackDamage) * ring;
                case KitNumbers.Kind.Damage: return value * ability * ring * oath;
                case KitNumbers.Kind.Heal: case KitNumbers.Kind.Shield: return value * ability;
                case KitNumbers.Kind.HealShare: return value / (ring * oath);
                case KitNumbers.Kind.Cooldown: return value * on.RunCooldownScale / (on.KeyLabel == "LMB" ? 1f + hero.Stats.AttackSpeed : 1f);
                case KitNumbers.Kind.Recharge: return value * on.RunCooldownScale;
                case KitNumbers.Kind.Swing: return value / (on.KeyLabel == "LMB" ? 1f + hero.Stats.AttackSpeed : 1f);
                default: return value;
            }
        }

        [Test]
        public void EveryNumber_IsTheHerosOwn_AtEveryRank([ValueSource(nameof(Champions))] string champion, [Values] bool strengthened)
        {
            SiegeHero hero = Hero(champion);
            int count = 0;
            if (strengthened) Strengthen(hero);
            for (int rank = 0; rank <= SiegeRanks.MaxRank; rank++)
            {
                if (rank > 0) hero.GrantRanks(rank);
                foreach (Info a in Entry(champion).AllAbilities)
                {
                    if (a.passive) continue;
                    foreach (KitNumbers.Reading r in Readings(a, hero))
                    {
                        var on = (Ability)hero.GetComponent(r.Ability);
                        float expected = Expected(hero, on, r);
                        Assert.AreEqual(expected, r.Now, 0.001f + Mathf.Abs(expected) * 0.0001f, $"{Named(a)}, rank {rank}: {r.Field}");
                        count++;
                    }
                }
            }
            Assert.Greater(count, 200);
        }

        [Test]
        public void WhatARankImproves_ChangesInTheTooltip([ValueSource(nameof(Champions))] string champion, [Values] bool strengthened)
        {
            SiegeHero hero = Hero(champion);
            if (strengthened) Strengthen(hero);
            hero.GrantRanks(1);
            SiegeRankTable table = SiegeRankTable.For(hero.gameObject);
            var problems = new List<string>();
            for (int rank = 1; rank < SiegeRanks.MaxRank; rank++)
            {
                Dictionary<string, PlayerHud.AbilityTip> before = Tips(hero);
                hero.GrantRanks(rank + 1);
                Dictionary<string, PlayerHud.AbilityTip> after = Tips(hero);
                foreach (var entry in table.Abilities)
                    foreach (SiegeRankTable.Gain gain in entry.Value)
                    {
                        Ability on = hero.GetComponents<Ability>().First(a => a.GetType().Name == entry.Key);
                        if (rank >= hero.MaxRankOf(SiegeRanks.IndexOf(SiegeBoons.SlotOf(on)))) continue;
                        bool told = false;
                        foreach (Info a in Entry(champion).AllAbilities)
                        {
                            if (a.passive || a.ex != gain.Ex && gain.Ex) continue;
                            KitNumbers.Reading[] reads = Readings(a, hero).Where(r => r.Ability == on.GetType() && r.Field == gain.Field).ToArray();
                            string tip = a.ability.Name + (a.ex ? " EX" : "");
                            if (reads.Length > 0 && before.ContainsKey(tip) && Whole(before[tip]) != Whole(after[tip])) told = true;
                        }
                        if (!told) problems.Add($"{entry.Key}.{gain.Field} (rank {rank} to {rank + 1})");
                    }
                if (rank == 1) Debug.Log($"[report] {champion}:\n" + string.Join("\n", after.Select(t => t.Key + ": " + Plain(t.Value.Stats) + " || " + Plain(t.Value.Ranks))));
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [Test]
        public void EveryUpgradeCard_ChangesTheTooltip([ValueSource(nameof(Champions))] string champion)
        {
            var problems = new List<string>();
            foreach (SiegeBoon card in SiegeBoonCatalog.All.Where(b => b.Champion == champion))
            {
                SiegeHero hero = Hero(champion);
                hero.GrantRanks(1);
                Dictionary<string, PlayerHud.AbilityTip> before = Tips(hero);
                hero.GetComponent<SiegeBoons>().Take(card.Id);
                Dictionary<string, PlayerHud.AbilityTip> after = Tips(hero);
                foreach (SiegeChange change in card.Changes)
                {
                    bool told = false;
                    foreach (Info a in Entry(champion).AllAbilities)
                    {
                        if (a.passive || !Readings(a, hero).Any(r => r.Ability.Name == change.Ability && r.Field == change.Field)) continue;
                        string tip = a.ability.Name + (a.ex ? " EX" : "");
                        if (after.ContainsKey(tip) && Whole(before[tip]) != Whole(after[tip]) && Whole(after[tip]).Contains(PlayerHud.ChangedColour)) told = true;
                    }
                    if (!told) problems.Add($"{card.Name}: {change.Ability}.{change.Field}");
                }
                Object.DestroyImmediate(hero.gameObject);
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        // What the next rank is said to give is what the tooltip then shows.
        [Test]
        public void TheLineAboutTheNextRank_GivesTheTooltipsNumbers([ValueSource(nameof(Champions))] string champion)
        {
            SiegeHero hero = Hero(champion);
            Strengthen(hero);
            hero.GrantRanks(1);
            int count = 0;
            for (int rank = 1; rank < SiegeRanks.MaxRank; rank++)
            {
                string[] next = Enumerable.Range(0, SiegeRanks.Count).Select(i => hero.HasSlot(i) ? hero.DescribeNext(i) : "").ToArray();
                hero.GrantRanks(rank + 1);
                foreach (var entry in SiegeRankTable.For(hero.gameObject).Abilities)
                {
                    Ability on = hero.GetComponents<Ability>().First(a => a.GetType().Name == entry.Key);
                    int slot = SiegeRanks.IndexOf(SiegeBoons.SlotOf(on));
                    if (rank >= hero.MaxRankOf(slot)) continue;
                    foreach (SiegeRankTable.Gain gain in entry.Value)
                    {
                        KitNumbers.Reading read = Entry(champion).AllAbilities.Where(a => !a.passive).SelectMany(a => Readings(a, hero))
                            .Where(r => r.Ability == on.GetType() && r.Field == gain.Field).OrderBy(r => r.Kind == KitNumbers.Kind.Plain ? 1 : 0).First();
                        StringAssert.Contains($"{SiegeRanks.Words(gain.Field)} ", next[slot]);
                        StringAssert.Contains(" > " + SiegeRanks.Value(gain.Field, read.Now), next[slot], $"{entry.Key}.{gain.Field}");
                        count++;
                    }
                }
            }
            Assert.Greater(count, 20);
        }

        [Test]
        public void AnUnlearnedAbility_SaysSo_AndShowsTheFirstRank([ValueSource(nameof(Champions))] string champion)
        {
            SiegeHero hero = Hero(champion);
            Dictionary<string, PlayerHud.AbilityTip> before = Tips(hero);
            hero.GrantRanks(1);
            foreach (var pair in Tips(hero))
            {
                string slot = SiegeBoons.SlotOf(hero.GetComponents<Ability>().First(a => a.GetType().Name == pair.Key.Replace(" EX", "")));
                if (slot != "LMB" && slot != "SPACE")
                {
                    StringAssert.Contains("NOT LEARNED", before[pair.Key].Tag);
                    StringAssert.Contains("RANK 1 OF", pair.Value.Tag);
                }
                Assert.AreEqual(before[pair.Key].Stats, pair.Value.Stats);
                StringAssert.DoesNotContain("<color", Whole(pair.Value), "at rank 1 nothing has changed yet");
                Assert.IsNotEmpty(pair.Value.Stats, pair.Key);
            }
        }

        // Of the user's own example: what the tooltip says about Smite as it is learned.
        [Test]
        public void ChangedNumbers_AreColoured_AndDerivedOnesFollow()
        {
            SiegeHero hero = Hero("Psyker");
            hero.GrantRanks(1);
            StringAssert.StartsWith("Damage 16 (22.4 vs Charged, x0.7 per jump)  |  Cooldown 5s", Tips(hero)["ChainLightning"].Stats);
            hero.GrantRanks(2);
            string C(string number) => $"<color={PlayerHud.ChangedColour}>{number}</color>";
            StringAssert.StartsWith($"Damage {C("18.4")} ({C("25.8")} vs Charged, x0.7 per jump)  |  Cooldown {C("4.8")}s", Tips(hero)["ChainLightning"].Stats);
        }

        // --- Room on the screen -----------------------------------------------------------------------------------------------

        // Runs `gui` as OnGUI would be, on a screen of this size, and returns the picture if it is a repaint.
        static Texture2D Paint(PlayerHud hud, EventType type, int width, int height, Action gui)
        {
            const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
            Type utility = typeof(GUIUtility);
            object controls = Activator.CreateInstance(utility.Assembly.GetType("UnityEngine.ObjectGUIState"), true);
            var picture = new RenderTexture(width, height, 0);
            RenderTexture active = RenderTexture.active;
            RenderTexture.active = picture;
            GL.Clear(true, true, new Color(0.16f, 0.15f, 0.14f));
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, width, height, 0);
            Event before = Event.current;
            Event.current = new Event { type = type };
            utility.GetMethod("BeginContainer", Any).Invoke(null, new[] { controls });
            utility.GetMethod("BeginGUI", Any).Invoke(null, new object[] { 0, typeof(Object).GetMethod("GetEntityId").Invoke(hud, null), 1 });
            Texture2D shot = null;
            // Nothing is drawn outside the innermost clip, and outside a real screen there is none.
            Type clip = utility.Assembly.GetType("UnityEngine.GUIClip");
            clip.GetMethod("Internal_Push", Any).Invoke(null, new object[] { new Rect(0, 0, width, height), Vector2.zero, Vector2.zero, true });
            try { gui(); }
            finally
            {
                clip.GetMethod("Internal_Pop", Any).Invoke(null, null);
                utility.GetMethod("EndGUI", Any).Invoke(null, new object[] { 0 });
                utility.GetMethod("EndContainer", Any).Invoke(null, null);
                Event.current = before;
                GL.PopMatrix();
                if (type == EventType.Repaint)
                {
                    shot = new Texture2D(width, height, TextureFormat.RGB24, false);
                    shot.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    shot.Apply();
                }
                RenderTexture.active = active;
                Object.DestroyImmediate(picture);
            }
            return shot;
        }

        // The longest a tooltip gets: every number changed, a card of each kind taken, an ability point waiting to be spent.
        [Test]
        public void EveryTooltip_FitsAboveItsSlot([ValueSource(nameof(Champions))] string champion, [Values(1920, 1024)] int width)
        {
            int height = width == 1920 ? 1080 : 768;
            SiegeHero hero = Hero(champion);
            Strengthen(hero);
            hero.GrantRanks(3);
            foreach (SiegeBoon card in SiegeBoonCatalog.All.Where(b => b.Champion == champion)) hero.GetComponent<SiegeBoons>().Take(card.Id);
            Dictionary<string, PlayerHud.AbilityTip> tips = Tips(hero);
            var hud = hero.GetComponent<PlayerHud>();
            Rect slot = PlayerHud.SlotRects(width, height, true, new bool[7])[3];
            var tall = new List<string>();
            Paint(hud, EventType.Layout, width, height, () =>
            {
                foreach (var pair in tips)
                {
                    Rect tip = hud.DrawTooltip(pair.Value, slot, width, height, draw: false);
                    if (tip.yMax > slot.y || tip.y < 0f || tip.x < 0f || tip.xMax > width) tall.Add($"{pair.Key}: {tip.yMin:0} to {tip.yMax:0}, the slot begins at {slot.y:0}");
                }
            });
            Assert.IsEmpty(tall, string.Join("\n", tall));
        }

        [Test, Explicit("writes pictures of tooltips to Logs, to look at")]
        public void Pictures([Values(1920, 1024)] int width)
        {
            int height = width == 1920 ? 1080 : 768;
            foreach ((string champion, string ability) in new[] { ("Psyker", "ChainLightning"), ("SanguinaryGuard", "BloodTransfusion"), ("GreyKnight", "Smite"), ("Bullgryn", "SlabMaul") })
            {
                SiegeHero hero = Hero(champion);
                Strengthen(hero);
                hero.GrantRanks(2);
                PlayerHud.AbilityTip tip = Tips(hero)[ability];
                var hud = hero.GetComponent<PlayerHud>();
                Rect slot = PlayerHud.SlotRects(width, height, true, new bool[7])[3];
                Texture2D shot = Paint(hud, EventType.Repaint, width, height, () =>
                {
                    typeof(PlayerHud).GetField("scale", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(hud, height / 1080f);
                    typeof(PlayerHud).GetMethod("EnsureArt", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(hud, null);
                    hud.DrawTooltip(tip, slot, width, height);
                });
                File.WriteAllBytes(Application.dataPath + $"/../Logs/tooltip-{champion}-{width}.png", shot.EncodeToPNG());
            }
        }
    }
}
