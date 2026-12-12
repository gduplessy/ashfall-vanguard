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

        public static void Load()
        {
            var json = PlayerPrefs.GetString(Key, "");
            Current = string.IsNullOrEmpty(json) ? NewGame() : JsonUtility.FromJson<SaveData>(json);
            if (Current.slots == null || Current.slots.Length != 3 || Current.slots.Any(s => s == null)) Current.ResetSlots();
            // JsonUtility writes null strings as "": normalize back, and drop heroes the save doesn't own.
            foreach (var s in Current.slots)
            {
                if (string.IsNullOrEmpty(s.heroId) || !Current.Has(s.heroId)) s.heroId = null;
                if (!Db.Units.ContainsKey(s.unitId ?? "")) s.unitId = "brawler";
            }
        }

        public void Save() { PlayerPrefs.SetString(Key, JsonUtility.ToJson(this)); PlayerPrefs.Save(); }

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
    }
}
