using System;
using System.Collections.Generic;
using Anathema.Combat;
using Anathema.Net;
using UnityEngine;
using A = Anathema.Siege.SiegeArtefactTuning;
using C = Anathema.Siege.SiegeItemCatalog;

namespace Anathema.Siege
{
    // What artefacts do (SiegeArtefactTuning), under the rules of every other worn item. Only the Ring of Command asks
    // anything of the other machines, which know where everyone stands and what they wear: it changes how fast its people walk,
    // which the owner predicts. Everything else is decided by the server, down to the energy it sees being spent.
    public partial class SiegeTrinkets
    {
        static readonly Color Sky = new Color(0.8f, 0.9f, 1f), Command = new Color(1f, 0.78f, 0.3f, 0.35f), Answered = new Color(0.75f, 0.9f, 1f),
                              Echoed = new Color(0.45f, 0.95f, 0.85f), Undying = new Color(1f, 0.88f, 0.5f), Spark = new Color(0.5f, 0.9f, 1f);

        const float CommandShown = 3f; // seconds between the rings that show how far a Ring of Command reaches

        struct Later { public float At; public Action Run; }
        readonly List<Later> later = new List<Later>();

        // While something worn deals damage or heals: the Horn of Echoes repeats what the hero does, not what it does itself.
        bool ownDoing;

        float skyReadyAt, answerReadyAt, commandShownAt, echoAt;
        bool maskSpent;
        float energyWas, energySpent;

        struct Taken { public float Amount; public Vector3 At; }
        readonly Dictionary<Health, Taken> hurt = new Dictionary<Health, Taken>(), mended = new Dictionary<Health, Taken>(); // since the horn began to listen

        void ListenForArtefacts()
        {
            health.AddDamageSharer(Answer, first: true);
            Health.HealResolved += OnHealResolved;
            SiegeGame.StageChanged += OnStage;
        }

        void ForgetArtefacts()
        {
            Health.HealResolved -= OnHealResolved;
            SiegeGame.StageChanged -= OnStage;
            if (health == null) return;
            health.RemoveDamageSharer(Answer);
            health.LastStand = false;
        }

        // Only the server knows when a hit answered last, so another machine shows nothing for these.
        string ArtefactReadout(int item)
        {
            if (item == C.Skybreaker) return Wait(skyReadyAt);
            if (item == C.AnsweringShield) return Wait(answerReadyAt);
            if (item == C.UndyingMask) return maskSpent ? "USED" : "";
            return "";

            static string Wait(float until) => Time.time < until ? Mathf.CeilToInt(until - Time.time) + " s" : "";
        }

        // --- Ring of Command ------------------------------------------------------------------------------------------------

        // Does a standing teammate with the ring, or this hero's own, reach them? One ring is as good as two.
        bool Commanded
        {
            get
            {
                foreach (NetPlayer player in NetPlayer.All)
                    if (player != null && !player.Health.IsDead && player.Health.Team == health.Team && player.TryGetComponent(out SiegeTrinkets worn)
                        && worn.Wears(C.RingOfCommand) && Flat(player.transform.position, transform.position) <= A.CommandRadius) return true;
                return false;
            }
        }

        // Server: how much harder everything this hero does hits (SiegeHero.DealtScale).
        public float DealtScale => Commanded ? 1f + A.CommandDamage : 1f;
        // The part of it this hero never loses, being its own.
        public float StandingDealtScale => Wears(C.RingOfCommand) ? 1f + A.CommandDamage : 1f;

        // On every machine for itself, and only while there is something to fight.
        void ShowCommand()
        {
            SiegeGame game = SiegeGame.Current;
            if (Time.time < commandShownAt || health.IsDead || game == null || !(game.Stage == SiegeStage.Wave || game.EventFighting) || !Wears(C.RingOfCommand)) return;
            commandShownAt = Time.time + CommandShown;
            SiegeFx.Play(SiegeFxKind.Ring, Command, transform.position, A.CommandRadius, 0.9f, default);
        }

        // --- Hits -------------------------------------------------------------------------------------------------------------

