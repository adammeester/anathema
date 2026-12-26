using System.Collections.Generic;
using Anathema.Combat;
using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    // What the merchant's stall looks like: a striped awning over a counter of wares, the merchant behind it, two lanterns,
    // a coin turning above the roof to find it by, and a ring on the ground at the distance that counts as standing at it.
    // Visuals only, on every machine with a screen. Built facing +Z, the counter to the front.
    //
    // The camera looks down at 55 degrees, so the awning covers the back half only: any further forward and it would hide the
    // merchant and the counter.
    public class SiegeStall : MonoBehaviour
    {
        const int RingPoints = 72;
        const float RingHeight = 0.15f; // just above the floor, under everyone's feet

        static readonly Color Wood = new Color(0.36f, 0.22f, 0.13f), WoodDark = new Color(0.22f, 0.13f, 0.08f), WoodLight = new Color(0.52f, 0.34f, 0.2f),
                              Red = new Color(0.62f, 0.12f, 0.1f), Cream = new Color(0.86f, 0.78f, 0.6f), Gold = new Color(0.95f, 0.7f, 0.22f),
                              GoldDark = new Color(0.62f, 0.4f, 0.1f), Iron = new Color(0.2f, 0.2f, 0.22f), Steel = new Color(0.72f, 0.75f, 0.8f),
                              Robe = new Color(0.12f, 0.34f, 0.36f), RobeDark = new Color(0.07f, 0.2f, 0.22f), Skin = new Color(0.78f, 0.56f, 0.42f),
                              Beard = new Color(0.85f, 0.83f, 0.78f), Flame = new Color(1f, 0.78f, 0.36f);
        static readonly Color RingIdle = new Color(1f, 0.78f, 0.35f, 0.38f), RingNear = new Color(1f, 0.88f, 0.5f, 0.95f);

        SiegeShop shop;
        Transform merchant, head, coin;
        Light glow;
        Vector3 coinAt;
        readonly List<Material> materials = new List<Material>();
        Material ring;
        Mesh cone;

        public void Build(SiegeShop owner)
        {
            shop = owner;
            cone = Cone();
            BuildCounter();
            BuildAwning();
            BuildWares();
            BuildMerchant();
            BuildLanterns();
            BuildCoin();
            BuildRing();
        }

        Transform Part(PrimitiveType shape, Color color, float x, float y, float z, float w, float h, float d, float pitch = 0f, float yaw = 0f, float roll = 0f, Transform parent = null) =>
            SiegeBody.Part(parent != null ? parent : transform, shape, color, new Vector3(x, y, z), new Vector3(w, h, d), new Vector3(pitch, yaw, roll));

        Transform ConePart(Color color, float x, float y, float z, float w, float h, float d, Transform parent, float pitch = 0f)
        {
            Transform t = Part(PrimitiveType.Cube, color, x, y, z, w, h, d, pitch, 0f, 0f, parent);
            t.GetComponent<MeshFilter>().sharedMesh = cone;
            return t;
        }

        Material Unlit(Color color, int queue = -1)
        {
            Material m = VisualUtil.UnlitMaterial(color, queue);
            materials.Add(m);
            return m;
        }

        // --- The stall ------------------------------------------------------------------------------------------------------

        void BuildCounter()
        {
            Part(PrimitiveType.Cube, WoodDark, 0f, 0.06f, -0.25f, 4.3f, 0.12f, 2.8f);
            // The rug in front of it, where to stand.
            Part(PrimitiveType.Cube, Gold, 0f, 0.02f, 2.05f, 2.9f, 0.05f, 1.5f);
            Part(PrimitiveType.Cube, Red, 0f, 0.03f, 2.05f, 2.7f, 0.05f, 1.3f);

            Part(PrimitiveType.Cube, WoodDark, 0f, 0.55f, 0.7f, 3.4f, 0.95f, 0.66f);
            for (int i = 0; i < 8; i++) Part(PrimitiveType.Cube, i % 2 == 0 ? Wood : WoodLight * 0.85f, -1.487f + i * 0.425f, 0.55f, 1.04f, 0.4f, 0.86f, 0.05f);
            Part(PrimitiveType.Cube, WoodLight, 0f, 1.06f, 0.7f, 3.75f, 0.1f, 0.96f);
            // A cloth over the middle, hanging down the front.
            Part(PrimitiveType.Cube, Red, 0f, 1.115f, 0.72f, 1.5f, 0.025f, 1.0f);
            Part(PrimitiveType.Cube, Red, 0f, 0.86f, 1.21f, 1.5f, 0.52f, 0.03f);
            Part(PrimitiveType.Cube, Gold, 0f, 0.62f, 1.225f, 1.5f, 0.07f, 0.03f);

            Part(PrimitiveType.Cube, WoodDark, 0f, 1.35f, -1.55f, 3.6f, 2.4f, 0.08f);
            foreach (float side in new[] { -1f, 1f })
            {
                Part(PrimitiveType.Cylinder, Wood, side * 1.85f, 1.45f, 0.1f, 0.14f, 1.45f, 0.14f);
                Part(PrimitiveType.Cylinder, Wood, side * 1.85f, 1.35f, -1.5f, 0.14f, 1.35f, 0.14f);
                Part(PrimitiveType.Cube, Wood, side * 1.85f, 1.15f, -0.7f, 0.08f, 0.1f, 1.6f);
            }
            // Stock beside the counter.
            Part(PrimitiveType.Cube, WoodLight, -1.75f, 0.42f, -0.55f, 0.62f, 0.62f, 0.62f, 0f, 14f);
            Part(PrimitiveType.Cube, WoodDark, -1.75f, 0.42f, -0.55f, 0.65f, 0.1f, 0.65f, 0f, 14f);
            Part(PrimitiveType.Cylinder, Wood, 1.72f, 0.5f, -0.6f, 0.6f, 0.42f, 0.6f);
            foreach (float y in new[] { 0.25f, 0.75f }) Part(PrimitiveType.Cylinder, Iron, 1.72f, y, -0.6f, 0.64f, 0.035f, 0.64f);
        }

        // Two slopes from a ridge, in stripes, with a scalloped edge to the front.
        void BuildAwning()
        {
            const int stripes = 9;
            const float width = 4.5f, each = width / stripes;
            const float ridgeY = 3.25f, ridgeZ = -0.85f, frontY = 2.85f, frontZ = 0.12f, backY = 2.75f, backZ = -1.8f;
            for (int i = 0; i < stripes; i++)
            {
                float x = -width * 0.5f + (i + 0.5f) * each;
                Color c = i % 2 == 0 ? Red : Cream;
                Slope(x, each, c, ridgeY, ridgeZ, frontY, frontZ);
                Slope(x, each, c * 0.85f, ridgeY, ridgeZ, backY, backZ);
                Part(PrimitiveType.Cube, c, x, frontY - 0.1f, frontZ, each, 0.22f, 0.05f);
                Part(PrimitiveType.Sphere, c, x, frontY - 0.21f, frontZ, each, 0.26f, 0.05f);
            }
            Part(PrimitiveType.Cylinder, GoldDark, 0f, ridgeY + 0.03f, ridgeZ, 0.09f, width * 0.5f + 0.08f, 0.09f, 0f, 0f, 90f);
            foreach (float side in new[] { -1f, 1f }) Part(PrimitiveType.Sphere, Gold, side * (width * 0.5f + 0.1f), ridgeY + 0.03f, ridgeZ, 0.2f, 0.2f, 0.2f);
        }

        void Slope(float x, float width, Color color, float y0, float z0, float y1, float z1)
        {
            float run = z1 - z0, fall = y1 - y0;
            Part(PrimitiveType.Cube, color, x, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f, width, 0.06f, Mathf.Sqrt(run * run + fall * fall) + 0.03f, -Mathf.Atan2(fall, run) * Mathf.Rad2Deg);
        }

        void BuildWares()
        {
            const float top = 1.12f;
            // Potions.
            Potion(-1.6f, 0.62f, new Color(0.85f, 0.12f, 0.12f), 1.15f);
            Potion(-1.32f, 0.9f, new Color(0.18f, 0.4f, 0.95f), 1f);
            Potion(-1.08f, 0.6f, new Color(0.2f, 0.75f, 0.3f), 0.9f);

            // A sword on the cloth.
            var sword = new GameObject("Sword").transform;
            sword.SetParent(transform, false);
            sword.localPosition = new Vector3(-0.1f, top + 0.05f, 0.82f);
            sword.localRotation = Quaternion.Euler(0f, 80f, 0f);
            Part(PrimitiveType.Cube, Steel, 0f, 0f, 0.3f, 0.13f, 0.035f, 0.85f, 0f, 0f, 0f, sword);
            Part(PrimitiveType.Cube, Steel, 0f, 0f, 0.72f, 0.092f, 0.034f, 0.092f, 0f, 45f, 0f, sword);
            Part(PrimitiveType.Cube, Gold, 0f, 0f, -0.14f, 0.42f, 0.07f, 0.08f, 0f, 0f, 0f, sword);
            Part(PrimitiveType.Cube, WoodDark, 0f, 0f, -0.3f, 0.06f, 0.05f, 0.26f, 0f, 0f, 0f, sword);
            Part(PrimitiveType.Sphere, Gold, 0f, 0f, -0.46f, 0.11f, 0.11f, 0.11f, 0f, 0f, 0f, sword);

            // A helmet, and a chest of coins.
            Part(PrimitiveType.Sphere, Steel, 0.98f, top + 0.2f, 0.62f, 0.4f, 0.46f, 0.42f);
            Part(PrimitiveType.Cube, Color.black, 0.98f, top + 0.2f, 0.82f, 0.28f, 0.055f, 0.06f);
            Part(PrimitiveType.Cube, Gold, 0.98f, top + 0.27f, 0.81f, 0.055f, 0.32f, 0.06f, -8f);
            Part(PrimitiveType.Cube, Red, 0.98f, top + 0.47f, 0.58f, 0.07f, 0.18f, 0.42f);
            Part(PrimitiveType.Cube, Wood, 1.5f, top + 0.12f, 0.68f, 0.46f, 0.24f, 0.34f, 0f, -12f);
            Part(PrimitiveType.Cube, WoodLight, 1.46f, top + 0.36f, 0.47f, 0.46f, 0.3f, 0.06f, -22f, -12f);
            for (int i = 0; i < 9; i++)
            {
                float a = i * 2.4f, r = 0.045f * Mathf.Sqrt(i) + 0.01f;
                Part(PrimitiveType.Cylinder, i % 3 == 0 ? GoldDark * 1.3f : Gold, 1.5f + Mathf.Cos(a) * r * 1.3f, top + 0.25f + 0.008f * (9 - i), 0.68f + Mathf.Sin(a) * r * 0.8f,
                    0.12f, 0.012f, 0.12f, i * 37f % 24f, 0f, i * 53f % 24f);
            }

            // A shield leaning against the front.
            Part(PrimitiveType.Cylinder, GoldDark, 1.2f, 0.52f, 1.17f, 0.86f, 0.035f, 0.86f, 78f);
            Part(PrimitiveType.Cylinder, new Color(0.16f, 0.27f, 0.5f), 1.2f, 0.53f, 1.19f, 0.72f, 0.035f, 0.72f, 78f);
            Part(PrimitiveType.Sphere, Gold, 1.2f, 0.53f, 1.22f, 0.24f, 0.24f, 0.16f);

            void Potion(float x, float z, Color c, float size)
            {
                Part(PrimitiveType.Sphere, c, x, top + 0.11f * size, z, 0.24f * size, 0.24f * size, 0.24f * size);
                Part(PrimitiveType.Cylinder, c * 0.8f, x, top + 0.26f * size, z, 0.09f * size, 0.06f * size, 0.09f * size);
                Part(PrimitiveType.Cylinder, WoodLight, x, top + 0.34f * size, z, 0.08f * size, 0.03f * size, 0.08f * size);
            }
        }

        // A stout figure in a hooded robe, hands on the counter.
        void BuildMerchant()
        {
            merchant = new GameObject("Merchant").transform;
            merchant.SetParent(transform, false);
            merchant.localPosition = new Vector3(0f, 0.12f, -0.22f);
            ConePart(Robe, 0f, 0f, 0f, 1.15f, 1.75f, 0.95f, merchant);
            Part(PrimitiveType.Sphere, Robe, 0f, 1.12f, 0f, 0.86f, 0.5f, 0.6f, 0f, 0f, 0f, merchant);
            Part(PrimitiveType.Cylinder, Gold, 0f, 0.86f, 0f, 0.7f, 0.035f, 0.58f, 0f, 0f, 0f, merchant);
            foreach (float side in new[] { -1f, 1f })
            {
                Part(PrimitiveType.Capsule, RobeDark, side * 0.42f, 1.08f, 0.3f, 0.24f, 0.32f, 0.24f, 78f, side * -8f, 0f, merchant);
                Part(PrimitiveType.Sphere, Skin, side * 0.38f, 1.03f, 0.63f, 0.17f, 0.14f, 0.18f, 0f, 0f, 0f, merchant);
            }

            head = new GameObject("Head").transform;
            head.SetParent(merchant, false);
            head.localPosition = new Vector3(0f, 1.5f, 0.04f);
            Part(PrimitiveType.Sphere, RobeDark, 0f, 0.05f, -0.07f, 0.54f, 0.58f, 0.52f, 0f, 0f, 0f, head);
            ConePart(RobeDark, 0f, 0.2f, -0.1f, 0.48f, 0.5f, 0.48f, head, -22f);
            Part(PrimitiveType.Sphere, Skin, 0f, 0.02f, 0.05f, 0.4f, 0.44f, 0.42f, 0f, 0f, 0f, head);
            Part(PrimitiveType.Sphere, Skin * 0.92f, 0f, 0f, 0.27f, 0.09f, 0.1f, 0.1f, 0f, 0f, 0f, head);
            Part(PrimitiveType.Sphere, Beard, 0f, -0.17f, 0.15f, 0.34f, 0.36f, 0.24f, 0f, 0f, 0f, head);
            foreach (float side in new[] { -1f, 1f })
            {
                Part(PrimitiveType.Sphere, Color.black, side * 0.085f, 0.07f, 0.235f, 0.05f, 0.055f, 0.04f, 0f, 0f, 0f, head);
                Part(PrimitiveType.Cube, Beard, side * 0.09f, 0.125f, 0.24f, 0.11f, 0.03f, 0.04f, 0f, 0f, side * 8f, head);
            }
        }

        // One hangs from each front post. A single light between them does the work of both.
        void BuildLanterns()
        {
            Material flame = Unlit(Flame), haze = Unlit(new Color(1f, 0.7f, 0.25f, 0.16f), 3000);
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * 1.85f;
                const float y = 2.12f, z = 0.55f;
                Part(PrimitiveType.Cube, Iron, x, 2.52f, 0.33f, 0.05f, 0.05f, 0.5f);
                Part(PrimitiveType.Cube, Iron, x, 2.42f, z, 0.025f, 0.2f, 0.025f);
                Part(PrimitiveType.Cube, Iron, x, y + 0.2f, z, 0.26f, 0.05f, 0.26f, 0f, 45f);
                Part(PrimitiveType.Cube, Iron, x, y - 0.19f, z, 0.26f, 0.05f, 0.26f, 0f, 45f);
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI * 0.5f;
                    Part(PrimitiveType.Cube, Iron, x + Mathf.Cos(a) * 0.15f, y, z + Mathf.Sin(a) * 0.15f, 0.03f, 0.38f, 0.03f);
                }
                Glow(Part(PrimitiveType.Sphere, Flame, x, y, z, 0.2f, 0.28f, 0.2f), flame);
                Glow(Part(PrimitiveType.Sphere, Flame, x, y, z, 0.7f, 0.7f, 0.7f), haze);
            }
            var go = new GameObject("Lantern Light");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 2.5f, 1.4f);
            glow = go.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.72f, 0.4f);
            glow.range = 8f;
            glow.intensity = 2f;
            glow.shadows = LightShadows.None;
        }

        // Turning over the roof, high enough to be seen past a crowd.
        void BuildCoin()
        {
            coinAt = new Vector3(0f, 4.4f, -0.7f);
            coin = new GameObject("Coin").transform;
            coin.SetParent(transform, false);
            coin.localPosition = coinAt;
            // Drawn in this order: unlit surfaces are sorted by their centres, which here are all the same.
            Material rim = Unlit(new Color(0.72f, 0.45f, 0.1f), 3001), face = Unlit(new Color(1f, 0.76f, 0.26f), 3002), mark = Unlit(new Color(1f, 0.93f, 0.62f), 3003);
            Glow(Part(PrimitiveType.Cylinder, Gold, 0f, 0f, 0f, 1f, 0.06f, 1f, 90f, 0f, 0f, coin), rim);
            Glow(Part(PrimitiveType.Cylinder, Gold, 0f, 0f, 0f, 0.8f, 0.07f, 0.8f, 90f, 0f, 0f, coin), face);
            Glow(Part(PrimitiveType.Cube, Gold, 0f, 0f, 0f, 0.3f, 0.3f, 0.16f, 0f, 0f, 45f, coin), mark);
        }

        static void Glow(Transform part, Material material)
        {
            var r = part.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        void BuildRing()
        {
            var go = new GameObject("Reach");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * RingHeight;
            ring = Unlit(RingIdle, 3000);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = ring;
            line.widthMultiplier = 0.12f;
            line.useWorldSpace = false;
            line.loop = true;
            line.alignment = LineAlignment.TransformZ; // flat on the floor
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.positionCount = RingPoints;
            for (int i = 0; i < RingPoints; i++)
            {
                float a = i * Mathf.PI * 2f / RingPoints;
                line.SetPosition(i, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * SiegeShop.Reach);
            }
        }

        // One unit across and high, standing on its base.
        static Mesh Cone()
        {
            const int sides = 20;
            var points = new Vector3[sides * 3 + 1];
            var faces = new int[sides * 6];
            points[sides * 3] = Vector3.zero;
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                var rim = new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f);
                points[i] = rim;
                points[sides + i] = Vector3.up; // a tip of its own per side, so it is shaded round
                points[sides * 2 + i] = rim;
                int next = (i + 1) % sides;
                faces[i * 6] = i;
                faces[i * 6 + 1] = sides + i;
                faces[i * 6 + 2] = next;
                faces[i * 6 + 3] = sides * 2 + i;
                faces[i * 6 + 4] = sides * 2 + next;
                faces[i * 6 + 5] = sides * 3;
            }
            var mesh = new Mesh { name = "Cone", vertices = points, triangles = faces };
            mesh.RecalculateNormals();
            return mesh;
        }

        // --- Alive ----------------------------------------------------------------------------------------------------------

        void Update()
        {
            if (merchant == null) return;
            NetPlayer me = NetPlayer.Local;
            bool near = me != null && !me.Health.IsDead && shop.InReach(me.transform.position);
            ring.color = Color.Lerp(ring.color, near ? RingNear : RingIdle, 1f - Mathf.Exp(-10f * Time.deltaTime));

            merchant.localScale = new Vector3(1f, 1f + 0.012f * Mathf.Sin(Time.time * 2.1f), 1f);
            // Looks at a customer, and at the plaza when there is none.
            Quaternion look = Quaternion.identity;
            if (near)
            {
                Vector3 to = transform.InverseTransformPoint(me.transform.position) - merchant.localPosition;
                look = Quaternion.Euler(-4f, Mathf.Clamp(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -70f, 70f), 0f);
            }
            head.localRotation = Quaternion.Slerp(head.localRotation, look, 1f - Mathf.Exp(-6f * Time.deltaTime));

            coin.localPosition = coinAt + Vector3.up * (0.1f * Mathf.Sin(Time.time * 1.8f));
            // Turns to and fro facing the camera, which always looks north: edge-on it would vanish.
            // Makes room for the key that is shown over the stall to a player standing at it.
            coin.localScale = Vector3.one * Mathf.MoveTowards(coin.localScale.x, near ? 0f : 1f, 5f * Time.deltaTime);
            coin.rotation = Quaternion.Euler(28f, 50f * Mathf.Sin(Time.time * 1.5f), 0f);
            glow.intensity = 2f + 0.18f * Mathf.Sin(Time.time * 7f) * Mathf.Sin(Time.time * 3.3f);
        }

        void OnDestroy()
        {
            foreach (Material m in materials) if (m != null) Destroy(m);
            if (cone != null) Destroy(cone);
        }
    }
}
