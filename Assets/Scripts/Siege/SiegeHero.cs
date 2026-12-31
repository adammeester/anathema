using System;
using Anathema.Abilities;
using Anathema.Combat;
using Anathema.Net;
using Anathema.Player;
using UnityEngine;

namespace Anathema.Siege
{
    // One player's growth during a run: experience, level, gold, equipment and ability ranks (SiegeHero.Ranks.cs), and what
    // they add up to. On that player's object on every machine. The server's copy decides (Award, TrySpend, ServerLearn) and
    // sends the result with Changed(); the others are told (Receive). Every copy works the bonuses out for itself from the
    // same few numbers:
    //   - The server's copy: damage dealt and taken, healing.
    //   - The owner's copy: cooldowns.
    //   - Every copy: maximum health, shields (a raised slabshield's stamina is tracked everywhere), attack speed (swing
    //     timings are replayed) and movement speed (predicted).
    public partial class SiegeHero : MonoBehaviour, IAttackSpeedModifier, IMoveSpeedModifier
    {
        // The attack speed is for levels, ranks and equipment together: see also SiegeAttributes.MaxGrownAttackSpeed. What a
        // champion's own abilities add for a while comes on top.
        public const float MaxArmour = 0.6f, MaxCooldownReduction = 0.4f, MaxAttackSpeed = 1.25f;

        // Ultimates: a wave usually lasts 50 to 80 s, so this is about one a wave. Still needs a full energy bar.
        public const float UltimateCooldown = 75f;
        // Energy earned in a run, as a share of the arena's, and what each further enemy hit within the window pays of that:
        // otherwise a few swings into a crowd fill the bar.
        public const float EnergyShare = 0.5f, ExtraEnemyEnergy = 0.25f, ExtraEnemyWindow = 0.25f;

        // What a critical hit deals of the same hit's damage.
        public const float CriticalDamage = 1.5f;

        // A crowd can fall within a few frames, so awards go out gathered, at most this often. The server's own numbers
        // never wait. The repeat mends a message that arrived before this component existed on the other machine.
        const float SendEvery = 0.25f, RepeatEvery = 4f;

        public int Xp { get; private set; }     // in total, over the whole run
        public int Gold { get; private set; }
        public int Level { get; private set; } = 1;
        public float LevelProgress => SiegeLevels.Progress(Xp);
        public SiegeInventory Items { get; } = new SiegeInventory();
        public SiegeStats Grown { get; private set; } // from levels and attribute ranks
        public SiegeStats Stats { get; private set; } // that and equipment together

        // Raised on every machine: (hero, new level), and (hero, gold gained, experience gained).
        public static event Action<SiegeHero, int> LevelledUp;
        public static event Action<SiegeHero, int, int> Gained;

        Health health;
        NetPlayer player;
        SiegeTrinkets trinkets;
        public SiegePassives Passives { get; private set; } // what this champion started the run with
        float goldRest, xpRest; // server: parts of a point earned but not yet paid out
        bool unsent;            // server: an award the other machines haven't been told of
        float lastSent;
        float boughtHealth;     // the part of the maximum health that ranks of Strength added
        float wornHealth;       // and the part that equipment does

        void Awake()
        {
            health = GetComponent<Health>();
            player = GetComponent<NetPlayer>();
            FindRanked();
            foreach (Ability a in GetComponents<Ability>())
                if (SiegeRanks.IndexOf(SiegeBoons.SlotOf(a)) == ultimate) a.RunCooldown = UltimateCooldown;
            if (TryGetComponent(out Energy energy)) energy.SetRunRules(EnergyShare, ExtraEnemyEnergy, ExtraEnemyWindow);
            health.HealScale = HealReceivedScale;
            trinkets = gameObject.AddComponent<SiegeTrinkets>();
            Passives = gameObject.AddComponent<SiegePassives>();
            Refresh();
        }

        void OnDestroy()
        {
            if (trinkets != null) Destroy(trinkets);
            if (Passives != null) Destroy(Passives);
            if (health != null)
            {
                health.SetRunMaxHealth(0f);
                health.ShieldScale = 1f;
                health.HealScale = null;
            }
            RemoveRanks();
            foreach (Ability a in GetComponents<Ability>())
            {
                a.RunCooldownScale = a.RunAttackSpeed = 1f;
                a.RunCooldown = 0f;
            }
            if (TryGetComponent(out Energy energy)) energy.ClearRunRules();
        }

        void Update()
        {
            if (health.IsMine) ReadLearnKeys();
            if (health.IsAuthority && Time.time >= lastSent + (unsent ? SendEvery : RepeatEvery)) Send();
        }

        public static SiegeHero Of(GameObject go) => go != null && go.TryGetComponent(out SiegeHero hero) ? hero : null;

        // --- Gaining and spending (server) ------------------------------------------------------------------------------

