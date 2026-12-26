using System.Collections.Generic;
using UnityEngine;

namespace Anathema.Net
{
    // A full-length still of a champion standing on the lower edge of a clear background, for Siege's character sheet. Like AllyPortraits: rendered once
    // on a throwaway stage far from the arena, then kept for the session.
    public static class HeroFigure
    {
        public const int Width = 480, Height = 960;
        static readonly Dictionary<string, RenderTexture> cache = new Dictionary<string, RenderTexture>();

        // `key` as in AllyPortraits ("GreyKnight", ...). Null when nothing could be rendered.
        public static Texture Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (cache.TryGetValue(key, out RenderTexture rt) && (rt == null || rt.IsCreated())) return rt;
            return cache[key] = Render(key); // a failure (null) too, so it isn't tried again every frame
        }

        static RenderTexture Render(string key)
        {
            var prefab = Resources.Load<GameObject>("Net/Player_" + key);
            Transform source = prefab != null ? prefab.transform.Find("Model") : null;
            if (source == null) return null;

            var stage = new GameObject("HeroFigureStage");
            stage.transform.position = new Vector3(0f, -3000f, 0f);
            GameObject model = Object.Instantiate(source.gameObject, stage.transform);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.Euler(0f, 20f, 0f);
            CharacterSelectView.HideExtraGear(model);
            Light(stage.transform, Quaternion.Euler(35f, 150f, 0f), new Color(1f, 0.93f, 0.82f), 1.25f);
            Light(stage.transform, Quaternion.Euler(20f, -30f, 0f), new Color(0.5f, 0.6f, 1f), 0.7f);

            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.transform.SetParent(stage.transform, false);
            camera.enabled = false; // rendered by hand
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.fieldOfView = 24f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 60f;
            camera.allowHDR = false;
            camera.aspect = (float)Width / Height;
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };

            // Lit the same whatever the arena looks like.
            var mode = RenderSettings.ambientMode;
            Color ambient = RenderSettings.ambientLight;
            bool fog = RenderSettings.fog;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.5f);
            RenderSettings.fog = false;
            Frame(camera, CharacterSelectView.Measure(model));
            camera.targetTexture = rt;
            camera.Render();
            RenderSettings.ambientMode = mode;
            RenderSettings.ambientLight = ambient;
            RenderSettings.fog = fog;
            camera.targetTexture = null;
            stage.SetActive(false); // its lights would shine on the arena until the end of the frame
            Object.Destroy(stage);
            return rt;
        }

        // Moves the camera as close as still shows all of the model. Its bounds are much too generous (they allow for every pose
        // of the animation), so a small trial picture from far enough away tells where it really is.
        static void Frame(Camera camera, Bounds bounds)
        {
            const int width = Width / 8, height = Height / 8;
            float half = Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float distance = Mathf.Max(bounds.extents.y, bounds.extents.x / camera.aspect) / half + bounds.extents.z;
            camera.transform.SetPositionAndRotation(bounds.center + Vector3.forward * distance, Quaternion.Euler(0f, 180f, 0f));

            var trial = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            camera.targetTexture = trial;
            camera.Render();
            RenderTexture active = RenderTexture.active;
            RenderTexture.active = trial;
            var pixels = new Texture2D(width, height, TextureFormat.ARGB32, false);
            pixels.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
            RenderTexture.active = active;
            camera.targetTexture = null;
            Object.Destroy(trial);

            int left = width, right = -1, bottom = height, top = -1;
            Color32[] colors = pixels.GetPixels32();
            Object.Destroy(pixels);
            for (int i = 0; i < colors.Length; i++)
            {
                if (colors[i].a < 20) continue;
                int x = i % width, y = i / width;
                left = Mathf.Min(left, x);
                right = Mathf.Max(right, x);
                bottom = Mathf.Min(bottom, y);
                top = Mathf.Max(top, y);
            }
            if (right < 0) return; // nothing drawn: leave the camera where it sees the bounds

            float across = ((left + right + 1f) / width - 1f) * half * camera.aspect * distance;
            float share = Mathf.Max((right - left + 3f) / width, (top - bottom + 3f) / height);
            float up = ((bottom - 1f) * 2f / height - 1f + share) * half * distance; // the feet to the lower edge
            camera.transform.position += camera.transform.right * across + Vector3.up * up + camera.transform.forward * (distance * (1f - share));
        }

        static void Light(Transform stage, Quaternion rotation, Color color, float intensity)
        {
            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(stage, false);
            light.transform.rotation = rotation;
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
        }
    }
}
