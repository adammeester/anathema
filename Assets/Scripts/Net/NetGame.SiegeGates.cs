using Anathema.Combat;
using Anathema.Siege;
using Unity.Netcode;
using UnityEngine;

namespace Anathema.Net
{
    // A joined player's attacks on a gate (SiegeGate), on their way to the server. How a gate is doing comes back with the rest of
    // the run's state (SiegeGame.WriteGates).
    public partial class NetGame
    {
        const byte AskGateHit = 20, AskGateStatus = 21;

        public void SiegeSendGateHit(int lane, Hit hit)
        {
            using FastBufferWriter w = SiegeWriter(AskGateHit);
            w.WriteValueSafe(lane);
            w.WriteNetworkSerializable(hit);
            SiegeAsk(w);
        }

        public void SiegeSendGateStatus(int lane, NetPlayer.StatusKind kind, float a, float b, Vector3 direction)
        {
            using FastBufferWriter w = SiegeWriter(AskGateStatus);
            w.WriteValueSafe(lane);
            w.WriteValueSafe((int)kind);
            w.WriteValueSafe(a);
            w.WriteValueSafe(b);
            w.WriteValueSafe(direction);
            SiegeAsk(w);
        }

        // Server: held to the same limits as an attack on an enemy (OnSiegeAsk), and only while the gate can be damaged here.
        // Returns whether the message was about a gate, whatever came of it.
        bool OnGateAsk(byte op, ulong sender, FastBufferReader r)
        {
            if (op != AskGateHit && op != AskGateStatus) return false;
            r.ReadValueSafe(out int lane);
            var gates = SiegeGame.Current.Gates;
            NetPlayer attacker = NetPlayer.All.Find(p => p != null && p.OwnerClientId == sender && !p.Health.IsDead);
            if (attacker == null || lane < 0 || lane >= gates.Count || !gates[lane].CanBeHurt || frozen) return true;

            if (op == AskGateHit)
            {
                r.ReadNetworkSerializable(out Hit hit);
                if (hit.Damage > 0f && hit.Damage <= MaxSiegeHit * SiegeTuning.EndlessGrowth(SiegeGame.Current.Wave)) gates[lane].Health.ApplyHitLocal(hit, attacker.gameObject);
                return true;
            }
            r.ReadValueSafe(out int kind);
            r.ReadValueSafe(out float a);
            r.ReadValueSafe(out float b);
            r.ReadValueSafe(out Vector3 direction);
            if (Mathf.Abs(a) <= MaxSiegeDot && Mathf.Abs(b) <= MaxSiegeStatus)
                SiegeEnemy.ApplyStatus(gates[lane].Health.gameObject, (NetPlayer.StatusKind)kind, a, b, direction, attacker.gameObject);
            return true;
        }
    }
}
