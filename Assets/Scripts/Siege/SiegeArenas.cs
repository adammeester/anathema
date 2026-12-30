using UnityEngine;

namespace Anathema.Siege
{
    // The round floors the special events are held on, far enough from the map and from each other that no camera, ability or
    // enemy reaches from one to the next. One is for everybody; the others are a duel each, of which a run uses the first. They exist on every machine for the whole run, and SiegeMap keeps characters on them as it does on the map.
    public static class SiegeArenas
    {
        public const int Common = 0, FirstDuel = 1;
        public const int Count = FirstDuel + SiegeTuning.MaxPlayers;
        public const float CommonRadius = 17f, DuelRadius = 13f;
        // In Resources: the stonework (SiegeSceneBuilder.Arenas). What holds characters in is made here, on a server as well.
        public const string CommonPrefab = "Siege/ArenaCommon", DuelPrefab = "Siege/ArenaDuel";

        // Within what an enemy's position travels as: 327 m from the shrine along either axis.
        const float Off = 200f, Apart = 90f, Around = Apart * 0.5f;

        public static float Radius(int arena) => arena == Common ? CommonRadius : DuelRadius;

        public static Vector3 Centre(int arena) => arena == Common ? new Vector3(0f, 0f, -Off) : new Vector3((arena - FirstDuel - 1) * Apart, 0f, Off);

        // The arena a point belongs to, off its floor as well, or -1 for the map and everything round it.
        public static int At(Vector3 p)
        {
            p.y = 0f;
            if (p.sqrMagnitude < (Off - Around) * (Off - Around)) return -1; // nearly always
            for (int i = 0; i < Count; i++)
                if ((p - Centre(i)).sqrMagnitude < Around * Around) return i;
            return -1;
        }

        // How far a point is from the edge of an arena's floor: negative outside.
        public static float Room(int arena, Vector3 p)
        {
            Vector3 off = p - Centre(arena);
            off.y = 0f;
            return Radius(arena) - off.magnitude;
        }

        public static Vector3 Keep(int arena, Vector3 p, float radius)
        {
            Vector3 off = p - Centre(arena);
            off.y = 0f;
            return Centre(arena) + Vector3.ClampMagnitude(off, Radius(arena) - radius);
        }

        // Where player `index` of `count` starts: in the lower half, side by side, across from whatever they face.
        public static Vector3 Start(int arena, int index, int count) =>
            Centre(arena) + new Vector3((index - (count - 1) * 0.5f) * 3f, 0.1f, -Radius(arena) * 0.5f);

        // Where their opponent starts.
        public static Vector3 Opposite(int arena) => Centre(arena) + Vector3.forward * (Radius(arena) * 0.45f);

        // Where the second of two players starts who fight each other: as far from the middle as the first.
        public static Vector3 Across(int arena) => Centre(arena) + new Vector3(0f, 0.1f, Radius(arena) * 0.5f);

        // --- Building them --------------------------------------------------------------------------------------------------

        public static void Build(Transform parent)
        {
            for (int i = 0; i < Count; i++)
            {
                var arena = new GameObject("Arena " + i);
                arena.transform.SetParent(parent, false);
                arena.transform.position = Centre(i);
                Hold(arena.transform, Radius(i));
                if (Net.NetGame.IsDedicated) continue;
                var stone = Resources.Load<GameObject>(i == Common ? CommonPrefab : DuelPrefab);
                if (stone != null) Object.Instantiate(stone, arena.transform, false);
                else SiegeBody.Part(arena.transform, PrimitiveType.Cylinder, new Color(0.3f, 0.31f, 0.34f), Vector3.down * 0.05f, new Vector3(Radius(i) * 2f, 0.05f, Radius(i) * 2f));
            }
        }

        // Solid ground, and a ring of walls that is solid all the way out, so no leap or blink finds a place to land beyond it.
        static void Hold(Transform arena, float radius)
        {
            const float Thick = 24f, Low = -1f, High = 8f;
            const int Pieces = 24;
            var ground = new GameObject("Ground").AddComponent<BoxCollider>();
            ground.transform.SetParent(arena, false);
            ground.center = Vector3.down * 0.5f;
            ground.size = new Vector3((radius + Thick) * 2f, 1f, (radius + Thick) * 2f);

            float slant = Mathf.Tan(Mathf.PI / Pieces);
            for (int i = 0; i < Pieces; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, 360f * i / Pieces, 0f);
                var wall = new GameObject("Edge").AddComponent<BoxCollider>();
                wall.transform.SetParent(arena, false);
                wall.transform.SetLocalPositionAndRotation(turn * Vector3.forward * radius, turn);
                wall.center = new Vector3(0f, (Low + High) * 0.5f, Thick * 0.5f);
                wall.size = new Vector3((radius + Thick) * slant * 2f, High - Low, Thick);
            }
        }
    }
}
