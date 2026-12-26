using System;
using System.Collections.Generic;
using System.IO;
using Eternius.Data;
using Newtonsoft.Json;
using UnityEngine;

namespace Eternius.Core
{
    [Serializable]
    public class EterniusSaveData
    {
        public string selectedHeroId = "class_warrior";
        public string figure = "male"; // or "female": the body a class wears
        public string chosenPower = ""; // the god a class turns into with T
        public int selectedLevelIndex;
        public int selectedDifficultyIndex;
        public int highestUnlockedLevel;
        public bool unlockAllGates = true;
        public int coins;
        public int xp;
        public int level = 1;
        public int healthPotions = 3;
        public int manaPotions = 2;
        [JsonProperty("talentRanks")] public Dictionary<string, int> talentRanks { get; set; } = new Dictionary<string, int>();
        public List<string> ownedIds = new List<string> { "plain" };
        public string equippedWeaponId = "plain";
        [JsonProperty("equippedGearBySlot")] public Dictionary<string, string> equippedGearBySlot { get; set; } = new Dictionary<string, string>();
        public List<string> clearedGateIds = new List<string>();
        public List<string> foundSecrets = new List<string>(); // hidden gear chests opened at least once
    }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class EterniusSaveSystem
    {
        private static EterniusSaveData _current;

        public static string SavePath => Path.Combine(Application.persistentDataPath, "eternius_save.json");

        public static bool HasSaveFile() => File.Exists(SavePath);

        public static EterniusSaveData Current
        {
            get
            {
                if (_current == null) Load();
                return _current;
            }
        }

        // The editor keeps old values between plays, so each play must start from the file.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ForgetLastPlay() => _current = null;

        public static EterniusSaveData Load()
        {
            try
            {
                if (File.Exists(SavePath))
                {
                    string json = File.ReadAllText(SavePath);
                    var loaded = JsonConvert.DeserializeObject<EterniusSaveData>(json);
                    if (loaded != null)
                    {
                        EnsureDefaults(loaded);
                        _current = loaded;
                        return _current;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[EterniusSaveSystem] Failed to load save, using fresh data: {e.Message}");
            }

            _current = new EterniusSaveData();
            EnsureDefaults(_current);
            return _current;
        }

        private static void EnsureDefaults(EterniusSaveData data)
        {
            if (string.IsNullOrEmpty(data.selectedHeroId)) data.selectedHeroId = "class_warrior";
            if (data.level < 1) data.level = 1;
            if (data.healthPotions < 0) data.healthPotions = 0;
            if (data.manaPotions < 0) data.manaPotions = 0;
            if (data.talentRanks == null) data.talentRanks = new Dictionary<string, int>();
            if (data.ownedIds == null) data.ownedIds = new List<string>();
            data.ownedIds = new List<string>(new HashSet<string>(data.ownedIds)); // loading used to add "plain" again each time
            if (!data.ownedIds.Contains("plain")) data.ownedIds.Add("plain");
            if (string.IsNullOrEmpty(data.equippedWeaponId)) data.equippedWeaponId = "plain";
            if (data.equippedGearBySlot == null) data.equippedGearBySlot = new Dictionary<string, string>();
            if (data.clearedGateIds == null) data.clearedGateIds = new List<string>();
        }

        public static void Save()
        {
            if (_current == null) return;
            try
            {
                string dir = Path.GetDirectoryName(SavePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(SavePath, JsonConvert.SerializeObject(_current, Formatting.Indented));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[EterniusSaveSystem] Failed to save: {e.Message}");
            }
        }

        public static void ResetSave()
        {
            _current = new EterniusSaveData();
            EnsureDefaults(_current);
            Save();
        }

        public static bool IsOwned(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            return id == "plain" || Current.ownedIds.Contains(id);
        }

        public static bool BuyItem(string id, int cost)
        {
            if (string.IsNullOrEmpty(id) || IsOwned(id)) return false;
            if (Current.coins < cost) return false;
            Current.coins -= cost;
            Current.ownedIds.Add(id);
            Save();
            return true;
        }

        public static void EquipWeapon(string id)
        {
            if (!IsOwned(id)) return;
            Current.equippedWeaponId = id;
            Save();
        }

        public static void EquipGear(string slot, string id)
        {
            if (string.IsNullOrEmpty(slot)) return;
            if (string.IsNullOrEmpty(id))
                Current.equippedGearBySlot.Remove(slot);
            else if (IsOwned(id))
                Current.equippedGearBySlot[slot] = id;
            Save();
        }

        public static ShopWeaponItem GetEquippedWeapon(ItemsDatabase db)
        {
            if (db?.shopWeapons == null || db.shopWeapons.Count == 0) return null;
            string eq = Current.equippedWeaponId;
            foreach (var w in db.shopWeapons)
                if (w.id == eq && Eternius.Gameplay.EterniusClasses.CanUse(w)) return w;
            return db.shopWeapons[0];
        }

        public static int GetGearStatCount(string statId, ItemsDatabase db)
        {
            if (string.IsNullOrEmpty(statId) || db?.shopGear == null || Current.equippedGearBySlot == null)
                return 0;

            int total = 0;
            foreach (var kv in Current.equippedGearBySlot)
            {
                if (string.IsNullOrEmpty(kv.Value)) continue;
                foreach (var g in db.shopGear)
                {
                    if (g.id != kv.Value || g.statBonuses == null) continue;
                    if (g.statBonuses.TryGetValue(statId, out int val))
                        total += val;
                    break;
                }
            }
            return total;
        }

        public static void MarkGateCleared(string gateId, int levelIndex)
        {
            if (!string.IsNullOrEmpty(gateId) && !Current.clearedGateIds.Contains(gateId))
                Current.clearedGateIds.Add(gateId);
            if (levelIndex + 1 > Current.highestUnlockedLevel)
                Current.highestUnlockedLevel = levelIndex + 1;
            Save();
        }

        public static void AddPotions(int hp, int mp)
        {
            Current.healthPotions = Mathf.Clamp(Current.healthPotions + hp, 0, 9);
            Current.manaPotions = Mathf.Clamp(Current.manaPotions + mp, 0, 9);
            Save();
        }

        public static bool TryConsumeHealthPotion()
        {
            if (Current.healthPotions <= 0) return false;
            Current.healthPotions--;
            Save();
            return true;
        }

        public static bool TryConsumeManaPotion()
        {
            if (Current.manaPotions <= 0) return false;
            Current.manaPotions--;
            Save();
            return true;
        }

        public static int GetTalentRank(string id)
        {
            if (string.IsNullOrEmpty(id) || Current.talentRanks == null) return 0;
            return Current.talentRanks.TryGetValue(id, out int r) ? Mathf.Max(0, r) : 0;
        }

        public static int GetSpentTalentPoints()
        {
            if (Current.talentRanks == null) return 0;
            int sum = 0;
            foreach (var kv in Current.talentRanks)
                sum += Mathf.Max(0, kv.Value);
            return sum;
        }

        public static int GetAvailableTalentPoints()
        {
            return Mathf.Max(0, Current.level - GetSpentTalentPoints());
        }

        public static bool TryUpgradeTalent(string id, int maxRank = 5)
        {
            if (string.IsNullOrEmpty(id) || GetAvailableTalentPoints() <= 0) return false;
            int cur = GetTalentRank(id);
            if (cur >= maxRank) return false;
            Current.talentRanks[id] = cur + 1;
            Save();
            return true;
        }

        public static void ResetTalents()
        {
            Current.talentRanks.Clear();
            Save();
        }
    }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class EterniusSessionConfig
    {
        public static bool Initialized;
        public static int ActiveLevelIndex;
        public static string ActiveLevelFile = "Levels/Data/level_01_janus.json";
        public static string ActiveHeroId = "class_warrior";
        public static int ActiveDifficultyIndex;

        public static void EnsureInitialized()
        {
            if (Initialized) return;
            ApplyFromSave();
        }

        public static void ApplyFromSave()
        {
            var s = EterniusSaveSystem.Current;
            ActiveLevelIndex = Mathf.Clamp(s.selectedLevelIndex, 0, 32);
            ActiveLevelFile = ResolveLevelFile(ActiveLevelIndex);
            ActiveHeroId = string.IsNullOrEmpty(s.selectedHeroId) ? "class_warrior" : s.selectedHeroId;
            ActiveDifficultyIndex = Mathf.Clamp(s.selectedDifficultyIndex, 0, 2);
            Initialized = true;
        }

        private static string ResolveLevelFile(int levelIndex)
        {
            const string defaultFile = "Levels/Data/level_01_janus.json";
            try
            {
                string catalogPath = Path.Combine(Application.streamingAssetsPath, "Eternius", "Data", "levels_catalog.json");
                if (File.Exists(catalogPath))
                {
                    var cat = JsonConvert.DeserializeObject<LevelsCatalog>(File.ReadAllText(catalogPath));
                    if (cat?.gates != null && levelIndex < cat.gates.Count && !string.IsNullOrEmpty(cat.gates[levelIndex].layoutDataJson))
                        return cat.gates[levelIndex].layoutDataJson;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[EterniusSessionConfig] Could not resolve level {levelIndex} from catalog: {e.Message}");
            }
            return defaultFile;
        }

        public static void SelectLevel(int index, string layoutJson)
        {
            ActiveLevelIndex = Mathf.Clamp(index, 0, 32);
            if (!string.IsNullOrEmpty(layoutJson))
                ActiveLevelFile = layoutJson;
            EterniusSaveSystem.Current.selectedLevelIndex = ActiveLevelIndex;
            EterniusSaveSystem.Save();
            Initialized = true;
        }

        public static void SelectHero(string heroId)
        {
            ActiveHeroId = string.IsNullOrEmpty(heroId) ? "class_warrior" : heroId;
            EterniusSaveSystem.Current.selectedHeroId = ActiveHeroId;
            EterniusSaveSystem.Save();
            Initialized = true;
        }

        public static void SelectDifficulty(int diffIdx)
        {
            ActiveDifficultyIndex = Mathf.Clamp(diffIdx, 0, 2);
            EterniusSaveSystem.Current.selectedDifficultyIndex = ActiveDifficultyIndex;
            EterniusSaveSystem.Save();
            Initialized = true;
        }
    }
}
