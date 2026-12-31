# Siege: known failures to fix

Found on 1 January 2027 in a filtered PlayMode run of commit 138de0e (gates, hordes, events and item shop merged with the five-player and
final-boss work): 460 tests, 421 passed, 39 failed. The same code is on `feature/siege-mode` from 4665add on. The full suite has not
been run on it. Fixing these was put off to the week after 6 January 2027. Delete an entry with the fix, and this file with the last one.

"Seen" is what the run showed. "Likely" is from reading the code and has not been tried.

## 1. May be a problem in play: look at these first

| Test | Seen | Next step |
| --- | --- | --- |
| `SiegeGateBossTests.TwoFinalBosses_LeaveAWayOutOfEveryChannelAndRing_OnTheHardestTier` | A ring warns for 3.06 s; the slowest champion needs 6.76 s to walk from its edge to free ground (line 606) | Find which attack laid the ring. It may be a whole-arena attack, which has clear ground of its own that this test doesn't know. If the way out really is too far, fix the attack, not the test |
| `SiegeGateBossTests.FinalBosses_KillNobodyAtOnce_...` (Breaker, Herald, Tyrant, Gatemaster) | Stops at its first check: the hero has 210 health, the test expects the frailest champion's 175 (line 525) | Until this is mended, **nothing checks that a final boss can't kill from full health in one blow**. Find the frailest champion's health now, and correct it here and in `..._UnderCursesEither` |
| `SiegeBossTests.TheWholeArena_...` (Breaker twice, Herald once) | 2.3 to 6.7 more damage than the attack should do, also on the clear ground (2.27, expected 0) (line 799) | Likely something else hits the hero meanwhile, such as the new basic attacks or a called enemy. Log the source of the extra damage |
| `SiegeBossTests.ANest_IsCrushedByStandingOnIt_AndHatchesOtherwise(False)` | 3 enemies after hatching, 5 expected (line 950) | Find out whether the nest hatches nothing, or two others died or left in the same frame |
| `SiegeRunTests.Champion_CanHurtEnemies_WithoutErrors("Ilyra")` | `MissingReferenceException` in Heartstring | A real bug: `Heartstring.LateUpdate` (line 560) reads `l.Target.transform` after the target is destroyed. Drop or skip such links there |

## 2. Tooltips (17 tests in `TooltipNumberTests`)

| Test | Seen | Next step |
| --- | --- | --- |
| `NoAbilityText_HasANumberWrittenByHand` | Dozens of typed-out numbers in `CharacterSelectView`, mostly the second weapon's abilities and some EX ones: Vesper, Haldren, Vael, Rook, Neth, Torvald, Sahar and more | Give these entries live numbers, like the others. Likely effect in play: those tooltips don't change with ranks and items in Siege |
| `WhatARankImproves_ChangesInTheTooltip` (Vesper, Haldren, Vael, Rook, Torvald, Sahar, Caelith; both cases each) | `NullReferenceException` at line 253 | `a.ability` is null for the typed-out entries. Goes away with live numbers, or skip entries without an ability. Then see whether real differences remain |
| `ChangedNumbers_AreColoured_AndDerivedOnesFollow` | Reads "vs Stormmarked", expects "vs Charged" | The status was renamed; correct the test |
| `OutsideSiege_EveryText_ReadsAsWritten` | `Data/RosterTexts.txt` doesn't list the passives where the test expects them | Write the file anew, in the order the test uses |

## 3. Tests that expect the old rules

| Test | Seen | Next step |
| --- | --- | --- |
| `SiegeGateTests`: `BreakingEveryGate_...`, `BrokenOnTheFirstWave_...`, `EndlessWaves_AfterAnEarlyFinale_...`, `LosingToTheLastBoss_...`, `OnTheHardestTier_...`, `TheFinalBosses_ComeOneByOne_...` | Expect the Tyrant; the run draws one of five final bosses | Set the run's final boss in the test, or accept any of the five |
| `SiegeRunTests.SoloRun_FromTheMenuToVictory_ThenRetry` | The run was played to victory, with the Tempest in the Tyrant's place | The same |
| `SiegeGateTests.WhenAPlayerLeaves_TheGatesGetWeaker_WithTheSameShareLeft` | "The Object you want to instantiate is null" (line 876) | Loads a hero prefab by its old name (Ork Nob); use a current one |
| `SiegeSurvivalFarmingTests`: `AFallAmongTheStragglers_...`, `EverybodyInTheArena_...`, `EveryStraggler_...`; `SiegeArtefactTests.RingOfCommand_...` | "The Object you want to instantiate is null"; found with the horde tuning | `SiegeEventRun` (line 170) loads the same old prefab name; use a current one |
| `SiegeShopTests.FinishedItems_ThatHelpTheHero` | The Deepwell Ring gives 4 energy, 8 expected (line 1313). Fails on 138de0e too | Find out whether something halves the energy or the test's hero is nearly full |
| `SiegeGateRuleTests.Gates_AreToughAsBossesAreForTheParty_...` | 5800, 5200 expected | Three players' boss health is now x2.9 |

## Not tested at all

- The full PlayMode suite on the merged code.
- Frame rate of the larger hordes with the themes' models (`Docs/Siege.md` has rough times with skinned monsters).
- Online, with a host and a joined client.
