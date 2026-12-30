using System;
using System.Collections.Generic;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Player;
using UnityEngine;

namespace Anathema.Siege
{
    // The second duel's opponent: the image of the champion it faces.
    //
    // It doesn't use the champion's real abilities. Those read the keyboard and mouse of the machine they run on, spend energy,
    // move a CharacterController and tell other machines about themselves as part of a player's object; and none of them marks
    // the ground, as every enemy's attack must here. It has marked blows that resemble them instead (MirrorKits).
    public static class SiegeMirror
    {
        public const float Speed = 4.8f;

        const float Seconds = 42f;
        public static float HealthOn(int wave) => Seconds * SiegeDuelist.HeroDamage(wave); // see there

        const float Larger = 1.12f; // than the champion

        // The champion fought in this arena ("Psyker"), or null when there is nobody to copy.
        public static string ChampionIn(int arena)
        {
            NetPlayer player = SiegeGame.Current != null ? SiegeGame.Current.DuellistIn(arena) : null;
            return player != null ? CharacterStats.Identify(player.gameObject) : null;
        }

        public static float Build(Transform root, int arena, out float radius, out string displayName) =>
            Build(root, ChampionIn(arena), out radius, out displayName);

        public static float Build(Transform root, string champion, out float radius, out string displayName)
        {
            radius = 0.55f;
            displayName = "Your Image";
            Transform source = null;
            if (champion != null && !NetGame.IsDedicated)
            {
                var prefab = Resources.Load<GameObject>("Net/Player_" + champion);
                if (prefab != null) source = prefab.transform.Find("Model");
            }
            if (source != null) Copy(source, root, Accent(champion));
            else BuildPlain(root);
            return 2.3f;
        }

        // The champion's model alone, as on the character screens: without the abilities and the network. What stays on it is the
        // walk, which follows how the body moves.
        static void Copy(Transform source, Transform root, Color accent)
        {
            GameObject model = UnityEngine.Object.Instantiate(source.gameObject, root);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale *= Larger;
            CharacterSelectView.HideExtraGear(model);
            foreach (MonoBehaviour script in model.GetComponentsInChildren<MonoBehaviour>(true))
                if (!(script is ProceduralWalk)) UnityEngine.Object.Destroy(script);
            foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) c.enabled = false; // would block shots
            model.AddComponent<MirrorLook>().Darken(accent);
        }

        static Color Accent(string champion)
        {
            foreach (CharacterSelectView.CharacterInfo info in CharacterSelectView.Roster)
                if (info.prefabPath.EndsWith("_" + champion)) return info.accent;
            return Glow;
        }

        static readonly Color Glow = new Color(0.55f, 0.4f, 0.95f);

