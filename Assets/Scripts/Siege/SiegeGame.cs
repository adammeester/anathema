using System;
using System.Collections.Generic;
using Anathema.Arena;
using Anathema.Combat;
using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    // One run, from the first wave to victory or the shrine's fall. Exists on every machine while a run is on. The server's
    // copy (a solo player's own machine is one) decides everything; the others show the state it sends (ReceiveState).
    // It is started and ended by NetGame (NetGame.Siege.cs), which also carries its messages.
    public partial class SiegeGame : MonoBehaviour
    {
        public static SiegeGame Current { get; private set; }

        // --- What the HUD shows (every machine) -------------------------------------------------------------------------

        public SiegeStage Stage { get; private set; } = SiegeStage.Warmup;
        public int Wave { get; private set; } = 1;            // the wave being fought, or about to be
        public float StageEnds { get; private set; }          // on this machine's clock; meaningless during a wave
        public float StageRemaining => Mathf.Max(0f, StageEnds - Time.time);
        public int EnemiesLeft { get; private set; }          // still to come included
        public SiegeShrine Shrine { get; private set; }
        public SiegeShop Shop { get; private set; }
        public SiegeRisk Risk { get; private set; }           // taken on for this wave
        public uint Curses { get; private set; }              // bit per SiegeCurses entry in play
        public SiegeModifiers Modifiers { get; private set; } = SiegeModifiers.None;
        public int BreachMask { get; private set; }           // which gates this wave comes through
        public bool Finished => Stage == SiegeStage.Won || Stage == SiegeStage.Lost;

        public readonly List<SiegeRisk> VoteOptions = new List<SiegeRisk>();
        public readonly Dictionary<ulong, int> Votes = new Dictionary<ulong, int>(); // client -> option index
        public int MyVote => Votes.TryGetValue(NetGame.Instance.LocalClientId, out int v) ? v : -1;

        public readonly HashSet<ulong> Ready = new HashSet<ulong>(); // clients done with the break before this wave
        public bool MyReady => Ready.Contains(NetGame.Instance.LocalClientId);

        public int[] MyOffers { get; private set; } = Array.Empty<int>(); // boon ids to choose from; empty once chosen
        public int MyPicksLeft { get; private set; }
        public int MyPicksTotal { get; private set; } // with those already made since the wave ended
        public int PlayersChoosing { get; private set; }      // still to choose an upgrade

        bool riskDone; // the ground was held, or the hunted elite has fallen
        public bool HoldActive => Risk == SiegeRisk.HoldGround && Stage == SiegeStage.Wave && !riskDone;
        public bool HuntActive => Risk == SiegeRisk.EliteHunt && Stage == SiegeStage.Wave && !riskDone;
        public Vector3 HoldPoint { get; private set; }
        public float HoldProgress { get; private set; }       // 0 to 1

        // What a kill pays for every relic taken so far.
        public float RewardScale => 1f + SiegeTuning.RelicBonus * RelicCurses;
        // The gold each player gets for this wave's hunted elite.
        public int Bounty => Mathf.RoundToInt(SiegeTuning.BountyOf(Wave, NetPlayer.All.Count) * RewardScale);

        readonly Dictionary<ulong, float> returnsAt = new Dictionary<ulong, float>(); // fallen players: when they come back

        public float ReturnIn(ulong clientId) => returnsAt.TryGetValue(clientId, out float t) ? Mathf.Max(0f, t - Time.time) : 0f;

        // The one leading this wave, which a gate warden never does.
        public SiegeEnemy Boss
        {
            get
            {
                foreach (SiegeEnemy e in SiegeEnemy.All)
                    if (e != null && e.LeadsWave && !e.Health.IsDead) return e;
                return null;
            }
        }

        // A card or a vote is waiting on this player: the cursor shows and abilities hold still.
        public bool Choosing => (Stage == SiegeStage.Boons && MyOffers.Length > 0) || ((Stage == SiegeStage.Vote || Stage == SiegeStage.GoOn) && MyVote < 0) || ChoosingPrize;

        // Bosses that have fallen in this run. While upgrades are chosen, or whether to go on, the wave they follow is over but
        // still counts as the current one.
        public int BossesDown => BossesBy(Stage == SiegeStage.Boons || Stage == SiegeStage.GoOn ? Wave : WavesCleared);

        public SiegeRunResult Result => new SiegeRunResult
        {
            Won = Won,
            WavesCleared = WavesCleared,
            BossesKilled = BossesDown,
            GatesDown = GatesDown,
            Curses = RelicCurses,
            Players = NetPlayer.All.Count,
            Deaths = MyDeaths,
            Champion = NetPlayer.Local != null && NetPlayer.Local.Upgrades != null ? NetPlayer.Local.Upgrades.Character : "",
            ShrineShare = Shrine != null ? Shrine.Normalized : 0f,
            Tier = Tier,
        };
        public int MyDeaths { get; private set; }
        public int Tier { get; private set; }                 // SiegeDifficulty: how hard this run is

        // Gold a hero has earned over the whole run, whatever they have spent of it.
        readonly Dictionary<SiegeHero, int> earned = new Dictionary<SiegeHero, int>();
        public int GoldEarned(SiegeHero hero) => hero != null && earned.TryGetValue(hero, out int gold) ? gold : 0;
        void CountGold(SiegeHero hero, int gold, int xp) => earned[hero] = GoldEarned(hero) + gold;

        public SiegeFallen Fallen { get; private set; }       // the bodies of enemies killed a moment ago
        public SiegeAccountRun Account { get; private set; }  // what this run has paid the player here; none on a dedicated server
        public IReadOnlyList<string> NewUnlocks { get; private set; } = Array.Empty<string>(); // set when the run ends

        public static event Action<string, string> Announced; // (title, line under it)
        public static event Action<SiegeStage> StageChanged;

        // --- Server state -------------------------------------------------------------------------------------------------

        bool authority;
        readonly System.Random random = new System.Random();
        readonly List<SiegeSpawn> queue = new List<SiegeSpawn>();
        readonly Dictionary<ulong, uint> unlocks = new Dictionary<ulong, uint>();
        readonly Dictionary<ulong, int[]> offers = new Dictionary<ulong, int[]>();
        readonly Dictionary<ulong, int> picksLeft = new Dictionary<ulong, int>();
        int picksEarned; // by the bosses that fell this wave, for each player
        float nextSpawn, spawnGap, nextState, nextSnapshot;
        int nextEnemy = 1, nextHazard = 1, nextOrb = 100000, nextBreach;

        public float EnemyDamageScale => SiegeTuning.DamageGrowth(StrengthWave) * GateScale * Modifiers.EnemyDamage;

        // --- Start and end ------------------------------------------------------------------------------------------------

        bool fogWas;
        readonly List<GameObject> switchedOff = new List<GameObject>();
        readonly List<Renderer> gates = new List<Renderer>();

        public static SiegeGame Begin(bool authority, int tier = 0)
        {
            if (Current != null) DestroyImmediate(Current.gameObject);
            var go = new GameObject("Siege");
            var game = go.AddComponent<SiegeGame>();
            game.authority = authority;
            game.Tier = SiegeDifficulty.Clamp(tier);
            Current = game;
            game.Setup();
            return game;
        }

        public static void End()
        {
            if (Current != null) DestroyImmediate(Current.gameObject);
            Current = null;
        }

        void Setup()
        {
            // The arena's own clock (closing gas, the centre orb) belongs to the versus modes, and the enemy must be seen
            // coming from every side.
            foreach (GasZone gas in FindObjectsByType<GasZone>()) SwitchOff(gas.gameObject);
            foreach (OrbSpawner orbs in FindObjectsByType<OrbSpawner>()) SwitchOff(orbs.gameObject);
            HealingOrb.ClearAll();
            HealingOrb.AmountIsShare = true;
            ChargeOrb.Despawn();
            fogWas = FogOfWar.Enabled;
            FogOfWar.Enabled = false;
            for (int layer = 0; layer < 32; layer++) Physics.IgnoreLayerCollision(SiegeEnemy.Layer, layer, true);

            // The scene did this as it loaded. Once more, should its rules have come later than it did.
            SiegeLanes map = FindAnyObjectByType<SiegeLanes>();
            if (map != null) map.Show();
            Shrine = SiegeShrine.Build(SiegeMap.Shrine, SiegeTuning.ShrineHealth);
            Shrine.transform.SetParent(transform, true);
            Shop = SiegeShop.Build(SiegeMap.Shop);
            Shop.transform.SetParent(transform, true);
            for (int i = 0; i < SiegeMap.Lanes; i++) BuildGate(i);
            BuildGates();
            SiegeArenas.Build(transform);
            Fallen = new SiegeFallen(transform);

            SiegeHero.Gained += CountGold;
            foreach (NetPlayer p in NetPlayer.All)
            {
                if (p == null) continue;
                foreach (SiegeHero old in p.GetComponents<SiegeHero>()) DestroyImmediate(old);
                foreach (SiegeBoons old in p.GetComponents<SiegeBoons>()) DestroyImmediate(old);
                p.gameObject.AddComponent<SiegeBoons>();
                SiegeHero hero = p.gameObject.AddComponent<SiegeHero>();
                NetPlayer owner = p;
                if (authority) p.Health.DamageScale = source => PlayerTakes(owner, hero, source);
            }

            if (!NetGame.IsDedicated) Account = new SiegeAccountRun();
            EnterStage(SiegeStage.Warmup, SiegeTuning.FirstBreakSeconds);
            BreachMask = SiegeTuning.OpenGates(Wave);
            NetGame.Instance.SiegeSendUnlocks(SiegeProfile.Unlocks);
            AddTestKeys();
            if (authority)
            {
                TakeStartingCurses();
                SendState();
            }
        }

        void SwitchOff(GameObject go)
        {
            if (!go.activeSelf) return;
            go.SetActive(false);
            switchedOff.Add(go);
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            SiegeHero.Gained -= CountGold;
            HealingOrb.AmountIsShare = false;
            SiegeHazard.ClearAll();
            foreach (SiegeEnemy e in SiegeEnemy.All.ToArray())
                if (e != null) Destroy(e.gameObject);
            foreach (NetPlayer p in NetPlayer.All)
            {
                if (p == null) continue;
                p.Health.DamageScale = null;
                if (authority) p.ServerSetTeam(SiegeTuning.PlayerTeam); // the run can end in the middle of a duel
                foreach (SiegeHero hero in p.GetComponents<SiegeHero>()) Destroy(hero);
                foreach (SiegeBoons b in p.GetComponents<SiegeBoons>()) Destroy(b);
            }
            foreach (GameObject go in switchedOff)
                if (go != null) go.SetActive(true);
            FogOfWar.Enabled = fogWas;
            for (int layer = 0; layer < 32; layer++) Physics.IgnoreLayerCollision(SiegeEnemy.Layer, layer, false);
        }

        static Mesh gateGlow;
        static Material gateMaterial;

        // Glows while the wave being fought (or about to start) comes through it: a curtain of light in the doorway, and more of
        // it spilling down the lane, since the camera sees the floor better than the doorway. In the red of danger rather than
        // the lane's own colour, which its fires show at all times. The gate itself is part of the scene.
        void BuildGate(int lane)
        {
            if (gateGlow == null)
            {
                const float Half = SiegeMap.LaneWidth * 0.5f - 0.3f, Spill = 8f, Height = 3.4f, Floor = 0.1f; // under marked attacks
                gateGlow = new Mesh
                {
                    name = "Siege Gate Glow",
                    vertices = new[]
                    {
                        new Vector3(-Half, Floor, 0f), new Vector3(Half, Floor, 0f), new Vector3(-Half, Floor, Spill), new Vector3(Half, Floor, Spill),
                        new Vector3(-Half, Floor, 0f), new Vector3(Half, Floor, 0f), new Vector3(-Half, Height, 0f), new Vector3(Half, Height, 0f),
                    },
                    colors = new[]
                    {
                        new Color(1f, 1f, 1f, 0.5f), new Color(1f, 1f, 1f, 0.5f), new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, 0f),
                        new Color(1f, 1f, 1f, 0.9f), new Color(1f, 1f, 1f, 0.9f), new Color(1f, 1f, 1f, 0.25f), new Color(1f, 1f, 1f, 0.25f),
                    },
                    triangles = new[] { 0, 2, 1, 1, 2, 3, 4, 6, 5, 5, 6, 7 },
                };
                gateGlow.RecalculateBounds();
                gateMaterial = VisualUtil.UnlitMaterial(new Color(1f, 0.25f, 0.1f), 2990);
            }
            var go = new GameObject("Gate " + lane);
            go.transform.SetParent(transform, false);
            Vector3 facing = SiegeMap.GateFacing(lane);
            go.transform.SetPositionAndRotation(SiegeMap.Path(lane)[SiegeMap.Path(lane).Count - 1] + facing * 0.1f, Quaternion.LookRotation(facing));
            go.AddComponent<MeshFilter>().sharedMesh = gateGlow;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = gateMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            gates.Add(r);
        }

        void EnterStage(SiegeStage stage, float seconds)
        {
            Stage = stage;
            StageEnds = Time.time + seconds;
            if (authority) Ready.Clear();
            // A client may hear of its first cards before it hears of the stage they belong to, so entering that clears nothing.
            if (stage != SiegeStage.Boons)
            {
                MyOffers = Array.Empty<int>();
                MyPicksLeft = 0;
            }
            if (stage == SiegeStage.Wave) NoteEndlessWave();
            StageChanged?.Invoke(stage);
            Account?.Settle(this);
        }

        // --- The run (server) -----------------------------------------------------------------------------------------------

        void Update()
        {
            for (int i = 0; i < gates.Count; i++)
            {
                bool open = (BreachMask & (1 << i)) != 0 && (Stage == SiegeStage.Warmup || Stage == SiegeStage.Wave);
                gates[i].enabled = open;
            }
            ShowGates();
            Fallen?.Advance(Time.deltaTime); // none in a test that makes only the object
            // The session goes a frame before the scene the run is in: there is nobody left to play it for, or to tell.
            if (!authority || Finished || NetGame.Instance == null) return;

            ReturnFallen();
            switch (Stage)
            {
                case SiegeStage.Warmup:
                    if (Time.time >= StageEnds || EveryoneReady()) StartWave();
                    break;
                case SiegeStage.Wave:
                    TickSpawns();
                    TickHold();
                    EnemiesLeft = queue.Count + AliveEnemies();
                    if (EnemiesLeft == 0) FinishWave();
                    TickGates();
                    break;
                case SiegeStage.Boons:
                    if (Time.time >= StageEnds) PickForTheSlow();
                    if (PlayersChoosing == 0) NextWave();
                    break;
                case SiegeStage.Vote:
                    if (Time.time >= StageEnds || Votes.Count >= NetPlayer.All.Count) SettleVote();
                    break;
                case SiegeStage.GoOn:
                    if (Time.time >= StageEnds || Votes.Count >= NetPlayer.All.Count) SettleGoOn();
                    break;
                case SiegeStage.Event:
                    TickEvent();
                    break;
            }

            if (Time.time >= nextState) SendState();
            if (Time.time >= nextSnapshot && SiegeEnemy.All.Count > 0)
            {
                nextSnapshot = Time.time + 1f / 15f;
                NetGame.Instance.SiegeSendSnapshot();
            }
        }

        static int AliveEnemies()
        {
            int n = 0;
            foreach (SiegeEnemy e in SiegeEnemy.All)
                if (e != null && !e.Health.IsDead) n++;
            return n;
        }

        void StartWave()
        {
            queue.Clear();
            queue.AddRange(InFinale ? SiegeGateTuning.FinalePlan(FinaleFrom, Wave, Tier) : SiegeTuning.Plan(Wave, NetPlayer.All.Count, Modifiers.EnemyCount, random));
            if (!InFinale) SiegeDifficulty.Apply(Tier, Wave, queue);
            CastFinalBoss(queue);
            FitGates();
            vanguard = 0;
            if (Risk == SiegeRisk.EliteHunt)
                queue.Insert(Mathf.Min(3, queue.Count), new SiegeSpawn { Kind = SiegeEnemyKind.Brute, Elite = true });
            if (Risk == SiegeRisk.HoldGround)
            {
                HoldPoint = SiegeMap.HoldPoint(random, BreachMask);
                HoldProgress = 0f;
            }
            riskDone = false;
            nextSpawn = Time.time;
            spawnGap = InFinale ? SiegeGateTuning.FinaleGap : SiegeTuning.SpawnInterval(Wave, queue.Count) * SiegeDifficulty.ArrivalTime(Tier);
            EnemiesLeft = queue.Count;
            EnterStage(SiegeStage.Wave, 0f);
            foreach (NetPlayer p in NetPlayer.All)
                if (p != null && p.TryGetComponent(out SiegeBoons boons)) boons.WaveStarted();
            Announce(WaveTitle(), WaveLine() ?? RiskLine(Risk));
            SendState();
        }

        string RiskLine(SiegeRisk risk)
        {
            switch (risk)
            {
                case SiegeRisk.EliteHunt: return $"A hunted elite joins the attack: {Bounty} gold for each player when it falls";
                case SiegeRisk.HoldGround: return "Hold the marked ground";
                default: return "";
            }
        }

        // Server: brings an enemy into play with `share` of its usual health. Bosses use this for their reinforcements too.
        public SiegeEnemy SpawnEnemy(SiegeEnemyKind kind, bool elite, Vector3 at, float share = 1f)
        {
            if (!authority) return null;
            float health = HealthNow(kind) * Modifiers.EnemyHealth * (elite ? SiegeTuning.EliteHealthScale(NetPlayer.All.Count) : 1f) * share;
            int id = nextEnemy++;
            NetGame.Instance.SiegeSendSpawn(new SiegeSnapshot.Arrival { Id = id, Kind = kind, Elite = elite, Theme = Theme, Position = at, Health = health });
            SiegeEnemy enemy = SiegeEnemy.Create(id, kind, elite, at, health, true, Theme);
            if (kind == SiegeEnemyKind.GateWarden) enemy.StrengthWave = SiegeGateTuning.WardenStrength(GatesDown, Wave);
            return enemy;
        }

        // `killer`: whoever dealt the killing blow; null for an enemy that fell with its boss.
        public void ServerEnemyDied(SiegeEnemy enemy, GameObject killer)
        {
            if (Stage == SiegeStage.Event)
            {
                EventEnemyDied(enemy, killer);
                return;
            }
            NetGame.Instance.SiegeSendDeath(enemy.Id, killer != null && killer.TryGetComponent(out NetPlayer player) ? player.OwnerClientId : Nobody);
            bool hunted = enemy.Elite && HuntActive && enemy.Id != vanguard;
            SiegeRewards.Pay(enemy, Wave, RewardScale, hunted ? Bounty : 0);
            RemoveEnemy(enemy, true);
            if (enemy.Elite || enemy.IsBoss) DropOrbs(enemy.transform.position, enemy.LeadsWave ? SiegeTuning.BossOrbs : SiegeTuning.EliteOrbs);
            if (hunted)
            {
                riskDone = true;
                Announce("BOUNTY CLAIMED", $"Each player gains {Bounty} gold");
                SendState();
            }
            if (!enemy.IsBoss || WardenFell(enemy)) return;
            picksEarned += SiegeTuning.BoonPicks;
            if (BossesToCome) return;
            // The attack breaks with its leader. A gate warden isn't part of it, and still has to be fought.
            queue.Clear();
            foreach (SiegeEnemy e in SiegeEnemy.All.ToArray())
                if (e != null && e != enemy && e.Kind != SiegeEnemyKind.GateWarden && !e.Health.IsDead) e.Health.TakeDamage(100000f, null, true);
        }

        // On every machine. `fell`: it was killed, or fell with its boss, and leaves a body that shows it; not for one that was called off.
        void RemoveEnemy(SiegeEnemy enemy, bool fell)
        {
            SiegeFx.PlayDeath(enemy);
            if (fell) Fallen?.Add(enemy);
            SiegeEnemy.All.Remove(enemy);
            Destroy(enemy.gameObject);
        }

        void DropOrbs(Vector3 at, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2f / count;
                Vector3 way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), point = at;
                // Closer to the body where a wall or scenery is in the way: nobody could pick it up in there.
                for (float far = 1.2f; far > 0.1f; far -= 0.4f)
                {
                    Vector3 spot = at + way * far;
                    if (!SiegeMap.Inside(spot, 0.5f) || Physics.CheckSphere(spot + Vector3.up, 0.5f, ~(1 << SiegeEnemy.Layer), QueryTriggerInteraction.Ignore)) continue;
                    point = spot;
                    break;
                }
                point.y = 0.1f;
                int id = nextOrb++;
                HealingOrb.Spawn(id, point, OrbKind.Health, SiegeTuning.OrbHeal);
                NetGame.Instance.BroadcastOrbSpawn(id, point, OrbKind.Health, SiegeTuning.OrbHeal);
            }
        }

        void TickHold()
        {
            if (!HoldActive) return;
            foreach (NetPlayer p in NetPlayer.All)
            {
                if (p == null || p.Health.IsDead) continue;
                Vector3 off = p.transform.position - HoldPoint;
                off.y = 0f;
                if (off.magnitude > SiegeTuning.HoldRadius) continue;
                HoldProgress = Mathf.Min(1f, HoldProgress + Time.deltaTime / SiegeTuning.HoldSeconds);
                break;
            }
            if (HoldProgress < 1f) return;
            riskDone = true;
            Shrine.Set(Shrine.Current + Shrine.Max * SiegeTuning.HoldReward);
            Announce("GROUND HELD", "The shrine is mended");
            SendState();
        }

        public void DamageShrine(float amount, bool fromBoss = false)
        {
            if (!authority || Finished || Stage != SiegeStage.Wave || amount <= 0f) return;
            Shrine.Set(Shrine.Current - amount * SiegeTuning.ShrineDamageScale(StrengthWave, fromBoss) * (InFinale && fromBoss ? SiegeGateTuning.FinaleShrine : 1f) * Modifiers.ShrineDamage
                * SiegePassives.ShrineScale(Shrine.transform.position) * (1f - SiegeTrinkets.ShrineGuard(Shrine.transform.position)));
            if (Shrine.Current <= 0f) Finish(Victory);
        }

        void FinishWave()
        {
            if (HoldActive)
            {
                riskDone = true;
                Announce("GROUND LOST", "The shrine is weakened");
                // Never the killing blow: a wave survived is survived.
                Shrine.Set(Mathf.Max(1f, Shrine.Current - Shrine.Max * SiegeTuning.HoldPenalty));
            }
            // The fallen are not brought back by it: they return when their own time is up.
            foreach (NetPlayer p in NetPlayer.All)
                if (p != null && !p.Health.IsDead) p.Health.HealPermanent(p.Health.Max * SiegeTuning.WaveHeal * Modifiers.WaveHeal);
            if (!Victory && Wave == WonAt)
            {
                WinRun();
                return;
            }

            Risk = SiegeRisk.Steady;
            Announce(ClearedTitle(), ClearedLine());
            if (picksEarned > 0) OfferUpgrades();
            else NextWave();
        }

        // --- Upgrades -------------------------------------------------------------------------------------------------------

        // Every player gets what the bosses were worth, whoever landed the blow and whether or not they are standing.
        void OfferUpgrades()
        {
            int picks = picksEarned;
            picksEarned = 0;
            EnterStage(SiegeStage.Boons, SiegeTuning.BoonTime(picks));
            offers.Clear();
            picksLeft.Clear();
            foreach (NetPlayer p in NetPlayer.All)
            {
                if (p == null) continue;
                picksLeft[p.OwnerClientId] = picks;
                Offer(p);
            }
            CountChoosing();
            SendState();
        }

        void Offer(NetPlayer p)
        {
            ulong id = p.OwnerClientId;
            bool rare = SiegeTuning.RareChoice(picksLeft[id]);
            int[] cards = SiegeBoonCatalog.Roll(p.GetComponent<SiegeBoons>(), SiegeTuning.BoonChoices, unlocks.TryGetValue(id, out uint mask) ? mask : 0u, rare, random);
            if (cards.Length == 0) picksLeft[id] = 0;
            offers[id] = cards;
            NetGame.Instance.SiegeSendOffer(id, cards, picksLeft[id]);
        }

        // Any machine: this player takes the card at `index`.
        public void ChooseBoon(int index)
        {
            if (Stage != SiegeStage.Boons || index < 0 || index >= MyOffers.Length) return;
            int boon = MyOffers[index];
            MyOffers = Array.Empty<int>(); // answered: another offer, if any, comes from the server
            MyPicksLeft--;
            NetGame.Instance.SiegeSendPick(boon);
        }

        public void ReceiveOffer(int[] cards, int left)
        {
            MyOffers = cards;
            if (left > MyPicksLeft) MyPicksTotal = left; // the first of a new round of picks
            MyPicksLeft = left;
        }

        public void ServerPick(ulong client, int boon)
        {
            if (!authority || Stage != SiegeStage.Boons) return;
            if (!offers.TryGetValue(client, out int[] cards) || Array.IndexOf(cards, boon) < 0 || picksLeft[client] <= 0) return;
            NetPlayer player = PlayerOf(client);
            if (player == null) return;
            picksLeft[client]--;
            offers[client] = Array.Empty<int>();
            TakeBoon(client, boon);
            NetGame.Instance.SiegeSendTake(client, boon);
            if (picksLeft[client] > 0) Offer(player);
            CountChoosing();
            SendState();
        }

        public void TakeBoon(ulong client, int boon)
        {
            NetPlayer player = PlayerOf(client);
            if (player != null && player.TryGetComponent(out SiegeBoons boons)) boons.Take(boon);
        }

        void CountChoosing()
        {
            int n = 0;
            foreach (NetPlayer p in NetPlayer.All)
                if (p != null && picksLeft.TryGetValue(p.OwnerClientId, out int left) && left > 0) n++;
            PlayersChoosing = n;
        }

        // Time is up: anyone still looking at their cards is given one of them.
        void PickForTheSlow()
        {
            foreach (NetPlayer p in NetPlayer.All.ToArray())
                while (p != null && picksLeft.TryGetValue(p.OwnerClientId, out int left) && left > 0
                       && offers.TryGetValue(p.OwnerClientId, out int[] cards) && cards.Length > 0)
                    ServerPick(p.OwnerClientId, cards[random.Next(cards.Length)]);
            foreach (ulong id in new List<ulong>(picksLeft.Keys)) picksLeft[id] = 0;
            PlayersChoosing = 0;
        }

        // On to the next wave, by way of a special event when it is time for one.
        void NextWave()
        {
            Wave++;
            RebuildGates();
            if (!BeginEvent()) ToNextWave();
        }

        // Its risk is voted on first, then comes the break.
        void ToNextWave()
        {
            BreachMask = GatesFor(Wave);
            Votes.Clear();
            VoteOptions.Clear();
            if (InFinale || SiegeTuning.IsBossWave(Wave))
            {
                EnterStage(SiegeStage.Warmup, BreakBefore(Wave)); // a boss is risk enough
            }
            else
            {
                // Playing it safe is always there; two of the three gambles join it.
                var gambles = new List<SiegeRisk> { SiegeRisk.EliteHunt, SiegeRisk.HoldGround };
                if (SiegeCurses.Roll(Curses, AllUnlocks(), new System.Random(0)) >= 0) gambles.Add(SiegeRisk.Relic);
                bool duel = OffersDuel(); // in the place of one of them
                while (gambles.Count > (duel ? 1 : 2)) gambles.RemoveAt(random.Next(gambles.Count));
                VoteOptions.Add(SiegeRisk.Steady);
                VoteOptions.AddRange(gambles);
                if (duel) VoteOptions.Add(SiegeRisk.Duel);
                EnterStage(SiegeStage.Vote, SiegeTuning.VoteSeconds);
            }
            SendState();
        }

        uint AllUnlocks()
        {
            uint all = 0;
            foreach (uint mask in unlocks.Values) all |= mask;
            return all;
        }

        // --- Votes ------------------------------------------------------------------------------------------------------------

        public void CastVote(int option)
        {
            if (Stage != SiegeStage.Vote || option < 0 || option >= VoteOptions.Count) return;
            Votes[NetGame.Instance.LocalClientId] = option;
            NetGame.Instance.SiegeSendVote(option);
        }

        public void ServerVote(ulong client, int option)
        {
            if (!authority || Stage != SiegeStage.Vote || option < 0 || option >= VoteOptions.Count || PlayerOf(client) == null) return;
            Votes[client] = option;
            SendState();
        }

        // The most votes wins; a tie is settled by chance, and silence means playing it safe.
        void SettleVote()
        {
            var tally = new int[VoteOptions.Count];
            foreach (int v in Votes.Values) tally[v]++;
            int best = 0;
            foreach (int n in tally) best = Mathf.Max(best, n);
            var leaders = new List<SiegeRisk>();
            if (best > 0)
                for (int i = 0; i < tally.Length; i++)
                    if (tally[i] == best) leaders.Add(VoteOptions[i]);
            Risk = leaders.Count > 0 ? leaders[random.Next(leaders.Count)] : SiegeRisk.Steady;

            if (Risk == SiegeRisk.Relic)
            {
                int curse = SiegeCurses.Roll(Curses, AllUnlocks(), random);
                if (curse >= 0)
                {
                    SetCurses(Curses | 1u << curse);
                    Announce(SiegeCurses.Name(curse).ToUpperInvariant(), SiegeCurses.Description(curse));
                }
            }
            if (Risk == SiegeRisk.Duel)
            {
                Risk = SiegeRisk.Steady; // the wave itself stays as it is
                HoldEvent(SiegeEventTuning.DuelKind(DuelsHeld, NetPlayer.All.Count));
                return;
            }
            StartBreak();
        }

        void StartBreak()
        {
            EnterStage(SiegeStage.Warmup, SiegeDifficulty.BreakSeconds(Tier));
            SendState();
        }

        void SetCurses(uint mask)
        {
            Curses = mask;
            Modifiers = SiegeCurses.Modifiers(mask);
        }

        // --- The break ----------------------------------------------------------------------------------------------------------

        // Any machine: this player is done with the break, or has changed their mind. Shown once the server has heard it.
        public void ToggleReady()
        {
            if (Stage == SiegeStage.Warmup) NetGame.Instance.SiegeSendReady(!MyReady);
        }

        public void ServerReady(ulong client, bool ready)
        {
            if (!authority || Stage != SiegeStage.Warmup || PlayerOf(client) == null) return;
            if (ready ? Ready.Add(client) : Ready.Remove(client)) SendState();
        }

        // Nobody waits for the fallen, but somebody has to be standing.
        bool EveryoneReady()
        {
            bool any = false;
            foreach (NetPlayer p in NetPlayer.All)
            {
                if (p == null || p.Health.IsDead) continue;
                if (!Ready.Contains(p.OwnerClientId)) return false;
                any = true;
            }
            return any;
        }

        // --- Fallen players -----------------------------------------------------------------------------------------------------

        // Falling never ends the run: the shrine just stands with one defender fewer until they return.
        public void ServerPlayerDied(NetPlayer player)
        {
            if (!authority || Finished || EventPlayerDied(player)) return;
            returnsAt[player.OwnerClientId] = Time.time + SiegeTuning.RespawnSeconds * Modifiers.RespawnDelay;
            if (player == NetPlayer.Local) MyDeaths++;
            SendState();
        }

        void ReturnFallen()
        {
            foreach (NetPlayer p in NetPlayer.All)
                if (p != null && p.Health.IsDead && returnsAt.TryGetValue(p.OwnerClientId, out float at) && Time.time >= at) Return(p);
        }

        // Back at their place round the shrine at full health. Level, gold, equipment and upgrades are untouched: they are
        // components of their own on the player's object (SiegeHero, SiegeBoons).
        void Return(NetPlayer p)
        {
            returnsAt.Remove(p.OwnerClientId);
            p.ServerDead = false;
            p.ServerResetForRound();
            if (p.IsOwner) p.ResetForRematch();
            else NetGame.Instance.SiegeSendReturn(p.OwnerClientId);
            SendState();
        }

        public void PlayerLeft(ulong client)
        {
            returnsAt.Remove(client);
            Votes.Remove(client);
            Ready.Remove(client);
            offers.Remove(client);
            picksLeft.Remove(client);
            CountChoosing();
            if (authority) EventPlayerLeft(client);
        }

        public void ServerUnlocks(ulong client, uint mask) => unlocks[client] = mask;

        // --- Gold, levels and the shop ------------------------------------------------------------------------------------------

        static SiegeHero HeroOf(ulong client)
        {
            NetPlayer player = PlayerOf(client);
            return player != null ? SiegeHero.Of(player.gameObject) : null;
        }

        // Other machines: what the server says this player has.
        public void ReceiveHero(ulong client, int xp, int gold, int[] items, int ranks, int attributes)
        {
            SiegeHero hero = HeroOf(client);
            if (hero != null) hero.Receive(xp, gold, items, ranks, attributes);
        }

        // An ability point spent (SiegeRanks.Request).
        public void ServerLearn(ulong client, int request)
        {
            SiegeHero hero = HeroOf(client);
            if (authority && !Finished && hero != null) hero.ServerLearn(request);
        }

        public void ServerBuy(ulong client, int item)
        {
            SiegeHero hero = HeroOf(client);
            if (authority && !Finished && hero != null) Shop.ServerBuy(hero, item);
        }

        public void ServerSell(ulong client, int place)
        {
            SiegeHero hero = HeroOf(client);
            if (authority && !Finished && hero != null) Shop.ServerSell(hero, place);
        }

        public void ServerMove(ulong client, int from, int to)
        {
            SiegeHero hero = HeroOf(client);
            if (authority && !Finished && hero != null) SiegeShop.ServerMove(hero, from, to);
        }

        static NetPlayer PlayerOf(ulong client)
        {
            foreach (NetPlayer p in NetPlayer.All)
                if (p != null && p.OwnerClientId == client) return p;
            return null;
        }

        // --- The end ------------------------------------------------------------------------------------------------------------

        // `won`: the last boss has fallen, whatever became of the shrine since.
        void Finish(bool won)
        {
            if (Finished) return;
            EnterStage(won ? SiegeStage.Won : SiegeStage.Lost, 0f);
            queue.Clear();
            SiegeHazard.ClearAll();
            RecordRun();
            SendState();
            NetGame.Instance.SiegeOver(won);
        }

        // --- Attacks and effects ------------------------------------------------------------------------------------------------

        // Server: marks ground that strikes when it fills. `owner` may be null; a hazard started here directly (rather than
        // through SiegeEnemy.Begin) doesn't hold its owner in place, so a boss can lay down several at once.
        // `own`: it is the blow the owner stands still for. The others go out with the owner's number below zero, so that every
        // machine knows which one a boss swings for.
        public int StartHazard(SiegeEnemy owner, SiegeAttack attack, bool own = false)
        {
            int id = nextHazard++;
            NetGame.Instance.SiegeSendHazard(id, owner == null ? 0 : own ? owner.Id : -owner.Id, attack.Spec);
            ShowHazard(id, owner, attack.Spec, attack, own);
            return id;
        }

        public void ReceiveHazard(int id, int owner, HazardSpec spec) => ShowHazard(id, SiegeEnemy.Find(Mathf.Abs(owner)), spec, null, owner > 0);

        static void ShowHazard(int id, SiegeEnemy owner, HazardSpec spec, SiegeAttack attack, bool own)
        {
            SiegeHazard.Show(id, owner, spec, attack);
            if (owner != null) owner.ShowWindup(id, spec.Windup, own);
        }

        public void CancelHazard(int id)
        {
            SiegeHazard.Cancel(id);
            NetGame.Instance.SiegeSendHazardCancel(id);
        }

        // Server: a bolt from `shooter`, seen by everyone. It is an ordinary projectile, so shields, counters and reflecting
        // domes treat it like a champion's.
        public void Shoot(SiegeEnemy shooter, Vector3 direction, float damage, float speed, float range, float radius)
        {
            if (shooter == null) return;
            damage *= DamageScaleOf(shooter);
            NetGame.Instance.SiegeSendShot(shooter.Id, direction, damage, speed, range, radius);
            LaunchShot(shooter, direction, damage, speed, range, radius);
        }

        static Material shotMaterial;

        public static void LaunchShot(SiegeEnemy shooter, Vector3 direction, float damage, float speed, float range, float radius)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Siege Shot";
            Collider c = go.GetComponent<Collider>();
            c.enabled = false;
            Destroy(c);
            go.transform.position = shooter.transform.position + Vector3.up * 1.1f + direction.normalized * (shooter.Radius + 0.3f);
            go.transform.localScale = Vector3.one * radius * 2f;
            if (shotMaterial == null) shotMaterial = VisualUtil.UnlitMaterial(new Color(1f, 0.45f, 0.2f));
            go.GetComponent<Renderer>().sharedMaterial = shotMaterial;
            Projectile shot = go.AddComponent<Projectile>().Init(shooter.gameObject, SiegeTuning.EnemyTeam, damage, speed, range, radius, direction);
            SiegeBossBrain.DressShot(go, shot, radius);
            Sfx.PlayAt(Sfx.BattlestaffShot, go.transform.position, 0.25f);
        }

        // Server: plays an effect on every machine.
        public void Fx(SiegeFxKind kind, Color color, Vector3 position, float size, float seconds, Vector3 to = default)
        {
            SiegeFx.Play(kind, color, position, size, seconds, to);
            if (authority) NetGame.Instance.SiegeSendFx(kind, color, position, size, seconds, to);
        }

        // Server: a banner on every machine.
        public void Announce(string title, string line)
        {
            Announced?.Invoke(title, line);
            if (authority) NetGame.Instance.SiegeSendAnnounce(title, line ?? "");
        }

        // --- State for the other machines ---------------------------------------------------------------------------------------

        void SendState()
        {
            nextState = Time.time + 0.5f;
            NetGame.Instance.SiegeSendState();
        }

        public void WriteState(ref Unity.Netcode.FastBufferWriter w)
        {
            w.WriteValueSafe((byte)Stage);
            w.WriteValueSafe(Wave);
            w.WriteValueSafe(StageRemaining);
            w.WriteValueSafe(EnemiesLeft);
            w.WriteValueSafe(Shrine.Current);
            w.WriteValueSafe((byte)Risk);
            w.WriteValueSafe(Curses);
            w.WriteValueSafe(BreachMask);
            w.WriteValueSafe(PlayersChoosing);
            w.WriteValueSafe(HoldPoint);
            w.WriteValueSafe(HoldProgress);
            w.WriteValueSafe(riskDone);
            w.WriteValueSafe(Victory);
            w.WriteValueSafe(VoteOptions.Count);
            foreach (SiegeRisk r in VoteOptions) w.WriteValueSafe((byte)r);
            w.WriteValueSafe(Votes.Count);
            foreach (KeyValuePair<ulong, int> v in Votes)
            {
                w.WriteValueSafe(v.Key);
                w.WriteValueSafe(v.Value);
            }
            w.WriteValueSafe(Ready.Count);
            foreach (ulong client in Ready) w.WriteValueSafe(client);
            w.WriteValueSafe(returnsAt.Count);
            foreach (KeyValuePair<ulong, float> r in returnsAt)
            {
                w.WriteValueSafe(r.Key);
                w.WriteValueSafe(r.Value - Time.time);
            }
            WriteGates(ref w);
            WriteEvents(ref w);
        }

        public void ReceiveState(Unity.Netcode.FastBufferReader r)
        {
            r.ReadValueSafe(out byte stage);
            r.ReadValueSafe(out int wave);
            r.ReadValueSafe(out float remaining);
            r.ReadValueSafe(out int left);
            r.ReadValueSafe(out float shrine);
            r.ReadValueSafe(out byte risk);
            r.ReadValueSafe(out uint curses);
            r.ReadValueSafe(out int breaches);
            r.ReadValueSafe(out int choosing);
            r.ReadValueSafe(out Vector3 hold);
            r.ReadValueSafe(out float held);
            r.ReadValueSafe(out riskDone);
            r.ReadValueSafe(out bool victory);
            Wave = wave;
            EnemiesLeft = left;
            Shrine.Set(shrine);
            Risk = (SiegeRisk)risk;
            if (curses != Curses) SetCurses(curses);
            BreachMask = breaches;
            PlayersChoosing = choosing;
            HoldPoint = hold;
            HoldProgress = held;

            VoteOptions.Clear();
            r.ReadValueSafe(out int options);
            for (int i = 0; i < options; i++)
            {
                r.ReadValueSafe(out byte option);
                VoteOptions.Add((SiegeRisk)option);
            }
            // This player's own vote stands until the server has heard it.
            int mine = (Stage == SiegeStage.Vote || Stage == SiegeStage.GoOn) && stage == (byte)Stage ? MyVote : -1;
            Votes.Clear();
            r.ReadValueSafe(out int votes);
            for (int i = 0; i < votes; i++)
            {
                r.ReadValueSafe(out ulong client);
                r.ReadValueSafe(out int option);
                Votes[client] = option;
            }
            if (mine >= 0 && MyVote < 0) Votes[NetGame.Instance.LocalClientId] = mine;

            Ready.Clear();
            r.ReadValueSafe(out int ready);
            for (int i = 0; i < ready; i++)
            {
                r.ReadValueSafe(out ulong client);
                Ready.Add(client);
            }

            ulong me = NetGame.Instance.LocalClientId;
            bool wasDown = returnsAt.ContainsKey(me);
            returnsAt.Clear();
            r.ReadValueSafe(out int fallen);
            for (int i = 0; i < fallen; i++)
            {
                r.ReadValueSafe(out ulong client);
                r.ReadValueSafe(out float seconds);
                returnsAt[client] = Time.time + seconds;
            }
            if (!wasDown && returnsAt.ContainsKey(me)) MyDeaths++;
            ReadGates(r);
            ReadEvents(r);

            StageEnds = Time.time + remaining;
            Victory = victory;
            if (Stage == (SiegeStage)stage) return;
            EnterStage((SiegeStage)stage, remaining);
            if (Finished || Victory) RecordRun();
        }

        const ulong Nobody = ulong.MaxValue; // no client has this id

        public void ReceiveDeath(int id, ulong killer)
        {
            SiegeEnemy enemy = SiegeEnemy.Find(id);
            if (enemy == null) return;
            NetPlayer player = PlayerOf(killer);
            if (player != null && player.TryGetComponent(out SiegeBoons boons)) boons.Killed(enemy.transform.position);
            // Only the enemies of events are ever called off, and then nobody is named as their killer.
            RemoveEnemy(enemy, killer != Nobody || !SiegeEventEnemies.Is(enemy.Kind));
        }

        public void ReceiveAnnounce(string title, string line) => Announced?.Invoke(title, line);

        static int CountBits(uint mask)
        {
            int n = 0;
            for (; mask != 0; mask &= mask - 1) n++;
            return n;
        }
    }
}
