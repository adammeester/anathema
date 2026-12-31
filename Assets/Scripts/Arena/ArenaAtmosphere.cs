using System.Collections.Generic;
using Anathema.Siege;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Anathema.Arena
{
    // Mood for the arenas: purely a view on this machine, nothing here touches gameplay or the network.
    //
    // Installs itself in every arena scene (training, versus and Siege, picked by scene name, so the scenes don't need rebuilding):
    // - Distance haze: linear scene fog that starts past the floor the camera looks at, so the play space stays clear and
    //   only the top of the screen and the stands sink into the map's colour.
    // - Ground smoke: big flat wisps lying just above the floor, thick at the wall and thin in the middle, drifting with
    //   the wind. They draw before the fog-of-war shade and every telegraph, so telegraphs always read on top of them.
    //   Siege's map is no round pit but causeways over a chasm: there the smoke fills the chasm instead.
    // - High haze: a faint smoke layer over the stands only, outside the wall, for depth at the edge of the screen.
    // - Motes: ash (colosseum), spores (shrine), embers (crucible) or snow (hoarfrost) floating through the air.
    // - Fire flicker: braziers, forges, altars and lamps placed by the scene builder flicker; cold glows breathe slowly.
    public class ArenaAtmosphere : MonoBehaviour
    {
        enum Map { None, Colosseum, Shrine, Crucible, Hoarfrost, Siege }
        enum Motes { Ash, Spores, Embers, Snow }

        struct Mood
        {
            public float ArenaRadius;
            public Color FogColor;
            public float FogStart, FogEnd;
            public Color SmokeColor;  // alpha = peak opacity of one wisp
            public int SmokeCount;    // wisps alive at once
            public float FloorShare;  // fraction of wisps spread over the whole floor; the rest hug the wall
            public bool Chasm;        // ...or fill the chasm round Siege's lanes
            public Color HazeColor;
            public Vector3 Wind;      // m/s drift for smoke and motes
            public Motes Motes;
            public Color MoteColor;
            public int MoteCount;
        }

        // Smoke sits just above the painted floor (cracks top out at about 0.075, the fog-of-war shade at 0.09) and below
        // a character's knees. It draws before the fog-of-war mask (Transparent-20) and every telegraph.
        const float SmokeY = 0.35f;
        const int SmokeQueue = 2970;
        const int MoteQueue = 3100;

        static Texture2D smokeTexture;
        static Texture2D moteTexture;

        Mood mood;
        ParticleSystem smoke;
        ParticleSystem haze;
        ParticleSystem motes;
        float smokeDebt, hazeDebt, moteDebt;
        float smokeLife, hazeLife, moteLife;

        struct Flicker
        {
            public Light Light;
            public float Base;
            public float Seed;
            public bool Fire;
        }
        readonly List<Flicker> flickers = new List<Flicker>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Install(SceneManager.GetActiveScene());
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Install(scene);

        static void Install(Scene scene)
        {
            // A headless server draws nothing.
            if (Application.isBatchMode || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            Map map = MapFor(scene.name);
            if (map == Map.None || FindAnyObjectByType<ArenaAtmosphere>() != null) return;

            var go = new GameObject("Arena Atmosphere");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<ArenaAtmosphere>().Begin(MoodFor(map));
            Debug.Log($"ArenaAtmosphere: {map} atmosphere on in '{scene.name}'.");
        }

        // The menus have an arena behind them, in a scene of another name (MenuBackdrop): the mood of the match scene it came from.
        public static void Over(string matchScene, Transform parent)
        {
            var go = new GameObject("Arena Atmosphere");
            go.transform.SetParent(parent, false);
            go.AddComponent<ArenaAtmosphere>().Begin(MoodFor(MapFor(matchScene)));
        }

        static Map MapFor(string sceneName)
        {
            if (sceneName.Contains("Crucible")) return Map.Crucible;
            if (sceneName.Contains("Hoarfrost")) return Map.Hoarfrost;
            if (sceneName.Contains("Shrine")) return Map.Shrine;
            if (sceneName == "Arena" || sceneName == "Versus") return Map.Colosseum;
            if (sceneName == SiegeMap.Scene) return Map.Siege;
            return Map.None;
        }

        static Mood MoodFor(Map map)
        {
            switch (map)
            {
                case Map.Shrine:
                    // Sickly green graveyard mist; the thickest smoke of the four.
                    return new Mood
                    {
                        ArenaRadius = 28f,
                        FogColor = new Color(0.09f, 0.15f, 0.12f), FogStart = 20f, FogEnd = 65f,
                        SmokeColor = new Color(0.45f, 0.6f, 0.5f, 0.45f), SmokeCount = 90, FloorShare = 0.4f,
                        HazeColor = new Color(0.4f, 0.55f, 0.45f, 0.25f),
                        Wind = new Vector3(0.25f, 0f, 0.1f),
                        Motes = Motes.Spores, MoteColor = new Color(0.45f, 1f, 0.5f, 1f), MoteCount = 140
                    };
                case Map.Crucible:
                    // Heavy forge smoke and rising embers.
                    return new Mood
                    {
                        ArenaRadius = 28f,
                        FogColor = new Color(0.22f, 0.08f, 0.03f), FogStart = 22f, FogEnd = 70f,
                        SmokeColor = new Color(0.3f, 0.2f, 0.16f, 0.5f), SmokeCount = 80, FloorShare = 0.3f,
                        HazeColor = new Color(0.35f, 0.18f, 0.1f, 0.3f),
                        Wind = new Vector3(-0.2f, 0f, 0.3f),
                        Motes = Motes.Embers, MoteColor = new Color(1f, 0.55f, 0.2f, 1f), MoteCount = 220
                    };
                case Map.Hoarfrost:
                    // Pale freezing mist and drifting snow.
                    return new Mood
                    {
                        ArenaRadius = 25f,
                        FogColor = new Color(0.42f, 0.5f, 0.6f), FogStart = 22f, FogEnd = 75f,
                        // Whiter than the ice so it reads against it, and spread over the whole floor.
                        SmokeColor = new Color(0.95f, 0.98f, 1f, 0.5f), SmokeCount = 100, FloorShare = 0.55f,
                        HazeColor = new Color(0.85f, 0.92f, 1f, 0.22f),
                        Wind = new Vector3(0.6f, 0f, -0.25f),
                        Motes = Motes.Snow, MoteColor = new Color(0.95f, 0.97f, 1f, 1f), MoteCount = 350
                    };
                case Map.Siege:
                    // Cold mist filling the chasm. Four times the ground of an arena, so more wisps (and larger ones) and motes.
                    return new Mood
                    {
                        ArenaRadius = SiegeMap.Reach + 5f,
                        FogColor = new Color(0.08f, 0.1f, 0.15f), FogStart = 27f, FogEnd = 75f,
                        SmokeColor = new Color(0.42f, 0.5f, 0.66f, 0.5f), SmokeCount = 230, FloorShare = 0.1f, Chasm = true,
                        HazeColor = new Color(0.35f, 0.42f, 0.58f, 0.22f),
                        Wind = new Vector3(0.3f, 0f, 0.12f),
                        Motes = Motes.Ash, MoteColor = new Color(0.7f, 0.78f, 0.95f, 0.8f), MoteCount = 480
                    };
                default:
                    // Colosseum: dusty, blood-warm haze and falling ash.
                    return new Mood
                    {
                        ArenaRadius = 28f,
                        FogColor = new Color(0.2f, 0.1f, 0.07f), FogStart = 22f, FogEnd = 70f,
                        SmokeColor = new Color(0.55f, 0.44f, 0.38f, 0.38f), SmokeCount = 75, FloorShare = 0.3f,
                        HazeColor = new Color(0.5f, 0.32f, 0.25f, 0.25f),
                        Wind = new Vector3(0.3f, 0f, 0.15f),
                        Motes = Motes.Ash, MoteColor = new Color(0.75f, 0.68f, 0.62f, 0.9f), MoteCount = 180
                    };
            }
        }

        void Begin(Mood m)
        {
            mood = m;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = m.FogColor;
            RenderSettings.fogStartDistance = m.FogStart;
            RenderSettings.fogEndDistance = m.FogEnd;

            Shader shader = Shader.Find("Anathema/AtmosphereParticle");
            if (shader == null)
            {
                Debug.LogWarning("ArenaAtmosphere: shader missing, only the distance haze is applied.");
                return;
            }
            if (smokeTexture == null) smokeTexture = BuildSmokeTexture(128);
            if (moteTexture == null) moteTexture = BuildMoteTexture(32);

            smokeLife = 18f;
            smoke = CreateSystem("Ground Smoke", MakeMaterial(shader, smokeTexture, additive: false, SmokeQueue),
                ParticleSystemRenderMode.HorizontalBillboard, m.SmokeCount + 10, noiseStrength: 0.12f, noiseFrequency: 0.06f);
            hazeLife = 22f;
            haze = CreateSystem("High Haze", MakeMaterial(shader, smokeTexture, additive: false, SmokeQueue + 1),
                ParticleSystemRenderMode.HorizontalBillboard, 40, noiseStrength: 0.2f, noiseFrequency: 0.05f);
            bool additiveMotes = m.Motes == Motes.Embers || m.Motes == Motes.Spores;
            moteLife = m.Motes == Motes.Embers ? 4.5f : m.Motes == Motes.Snow ? 9f : 8f;
            motes = CreateSystem("Motes", MakeMaterial(shader, moteTexture, additiveMotes, MoteQueue),
                ParticleSystemRenderMode.Billboard, m.MoteCount + 20,
                noiseStrength: m.Motes == Motes.Embers ? 0.9f : m.Motes == Motes.Snow ? 0.35f : 0.25f, noiseFrequency: 0.4f);

            // Fill the arena straight away, each particle part way through its life so they don't all die together.
            for (int i = 0; i < m.SmokeCount; i++) EmitSmoke(Random.Range(0.25f, 1f));
            for (int i = 0; i < 28; i++) EmitHaze(Random.Range(0.25f, 1f));
            for (int i = 0; i < m.MoteCount; i++) EmitMote(Random.Range(0.1f, 1f), anyHeight: true);

            CollectFlickers();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (smoke != null)
            {
                smokeDebt += dt * mood.SmokeCount / smokeLife;
                for (; smokeDebt >= 1f; smokeDebt -= 1f) EmitSmoke(1f);
            }
            if (haze != null)
            {
                hazeDebt += dt * 28f / hazeLife;
                for (; hazeDebt >= 1f; hazeDebt -= 1f) EmitHaze(1f);
            }
            if (motes != null)
            {
                moteDebt += dt * mood.MoteCount / moteLife;
                for (; moteDebt >= 1f; moteDebt -= 1f) EmitMote(1f, anyHeight: false);
            }
            UpdateFlickers();
        }

        // --- Smoke -------------------------------------------------------------------------------------------------

        void EmitSmoke(float lifeFraction)
        {
            float life = smokeLife * Random.Range(0.75f, 1.25f) * lifeFraction;
            Color c = mood.SmokeColor;
            c.a *= Random.Range(0.6f, 1f);
            Vector3 spot = SmokeSpot();
            smoke.Emit(new ParticleSystem.EmitParams
            {
                position = spot,
                velocity = mood.Wind * Random.Range(0.6f, 1.2f) + RandomFlat(0.12f),
                startSize = Random.Range(6f, 12f) * (spot.y < 0f ? 1.8f : 1f), // down in the chasm they run together
                startLifetime = life,
                rotation = Random.Range(0f, 360f),
                angularVelocity = Random.Range(-4f, 4f),
                startColor = c
            }, 1);
        }

        Vector3 SmokeSpot()
        {
            bool overFloor = Random.value < mood.FloorShare;
            float height = SmokeY + Random.Range(0f, 0.25f);
            if (mood.Chasm)
            {
                Vector3 spot = Vector3.zero;
                for (int tries = 0; tries < 12; tries++)
                {
                    Vector2 at = Random.insideUnitCircle * mood.ArenaRadius;
                    spot = new Vector3(at.x, 0f, at.y);
                    if (SiegeMap.Inside(spot) == overFloor) break;
                }
                spot.y = overFloor ? height : Random.Range(-5f, -1.5f);
                return spot;
            }
            // Some wisps hug the wall, the rest drift anywhere over the floor (FloorShare of them).
            float r = overFloor ? mood.ArenaRadius * Mathf.Sqrt(Random.value)
                : Mathf.Lerp(mood.ArenaRadius * 0.55f, mood.ArenaRadius + 4f, Mathf.Sqrt(Random.value));
            Vector2 dir = Random.insideUnitCircle.normalized;
            return new Vector3(dir.x * r, height, dir.y * r);
        }

        void EmitHaze(float lifeFraction)
        {
            // Over the stands only, never over the floor.
            float r = Random.Range(mood.ArenaRadius + 2f, mood.ArenaRadius + 14f);
            Vector2 dir = Random.insideUnitCircle.normalized;
            Color c = mood.HazeColor;
            c.a *= Random.Range(0.5f, 1f);
            haze.Emit(new ParticleSystem.EmitParams
            {
                position = new Vector3(dir.x * r, Random.Range(2.5f, 5f), dir.y * r),
                velocity = mood.Wind * 1.4f + Vector3.up * 0.04f + RandomFlat(0.15f),
                startSize = Random.Range(9f, 16f),
                startLifetime = hazeLife * Random.Range(0.75f, 1.25f) * lifeFraction,
                rotation = Random.Range(0f, 360f),
                angularVelocity = Random.Range(-3f, 3f),
                startColor = c
            }, 1);
        }

        // --- Motes -------------------------------------------------------------------------------------------------

        void EmitMote(float lifeFraction, bool anyHeight)
        {
            Vector2 p = Random.insideUnitCircle * (mood.ArenaRadius + 6f);
            Vector3 velocity;
            float y, size;
            switch (mood.Motes)
            {
                case Motes.Embers:
                    y = anyHeight ? Random.Range(0.1f, 6f) : Random.Range(0.1f, 0.8f);
                    velocity = mood.Wind * 0.8f + Vector3.up * Random.Range(0.6f, 1.5f);
                    size = Random.Range(0.1f, 0.2f);
                    break;
                case Motes.Snow:
                    y = anyHeight ? Random.Range(0.5f, 9f) : Random.Range(6f, 9f);
                    velocity = mood.Wind * 1.3f + Vector3.down * Random.Range(0.7f, 1.1f);
                    size = Random.Range(0.12f, 0.24f);
                    break;
                case Motes.Spores:
                    y = Random.Range(0.3f, 3.5f);
                    velocity = mood.Wind * 0.5f + Vector3.up * Random.Range(-0.05f, 0.12f);
                    size = Random.Range(0.12f, 0.22f);
                    break;
                default: // ash
                    y = anyHeight ? Random.Range(0.5f, 7f) : Random.Range(5f, 7f);
                    velocity = mood.Wind * 1.1f + Vector3.down * Random.Range(0.25f, 0.5f);
                    size = Random.Range(0.1f, 0.2f);
                    break;
            }
            Color c = mood.MoteColor;
            c.a *= Random.Range(0.5f, 1f);
            motes.Emit(new ParticleSystem.EmitParams
            {
                position = new Vector3(p.x, y, p.y),
                velocity = velocity + RandomFlat(0.1f),
                startSize = size,
                startLifetime = moteLife * Random.Range(0.7f, 1.3f) * lifeFraction,
                startColor = c
            }, 1);
        }

        static Vector3 RandomFlat(float speed)
        {
            Vector2 v = Random.insideUnitCircle * speed;
            return new Vector3(v.x, 0f, v.y);
        }

        ParticleSystem CreateSystem(string systemName, Material material, ParticleSystemRenderMode renderMode, int maxParticles,
            float noiseStrength, float noiseFrequency)
        {
            var go = new GameObject(systemName);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 10f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.gravityModifier = 0f;
            main.maxParticles = maxParticles;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false; // emitted by hand, where we want them

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = false;

            // Fade in, hold, fade out.
            ParticleSystem.ColorOverLifetimeModule colour = ps.colorOverLifetime;
            colour.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            colour.color = new ParticleSystem.MinMaxGradient(gradient);

            // Wisps swell slowly as they drift.
            if (renderMode == ParticleSystemRenderMode.HorizontalBillboard)
            {
                ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.8f, 1f, 1.25f));
            }

            ParticleSystem.NoiseModule noise = ps.noise;
            noise.enabled = true;
            noise.strength = noiseStrength;
            noise.frequency = noiseFrequency;
            noise.scrollSpeed = 0.1f;
            noise.damping = true;
            noise.quality = ParticleSystemNoiseQuality.Medium;
            if (renderMode == ParticleSystemRenderMode.HorizontalBillboard)
            {
                // Smoke stays at its height; only the flat drift is noisy.
                noise.separateAxes = true;
                noise.strengthX = noiseStrength;
                noise.strengthY = 0f;
                noise.strengthZ = noiseStrength;
            }

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = renderMode;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortMode = ParticleSystemSortMode.None;
            renderer.maxParticleSize = 5f; // fraction of the screen; the default 0.5 would shrink close-up wisps

            ps.Play();
            return ps;
        }

        static Material MakeMaterial(Shader shader, Texture texture, bool additive, int queue)
        {
            var m = new Material(shader) { mainTexture = texture, renderQueue = queue };
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            return m;
        }

        // A soft, lumpy cloud: a few octaves of Perlin noise under a round falloff, white with the shape in alpha.
        static Texture2D BuildSmokeTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Atmosphere Smoke", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            var alphas = new float[size * size];
            float peak = 0f;
            float ox = Random.Range(0f, 100f), oy = Random.Range(0f, 100f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
                float falloff = 1f - Mathf.SmoothStep(0.2f, 1f, d);
                float n = 0f, amp = 0.5f, freq = 3f;
                for (int o = 0; o < 4; o++)
                {
                    n += Mathf.PerlinNoise(ox + u * freq, oy + v * freq) * amp;
                    amp *= 0.5f;
                    freq *= 2f;
                }
                alphas[y * size + x] = Mathf.Clamp01((n - 0.2f) * 1.8f) * falloff;
                peak = Mathf.Max(peak, alphas[y * size + x]);
            }
            // Stretch so the thickest part of the puff is fully opaque; the mood colour's alpha sets the real opacity.
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alphas[i] / Mathf.Max(0.01f, peak)) * 255f));
            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            return tex;
        }

        // A soft round dot with a bright core.
        static Texture2D BuildMoteTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Atmosphere Mote", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2((x + 0.5f) / size, (y + 0.5f) / size), new Vector2(0.5f, 0.5f)) * 2f;
                float a = Mathf.Clamp01(1f - d);
                a = a * a * (3f - 2f * a);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            return tex;
        }

        // --- Light flicker -----------------------------------------------------------------------------------------

        // Scenery lights the arena builders name; ability and character lights are left alone.
        static readonly string[] FireLights = { "Brazier", "Forge", "Crucible Light", "Altar", "Sigil", "Candle", "Torch" };
        static readonly string[] GlowLights = { "Center Glow", "Frost Light" };

        void CollectFlickers()
        {
            foreach (Light l in FindObjectsByType<Light>())
            {
                if (l.type != LightType.Point) continue;
                bool fire = NameHas(l.name, FireLights);
                if (!fire && !NameHas(l.name, GlowLights)) continue;
                flickers.Add(new Flicker { Light = l, Base = l.intensity, Seed = Random.Range(0f, 100f), Fire = fire });
            }
        }

        static bool NameHas(string name, string[] parts)
        {
            foreach (string p in parts)
                if (name.Contains(p)) return true;
            return false;
        }

        void UpdateFlickers()
        {
            float t = Time.time;
            for (int i = flickers.Count - 1; i >= 0; i--)
            {
                Flicker f = flickers[i];
                if (f.Light == null)
                {
                    flickers.RemoveAt(i);
                    continue;
                }
                float k = f.Fire
                    // Fast, uneven firelight: two noise speeds stacked, between about 60% and 115%.
                    ? 0.6f + 0.35f * Mathf.PerlinNoise(f.Seed, t * 6f) + 0.2f * Mathf.PerlinNoise(f.Seed + 37f, t * 17f)
                    // A slow breath for cold glows.
                    : 0.8f + 0.2f * Mathf.Sin(t * 1.3f + f.Seed);
                f.Light.intensity = f.Base * k;
            }
        }

        void OnDestroy()
        {
            foreach (ParticleSystem ps in new[] { smoke, haze, motes })
                if (ps != null) Destroy(ps.GetComponent<ParticleSystemRenderer>().sharedMaterial);
        }
    }
}
