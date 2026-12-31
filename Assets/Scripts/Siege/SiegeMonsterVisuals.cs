using System;
using System.Collections.Generic;
using Anathema.Net;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Anathema.Siege
{
    // The models with their skeletons, by the names of their files. Which of them a common enemy wears and at what size is
    // decided by its theme (SiegeThemes); the bosses that have a model are listed here.
    public static class SiegeMonsterVisuals
    {
        // How each moves: the ground one cycle of Move covers at size 1 (0 for what floats or flies), and the frame of 30 on which
        // its blow lands. Those not listed cover 1.6 m and strike on frame 17.
        static readonly Dictionary<string, (float stride, int impact)> gaits = new Dictionary<string, (float, int)>
        {
            { "CinderKnives", (1.2f, 16) }, { "Tollguard", (1.2f, 16) }, { "Rotshot", (1.2f, 16) }, { "FrostWick", (1.2f, 16) },
            { "IronAbbot", (1.6f, 16) }, { "VeilMother", (0f, 16) },
            { "Briarling", (0.8f, 17) }, { "Cindermaw", (0.66f, 17) }, { "Pitweaver", (0.5f, 17) }, { "Spinebile", (0.45f, 17) },
            { "Goreplough", (0.93f, 17) }, { "Rimehart", (1f, 17) }, { "Veilskate", (0f, 17) }, { "NightSail", (0f, 17) },
        };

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

        // For the bosses of waves 5 and 10 and the Tyrant. The others have no animated model yet.
        public static void Build(Transform body, SiegeEnemyKind boss)
        {
            switch (boss)
            {
                case SiegeEnemyKind.BossBreaker: Show("IronAbbot", 1.3f, false, body); break;
                case SiegeEnemyKind.BossHerald: Show("VeilMother", 1.4f, false, body); break;
                case SiegeEnemyKind.BossTyrant: Show("FurnaceKing", 1.5f, false, body); break;
            }
        }

        // Leaves a SiegeMonsterAnimator on `body` that plays it. An elite's body is shown 1.35 times as large (SiegeEnemy).
        public static void Show(string name, float size, bool elite, Transform body)
        {
            if (NetGame.IsDedicated) return;
            if (!cache.TryGetValue(name, out Model model) || model.Prefab == null)
                cache[name] = model = new Model(name);
            if (!gaits.TryGetValue(name, out (float stride, int impact) gait)) gait = (1.6f, 17);
            Transform visual = Object.Instantiate(model.Prefab, body, false).transform;
            visual.name = name;
            visual.localScale *= size;
            var animator = body.gameObject.AddComponent<SiegeMonsterAnimator>();
            animator.StrideMetres = gait.stride * size * (elite ? 1.35f : 1f);
            animator.Initialise(visual, model.Idle, model.Move, model.Attack, model.Death, gait.impact / 30f);
        }
    }
}
