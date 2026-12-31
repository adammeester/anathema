using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace Anathema.Siege
{
    // Where every enemy stands and how it is doing, packed for the other machines. It goes out 15 times a second to every
    // player, so its size is what a crowd costs the connection: 9 bytes for an unhurt enemy, 11 for a hurt one.
    //
    // A snapshot that doesn't fit in one packet is split. Each message can be read without the others, so a lost one only
    // leaves its own enemies where they were until the next.
    public static class SiegeSnapshot
    {
        public struct Entry
        {
            public int Id;
            public Vector3 Position;
            public float Yaw;    // degrees
            public float Health; // share of the maximum, which came with the spawn
            public int Flags;    // SiegeEnemy.ReadFlags
        }

        // An enemy that has just come. Sent once, reliably. Its theme goes with it, because the other machines may not have heard yet
        // that a gate has fallen, and would show the wrong one for as long as it lives.
        public struct Arrival
        {
            public int Id;
            public SiegeEnemyKind Kind;
            public bool Elite;
            public SiegeTheme Theme;
            public Vector3 Position;
            public float Health; // its maximum

            public void Write(FastBufferWriter w)
            {
                w.WriteValueSafe(Id);
                w.WriteValueSafe((byte)Kind);
                w.WriteValueSafe(Elite);
                w.WriteValueSafe((byte)Theme);
                w.WriteValueSafe(Position);
                w.WriteValueSafe(Health);
            }

            public static Arrival Read(FastBufferReader r)
            {
                r.ReadValueSafe(out int id);
                r.ReadValueSafe(out byte kind);
                r.ReadValueSafe(out bool elite);
                r.ReadValueSafe(out byte theme);
                r.ReadValueSafe(out Vector3 position);
                r.ReadValueSafe(out float health);
                return new Arrival { Id = id, Kind = (SiegeEnemyKind)kind, Elite = elite, Theme = (SiegeTheme)theme, Position = position, Health = health };
            }
        }

        // Unreliable messages have to fit in one packet: Netcode refuses more than about 1,260 bytes, and routes over the
        // internet may carry a little less than that.
        public const int MaxBytes = 1200;

        const int HeaderBytes = 5, UnhurtBytes = 9, HurtBytes = 11;
        const float StepsPerMetre = 50f; // reaches 655 m either way
        const int Hurt = 1 << 15;        // above every flag of SiegeEnemy; without it no health is sent

        // Packs the entries from `from` on until the message is full. Returns the index of the first one left out.
        public static int Write(FastBufferWriter w, List<Entry> entries, int from)
        {
            int to = from, bytes = HeaderBytes, lowest = int.MaxValue, highest = int.MinValue;
            for (; to < entries.Count && to - from < byte.MaxValue; to++)
            {
                int id = entries[to].Id, size = entries[to].Health < 1f ? HurtBytes : UnhurtBytes;
                // Ids are sent as the distance from the lowest one. They count up for the whole of an endless run.
                int low = Mathf.Min(lowest, id), high = Mathf.Max(highest, id);
                if (bytes + size > MaxBytes || high - low > ushort.MaxValue) break;
                bytes += size;
                lowest = low;
                highest = high;
            }

            w.WriteValueSafe(lowest);
            w.WriteValueSafe((byte)(to - from));
            for (int i = from; i < to; i++)
            {
                Entry e = entries[i];
                bool hurt = e.Health < 1f;
                w.WriteValueSafe((ushort)(e.Id - lowest));
                w.WriteValueSafe(Step(e.Position.x));
                w.WriteValueSafe(Step(e.Position.z));
                w.WriteValueSafe((byte)Mathf.RoundToInt(Mathf.Repeat(e.Yaw, 360f) / 360f * 255f));
                w.WriteValueSafe((ushort)(e.Flags & ~Hurt | (hurt ? Hurt : 0)));
                if (hurt) w.WriteValueSafe((ushort)Mathf.RoundToInt(Mathf.Max(0f, e.Health) * ushort.MaxValue));
            }
            return to;
        }

        // Adds what one message holds to `entries`.
        public static void Read(FastBufferReader r, List<Entry> entries)
        {
            r.ReadValueSafe(out int lowest);
            r.ReadValueSafe(out byte count);
            for (int i = 0; i < count; i++)
            {
                r.ReadValueSafe(out ushort id);
                r.ReadValueSafe(out short x);
                r.ReadValueSafe(out short z);
                r.ReadValueSafe(out byte yaw);
                r.ReadValueSafe(out ushort flags);
                ushort health = ushort.MaxValue;
                if ((flags & Hurt) != 0) r.ReadValueSafe(out health);
                entries.Add(new Entry
                {
                    Id = lowest + id,
                    Position = new Vector3(x / StepsPerMetre, 0f, z / StepsPerMetre),
                    Yaw = yaw / 255f * 360f,
                    Health = health / (float)ushort.MaxValue,
                    Flags = flags & ~Hurt,
                });
            }
        }

        static short Step(float metres) => (short)Mathf.Clamp(Mathf.RoundToInt(metres * StepsPerMetre), short.MinValue, short.MaxValue);
    }
}
