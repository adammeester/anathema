using System;
using Anathema.Combat;
using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    public enum SiegeGateState : byte
    {
        Sealed, // can't be damaged on this wave at all
        Closed, // can be, but only while a wave is coming in
        Open,
        Fallen,
    }

    // A gate at the end of a lane, as something players can destroy. The doorway round it is part of the scene; the rules are in
    // SiegeGame.Gates. Not a SiegeEnemy: a wave doesn't wait for it, and nothing that looks for enemies finds it.
    //
    // What attacks hit is an object of its own that only exists for them while the gate can be damaged. Many abilities look for
    // every Health there is, so one that is merely invulnerable would still draw them, use up their hits and pay for them.
    public sealed class SiegeGate : MonoBehaviour
    {
        public const float TargetRadius = 1.7f, TargetHeight = 3.2f;

        public int Lane { get; private set; }
        public Health Health { get; private set; }
        public SiegeGateState State { get; private set; } = SiegeGateState.Sealed;

        // Server: it has lost all its health; it has lost some.
        public event Action<SiegeGate> Fell;
        public event Action Hurt;

        GameObject target;
        bool simulated;

        public static SiegeGate Build(int lane, Transform parent, bool simulated, float maxHealth)
        {
            var go = new GameObject("Breakable Gate " + lane);
            go.transform.SetParent(parent, false);
            var path = SiegeMap.Path(lane);
            go.transform.SetPositionAndRotation(path[path.Count - 1], Quaternion.LookRotation(SiegeMap.GateFacing(lane)));
            var gate = go.AddComponent<SiegeGate>();
            gate.Lane = lane;
            gate.simulated = simulated;

            var target = new GameObject("Target") { layer = SiegeEnemy.Layer };
            target.transform.SetParent(go.transform, false);
            target.AddComponent<SiegeGateTarget>();
            var body = target.AddComponent<CapsuleCollider>();
            body.radius = TargetRadius;
            body.height = TargetHeight;
            body.center = Vector3.up * TargetHeight * 0.5f;
            Health health = target.AddComponent<Health>();
            health.Configure(maxHealth, SiegeTuning.EnemyTeam);
            health.CrowdControlScale = 0f; // there is nobody to stun
            health.Invulnerable = true;
            gate.target = target;
            gate.Health = health;
            if (simulated)
            {
                health.DamageScale = source => SiegeHero.DealtScale(source, health);
                health.DamageTaken += (dealt, source) =>
                {
                    NetPlayer.ServerCreditDamage(source, target, dealt);
                    gate.Hurt?.Invoke();
                };
                health.Died += (_, killer) => gate.Fell?.Invoke(gate);
            }
            target.SetActive(false);
            return gate;
        }

        // Every machine, every frame: what it looks like, and whether attacks find it.
        public void Show(SiegeGateState state)
        {
            if (state == State) return;
            State = state;
            Health.Invulnerable = state != SiegeGateState.Open; // for what was already on its way to it
            target.SetActive(state == SiegeGateState.Open);
        }

        // Server: another maximum, with the same share of it left.
        public void SetMax(float max)
        {
            if (Mathf.Approximately(max, Health.Max) || Health.IsDead) return;
            float share = Health.Normalized;
            Health.Configure(max, SiegeTuning.EnemyTeam);
            Health.SyncFromNetwork(max * share, 0f, 0f, 0f);
        }

        // Server: as good as new.
        public void Rebuild() => Health.Configure(Health.Max, SiegeTuning.EnemyTeam);

        // The other machines: what the server says it has.
        public void Receive(float health, float max)
        {
            if (!Mathf.Approximately(max, Health.Max)) Health.Configure(max, SiegeTuning.EnemyTeam);
            Health.SyncFromNetwork(health, 0f, 0f, 0f);
        }
    }

    // Marks what attacks hit as belonging to a gate, and as something nothing can shove.
    public sealed class SiegeGateTarget : MonoBehaviour, IKnockbackImmune
    {
        public bool ImmuneToKnockback => true;
    }
}
