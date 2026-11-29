#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using Anathema.Combat;
using UnityEngine;

namespace Anathema.Arena
{
    // Offline testing aid (editor and development builds only; never present online): a damage meter in the top-right
    // corner for the player it sits on. Counts every hit this player lands on an enemy (including damage over time and
    // curse bursts), after the victim's armour and modifiers.
    //   - A fight starts with the first hit and ends after IdleSeconds with no damage; its numbers stay up until the next.
    //   - DPS: the fight's damage over its length. Last 3s: a rolling window, for burst windows and combos.
    //   - F4 resets it. Added by UpgradeState alongside UpgradeTestPanel.
    public class DpsMeter : MonoBehaviour
    {
        const float IdleSeconds = 4f;
        const float WindowSeconds = 3f;
        const float RescanInterval = 0.5f; // dummies can be spawned or rebuilt after this starts

        Health self;
        readonly HashSet<Health> watched = new HashSet<Health>();
        readonly Queue<(float time, float amount)> recent = new Queue<(float, float)>();
        float nextScan;

        float fightStart = -1f, lastHit = -1f, fightDamage, biggestHit;
        int hits;

        Texture2D pixel;
        GUIStyle title, big, label, value, hint;

        void Awake() => self = GetComponent<Health>();

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F4)) ResetMeter();

            while (recent.Count > 0 && Time.time - recent.Peek().time > WindowSeconds) recent.Dequeue();

            if (Time.time < nextScan) return;
            nextScan = Time.time + RescanInterval;
            foreach (Health h in FindObjectsByType<Health>())
            {
                if (watched.Contains(h)) continue;
                watched.Add(h);
                h.Damaged += OnDamaged;
            }
            watched.RemoveWhere(h => h == null);
        }

        void OnDestroy()
        {
            foreach (Health h in watched)
                if (h != null) h.Damaged -= OnDamaged;
        }

        bool Mine(GameObject source) =>
            source != null && (source == gameObject || source.transform.IsChildOf(transform));

        void OnDamaged(Health victim, float amount, GameObject source)
        {
            if (Anathema.Net.NetGame.Online || amount <= 0f || !Mine(source)) return;
            if (victim == self || (self != null && victim.Team == self.Team)) return;

            float now = Time.time;
            if (fightStart < 0f || now - lastHit > IdleSeconds)
            {
                fightStart = now;
                fightDamage = 0f;
                biggestHit = 0f;
                hits = 0;
            }
            lastHit = now;
            fightDamage += amount;
            biggestHit = Mathf.Max(biggestHit, amount);
            hits++;
            recent.Enqueue((now, amount));
        }

        void ResetMeter()
        {
            fightStart = lastHit = -1f;
            fightDamage = biggestHit = 0f;
            hits = 0;
            recent.Clear();
        }

        bool FightActive => fightStart >= 0f && Time.time - lastHit <= IdleSeconds;

        // Length of the fight: up to now while it runs, up to its last hit once over. At least a second, so the first
        // hit doesn't read as thousands of DPS.
        float FightSeconds => Mathf.Max(1f, (FightActive ? Time.time : lastHit) - fightStart);

        void Build()
        {
            if (pixel != null) return;
            pixel = new Texture2D(1, 1);
            pixel.SetPixel(0, 0, Color.white);
            pixel.Apply();
            title = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold };
            title.normal.textColor = new Color(0.86f, 0.70f, 0.30f);
            big = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
            big.normal.textColor = Color.white;
            label = new GUIStyle(GUI.skin.label) { fontSize = 15 };
            label.normal.textColor = new Color(0.75f, 0.75f, 0.75f);
            value = new GUIStyle(label) { alignment = TextAnchor.MiddleRight, fontStyle = FontStyle.Bold };
            value.normal.textColor = Color.white;
            hint = new GUIStyle(label) { alignment = TextAnchor.UpperRight, fontSize = 13 };
        }

        void OnGUI()
        {
            if (Anathema.Net.NetGame.Online || Anathema.Net.OfflinePrep.Active) return;
            Build();

            float scale = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = Screen.width / scale;

            // Ends above the enemy frames on the right edge (PlayerHud draws them from y = 180).
            var panel = new Rect(w - 260f, 12f, 240f, 150f);
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.7f);
            GUI.DrawTexture(panel, pixel);
            GUI.color = old;

            bool any = fightStart >= 0f;
            float dps = any ? fightDamage / FightSeconds : 0f;
            float window = 0f;
            foreach (var r in recent) window += r.amount;

            float x = panel.x + 12f, iw = panel.width - 24f, y = panel.y + 8f;
            GUI.Label(new Rect(x, y, iw, 22f), FightActive ? "DPS  (in combat)" : "DPS", title);
            GUI.Label(new Rect(x, y, iw, 22f), "F4: reset", hint);
            GUI.Label(new Rect(x, y + 12f, iw, 44f), dps.ToString("0.0"), big);
            y += 58f;
            Row(ref y, x, iw, "Last 3s", (window / WindowSeconds).ToString("0.0"));
            Row(ref y, x, iw, "Damage", fightDamage.ToString("0"));
            Row(ref y, x, iw, "Time", any ? FightSeconds.ToString("0.0") + "s" : "-");
            Row(ref y, x, iw, "Hits / biggest", hits + " / " + biggestHit.ToString("0"));

            GUI.matrix = Matrix4x4.identity;
        }

        void Row(ref float y, float x, float w, string name, string text)
        {
            GUI.Label(new Rect(x, y, w, 22f), name, label);
            GUI.Label(new Rect(x, y, w, 22f), text, value);
            y += 22f;
        }
    }
}
#endif