        // Server, in the middle of a hit by this hero being resolved: whatever answers it waits (OnDamageResolved).
        void ArtefactsOnDealt(Health victim, float dealt)
        {
            if (ownDoing || !victim.TryGetComponent(out SiegeEnemy enemy)) return;
            if (!victim.ResolvingBasic)
            {
                if (dealt > 0f && Wears(C.HornOfEchoes)) Listen(hurt, victim, dealt);
                return;
            }
            if (Time.time < skyReadyAt || !Wears(C.Skybreaker)) return;
            skyReadyAt = Time.time + A.SkyGap;
            Vector3 at = enemy.transform.position;
            var struck = new HashSet<SiegeEnemy>();
            pending.Add(() => Leap(enemy, at + Vector3.up * 9f, at, A.SkyStrikes, struck));
        }

        // Skybreaker: one strike, then the next from there. `target` is null for the enemy nearest `at`, where the last strike
        // was. Nobody is struck twice, and it goes no further from the hero than SiegeReach: strikes that kill don't count, so a
        // worn-down crowd would lead it across the map.
        void Leap(SiegeEnemy target, Vector3 from, Vector3 at, int left, HashSet<SiegeEnemy> struck)
        {
            // The hit that called it may have killed.
            if (target == null || target.Health.IsDead) target = Near(at, A.SkyReach).Find(e => !struck.Contains(e) && SiegeReach.Within(gameObject, e));
            if (target == null) return;
            struck.Add(target);
            Vector3 there = target.transform.position;
            Fx(SiegeFxKind.Beam, Sky, from, 0.45f, 0.3f, there + Vector3.up);
            Strike(target, A.SkyDamage);
            if (!target.Health.IsDead) left--;
            if (left > 0) After(A.SkyStep, () => Leap(null, there + Vector3.up, there, left, struck));
        }

        // Answering Shield, server: what is left of a hit on this hero, after armour and before any shield. A counter or i-frames
        // turn a hit away before it gets here, and don't use this up. What the Nob put off counted when it was put off.
        float Answer(float amount, GameObject source)
        {
            if (amount <= 0f || Time.time < answerReadyAt || health.DamageAlreadyScaled || !Wears(C.AnsweringShield)) return amount;
            answerReadyAt = Time.time + A.AnswerGap;
            SiegeEnemy attacker = source != null ? source.GetComponent<SiegeEnemy>() : null;
            pending.Add(() =>
            {
                Fx(SiegeFxKind.Ring, Answered, transform.position, 1.8f, 0.35f);
                if (attacker == null || attacker.Health.IsDead) return;
                Fx(SiegeFxKind.Beam, Answered, transform.position + Vector3.up, 0.35f, 0.3f, attacker.transform.position + Vector3.up);
                Strike(attacker, amount * A.AnswerTimes);
            });
            return 0f;
        }

        // --- Horn of Echoes -----------------------------------------------------------------------------------------------------

        void OnHealResolved(Health target, float amount, float healed, GameObject healer)
        {
            if (healer == gameObject && healed > 0f && !ownDoing && Authority && !health.IsDead && Wears(C.HornOfEchoes)) Listen(mended, target, healed);
        }

        // The first of them starts the clock, and everything up to the echo is part of it.
        void Listen(Dictionary<Health, Taken> heard, Health who, float amount)
        {
            if (hurt.Count == 0 && mended.Count == 0) echoAt = Time.time + A.EchoSeconds;
            heard.TryGetValue(who, out Taken so);
            heard[who] = new Taken { Amount = so.Amount + amount, At = who.transform.position };
        }

        void Echo()
        {
            if (hurt.Count == 0 && mended.Count == 0) return;
            if (Time.time < echoAt && !health.IsDead) return;
            // Taken out first: it all counts once.
            bool harm = Most(hurt, out Vector3 at, out float damage), help = Most(mended, out Vector3 beside, out float healing);
            hurt.Clear();
            mended.Clear();
            if (health.IsDead) return;
            if (harm)
            {
                Fx(SiegeFxKind.Ring, Echoed, at, A.EchoRadius, 0.35f);
                foreach (SiegeEnemy e in Near(at, A.EchoRadius))
                {
                    // It is a share of what was dealt, which had all the bonuses in it, and Strike would add them once more.
                    float scale = e.Health.DamageScale != null ? e.Health.DamageScale(gameObject) : 1f;
                    if (scale > 0f) Strike(e, damage * A.EchoShare / scale);
                }
            }
            if (!help) return;
            Fx(SiegeFxKind.Ring, Echoed, beside, A.EchoRadius, 0.35f);
            HealAround(beside, A.EchoRadius, healing * A.EchoShare, share: true);
        }

