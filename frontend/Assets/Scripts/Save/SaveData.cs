using System;
using System.Collections.Generic;
using UnityEngine;
using ResortIsland.Config;
using ResortIsland.Resort;

namespace ResortIsland.Save
{
    /// <summary>
    /// Everything that is written to the save file. Field names are the JSON keys,
    /// so renaming or removing a field requires a migration (see SaveMigrations).
    /// Adding a new field is safe: older saves get the value from CreateNew.
    /// </summary>
    [Serializable]
    public class SaveData
    {
        /// <summary>Bump this together with adding a migration to SaveMigrations.</summary>
        public const int CurrentVersion = 2;

        public int saveVersion = CurrentVersion;
        public int configVersion;
        public string savedAtUtc;
        public EconomySaveData economy = new EconomySaveData();
        /// <summary>The island map: placed buildings and unlocks. Saves from before it was added load with an empty map.</summary>
        public ResortSave resort = new ResortSave();
        /// <summary>Wave progress: which wave comes next and where in the wave loop the game was (v2).</summary>
        public WaveSaveData wave = new WaveSaveData();
        /// <summary>The building layout of SAVE LAYOUT / LOAD LAYOUT in the build menu; null = none saved (v2).</summary>
        public BuildingLayoutSave buildingLayout;
        /// <summary>
        /// True for a game that started from scratch until the backend said whether this player has a backed up save.
        /// While true the save is not uploaded, so a fresh game never overwrites progress that could be restored.
        /// </summary>
        public bool backupCheckPending;
        public List<WaveRecordSave> waveHistory = new List<WaveRecordSave>();
        /// <summary>Tutorial steps done or skipped; older saves load with none (see TutorialRunner).</summary>
        public TutorialSaveData tutorial = new TutorialSaveData();

        public static SaveData CreateNew(PlayerEconomyConfig config)
        {
            return new SaveData
            {
                configVersion = config.ConfigVersion,
                backupCheckPending = true,
                economy = new EconomySaveData
                {
                    coins = config.StartingCoins,
                    gems = config.StartingGems,
                    energy = config.StartingEnergy,
                    resortValue = config.StartingResortValue,
                    reputation = config.StartingReputation
                }
            };
        }

        /// <summary>Clamps values a broken or hand-edited save could put out of range.</summary>
        public void Sanitize(PlayerEconomyConfig config)
        {
            if (economy == null)
                economy = CreateNew(config).economy;
            if (resort == null)
                resort = new ResortSave();
            if (resort.buildings == null)
                resort.buildings = new List<BuildingSave>();
            if (resort.unlocks == null)
                resort.unlocks = new List<string>();
            if (wave == null)
                wave = new WaveSaveData();
            if (waveHistory == null)
                waveHistory = new List<WaveRecordSave>();
            if (tutorial == null)
                tutorial = new TutorialSaveData();
            if (tutorial.completed == null)
                tutorial.completed = new List<string>();
            if (tutorial.skipped == null)
                tutorial.skipped = new List<string>();
            wave.nextWave = Mathf.Max(1, wave.nextWave);
            if (string.IsNullOrEmpty(wave.state))
                wave.state = WaveSaveData.AwaitingWave;

            economy.coins = Mathf.Max(0, economy.coins);
            economy.gems = Mathf.Max(0, economy.gems);
            economy.energy = Mathf.Clamp(economy.energy, 0, config.MaxEnergy);
            economy.resortValue = Mathf.Max(0, economy.resortValue);
            economy.reputation = Mathf.Clamp(economy.reputation, 0, 5);
        }
    }

    [Serializable]
    public class WaveSaveData
    {
        public const string AwaitingWave = "AwaitingWave";

        /// <summary>The wave that is played next, or the one being played / waiting for Claim.</summary>
        public int nextWave = 1;
        /// <summary>Name of the GameState the game was in (ResortIsland.Waves.GameState).</summary>
        public string state = AwaitingWave;
        /// <summary>Waits of a finished wave that was not claimed yet (need id -> seconds), so Wave Complete can show it again.</summary>
        public Dictionary<string, List<double>> unclaimedWaits;
        /// <summary>Guests of the unclaimed wave that were never served because it was ended early (need id -> count).</summary>
        public Dictionary<string, int> unclaimedUnserved;
        /// <summary>Energy boosts (Speed Up) of the wave being played: used ones and the seconds left; null = none.</summary>
        public BoostSaveData boosts;
        public RushSaveData rush;
    }

    [Serializable]
    public class RushSaveData
    {
        public int wave;
        public string need;
        public int index;
        public bool answered;
    }

    [Serializable]
    public class BoostSaveData
    {
        /// <summary>The wave the boosts belong to; a wave killed midway starts again and keeps them.</summary>
        public int wave;
        public List<BuildingBoostSave> buildings = new List<BuildingBoostSave>();
    }

    [Serializable]
    public class BuildingBoostSave
    {
        /// <summary>The need the building serves and which building of that need it is (0 = the first).</summary>
        public string need;
        public int index;
        /// <summary>Boosts used on this building in the wave.</summary>
        public int uses;
        /// <summary>Seconds of wave time the running boost still has.</summary>
        public double secondsLeft;
    }

    [Serializable]
    public class TutorialSaveData
    {
        /// <summary>Ids of the steps the player finished.</summary>
        public List<string> completed = new List<string>();
        /// <summary>Ids of the steps whose waves passed before they were finished (e.g. an older save).</summary>
        public List<string> skipped = new List<string>();
        /// <summary>Every step is done or skipped: the tutorial never runs again.</summary>
        public bool finished;
    }

    [Serializable]
    public class EconomySaveData
    {
        public int coins;
        public int gems;
        public int energy;
        public int resortValue;
        public int reputation;
    }
}
