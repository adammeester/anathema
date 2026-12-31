using Anathema.Player;
using Anathema.Siege;
using UnityEngine;

namespace Anathema.Net
{
    // Siege: this player's gold, attributes and bonuses, on the left edge; what was just earned floats up beside the gold, and
    // a new level says in the middle of the screen what it gave. Level and experience are PlayerHud's, under the ability bar.
    public partial class NetGame
    {
        public static float SiegeHeroTop => SiegeHeroPanel.y; // the allies' frames end above it (PlayerHud)
        static readonly Rect SiegeHeroPanel = new Rect(26f, 584f, 250f, 246f); // clear of the labels on the pointers beside it

        const float GainGather = 0.5f; // gains this close together are shown as one, so a crowd's fall is a single number
        const float GainTime = 1.6f, LevelUpTime = 3.5f;

        static bool siegeHeroListening;
        static int siegeGain, siegeLevelShown;
        static float siegeGainFrom = -999f, siegeGainAt = -999f, siegeLevelUpAt = -999f;
        static string siegeLevelUpTitle, siegeLevelUpLine;

        static bool IsMine(SiegeHero hero) => NetPlayer.Local != null && hero.gameObject == NetPlayer.Local.gameObject;

        static void OnSiegeGained(SiegeHero hero, int gold, int xp)
        {
            if (gold <= 0 || !IsMine(hero)) return;
            if (Time.time - siegeGainAt > GainGather)
            {
                siegeGain = 0;
                siegeGainFrom = Time.time;
            }
            siegeGain += gold;
            siegeGainAt = Time.time;
        }

        static void OnSiegeLevelledUp(SiegeHero hero, int level)
        {
            if (!IsMine(hero)) return;
            // A boss can be worth more than one level: the line names what all of them gave.
            int before = Mathf.Min(siegeLevelShown, level - 1);
            siegeLevelUpTitle = $"LEVEL {level}";
            int points = level - before;
            // Two lines: a single one would run into the side panels at 4:3.
            siegeLevelUpLine = $"+{Plural(points, "ability point")}, {SiegeLevels.Describe(points, hero.Primary, "\n")}";
            siegeLevelUpAt = Time.time;
            siegeLevelShown = level;
        }

        void DrawSiegeHero(float w, float h, SiegeGame game)
        {
            if (!siegeHeroListening)
            {
                siegeHeroListening = true;
                SiegeHero.Gained += OnSiegeGained;
                SiegeHero.LevelledUp += OnSiegeLevelledUp;
            }
            SiegeHero hero = NetPlayer.Local != null ? SiegeHero.Of(NetPlayer.Local.gameObject) : null;
            if (hero == null) return;
            siegeLevelShown = hero.Level;

            Rect r = SiegeHeroPanel;
            Frame(r, new Color(0.05f, 0.05f, 0.07f, 0.82f), DarkGold, 2f);
            float x = r.x + 14f, across = r.width - 28f;
            string gold = hero.Gold.ToString();
            SiegeLabel(new Rect(x, r.y + 4f, across, 32f), "GOLD", 22, Gold, TextAnchor.MiddleLeft);
            SiegeLabel(new Rect(x, r.y + 4f, across, 32f), gold, 26, Gold, TextAnchor.MiddleRight);
            Rect(new Rect(x, r.y + 37f, across, 1f), DarkGold);

            for (int i = 0; i < SiegeAttributes.Count; i++)
            {
                Rect cell = AttributeCell(i);
                DrawAttribute(cell, hero, i);
                if (i > 0) Rect(new Rect(cell.x - 2f, cell.y + 5f, 1f, cell.height - 8f), DarkGold);
            }
            siegeAttributesFrame = Time.frameCount;
            Rect(new Rect(x, r.y + 97f, across, 1f), DarkGold);

            SiegeStats s = hero.Stats;
            float y = r.y + 101f;
            Bonus("LMB damage", s.AttackDamage, "+");
            Bonus("Ability damage", s.AbilityDamage, "+");
            Bonus("Attack speed", s.AttackSpeed, hero.AtMaxAttackSpeed ? "MAX  +" : "+");
            Bonus("Critical chance", s.CriticalChance, "+");
            Bonus("Damage taken", Mathf.Min(SiegeHero.MaxArmour, s.Armour), "-");
            Bonus("Cooldowns", Mathf.Min(SiegeHero.MaxCooldownReduction, s.CooldownReduction), "-");
            Bonus("Movement speed", s.MoveSpeed, "+");

            DrawSiegeGain(r);
            DrawSiegeLevelUp(w);
            DrawAttributeTip(r, hero);

            // A row without a bonus stays, dimmed, so every number keeps its place.
            void Bonus(string stat, float share, string sign)
            {
                bool none = Percent(share) == 0;
                var row = new Rect(x, y, across, 20f);
                SiegeLabel(row, stat, 16, none ? new Color(0.5f, 0.48f, 0.45f) : SiegeMuted, TextAnchor.MiddleLeft, false);
                SiegeLabel(row, none ? "0%" : $"{sign}{Percent(share)}%", 16, none ? new Color(0.5f, 0.48f, 0.45f) : SiegeText, TextAnchor.MiddleRight);
                y += 20f;
            }
        }

