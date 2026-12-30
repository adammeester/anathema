namespace Anathema.Siege
{
    // What a hero gains during a run, from levels and from equipment. Every field is a bonus on top of the champion's own
    // numbers and they simply add up: two items with 0.1 attack damage make +20%. Critical chance comes from equipment alone.
    public struct SiegeStats
    {
        // Points of an attribute, as items have them. They do nothing until SiegeAttributes.Effects turns them into the rest.
        public float Strength, Agility, Intelligence;

        public float Health;            // maximum health, in points
        public float AttackDamage;      // share added to the basic attack's damage (LMB)
        public float AbilityDamage;     // share added to every other source of damage, and to healing done
        public float AttackSpeed;       // share added to the basic attack's rate
        public float CriticalChance;    // how likely a basic hit is a critical one; see SiegeHero.CriticalScale
        public float Armour;            // share of incoming damage ignored; see SiegeHero.MaxArmour
        public float CooldownReduction; // share taken off the cooldown of everything but the basic attack
        public float MoveSpeed;         // share added to movement speed

        public static SiegeStats operator +(SiegeStats a, SiegeStats b) => new SiegeStats
        {
            Strength = a.Strength + b.Strength,
            Agility = a.Agility + b.Agility,
            Intelligence = a.Intelligence + b.Intelligence,
            Health = a.Health + b.Health,
            AttackDamage = a.AttackDamage + b.AttackDamage,
            AbilityDamage = a.AbilityDamage + b.AbilityDamage,
            AttackSpeed = a.AttackSpeed + b.AttackSpeed,
            CriticalChance = a.CriticalChance + b.CriticalChance,
            Armour = a.Armour + b.Armour,
            CooldownReduction = a.CooldownReduction + b.CooldownReduction,
            MoveSpeed = a.MoveSpeed + b.MoveSpeed,
        };

        public static SiegeStats operator *(SiegeStats a, float n) => new SiegeStats
        {
            Strength = a.Strength * n,
            Agility = a.Agility * n,
            Intelligence = a.Intelligence * n,
            Health = a.Health * n,
            AttackDamage = a.AttackDamage * n,
            AbilityDamage = a.AbilityDamage * n,
            AttackSpeed = a.AttackSpeed * n,
            CriticalChance = a.CriticalChance * n,
            Armour = a.Armour * n,
            CooldownReduction = a.CooldownReduction * n,
            MoveSpeed = a.MoveSpeed * n,
        };
    }
}