        // For a server without a screen, and for whoever's champion can't be found: a dark figure of the same size.
        static void BuildPlain(Transform root)
        {
            var dark = new Color(0.12f, 0.1f, 0.18f);
            foreach (float side in new[] { -1f, 1f })
            {
                SiegeBody.Part(root, PrimitiveType.Capsule, dark, new Vector3(0.2f * side, 0.5f, 0f), new Vector3(0.28f, 0.5f, 0.3f));
                SiegeBody.Part(root, PrimitiveType.Capsule, dark * 1.4f, new Vector3(0.48f * side, 1.35f, 0.14f), new Vector3(0.22f, 0.36f, 0.22f), new Vector3(-30f, 0f, 0f));
            }
            SiegeBody.Part(root, PrimitiveType.Capsule, dark * 1.2f, new Vector3(0f, 1.35f, 0f), new Vector3(0.72f, 0.5f, 0.5f));
            SiegeBody.Part(root, PrimitiveType.Sphere, dark * 1.6f, new Vector3(0f, 2.05f, 0f), Vector3.one * 0.42f);
            SiegeBody.Part(root, PrimitiveType.Cube, Glow, new Vector3(0f, 2.07f, 0.19f), new Vector3(0.26f, 0.06f, 0.08f));
            SiegeBody.Part(root, PrimitiveType.Cube, Glow, new Vector3(0.5f, 1.1f, 0.75f), new Vector3(0.08f, 0.16f, 1.1f));
        }
    }

    // Darkens a model and lets it glow in the champion's own colour. The materials are copies, so nobody else's change, and go
    // with it.
    public class MirrorLook : MonoBehaviour
    {
        static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        readonly List<Material> own = new List<Material>();

        public void Darken(Color accent)
        {
            var copies = new Dictionary<Material, Material>();
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                Material[] materials = r.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null) continue;
                    if (!copies.TryGetValue(materials[i], out Material copy))
                    {
                        copies[materials[i]] = copy = new Material(materials[i]);
                        own.Add(copy);
                        Color was = copy.HasProperty("_Color") ? copy.color : Color.grey;
                        if (copy.HasProperty("_Color")) copy.color = new Color(was.r * 0.16f, was.g * 0.16f, was.b * 0.18f, was.a);
                        // Bright parts glow the most, so the armour's lines can still be told apart.
                        copy.EnableKeyword("_EMISSION");
                        if (copy.HasProperty(Emission)) copy.SetColor(Emission, accent * (0.12f + 0.3f * was.maxColorComponent));
                    }
                    materials[i] = copy;
                }
                r.sharedMaterials = materials;
            }
        }

        void OnDestroy()
        {
            foreach (Material m in own) if (m != null) Destroy(m);
        }
    }

    public enum MirrorKind
    {
        Cuts,   // a chain of cones; the last of it is the widest
        Shots,  // bolts down one marked line, one behind the other
        Line,   // everything on a line at once
        Cross,  // two lines through the player
        Cone,   // with Count, again and again
        Nova,   // a circle around itself; with Count, again and again
        Blasts, // circles under the player and around them, all at once
        Chase,  // the same one after another, each under the player as it is marked
        Cloud,  // a circle that keeps hurting for a while
        Volley, // a fan of bolts
        Dash,   // through the player, down a lane
        Leap,   // onto the player
        Blink,  // the same without crossing the ground between, ending up behind them
        Vault,  // a circle around itself, then well away from it
        Mend,   // stands still to heal; anything that stops a blow stops this
    }

    public enum MirrorEffect { None, Knock, Pull, Slow, Root, Stun, Silence, Drain }

    // One blow of an image, and which of the champion's abilities it is meant to look like.
    public sealed class MirrorMove
    {
        public string Like;               // that ability's class
        public MirrorKind Kind;
        public float From, To = 40f;      // used while the player is this far away
        public float Reach, Width;        // Reach: how long a line or cone is, or a circle's radius. Width: metres, or degrees for a cone
        public float Damage;              // before enemies' growth over the waves; for a Mend the share of its health it heals
        public float Windup, Open = 0.6f, Cooldown;
        public int Count = 1;
        public bool Heavy;
        public MirrorEffect Effect;
        public bool ThenCut;              // goes on into its basic attack if that reaches
    }

    // What the image of one champion does.
    public sealed class MirrorKit
    {
        public string Champion, Basic;    // as in the names of its files; the class of its basic attack
        public MirrorMove Attack;         // Reach stays 0: it is the champion's own (MirrorKits.OwnReach)
        public MirrorMove[] Moves;
        public bool Ranged => Attack.Kind != MirrorKind.Cuts;
    }

    // The table: one line for the basic attack and three for the abilities a champion is best known by. On wave 13 damage grows
    // by 3.4 and a hero has about 460 health, so 15 takes a ninth of it and 32 not quite a quarter.
    public static class MirrorKits
    {
        static MirrorKit Kit(string champion, string basic, MirrorMove attack, params MirrorMove[] moves) =>
            new MirrorKit { Champion = champion, Basic = basic, Attack = attack, Moves = moves };

        static readonly MirrorKit[] all =
        {
            Kit("GreyKnight", "BasicAttack",
                new MirrorMove { Kind = MirrorKind.Shots, Damage = 16f, Windup = 0.7f, Open = 0.5f },
                new MirrorMove { Like = "TeleportStrike", Kind = MirrorKind.Blink, From = 3.5f, Reach = 2.6f, Damage = 29.5f, Windup = 1.1f, Open = 1f, Cooldown = 9f, Heavy = true },
                new MirrorMove { Like = "Smite", Kind = MirrorKind.Line, From = 4f, Reach = 16f, Width = 1.1f, Damage = 31f, Windup = 1.1f, Open = 1.2f, Cooldown = 7f, Heavy = true },
                new MirrorMove { Like = "Consecrate", Kind = MirrorKind.Blasts, Reach = 2.6f, Count = 2, Damage = 14.5f, Windup = 0.9f, Cooldown = 10f, Effect = MirrorEffect.Root }),
            Kit("KhorneBerserker", "AxeChop",
                new MirrorMove { Kind = MirrorKind.Cuts, Width = 100f, Count = 3, Damage = 14.5f, Windup = 0.65f, Open = 0.7f },
                new MirrorMove { Like = "AxeRush", Kind = MirrorKind.Dash, From = 4f, Reach = 9f, Width = 1.8f, Damage = 29.5f, Windup = 1f, Open = 0.3f, Cooldown = 7f, Heavy = true, ThenCut = true },
                new MirrorMove { Like = "AxeToss", Kind = MirrorKind.Shots, From = 4.5f, Reach = 12f, Count = 2, Damage = 10f, Windup = 0.75f, Cooldown = 5f },
                new MirrorMove { Like = "WhirlingCarnage", Kind = MirrorKind.Nova, To = 3f, Reach = 3.2f, Count = 3, Damage = 11f, Windup = 0.9f, Open = 1.2f, Cooldown = 10f }),
            Kit("PlagueSurgeon", "PlagueSpit",
                new MirrorMove { Kind = MirrorKind.Shots, Count = 2, Damage = 8f, Windup = 0.7f, Open = 0.5f },
                new MirrorMove { Like = "PlagueCloud", Kind = MirrorKind.Cloud, Reach = 3.2f, Count = 6, Damage = 6f, Windup = 1f, Cooldown = 9f },
                new MirrorMove { Like = "PoxFlask", Kind = MirrorKind.Blasts, Reach = 2.4f, Count = 3, Damage = 16f, Windup = 0.95f, Cooldown = 7f, Effect = MirrorEffect.Slow },
                new MirrorMove { Like = "WingedEscape", Kind = MirrorKind.Vault, To = 4f, Reach = 3f, Width = 8f, Damage = 29.5f, Windup = 1f, Open = 1f, Cooldown = 9f, Heavy = true }),
            Kit("Psyker", "WarpBolt",
                new MirrorMove { Kind = MirrorKind.Shots, Damage = 16f, Windup = 0.65f, Open = 0.45f },
                new MirrorMove { Like = "PsychicBlast", Kind = MirrorKind.Line, From = 3f, Reach = 15f, Width = 1.6f, Damage = 33f, Windup = 1.3f, Open = 1.6f, Cooldown = 11f, Heavy = true },
                new MirrorMove { Like = "ChainLightning", Kind = MirrorKind.Chase, Reach = 1.7f, Count = 4, Damage = 13.5f, Windup = 0.8f, Cooldown = 7f },
                new MirrorMove { Like = "WarpStep", Kind = MirrorKind.Vault, To = 4f, Reach = 2.6f, Width = 9f, Count = 4, Damage = 7.5f, Windup = 0.8f, Cooldown = 8f }),
            Kit("SkitariiRanger", "GalvanicShot",
                new MirrorMove { Kind = MirrorKind.Shots, Count = 3, Damage = 5.5f, Windup = 0.75f, Open = 0.45f },
                new MirrorMove { Like = "TransuranicShot", Kind = MirrorKind.Line, From = 5f, Reach = 24f, Width = 1f, Damage = 35f, Windup = 1.4f, Open = 1.4f, Cooldown = 8f, Heavy = true },
                new MirrorMove { Like = "ShrapnelField", Kind = MirrorKind.Cloud, Reach = 3.5f, Count = 5, Damage = 5.5f, Windup = 1f, Cooldown = 10f, Effect = MirrorEffect.Slow },
                new MirrorMove { Like = "Disengage", Kind = MirrorKind.Vault, To = 4f, Reach = 2.4f, Width = 7f, Damage = 13.5f, Windup = 0.8f, Open = 0.4f, Cooldown = 7f }),
            Kit("Hospitaller", "SanctifiedTether",
                new MirrorMove { Kind = MirrorKind.Line, Width = 0.9f, Damage = 16.5f, Windup = 0.7f, Open = 0.45f },
                new MirrorMove { Like = "BlindingRadiance", Kind = MirrorKind.Cone, To = 4f, Reach = 4.2f, Width = 110f, Damage = 16f, Windup = 0.8f, Open = 0.9f, Cooldown = 6f, Effect = MirrorEffect.Knock },
                new MirrorMove { Like = "DoveStrike", Kind = MirrorKind.Volley, From = 4f, Count = 3, Damage = 14.5f, Windup = 0.9f, Open = 0.8f, Cooldown = 7f },
                new MirrorMove { Like = "SanctusPulse", Kind = MirrorKind.Mend, From = 3f, Reach = 2.2f, Damage = 0.04f, Windup = 2f, Cooldown = 15f }),
            Kit("Mandrake", "GlimmersteelBlade",
                new MirrorMove { Kind = MirrorKind.Cuts, Width = 90f, Count = 3, Damage = 13.5f, Windup = 0.65f, Open = 0.8f },
                new MirrorMove { Like = "ShadowJump", Kind = MirrorKind.Blink, From = 3.5f, Reach = 1.9f, Damage = 28.5f, Windup = 1f, Open = 0.25f, Cooldown = 7f, Heavy = true, ThenCut = true },
                new MirrorMove { Like = "ShadowCross", Kind = MirrorKind.Cross, Reach = 9f, Width = 1.4f, Damage = 33f, Windup = 1.2f, Open = 1.6f, Cooldown = 12f, Heavy = true },
                new MirrorMove { Like = "BalefireBolt", Kind = MirrorKind.Volley, From = 4.5f, Count = 2, Damage = 14.5f, Windup = 0.8f, Open = 0.6f, Cooldown = 6f }),
            Kit("Bullgryn", "SlabMaul",
                new MirrorMove { Kind = MirrorKind.Cuts, Width = 110f, Count = 2, Damage = 17.5f, Windup = 0.8f, Open = 0.9f },
                new MirrorMove { Like = "BullCharge", Kind = MirrorKind.Dash, From = 4f, Reach = 11f, Width = 2.6f, Damage = 32f, Windup = 1.1f, Open = 1.4f, Cooldown = 9f, Heavy = true },
                new MirrorMove { Like = "ChainHaul", Kind = MirrorKind.Line, From = 3.5f, Reach = 10f, Width = 1f, Damage = 11f, Windup = 0.85f, Open = 0.3f, Cooldown = 8f, Effect = MirrorEffect.Pull, ThenCut = true },
                new MirrorMove { Like = "ShieldBash", Kind = MirrorKind.Cone, To = 3.2f, Reach = 3.4f, Width = 95f, Damage = 14.5f, Windup = 0.75f, Open = 0.7f, Cooldown = 7f, Effect = MirrorEffect.Knock }),
            Kit("Sorcerer", "SandsOfProspero",
                new MirrorMove { Kind = MirrorKind.Shots, Damage = 17f, Windup = 0.8f, Open = 0.4f },
                new MirrorMove { Like = "SinkingSands", Kind = MirrorKind.Cloud, Reach = 2.8f, Count = 4, Damage = 7.5f, Windup = 1f, Cooldown = 7f, Effect = MirrorEffect.Slow },
                new MirrorMove { Like = "DustglassTouch", Kind = MirrorKind.Cone, To = 4f, Reach = 3.8f, Width = 140f, Damage = 14.5f, Windup = 0.9f, Open = 0.3f, Cooldown = 10f, Effect = MirrorEffect.Stun, ThenCut = true },
                new MirrorMove { Like = "MendingSands", Kind = MirrorKind.Mend, From = 3f, Reach = 2.2f, Damage = 0.03f, Windup = 1.6f, Cooldown = 12f }),
            Kit("SanguinaryGuard", "Chainsword",
                new MirrorMove { Kind = MirrorKind.Cuts, Width = 100f, Count = 2, Damage = 16f, Windup = 0.7f, Open = 0.7f },
                new MirrorMove { Like = "JumpPackDescent", Kind = MirrorKind.Leap, From = 4f, Reach = 3f, Damage = 33f, Windup = 1.2f, Open = 1.4f, Cooldown = 9f, Heavy = true, Effect = MirrorEffect.Slow },
                new MirrorMove { Like = "CrimsonRush", Kind = MirrorKind.Dash, From = 3.5f, Reach = 8f, Width = 1.6f, Damage = 29.5f, Windup = 1f, Open = 1f, Cooldown = 9f, Heavy = true },
                new MirrorMove { Like = "Chainsword", Kind = MirrorKind.Nova, To = 3.2f, Reach = 3.4f, Damage = 17.5f, Windup = 0.9f, Open = 1f, Cooldown = 8f, Effect = MirrorEffect.Drain }),
            Kit("OrkNob", "BigChoppa",
                new MirrorMove { Kind = MirrorKind.Cuts, Width = 110f, Count = 2, Damage = 17f, Windup = 0.7f, Open = 0.8f },
                new MirrorMove { Like = "KustomShoota", Kind = MirrorKind.Cone, From = 4f, Reach = 11f, Width = 22f, Count = 3, Damage = 8.5f, Windup = 0.85f, Open = 0.7f, Cooldown = 7f },
                new MirrorMove { Like = "Stikkbomb", Kind = MirrorKind.Chase, From = 3f, Reach = 2.4f, Count = 3, Damage = 16f, Windup = 0.95f, Cooldown = 9f, Effect = MirrorEffect.Knock },
                new MirrorMove { Like = "BigChoppa", Kind = MirrorKind.Cone, To = 3.2f, Reach = 3.6f, Width = 90f, Damage = 35f, Windup = 1.1f, Open = 1.6f, Cooldown = 8f, Heavy = true, Effect = MirrorEffect.Silence }),
        };

        public static IReadOnlyList<MirrorKit> All => all;

        // The kit of this champion, or a plain one for somebody it doesn't know.
        public static MirrorKit Of(string champion)
        {
            foreach (MirrorKit kit in all) if (kit.Champion == champion) return kit;
            return all[0];
        }

        // How far the champion's own basic attack reaches, from the file its abilities are tuned in, so the two stay alike.
        public static float OwnReach(MirrorKit kit)
        {
            var file = Resources.Load<TextAsset>("Stats/" + kit.Champion);
            object at = file != null ? MiniJson.Parse(file.text) : null;
            foreach (string key in new[] { "abilities", kit.Basic, "range" })
                at = at is Dictionary<string, object> values && values.TryGetValue(key, out object value) ? value : null;
            return at is double range ? (float)range : kit.Ranged ? 13f : 2.6f;
        }
    }

    // Fights with the blows of its kit: the basic attack over and over, and one of the three others between them as soon as it
    // is ready and the player is where it is meant for. An image with a blade stays close, any other keeps the distance its
    // champion would.
    public class MirrorBrain : DuelBrain
    {
        const float Between = 2f, Sooner = 1f;   // seconds between two of its other blows; if the player stands still
        const float Again = 0.65f, Gap = 0.03f;      // the warning of each further blow of one that strikes again and again
        const float InARow = 0.13f;                  // seconds between two bolts down the same line
        const float WalkAfterShot = 0.5f, WalkAfterCut = 0.25f; // seconds it only walks about after a blow
        const float BoltSpeed = 17f, BoltRadius = 0.28f, BlastGap = 0.6f;
        static readonly Color Healing = new Color(0.3f, 0.85f, 0.5f); // green ground hurts nobody

        MirrorKit kit;
        float reach, moveAt;
        float[] ready;
        int cut;

        public MirrorKit Kit => kit;

        protected override void Started()
        {
            base.Started();
            Use(MirrorKits.Of(SiegeMirror.ChampionIn(SiegeArenas.At(At))));
        }

        // Fights as the image of this champion from now on.
        public void Use(MirrorKit next)
        {
            kit = next;
            // Its cuts are measured from its middle to the middle of whoever they hit, the champion's to the edge of it.
            reach = MirrorKits.OwnReach(kit) + (kit.Ranged ? 0f : 0.4f);
            moveAt = Time.time + SiegeEventTuning.ReadySeconds + 1.5f;
            ready = new float[kit.Moves.Length];
            for (int i = 0; i < ready.Length; i++) ready[i] = moveAt + i;
        }

        protected override void Fight(float distance)
        {
            if (MayAct)
            {
                int next = Next(distance);
                if (next >= 0)
                {
                    MirrorMove move = kit.Moves[next];
                    bool begun = Strike(move, move.Reach, distance);
                    ready[next] = Time.time + (begun ? move.Cooldown : 1.5f);
                    if (!begun) return;
                    moveAt = Time.time + move.Windup + move.Open + Between;
                    return;
                }
                if (distance <= (kit.Ranged ? reach - 1f : reach))
                {
                    cut = 0;
                    Strike(kit.Attack, reach, distance);
                    return;
                }
            }
            Circle(distance, kit.Ranged ? Mathf.Clamp(reach * 0.6f, 6f, 8.5f) : MayAct ? reach - 0.6f : reach + 0.8f, MayAct && !kit.Ranged ? 1.1f : 0.9f);
        }

        // The one that has been ready for longest among those that are any use from here.
        int Next(float distance)
        {
            if (Time.time < moveAt && !(Lingering && Time.time >= moveAt - Between + Sooner)) return -1;
            int best = -1;
            for (int i = 0; i < ready.Length; i++)
            {
                MirrorMove m = kit.Moves[i];
                if (Time.time < ready[i] || distance < m.From || distance > m.To || best >= 0 && ready[best] <= ready[i]) continue;
                if (Held && (m.Kind == MirrorKind.Dash || m.Kind == MirrorKind.Leap || m.Kind == MirrorKind.Blink || m.Kind == MirrorKind.Vault)) continue;
                if (FromItself(m.Kind) && distance > m.Reach + Me.Radius) continue; // it would fall short of them
                if (m.Kind == MirrorKind.Mend && Me.Health.Recoverable < Me.Health.Max * m.Damage) continue;
                best = i;
            }
            return best;
        }

        static bool FromItself(MirrorKind kind) =>
            kind == MirrorKind.Dash || kind == MirrorKind.Line || kind == MirrorKind.Shots || kind == MirrorKind.Cone;

        // Begins a blow. False if there is no room for it.
        bool Strike(MirrorMove m, float length, float distance)
        {
            Action then = m.ThenCut ? AttackAgain : (Action)null;
            Vector3 aim = Toward(Target);
            switch (m.Kind)
            {
                case MirrorKind.Cuts:
                    Cuts();
                    return true;
                case MirrorKind.Dash:
                    return TryCharge(Target, length, m.Width, 20f, m.Damage, m.Windup, m.Open, then);
                case MirrorKind.Leap:
                case MirrorKind.Blink:
                    Leap(Ahead(0.3f), length, m.Damage, m.Windup, m.Open, m.Kind == MirrorKind.Blink, m.Kind == MirrorKind.Blink ? 1.3f : 0f, Riders(m), then);
                    return true;
                case MirrorKind.Volley:
                    Volley(Ahead(0.4f), m.Count, m.Damage, m.Windup, m.Open, 0f, false);
                    return true;
                case MirrorKind.Shots:
                    aim = Toward(Ahead(m.Windup * 0.7f));
                    Begin(m, LineTo(aim, length, BoltRadius * 2f, m.Windup), then, () => Fire(m, aim, length, m.Count));
                    return true;
                case MirrorKind.Line:
                    Begin(m, LineTo(m.Heavy ? aim : Toward(Ahead(m.Windup * 0.5f)), length, m.Width, m.Windup), then);
                    return true;
                case MirrorKind.Cross:
                    var struck = new HashSet<Health>(); // the player stands where the two meet, and it is one blow
                    foreach (float turn in new[] { 45f, -45f })
                    {
                        Vector3 along = Quaternion.Euler(0f, turn, 0f) * aim;
                        float back = SiegeMap.Run(Target, -along, length * 0.5f), on = SiegeMap.Run(Target, along, length * 0.5f);
                        HazardSpec slash = HazardSpec.Line(Target - along * back, along, back + on, m.Width, m.Windup);
                        if (turn > 0f) Begin(m, slash, then, once: struck);
                        else
                        {
                            SiegeAttack second = Blow(m, slash);
                            second.Once = struck;
                            Extra(second);
                        }
                    }
                    return true;
                case MirrorKind.Cone:
                    Begin(m, HazardSpec.Cone(At, aim, length, m.Width, m.Windup), then, null, InPlace(m));
                    Repeat(m, m.Windup, () => HazardSpec.Cone(At, Toward(Target), length, m.Width, Again));
                    return true;
                case MirrorKind.Nova:
                    Begin(m, CircleAt(At, length, m.Windup), then, Whirl, InPlace(m));
                    Repeat(m, m.Windup, () => CircleAt(At, length, Again), Whirl);
                    return true;
                case MirrorKind.Cloud:
                {
                    Vector3 at = Ahead(0.5f);
                    Begin(m, CircleAt(at, length, m.Windup), then, () => Game.Fx(SiegeFxKind.Ground, HazardSpec.Danger, at, length, m.Count * Again));
                    Repeat(m, m.Windup, () => HazardSpec.Circle(at, length, Again));
                    return true;
                }
                case MirrorKind.Blasts:
                {
                    // The first one is under the player; the others are for wherever they were about to go.
                    float gap = length * 2f + BlastGap;
                    for (int i = 0; i < m.Count; i++)
                    {
                        Vector3 off = Quaternion.Euler(0f, (i - 1) * 360f / Mathf.Max(1, m.Count - 1), 0f) * (Ahead(1f) - Target + aim * 0.01f).normalized;
                        Vector3 at = i == 0 ? Target : Target + off * gap;
                        if (i == 0) Begin(m, CircleAt(at, length, m.Windup), then);
                        else if (SiegeMap.Inside(at)) Extra(Blow(m, CircleAt(at, length, m.Windup)));
                    }
                    return true;
                }
                case MirrorKind.Chase:
                    Begin(m, CircleAt(Target, length, m.Windup), then);
                    for (int i = 1; i < m.Count; i++) After(i * Again, () => Extra(Blow(m, CircleAt(Target, length, m.Windup))));
                    return true;
                case MirrorKind.Vault:
                {
                    Vector3 here = At;
                    Begin(m, CircleAt(here, length, m.Windup), then, () =>
                    {
                        Vector3 way = HeraldBrain.Retreat(here, Target);
                        Game.Fx(SiegeFxKind.Beam, HazardSpec.Channel, here + Vector3.up, 0.4f, 0.35f, here + way * 3f + Vector3.up);
                        Glide(way, m.Width, 26f);
                    });
                    Repeat(m, m.Windup, () => HazardSpec.Circle(here, length, Again)); // what it leaves behind goes on burning
                    return true;
                }
                default:
                    Act(new SiegeAttack
                    {
                        Spec = CircleAt(At, length, m.Windup).Tinted(Healing),
                        Recovery = m.Open,
                        Struck = () => Restore(m.Damage),
                    });
                    return true;
            }
        }

        void Restore(float share)
        {
            Me.Health.Heal(Me.Health.Max * share, Me.gameObject, true);
            Game.Fx(SiegeFxKind.Ring, Healing, At, 2.5f, 0.5f);
        }

        // --- Putting blows together ----------------------------------------------------------------------------------------------

        SiegeAttack Blow(MirrorMove m, HazardSpec spec) => new SiegeAttack
        {
            Spec = m.Heavy ? spec.Tinted(HazardSpec.Heavy) : spec,
            Damage = m.Damage,
            Heavy = m.Heavy,
            Interruptible = !m.Heavy,
            Recovery = m.Open,
            Riders = Riders(m),
        };

        // `longer`: how much longer it stands there afterwards than Open says.
        void Begin(MirrorMove m, HazardSpec spec, Action then = null, Action struck = null, float longer = 0f, HashSet<Health> once = null)
        {
            SiegeAttack blow = Blow(m, spec);
            blow.Once = once;
            if (m.Kind == MirrorKind.Shots) blow.Damage = 0f; // the bolts carry it
            blow.Struck = struck;
            blow.Recovery += longer;
            Act(blow, kit.Ranged ? WalkAfterShot : WalkAfterCut);
            if (then != null) FollowWith(blow, then);
        }

        // How long the rest of a blow takes that it stands still for.
        static float InPlace(MirrorMove m) => (m.Count - 1) * (Again + Gap);

        // The rest of a blow that strikes Count times, each marked anew.
        void Repeat(MirrorMove m, float first, Func<HazardSpec> spec, Action struck = null)
        {
            for (int i = 1; i < m.Count; i++)
                After(first + Gap + (i - 1) * (Again + Gap), () =>
                {
                    SiegeAttack blow = Blow(m, spec());
                    blow.Struck = struck;
                    Extra(blow);
                });
        }

        void Fire(MirrorMove m, Vector3 aim, float length, int bolts)
        {
            for (int i = 0; i < bolts; i++)
            {
                if (i == 0) Game.Shoot(Me, aim, m.Damage, BoltSpeed, length, BoltRadius);
                else After(i * InARow, () => Game.Shoot(Me, aim, m.Damage, BoltSpeed, length, BoltRadius));
            }
        }

        void Cuts()
        {
            MirrorMove m = kit.Attack;
            bool last = ++cut >= m.Count;
            float wide = last && m.Count > 2 ? 1.8f : 1f; // the end of a longer chain sweeps round
            Cut(reach + (wide > 1f ? 0.6f : 0f), m.Width * wide, m.Damage, cut == 1 ? m.Windup : 0.65f, m.Open, WalkAfterCut, last ? null : () => Press(reach, 1.4f, Cuts));
        }

        void AttackAgain()
        {
            cut = 0;
            if (kit.Ranged) Strike(kit.Attack, reach, Flat(Target, At));
            else Press(reach, 2f, Cuts);
        }

        Func<Health, Hit, Hit> Riders(MirrorMove m)
        {
            Vector3 from = At;
            switch (m.Effect)
            {
                case MirrorEffect.Knock: return KnockFrom(from, 3f);
                case MirrorEffect.Pull: return (victim, hit) =>
                {
                    float far = Flat(victim.transform.position, At);
                    return far > 2f ? hit.WithKnockback(At - victim.transform.position, far - 1.6f, 0.25f) : hit;
                };
                case MirrorEffect.Slow: return (victim, hit) => hit.WithSlow(1f, 0.35f);
                case MirrorEffect.Root: return (victim, hit) => hit.WithRoot(0.8f);
                case MirrorEffect.Stun: return (victim, hit) => hit.WithStun(0.75f);
                case MirrorEffect.Silence: return (victim, hit) => hit.WithSilence(1f);
                case MirrorEffect.Drain: return (victim, hit) =>
                {
                    // Only what really landed counts, and that is known once the blow is over.
                    float before = victim.Current;
                    After(0f, () => { if (victim != null && victim.Current < before) Restore(0.03f); });
                    return hit;
                };
                default: return null;
            }
        }
    }
}
