using System.Collections.Generic;
using Anathema.Abilities;
using Anathema.Combat;
using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    // What the merchant's shop shows beyond the room itself: the counter and the merchant behind it (Art/siege_shop.py), their
    // lantern light, a coin turning over the roof to find it by, and a line on the floor round the spot that counts as standing
    // at it. Visuals only, on every machine with a screen. Built facing +Z, the counter to the front.
    //
    // The merchant is posed here, bone by bone, like the champions are: he breathes, shifts his weight, turns a coin in his
    // fingers, watches whoever stands at his counter, and tosses the coin when he sells something.
    public class SiegeStall : MonoBehaviour
    {
        public const string Prefab = "Siege/ShopStall"; // under Resources; made with the map (SiegeSceneBuilder)
        public const string Merchant = "Merchant";

        const int RingPoints = 60;
        const float RingHeight = 0.12f; // just above the floor, under everyone's feet
        const float SaleSeconds = 1.1f;

        static readonly Color RingIdle = new Color(1f, 0.78f, 0.35f, 0.38f), RingNear = new Color(1f, 0.88f, 0.5f, 0.95f);

        SiegeShop shop;
        Transform keeper, coin;
        LimbPose pose;
        Light glow;
        Vector3 coinAt;
        float look, nod, soldAt = -10f;
        readonly List<Material> materials = new List<Material>();
        readonly Dictionary<SiegeHero, int[]> owned = new Dictionary<SiegeHero, int[]>();
        Material ring;

        // The spot in front of the counter is where the shop itself stands, so the counter is this far behind it.
        static float Counter => SiegeMap.ShopRoom.yMax - SiegeMap.Shop.z;

        public void Build(SiegeShop owner)
        {
            shop = owner;
            GameObject stall = Instantiate(Resources.Load<GameObject>(Prefab), transform);
            stall.transform.localPosition = Vector3.back * Counter;
            keeper = stall.transform.Find(Merchant);
            pose = new LimbPose(keeper, "Hips", "Spine", "Head", "Lantern", "UpperArm_L", "UpperArm_R", "Forearm_R", "Coin");
            BuildLight();
            BuildCoin();
            BuildRing();
        }

        Material Unlit(Color color, int queue = -1)
        {
            Material m = VisualUtil.UnlitMaterial(color, queue);
            materials.Add(m);
            return m;
        }

        // One light between the two lanterns does the work of both.
        void BuildLight()
        {
            var go = new GameObject("Lantern Light");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 3f, 0.3f - Counter);
            glow = go.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.72f, 0.4f);
            glow.range = 8f;
            glow.shadows = LightShadows.None;
        }

        // High enough to be seen past a crowd.
        void BuildCoin()
        {
            coinAt = new Vector3(0f, 4.9f, -Counter - 2.2f);
            coin = new GameObject("Coin").transform;
            coin.SetParent(transform, false);
            coin.localPosition = coinAt;
            // Drawn in this order: unlit surfaces are sorted by their centres, which here are all the same.
            Material rim = Unlit(new Color(0.72f, 0.45f, 0.1f), 3001), face = Unlit(new Color(1f, 0.76f, 0.26f), 3002), mark = Unlit(new Color(0.45f, 0.26f, 0.06f), 3003);
            Glow(PrimitiveType.Cylinder, new Vector3(1f, 0.06f, 1f), 90f, rim);
            Glow(PrimitiveType.Cylinder, new Vector3(0.8f, 0.07f, 0.8f), 90f, face);
            Glow(PrimitiveType.Cube, new Vector3(0.26f, 0.26f, 0.16f), 0f, mark);
        }

        void Glow(PrimitiveType shape, Vector3 size, float pitch, Material material)
        {
            var r = SiegeBody.Part(coin, shape, Color.white, Vector3.zero, size, new Vector3(pitch, 0f, 0f)).GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        // As much of the circle as lies on the customers' side of the counter.
        void BuildRing()
        {
            var go = new GameObject("Reach");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * RingHeight;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            ring = Unlit(RingIdle, 3000);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = ring;
            line.widthMultiplier = 0.12f;
            line.useWorldSpace = false;
            line.alignment = LineAlignment.TransformZ; // flat on the floor
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.positionCount = RingPoints;
            float below = Mathf.Asin(Counter / SiegeShop.Reach);
            for (int i = 0; i < RingPoints; i++)
            {
                float a = Mathf.Lerp(-below, Mathf.PI + below, i / (RingPoints - 1f));
                line.SetPosition(i, new Vector3(Mathf.Cos(a), -Mathf.Sin(a), 0f) * SiegeShop.Reach);
            }
        }

        // --- Alive ----------------------------------------------------------------------------------------------------------

        void Update()
        {
            if (pose == null) return;
            NetPlayer me = NetPlayer.Local, customer = null;
            bool near = me != null && !me.Health.IsDead && shop.InReach(me.transform.position);
            float nearest = float.MaxValue;
            foreach (NetPlayer p in NetPlayer.All)
            {
                if (p == null || p.Health.IsDead || !shop.InReach(p.transform.position)) continue;
                if (SiegeHero.Of(p.gameObject) is SiegeHero hero && Bought(hero)) soldAt = Time.time;
                float away = (p.transform.position - keeper.position).sqrMagnitude;
                if (away >= nearest) continue;
                nearest = away;
                customer = p;
            }

            ring.color = Color.Lerp(ring.color, near ? RingNear : RingIdle, 1f - Mathf.Exp(-10f * Time.deltaTime));
            coin.localPosition = coinAt + Vector3.up * (0.1f * Mathf.Sin(Time.time * 1.8f));
            // Makes room for the key that is shown over the stall to a player standing at it.
            coin.localScale = Vector3.one * Mathf.MoveTowards(coin.localScale.x, near ? 0f : 1f, 5f * Time.deltaTime);
            // Turns to and fro facing the camera, which always looks north: edge-on it would vanish.
            coin.rotation = Quaternion.Euler(28f, 50f * Mathf.Sin(Time.time * 1.5f), 0f);
            glow.intensity = 1.9f + 0.18f * Mathf.Sin(Time.time * 7f) * Mathf.Sin(Time.time * 3.3f);
            Pose(customer);
        }

        void Pose(NetPlayer customer)
        {
            float t = Time.time;
            // Without a customer he looks over his wares, from one end of the counter to the other.
            float wantLook = 34f * Mathf.Sin(t * 0.5f) * Mathf.Abs(Mathf.Sin(t * 0.23f)), wantNod = 13f;
            if (customer != null)
            {
                Vector3 to = keeper.InverseTransformPoint(customer.transform.position);
                wantLook = Mathf.Clamp(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -75f, 75f);
                wantNod = -4f;
            }
            float ease = 1f - Mathf.Exp(-5f * Time.deltaTime);
            look = Mathf.Lerp(look, wantLook, ease);
            nod = Mathf.Lerp(nod, wantNod, ease);

            float sale = Mathf.Clamp01((t - soldAt) / SaleSeconds), swing = Mathf.Sin(sale * Mathf.PI); // 0 when nothing was just sold
            float breath = Mathf.Sin(t * 1.9f), sway = Mathf.Sin(t * 0.7f);
            Vector3 up = Vector3.up, right = keeper.right, ahead = keeper.forward;

            pose.Reset();
            pose.Rotate("Hips", ahead, sway * 1.6f);
            Lift("Spine", 0.012f * breath);
            pose.Rotate("Spine", right, 1.4f * breath + 5f * swing);
            pose.Rotate("Spine", up, look * 0.3f);
            pose.Rotate("Head", up, look * 0.6f);
            pose.Rotate("Head", right, nod + 11f * Mathf.Sin(sale * Mathf.PI * 3f) * (1f - sale));
            pose.Rotate("Head", ahead, 3f * Mathf.Sin(t * 0.9f));
            pose.Rotate("UpperArm_L", right, -1.5f * breath);
            pose.Rotate("UpperArm_R", right, 2f * breath - 16f * swing);
            pose.Rotate("Forearm_R", right, 4f * Mathf.Sin(t * 1.1f) - 22f * swing);
            pose.Rotate("Lantern", right, 6f * Mathf.Sin(t * 1.4f) + 14f * Mathf.Sin(sale * Mathf.PI * 4f) * (1f - sale));
            pose.Rotate("Lantern", ahead, 5f * Mathf.Sin(t * 1.1f + 1f));
            // Turned in the fingers; tossed up spinning for a sale.
            pose.Rotate("Coin", up, 55f * Mathf.Sin(t * 0.8f));
            if (sale < 1f)
            {
                Lift("Coin", 3.6f * sale * (1f - sale));
                pose.Rotate("Coin", right, sale * 1080f);
            }
        }

        void Lift(string bone, float by)
        {
            Transform t = pose.Get(bone);
            if (t != null) t.position += Vector3.up * by;
        }

        // Whether this hero owns something they didn't a moment ago, wherever they put it. Equipment reaches every machine, so the
        // merchant sees every customer's purchase and not just the local player's.
        bool Bought(SiegeHero hero)
        {
            bool known = owned.TryGetValue(hero, out int[] before), bought = false;
            int[] now = hero.Items.Held();
            if (known)
                foreach (int item in now)
                    if (item != SiegeItemCatalog.None && Times(now, item) > Times(before, item)) bought = true;
            owned[hero] = now;
            return bought;

            // Counted, so that moving something isn't a purchase.
            static int Times(int[] items, int item) => System.Array.FindAll(items, i => i == item).Length;
        }

        void OnDestroy()
        {
            foreach (Material m in materials) if (m != null) Destroy(m);
        }
    }
}
