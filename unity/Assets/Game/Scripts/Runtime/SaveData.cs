using System;
using System.Collections.Generic;
using System.Linq;
using Ashfall.Sim;
using UnityEngine;

namespace Ashfall
{
    [Serializable]
    public class SaveData : ProgressionState
    {
        const string Key = "ashfall.save.v1";

        public static SaveData Current { get; private set; }

        public bool IsDevUnlocked =>
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            devUnlock;
#else
            false;
#endif

        public static void Load()
        {
#if ASHFALL_PREVIEW && UNITY_STANDALONE_WIN
            if (PreviewReplay.Recording) { Current = NewGame(); Current.Sanitize(); return; }
#endif
            var json = PlayerPrefs.GetString(Key, "");
            if (string.IsNullOrEmpty(json))
            {
                Current = NewGame();
            }
            else
            {
                try
                {
                    Current = JsonUtility.FromJson<SaveData>(json) ?? NewGame();
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[SaveData] Corrupt save, resetting: {e.Message}");
                    Current = NewGame();
                }
            }
            Current.Sanitize();
#if !(UNITY_EDITOR || DEVELOPMENT_BUILD)
            Current.devUnlock = false;
#endif
        }

        public static void Reset()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
            Load();
        }

        public void Save()
        {
#if ASHFALL_PREVIEW && UNITY_STANDALONE_WIN
            if (PreviewReplay.Recording) return;
#endif
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
            PlayerPrefs.Save();
        }

        static SaveData NewGame()
        {
            var d = new SaveData();
            d.InitNewGame();
            return d;
        }

        /// <summary>Apply battle outcome and persist to PlayerPrefs. Returns a human-readable reward summary.</summary>
        public List<string> Apply(BattleResult r, LevelDef level)
        {
            var notes = ApplyBattleResult(r, level);
            Save();
            return notes;
        }

        public List<string> ApplyEndless(int seconds, int kills, int bosses, BattleResult r)
        {
            var notes = ApplyEndlessResult(seconds, kills, bosses, r);
            Save();
            return notes;
        }
    }
}
