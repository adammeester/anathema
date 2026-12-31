using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.Ilyra
{
    // Ilyra's passive, Woundkeeper. Pain borne for others becomes faith:
    //   - damage she takes for an ally (Heartstring, Last Light) gives her energy;
    //   - it also builds Faith stacks (see Faith), each making everything she does to enemies hit harder and cutting
    //     the damage she takes (the shared pain included).
    public static class Woundkeeper
    {
        // Energy per point of damage she takes for an ally.
        public const float EnergyPerSharedDamage = 0.5f;

        // Multiplier for the damage of her abilities: +6% per Faith stack (the reduction is in Faith itself).
        public static float DamageScale(Health ilyra)
        {
            if (ilyra == null || ilyra.IsDead) return 1f;
            var faith = ilyra.GetComponent<Faith>();
            return faith != null ? 1f + Faith.BonusPerStack * faith.Stacks : 1f;
        }

        public static float Scale(Health ilyra, float damage) => damage * DamageScale(ilyra);

        // Her machine: she just carried `damage` for an ally. Energy and Faith.
        public static void OnShared(GameObject ilyra, Energy energy, float damage)
        {
            if (damage <= 0f) return;
            if (energy != null) energy.Gain(damage * EnergyPerSharedDamage);
            Faith.For(ilyra).AddShared(damage);
        }
    }
}
