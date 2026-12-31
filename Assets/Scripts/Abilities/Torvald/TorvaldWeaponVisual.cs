using Anathema.Player;
using UnityEngine;

namespace Anathema.Abilities.Torvald
{
    // The hammer and bombard each have their own skeleton. Swap complete visuals, keeping
    // gameplay, cues and guard state on the player. Hide the planted shield after clip sampling.
    [DefaultExecutionOrder(180)]
    public class TorvaldWeaponVisual : MonoBehaviour
    {
        Transform hammer, bombard, shield;
        Vector3 shieldScale;
        bool equipped;

        void Awake()
        {
            hammer = transform.Find("Model/TorvaldHammer");
            bombard = transform.Find("Model/TorvaldBombard");
            if (hammer == null || bombard == null) { enabled = false; return; }
            Equip(TorvaldUpgrade.HasGauntlet(gameObject));
        }

        void Update()
        {
            bool ranged = TorvaldUpgrade.HasGauntlet(gameObject);
            if (equipped != ranged) Equip(ranged);
        }

        void Equip(bool ranged)
        {
            if (shield != null) shield.localScale = shieldScale;
            equipped = ranged;
            hammer.gameObject.SetActive(!ranged);
            bombard.gameObject.SetActive(ranged);
            shield = ArenaRig.Find(ranged ? bombard : hammer, "Bulwark");
            if (shield != null) shieldScale = shield.localScale;
        }

        void LateUpdate()
        {
            if (shield != null)
                shield.localScale = TorvaldKit.ShieldPlanted(gameObject) ? Vector3.zero : shieldScale;
        }
    }
}
