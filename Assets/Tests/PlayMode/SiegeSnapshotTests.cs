using System.Collections.Generic;
using System.Linq;
using Anathema.Siege;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Anathema.Tests
{
    // What a crowd costs the connection, and that it arrives as it was sent. That it arrives at all needs a second machine.
    public class SiegeSnapshotTests
    {
        // Netcode's own limit for an unreliable message (NetworkManager.MaximumTransmissionUnitSize when nobody changes it),
        // with room for its headers.
        const int NetcodeLimit = 1296 - 40;

        static List<SiegeSnapshot.Entry> Crowd(int count, float health, int firstId = 1) => Enumerable.Range(0, count).Select(i => new SiegeSnapshot.Entry
        {
            Id = firstId + i,
            Position = new Vector3(-40f + i * 0.73f, 0f, 38f - i * 0.41f),
            Yaw = i * 37f % 360f,
            Health = health,
            Flags = i % 1024,
        }).ToList();

        static List<SiegeSnapshot.Entry> Send(List<SiegeSnapshot.Entry> crowd, out List<int> sizes)
        {
            sizes = new List<int>();
            var arrived = new List<SiegeSnapshot.Entry>();
            for (int next = 0; next < crowd.Count;)
            {
                using var w = new FastBufferWriter(SiegeSnapshot.MaxBytes, Allocator.Temp);
                int before = next;
                next = SiegeSnapshot.Write(w, crowd, next);
                Assert.Greater(next, before, "a message with nobody in it");
                sizes.Add(w.Length);
                using var r = new FastBufferReader(w, Allocator.Temp);
                SiegeSnapshot.Read(r, arrived);
                Assert.AreEqual(w.Length, r.Position, "bytes left over");
            }
            return arrived;
        }

        static void AssertSame(List<SiegeSnapshot.Entry> sent, List<SiegeSnapshot.Entry> arrived)
        {
            Assert.AreEqual(sent.Count, arrived.Count);
            for (int i = 0; i < sent.Count; i++)
            {
                Assert.AreEqual(sent[i].Id, arrived[i].Id);
                Assert.Less(Vector3.Distance(sent[i].Position, arrived[i].Position), 0.02f);
                Assert.Less(Mathf.Abs(Mathf.DeltaAngle(sent[i].Yaw, arrived[i].Yaw)), 1f);
                Assert.AreEqual(sent[i].Health, arrived[i].Health, 0.0001f);
                Assert.AreEqual(sent[i].Flags, arrived[i].Flags);
            }
        }

        [Test]
        public void AFullField_FitsInOneMessage_AndCostsLessThanTwiceWhatItDid()
        {
            var crowd = Crowd(SiegeTuning.MaxAlive, 0.4f);
            AssertSame(crowd, Send(crowd, out List<int> hurt));
            Assert.AreEqual(1, hurt.Count);
            Send(Crowd(SiegeTuning.MaxAlive, 1f), out List<int> unhurt);
            Debug.Log($"[report] {SiegeTuning.MaxAlive} enemies: {unhurt[0]} bytes unhurt, {hurt[0]} all hurt");
            // 26 enemies of 15 bytes, 15 times a second, was what a player's connection carried before the crowds.
            Assert.Less(unhurt[0], 26 * 15 * 1.5f);
            Assert.Less(hurt[0], 26 * 15 * 1.8f);
        }

        [Test]
        public void ALargerCrowd_IsSplit_AndEveryMessageFitsInAPacket([Values(1, 109, 110, 133, 134, 300, 700)] int count)
        {
            Assert.LessOrEqual(SiegeSnapshot.MaxBytes, NetcodeLimit);
            foreach (float health in new[] { 1f, 0.5f })
            {
                var crowd = Crowd(count, health);
                AssertSame(crowd, Send(crowd, out List<int> sizes));
                foreach (int size in sizes) Assert.LessOrEqual(size, SiegeSnapshot.MaxBytes);
            }
        }

        [Test]
        public void IdsLateInAnEndlessRun_AndFarApart_Arrive()
        {
            var crowd = Crowd(40, 1f, 1200000);
            crowd.Add(new SiegeSnapshot.Entry { Id = 3, Health = 1f }); // one left standing since the first wave
            crowd.AddRange(Crowd(40, 0.2f, 1200040));
            AssertSame(crowd, Send(crowd, out List<int> sizes));
            Assert.AreEqual(3, sizes.Count, "too far apart for one message");
        }

        [Test]
        public void EdgesOfHealthAndMap_Arrive()
        {
            var crowd = new List<SiegeSnapshot.Entry>
            {
                new SiegeSnapshot.Entry { Id = 1, Health = 0f },
                new SiegeSnapshot.Entry { Id = 2, Health = 0.0004f, Yaw = -90f },
                new SiegeSnapshot.Entry { Id = 3, Health = 0.99999f, Yaw = 359.9f },
                new SiegeSnapshot.Entry { Id = 4, Health = 1f, Position = new Vector3(640f, 0f, -640f), Flags = 1023 },
            };
            AssertSame(crowd, Send(crowd, out _));
        }
    }
}
