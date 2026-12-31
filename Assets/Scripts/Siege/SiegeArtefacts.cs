using System;
using System.Collections.Generic;
using Anathema.Combat;
using C = Anathema.Siege.SiegeItemCatalog;

namespace Anathema.Siege
{
    // The items only a duel can win. Before each duel whoever fights in it names one of its three to fight for, and winning gives
    // that one: so a run brings two artefacts at most, one of each set. They are in the catalogue like everything else that is worn,
    // but have places of their own, which the shop neither fills nor empties.
    public static class SiegeArtefacts
    {
        static readonly int[] First = { C.Skybreaker, C.RingOfCommand, C.AnsweringShield };
        static readonly int[] Second = { C.HornOfEchoes, C.UndyingMask, C.WellspringOrb };

        // Catalogue ids of what the winner of this duel can choose from.
        public static IReadOnlyList<int> Prizes(SiegeEventKind kind) =>
            kind == SiegeEventKind.Duel || kind == SiegeEventKind.Versus ? First : kind == SiegeEventKind.Mirror || kind == SiegeEventKind.FinalVersus ? Second : Array.Empty<int>();

        // Server: puts an artefact on a hero, in the first of their places that is free. Nothing comes off for it: there are as
        // many places as duels, and one that is worn already isn't given again.
        public static void Give(SiegeHero hero, int id)
        {
            SiegeItem item = C.Get(id);
            if (hero == null || item == null || !item.Artefact || hero.Items.Wears(id)) return;
            for (int place = 0; place < SiegeInventory.Places.Length; place++)
            {
                if (SiegeInventory.Places[place] != SiegeItemSlot.Artefact || hero.Items.At(place) != null) continue;
                hero.Items.Put(place, id);
                hero.Changed();
                return;
            }
        }
    }

    // The numbers behind what artefacts do; their texts are written from them, and SiegeTrinkets carries them out. Their damage
    // and healing count as ability damage and healing, like every item's.
    //
    // What they are measured against: the first three against what a finished item of tier 3 does beside its numbers, the other
    // three against a unique one's.
    public static class SiegeArtefactTuning
    {
        // Skybreaker: 150 damage every 4 s to five enemies. The Tempest Blade does 136 to four of them every five attacks. What
        // is about to die makes the bolt go further, so it is at its best in a crowd that has been worn down.
        public const int SkyStrikes = 5;
        public const float SkyDamage = 30f, SkyGap = 4f, SkyReach = 6f;
        public const float SkyStep = 0.09f; // between one enemy and the next, so the eye can follow it

        // Ring of Command: for everyone near the wearer. Two rings give what one does.
        public const float CommandRadius = 10f, CommandDamage = 0.1f, CommandGuard = 0.08f, CommandSpeed = 0.08f;

        // Answering Shield: grows with the enemies it answers, whose damage rises faster than their health.
        public const float AnswerGap = 8f, AnswerTimes = 3f;

        // Horn of Echoes. The gap is the time it listens for, so no ability is counted twice and nothing is left out.
        public const float EchoSeconds = 1f, EchoShare = 0.4f, EchoRadius = 4f;

        // Undying Mask. The immunity is the last stand's own (Health.LastStand).
        public const float MaskHealth = 0.5f, MaskDamage = 150f, MaskRadius = 7f, MaskThrow = 5f;

        // Wellspring Orb: an ultimate is ten sparks, an EX three to five.
        public const int SparkEnergy = 10;
        public const float SparkDamage = 40f, SparkHeal = 4f, SparkRadius = 10f;
        public const float SparkStep = 0.07f;

        public static string Describe(int item)
        {
            switch (item)
            {
                case C.Skybreaker:
                    return $"Every {N(SkyGap)} s, an LMB hit releases lightning that strikes the target and jumps on from enemy to enemy, up to {N(SkyReach)} m at a time and within {SiegeReach.Words}: "
                        + $"{SkyStrikes} strikes of {N(SkyDamage)} damage, one for each enemy. A strike that kills does not count towards the {SkyStrikes}.";
                case C.RingOfCommand:
                    return $"You and allies within {N(CommandRadius)} m of you deal {P(CommandDamage)} more damage and have {P(CommandGuard)} additional damage reduction and {P(CommandSpeed)} additional movement speed. "
                        + "Two of these rings do not add up.";
                case C.AnsweringShield:
                    return $"Every {N(AnswerGap)} s, the next hit on you deals no damage, and whoever dealt it takes {N(AnswerTimes)} times the damage you would have taken.";
                case C.HornOfEchoes:
                    return $"{N(EchoSeconds)} s after abilities other than LMB deal damage, whoever took the most takes {P(EchoShare)} of it again, as does every enemy within {N(EchoRadius)} m. "
                        + $"Healing you give is repeated in the same way, around whoever received the most.";
                case C.UndyingMask:
                    return $"Once per wave, a hit that would kill you leaves you with {P(MaskHealth)} of your maximum health instead and immune to damage for {N(Health.LastStandSeconds)} s. "
                        + $"Enemies within {N(MaskRadius)} m take {N(MaskDamage)} damage and are thrown back {N(MaskThrow)} m.";
                case C.WellspringOrb:
                    return $"For every {SparkEnergy} energy you spend, a spark deals {N(SparkDamage)} damage to an enemy within {N(SparkRadius)} m and restores {N(SparkHeal)} healable health to you and allies in that range.";
                default: return "";
            }

            static string N(float value) => SiegeBoonCatalog.N(value);
            static string P(float share) => SiegeBoonCatalog.P(share);
        }
    }
}
