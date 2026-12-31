using System;
using Anathema.Abilities.Vesper;
using Anathema.Abilities.Haldren;
using Anathema.Abilities.Neth;
using Anathema.Abilities.Morcant;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Player;
using UnityEngine;

namespace Anathema.Upgrades
{
    // The talents one character is playing with. Everything that changes combat reads them through Has(), so the owner's
    // machine (which resolves its attacks) and the replay on other machines agree.
    //
    // Online the server owns the mask: it checks what each player locked in and publishes it as the round starts, and
    // every machine follows that (NetPlayer). Until then only the owner's own copy may show a build nobody else has seen.
    // Offline the training arena sets it directly. Mask 0 is the base kit, with no talents.
    //
    // Added to the player at runtime by PlayerMovement, so prefabs need no rebuild.
    [DefaultExecutionOrder(-190)]
    public class UpgradeState : MonoBehaviour
    {
        string character;
        Health health;

        public int Mask { get; private set; }
        public string Character => character;

        // This player is on the talent screen: their clicks belong to it, so the ready-room dummies wait (ReadyRoom.CanTrain).
        public bool Choosing { get; set; }

        // Raised whenever the owned set changes.
        public event Action<UpgradeState> Changed;

        public static UpgradeState EnsureOn(GameObject player)
        {
            if (player.TryGetComponent(out UpgradeState existing)) return existing;
            if (!UpgradeCatalog.HasUpgrades(CharacterStats.Identify(player))) return null;
            return player.AddComponent<UpgradeState>();
        }

        // Does this character own upgrade `bit`? False for characters without an UpgradeState.
        public static bool Has(GameObject player, int bit)
        {
            return player != null && player.TryGetComponent(out UpgradeState state) && state.Has(bit);
        }

        public bool Has(int bit) => (Mask & (1 << bit)) != 0;

        void Awake()
        {
            health = GetComponent<Health>();
            character = CharacterStats.Identify(gameObject);
            if (character == "Haldren" && GetComponent<HaldrenUpgradeEffects>() == null)
                gameObject.AddComponent<HaldrenUpgradeEffects>();
            // The grip records the weapons' rest pose, so it must come before the visual hides the unwielded ones.
            if (character == "Haldren" && GetComponent<TwoHandedGrip>() == null)
                gameObject.AddComponent<TwoHandedGrip>();
            if (character == "Haldren" && GetComponent<HaldrenWeaponVisual>() == null)
                gameObject.AddComponent<HaldrenWeaponVisual>();
            if (character == "Vesper" && GetComponent<VesperArmament>() == null)
                gameObject.AddComponent<VesperArmament>();
            if (character == "Morcant" && GetComponent<MorcantUpgradeEffects>() == null)
                gameObject.AddComponent<MorcantUpgradeEffects>();
            if (character == "Neth" && GetComponent<NethUpgradeEffects>() == null)
                gameObject.AddComponent<NethUpgradeEffects>();
            if (character == "Ilyra" && GetComponent<Anathema.Abilities.Ilyra.IlyraUpgradeEffects>() == null)
                gameObject.AddComponent<Anathema.Abilities.Ilyra.IlyraUpgradeEffects>();
            if (character == "Torvald" && GetComponent<Anathema.Abilities.Torvald.TorvaldWeaponVisual>() == null)
                gameObject.AddComponent<Anathema.Abilities.Torvald.TorvaldWeaponVisual>();
            if (character == "Caelith" && GetComponent<Anathema.Abilities.Caelith.GuardUpgradeEffects>() == null)
                gameObject.AddComponent<Anathema.Abilities.Caelith.GuardUpgradeEffects>();
            if (character == "Caelith" && GetComponent<Anathema.Abilities.Caelith.GuardWeaponVisual>() == null)
                gameObject.AddComponent<Anathema.Abilities.Caelith.GuardWeaponVisual>();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!NetGame.Online && GetComponent<UpgradeTestPanel>() == null) gameObject.AddComponent<UpgradeTestPanel>();
            if (!NetGame.Online && GetComponent<Anathema.Arena.DpsMeter>() == null) gameObject.AddComponent<Anathema.Arena.DpsMeter>();
#endif
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // ---- Offline testing (the training arena has no rounds; see UpgradeTestPanel, F1) --------------------------

        void Update()
        {
            if (NetGame.Online) return;
            if (Input.GetKeyDown(KeyCode.F6)) DebugToggle(HaldrenUpgrade.Greataxe);
            if (Input.GetKeyDown(KeyCode.F7)) DebugToggle(HaldrenUpgrade.Claymore);
            if (Input.GetKeyDown(KeyCode.F8)) ResetAll();
        }

        // Turn a talent on or off directly, in combinations the tree would not allow. Taking a weapon or path drops any other.
        public void DebugToggle(int bit)
        {
            UpgradeDef[] all = UpgradeCatalog.For(character);
            if (all == null) return;

            UpgradeDef def = System.Array.Find(all, d => d.Bit == bit);
            if (def == null) return;

            if (Has(bit)) Mask &= ~def.Mask;
            else
            {
                if (def.Group != null)
                    foreach (UpgradeDef other in all)
                        if (other.Group == def.Group) Mask &= ~other.Mask;
                Mask |= def.Mask;
            }
            Recompute();
        }

#endif

        // Back to the base kit.
        public void ResetAll() => SetMask(0);

        // Take on a whole build.
        public void SetMask(int mask)
        {
            if (mask == Mask) return;
            Mask = mask;
            Recompute();
        }

        // Passive stat upgrades (health, armour) are data on the catalog entries; add them up.
        void Recompute()
        {
            float bonusHealth = 0f, armor = 0f, ccScale = 1f, areaResist = 0f;
            bool lastStand = false;
            UpgradeDef[] all = UpgradeCatalog.For(character);
            if (all != null)
            {
                foreach (UpgradeDef def in all)
                {
                    if ((Mask & def.Mask) == 0) continue;
                    bonusHealth += def.BonusHealth;
                    armor += def.Armor;
                    areaResist += def.AreaResistance;
                    ccScale *= def.CrowdControlScale;
                    lastStand |= def.GrantsLastStand;
                }
            }

            if (health != null)
            {
                health.SetBonusMaxHealth(bonusHealth);
                health.Armor = armor;
                health.AreaResistance = areaResist;
                health.CrowdControlScale = ccScale;
                health.LastStand = lastStand;
            }
            Changed?.Invoke(this);
        }
    }
}
