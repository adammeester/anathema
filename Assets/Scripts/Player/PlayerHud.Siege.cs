using Anathema.Siege;
using UnityEngine;

namespace Anathema.Player
{
    // What a Siege run adds to the HUD: the experience bar under the ability bar, with the level on a badge at its left end.
    // The ability, health and energy bars move up to make room for it; without a run they stay where they are.
    public partial class PlayerHud
    {
        // In 1080p pixels. The lift keeps the passive's stacks, the highest thing above the slots, within the bottom 230.
        const float XpLift = 36f;
        const float XpBarHeight = 18f, XpBarCentre = 26f; // the centre's height above the screen's bottom edge
        const float BadgeRadius = 30f, BadgeCentre = 34f, BadgeOffset = 26f; // it sits in the notch between the health bar and the first slot
        const float XpHold = 0.3f;        // what was just earned stays bright this long before the bar takes it in
        const float LevelFlashTime = 0.9f;

        static readonly Color XpColor = new Color(0.50f, 0.30f, 0.88f);
        static readonly Color XpNewColor = new Color(0.86f, 0.76f, 1f);

        SiegeHero siege;                  // only during a run
        float xpSeen, xpShown;            // levels, with the share of the next one: where the bar is going, and where it is
        float xpGainAt = -10f, levelUpAt = -10f;
        int levelSeen;

        // Everything at the bottom moves up by XpLift during a run.
        bool InSiege => siege != null || TryGetComponent(out siege);

        void FollowXp()
        {
            float now = siege.Level + siege.LevelProgress;
            if (levelSeen == 0 || now < xpSeen - 0.0001f) xpShown = now; // the HUD's first look at this run
            else if (now > xpSeen + 0.0001f) xpGainAt = Time.time;
            if (levelSeen > 0 && siege.Level > levelSeen)
            {
                levelUpAt = Time.time;
                xpShown = siege.Level; // a new level starts with an empty bar, and all that is in it is new
            }
            xpSeen = now;
            levelSeen = siege.Level;
            if (Time.time - xpGainAt > XpHold) xpShown = Mathf.MoveTowards(xpShown, now, Time.deltaTime * Mathf.Max(0.5f, (now - xpShown) * 4f));
        }

        public static Rect XpRect(float width, float height, bool[] ultimates)
        {
            float s = height / 1080f, w = AbilityWidth(ultimates) * s;
            return new Rect((width - w) * 0.5f, height - (XpBarCentre + XpBarHeight * 0.5f) * s, w, XpBarHeight * s);
        }

        void DrawXpBar(float width)
        {
            if (siege == null)
            {
                levelSeen = 0;
                return;
            }
            if (Event.current.type != EventType.Repaint) return;
            FollowXp();

            float k = XpBarHeight * 0.5f * scale / HudArt.BarHalfHeight;
            art.PrepareXp(k, width / k, BadgeRadius * scale / HudArt.BadgeRadius);

            Rect r = XpRect(Screen.width, Screen.height, Ultimates);
            var anchor = new Vector2(r.x, r.center.y);
            Rect mask = art.XpMask.Place(anchor, k);
            float shown = Mathf.Clamp01(xpShown - siege.Level), full = siege.LevelProgress;
            float fresh = 1f - Mathf.Clamp01((Time.time - xpGainAt) / 0.5f), levelled = 1f - Mathf.Clamp01((Time.time - levelUpAt) / LevelFlashTime);
            DrawArt(art.XpMask, anchor, k, new Color(0.05f, 0.04f, 0.06f, 1f));
            DrawArtPart(art.XpMask.Tex, mask, FillRect(r, full, true), Color.Lerp(XpNewColor, Color.white, fresh));
            DrawArtPart(art.XpMask.Tex, mask, FillRect(r, shown, true), Color.Lerp(XpColor, XpNewColor, 0.35f * fresh));
            DrawArtPart(art.XpSheen.Tex, mask, FillRect(r, full, true), Color.white);
            for (int i = 1; i < 10; i++) DrawRect(new Rect(r.x + r.width * i / 10f - scale, r.y, 2f * scale, r.height), new Color(0f, 0f, 0f, 0.55f));
            if (levelled > 0f) DrawArt(art.XpMask, anchor, k, new Color(1f, 0.93f, 0.7f, levelled * levelled));
            DrawArt(art.XpFrame, anchor, k, Color.white);
            DrawText(new Rect(r.x, r.y - 6f * scale, r.width, r.height + 12f * scale),
                siege.Level >= SiegeLevels.MaxLevel ? "MAX LEVEL" : $"{SiegeLevels.Into(siege.Xp)} / {SiegeLevels.Cost(siege.Level)} XP",
                Mathf.RoundToInt(16f * scale), FontStyle.Bold, Color.white);

            DrawLevelBadge(BadgeRect(Screen.width, Screen.height, Ultimates).center, levelled);
        }

        // Swells and shines on a new level, then settles.
        void DrawLevelBadge(Vector2 centre, float levelled)
        {
            float k = art.BadgeK, swell = 1f + 0.35f * levelled * levelled;
            Color previous = GUI.color;
            if (levelled > 0f)
            {
                GUI.color = new Color(1f, 0.85f, 0.45f, levelled);
                GUI.DrawTexture(ArtRect(art.UltGlow, centre, k * 0.75f * (1.4f + 0.6f * (1f - levelled))), art.UltGlow.Tex);
                GUI.color = previous;
            }
            GUI.DrawTexture(ArtRect(art.LevelBadge, centre, k * swell), art.LevelBadge.Tex);
            float half = BadgeRadius * scale;
            DrawText(new Rect(centre.x - half, centre.y - half, half * 2f, half * 2f), siege.Level.ToString(),
                Mathf.RoundToInt(30f * scale * swell), FontStyle.Bold, Color.Lerp(new Color(1f, 0.88f, 0.55f), Color.white, levelled));
        }
    }
}
