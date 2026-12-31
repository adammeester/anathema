using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    // For playtests: straight to the final bosses, with what a hero would have by then. In the editor and development builds only
    // (Anathema > Build Playtest), and only alone.
    public partial class SiegeGame
    {
        // This run began with waves nobody fought, so nothing of it is kept: no Sigils, records, unlocks or first win.
        public bool TestRun { get; private set; }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Waves already fought when the last gate falls. The first is about when a team is meant to be ready, the second far too early.
        public const int UsualSkip = SiegeTuning.WaveCount - 1, EarlySkip = 4;
        const float TestSeconds = 300f; // to choose the upgrades, and again to learn and shop: a whole run's worth of both at once
        const float RushShare = 0.75f;  // of Gold Rush's enemies: about what somebody alone gets

        public static bool ShowTestKeys = !Application.isBatchMode; // not in screenshots of anything else

        bool shopped;

        public bool CanSkip => authority && Stage == SiegeStage.Warmup && Wave == 1 && !TestRun && NetPlayer.All.Count == 1;

        // As if `cleared` waves had been fought and the last gate had fallen in the last of them. Artefacts are the one thing
        // missing: they are won in duels.
        public void SkipToFinale(int cleared)
        {
            if (!CanSkip) return;
            TestRun = true;
            Account = null;

            float gold = 0f, xp = 0f;
            void Earn(SiegeEnemyKind kind, bool elite, int wave)
            {
                gold += SiegeRewards.Gold(kind, elite, wave, 1);
                xp += SiegeRewards.Xp(kind, elite, wave, 1);
            }
            void EarnEvent(int wave, float share)
            {
                if (wave > cleared) return;
                float pay = SiegeEventTuning.WavePay(wave) * share;
                gold += pay;
                xp += SiegeEventTuning.XpFor(pay, wave);
            }
            for (int wave = 1; wave <= cleared; wave++)
                foreach (SiegeSpawn s in SiegeTuning.Plan(wave, 1, 1f, new System.Random(wave))) Earn(s.Kind, s.Elite, wave);
            for (int i = 0; i < SiegeMap.Lanes; i++) Earn(SiegeEnemyKind.GateWarden, false, cleared);
            EarnEvent(SiegeEventTuning.SurvivalAfter, SiegeEventTuning.SurvivalPay);
            EarnEvent(SiegeEventTuning.FarmingAfter, SiegeEventTuning.FarmingPay * RushShare);

            foreach (NetPlayer p in NetPlayer.All)
                if (p != null && p.TryGetComponent(out SiegeHero hero))
                {
                    hero.Award(gold, xp);
                    p.Health.HealPermanent(p.Health.Max);
                }

            Wave = cleared;
            FallenMask = (1 << SiegeMap.Lanes) - 1;
            GatesDown = SiegeMap.Lanes;
            BeginFinale(cleared + 1);
            picksEarned = SiegeTuning.BossesBy(cleared) * SiegeTuning.BoonPicks + SiegeMap.Lanes * SiegeGateTuning.WardenPicks;
            ShowGates();
            FinishWave();
            StageEnds = Time.time + TestSeconds;
            SendState();
        }

        // The break before the first of the final bosses is long enough to spend everything. G ends it, as always.
        void TickTestRun()
        {
            if (!TestRun || shopped || Stage != SiegeStage.Warmup) return;
            shopped = true;
            StageEnds = Time.time + TestSeconds;
            SendState();
        }

        sealed class TestKeys : MonoBehaviour
        {
            GUIStyle style;

            void Update()
            {
                if (Current == null) return;
                Current.TickTestRun();
                if (Input.GetKeyDown(KeyCode.F10)) SiegeFigure.Switch();
                if (!Input.GetKeyDown(KeyCode.F5)) return;
                Current.SkipToFinale(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? EarlySkip : UsualSkip);
            }

            void OnGUI()
            {
                if (Current == null || !ShowTestKeys || !Current.TestRun && !Current.CanSkip) return;
                style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft, wordWrap = false };
                style.fontSize = Mathf.RoundToInt(15f * Screen.height / 1080f);
                GUI.Label(new Rect(12f, 8f, Screen.width * 0.6f, style.fontSize * 2f), Current.TestRun
                    ? "Test run: nothing is saved to your account"
                    : $"Test build:  F5  final bosses after wave {UsualSkip}   ·   Shift + F5  after wave {EarlySkip}   ·   F10  the enemies' other drawing (now {SiegeFigure.Drawing})", style);
            }
        }
#endif

        void AddTestKeys()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (authority && !NetGame.IsDedicated) gameObject.AddComponent<TestKeys>();
#endif
        }
    }
}
