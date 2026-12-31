using Anathema.Abilities;
using Anathema.Siege;
using UnityEngine;

namespace Anathema.Player
{
    // Learning abilities during a Siege run: rank pips under each icon, a padlock on what isn't learned, and, while there is
    // an ability point to spend, a plus above every ability that can take it. SiegeHero reads the keys and the clicks.
    public partial class PlayerHud
    {
        // In 1080p pixels.
        const float PlusSize = 30f, PlusCentre = 21f;   // the plus sits over the frame's top spike, below the passive's stacks
        const float PipStep = 13f, PipRowHeight = 14f, PipRowCentre = 21f; // under the skull, clear of the experience bar
        const float PointsWidth = 176f, PointsHeight = 26f;
        const float LearnFlashTime = 0.7f;

        static readonly Color PlusGlow = new Color(1f, 0.78f, 0.30f);

        // --- Where things go (functions of the screen's size alone, like SlotRects) -------------------------------------------

        public static Rect PlusRect(Rect slot)
        {
            float s = slot.width / SlotSize;
            return Around(new Vector2(slot.center.x, slot.y - PlusCentre * s), PlusSize * s, PlusSize * s);
        }

        public static Rect PipRow(Rect slot, int pips)
        {
            float s = slot.width / SlotSize;
            return Around(new Vector2(slot.center.x, slot.yMax + PipRowCentre * s), (pips * PipStep + 8f) * s, PipRowHeight * s);
        }

        // Inside the slot's round interior: the padlock, and the hero level it opens at.
        public static Rect LockLevelRect(Rect slot) => new Rect(slot.x + slot.width * 0.1f, slot.y + slot.height * 0.60f, slot.width * 0.8f, slot.height * 0.22f);

        public static Rect BadgeRect(float width, float height, bool[] ultimates)
        {
            float s = height / 1080f;
            return Around(new Vector2(width * 0.5f - (AbilityWidth(ultimates) * 0.5f + BadgeOffset) * s, height - BadgeCentre * s), BadgeRadius * 2f * s, BadgeRadius * 2f * s);
        }

        // The unspent points, left of the level badge and under the health bar's frame.
        public static Rect PointsRect(float width, float height, bool[] ultimates)
        {
            float s = height / 1080f;
            Rect badge = BadgeRect(width, height, ultimates);
            return new Rect(badge.x - (8f + PointsWidth) * s, height - (16f + PointsHeight) * s, PointsWidth * s, PointsHeight * s);
        }

        // "Choose your first ability", above the passive's stacks.
        public static Rect FirstPointRect(float width, float height)
        {
            float s = height / 1080f;
            return new Rect(width * 0.5f - 300f * s, 792f * s, 600f * s, 56f * s);
        }

        static Rect Around(Vector2 centre, float w, float h) => new Rect(centre.x - w * 0.5f, centre.y - h * 0.5f, w, h);

        // --- What is under the pointer ----------------------------------------------------------------------------------------

        // What the pointer is on the plus of: a key (an index into SiegeRanks.Slots) or an attribute (SiegeAttributes.SlotOf).
        public bool PointerOnLearnButton(out int slot)
        {
            Vector3 mouse = Input.mousePosition;
            var point = new Vector2(mouse.x, Screen.height - mouse.y);
            if (LearnButtonAt(point, Screen.width, Screen.height, out slot)) return true;
            if (!InSiege || !Net.NetGame.SiegeAttributeAt(point * (1080f / Screen.height), out int attribute) || !siege.CanLearn(SiegeAttributes.SlotOf(attribute))) return false;
            slot = SiegeAttributes.SlotOf(attribute);
            return true;
        }

        public bool LearnButtonAt(Vector2 point, float width, float height, out int slot)
        {
            slot = -1;
            if (!InSiege || siege.Points == 0) return false;
            Rect[] rects = SlotRects(width, height, true, Ultimates);
            for (int i = 0; i < rects.Length; i++)
                if (PlusRect(rects[i]).Contains(point) && RankSlot(i) is int s && s >= 0 && siege.CanLearn(s))
                {
                    slot = s;
                    return true;
                }
            return false;
        }

        int[] rankSlots;

        // The key of the bar's `i`th ability in SiegeRanks.Slots, -1 for the basic attack.
        int RankSlot(int i)
        {
            rankSlots ??= System.Array.ConvertAll(abilities, a => SiegeRanks.IndexOf(SiegeBoons.SlotOf(a)));
            return rankSlots[i];
        }

        // --- Drawing ----------------------------------------------------------------------------------------------------------

        // Over the slots. Returns the ability whose plus the pointer is on, for the tooltip, or -1.
        int DrawRanks(Rect[] rects)
        {
            if (siege == null || Event.current.type != EventType.Repaint) return -1; // like the experience bar, which paints the art
            int over = -1;
            for (int i = 0; i < rects.Length; i++)
            {
                int slot = RankSlot(i);
                if (slot < 0 || !siege.HasSlot(slot)) continue;
                if (siege.RankOf(slot) == 0) DrawPadlock(rects[i], slot);
                DrawPips(rects[i], slot);
                if (!siege.CanLearn(slot)) continue;
                bool on = PlusRect(rects[i]).Contains(Event.current.mousePosition);
                DrawPlus(PlusRect(rects[i]), on);
                if (on) over = i;
            }
            DrawPoints();
            return over;
        }