        // Only whole points are paid out; the rest is kept for the next award, so a small share is never rounded away.
        public void Award(float gold, float xp)
        {
            const float Hair = 0.001f; // ten awards of 0.1 are a whole point, whatever the sum says
            if (xp > 0f && trinkets != null) gold *= 1f + trinkets.GoldShare; // enemies always pay both
            goldRest += Mathf.Max(0f, gold);
            xpRest += Mathf.Max(0f, xp);
            int wholeGold = Mathf.FloorToInt(goldRest + Hair), wholeXp = Mathf.FloorToInt(xpRest + Hair);
            // Gold goes out together with experience, which is what tells an award from gold got back in the shop (Gained).
            if (wholeXp == 0 && (xp > 0f || wholeGold == 0)) return;
            goldRest -= wholeGold;
            xpRest -= wholeXp;
            unsent = true;
            Set(Xp + wholeXp, Gold + wholeGold);
        }

        // Gold for something sold. The caller changes the equipment and then calls Changed().
        public void Refund(int gold)
        {
            if (unsent) Send(); // or the other machines would take it for part of an award
            Gold += Mathf.Max(0, gold);
        }

        // Takes the price if it can be paid. The caller changes the equipment and then calls Changed().
        public bool TrySpend(int gold)
        {
            if (gold < 0 || gold > Gold) return false;
            if (unsent) Send(); // or the other machines would see the award and the price as one, smaller gain
            Gold -= gold;
            return true;
        }

        // Server: gold or equipment changed. Works the bonuses out again and tells the other machines. New equipment `grants` the
        // health it adds; what only moved between the bag and its place doesn't.
        public void Changed(bool grants = true)
        {
            Refresh(grants);
            Send();
        }

        void Send()
        {
            unsent = false;
            lastSent = Time.time;
            if (NetGame.Instance != null && player != null) NetGame.Instance.SiegeSendHero(player.OwnerClientId, Xp, Gold, Items.Held(), PackedRanks, PackedAttributes);
        }

        // Other machines: the server's numbers.
        public void Receive(int xp, int gold, int[] items, int packedRanks, int packedAttributes)
        {
            int prizes = Artefacts();
            Items.Set(items);
            // Bought or won, not put on from the bag: see Changed.
            bool grants = gold < Gold || Artefacts() > prizes;
            for (int i = 0; i < SiegeRanks.Count; i++) SetRank(i, SiegeRanks.Unpack(packedRanks, i));
            for (int i = 0; i < SiegeAttributes.Count; i++) SetRank(SiegeAttributes.SlotOf(i), SiegeAttributes.Unpack(packedAttributes, i));
            Refresh(grants);
            Set(xp, gold);
        }

        int Artefacts()
        {
            int count = 0;
            for (int i = 0; i < SiegeInventory.Bag; i++) if (Items.At(i) != null && Items.At(i).Artefact) count++;
            return count;
        }

        void Set(int xp, int gold)
        {
            int before = Level, moreXp = xp - Xp, moreGold = gold - Gold;
            Xp = xp;
            Gold = gold;
            Level = SiegeLevels.LevelOf(xp);
            if (Level != before) Refresh();
            if (moreXp > 0) Gained?.Invoke(this, Mathf.Max(0, moreGold), moreXp);
            if (Level <= before) return;
            ShowLevelUp();
            LevelledUp?.Invoke(this, Level);
        }

        // On every machine, since each of them sees the level change: a pillar of light on the hero, whoever is looking.
        static readonly Color LevelTint = new Color(1f, 0.82f, 0.35f);

        void ShowLevelUp()
        {
            Vector3 at = transform.position;
            SiegeFx.Play(SiegeFxKind.Beam, LevelTint, at + Vector3.up * 7f, 0.9f, 0.7f, at);
            SiegeFx.Play(SiegeFxKind.Burst, LevelTint, at, 3f, 0.7f, default);
            SiegeFx.Play(SiegeFxKind.Ring, Color.white, at, 1.8f, 0.45f, default);
            Sfx.PlayAt(Sfx.MagicAttack2, at, 0.6f, 1.25f, 1.3f);
            Sfx.PlayAt(Sfx.CounterHit, at, 0.35f, 1.35f, 1.4f);
        }

        // --- What it adds up to -----------------------------------------------------------------------------------------

        // Also called when a taken upgrade changes a cooldown: RunCooldownScale is the product of both.
        public void Refresh() => Refresh(true);

