using Anathema.Combat;
using UnityEngine;

namespace Anathema.Abilities.Neth
{
    // E: the Neth melts into the shadows. Enemies can't see it at all (body, health bar and effects vanish from
    // their screens) and it moves faster. Any attack breaks the veil; Hollow Step doesn't. A strike thrown from the veil
    // briefly stuns. Attacks still connect with a veiled Neth if they happen to hit it.
    // EX (Shift, costs energy): Shed Skin. The same veil, but as he fades he sheds every slow, root, poison, burn,
    // mark and healing cut on him (Purge) and surges away faster for a moment. His escape, not another stun.
    public class NightShroud : Ability
    {
        [SerializeField] float duration = 4f;

        [Header("EX: Shed Skin")]
        [SerializeField] float exEnergyCost = 35f;
        [SerializeField] float exHasteSeconds = 2f;

        Energy energy;

        public override string DisplayName => "Night Shroud";
        public override string KeyLabel => "E";
        public override float ExCost => exEnergyCost;
        public override string ExName => "Shed Skin";
        public override string ExDescription => "Veil, shed every debuff, run";

        void Reset()
        {
            cooldown = 12f;
        }

        protected override void Awake()
        {
            base.Awake();
            energy = GetComponent<Energy>();
        }

        protected override bool IsTriggered() => Input.GetKeyDown(KeyCode.E);

        protected override void Activate()
        {
            // Replicas draw the veil (and the haste) from the owner's published status (NetPlayer), not from the cue;
            // no flash either, which would show enemies where he vanished.
            if (IsReplica) return;

            ExActivation = TrySpendEx(energy, exEnergyCost);
            Stealthed.Apply(gameObject, duration + (NethUpgradeEffects.Has(gameObject, NethUpgrade.PathOfShadow) ? NethUpgrade.PathOfNightShroudBonus : 0f));
            veiled = true;
            extended = false;
            if (!ExActivation) return;

            // Hasted's default bonus is what the server and replicas assume, so it is used as is.
            Purge.Apply(gameObject, gameObject);
            Hasted.Apply(gameObject, exHasteSeconds);
        }

        // Owner: this veil is still up, and whether Unseen Passage has already lengthened it.
        bool veiled, extended;

        // Unseen Passage: a Hollow Step made inside the veil lengthens it, once per veil.
        public void OnHollowStep()
        {
            if (!veiled || extended || !NethUpgradeEffects.Has(gameObject, NethUpgrade.UnseenPassage)) return;
            extended = Stealthed.Extend(gameObject, NethUpgrade.UnseenPassageSeconds);
        }

        protected override void Update()
        {
            base.Update();
            if (!veiled || Stealthed.IsStealthed(gameObject)) return;
            veiled = false;
            // Ghost Step: he comes out of the veil at a run, whether it ran out or he struck from it.
            if (!Health.IsDead && NethUpgradeEffects.Has(gameObject, NethUpgrade.GhostStep))
                Hasted.Apply(gameObject, NethUpgrade.GhostStepSeconds);
        }

        protected override void Cancel()
        {
        }
    }
}
