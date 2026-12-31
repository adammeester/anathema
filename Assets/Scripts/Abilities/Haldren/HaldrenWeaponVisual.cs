using UnityEngine;

namespace Anathema.Abilities.Haldren
{
    // Each weapon comes with its own skeleton and grip. The loadout is already replicated
    // by UpgradeState, so changing visuals needs no extra ability or network message.
    public class HaldrenWeaponVisual : MonoBehaviour
    {
        Transform model;
        HaldrenWeapon shown = (HaldrenWeapon)(-1);

        void Awake()
        {
            model = transform.Find("Model");
            if (model == null) { enabled = false; return; }
            Apply(HaldrenWeapons.Of(gameObject));
        }

        void Update()
        {
            var weapon = HaldrenWeapons.Of(gameObject);
            if (weapon != shown) Apply(weapon);
        }

        void Apply(HaldrenWeapon weapon)
        {
            shown = weapon;
            Transform axes = model.Find("HaldrenTwinAxes");
            Transform axe = model.Find("HaldrenGreataxe");
            Transform sword = model.Find("HaldrenClaymore");
            if (axes == null || axe == null || sword == null) return;
            axes.gameObject.SetActive(weapon == HaldrenWeapon.TwinAxes);
            axe.gameObject.SetActive(weapon == HaldrenWeapon.Greataxe);
            sword.gameObject.SetActive(weapon == HaldrenWeapon.Claymore);
        }
    }
}