        void DrawPadlock(Rect r, int slot)
        {
            float k = art.SlotK;
            bool level = siege.Level < siege.NextRankLevel(slot);
            DrawArt(art.SlotMask, r.center, k, new Color(0f, 0f, 0f, 0.35f));
            DrawArt(art.Padlock, r.center + new Vector2(0f, level ? -12f : -2f) * scale, k, Color.white);
            if (level) DrawText(LockLevelRect(r), $"LEVEL {siege.NextRankLevel(slot)}", Mathf.RoundToInt(16f * scale), FontStyle.Bold, new Color(1f, 0.88f, 0.55f));
        }

        // One gem per rank, gold for those learned. The newest one shines for a moment.
        void DrawPips(Rect r, int slot)
        {
            int max = siege.MaxRankOf(slot), rank = siege.RankOf(slot);
            Rect row = PipRow(r, max);
            DrawPill(row, rank > 0 ? Gold : DarkGold);
            float fresh = 1f - Mathf.Clamp01(siege.SinceLearned(slot) / LearnFlashTime);
            for (int i = 0; i < max; i++)
            {
                var at = new Vector2(row.center.x + (i - (max - 1) * 0.5f) * PipStep * scale, row.center.y);
                if (i == rank - 1 && fresh > 0f) DrawGlow(at, 26f * scale * (1f + fresh), new Color(1f, 0.9f, 0.6f, fresh));
                Color previous = GUI.color;
                GUI.color = i < rank ? Color.Lerp(Gold, Color.white, i == rank - 1 ? fresh : 0f) : new Color(0.12f, 0.11f, 0.10f, 1f);
                GUI.DrawTexture(ArtRect(art.Gem, at, 0.72f * scale), art.Gem.Tex);
                GUI.color = previous;
            }
        }

        // Also for the attributes' panel, which NetGame draws.
        public void DrawPlus(Rect r, bool on)
        {
            if (art == null) return;
            float pulse = 0.55f + 0.25f * Mathf.Sin(Time.time * 4.5f);
            DrawGlow(r.center, r.width * (on ? 1.5f : 1.25f), new Color(PlusGlow.r, PlusGlow.g, PlusGlow.b, on ? 1f : pulse));
            Color previous = GUI.color;
            GUI.color = on ? Color.white : new Color(0.93f, 0.93f, 0.93f, 1f);
            GUI.DrawTexture(on ? Around(r.center, r.width * 1.12f, r.height * 1.12f) : r, art.Plus.Tex);
            GUI.color = previous;
        }

        // A soft round light `size` across.
        void DrawGlow(Vector2 centre, float size, Color tint)
        {
            Color previous = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(Around(centre, size * 1.6f, size * 1.6f), art.UltGlow.Tex);
            GUI.color = previous;
        }

        void DrawPoints()
        {
            int points = siege.Points;
            if (points == 0 || (SiegeGame.Current != null && SiegeGame.Current.Finished)) return; // over: nothing left to spend them on
            Rect plate = PointsRect(Screen.width, Screen.height, Ultimates);
            DrawPill(plate, Gold);
            DrawText(plate, points == 1 ? "1 ABILITY POINT" : $"{points} ABILITY POINTS", Mathf.RoundToInt(16f * scale), FontStyle.Bold, new Color(1f, 0.88f, 0.55f));

            // Nothing learned yet: say what the point is for. Not over the notice a fallen player gets in the same place.
            if (siege.HasLearned || health.IsDead || Net.NetGame.SiegeKeysBusy) return;
            Rect prompt = FirstPointRect(Screen.width, Screen.height);
            DrawText(new Rect(prompt.x, prompt.y, prompt.width, prompt.height * 0.6f), "CHOOSE YOUR FIRST ABILITY", Mathf.RoundToInt(26f * scale), FontStyle.Bold, new Color(1f, 0.88f, 0.55f));
            DrawText(new Rect(prompt.x, prompt.y + prompt.height * 0.58f, prompt.width, prompt.height * 0.42f), "Click a plus, or press Alt and the ability's key",
                Mathf.RoundToInt(17f * scale), FontStyle.Normal, new Color(0.9f, 0.88f, 0.85f));
        }

        // --- The tooltip's part -----------------------------------------------------------------------------------------------

        string RankTag(Ability ability)
        {
            int slot = siege != null ? SiegeRanks.IndexOf(SiegeBoons.SlotOf(ability)) : -1;
            if (slot < 0) return "";
            return siege.RankOf(slot) == 0 ? "  ·  NOT LEARNED" : $"  ·  RANK {siege.RankOf(slot)} OF {siege.MaxRankOf(slot)}";
        }

        // Numbers that ranks, upgrade cards, attributes, levels or equipment have changed stand out from the champion's own.
        public const string ChangedColour = "#9FE58B";

        void AbilityTexts(Net.CharacterSelectView.AbilityInfo info, out string description, out string stats)
        {
            description = info != null && siege == null ? info.description : "";
            stats = info != null && siege == null ? info.stats : "";
            if (info != null && siege != null)
                info.Write(KitNumbers.Live(siege, info.character, info.ability, (now, own) => now == own ? now : $"<color={ChangedColour}>{now}</color>"), out description, out stats);
        }

        string RankText(Ability ability)
        {
            int slot = siege != null ? SiegeRanks.IndexOf(SiegeBoons.SlotOf(ability)) : -1;
            if (slot < 0) return "";
            string text = siege.DescribeNext(slot);
            return siege.CanLearn(slot) ? $"{text}\nAlt or Ctrl + {SiegeRanks.KeyName(slot)} spends an ability point on it." : text;
        }
    }
}
