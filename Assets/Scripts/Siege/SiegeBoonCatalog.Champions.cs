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

            champion = "Psyker";
            Common("LMB", 3, "Focused Bolt", "LMB deals {0} more damage.", More("WarpBolt", "damage", 0.2f));
            Common("LMB", 2, "Conductive Bolt", "LMB deals a further {0} damage to Charged enemies.", Add("WarpBolt", "chargedBonus", 0.25f));
            Common("RMB", 4, "Forked Lightning", "RMB jumps to {0} more enemy.", Add("ChainLightning", "maxJumps", 1f));
            Common("Q", 3, "Overload", "Q deals {0} more damage.", More("Discharge", "damage", 0.3f));
            Common("E", 2, "Reinforced Barrier", "The barrier of E absorbs {0} more damage.", More("PsychicBarrier", "strength", 0.4f));
            Common("R", 2, "Deep Cripple", "R stuns for {0} longer, and its cooldown is {1} shorter.", Add("Cripple", "stunDuration", 0.3f), More("Cripple", "cooldown", -0.1f));
            Common("SPACE", 2, "Wildfire", "The fire left by Space is {0} wider and deals {1} more damage.", More("WarpStep", "fireRadius", 0.25f), More("WarpStep", "fireDamagePerSecond", 0.3f));
            Common("F", 2, "Long Channel", "F lasts {0} longer.", Add("PsychicBlast", "channelDuration", 1f));
            Rare("RMB", "Unbroken Chain", "RMB keeps {0} more of its damage with each jump and jumps {1} farther.", Add("ChainLightning", "falloff", 0.25f), More("ChainLightning", "jumpRange", 0.4f));
            Rare("Q", "Storm Front", "The cooldown of Q is {0} shorter, and it reaches {1} farther.", More("Discharge", "cooldown", -0.35f), More("Discharge", "range", 0.3f));
            Rare("F", "Wide Beam", "The beam of F is {0} wider and deals {1} more damage.", More("PsychicBlast", "beamRadius", 1f), More("PsychicBlast", "damagePerTick", 0.25f));

            champion = "GreyKnight";
            Common("LMB", 3, "Tempered Bolts", "LMB deals {0} more damage.", More("BasicAttack", "damage", 0.2f));
            Common("RMB", 3, "Searing Beam", "RMB deals {0} more damage.", More("Smite", "damage", 0.3f));
            Common("RMB", 2, "Rapid Beam", "The cooldown of RMB is {0} shorter.", More("Smite", "cooldown", -0.15f));
            Common("Q", 3, "Heavy Sweep", "Q deals {0} more damage.", More("HalberdSweep", "damage", 0.2f));
            Common("Q", 2, "Long Reach", "Q reaches {0} farther.", More("HalberdSweep", "range", 0.15f));
            Common("E", 2, "Wide Arrival", "E strikes a {0} wider circle and deals {1} more damage.", More("TeleportStrike", "burstRadius", 0.25f), More("TeleportStrike", "damage", 0.4f));
            Common("R", 2, "Binding Sigil", "R roots for {0} longer and covers a {1} wider circle.", Add("Consecrate", "rootDuration", 0.4f), More("Consecrate", "radius", 0.15f));
            Common("SPACE", 2, "Strong Riposte", "A successful counter deals {0} more damage, and its teleport reaches {1} farther.", More("InterceptorCounter", "riposteDamage", 0.5f), More("InterceptorCounter", "teleportRange", 0.25f));
            Common("F", 2, "Greater Release", "F deals {0} more damage.", More("Purgatus", "damage", 0.3f));
            Rare("RMB", "Broad Beam", "RMB is {0} wider, and its cooldown is {1} shorter.", More("Smite", "beamRadius", 1.2f), More("Smite", "cooldown", -0.25f));
            Rare("Q", "Decisive Sweep", "After a counter, the empowered Q deals {0} more damage and stays ready for {1} longer.", More("HalberdSweep", "empoweredDamageMultiplier", 0.4f), Add("InterceptorCounter", "empowerDuration", 2f));
            Rare("E", "Rapid Assault", "The cooldown of E is {0} shorter.", More("TeleportStrike", "cooldown", -0.4f));

            champion = "Hospitaller";
            Common("LMB", 3, "Burning Tether", "LMB deals {0} more damage.", More("SanctifiedTether", "tickDamage", 0.2f));
            Common("LMB", 2, "Lasting Tether", "LMB holds for {0} longer, over a {1} greater distance.", Add("SanctifiedTether", "duration", 1f), More("SanctifiedTether", "leashRange", 0.2f));
            Common("RMB", 3, "Fuller Pulse", "RMB heals {0} more.", More("SanctusPulse", "totalHeal", 0.25f));
            Common("RMB", 2, "Wide Pulse", "RMB covers a {0} wider circle.", More("SanctusPulse", "radius", 0.3f));
            Common("Q", 3, "Searing Light", "Q deals {0} more damage.", More("BlindingRadiance", "damage", 0.6f));
            Common("E", 3, "Sharp Talons", "E and EX E deal {0} more damage.", More("DoveStrike", "damage", 0.4f), More("DoveStrike", "exDamage", 0.4f));
            Common("R", 2, "Swift Release", "The cooldown of R is {0} shorter, and it covers a {1} wider circle.", More("Absolution", "cooldown", -0.2f), More("Absolution", "radius", 0.15f));
            Common("SPACE", 2, "Generous Grace", "A successful counter heals {0} more and deals {1} more damage.", More("MartyrsGrace", "heal", 0.3f), More("MartyrsGrace", "smiteDamage", 1f));
            Common("F", 2, "Greater Sacrifice", "The burst that ends F deals {0} more damage.", More("Martyrdom", "burstBaseDamage", 0.4f), More("Martyrdom", "burstPerAbsorbed", 0.4f), More("Martyrdom", "burstMaxDamage", 0.4f));
            Rare("LMB", "Heavy Penance", "Enemies held by EX LMB take a further {0} damage.", Add("SanctifiedTether", "penanceExposed", 0.15f));
            Rare("RMB", "Steady Pulse", "The charges of RMB return {0} sooner.", More("SanctusPulse", "rechargeTime", -0.35f));
            Rare("Q", "Blinding Halo", "Q covers {0} degrees more and reaches {1} farther.", Add("BlindingRadiance", "arc", 130f), More("BlindingRadiance", "range", 0.25f));

            champion = "KhorneBerserker";
            Common("LMB", 3, "Keen Edge", "LMB deals {0} more damage.", More("AxeChop", "damage", 0.2f));
            Common("LMB", 2, "Long Haft", "LMB reaches {0} farther in a {1} wider arc.", More("AxeChop", "range", 0.15f), More("AxeChop", "arcDegrees", 0.2f));
            Common("RMB", 3, "Weighted Throw", "RMB deals {0} more damage.", More("AxeToss", "damage", 0.3f));
            Common("RMB", 2, "Deep Wound", "The bleeding from RMB deals {0} more damage.", More("AxeToss", "bleedDamagePerSecond", 0.5f));
            Common("Q", 3, "Crushing Rush", "Q deals {0} more damage.", More("AxeRush", "damage", 0.35f));
            Common("Q", 3, "Extra Turn", "EX Q strikes {0} more time during its spin.", Add("WhirlingCarnage", "ticks", 1f));
            Common("E", 2, "Crippling Chop", "E slows for {0} longer and deals {1} more damage.", Add("Maim", "maimDuration", 1f), More("Maim", "damage", 0.6f));
            Common("R", 2, "Carrying Voice", "R silences for {0} longer and reaches {1} farther.", Add("KhornesContempt", "silenceDuration", 0.4f), More("KhornesContempt", "range", 0.2f));
            Common("SPACE", 2, "Blood Price", "A successful counter restores a further {0} of maximum health and deals {1} more damage.", Add("BerserkerCounter", "healFraction", 0.05f), More("BerserkerCounter", "retaliationDamage", 0.4f));
            Common("F", 2, "Unstoppable Charge", "F deals {0} more damage along a {1} wider path.", More("BloodForTheBloodGod", "damage", 0.3f), More("BloodForTheBloodGod", "hitRadius", 0.2f));
            Rare("LMB", "Brutal Answer", "After a counter, the empowered LMB deals {0} more damage.", More("AxeChop", "empoweredDamageMultiplier", 0.6f));
            Rare("RMB", "Second Axe", "The cooldown of RMB is {0} shorter, and the axe is {1} wider.", More("AxeToss", "cooldown", -0.4f), More("AxeToss", "projectileRadius", 0.6f));
            Rare("Q", "Wide Whirl", "EX Q reaches {0} farther and deals {1} more damage.", More("WhirlingCarnage", "range", 0.35f), More("WhirlingCarnage", "damagePerTick", 0.35f));

            champion = "Mandrake";
            Common("LMB", 3, "Sharp Finisher", "The finishing strike of LMB deals {0} more damage.", More("GlimmersteelBlade", "finisherDamage", 0.3f));
            Common("LMB", 3, "Venomed Blade", "The finishing strike of LMB adds {0} more poison stack.", Add("GlimmersteelBlade", "finisherPoisonStacks", 1f));
            Common("RMB", 3, "Hungry Flame", "The burning from RMB deals {0} more damage.", More("BalefireBolt", "burnDamagePerSecond", 0.4f));
            Common("RMB", 2, "Lingering Flame", "The burning from RMB lasts {0} longer.", Add("BalefireBolt", "burnDuration", 1.5f));
            Common("Q", 2, "Ambusher", "The bonus damage after Q is {0} higher and lasts {1} longer.", More("ShadowJump", "bonusDamage", 0.6f), Add("ShadowJump", "bonusWindow", 1f));
            Common("E", 2, "Long Veil", "E lasts {0} longer, and its cooldown is {1} shorter.", Add("ShadowVeil", "duration", 1f), More("ShadowVeil", "cooldown", -0.1f));
            Common("R", 3, "Poisoned Strike", "R stuns for {1} longer. From stealth it adds {0} more poison stack.", Add("ShadowRend", "stealthPoisonStacks", 1f), Add("ShadowRend", "stunDuration", 0.2f));
            Common("SPACE", 2, "Vanishing Step", "A successful counter hides you for {0} longer.", Add("UmbralRiposte", "vanishDuration", 0.75f));
            Common("F", 2, "Deep Cross", "Each slash of F deals {0} more damage and adds {1} more poison stack.", More("ShadowCross", "damage", 0.3f), Add("ShadowCross", "poisonStacks", 1f));
            Rare("LMB", "Pure Venom", "Poison from LMB and R deals {0} more damage.", More("GlimmersteelBlade", "poisonDamagePerSecond", 1f), More("ShadowRend", "poisonDamagePerSecond", 1f));
            Rare("RMB", "Great Flame", "The cooldown of RMB is {0} shorter, and the bolt is {1} wider.", More("BalefireBolt", "cooldown", -0.35f), More("BalefireBolt", "boltRadius", 0.8f));
            Rare("R", "Killing Stroke", "R from stealth deals {0} more bonus damage, and its cooldown is {1} shorter.", More("ShadowRend", "stealthBonusDamage", 1f), More("ShadowRend", "cooldown", -0.2f));

            champion = "OrkNob";
            Common("LMB", 3, "Heavy Swing", "LMB deals {0} more damage.", More("BigChoppa", "damage", 0.2f));
            Common("LMB", 2, "Fast Charge", "The charged LMB is ready {0} sooner.", More("BigChoppa", "chargeSeconds", -0.25f));
            Common("RMB", 3, "More Bullets", "RMB fires {0} more bullets in the same time.", Add("KustomShoota", "bullets", 4f));
            Common("Q", 2, "Hard Pull", "Q deals {0} more damage and snares for {1} longer.", More("KlawGrab", "grabDamage", 0.6f), Add("KlawGrab", "snareSeconds", 0.5f));
            Common("E", 3, "Bigger Charges", "E explodes in a {0} wider circle and deals {1} more damage.", More("Stikkbomb", "radius", 0.15f), More("Stikkbomb", "damage", 0.2f));
            Common("E", 2, "Spare Bomb", "EX E throws {0} more bomb.", Add("Stikkbomb", "exCount", 1f));
            Common("R", 2, "Full Tilt", "R lasts {0} longer and deals {1} more damage.", Add("ErWeGo", "duration", 0.4f), More("ErWeGo", "bowlDamage", 0.4f));
            Common("SPACE", 2, "Provoked", "A successful counter gives {0} more energy and snares for {1} longer.", Add("ItMe", "energyGain", 10f), Add("ItMe", "snareSeconds", 0.75f));
            Common("F", 2, "Long Fury", "F lasts {0} longer.", Add("Waaagh", "duration", 2f));
            Rare("LMB", "Overhead Blow", "The charged LMB deals {0} more damage and reaches {1} farther.", More("BigChoppa", "krumpDamage", 0.5f), More("BigChoppa", "krumpRange", 0.3f));
            Rare("RMB", "Bullet Storm", "RMB fires {0} more bullets in the same time, and its cooldown is {1} shorter.", Add("KustomShoota", "bullets", 6f), More("KustomShoota", "cooldown", -0.2f));
            Rare("F", "Boundless Fury", "F adds a further {0} attack speed and {1} movement speed.", Add("Waaagh", "attackSpeedBonus", 0.3f), Add("Waaagh", "moveSpeedBonus", 0.15f));

            champion = "PlagueSurgeon";
            Common("LMB", 3, "Caustic Spit", "LMB and the rot it leaves deal {0} more damage.", More("PlagueSpit", "damage", 0.2f), More("PlagueSpit", "rotDamagePerSecond", 0.2f));
            Common("RMB", 3, "Biting Fly", "RMB damages enemies and heals allies for {0} more.", More("PestilentFly", "enemyDamagePerSecond", 0.3f), More("PestilentFly", "allyHealPerSecond", 0.3f));
            Common("RMB", 2, "Stubborn Fly", "RMB stays on its target for {0} longer.", Add("PestilentFly", "attachDuration", 1.5f));
            Common("Q", 1, "Thick Flask", "Q adds {0} more stack of rot and holds the stacks for {1} longer.", Add("PoxFlask", "stacks", 1f), Add("PoxFlask", "holdSeconds", 1.5f));
            Common("Q", 2, "Wide Flask", "Q covers a {0} wider circle and deals {1} more damage.", More("PoxFlask", "splashRadius", 0.2f), More("PoxFlask", "damage", 0.5f));
            Common("E", 3, "Dense Cloud", "E damages enemies and heals allies for {0} more.", More("PlagueCloud", "damagePerSecond", 0.25f), More("PlagueCloud", "healPerSecond", 0.25f));
            Common("E", 2, "Lingering Cloud", "E lasts {0} longer.", Add("PlagueCloud", "lifetime", 1.5f));
            Common("R", 2, "Violent Burst", "R deals {0} more damage in a {1} wider circle.", More("PestilentBurst", "burstDamage", 0.6f), More("PestilentBurst", "burstRadius", 0.2f));
            Common("SPACE", 2, "Light Wings", "The cooldown of Space is {0} shorter, and it reaches {1} farther.", More("WingedEscape", "cooldown", -0.15f), More("WingedEscape", "range", 0.1f));
            Common("F", 2, "Thick Ward", "The barrier of F absorbs {0} more damage and lasts {1} longer.", More("WardOfPlague", "wardStrength", 0.35f), Add("WardOfPlague", "wardDuration", 2f));
            Rare("RMB", "Restless Fly", "The cooldown of RMB is {0} shorter, and the fly is {1} wider.", More("PestilentFly", "cooldown", -0.35f), More("PestilentFly", "projectileRadius", 0.6f));
            Rare("E", "Great Cloud", "E covers a {0} wider circle, and its cooldown is {1} shorter.", More("PlagueCloud", "radius", 0.4f), More("PlagueCloud", "cooldown", -0.2f));
            Rare("R", "Lasting Panic", "Enemies flee from R for {0} longer, and its cooldown is {1} shorter.", Add("PestilentBurst", "burstPanic", 0.75f), More("PestilentBurst", "cooldown", -0.3f));

            champion = "SanguinaryGuard";
            Common("LMB", 3, "Keen Teeth", "LMB deals {0} more damage.", More("Chainsword", "damage", 0.2f));
            Common("LMB", 2, "Wide Spin", "The spin of LMB deals {0} more damage and reaches {1} farther.", More("Chainsword", "arcDamage", 0.25f), More("Chainsword", "arcRange", 0.15f));
            Common("RMB", 3, "Shared Blood", "RMB heals {0} more, and the barrier it gives you absorbs {1} more damage.", More("BloodTransfusion", "heal", 0.25f), More("BloodTransfusion", "selfShield", 0.4f));
            Common("Q", 3, "Hard Landing", "Q deals {0} more damage in a {1} wider circle.", More("JumpPackDescent", "damage", 0.5f), More("JumpPackDescent", "landingRadius", 0.12f));
            Common("E", 3, "Fuller Chalice", "E heals {0} more, and E and EX E deal {1} more damage.", More("ChaliceOffering", "heal", 0.25f), More("ChaliceOffering", "cutDamage", 0.35f), More("ChaliceOffering", "exDamage", 0.35f));
            Common("E", 2, "Quick Refill", "The charges of E return {0} sooner.", More("ChaliceOffering", "rechargeTime", -0.15f));
            Common("R", 2, "Stunning Rush", "R stuns for {0} longer and deals {1} more damage.", Add("CrimsonRush", "stun", 0.3f), More("CrimsonRush", "damage", 0.4f));
            Common("SPACE", 2, "Practised Parry", "A successful counter gives {0} more energy, and the cooldown of Space is {1} shorter.", Add("SanguineParry", "energyGain", 10f), More("SanguineParry", "cooldown", -0.1f));
            Common("F", 2, "Long Ascent", "The empowered swings after F last {0} longer.", Add("WingsOfTheAngel", "ascendDuration", 2f));
            Rare("LMB", "Draining Spin", "The spin of LMB heals you for a further {0} of its damage.", Add("Chainsword", "arcLifesteal", 0.4f));
            Rare("Q", "Tireless Jump", "The cooldown of Q is {0} shorter.", More("JumpPackDescent", "cooldown", -0.4f));
            Rare("R", "Far Rush", "R reaches {0} farther, and its cooldown is {1} shorter.", More("CrimsonRush", "distance", 0.4f), More("CrimsonRush", "cooldown", -0.3f));

            champion = "SkitariiRanger";
            Common("LMB", 2, "Longer Burst", "LMB fires {0} more round in each burst.", Add("GalvanicShot", "burstCount", 1f));
            Common("LMB", 3, "Dense Rounds", "LMB deals {0} more damage.", More("GalvanicShot", "damage", 0.2f));
            Common("RMB", 3, "High Charge", "RMB deals {0} more damage.", More("TransuranicShot", "maxDamage", 0.25f), More("TransuranicShot", "minDamage", 0.25f));
            Common("RMB", 2, "Fast Capacitor", "RMB takes {0} less time to charge.", More("TransuranicShot", "chargeTime", -0.2f));
            Common("Q", 3, "Sharp Field", "Q deals {0} more damage.", More("ShrapnelField", "fieldDamagePerSecond", 0.3f));
            Common("Q", 2, "Wide Field", "Q covers a {0} wider circle and lasts {1} longer.", More("ShrapnelField", "fieldRadius", 0.15f), Add("ShrapnelField", "fieldDuration", 1f));
            Common("E", 2, "Quick Retreat", "The cooldown of E is {0} shorter, and it reaches {1} farther.", More("Disengage", "cooldown", -0.15f), More("Disengage", "distance", 0.1f));
            Common("R", 2, "Spare Mine", "{0} more mine of R can lie ready, and its cooldown is {1} shorter.", Add("NoosphericSnare", "maxSnares", 1f), More("NoosphericSnare", "cooldown", -0.1f));
            Common("R", 2, "Heavy Mine", "R deals {0} more damage in a {1} wider circle.", More("NoosphericSnare", "damage", 0.4f), More("NoosphericSnare", "blastRadius", 0.2f));
            Common("SPACE", 2, "Strong Return", "The shot a successful counter returns has a further {0} of a full charge.", Add("RangerCounter", "chargeFraction", 0.2f));
            Common("F", 2, "Extra Shot", "F fires {0} more shot.", Add("CullingVolley", "shotCount", 1f));
            Rare("LMB", "Overdriven Rifle", "LMB fires {0} more round in each burst and deals {1} more damage.", Add("GalvanicShot", "burstCount", 1f), More("GalvanicShot", "damage", 0.15f));
            Rare("RMB", "Wide Slug", "RMB is {0} wider, and its cooldown is {1} shorter.", More("TransuranicShot", "shotRadius", 1f), More("TransuranicShot", "cooldown", -0.25f));
            Rare("Q", "Heavy Shrapnel", "Q slows by a further {0}, and its cooldown is {1} shorter.", Add("ShrapnelField", "fieldSlow", 0.2f), More("ShrapnelField", "cooldown", -0.3f));

            champion = "Sorcerer";
            Common("LMB", 3, "Heavy Sand", "LMB deals {0} more damage.", More("SandsOfProspero", "damage", 0.2f));
            Common("LMB", 3, "Searing Mark", "The mark left by LMB bursts for {0} more damage.", More("SandsOfProspero", "markDamage", 0.35f));
            Common("RMB", 3, "Rich Sand", "RMB heals {0} more.", More("MendingSands", "heal", 0.25f));
            Common("RMB", 2, "Quick Sand", "The charges of RMB return {0} sooner, and it covers a {1} wider circle.", More("MendingSands", "rechargeTime", -0.15f), More("MendingSands", "radius", 0.15f));
            Common("Q", 2, "Held Shield", "Q holds for {0} longer, and the rift of EX Q lasts {1} longer.", Add("KineShield", "shieldDuration", 0.4f), Add("KineShield", "riftDuration", 0.75f));
            Common("E", 3, "Crushing Sand", "E deals {0} more damage.", More("SinkingSands", "damage", 0.3f));
            Common("E", 2, "Deep Sand", "E covers a {0} wider circle and snares for {1} longer.", More("SinkingSands", "radius", 0.2f), Add("SinkingSands", "snareSeconds", 0.4f));
            Common("R", 2, "Quick Glass", "The cooldown of R is {0} shorter, and it reaches {1} farther.", More("DustglassTouch", "cooldown", -0.15f), More("DustglassTouch", "range", 0.15f));
            Common("SPACE", 2, "Drifting Dust", "The cooldown of Space is {0} shorter, and it heals allies for {1} more.", More("DustForm", "cooldown", -0.15f), More("DustForm", "allyHeal", 0.4f));
            Common("F", 2, "Hard Return", "The stun that ends F covers a {0} wider circle and lasts {1} longer.", More("WeaverOfFates", "arrivalRadius", 0.3f), Add("WeaverOfFates", "arrivalStun", 0.3f));
            Rare("LMB", "Cursed Grains", "The mark left by LMB bursts for {0} more damage, and the bolt is {1} wider.", More("SandsOfProspero", "markDamage", 0.6f), More("SandsOfProspero", "projectileRadius", 0.6f));
            Rare("Q", "Ready Shield", "The cooldown of Q is {0} shorter.", More("KineShield", "cooldown", -0.4f));
            Rare("E", "Desert Storm", "The cooldown of E is {0} shorter, and it covers a {1} wider circle.", More("SinkingSands", "cooldown", -0.35f), More("SinkingSands", "radius", 0.2f));

            champion = "Bullgryn";
            Common("LMB", 3, "Heavy Hand", "LMB deals {0} more damage.", More("SlabMaul", "damage", 0.2f));
            Common("LMB", 2, "Big Slam", "The empowered LMB deals {0} more damage and stuns for {1} longer.", More("SlabMaul", "slamDamageScale", 0.3f), Add("SlabMaul", "slamStun", 0.25f));
            Common("RMB", 3, "Hard Rim", "RMB deals {0} more damage and knocks enemies {1} farther.", More("ShieldBash", "damage", 0.6f), More("ShieldBash", "knockbackDistance", 0.2f));
            Common("Q", 3, "Full Weight", "Q deals {0} more damage and stuns for {1} longer against a wall.", More("BullCharge", "damage", 0.5f), Add("BullCharge", "wallStun", 0.25f));
            Common("E", 2, "Long Chain", "E reaches {0} farther, and its cooldown is {1} shorter.", More("ChainHaul", "range", 0.15f), More("ChainHaul", "cooldown", -0.15f));
            Common("R", 2, "Standing Wall", "R stands for {0} longer and is {1} wider.", Add("LivingWall", "lifetime", 2f), More("LivingWall", "width", 0.15f));
            Common("R", 2, "Violent Shove", "Shoving the wall of R deals {0} more damage and stuns for {1} longer.", More("LivingWall", "shoveDamage", 0.8f), Add("LivingWall", "pinStun", 0.3f));
            Common("SPACE", 2, "Strong Arm", "The shield of Space absorbs {0} more damage and recovers {1} faster.", More("Brace", "maxStamina", 0.3f), More("Brace", "regenPerSecond", 0.3f));
            Common("SPACE", 2, "Spare Ration", "EX Space holds {0} more charge.", Add("Brace", "rationCharges", 1f));
            Rare("LMB", "Sweeping Hand", "LMB covers {0} degrees more and reaches {1} farther.", Add("SlabMaul", "arcDegrees", 60f), More("SlabMaul", "range", 0.25f));
            Rare("Q", "Long Charge", "Q reaches {0} farther, and its cooldown is {1} shorter.", More("BullCharge", "distance", 0.35f), More("BullCharge", "cooldown", -0.3f));
            Rare("SPACE", "Hearty Ration", "EX Space restores a further {0} of maximum health, and its charges return {1} sooner.", Add("Brace", "healFraction", 0.1f), More("Brace", "rationCooldown", -0.25f));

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
