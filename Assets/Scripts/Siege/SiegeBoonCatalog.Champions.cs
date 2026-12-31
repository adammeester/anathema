using System.Collections.Generic;
using UnityEngine;

namespace Anathema.Siege
{
    // The cards only one champion is offered. Each improves numbers of one of their abilities or of the basic attack, and most
    // can be taken several times, so a run that kills many bosses can be built around one key. SiegeHero applies them.
    //
    // A line reads: key, how often it can be taken, name, text, changes. {0} in the text is the amount of the first change, {1}
    // of the second. Add gives a number of the field's own unit, More a share of what the field already is. Shares compound,
    // and the ability's rank multiplies with them. Every stack does the same again.
    // The fields are the abilities' own, by class and name as in the stats JSON; SiegeAugmentTests checks each of them.
    public static partial class SiegeBoonCatalog
    {
        static void AddChampions(List<SiegeBoon> list)
        {
            string champion = null;

            champion = "Vael";
            Common("LMB", 3, "Focused Bolt", "LMB deals {0} more damage.", More("SparkLance", "damage", 0.2f));
            Common("LMB", 2, "Conductive Bolt", "LMB deals a further {0} damage to Charged enemies.", Add("SparkLance", "chargedBonus", 0.25f));
            Common("RMB", 4, "Forked Lightning", "RMB jumps to {0} more enemy.", Add("ForkedSky", "maxJumps", 1f));
            Common("Q", 3, "Overload", "Q deals {0} more damage.", More("Thunderclap", "damage", 0.3f));
            Common("E", 2, "Reinforced Barrier", "The barrier of E absorbs {0} more damage.", More("GaleWard", "strength", 0.4f));
            Common("R", 2, "Deep FulminatingBind", "R stuns for {0} longer, and its cooldown is {1} shorter.", Add("FulminatingBind", "stunDuration", 0.3f), More("FulminatingBind", "cooldown", -0.1f));
            Common("SPACE", 2, "Wildfire", "The fire left by Space is {0} wider and deals {1} more damage.", More("Flashstep", "fireRadius", 0.25f), More("Flashstep", "fireDamagePerSecond", 0.3f));
            Common("F", 2, "Long Channel", "F lasts {0} longer.", Add("TempestRay", "channelDuration", 1f));
            Rare("RMB", "Unbroken Chain", "RMB keeps {0} more of its damage with each jump and jumps {1} farther.", Add("ForkedSky", "falloff", 0.25f), More("ForkedSky", "jumpRange", 0.4f));
            Rare("Q", "Storm Front", "The cooldown of Q is {0} shorter, and it reaches {1} farther.", More("Thunderclap", "cooldown", -0.35f), More("Thunderclap", "range", 0.3f));
            Rare("F", "Wide Beam", "The beam of F is {0} wider and deals {1} more damage.", More("TempestRay", "beamRadius", 1f), More("TempestRay", "damagePerTick", 0.25f));

            champion = "Vesper";
            Common("LMB", 3, "Tempered Bolts", "LMB deals {0} more damage.", More("VigilBolt", "damage", 0.2f));
            Common("RMB", 3, "Searing Beam", "RMB deals {0} more damage.", More("DuskLance", "damage", 0.3f));
            Common("RMB", 2, "Rapid Beam", "The cooldown of RMB is {0} shorter.", More("DuskLance", "cooldown", -0.15f));
            Common("Q", 3, "Heavy Sweep", "Q deals {0} more damage.", More("VigilArc", "damage", 0.2f));
            Common("Q", 2, "Long Reach", "Q reaches {0} farther.", More("VigilArc", "range", 0.15f));
            Common("E", 2, "Wide Arrival", "E strikes a {0} wider circle and deals {1} more damage.", More("Veilstep", "burstRadius", 0.25f), More("Veilstep", "damage", 0.4f));
            Common("R", 2, "Binding Sigil", "R roots for {0} longer and covers a {1} wider circle.", Add("TwilightSeal", "rootDuration", 0.4f), More("TwilightSeal", "radius", 0.15f));
            Common("SPACE", 2, "Strong Riposte", "A successful counter deals {0} more damage, and its teleport reaches {1} farther.", More("MirrorGuard", "riposteDamage", 0.5f), More("MirrorGuard", "teleportRange", 0.25f));
            Common("F", 2, "Greater Release", "F deals {0} more damage.", More("Nightfall", "damage", 0.3f));
            Rare("RMB", "Broad Beam", "RMB is {0} wider, and its cooldown is {1} shorter.", More("DuskLance", "beamRadius", 1.2f), More("DuskLance", "cooldown", -0.25f));
            Rare("Q", "Decisive Sweep", "After a counter, the empowered Q deals {0} more damage and stays ready for {1} longer.", More("VigilArc", "empoweredDamageMultiplier", 0.4f), Add("MirrorGuard", "empowerDuration", 2f));
            Rare("E", "Rapid Assault", "The cooldown of E is {0} shorter.", More("Veilstep", "cooldown", -0.4f));

            champion = "Ilyra";
            Common("LMB", 3, "Burning Tether", "LMB deals {0} more damage.", More("Heartstring", "tickDamage", 0.2f));
            Common("LMB", 2, "Lasting Tether", "LMB holds for {0} longer, over a {1} greater distance.", Add("Heartstring", "duration", 1f), More("Heartstring", "leashRange", 0.2f));
            Common("RMB", 3, "Fuller Pulse", "RMB heals {0} more.", More("Dawnwell", "totalHeal", 0.25f));
            Common("RMB", 2, "Wide Pulse", "RMB covers a {0} wider circle.", More("Dawnwell", "radius", 0.3f));
            Common("Q", 3, "Searing Light", "Q deals {0} more damage.", More("Sunflare", "damage", 0.6f));
            Common("E", 3, "Sharp Talons", "E and EX E deal {0} more damage.", More("VesperFlight", "damage", 0.4f), More("VesperFlight", "exDamage", 0.4f));
            Common("R", 2, "Swift Release", "The cooldown of R is {0} shorter, and it covers a {1} wider circle.", More("ClearSkies", "cooldown", -0.2f), More("ClearSkies", "radius", 0.15f));
            Common("SPACE", 2, "Generous Grace", "A successful counter heals {0} more and deals {1} more damage.", More("ShelteringWings", "heal", 0.3f), More("ShelteringWings", "smiteDamage", 1f));
            Common("F", 2, "Greater Sacrifice", "The burst that ends F deals {0} more damage.", More("LastLight", "burstBaseDamage", 0.4f), More("LastLight", "burstPerAbsorbed", 0.4f), More("LastLight", "burstMaxDamage", 0.4f));
            Rare("LMB", "Heavy RubyVerdict", "Enemies held by EX LMB take a further {0} damage.", Add("Heartstring", "penanceExposed", 0.15f));
            Rare("RMB", "Steady Pulse", "The charges of RMB return {0} sooner.", More("Dawnwell", "rechargeTime", -0.35f));
            Rare("Q", "Blinding Halo", "Q covers {0} degrees more and reaches {1} farther.", Add("Sunflare", "arc", 130f), More("Sunflare", "range", 0.25f));

            champion = "Haldren";
            Common("LMB", 3, "Keen Edge", "LMB deals {0} more damage.", More("TwinFangs", "damage", 0.2f));
            Common("LMB", 2, "Long Haft", "LMB reaches {0} farther in a {1} wider arc.", More("TwinFangs", "range", 0.15f), More("TwinFangs", "arcDegrees", 0.2f));
            Common("RMB", 3, "Weighted Throw", "RMB deals {0} more damage.", More("HuntingAxe", "damage", 0.3f));
            Common("RMB", 2, "Deep Wound", "The bleeding from RMB deals {0} more damage.", More("HuntingAxe", "bleedDamagePerSecond", 0.5f));
            Common("Q", 3, "Crushing Rush", "Q deals {0} more damage.", More("WolfRush", "damage", 0.35f));
            Common("Q", 3, "Extra Turn", "EX Q strikes {0} more time during its spin.", Add("BladeTempest", "ticks", 1f));
            Common("E", 2, "Crippling Chop", "E slows for {0} longer and deals {1} more damage.", Add("TendonCut", "maimDuration", 1f), More("TendonCut", "damage", 0.6f));
            Common("R", 2, "Carrying Voice", "R silences for {0} longer and reaches {1} farther.", Add("SilencingHowl", "silenceDuration", 0.4f), More("SilencingHowl", "range", 0.2f));
            Common("SPACE", 2, "Blood Price", "A successful counter restores a further {0} of maximum health and deals {1} more damage.", Add("SavageReversal", "healFraction", 0.05f), More("SavageReversal", "retaliationDamage", 0.4f));
            Common("F", 2, "Unstoppable Charge", "F deals {0} more damage along a {1} wider path.", More("CinderCharge", "damage", 0.3f), More("CinderCharge", "hitRadius", 0.2f));
            Rare("LMB", "Brutal Answer", "After a counter, the empowered LMB deals {0} more damage.", More("TwinFangs", "empoweredDamageMultiplier", 0.6f));
            Rare("RMB", "Second Axe", "The cooldown of RMB is {0} shorter, and the axe is {1} wider.", More("HuntingAxe", "cooldown", -0.4f), More("HuntingAxe", "projectileRadius", 0.6f));
            Rare("Q", "Wide Whirl", "EX Q reaches {0} farther and deals {1} more damage.", More("BladeTempest", "range", 0.35f), More("BladeTempest", "damagePerTick", 0.35f));

            champion = "Neth";
            Common("LMB", 3, "Sharp Finisher", "The finishing strike of LMB deals {0} more damage.", More("CrescentFang", "finisherDamage", 0.3f));
            Common("LMB", 3, "Venomed Blade", "The finishing strike of LMB adds {0} more poison stack.", Add("CrescentFang", "finisherPoisonStacks", 1f));
            Common("RMB", 3, "Hungry Flame", "The burning from RMB deals {0} more damage.", More("Wispflare", "burnDamagePerSecond", 0.4f));
            Common("RMB", 2, "Lingering Flame", "The burning from RMB lasts {0} longer.", Add("Wispflare", "burnDuration", 1.5f));
            Common("Q", 2, "Ambusher", "The bonus damage after Q is {0} higher and lasts {1} longer.", More("HollowStep", "bonusDamage", 0.6f), Add("HollowStep", "bonusWindow", 1f));
            Common("E", 2, "Long Veil", "E lasts {0} longer, and its cooldown is {1} shorter.", Add("NightShroud", "duration", 1f), More("NightShroud", "cooldown", -0.1f));
            Common("R", 3, "Poisoned Strike", "R stuns for {1} longer. From stealth it adds {0} more poison stack.", Add("VenomCut", "stealthPoisonStacks", 1f), Add("VenomCut", "stunDuration", 0.2f));
            Common("SPACE", 2, "Vanishing Step", "A successful counter hides you for {0} longer.", Add("Blindside", "vanishDuration", 0.75f));
            Common("F", 2, "Deep Cross", "Each slash of F deals {0} more damage and adds {1} more poison stack.", More("CrossedFangs", "damage", 0.3f), Add("CrossedFangs", "poisonStacks", 1f));
            Rare("LMB", "Pure Venom", "Poison from LMB and R deals {0} more damage.", More("CrescentFang", "poisonDamagePerSecond", 1f), More("VenomCut", "poisonDamagePerSecond", 1f));
            Rare("RMB", "Great Flame", "The cooldown of RMB is {0} shorter, and the bolt is {1} wider.", More("Wispflare", "cooldown", -0.35f), More("Wispflare", "boltRadius", 0.8f));
            Rare("R", "Killing Stroke", "R from stealth deals {0} more bonus damage, and its cooldown is {1} shorter.", More("VenomCut", "stealthBonusDamage", 1f), More("VenomCut", "cooldown", -0.2f));

            champion = "Varkesh";
            Common("LMB", 3, "Heavy Swing", "LMB deals {0} more damage.", More("FangRake", "damage", 0.2f));
            Common("LMB", 2, "Fast Charge", "The charged LMB is ready {0} sooner.", More("FangRake", "chargeSeconds", -0.25f));
            Common("RMB", 3, "More Bullets", "RMB fires {0} more bullets in the same time.", Add("CinderVolley", "bullets", 4f));
            Common("Q", 2, "Hard Pull", "Q deals {0} more damage and snares for {1} longer.", More("TendrilSnare", "grabDamage", 0.6f), Add("TendrilSnare", "snareSeconds", 0.5f));
            Common("E", 3, "Bigger Charges", "E explodes in a {0} wider circle and deals {1} more damage.", More("MagmaSeed", "radius", 0.15f), More("MagmaSeed", "damage", 0.2f));
            Common("E", 2, "Spare Bomb", "EX E throws {0} more bomb.", Add("MagmaSeed", "exCount", 1f));
            Common("R", 2, "Full Tilt", "R lasts {0} longer and deals {1} more damage.", Add("HuntingRush", "duration", 0.4f), More("HuntingRush", "bowlDamage", 0.4f));
            Common("SPACE", 2, "Provoked", "A successful counter gives {0} more energy and snares for {1} longer.", Add("BaredFangs", "energyGain", 10f), Add("BaredFangs", "snareSeconds", 0.75f));
            Common("F", 2, "Long Fury", "F lasts {0} longer.", Add("DevouringRoar", "duration", 2f));
            Rare("LMB", "Overhead Blow", "The charged LMB deals {0} more damage and reaches {1} farther.", More("FangRake", "rendDamage", 0.5f), More("FangRake", "rendRange", 0.3f));
            Rare("RMB", "Bullet Storm", "RMB fires {0} more bullets in the same time, and its cooldown is {1} shorter.", Add("CinderVolley", "bullets", 6f), More("CinderVolley", "cooldown", -0.2f));
            Rare("F", "Boundless Fury", "F adds a further {0} attack speed and {1} movement speed.", Add("DevouringRoar", "attackSpeedBonus", 0.3f), Add("DevouringRoar", "moveSpeedBonus", 0.15f));

            champion = "Morcant";
            Common("LMB", 3, "Caustic Spit", "LMB and the rot it leaves deal {0} more damage.", More("VenomPsalm", "damage", 0.2f), More("VenomPsalm", "rotDamagePerSecond", 0.2f));
            Common("RMB", 3, "Biting Fly", "RMB damages enemies and heals allies for {0} more.", More("SummonKnellfly", "enemyDamagePerSecond", 0.3f), More("SummonKnellfly", "allyHealPerSecond", 0.3f));
            Common("RMB", 2, "Stubborn Fly", "RMB stays on its target for {0} longer.", Add("SummonKnellfly", "attachDuration", 1.5f));
            Common("Q", 1, "Thick Flask", "Q adds {0} more stack of rot and holds the stacks for {1} longer.", Add("RotVial", "stacks", 1f), Add("RotVial", "holdSeconds", 1.5f));
            Common("Q", 2, "Wide Flask", "Q covers a {0} wider circle and deals {1} more damage.", More("RotVial", "splashRadius", 0.2f), More("RotVial", "damage", 0.5f));
            Common("E", 3, "Dense Cloud", "E damages enemies and heals allies for {0} more.", More("MercifulIncense", "damagePerSecond", 0.25f), More("MercifulIncense", "healPerSecond", 0.25f));
            Common("E", 2, "Lingering Cloud", "E lasts {0} longer.", Add("MercifulIncense", "lifetime", 1.5f));
            Common("R", 2, "Violent Burst", "R deals {0} more damage in a {1} wider circle.", More("DreadToll", "burstDamage", 0.6f), More("DreadToll", "burstRadius", 0.2f));
            Common("SPACE", 2, "Light Wings", "The cooldown of Space is {0} shorter, and it reaches {1} farther.", More("HollowFlight", "cooldown", -0.15f), More("HollowFlight", "range", 0.1f));
            Common("F", 2, "Thick Ward", "The barrier of F absorbs {0} more damage and lasts {1} longer.", More("AmberReliquary", "wardStrength", 0.35f), Add("AmberReliquary", "wardDuration", 2f));
            Rare("RMB", "Restless Fly", "The cooldown of RMB is {0} shorter, and the fly is {1} wider.", More("SummonKnellfly", "cooldown", -0.35f), More("SummonKnellfly", "projectileRadius", 0.6f));
            Rare("E", "Great Cloud", "E covers a {0} wider circle, and its cooldown is {1} shorter.", More("MercifulIncense", "radius", 0.4f), More("MercifulIncense", "cooldown", -0.2f));
            Rare("R", "Lasting Panic", "Enemies flee from R for {0} longer, and its cooldown is {1} shorter.", Add("DreadToll", "burstPanic", 0.75f), More("DreadToll", "cooldown", -0.3f));

            champion = "Caelith";
            Common("LMB", 3, "Keen Teeth", "LMB deals {0} more damage.", More("Tithe", "damage", 0.2f));
            Common("LMB", 2, "Wide Spin", "The spin of LMB deals {0} more damage and reaches {1} farther.", More("Tithe", "arcDamage", 0.25f), More("Tithe", "arcRange", 0.15f));
            Common("RMB", 3, "Shared Blood", "RMB heals {0} more, and the barrier it gives you absorbs {1} more damage.", More("Lifethread", "heal", 0.25f), More("Lifethread", "selfShield", 0.4f));
            Common("Q", 3, "Hard Landing", "Q deals {0} more damage in a {1} wider circle.", More("Cinderfall", "damage", 0.5f), More("Cinderfall", "landingRadius", 0.12f));
            Common("E", 3, "Fuller Chalice", "E heals {0} more, and E and EX E deal {1} more damage.", More("BloodGift", "heal", 0.25f), More("BloodGift", "cutDamage", 0.35f), More("BloodGift", "exDamage", 0.35f));
            Common("E", 2, "Quick Refill", "The charges of E return {0} sooner.", More("BloodGift", "rechargeTime", -0.15f));
            Common("R", 2, "Stunning Rush", "R stuns for {0} longer and deals {1} more damage.", Add("Wingstrike", "stun", 0.3f), More("Wingstrike", "damage", 0.4f));
            Common("SPACE", 2, "Practised Parry", "A successful counter gives {0} more energy, and the cooldown of Space is {1} shorter.", Add("ScarletOath", "energyGain", 10f), More("ScarletOath", "cooldown", -0.1f));
            Common("F", 2, "Long Ascent", "The empowered swings after F last {0} longer.", Add("VotiveCrown", "ascendDuration", 2f));
            Rare("LMB", "Draining Spin", "The spin of LMB heals you for a further {0} of its damage.", Add("Tithe", "arcLifesteal", 0.4f));
            Rare("Q", "Tireless Jump", "The cooldown of Q is {0} shorter.", More("Cinderfall", "cooldown", -0.4f));
            Rare("R", "Far Rush", "R reaches {0} farther, and its cooldown is {1} shorter.", More("Wingstrike", "distance", 0.4f), More("Wingstrike", "cooldown", -0.3f));

            champion = "Rook";
            Common("LMB", 2, "Longer Burst", "LMB fires {0} more round in each burst.", Add("GhostfireBurst", "burstCount", 1f));
            Common("LMB", 3, "Dense Rounds", "LMB deals {0} more damage.", More("GhostfireBurst", "damage", 0.2f));
            Common("RMB", 3, "High Charge", "RMB deals {0} more damage.", More("Hexpiercer", "maxDamage", 0.25f), More("Hexpiercer", "minDamage", 0.25f));
            Common("RMB", 2, "Fast Capacitor", "RMB takes {0} less time to charge.", More("Hexpiercer", "chargeTime", -0.2f));
            Common("Q", 3, "Sharp Field", "Q deals {0} more damage.", More("Thornstorm", "fieldDamagePerSecond", 0.3f));
            Common("Q", 2, "Wide Field", "Q covers a {0} wider circle and lasts {1} longer.", More("Thornstorm", "fieldRadius", 0.15f), Add("Thornstorm", "fieldDuration", 1f));
            Common("E", 2, "Quick Retreat", "The cooldown of E is {0} shorter, and it reaches {1} farther.", More("RavenVault", "cooldown", -0.15f), More("RavenVault", "distance", 0.1f));
            Common("R", 2, "Spare Mine", "{0} more mine of R can lie ready, and its cooldown is {1} shorter.", Add("BriarTrap", "maxSnares", 1f), More("BriarTrap", "cooldown", -0.1f));
            Common("R", 2, "Heavy Mine", "R deals {0} more damage in a {1} wider circle.", More("BriarTrap", "damage", 0.4f), More("BriarTrap", "blastRadius", 0.2f));
            Common("SPACE", 2, "Strong Return", "The shot a successful counter returns has a further {0} of a full charge.", Add("HuntersReprisal", "chargeFraction", 0.2f));
            Common("F", 2, "Extra Shot", "F fires {0} more shot.", Add("FourKnells", "shotCount", 1f));
            Rare("LMB", "Overdriven Rifle", "LMB fires {0} more round in each burst and deals {1} more damage.", Add("GhostfireBurst", "burstCount", 1f), More("GhostfireBurst", "damage", 0.15f));
            Rare("RMB", "Wide Slug", "RMB is {0} wider, and its cooldown is {1} shorter.", More("Hexpiercer", "shotRadius", 1f), More("Hexpiercer", "cooldown", -0.25f));
            Rare("Q", "Heavy Shrapnel", "Q slows by a further {0}, and its cooldown is {1} shorter.", Add("Thornstorm", "fieldSlow", 0.2f), More("Thornstorm", "cooldown", -0.3f));

            champion = "Sahar";
            Common("LMB", 3, "Heavy Sand", "LMB deals {0} more damage.", More("Duskbolt", "damage", 0.2f));
            Common("LMB", 3, "Searing Mark", "The mark left by LMB bursts for {0} more damage.", More("Duskbolt", "markDamage", 0.35f));
            Common("RMB", 3, "Rich Sand", "RMB heals {0} more.", More("Dawnfall", "heal", 0.25f));
            Common("RMB", 2, "Quick Sand", "The charges of RMB return {0} sooner, and it covers a {1} wider circle.", More("Dawnfall", "rechargeTime", -0.15f), More("Dawnfall", "radius", 0.15f));
            Common("Q", 2, "Held Shield", "Q holds for {0} longer, and the rift of EX Q lasts {1} longer.", Add("Stillglass", "shieldDuration", 0.4f), Add("Stillglass", "riftDuration", 0.75f));
            Common("E", 3, "Crushing Sand", "E deals {0} more damage.", More("HourglassFall", "damage", 0.3f));
            Common("E", 2, "Deep Sand", "E covers a {0} wider circle and snares for {1} longer.", More("HourglassFall", "radius", 0.2f), Add("HourglassFall", "snareSeconds", 0.4f));
            Common("R", 2, "Quick Glass", "The cooldown of R is {0} shorter, and it reaches {1} farther.", More("CrystalSweep", "cooldown", -0.15f), More("CrystalSweep", "range", 0.15f));
            Common("SPACE", 2, "Drifting Dust", "The cooldown of Space is {0} shorter, and it heals allies for {1} more.", More("Driftwind", "cooldown", -0.15f), More("Driftwind", "allyHeal", 0.4f));
            Common("F", 2, "Hard Return", "The stun that ends F covers a {0} wider circle and lasts {1} longer.", More("StolenHour", "arrivalRadius", 0.3f), Add("StolenHour", "arrivalStun", 0.3f));
            Rare("LMB", "Cursed Grains", "The mark left by LMB bursts for {0} more damage, and the bolt is {1} wider.", More("Duskbolt", "markDamage", 0.6f), More("Duskbolt", "projectileRadius", 0.6f));
            Rare("Q", "Ready Shield", "The cooldown of Q is {0} shorter.", More("Stillglass", "cooldown", -0.4f));
            Rare("E", "Desert Storm", "The cooldown of E is {0} shorter, and it covers a {1} wider circle.", More("HourglassFall", "cooldown", -0.35f), More("HourglassFall", "radius", 0.2f));

            champion = "Torvald";
            Common("LMB", 3, "Heavy Hand", "LMB deals {0} more damage.", More("Forgehammer", "damage", 0.2f));
            Common("LMB", 2, "Big Slam", "The empowered LMB deals {0} more damage and stuns for {1} longer.", More("Forgehammer", "slamDamageScale", 0.3f), Add("Forgehammer", "slamStun", 0.25f));
            Common("RMB", 3, "Hard Rim", "RMB deals {0} more damage and knocks enemies {1} farther.", More("HornStrike", "damage", 0.6f), More("HornStrike", "knockbackDistance", 0.2f));
            Common("Q", 3, "Full Weight", "Q deals {0} more damage and stuns for {1} longer against a wall.", More("Stampede", "damage", 0.5f), Add("Stampede", "wallStun", 0.25f));
            Common("E", 2, "Long Chain", "E reaches {0} farther, and its cooldown is {1} shorter.", More("IronHook", "range", 0.15f), More("IronHook", "cooldown", -0.15f));
            Common("R", 2, "Standing Wall", "R stands for {0} longer and is {1} wider.", Add("Oathwall", "lifetime", 2f), More("Oathwall", "width", 0.15f));
            Common("R", 2, "Violent Shove", "Shoving the wall of R deals {0} more damage and stuns for {1} longer.", More("Oathwall", "shoveDamage", 0.8f), Add("Oathwall", "pinStun", 0.3f));
            Common("SPACE", 2, "Strong Arm", "The shield of Space absorbs {0} more damage and recovers {1} faster.", More("OxGuard", "maxStamina", 0.3f), More("OxGuard", "regenPerSecond", 0.3f));
            Common("SPACE", 2, "Spare Ration", "EX Space holds {0} more charge.", Add("OxGuard", "rationCharges", 1f));
            Rare("LMB", "Sweeping Hand", "LMB covers {0} degrees more and reaches {1} farther.", Add("Forgehammer", "arcDegrees", 60f), More("Forgehammer", "range", 0.25f));
            Rare("Q", "Long Charge", "Q reaches {0} farther, and its cooldown is {1} shorter.", More("Stampede", "distance", 0.35f), More("Stampede", "cooldown", -0.3f));
            Rare("SPACE", "Hearty Ration", "EX Space restores a further {0} of maximum health, and its charges return {1} sooner.", Add("OxGuard", "healFraction", 0.1f), More("OxGuard", "rationCooldown", -0.25f));

            void Common(string slot, int stacks, string name, string text, params SiegeChange[] changes) => New(slot, SiegeRarity.Common, stacks, name, text, changes);
            void Rare(string slot, string name, string text, params SiegeChange[] changes) => New(slot, SiegeRarity.Rare, 1, name, text, changes);
            void New(string slot, SiegeRarity rarity, int stacks, string name, string text, SiegeChange[] changes) =>
                list.Add(new SiegeBoon(list.Count, slot, rarity, stacks, 0u, TintOf(slot), name,
                    string.Format(text, System.Array.ConvertAll(changes, c => (object)c.Words)), champion, changes));

            static SiegeChange Add(string ability, string field, float amount) => new SiegeChange(ability, field, amount, false);
            static SiegeChange More(string ability, string field, float share) => new SiegeChange(ability, field, share, true);
        }

        static Color TintOf(string slot)
        {
            switch (slot)
            {
                case "LMB": return Steel;
                case "RMB": return Fire;
                case "Q": return Storm;
                case "E": return Frost;
                case "R": return Earth;
                case "SPACE": return Wind;
                default: return Gold;
            }
        }
    }
}
