using System.Collections.Generic;
using Anathema.Combat;
using Anathema.Upgrades;
using UnityEngine;

namespace Anathema.Abilities.Neth
{
    // Shared pieces of Neth's kit: wisp colours, melee cone hits, the venom passive and the
    // bonus from Hollow Step.
    public static class NethKit
    {
        public static readonly Color Baleflame = new Color(0.31f, 1f, 0.78f, 0.9f);
        public static readonly Color BaleflameBright = new Color(0.74f, 1f, 0.74f, 0.95f);
        public static readonly Color Shadow = new Color(0.035f, 0.17f, 0.15f, 0.9f);

        // Hunter's Venom (part of his blades, not his passive): every Neth attack hits poisoned enemies this much harder.
        public const float VenomBonus = 0.1f;

        // Any strike thrown out of Night Shroud briefly stuns what it hits (Venom Cut has its own, longer stun).
        public const float StealthStrikeStun = 0.5f;

        // Hunter's Patience raises the bonus. (Judged on the owner's machine, which only knows whether a target is
        // poisoned, not how many stacks it carries.)
        public static float VenomScale(GameObject neth, Health target)
        {
            if (target == null || !Poisoned.IsPoisoned(target.gameObject)) return 1f;
            bool patient = UpgradeState.Has(neth, NethUpgrade.HuntersPatience);
            return 1f + (patient ? NethUpgrade.HuntersPatienceVenomBonus : VenomBonus);
        }

        // Called by every attack when it strikes: reveals the Neth and spends a waiting Hollow Step bonus.
        // Returns the flat bonus damage to add to this attack (0 if none) and whether it came out of stealth.
        public static float BeginStrike(GameObject neth, out bool fromStealth)
        {
            fromStealth = Stealthed.Break(neth);
            // A strike out of an Blindside counts as a strike from stealth even once the brief vanish has ended.
            var riposte = neth.GetComponent<Blindside>();
            if (riposte != null && riposte.ConsumeShadowStrike()) fromStealth = true;
            var jump = neth.GetComponent<HollowStep>();
            return jump != null ? jump.ConsumeBonus() : 0f;
        }

        // Path of Venom: poison stacks that a strike empowered by Hollow Step lays on top of its own (`jumpBonus` is what
        // BeginStrike returned).
        public static int JumpVenomStacks(GameObject neth, float jumpBonus) =>
            jumpBonus > 0f && UpgradeState.Has(neth, NethUpgrade.PathOfVenom) ? NethUpgrade.PathOfVenomStacks : 0;

        // The same, as part of a hit that carries no poison of its own.
        public static Hit WithJumpVenom(GameObject neth, float jumpBonus, Hit hit)
        {
            int stacks = JumpVenomStacks(neth, jumpBonus);
            return stacks > 0 ? hit.WithPoison(stacks, NethUpgrade.PathOfVenomDamagePerSecond, NethUpgrade.PathOfVenomSeconds) : hit;
        }

        static readonly Collider[] hitBuffer = new Collider[256];
        static readonly List<Health> foundBuffer = new List<Health>();

        // Living enemies with any part inside the cone. The list is reused; copy it if you keep it.
        public static List<Health> EnemiesInCone(Health self, Vector3 origin, Vector3 aim, float reach, float arc)
        {
            var found = foundBuffer;
            found.Clear();
            int count = Physics.OverlapSphereNonAlloc(origin + Vector3.up, reach, hitBuffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider c = hitBuffer[i];
                Health target = c.GetComponentInParent<Health>();
                if (target == null || target == self || target.Team == self.Team || target.IsDead || found.Contains(target)) continue;

                Vector3 to = c.ClosestPoint(origin) - origin;
                to.y = 0f;
                if (to.sqrMagnitude > 0.0001f && Vector3.Angle(aim, to) > arc * 0.5f) continue;
                found.Add(target);
            }
            return found;
        }

        public static Vector3 FlatAim(Vector3 aim, Transform fallback)
        {
            aim.y = 0f;
            return aim.sqrMagnitude < 0.0001f ? fallback.forward : aim.normalized;
        }
    }
}
