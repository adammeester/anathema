using Anathema.Combat;
using Anathema.Player;
using UnityEngine;

namespace Anathema.Abilities.Varkesh
{
    // F, ultimate (costs a full energy bar): Devouring Roar A short roar he can't be stopped during, then for a few seconds the
    // Fang Rake swings faster and every second swing is a Rend, he moves faster, and Ravenous Scales shakes off Pain at
    // the full value of the damage he deals.
    //
    // The buff is replayed on every copy from the cue (the server moves him at the speed the owner predicts, and its
    // Ravenous Scales reads Active).
    public class DevouringRoar : Ability, IAttackSpeedModifier, IMoveSpeedModifier, IUnstoppable
    {
        [SerializeField] float energyCost = 100f;
        [SerializeField] float windup = 0.5f;
        [SerializeField] float duration = 5f;
        [SerializeField] float attackSpeedBonus = 0.3f;
        [SerializeField] float moveSpeedBonus = 0.2f;

        Energy energy;
        float activeEnd;
        GameObject aura;
        Material auraMaterial;

        public bool Active => Time.time < activeEnd && Health != null && !Health.IsDead;
        public float AttackSpeedMultiplier => Active ? 1f + attackSpeedBonus : 1f;
        public float MoveSpeedMultiplier => Active ? 1f + moveSpeedBonus : 1f;
        public bool Unstoppable => IsWindingUp;

        public override string DisplayName => "Devouring Roar";
        public override string KeyLabel => "F";
        public override bool Available => energy != null && energy.Current >= energyCost && !Silenced.IsSilenced(gameObject)
                                          && !Panicked.IsPanicked(gameObject);
        public override bool RootsMovement => IsWindingUp;

        protected override float WindupDuration => windup;
        protected override Color WindupColor => VarkeshKit.DevouringRoar;

        void Reset()
        {
            cooldown = 1f;
        }

        protected override void Awake()
        {
            base.Awake();
            energy = GetComponent<Energy>();

            // A pulsing ember ring at his feet while it lasts.
            aura = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            aura.name = "Devouring Roar Aura";
            Destroy(aura.GetComponent<Collider>());
            aura.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            auraMaterial = VisualUtil.UnlitMaterial(new Color(VarkeshKit.DevouringRoar.r, VarkeshKit.DevouringRoar.g, VarkeshKit.DevouringRoar.b, 0.5f));
            aura.GetComponent<Renderer>().sharedMaterial = auraMaterial;
            aura.transform.SetParent(transform, false);
            aura.transform.localPosition = new Vector3(0f, 0.16f, 0f);
            aura.transform.localScale = new Vector3(2.6f, 0.01f, 2.6f);
            aura.SetActive(false);
        }

        void OnDestroy()
        {
            if (auraMaterial != null) Destroy(auraMaterial);
        }

        protected override bool IsTriggered()
        {
            return Input.GetKeyDown(KeyCode.F) && energy != null && energy.Current >= energyCost;
        }

        protected override void OnWindupStart()
        {
            if (!IsReplica && energy != null) energy.TrySpend(energyCost);
            Sfx.PlayAt(Sfx.Fissure, transform.position, 0.5f, 0.45f, 0.55f, 1f);
        }

        protected override void OnWindupCancel()
        {
            if (!IsReplica && energy != null) energy.Restore(energyCost);
        }

        protected override void Activate()
        {
            activeEnd = Time.time + duration;
            Anathema.Abilities.Vael.VaelFx.Ring(transform.position + Vector3.up * 0.1f, 0.5f, 6f, 0.45f, VarkeshKit.DevouringRoar, 0.35f);
            Sfx.PlayAt(Sfx.SlamExplosion, transform.position, 0.5f, 0.6f, 0.7f, 0.8f);
        }

        void LateUpdate()
        {
            if (IsWindingUp)
                ArenaIdle.Sample(transform.Find("Model"), "Breath", WindupProgress * 0.2f);
        }

        protected override void Cancel() { }

        protected override void Update()
        {
            base.Update();
            bool on = Active;
            if (aura.activeSelf != on) aura.SetActive(on);
            if (!on) return;
            Color c = VarkeshKit.DevouringRoar;
            c.a = 0.35f + 0.25f * Mathf.Sin(Time.time * 12f);
            auraMaterial.color = c;
        }
    }
}
