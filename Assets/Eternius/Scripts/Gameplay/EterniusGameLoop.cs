using System;
using System.IO;
using Eternius.Core;
using Eternius.Data;
using Eternius.UI;
using Eternius.World;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eternius.Gameplay
{
    public enum RunState { Running, Won, Lost }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class EterniusGameLoop : MonoBehaviour
    {
        public static EterniusGameLoop Instance { get; private set; }
        public static event Action<float, bool> PlayerDamaged;
        public static event Action<float> PlayerHealed;

        public RunState State { get; private set; } = RunState.Running;
        public bool IsPaused { get; private set; }
        public event Action<RunState> StateChanged;
        public event Action<string, float> BannerRequested;
        public event Action GearChanged;

        public EnemiesDatabase EnemiesDb { get; private set; }
        public HeroesDatabase HeroesDb { get; private set; }
        public ItemsDatabase ItemsDb { get; private set; }
        public LevelsCatalog LevelsCatalog { get; private set; }

        public float MaxHp = 100f;
        public float Hp { get; private set; } = 100f;
        public float MaxMana = 100f;
        public float Mana { get; private set; } = 100f;
        public float ManaRegenPerSec = 12f;

        public int Level { get; private set; } = 1;
        public int Xp { get; private set; }
        public int XpToNext { get; private set; } = 215;
        public int MaxLevel => HeroesDb != null && HeroesDb.maxLevel > 0 ? HeroesDb.maxLevel : EterniusLevels.DefaultMax;
        public int Coins { get; private set; }
        public int ChestsOpened { get; private set; }
        public float ChestDamageBonus => ChestsOpened * 0.10f;

        public EterniusBoss ActiveBoss { get; private set; }
        public bool IsShielded => EterniusHeroController.Instance != null && EterniusHeroController.Instance.ShieldLeft > 0f;

        private float _baseMaxHp = 100f;
        private float _baseMaxMana = 100f;

        private void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
            IsPaused = false;
            EterniusCombatTarget.ActiveTargets.Clear();
            EterniusSessionConfig.EnsureInitialized();

            LoadDatabases();

            var save = EterniusSaveSystem.Current;
            Level = Mathf.Clamp(save.level, 1, MaxLevel);
            Xp = Mathf.Max(0, save.xp);
            XpToNext = EterniusLevels.XpToNext(Level);
            Coins = Mathf.Max(0, save.coins);
            ChestsOpened = 0;

            var hero = GetHeroData(EterniusSessionConfig.ActiveHeroId);
            var diff = GetActiveDifficulty();
            int bonusLives = (hero?.bonusLives ?? 0) + (diff?.lives ?? 0);
            _baseMaxHp = Mathf.Max(60f, (5 + bonusLives) * 20f) * (hero?.healthMult ?? 1f);
            _baseMaxMana = 100f * (hero?.manaMult ?? 1f);

            RecalculateStats(true);
            ActiveBoss = null;
            State = RunState.Running;
        }

        private void Start()
        {
            // Auto-attach Step 5 & 6 systems if not already present on GameRoot so existing Level01 scene gets them cleanly
            if (FindAnyObjectByType<EterniusBiomeWeather>() == null)
            {
                var bw = gameObject.AddComponent<EterniusBiomeWeather>();
                var loader = FindAnyObjectByType<EterniusLevelLoader>();
                if (loader != null && loader.LoadedLevel != null)
                    bw.ApplyBiome(loader.LoadedLevel, loader.catalog);
                if (EterniusHeroController.Instance != null)
                    bw.SetFollowTarget(EterniusHeroController.Instance.transform);
            }
            if (FindAnyObjectByType<EterniusMinimap>() == null)
                gameObject.AddComponent<EterniusMinimap>();
            if (FindAnyObjectByType<EterniusMenusUI>() == null)
                gameObject.AddComponent<EterniusMenusUI>();
            gameObject.AddComponent<EterniusHealthBars>();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void LoadDatabases()
        {
            string baseDir = Path.Combine(Application.streamingAssetsPath, "Eternius", "Data");

            string enemiesPath = Path.Combine(baseDir, "enemies.json");
            if (File.Exists(enemiesPath))
                EnemiesDb = JsonConvert.DeserializeObject<EnemiesDatabase>(File.ReadAllText(enemiesPath));

            string heroesPath = Path.Combine(baseDir, "heroes_and_abilities.json");
            if (File.Exists(heroesPath))
                HeroesDb = JsonConvert.DeserializeObject<HeroesDatabase>(File.ReadAllText(heroesPath));

            string itemsPath = Path.Combine(baseDir, "items_and_shop.json");
            if (File.Exists(itemsPath))
                ItemsDb = JsonConvert.DeserializeObject<ItemsDatabase>(File.ReadAllText(itemsPath));

            string catalogPath = Path.Combine(baseDir, "levels_catalog.json");
            if (File.Exists(catalogPath))
                LevelsCatalog = JsonConvert.DeserializeObject<LevelsCatalog>(File.ReadAllText(catalogPath));
        }

        public void RecalculateStats(bool refill = false)
        {
            int heart = EterniusSaveSystem.GetGearStatCount("heart", ItemsDb);
            int mind = EterniusSaveSystem.GetGearStatCount("mind", ItemsDb);
            MaxHp = _baseMaxHp + (Level - 1) * 10f + heart * 20f + EterniusTalents.BonusMaxHp;
            MaxMana = _baseMaxMana + mind * 20f + EterniusTalents.BonusMaxMana;
            ManaRegenPerSec = 12f + mind * 2.2f + EterniusTalents.BonusManaRegen;
            if (refill)
            {
                Hp = MaxHp;
                Mana = MaxMana;
            }
            else
            {
                Hp = Mathf.Min(Hp, MaxHp);
                Mana = Mathf.Min(Mana, MaxMana);
            }
        }

        public void NotifyGearChanged()
        {
            Coins = EterniusSaveSystem.Current.coins;
            RecalculateStats(false);
            GearChanged?.Invoke();
        }

        public EnemyArchetype GetArchetype(string id)
        {
            if (EnemiesDb?.archetypes == null) return null;
            foreach (var a in EnemiesDb.archetypes)
                if (a.id == id) return a;
            return null;
        }

        public BossData GetBossData(string id)
        {
            if (EnemiesDb?.bosses == null) return null;
            foreach (var b in EnemiesDb.bosses)
                if (b.id == id) return b;
            return null;
        }

        public HeroData GetHeroData(string id)
        {
            if (HeroesDb?.heroes == null || HeroesDb.heroes.Count == 0) return null;
            foreach (var h in HeroesDb.heroes)
                if (h.id == id) return h;
            return HeroesDb.heroes[0];
        }

        public GateCatalogEntry GetGateEntry(int index)
        {
            if (LevelsCatalog?.gates == null || index < 0 || index >= LevelsCatalog.gates.Count) return null;
            return LevelsCatalog.gates[index];
        }

        public DifficultyTier GetActiveDifficulty()
        {
            if (LevelsCatalog?.difficultyTiers == null || LevelsCatalog.difficultyTiers.Count == 0)
                return new DifficultyTier { name = "Awakening", health = 1f, speed = 1f, foes = 1f };
            int idx = Mathf.Clamp(EterniusSessionConfig.ActiveDifficultyIndex, 0, LevelsCatalog.difficultyTiers.Count - 1);
            return LevelsCatalog.difficultyTiers[idx];
        }

        public int GetDamageReductionStacks() => EterniusSaveSystem.GetGearStatCount("hide", ItemsDb);
        public int GetLeechStacks() => EterniusSaveSystem.GetGearStatCount("leech", ItemsDb);

        private void Update()
        {
            if (State != RunState.Running || IsPaused) return;
            if (Mana < MaxMana)
                Mana = Mathf.Min(MaxMana, Mana + ManaRegenPerSec * Time.deltaTime);
        }

        public void RegisterBoss(EterniusBoss boss)
        {
            ActiveBoss = boss;
        }

        public void ShowBanner(string msg, float duration = 3.2f)
        {
            BannerRequested?.Invoke(msg, duration);
        }

        public void DamagePlayer(float dmg)
        {
            if (State != RunState.Running || dmg <= 0f) return;
            bool shielded = IsShielded;
            if (shielded) dmg *= 0.30f;

            float hideMult = Mathf.Max(0.45f, 1f - GetDamageReductionStacks() * 0.08f);
            dmg *= hideMult * EterniusTalents.DamageTakenMult * EterniusShrinesAndElites.ActiveShrineDamageTakenMult;

            Hp = Mathf.Max(0f, Hp - dmg);
            EterniusAudio.Instance?.PlayHurt();
            PlayerDamaged?.Invoke(dmg, shielded);

            if (Hp <= 0f)
                Lose();
        }

        /// <summary>For heals of a fixed size, so they stay worth having as health grows.</summary>
        public void HealScaled(float amount) => HealPlayer(amount * EterniusLevels.MonsterHit(Level));

        public void HealPlayer(float amount)
        {
            if (State != RunState.Running || amount <= 0f) return;
            float actual = Mathf.Min(MaxHp, Hp + amount) - Hp;
            Hp += actual;
            if (actual >= 0.5f)
                PlayerHealed?.Invoke(actual);
        }

        public bool SpendMana(float cost)
        {
            if (Mana < cost) return false;
            Mana -= cost;
            return true;
        }

        public void AddMana(float amount)
        {
            Mana = Mathf.Min(MaxMana, Mana + amount);
        }

        public void AddRewards(int xp, int coins, bool isChest = false)
        {
            if (coins > 0)
            {
                Coins += coins;
                EterniusSaveSystem.Current.coins = Coins;
            }
            if (!isChest)
            {
                int leech = GetLeechStacks();
                float healAmt = leech * 4f + EterniusTalents.KillHealBonus;
                if (healAmt > 0f) HealScaled(healAmt);
            }
            if (isChest)
            {
                ChestsOpened++;
                ShowBanner($"Treasure Opened! +{coins} Coins, +10% Damage!", 2.8f);
            }
            if (xp > 0)
            {
                Xp += EterniusLevels.XpFor(xp, EterniusSessionConfig.ActiveLevelIndex);
                int before = Level;
                while (Xp >= XpToNext && Level < MaxLevel)
                {
                    Xp -= XpToNext;
                    Level++;
                    XpToNext = EterniusLevels.XpToNext(Level);
                }
                if (Level > before)
                {
                    RecalculateStats(true);
                    ShowBanner(Level >= MaxLevel ? $"Level {Level}! You have reached the top" : $"Level Up! Now Level {Level}", 2.8f);
                }
                if (Level >= MaxLevel) Xp = 0; // nothing left to fill
                EterniusSaveSystem.Current.level = Level;
                EterniusSaveSystem.Current.xp = Xp;
            }
            EterniusSaveSystem.Save();
        }

        public void SetPaused(bool paused)
        {
            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
        }

        public void TogglePause()
        {
            SetPaused(!IsPaused);
        }

        public void LoadGate(int levelIndex)
        {
            var gate = GetGateEntry(levelIndex);
            string jsonPath = gate != null ? gate.layoutDataJson : "Levels/Data/level_01_janus.json";
            EterniusSessionConfig.SelectLevel(levelIndex, jsonPath);
            Time.timeScale = 1f;
            IsPaused = false;
            EterniusCombatTarget.ActiveTargets.Clear();
            string here = SceneManager.GetActiveScene().name;
            SceneManager.LoadScene(here == EterniusOpenWorld.SceneName ? EterniusOpenWorld.DungeonScene : here);
        }

        public void NextGate()
        {
            int next = EterniusSessionConfig.ActiveLevelIndex + 1;
            if (next < (LevelsCatalog?.gates?.Count ?? 14)) LoadGate(next);
            else LoadGate(0);
        }

        public void Win()
        {
            if (State != RunState.Running) return;
            State = RunState.Won;
            EterniusAudio.Instance?.PlayVictory();
            StateChanged?.Invoke(State);
        }

        public void Lose()
        {
            if (State != RunState.Running) return;
            State = RunState.Lost;
            EterniusAudio.Instance?.PlayDefeat();
            StateChanged?.Invoke(State);
        }

        public void RestartRun()
        {
            Time.timeScale = 1f;
            IsPaused = false;
            EterniusCombatTarget.ActiveTargets.Clear();
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }
}