        void Refresh(bool grants)
        {
            SiegeStats bought = default;
            for (int i = 0; i < SiegeAttributes.Count; i++) bought += SiegeAttributes.Worth(i, BoughtPoints(i), Primary);
            SiegeStats grown = SiegeLevels.Stats(Level, Primary) + bought;
            grown.AttackSpeed = Mathf.Min(grown.AttackSpeed, SiegeAttributes.MaxGrownAttackSpeed(Primary));
            Grown = grown;
            SiegeStats worn = SiegeAttributes.Effects(Items.Total, Primary), all = grown + worn;
            all.AttackSpeed = Mathf.Min(all.AttackSpeed, MaxAttackSpeed);
            Stats = all;
            // A new level grants the health it adds. A bought rank doesn't, or saved points would be a heal in mid-fight.
            health.SetRunMaxHealth(Stats.Health, bought.Health - boughtHealth + (grants ? 0f : Mathf.Max(0f, worn.Health - wornHealth)));
            boughtHealth = bought.Health;
            wornHealth = worn.Health;
            health.ShieldScale = 1f + Stats.AbilityDamage;
            TryGetComponent(out SiegeBoons boons);
            ApplyRanks();
            float cut = 1f - Mathf.Min(MaxCooldownReduction, Stats.CooldownReduction);
            foreach (Ability a in GetComponents<Ability>())
            {
                bool basic = SiegeBoons.SlotOf(a) == "LMB";
                a.RunCooldownScale = (basic ? 1f : cut) * RankCooldown(a) * (boons != null ? boons.CooldownScale(a) : 1f);
                a.RunAttackSpeed = basic ? AttackSpeedMultiplier : 1f;
            }
        }

        public float AttackSpeedMultiplier => 1f + Stats.AttackSpeed;
        public bool AtMaxAttackSpeed => Stats.AttackSpeed > MaxAttackSpeed - 0.0005f;
        public float MoveSpeedMultiplier => 1f + Stats.MoveSpeed;

        // Server: how much of a hit on this player goes through (Health.DamageScale). Upgrades included.
        public float TakenScale(GameObject source)
        {
            float scale = (1f - Mathf.Min(MaxArmour, Stats.Armour + trinkets.DamageReduction)) * Passives.TakenScale();
            return TryGetComponent(out SiegeBoons boons) ? scale * boons.TakenScale(source) : scale;
        }

        // Server: what a heal on this player is worth: as much as its healer's levels and equipment make of it. A heal
        // nobody is named for is the player's own.
        float HealReceivedScale(GameObject source) => Of(source) != null ? HealingScale(source) : HealingScale(gameObject);

        // How much more `healer` restores with everything that isn't a share of something (see Health.Heal).
        public static float HealingScale(GameObject healer)
        {
            SiegeHero hero = Of(healer);
            return hero != null ? 1f + hero.Stats.AbilityDamage : 1f;
        }

        // Server: how much harder `source` hits `victim`, which is being hit right now.
        public static float DealtScale(GameObject source, Health victim)
        {
            SiegeHero hero = Of(source);
            if (hero == null) return 1f;
            bool basic = victim.ResolvingBasic;
            return hero.GrownScale(basic, basic ? hero.trinkets.AttackDamage : 0f) * hero.Passives.DealtScale(victim) * hero.trinkets.DealtScale * hero.trinkets.CullScale(victim);
        }

        // What attributes, levels and equipment make of damage; `more` joins them for as long as it lasts.
        float GrownScale(bool basic, float more = 0f) => 1f + (basic ? Stats.AttackDamage : Stats.AbilityDamage) + more;

        // The part of DealtScale, here and in SiegeBoons, that always holds: for numbers shown before there is a victim.
        public float StandingDealtScale(bool basic) => GrownScale(basic) * trinkets.StandingDealtScale
            * (TryGetComponent(out SiegeBoons boons) ? boons.StandingDealtScale(basic) : 1f);

        static Func<float> luck = () => UnityEngine.Random.value; // the tests decide it themselves

        // Server: rolls whether `source`'s hit on `victim`, which is being hit right now, is a critical one, and shows it on every
        // machine. Only a basic hit can be. A swing rolls for each enemy it strikes and a beam each time it strikes; what
        // trinkets and upgrades add to a hit is damage of its own and never rolls.
        public static float CriticalScale(GameObject source, SiegeEnemy victim) => CriticalScale(source, victim.Health, victim.Middle, victim.Radius);

        // The same for whatever isn't an enemy of a wave: a gate, or the other player in a duel. `middle` and `radius` are its
        // body's, for the effect.
        public static float CriticalScale(GameObject source, Health victim, Vector3 middle, float radius)
        {
            SiegeHero hero = victim.ResolvingBasic ? Of(source) : null;
            if (hero == null || hero.Stats.CriticalChance <= 0f || luck() >= hero.Stats.CriticalChance) return 1f;
            hero.trinkets.OnCritical(victim);
            if (SiegeGame.Current != null) SiegeGame.Current.Fx(SiegeFxKind.Critical, CriticalTint, middle, radius * 0.8f + 0.5f, 0.3f);
            return CriticalDamage;
        }

        static readonly Color CriticalTint = new Color(1f, 0.95f, 0.7f);
    }
}
