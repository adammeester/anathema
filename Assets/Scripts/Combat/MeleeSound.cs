using UnityEngine;

namespace Anathema.Combat
{
    // The sounds every melee attack shares, played when the swing happens. Blades cut (or whoosh through empty air
    // when the swing connects with nobody) and thud into whoever they hit; chain weapons rev through the swing and
    // grind into flesh. Only the attacker's own machine knows whether a swing connected, so other machines hear the cut.
    public static class MeleeSound
    {
        // A blade swing: the cut if it connected, the whoosh of a miss if not.
        public static void Swing(bool connected, float volume = 0.5f, float pitchMin = 0.92f, float pitchMax = 1.08f, Vector3? at = null)
        {
            if (connected) Slash(volume, pitchMin, pitchMax, at: at);
            else Sfx.PlayAt(Sfx.MeleeMiss, at, volume * 0.9f, pitchMin, pitchMax);
        }

        public static void Slash(float volume = 0.5f, float pitchMin = 0.92f, float pitchMax = 1.08f, Vector3? at = null)
        {
            Sfx.PlayAt(Sfx.Either(Sfx.MeleeSlash, Sfx.MeleeSlash2), at, volume, pitchMin, pitchMax);
        }

        // The blow landing on `hits` targets: a little louder with more of them.
        public static void Impact(int hits = 1, Vector3? at = null)
        {
            if (hits <= 0) return;
            Sfx.PlayAt(Sfx.MeleeImpact, at, UnityEngine.Mathf.Min(0.3f + 0.06f * hits, 0.5f), 0.9f, 1.1f);
        }

        // A chainaxe or eviscerator swing. `maxSeconds` cuts the rev short for fast, repeated swings.
        public static void ChainSwing(float volume = 0.45f, float pitchMin = 0.94f, float pitchMax = 1.06f, float maxSeconds = 0.9f, Vector3? at = null)
        {
            Sfx.PlayAt(Sfx.Either(Sfx.ChainswordSwing, Sfx.ChainswordSwing2), at, volume, pitchMin, pitchMax, maxSeconds);
        }

        // Chain teeth biting into a target.
        public static void ChainImpact(float volume = 0.4f, Vector3? at = null)
        {
            Sfx.PlayAt(Sfx.ChainswordImpact, at, volume, 0.92f, 1.08f, 0.8f);
        }

        // A power weapon swing (the Sanguinary Guard's power sword): a clean blade cut over the brief, high crackle of
        // its power field.
        public static void PowerSwing(float volume = 0.45f, float pitchMin = 0.92f, float pitchMax = 1.08f, Vector3? at = null)
        {
            Slash(volume, pitchMin, pitchMax, at: at);
            Sfx.PlayAt(Sfx.ElectricShock, at, volume * 0.35f, 1.25f, 1.4f, 0.25f);
        }

        // A power blade biting in: the blow landing, and the field discharging into the target.
        public static void PowerImpact(float volume = 0.4f, Vector3? at = null)
        {
            Sfx.PlayAt(Sfx.MeleeImpact, at, volume, 0.92f, 1.08f);
            Sfx.PlayAt(Sfx.Either(Sfx.ElectricShock, Sfx.TeleportCrackle), at, volume * 0.45f, 1.1f, 1.25f, 0.35f);
        }
    }
}