        // --- Attributes ---------------------------------------------------------------------------------------------------

        static readonly Color AttributeValue = new Color(1f, 0.86f, 0.5f); // the primary one's
        static int siegeAttributesFrame = -1; // when the panel was last drawn: cards can take its place

        // Side by side under the gold, in 1080p units like everything here.
        static Rect AttributeCell(int attribute)
        {
            float width = (SiegeHeroPanel.width - 20f) / SiegeAttributes.Count;
            return new Rect(SiegeHeroPanel.x + 10f + attribute * width, SiegeHeroPanel.y + 42f, width, 52f);
        }

        // Nearer to its own number than to the next one.
        static Rect AttributePlus(Rect cell) => new Rect(cell.xMax - 37f, cell.y + 21f, 27f, 27f);

        // The attribute whose plus is at this point (1080p units), if the panel is on screen.
        public static bool SiegeAttributeAt(Vector2 point, out int attribute)
        {
            for (attribute = 0; attribute < SiegeAttributes.Count; attribute++)
                if (AttributePlus(AttributeCell(attribute)).Contains(point)) return siegeAttributesFrame >= Time.frameCount - 1;
            return false;
        }

        // Its short name over its points, the primary one in gold, and a plus while an ability point can go into it.
        void DrawAttribute(Rect cell, SiegeHero hero, int attribute)
        {
            bool primary = (int)hero.Primary == attribute;
            SiegeLabel(new Rect(cell.x + 4f, cell.y + 2f, cell.width - 8f, 18f), SiegeAttributes.Short[attribute], 14, primary ? Gold : SiegeMuted, TextAnchor.MiddleLeft);
            SiegeFit(new Rect(cell.x + 4f, cell.y + 19f, cell.width - 38f, 30f), hero.PointsOf(attribute).ToString(), 24, primary ? AttributeValue : SiegeText, TextAnchor.MiddleLeft);
            Rect plus = AttributePlus(cell);
            if (Event.current.type == EventType.Repaint && hero.CanLearn(SiegeAttributes.SlotOf(attribute)) && hero.TryGetComponent(out PlayerHud hud))
                hud.DrawPlus(plus, plus.Contains(Event.current.mousePosition));
        }

