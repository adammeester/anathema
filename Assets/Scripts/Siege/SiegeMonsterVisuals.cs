using System;
using System.Collections.Generic;
using Anathema.Net;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Anathema.Siege
{
    // All players already know the spawn ID, enemy kind and elite flag. Choose a skin
    // from those fields without a packet, a random roll or a change to the wave plan.
    public static class SiegeMonsterVisuals
    {
        readonly struct Skin
        {
            public readonly string Name;
            public readonly float Scale, Stride, Contact;

            public Skin(string name, float scale = 1f, float stride = 1.6f, int impact = 17)
            {
                Name = name;
                Scale = scale;
                Stride = stride;
                Contact = impact / 30f;
            }
        }

        static readonly Skin[] Swarmers =
        {
            new Skin("CinderKnives", 1f, 1.2f, 16), new Skin("Tollguard", 1f, 1.2f, 16),
            new Skin("Coalreaver"), new Skin("Briarling", 1.65f, .8f),
            new Skin("Cindermaw", 1f, .66f), new Skin("Pitweaver", 1f, .5f)
        };

        static readonly Skin[] Shooters =
        {
            new Skin("Rotshot", 1.15f, 1.2f, 16), new Skin("FrostWick", 1.1f, 1.2f, 16),
            new Skin("Riftbloom"), new Skin("Spinebile", .92f, .45f),
            new Skin("Veilskate", .85f, 0f), new Skin("Rotwarden", .75f), new Skin("WinterOracle", .72f),
            new Skin("NightSail", .55f, 0f), new Skin("BileCrown", .54f), new Skin("BloomRegent", .68f)
        };

        static readonly Skin[] Brutes =
        {
            new Skin("Undertow", 1.45f), new Skin("Goreplough", 1f, .93f),
            new Skin("Rimehart", .9f, 1f)
        };

        // Elite hunts and vanguards use the Brute brain. Their existing 1.35x scale
        // applies to the Body as a whole, after the model's authored scale.
        static readonly Skin[] Elites =
        {
            new Skin("Tidecrusher", .82f), new Skin("KnifeSaint"), new Skin("TollBastion"),
            new Skin("Broodspire", .91f), new Skin("Ashfang", .88f)
        };

        static Skin Choose(SiegeEnemyKind kind, int id, bool elite)
        {
            switch (kind)
            {
                case SiegeEnemyKind.BossBreaker: return new Skin("IronAbbot", 1.3f, 1.6f, 16);
                case SiegeEnemyKind.BossHerald: return new Skin("VeilMother", 1.4f, 0f, 16);
                case SiegeEnemyKind.BossTyrant: return new Skin("FurnaceKing", 1.5f);
            }
            Skin[] list = elite ? Elites : kind == SiegeEnemyKind.Marksman ? Shooters
                : kind == SiegeEnemyKind.Brute ? Brutes : Swarmers;
            return list[(uint)id % list.Length];
        }

        sealed class Model
        {
            public readonly GameObject Prefab;
            public readonly AnimationClip Idle, Move, Attack, Death;

            public Model(string name)
            {
                string path = "Siege/Monsters/" + name;
                Prefab = Resources.Load<GameObject>(path);
                var clips = Resources.LoadAll<AnimationClip>(path);
                AnimationClip Take(string action)
                {
                    foreach (var clip in clips)
                        if (!clip.name.StartsWith("__preview", StringComparison.Ordinal) &&
                            clip.name.EndsWith(action, StringComparison.OrdinalIgnoreCase)) return clip;
                    throw new InvalidOperationException($"Missing {action} clip on {path}");
                }
                Idle = Take("Idle");
                Move = Take("Move");
                Attack = Take("Attack");
                Death = Take("Death");
            }
        }

        static readonly Dictionary<string, Model> cache = new Dictionary<string, Model>();

        public static void Build(Transform body, SiegeEnemyKind kind, int id, bool elite)
        {
            if (NetGame.IsDedicated) return;
            Skin skin = Choose(kind, id, elite);
            if (!cache.TryGetValue(skin.Name, out Model model) || model.Prefab == null)
                cache[skin.Name] = model = new Model(skin.Name);
            Transform visual = Object.Instantiate(model.Prefab, body, false).transform;
            visual.name = skin.Name;
            visual.localScale *= skin.Scale;
            var animator = body.gameObject.AddComponent<SiegeMonsterAnimator>();
            animator.StrideMetres = skin.Stride * skin.Scale * (elite ? 1.35f : 1f);
            animator.Initialise(visual, model.Idle, model.Move, model.Attack, model.Death, skin.Contact);
        }
    }
}
