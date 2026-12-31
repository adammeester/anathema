using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.Morcant
{
    // The Morcant has no counter. Press Space and he takes the form of a Knellfly: he becomes
    // invulnerable and flies in a straight line to the cursor (clamped to range), then drops back to the ground.
    // He flies over walls (landing short of any he'd end up inside). Pressing C (or dying) ends it early.
    // While flying he can't be hurt by anything, including gas and damage over time.
    public class HollowFlight : Ability
    {
        [SerializeField] float range = 9f;
        [SerializeField] float flightDuration = 0.4f;
        [SerializeField] float wingSpan = 2.6f;
        [SerializeField] Color wingColor = new Color(0.67f, 0.98f, 0.2f, 0.85f);
        Transform body;
        FlyVisual flightForm;
        bool flying;
        Vector3 direction;
        float speed;
        float endTime;

        protected override float WindupDuration => 0.3f;
        protected override Color WindupColor => wingColor;

        protected override void OnWindupStart() => MorcantPose.For(gameObject).Wings(WindupRemaining + 0.1f);

        protected override void OnWindupCancel() => MorcantPose.For(gameObject).Release();

        public override string DisplayName => "Hollow Flight";
        public override float MovementRange => range;
        public override bool CarriesCharacter => flying;   // the flight carries the character over walls itself
        public override string KeyLabel => "Space";

        // Applied only when added in the editor.
        void Reset()
        {
            cooldown = 8f;
        }

        protected override void Awake()
        {
            base.Awake();
            Transform model = transform.Find("Model");
            if (model == null) return;
            body = Player.ArenaRig.Active(model);
            if (body == model) return;
            flightForm = FlyVisual.Create(model, false, wingSpan * (0.45f / 2.6f));
            flightForm.transform.localPosition = Vector3.up * 1.25f;
            flightForm.gameObject.SetActive(false);
        }

        void ShowFlight(bool show)
        {
            if (flightForm == null || body == null) return;
            body.gameObject.SetActive(!show);
            flightForm.gameObject.SetActive(show);
        }

        protected override void Update()
        {
            base.Update();
            if (!flying) return;

            // On a replica the movement arrives through the network position instead.
            // Moved directly rather than through the controller so walls don't stop the flight.
            if (!IsReplica)
            {
                transform.position += direction * (speed * Time.deltaTime);
                Physics.SyncTransforms(); // keep the CharacterController from snapping back to its old position
            }

            if (Time.time >= endTime) EndFlight();
        }

        protected override bool IsTriggered()
        {
            return Input.GetKeyDown(KeyCode.Space);
        }

        protected override void Activate()
        {
            Vector3 origin = transform.position;
            Vector3 to = Aim.AimPoint - origin;
            to.y = 0f;
            if (to.sqrMagnitude < 0.01f) to = transform.forward;

            direction = to.normalized;
            // He flies over walls but can't land inside one.
            float distance = LandingSpot.Clear(transform, origin, direction, Mathf.Min(to.magnitude, range));
            speed = distance / flightDuration;
            endTime = Time.time + flightDuration;
            MorcantPose.For(gameObject).Wings(flightDuration + 0.15f);
            flying = true;

            SetAirborne(true);   // untouchable in the air (only the authority's copy, where damage is resolved)
            ShowFlight(true);
        }

        protected override void Cancel()
        {
            if (flying) EndFlight();
        }

        void EndFlight()
        {
            flying = false;
            SetAirborne(false);
            ShowFlight(false);

            // Shell of Amber: he lands behind a hardened shell (held on the server online, like every shield).
            if (!IsReplica && !Health.IsDead && MorcantUpgradeEffects.Has(gameObject, MorcantUpgrade.ChitinousWings))
                Barrier.Grant(gameObject, MorcantUpgrade.WingsBarrier, MorcantUpgrade.WingsBarrierSeconds,
                    MorcantUpgrade.WingsBarrier, gameObject);
        }
    }
}
