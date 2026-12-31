using Anathema.Combat;
using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    // The numbers of one boss's basic attack.
    public struct BossBasic
    {
        public float Damage;  // before the wave's growth, as with every attack
        public float Starts;  // metres: nobody further away draws one
        public float Reach;   // metres: who is further away as a swing lands is missed; how far a bolt flies
        public float Lunge;   // times its walking speed while it goes after its target during a swing; 0: it doesn't
        public float Every;   // seconds from one to the next
        public int Between;   // how many come between two of its other attacks, as long as somebody is near enough
        public bool Bolt;     // shot rather than swung
        public float Throws;  // metres: how far it throws something at whoever keeps out of its swing's way; 0: it doesn't
        public bool Twice;    // two of those in a row rather than one
    }

    // The basic attack: what a boss does between its marked blows, and more often than any of them. Those are left by walking, so
    // somebody who does that well would never be hurt. This one follows its target instead: a swing the boss steps in with, or a
    // bolt that turns after them. It is announced for a moment by a pale light at the boss's feet and a streak to whoever it is
    // for, and never by marked ground, which always means "walk out of this".
    //
    // The answers are those to any hit: i-frames, a counter, a shield, being out of its reach as it lands, or stunning or silencing
    // the boss. It takes little health and does nothing else: no slow and no shove, so it never keeps anybody in a marked blow. And
    // it never comes while the boss recovers or is staggered, nor while anything it has marked is still to strike.
    public abstract partial class SiegeBossBrain
    {
        public const float BasicTell = 0.4f;     // seconds of warning
        const float BasicRest = 0.1f;            // seconds it stands after it: hardly an opening
        public const float BasicGrace = 2f;      // seconds after it has appeared before the first, as final bosses do so in the middle of the plaza
        const float BodyReach = 0.3f;            // of a hero, as marked ground judges it
        const float BoltSpeedOfBasic = 14f, BoltTurn = 200f, BoltSight = 4f; // m/s, degrees a second, metres either side of its way

        // A bolt of this size is a basic attack's. The size reaches every machine with the shot, so all of them can tell, and turn
        // their own copy after the target, without being told anything else.
        const float BasicBoltRadius = 0.24f;

        // In the finale a basic takes at most this share of its target's maximum health. Final bosses are as strong as on wave 15 however
        // early they come, and their marked blows can all be avoided; a hit that is hard to avoid must not decide the fight by itself.
        public const float FinaleBasicShare = 0.02f;

        // None unless a boss names one: the enemies of events share this class and have none.
        protected virtual BossBasic Basic => default;

        // One that swings throws something at somebody further away, or keeping a few steps from it would cost nothing. Weaker and
        // a little less often than its swing.
        public const float ThrownDamage = 0.6f, ThrownEvery = 1.2f; // times those of the swing

        bool swinging;  // the attack in progress is a basic one
        bool holding;   // the next marked blow waits until the basics before it are done
        int owed;       // how many of them are left
        float nextBasic;
        NetPlayer basicAt, fighting;
        bool thrown;    // the basic on its way is

        // Called by each boss with whoever it fights, before it chooses another attack. Begins a basic if one is due, and holds the next
        // marked blow back as long as some are. Nobody within its reach: nothing is held back. What it throws holds one back once only,
        // or twice for a boss that says so: most of what a boss does from a distance is marked, and has to keep coming.
        protected void BasicTurn(NetPlayer player, bool hold = true)
        {
            fighting = player;
            // A wall or a storm goes on for seconds in which no basic comes. Waiting for one would leave it standing there all that time.
            if (SiegeHazard.ArenaTaken) return;
            if (hold && owed <= 0 || !Within(player, out bool throws)) return;
            if (hold && throws && owed < Basic.Between - (Basic.Twice ? 1 : 0)) return;
            holding = hold;
            if (!Me.Ready || Time.time < nextBasic || StillToStrike) return;
            BeginBasic(player, throws);
            if (hold) HeldBack(Paced(Basic.Every));
        }

        // Its other attacks have to wait this much longer for a basic.
        protected virtual void HeldBack(float seconds) { }

        // Once it has chosen what else to do, and that was nothing: it is on its way to somebody and none of its marked blows is ready.
        void BasicIfIdle()
        {
            NetPlayer player = fighting;
            fighting = null;
            if (MayAct && Time.time >= nextBasic && !StillToStrike && Within(player, out bool throws)) BeginBasic(player, throws);
        }

        bool Within(NetPlayer player, out bool throws)
        {
            throws = false;
            if (player == null) return false;
            BossBasic basic = Basic;
            Vector3 at = player.transform.position;
            float distance = Flat(at, At);
            throws = distance > basic.Starts;
            return distance <= Mathf.Max(basic.Starts, basic.Throws) && SiegeMap.Open(At, at);
        }

        // The second half of a volley, or the marks laid down beside a blow.
        bool StillToStrike => timed.Count > 0 || followUp != null || Time.time < marksUntil || SiegeHazard.ArenaTaken;
        float marksUntil;

        // Until when a mark counts as one still to strike. A wall or a storm does for as long as it goes on. A pool only until it has
        // landed: it stays where it is, in plain sight, and the next one comes before it dries up. A nest hurts nobody.
        void AwaitMark(HazardSpec spec)
        {
            if (spec.Tint == CallTint) return;
            marksUntil = Mathf.Max(marksUntil, Time.time + 0.1f + spec.Windup + (spec.Shape == HazardShape.Pool ? 0f : spec.Seconds));
        }

        void BeginBasic(NetPlayer player, bool throws)
        {
            thrown = throws;
            swinging = true;
            basicAt = player;
            owed = Mathf.Max(0, owed - 1);
            nextBasic = Time.time + Paced(Basic.Every * (throws ? ThrownEvery : 1f));
            HazardSpec light = HazardSpec.Circle(At, Me.Radius + 0.6f, Paced(BasicTell)).Tinted(HazardSpec.Basic);
            if (FacesBasics) light.Direction = Toward(player.transform.position);
            Me.Begin(new SiegeAttack { Spec = light, Recovery = Paced(BasicRest), Struck = LandBasic });
            Streak(player.transform.position, 0.14f, light.Windup);
        }

        void Streak(Vector3 to, float width, float seconds)
        {
            Vector3 chest = Vector3.up * 1.2f;
            Game.Fx(SiegeFxKind.Beam, HazardSpec.Basic, At + chest, width, seconds, to + chest);
        }

        // Somebody it lost sight of on the way isn't struck.
        bool Struckable(NetPlayer player) => player != null && !player.Health.IsDead && !Stealthed.IsStealthed(player.gameObject);

        // While it announces a basic it is free to move, unlike with a marked blow.
        void DuringBasic()
        {
            if (Struckable(basicAt)) MoveWithBasic(basicAt.transform.position);
        }

        protected virtual bool FacesBasics => true;

        // Steps in after its target, but no nearer than it needs to be: its next marked blow has to be left from there.
        protected virtual void MoveWithBasic(Vector3 target)
        {
            float close = Basic.Reach - 1f, distance = Flat(target, At);
            if (distance > close) Me.Walk(Toward(target), thrown ? 1f : Basic.Lunge, distance - close);
            Me.Face(target);
        }

        void LandBasic()
        {
            swinging = false;
            if (!Struckable(basicAt)) return;
            BossBasic basic = Basic;
            Vector3 at = basicAt.transform.position;
            if (basic.Bolt || thrown)
            {
                Game.Shoot(Me, Toward(at), BasicDamage(basicAt.Health) / Game.DamageScaleOf(Me), BoltSpeedOfBasic, thrown ? basic.Throws + 2f : basic.Reach, BasicBoltRadius);
                return;
            }
            bool reached = Flat(at, At) <= basic.Reach + BodyReach && SiegeMap.Open(At, at);
            Streak(reached ? at : At + Toward(at) * basic.Reach, 0.5f, 0.2f);
            // As a basic hit, which is how Landed tells it from a marked blow.
            if (reached) basicAt.Health.Strike(Hit.Direct(BasicDamage(basicAt.Health)).AsBasic(), Me.gameObject, null, true);
        }

        float BasicDamage(Health victim)
        {
            float damage = Basic.Damage * Game.DamageScaleOf(Me);
            if (Game.InFinale) damage = Mathf.Min(damage, victim.Max * FinaleBasicShare);
            return thrown ? damage * ThrownDamage : damage;
        }

        static Material basicBolt;

        // On every machine, as the shot appears there.
        public static void DressShot(GameObject shot, Projectile projectile, float radius)
        {
            if (!Mathf.Approximately(radius, BasicBoltRadius)) return;
            projectile.WithRiders(Hit.Direct(0f).AsBasic()).WithHoming(BoltSight, BoltTurn, 0f, 16f);
            if (basicBolt == null) basicBolt = VisualUtil.UnlitMaterial(HazardSpec.Basic);
            shot.GetComponent<Renderer>().sharedMaterial = basicBolt;
        }
    }
}
