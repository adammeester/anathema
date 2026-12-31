using System;
using System.Collections.Generic;
using UnityEngine;

namespace Anathema.Siege
{
    // What a player keeps between runs whichever champion they play: experience, and the currency that unlocks passives for
    // one champion at a time (SiegePassives). Siege only: nothing here reaches the arena modes.
    //
    // There is no account server. The account lives in this machine's PlayerPrefs, beside SiegeProfile's progress and under
    // the same Prefix, so whatever keeps a test away from the player's own progress keeps it away from their account too.
    // Read and Write are the only places that know where it is kept.
    public static class PlayerAccount
    {
        public const string Currency = "Sigils";

        [Serializable]
        sealed class Champion
        {
            public string key;
            public bool won; // a run, with this champion
            public List<int> owned = new List<int>();
            public List<int> equipped = new List<int>();
        }

        [Serializable]
        sealed class Save
        {
            public int version = 1;
            public int xp, balance;
            public List<Champion> champions = new List<Champion>();
        }

        static string Key => SiegeProfile.Prefix + "Account";
        static Save save;
        static string loadedFrom; // the key `save` was read from: the prefix changes under tests

        public static event Action Changed;

        static Save Data
        {
            get
            {
                if (save == null || loadedFrom != Key) save = Read();
                return save;
            }
        }

        // Anything missing or unreadable counts as a new account.
        static Save Read()
        {
            loadedFrom = Key;
            Save read = null;
            try { read = JsonUtility.FromJson<Save>(PlayerPrefs.GetString(Key, "")); }
            catch (Exception e) { Debug.LogWarning("The account could not be read: " + e.Message); }
            read ??= new Save();
            read.xp = Mathf.Max(0, read.xp);
            read.balance = Mathf.Max(0, read.balance);
            read.champions ??= new List<Champion>();
            read.champions.RemoveAll(c => c == null || string.IsNullOrEmpty(c.key));
            foreach (Champion c in read.champions)
            {
                c.key = Upgrades.SavedBuilds.CurrentName(c.key);
                c.owned ??= new List<int>();
                c.equipped ??= new List<int>();
                c.equipped.RemoveAll(id => !c.owned.Contains(id));
            }
            return read;
        }

        static void Write()
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(Data));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        // --- Experience and currency --------------------------------------------------------------------------------------

        public static int Xp => Data.xp;           // in total; what level that makes is for whoever shows it
        public static int Balance => Data.balance; // unspent currency

        public static void Earn(int xp, int currency)
        {
            if (xp <= 0 && currency <= 0) return;
            Data.xp = Add(Data.xp, xp);
            Data.balance = Add(Data.balance, currency);
            Write();
        }

        // Stops at the largest number instead of wrapping round to a negative one, which would read as an empty account.
        static int Add(int have, int more) => (int)Math.Min(int.MaxValue, (long)have + Mathf.Max(0, more));

        // --- What each champion has won and unlocked ------------------------------------------------------------------------
        // `champion`: the roster key, as in UpgradeKey ("Vesper"). `passive`: a SiegePassives id.

        static Champion Find(string champion) => Data.champions.Find(c => c.key == champion);

        static Champion FindOrAdd(string champion)
        {
            Champion found = Find(champion);
            if (found != null) return found;
            Data.champions.Add(found = new Champion { key = champion });
            return found;
        }

        public static bool HasWon(string champion) => Find(champion)?.won ?? false;

        // Notes a run won with this champion. True the first time.
        public static bool RecordWin(string champion)
        {
            if (string.IsNullOrEmpty(champion) || HasWon(champion)) return false;
            FindOrAdd(champion).won = true;
            Write();
            return true;
        }

        public static bool Owns(string champion, int passive) => Find(champion)?.owned.Contains(passive) ?? false;
        public static IReadOnlyList<int> Owned(string champion) => Find(champion)?.owned ?? (IReadOnlyList<int>)Array.Empty<int>();
        public static IReadOnlyList<int> Equipped(string champion) => Find(champion)?.equipped ?? (IReadOnlyList<int>)Array.Empty<int>();

        // Pays for a passive and unlocks it for this champion only. False if it is owned already or can't be paid for.
        public static bool TryUnlock(string champion, int passive, int price)
        {
            if (string.IsNullOrEmpty(champion) || price < 0 || price > Data.balance || Owns(champion, passive)) return false;
            Data.balance -= price;
            FindOrAdd(champion).owned.Add(passive);
            Write();
            return true;
        }

        // What this champion starts a run with. Passives they don't own are left out; how many fit is for the caller to say.
        public static void SetEquipped(string champion, IEnumerable<int> passives)
        {
            if (string.IsNullOrEmpty(champion)) return;
            Champion c = FindOrAdd(champion);
            c.equipped = new List<int>();
            foreach (int id in passives)
                if (c.owned.Contains(id) && !c.equipped.Contains(id)) c.equipped.Add(id);
            Write();
        }

        // Forgets the account saved under the current prefix.
        public static void Clear()
        {
            PlayerPrefs.DeleteKey(Key);
            save = null;
        }
    }
}
