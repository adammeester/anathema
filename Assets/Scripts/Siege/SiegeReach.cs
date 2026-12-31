using System.Collections.Generic;
using System.Reflection;
using Anathema.Abilities;
using UnityEngine;

namespace Anathema.Siege
{
    // How far from the hero an effect may strike when it looks for its enemies by itself: what is called down at the aim point
    // (lightning, stars, Skyfall), and what goes on from one enemy to the next without an end of its own (Skybreaker, Volatile
    // Remains, Wandering Curse). Without it the first kind struck wherever the cursor was and the second as far as the crowd went.
    // What has a fixed reach around the hero, or around an enemy they hit, needs none of this.
    public static class SiegeReach
    {
        // Metres, to the edge of an enemy's body. As far as any champion's LMB reaches (the Psyker's and the Grey Knight's),
        // but for the Skitarii Ranger's 22: hers goes along with it, or she would shoot at what her lightning can't strike.
        public const float Strikes = 14f;

        // For the texts, after "within".
        // Not a field: the catalogue of upgrades is built with it, and this needs the catalogue.
        public static string Words => $"{SiegeBoonCatalog.N(Strikes)} m of you, LMB range if longer";

        public static float Of(GameObject hero)
        {
            float reach = Strikes;
            foreach (Ability a in hero.GetComponents<Ability>())
                if (SiegeBoons.SlotOf(a) == "LMB" && a.GetType().GetField("range", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(a) is float range)
                    reach = Mathf.Max(reach, range);
            return reach;
        }

        public static bool Within(GameObject hero, SiegeEnemy enemy) => Flat(hero.transform.position, enemy.transform.position) <= Of(hero) + enemy.Radius;
        public static bool Within(GameObject hero, Vector3 at) => Flat(hero.transform.position, at) <= Of(hero);

        // The living enemies in the hero's range and within `radius` of where they aim, the nearest to it first. An aim beyond
        // the range counts as at its edge, that way: pointing across the map strikes the last ones in range over there.
        public static List<SiegeEnemy> NearAim(GameObject hero, Vector3 aim, float radius)
        {
            Vector3 from = hero.transform.position, to = aim - from;
            to.y = 0f;
            float reach = Of(hero);
            Vector3 centre = from + Vector3.ClampMagnitude(to, reach);
            var found = new List<SiegeEnemy>();
            foreach (SiegeEnemy e in SiegeEnemy.All)
                if (e != null && !e.Health.IsDead && Flat(e.transform.position, centre) <= radius + e.Radius
                    && Flat(e.transform.position, from) <= reach + e.Radius) found.Add(e);
            found.Sort((a, b) => Flat(a.transform.position, centre).CompareTo(Flat(b.transform.position, centre)));
            return found;
        }

        static float Flat(Vector3 a, Vector3 b)
        {
            a.y = b.y = 0f;
            return Vector3.Distance(a, b);
        }
    }
}
