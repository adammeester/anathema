using Anathema.Siege;
using UnityEngine;

namespace Anathema.Net
{
    // Siege: this player's gold and bonuses, on the left edge; what was just earned floats up beside the gold, and a new
    // level says in the middle of the screen what it gave. Level and experience are PlayerHud's, under the ability bar.
    public partial class NetGame
    {
        static readonly Rect SiegeHeroPanel = new Rect(26f, 664f, 250f, 166f); // clear of the labels on the pointers beside it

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

            SiegeStats s = hero.Stats;
            float y = r.y + 41f;
            Bonus("LMB damage", s.AttackDamage, "+");
            Bonus("Ability damage", s.AbilityDamage, "+");
            Bonus("Attack speed", Mathf.Min(SiegeHero.MaxAttackSpeed, s.AttackSpeed), "+");
            Bonus("Damage taken", Mathf.Min(SiegeHero.MaxArmour, s.Armour), "-");
            Bonus("Cooldowns", Mathf.Min(SiegeHero.MaxCooldownReduction, s.CooldownReduction), "-");
            Bonus("Movement speed", s.MoveSpeed, "+");

            DrawSiegeGain(r);
            DrawSiegeLevelUp(w);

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