        // Who has the most of it, and where they are or were last seen.
        static bool Most(Dictionary<Health, Taken> heard, out Vector3 at, out float amount)
        {
            at = default;
            amount = 0f;
            foreach (KeyValuePair<Health, Taken> one in heard)
            {
                if (one.Value.Amount <= amount) continue;
                amount = one.Value.Amount;
                at = one.Key != null && !one.Key.IsDead ? one.Key.transform.position : one.Value.At;
            }
            return amount > 0f;
        }

        // --- Undying Mask -------------------------------------------------------------------------------------------------------

        void OnStage(SiegeStage stage)
        {
            if (stage != SiegeStage.Wave) return;
            maskSpent = false;
            health.RenewLastStand();
        }

        // Server, in the middle of a hit on this hero: was it the one the mask is for? Falling and coming back within a wave
        // doesn't bring it back, which is why this keeps count and not Health.
        bool Undied()
        {
            if (maskSpent || !health.LastStandSpent || !Wears(C.UndyingMask)) return false;
            maskSpent = true;
            pending.Add(() =>
            {
                if (health.IsDead) return;
                Vector3 at = transform.position;
                Fx(SiegeFxKind.Beam, Undying, at + Vector3.up * 9f, 1.2f, 0.6f, at);
                Fx(SiegeFxKind.Burst, Undying, at, A.MaskRadius, 0.6f);
                health.HealPermanent(health.Max * A.MaskHealth - health.Current, gameObject);
                foreach (SiegeEnemy e in Near(at, A.MaskRadius))
                {
                    Vector3 away = e.transform.position - at;
                    away.y = 0f;
                    if (away.sqrMagnitude < 0.01f) away = transform.forward;
                    Strike(e, Hit.Direct(A.MaskDamage).WithKnockback(away.normalized, A.MaskThrow, 0.3f));
                }
            });
            return true;
        }

        // --- Wellspring Orb -----------------------------------------------------------------------------------------------------

        // Server. Energy is its owner's business, and all the server has of another player's is the number: whatever that falls by
        // was spent, on whichever key. Falling loses it all, and so doesn't count.
        void FollowEnergy()
        {
            float now = health.Net != null ? health.Net.EnergyCurrent : 0f, spent = energyWas - now;
            energyWas = now;
            if (health.IsDead || !Wears(C.WellspringOrb)) energySpent = 0f;
            else if (spent > 0f) energySpent += spent;
            int sparks = Mathf.FloorToInt(energySpent / A.SparkEnergy + 0.001f);
            if (sparks <= 0) return;
            energySpent = Mathf.Max(0f, energySpent - sparks * A.SparkEnergy);
            Fx(SiegeFxKind.Ring, Spark, transform.position, 2f, 0.3f);
            for (int i = 0; i < sparks; i++)
            {
                int number = i;
                After(i * A.SparkStep, () => ThrowSpark(number));
            }
        }

        // The nearest first and round again, so a handful spreads over a crowd and all of them hit a boss that stands alone.
        void ThrowSpark(int number)
        {
            List<SiegeEnemy> near = Near(transform.position, A.SparkRadius);
            if (near.Count > 0)
            {
                SiegeEnemy target = near[number % near.Count];
                Fx(SiegeFxKind.Beam, Spark, transform.position + Vector3.up * 1.4f, 0.2f, 0.25f, target.transform.position + Vector3.up);
                Strike(target, A.SparkDamage);
            }
            HealAround(transform.position, A.SparkRadius, A.SparkHeal);
        }

        // --- Over time ----------------------------------------------------------------------------------------------------------

        void UpdateArtefacts()
        {
            ShowCommand();
            if (!Authority) return;
            // Set every frame, for the last stand belongs to the arena's upgrades otherwise and they write it as well.
            health.LastStand = !maskSpent && Wears(C.UndyingMask);
            FollowEnergy();
            for (int i = 0; i < later.Count;)
            {
                if (Time.time < later[i].At)
                {
                    i++;
                    continue;
                }
                Action run = later[i].Run;
                later.RemoveAt(i);
                if (!health.IsDead) run();
            }
            Echo();
        }

        void After(float seconds, Action run) => later.Add(new Later { At = Time.time + seconds, Run = run });
    }
}
