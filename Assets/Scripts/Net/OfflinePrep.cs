using Anathema.Abilities;
using Anathema.Arena;
using Anathema.Combat;
using Anathema.Upgrades;
using UnityEngine;

namespace Anathema.Net
{
    // Offline stand-in for the online prep phase, so the prep area and the talent screen can be tried in the training
    // arena without hosting a match. Start it from the upgrade test panel (F1 -> "Restart round into prep", or F2).
    //
    // It follows the same flow as NetGame's Prep phase: you are put back at your spawn at full health, confined to the
    // barrier ring, unable to fight and invulnerable (NetGame.InPrep is true, so the leash, the ability block and the
    // gas hold all apply) and the talent screen opens: a whole build the first time, one row after that. Locking in (or
    // running out of time) starts a 3s countdown and the "round" begins. Training dummies keep behaving normally.
    public class OfflinePrep : MonoBehaviour
    {
        public static bool Active { get; private set; }

        UpgradeState state;
        Health health;
        Respawner respawner;
        Energy energy;
        CharacterController controller;
        PrepArea area;
        readonly TalentScreen talents = new TalentScreen();
        Vector3 fallbackSpawn;
        Quaternion fallbackRotation;
        float startTime;
        float goTime;
        bool locked;
        int round;
        float window;
        GUIStyle big, small;

        public static void Begin(GameObject player)
        {
            if (NetGame.Online) return;
            if (!player.TryGetComponent(out OfflinePrep prep)) prep = player.AddComponent<OfflinePrep>();
            prep.Enter();
        }

        void Awake()
        {
            state = GetComponent<UpgradeState>();
            health = GetComponent<Health>();
            respawner = GetComponent<Respawner>();
            energy = GetComponent<Energy>();
            controller = GetComponent<CharacterController>();
            fallbackSpawn = transform.position;
            fallbackRotation = transform.rotation;
        }

        void Enter()
        {
            if (Active) Leave();

            Active = true;
            locked = false;
            startTime = Time.time;
            round++;

            foreach (Ability a in GetComponents<Ability>()) a.ReplayCancel();
            Teleport();
            if (energy != null) energy.Clear();
            health.Invulnerable = true;

            Vector3 spawn = respawner != null ? respawner.SpawnPosition : fallbackSpawn;
            area = ReadyRoom.AnyContains(spawn) ? null : PrepArea.Show(spawn); // a ready room's gate holds you in instead

            GasZone gas = FindAnyObjectByType<GasZone>();
            if (gas != null) gas.Restart();
            HealingOrb.ClearAll();
            Anathema.Arena.ChargeOrb.Despawn();

            window = round == 1 ? NetGame.BuildWindow : NetGame.PrepWindow;
            if (state != null)
            {
                talents.Open(state.Character, state.Mask, round == 1);
                state.Choosing = talents.IsOpen;
            }
        }

        // Back to the spawn point at full health (the CharacterController would otherwise override a teleport).
        void Teleport()
        {
            if (controller != null) controller.enabled = false;
            if (respawner != null) respawner.ResetNow();
            else
            {
                transform.SetPositionAndRotation(fallbackSpawn, fallbackRotation);
                health.ResetHealth();
            }
            if (controller != null) controller.enabled = true;
        }

        void Leave()
        {
            Active = false;
            talents.Close();
            if (state != null) state.Choosing = false;
            if (area != null) Destroy(area.gameObject);
            if (health != null) health.Invulnerable = false;
        }

        // The "round" starts: barrier down, fighting allowed again.
        void StartRound()
        {
            Leave();
            // Whatever was used on the ready-room dummies doesn't carry into the round.
            foreach (Ability a in GetComponents<Ability>())
            {
                a.ReplayCancel();
                a.ResetCooldown();
            }
            if (energy != null) energy.Clear();
            Teleport();
            GasZone gas = FindAnyObjectByType<GasZone>();
            if (gas != null) gas.Restart();
        }

        void LockIn()
        {
            state.SetMask(talents.LockIn());
            state.Choosing = false;
        }

        void Update()
        {
            if (!Active) return;
            if (Input.GetKeyDown(KeyCode.Escape)) talents.CloseMenu();

            if (!locked)
            {
                if ((!talents.IsOpen && Time.time >= startTime + NetGame.PrepMin) || Time.time >= startTime + window)
                {
                    if (talents.IsOpen) LockIn();
                    locked = true;
                    goTime = Time.time + NetGame.PrepCountdown;
                }
            }
            else if (Time.time >= goTime)
            {
                StartRound();
            }
        }

        void OnDestroy()
        {
            if (Active) Leave();
        }

        void OnGUI()
        {
            if (!Active) return;
            GUI.depth = 0;

            float scale = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, h = 1080f;

            if (big == null)
            {
                big = new GUIStyle(GUI.skin.label) { fontSize = 120, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                big.normal.textColor = new Color(0.86f, 0.70f, 0.30f);
                small = new GUIStyle(GUI.skin.label) { fontSize = 28, alignment = TextAnchor.MiddleCenter };
                small.normal.textColor = new Color(0.8f, 0.78f, 0.72f);
            }

            if (locked)
            {
                int go = Mathf.Max(1, Mathf.CeilToInt(goTime - Time.time));
                GUI.Label(new Rect(0, h * 0.28f, w, 50), $"ROUND BEGINS IN", small);
                GUI.Label(new Rect(0, h * 0.28f + 40, w, 170), go.ToString(), big);
            }
            else if (talents.IsOpen)
            {
                string subtitle = round == 1 ? "Choose one talent from each row" : "You may change one row, or keep your build";
                if (talents.Draw(w, h, subtitle, startTime + window - Time.time, null)) LockIn();
            }
            else
            {
                GUI.Label(new Rect(0, h * 0.14f, w, 50), "PREP  -  walk about inside the ring (you can't leave it or fight)", small);
            }

            GUI.matrix = Matrix4x4.identity;
        }
    }
}