        // What the attribute under the pointer gives, now and with its next rank. Beside the panel.
        void DrawAttributeTip(Rect panel, SiegeHero hero)
        {
            if (!Cursor.visible || menuOpen) return;
            for (int i = 0; i < SiegeAttributes.Count; i++)
            {
                if (!AttributeCell(i).Contains(Event.current.mousePosition)) continue;
                int slot = SiegeAttributes.SlotOf(i);
                bool primary = (int)hero.Primary == i;
                string next = hero.DescribeNext(slot), worth = AttributeWorth(hero, i);
                float text = next.Length > 110 ? 58f : 40f; // two numbers and what a rank requires take a third line
                var tip = new Rect(panel.xMax + 14f, panel.y, 400f, (hero.CanLearn(slot) ? 118f : 94f) + text);
                Frame(tip, new Color(0.04f, 0.05f, 0.08f, 0.98f), primary ? Gold : DarkGold, 2f);
                float x = tip.x + 14f, across = tip.width - 28f;
                SiegeLabel(new Rect(x, tip.y + 8f, across, 28f), $"{SiegeAttributes.Names[i]} {hero.PointsOf(i)}", 23, primary ? AttributeValue : SiegeText, TextAnchor.MiddleLeft);
                if (hero.RankOf(slot) > 0) SiegeLabel(new Rect(x, tip.y + 8f, across, 28f), $"RANK {hero.RankOf(slot)}", 15, SiegeMuted, TextAnchor.MiddleRight);
                int size = 17;
                while (size > 12 && SiegeWidth(worth, size, false) > across) size--;
                SiegeLabel(new Rect(x, tip.y + 38f, across, 24f), worth, size, SiegeText, TextAnchor.MiddleLeft, false);
                string sources = $"{(primary ? "Primary attribute: " : "")}+{SiegeAttributes.PerLevel(i, hero.Primary)} per level";
                if (hero.ItemPoints(i) > 0) sources += $", +{hero.ItemPoints(i)} from equipment";
                SiegeLabel(new Rect(x, tip.y + 62f, across, 22f), sources, 15, SiegeMuted, TextAnchor.MiddleLeft, false);
                SiegeParagraph(new Rect(x, tip.y + 88f, across, text), next, 16, 12, Gold);
                if (hero.CanLearn(slot)) SiegeLabel(new Rect(x, tip.yMax - 30f, across, 22f), $"Alt or Ctrl + {i + 1} spends an ability point on it.", 15, SiegeMuted, TextAnchor.MiddleLeft, false);
                return;
            }
        }

        static string AttributeWorth(SiegeHero hero, int attribute)
        {
            SiegeStats gives = SiegeAttributes.Worth(attribute, hero.PointsOf(attribute) - hero.ItemPoints(attribute), hero.Primary);
            gives.AttackSpeed = Mathf.Min(gives.AttackSpeed, SiegeAttributes.MaxGrownAttackSpeed(hero.Primary));
            gives += SiegeAttributes.Worth(attribute, hero.ItemPoints(attribute), hero.Primary);
            gives.AttackSpeed = Mathf.Min(gives.AttackSpeed, SiegeHero.MaxAttackSpeed);
            string worth = SiegeStatKind.Describe(gives);
            if (worth.Length > 0) return worth;
            string raises = SiegeAttributes.DescribeRaises(attribute, hero.Primary);
            return char.ToUpperInvariant(raises[0]) + raises.Substring(1);
        }

        // Rises out of the panel beside the gold it was added to.
        void DrawSiegeGain(Rect panel)
        {
            float idle = Time.time - siegeGainAt;
            if (idle > GainTime) return;
            float alpha = Mathf.Clamp01((GainTime - idle) / 0.6f), rise = Mathf.Min(1f, (Time.time - siegeGainFrom) / 0.25f) * 8f + idle * 14f;
            string text = $"+{siegeGain}";
            float width = SiegeWidth(text, 28) + 8f;
            SiegeWorldLabel(new Rect(panel.xMax - 10f - width, panel.y - 28f - rise, width, 34f), text, 28, new Color(1f, 0.86f, 0.4f, alpha));
        }

        // Below the middle of the screen, where the hero is: clear of the banners above and of the countdown after a fall.
        void DrawSiegeLevelUp(float w)
        {
            float age = Time.time - siegeLevelUpAt;
            if (age > LevelUpTime) return;
            float alpha = Mathf.Min(Mathf.Clamp01(age / 0.12f), Mathf.Clamp01((LevelUpTime - age) / 0.6f));
            int size = Mathf.RoundToInt(Mathf.Lerp(62f, 46f, Mathf.Clamp01(age / 0.2f)));
            SiegeWorldLabel(new Rect(w * 0.5f - 500f, 612f, 1000f, 70f), siegeLevelUpTitle, size, new Color(1f, 0.86f, 0.4f, alpha));
            SiegeWorldLabel(new Rect(w * 0.5f - 380f, 672f, 760f, 56f), siegeLevelUpLine, 21, new Color(1f, 1f, 1f, alpha));
        }
    }
}
