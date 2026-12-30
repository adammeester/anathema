using System;
using Anathema.Combat;
using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    public enum SiegeGateState : byte
    {
        Sealed, // can't be damaged any more in this run
        Closed, // can be, but only while a wave is coming in
        Open,
        Fallen,
    }

    // A gate at the end of a lane, as something players can destroy. The doorway round it is part of the scene; the rules are in
    // SiegeGame.Gates and its look in SiegeGateModel. Not a SiegeEnemy: a wave doesn't wait for it, and nothing that looks for
    // enemies finds it.
    //
    // What attacks hit is an object of its own that only exists for them while the gate can be damaged. Many abilities look for
    // every Health there is, so one that is merely invulnerable would still draw them, use up their hits and pay for them.
    public sealed class SiegeGate : MonoBehaviour
    {
        // The lock in the middle of the doorway. It stands a little way out from the wall, so an ability that measures to the
        // middle of its target, or sets its user down there, doesn't end up in the stone.
        public const float TargetRadius = 1.7f, TargetHeight = 3.2f, TargetOut = 0.6f;

        public int Lane { get; private set; }
        public Health Health { get; private set; }
        public SiegeGateState State { get; private set; } = SiegeGateState.Sealed;
        public bool CanBeHurt => State == SiegeGateState.Open && !Health.IsDead;

        // Server: it has lost all its health; it has lost some.
        public event Action<SiegeGate> Fell;
        public event Action Hurt;

        GameObject target;
        SiegeGateModel model; // none on a dedicated server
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
            target.transform.localPosition = Vector3.forward * TargetOut;
            target.AddComponent<SiegeGateTarget>();
            var body = target.AddComponent<CapsuleCollider>();
            body.radius = TargetRadius;
            body.height = TargetHeight;
            body.center = Vector3.up * TargetHeight * 0.5f;
            Health health = target.AddComponent<Health>();
            health.Configure(maxHealth, SiegeTuning.EnemyTeam);
            health.Invulnerable = true;
            gate.target = target;
            gate.Health = health;
            if (!NetGame.IsDedicated) gate.model = SiegeGateModel.Build(gate);
            if (simulated)
            {
                health.DamageScale = source => SiegeBoons.DealtScale(source, health, null) * SiegeHero.DealtScale(source, health)
                                               * SiegeHero.CriticalScale(source, health, target.transform.position + Vector3.up * TargetHeight * 0.5f, TargetRadius);
                health.DamageTaken += (dealt, source) =>
                {
                    NetPlayer.ServerCreditDamage(source, target, dealt);
                    gate.Hurt?.Invoke();
                };
                health.Damaged += (_, amount, source) => { if (!health.LastHitDot) gate.Struck(); };
                health.Died += (_, killer) => gate.Fell?.Invoke(gate);
            }
            else
            {
                health.StrikeRelay = gate.RelayStrike;
                health.StatusRelay = (kind, a, b, direction) => { if (gate.CanBeHurt) NetGame.Instance.SiegeSendGateStatus(lane, kind, a, b, direction); };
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
            ClearEffects();
            target.SetActive(state == SiegeGateState.Open);
            if (model != null) model.Show(state);
        }

        // Whatever attacks left on it ends when it can't be attacked any more. A switched-off object doesn't count time, so a burn
        // would stay on it and a curse go off as soon as the gate opens again. Also before it opens, for what still reached it.
        void ClearEffects()
        {
            foreach (MonoBehaviour effect in target.GetComponents<MonoBehaviour>())
                if (effect != Health && !(effect is SiegeGateTarget)) DestroyImmediate(effect);
            for (int i = target.transform.childCount - 1; i >= 0; i--) DestroyImmediate(target.transform.GetChild(i).gameObject);
            shownFlags = 0;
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

        // --- The other machines -----------------------------------------------------------------------------------------

        // What burns, bleeds or is cursed, for them to draw (as with enemies): some abilities ask whether their target is.
        int shownFlags;
        public int ReadFlags() => State == SiegeGateState.Open ? SiegeEnemy.ReadFlags(target) : 0;

        // Damage over time costs it less than this share at once. Anything more was a blow, and shows as one.
        const float Blow = 0.006f;

        // What the server says it has, and has on it.
        public void Receive(float health, float max, int flags)
        {
            if (!Mathf.Approximately(max, Health.Max)) Health.Configure(max, SiegeTuning.EnemyTeam);
            bool blow = Health.Current - health > max * Blow;
            Health.SyncFromNetwork(health, 0f, 0f, 0f);
            if (State != SiegeGateState.Open) return;
            if (blow) Struck();
            SiegeEnemy.ShowFlags(target, flags ^ shownFlags, flags);
            shownFlags = flags;
        }

        void RelayStrike(Hit hit, GameObject source, Action<bool> onResult)
        {
            bool legal = CanBeHurt && !NetGame.Frozen && NetGame.Instance != null;
            if (legal)
            {
                NetGame.Instance.SiegeSendGateHit(Lane, hit);
                if (!hit.Dot) Struck();
            }
            onResult?.Invoke(legal);
        }

        void Struck()
        {
            if (model != null) model.Struck();
        }
    }

    // Marks what attacks hit as belonging to a gate, and as something no stun, slow or shove does anything to.
    public sealed class SiegeGateTarget : MonoBehaviour, IKnockbackImmune, IUnstoppable
    {
        public bool ImmuneToKnockback => true;
        public bool Unstoppable => true;
    }
}
