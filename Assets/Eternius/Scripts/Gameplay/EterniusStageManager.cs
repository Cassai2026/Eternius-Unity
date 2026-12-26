using System.Collections.Generic;
using Eternius.Core;
using Eternius.Data;
using Eternius.World;
using UnityEngine;

namespace Eternius.Gameplay
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class EterniusStageManager : MonoBehaviour
    {
        public static EterniusStageManager Instance { get; private set; }

        public EterniusAssetCatalog catalog;
        public EterniusLevelLoader levelLoader;
        public EterniusGameLoop gameLoop;

        public int CurrentStageIndex { get; private set; }
        public int TotalStages { get; private set; }
        public string CurrentStageName { get; private set; } = "";
        public string ObjectiveText { get; private set; } = "";
        public bool BossSpawned { get; private set; }

        private LevelData _level;
        private readonly List<EterniusLightBeacon> _stageLights = new List<EterniusLightBeacon>();
        private readonly List<EterniusLightBeacon> _bonusLights = new List<EterniusLightBeacon>();
        private readonly List<EterniusDarkWell> _stageWells = new List<EterniusDarkWell>();
        private readonly List<EterniusEnemy> _stageGuardians = new List<EterniusEnemy>();
        private readonly List<EterniusEnemy> _holdWaveEnemies = new List<EterniusEnemy>();
        private int _lightsTotal, _lightsGot;
        private int _wellsTotal, _wellsBroken;
        private int _guardsTotal, _guardsDefeated;
        private float _holdRemaining;
        private float _holdWaveTimer;
        private float _crumbleTickTimer;
        private GameObject _holdRing;
        private Material _holdRingMat;
        private GameObject _waypoint;
        private Material _waypointMat;
        private Transform _dynamicRoot;

        // the newer levels fight in bigger groups: a crowd, then reinforcements led by a larger one
        private bool Grand => _level != null && (_level.tiles != null || _level.cave != null || _level.summit != null || _level.journey != null);
        private readonly List<EterniusEnemy> _crowd = new List<EterniusEnemy>();

        // two arenas joined by a gap each keep their own fight, with their own reinforcements
        private int Place(Vector3 at)
        {
            if (_level?.tiles == null) return 0;
            int best = 0;
            float least = float.MaxValue;
            for (int i = 0; i < _level.tiles.Count; i++)
            {
                float d = (EterniusCoords.ToUnityPos(_level.tiles[i].posMeters) - at).sqrMagnitude;
                if (d < least) { least = d; best = i; }
            }
            return best;
        }
        private readonly List<(string kind, Vector3 pos, bool leader)> _reserve = new List<(string, Vector3, bool)>();

        // Small beasts grow the most and the giants hardly at all, so the boss is always the biggest thing there.
        private static float Bulk(string kind, bool leader) => kind switch
        {
            "wolf" or "spider" or "imp" => leader ? 2.1f : 1.5f,
            "brute" or "golem" or "champion" or "drake" or "treant_thin" or "treant_stump" => leader ? 1.35f : 1.12f,
            _ => leader ? 1.7f : 1.3f,
        };

        private void Join(string kind, Vector3 pos, bool leader)
        {
            var e = EterniusEnemy.Spawn(catalog, gameLoop?.GetArchetype(TreeStats(kind)), kind, pos, false, null, leader ? 1.8f : 0.7f, Bulk(kind, leader), null, _dynamicRoot);
            if (e == null) return;
            e.AttackDamage *= leader ? 1.1f : 0.65f; // more of them, so each one hits softer
            _crowd.Add(e);
        }

        private void Reinforce()
        {
            if (_reserve.Count == 0 || PendingDoor != null) return;
            _crowd.RemoveAll(e => e == null || !e.IsAlive);
            int here = Place(_reserve[0].pos);
            if (_crowd.FindAll(e => Place(e.transform.position) == here).Count > 2)
            {
                var next = _reserve.Find(r => Place(r.pos) != here); // the other arena may be ready for its own
                if (next.kind == null) return;
                here = Place(next.pos);
                if (_crowd.FindAll(e => Place(e.transform.position) == here).Count > 2) return;
            }
            var coming = _reserve.FindAll(r => Place(r.pos) == here);
            _reserve.RemoveAll(r => Place(r.pos) == here);
            foreach (var r in coming) Join(r.kind, r.pos, r.leader);
            gameLoop?.ShowBanner("More are coming!", 2f);
        }
        private bool _allStagesDone;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            foreach (var b in _stageLights)
                if (b != null) b.OnCollected -= HandleLightCollected;
            if (_waypointMat != null) Destroy(_waypointMat);
            if (_holdRingMat != null) Destroy(_holdRingMat);
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            if (levelLoader == null) levelLoader = FindAnyObjectByType<EterniusLevelLoader>();
            if (gameLoop == null) gameLoop = EterniusGameLoop.Instance;

            _level = levelLoader?.LoadedLevel ?? levelLoader?.LoadJsonOnly();
            EterniusMobs.Level = _level?.levelNumber ?? 0;
            if (_level?.stages == null || _level.stages.Count == 0) return;

            var dr = new GameObject("StageObjects");
            dr.transform.SetParent(transform, false);
            _dynamicRoot = dr.transform;

            // Wire Chests spawned by EterniusLevelLoader
            if (levelLoader != null && levelLoader.SpawnedChests != null)
            {
                for (int i = 0; i < levelLoader.SpawnedChests.Count; i++)
                {
                    var chGo = levelLoader.SpawnedChests[i];
                    if (chGo == null) continue;
                    var ci = chGo.GetComponent<EterniusChestInteractable>() ?? chGo.AddComponent<EterniusChestInteractable>();
                    ci.Rare = chGo.name.Contains("Rare");
                }
            }

            CreateWaypointMarker();

            TotalStages = _level.stages.Count;
            ActivateStage(0);
        }

        private static string TreeStats(string kind) => EterniusMobs.Stats(kind);

        private void CreateWaypointMarker()
        {
            _waypoint = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _waypoint.name = "ObjectiveWaypoint";
            Destroy(_waypoint.GetComponent<Collider>());
            _waypoint.transform.localScale = new Vector3(0.85f, 0.03f, 0.85f);
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            _waypointMat = new Material(shader) { color = new Color(0.95f, 0.78f, 0.30f) };
            _waypoint.GetComponent<Renderer>().sharedMaterial = _waypointMat;
            _waypoint.SetActive(false);
        }

        /// <summary>Parts finished so far; the gates open on this.</summary>
        public int ClearedStages { get; private set; }

        /// <summary>The open gate the hero has yet to go through, or null.</summary>
        public Transform PendingDoor { get; private set; }

        public void OnPortalUsed(int afterStage)
        {
            if (PendingDoor == null || afterStage != CurrentStageIndex) return;
            PendingDoor = null;
            ActivateStage(CurrentStageIndex + 1);
        }

        public void ActivateStage(int idx)
        {
            if (_level?.stages == null || idx < 0 || idx >= _level.stages.Count) return;

            CurrentStageIndex = idx;
            ClearedStages = idx;
            PendingDoor = null;
            var st = _level.stages[idx];
            CurrentStageName = st.name;

            foreach (var b in _stageLights)
            {
                if (b == null) continue;
                b.OnCollected -= HandleLightCollected;
                Destroy(b.gameObject);
            }
            foreach (var b in _bonusLights)
            {
                if (b != null) Destroy(b.gameObject);
            }
            _stageLights.Clear();
            _bonusLights.Clear();
            _stageWells.Clear();
            _stageGuardians.Clear();
            _holdWaveEnemies.Clear();
            _crowd.Clear();
            _reserve.Clear();
            _lightsTotal = _lightsGot = 0;
            _wellsTotal = _wellsBroken = 0;
            _guardsTotal = _guardsDefeated = 0;
            _holdRemaining = 0f;
            _holdWaveTimer = 0f;
            _crumbleTickTimer = 0f;
            if (_holdRing != null) { Destroy(_holdRing); _holdRing = null; }
            if (_holdRingMat != null) { Destroy(_holdRingMat); _holdRingMat = null; }

            // Spawn Lights (only track objective lights on "lights"/"altar" stages)
            bool isLightStage = st.kind == "lights" || st.kind == "altar";
            if (st.lights != null)
            {
                foreach (var lp in st.lights)
                {
                    var b = EterniusLightBeacon.Spawn(EterniusCoords.ToUnityPos(lp.posMeters), lp.kind ?? "true", _dynamicRoot, catalog);
                    if (isLightStage)
                    {
                        b.OnCollected += HandleLightCollected;
                        _stageLights.Add(b);
                    }
                    else
                    {
                        // Bonus healing/mana beacons on non-light stages (L3-L7): never clear stages early or hijack waypoints
                        _bonusLights.Add(b);
                    }
                }
                _lightsTotal = isLightStage ? _stageLights.Count : 0;
            }

            // Spawn Dark Wells
            var wraithArch = gameLoop?.GetArchetype("wraith");
            if (st.wells != null)
            {
                foreach (var wp in st.wells)
                {
                    var w = EterniusDarkWell.Spawn(catalog, wraithArch, EterniusCoords.ToUnityPos(wp.posMeters), st.wellHpScale > 0.1f ? st.wellHpScale : 1f, _dynamicRoot);
                    w.Destroyed += HandleWellDestroyed;
                    _stageWells.Add(w);
                }
                _wellsTotal = _stageWells.Count;
            }

            // Spawn Guardians / Champions
            if (st.guardians != null)
            {
                foreach (var gd in st.guardians)
                {
                    var arch = gameLoop?.GetArchetype(TreeStats(gd.kind ?? "champion"));
                    float rawSize = gd.sizeMult > 0.1f ? gd.sizeMult : 1.15f;
                    float sizeMult = _level?.cave != null ? Mathf.Clamp(rawSize, 0.5f, 2.5f) : Mathf.Clamp(rawSize, 1.0f, 1.45f) * (Grand && _level.cave == null ? Mathf.Max(1f, Bulk(gd.kind ?? "champion", false) / 1.12f) : 1f);
                    var g = EterniusEnemy.Spawn(
                        catalog,
                        arch,
                        gd.kind ?? "champion",
                        EterniusCoords.ToUnityPos(gd.posMeters),
                        true,
                        gd.name,
                        Mathf.Min(2.2f, gd.hpMult > 0.1f ? gd.hpMult * 0.55f : 1.0f),
                        sizeMult,
                        gd.power,
                        _dynamicRoot,
                        gd.body,
                        gd.tint);
                    g.Died += HandleGuardianDied;
                    _stageGuardians.Add(g);
                }
                _guardsTotal = _stageGuardians.Count;
            }

            // A boss cave's guards do not stand alone: some of the place's own creatures wait beside each of them
            if (_level?.cave != null && st.guardians != null && (st.packs == null || st.packs.Count == 0))
            {
                var here = EterniusMobs.Kinds(EterniusMobs.Here);
                int made = 0;
                foreach (var gd in st.guardians)
                {
                    Vector3 beside = EterniusCoords.ToUnityPos(gd.posMeters);
                    for (int i = 0; i < 3 && _crowd.Count < 8; i++)
                    {
                        float a = i * Mathf.PI * 2f / 3f + 0.5f;
                        Join(here[made++ % here.Length], beside + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 4.5f, false);
                    }
                    for (int i = 0; i < 2 && _reserve.Count < 5; i++)
                        _reserve.Add((here[made++ % here.Length], beside + new Vector3(i * 4f - 2f, 0f, -4f), _reserve.Count == 0));
                }
            }

            // Spawn ambient enemy packs (capped so the laptop stays smooth)
            if (st.packs != null)
            {
                int spawned = 0;
                int place = -1, held = 0;
                foreach (var pk in st.packs)
                {
                    int its = Place(EterniusCoords.ToUnityPos(pk.posMeters));
                    if (Grand && its != place) { place = its; spawned = 0; held = 0; } // each arena has a crowd of its own
                    if (Grand)
                    {
                        var here = EterniusMobs.Kinds(EterniusMobs.Here);
                        Vector3 middle = EterniusCoords.ToUnityPos(pk.posMeters);
                        string Kind(int i) => pk.kinds != null && pk.kinds.Count > 0 ? pk.kinds[i % pk.kinds.Count] : here[(i + idx) % here.Length];
                        int crowd = Mathf.Clamp(pk.size + 2, 4, 5);
                        for (int i = 0; i < crowd && spawned < 10; i++, spawned++)
                        {
                            float a = i * Mathf.PI * 2f / crowd;
                            Join(Kind(i), middle + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 3.2f, false);
                        }
                        for (int i = 0; i < 3 && held < 6; i++, held++) // the first of each lot leads
                            _reserve.Add((Kind(i + 1), middle + new Vector3((i - 1) * 3.5f, 0f, i == 0 ? 2.5f : 1f), held == 0));
                        continue;
                    }
                    int n = Mathf.Clamp(pk.size, 2, 3);
                    Vector3 center = EterniusCoords.ToUnityPos(pk.posMeters);
                    for (int i = 0; i < n && spawned < 6; i++)
                    {
                        // a pack is what the level lists, or else the monsters of that kind of place
                        var local = EterniusMobs.Kinds(EterniusMobs.Here);
                        string kind = pk.kinds != null && pk.kinds.Count > 0 ? pk.kinds[i % pk.kinds.Count] : local[(spawned + idx) % local.Length];
                        Vector3 pos = center + new Vector3(Mathf.Cos(i * 2.1f) * 1.8f, 0f, Mathf.Sin(i * 2.1f) * 1.8f);
                        EterniusEnemy.Spawn(catalog, gameLoop?.GetArchetype(TreeStats(kind)), kind, pos, false, null, 0.9f, 1f, null, _dynamicRoot);
                        spawned++;
                    }
                }
            }

            // Hold circle setup for Levels 3-14 compatibility
            if (st.kind == "hold" && st.holdCircle != null)
            {
                _holdRemaining = st.holdCircle.durationSec;
                _holdRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                _holdRing.name = "HoldRing";
                Destroy(_holdRing.GetComponent<Collider>());
                _holdRing.transform.SetParent(_dynamicRoot, false);
                var ringAt = EterniusCoords.ToUnityPos(st.holdCircle.posMeters);
                World.EterniusJourney.Stand(ref ringAt);
                _holdRing.transform.position = ringAt + Vector3.up * 0.12f;
                float r = Mathf.Max(2f, st.holdCircle.radiusMeters);
                _holdRing.transform.localScale = new Vector3(r * 2f, 0.08f, r * 2f);
                var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
                _holdRingMat = new Material(sh) { color = new Color(1f, 0.85f, 0.35f) };
                _holdRing.GetComponent<Renderer>().sharedMaterial = _holdRingMat;
            }

            UpdateObjectiveText();
            gameLoop?.ShowBanner($"Stage {idx + 1}/{TotalStages}: {st.name}", 2.8f);
        }

        private void HandleLightCollected(EterniusLightBeacon beacon)
        {
            _lightsGot++;
            UpdateObjectiveText();
            CheckStageClear();
        }

        private void HandleWellDestroyed(EterniusDarkWell well)
        {
            _wellsBroken++;
            UpdateObjectiveText();
            CheckStageClear();
        }

        private void HandleGuardianDied(EterniusEnemy guard)
        {
            _guardsDefeated++;
            UpdateObjectiveText();
            CheckStageClear();
        }

        private void Update()
        {
            if (_allStagesDone)
            {
                if (_waypoint != null) _waypoint.SetActive(false);
                return;
            }

            Reinforce();
            var st = _level?.stages != null && CurrentStageIndex < _level.stages.Count ? _level.stages[CurrentStageIndex] : null;
            if (st != null && st.kind == "hold" && st.holdCircle != null && _holdRemaining > 0f)
            {
                var hero = EterniusHeroController.Instance;
                Vector3 c = _holdRing != null ? _holdRing.transform.position : EterniusCoords.ToUnityPos(st.holdCircle.posMeters);
                if (hero != null && Vector2.Distance(new Vector2(hero.transform.position.x, hero.transform.position.z), new Vector2(c.x, c.z)) <= st.holdCircle.radiusMeters)
                {
                    _holdRemaining = Mathf.Max(0f, _holdRemaining - Time.deltaTime);
                    UpdateObjectiveText();
                    if (_holdRemaining <= 0f) CheckStageClear();
                }

                // Spawn hold-circle waves (L4, L5, L7)
                if (_holdRemaining > 0f && st.holdCircle.waveEnemyKinds != null && st.holdCircle.waveEnemyKinds.Count > 0)
                {
                    _holdWaveTimer += Time.deltaTime;
                    if (_holdWaveTimer >= 5.5f)
                    {
                        _holdWaveTimer = 0f;
                        _holdWaveEnemies.RemoveAll(e => e == null || !e.IsAlive);
                        if (_holdWaveEnemies.Count < 3)
                        {
                            string kind = st.holdCircle.waveEnemyKinds[Random.Range(0, st.holdCircle.waveEnemyKinds.Count)];
                            Vector3 spawnPos;
                            if (st.holdCircle.spawnPointsMeters != null && st.holdCircle.spawnPointsMeters.Count > 0)
                                spawnPos = EterniusCoords.ToUnityPos(st.holdCircle.spawnPointsMeters[Random.Range(0, st.holdCircle.spawnPointsMeters.Count)]);
                            else
                            {
                                float ang = Random.Range(0f, Mathf.PI * 2f);
                                spawnPos = c + new Vector3(Mathf.Cos(ang) * 9f, 0f, Mathf.Sin(ang) * 9f);
                            }
                            var waveEnemy = EterniusEnemy.Spawn(catalog, gameLoop?.GetArchetype(TreeStats(kind)), kind, spawnPos, false, null, 0.8f, 1f, null, _dynamicRoot);
                            if (waveEnemy != null) _holdWaveEnemies.Add(waveEnemy);
                        }
                    }
                }
            }

            // Level 4 (Apep) crumbleFloor periodic tick (prevents per-frame hurt audio spam)
            if (st != null && st.crumbleFloorMeters > 10f && EterniusHeroController.Instance != null)
            {
                var hPos = EterniusHeroController.Instance.transform.position;
                float dist = new Vector2(hPos.x, hPos.z).magnitude;
                if (dist > st.crumbleFloorMeters)
                {
                    _crumbleTickTimer += Time.deltaTime;
                    if (_crumbleTickTimer >= 0.65f)
                    {
                        _crumbleTickTimer = 0f;
                        EterniusHeroController.Instance.ReceiveEnemyHit(5f);
                    }
                }
                else
                {
                    _crumbleTickTimer = 0f;
                }
            }

            UpdateWaypoint();
        }

        private void UpdateWaypoint()
        {
            if (_waypoint == null) return;
            var st = _level?.stages != null && CurrentStageIndex < _level.stages.Count ? _level.stages[CurrentStageIndex] : null;
            Transform target = PendingDoor;
            if (st != null && PendingDoor == null)
            {
                switch (st.kind)
                {
                    case "lights":
                    case "altar":
                        foreach (var b in _stageLights) if (b != null && !b.Collected) { target = b.transform; break; }
                        break;
                    case "wells":
                        foreach (var w in _stageWells) if (w != null && w.IsAlive) { target = w.transform; break; }
                        break;
                    case "guardians":
                    case "champion":
                        foreach (var g in _stageGuardians) if (g != null && g.IsAlive) { target = g.transform; break; }
                        break;
                    case "hold":
                        target = _holdRing != null ? _holdRing.transform : null;
                        break;
                }
            }

            if (target != null)
            {
                _waypoint.SetActive(true);
                _waypoint.transform.position = target.position + Vector3.up * (4.6f + Mathf.Sin(Time.time * 3.5f) * 0.45f);
            }
            else
            {
                _waypoint.SetActive(false);
            }
        }

        private void UpdateObjectiveText()
        {
            if (_allStagesDone)
            {
                string bossName = gameLoop?.GetBossData(_level?.id)?.name;
                if (string.IsNullOrEmpty(bossName)) bossName = "the Guardian";
                ObjectiveText = !BossSpawned ? "Journey Complete"
                    : !string.IsNullOrEmpty(_level?.bossName) ? $"Defeat {_level.bossName}!" : $"Defeat {bossName} at the Great Gate!";
                return;
            }

            var st = _level.stages[CurrentStageIndex];
            ObjectiveText = st.kind switch
            {
                "lights" => $"Stage {CurrentStageIndex + 1}/{TotalStages}: {st.name} — Gather Lights ({_lightsGot}/{_lightsTotal})",
                "altar" => $"Stage {CurrentStageIndex + 1}/{TotalStages}: {st.name} — Awaken the Altar ({_lightsGot}/{_lightsTotal})",
                "wells" => $"Stage {CurrentStageIndex + 1}/{TotalStages}: {st.name} — Destroy Dark Wells ({_wellsBroken}/{_wellsTotal})",
                "guardians" or "champion" => $"Stage {CurrentStageIndex + 1}/{TotalStages}: {st.name} — Defeat Guardians ({_guardsDefeated}/{_guardsTotal})",
                "hold" => $"Stage {CurrentStageIndex + 1}/{TotalStages}: {st.name} — Hold the Seal ({_holdRemaining:F0}s)",
                _ => $"Stage {CurrentStageIndex + 1}/{TotalStages}: {st.name}",
            };
        }

        private void CheckStageClear()
        {
            if (_allStagesDone || PendingDoor != null || _level?.stages == null || CurrentStageIndex >= _level.stages.Count) return;

            var st = _level.stages[CurrentStageIndex];
            bool cleared = st.kind switch
            {
                "lights" or "altar" => _lightsGot >= _lightsTotal,
                "wells" => _wellsBroken >= _wellsTotal,
                "guardians" or "champion" => _guardsDefeated >= _guardsTotal,
                "hold" => _holdRemaining <= 0f,
                _ => false,
            };

            if (!cleared) return;

            EterniusAudio.Instance?.PlayGateOpen();
            gameLoop?.AddRewards(60, 20, false);
            gameLoop?.HealScaled(25f);

            if (st.opensBarrierIndex >= 0 && levelLoader != null)
            {
                levelLoader.OpenBarrier(st.opensBarrierIndex);
                string msg = !string.IsNullOrEmpty(st.clearMessage) ? st.clearMessage : $"{st.name} Cleared — Gate Unlocked!";
                gameLoop?.ShowBanner(msg, 3.6f);
                if (CurrentStageIndex + 1 < _level.stages.Count)
                {
                    ClearedStages = CurrentStageIndex + 1;
                    foreach (var portal in FindObjectsByType<Eternius.World.EterniusTilePortal>())
                        if (!portal.Secret && portal.AfterStage == CurrentStageIndex) PendingDoor = portal.transform;
                    if (PendingDoor == null) ActivateStage(CurrentStageIndex + 1);
                    else
                    {
                        ObjectiveText = "The gate is open: walk into the light";
                        gameLoop?.ShowBanner("Gate open! Walk into the light", 4f);
                    }
                }
            }
            else
            {
                _allStagesDone = true;
                SpawnBoss();
                UpdateObjectiveText();
            }
        }

        private void SpawnBoss()
        {
            if (BossSpawned) return;
            BossSpawned = true;
            Vector3 courtPos = _level?.bossCourt != null ? EterniusCoords.ToUnityPos(_level.bossCourt.posMeters) : new Vector3(0f, 0f, -34.46f);
            string bossId = _level?.id ?? "janus";
            var bossData = gameLoop?.GetBossData(bossId);
            var diff = gameLoop?.GetActiveDifficulty();
            var boss = EterniusBoss.Spawn(catalog, bossData, courtPos, diff?.health ?? 1f, diff?.speed ?? 1f, _dynamicRoot);
            if (boss == null || !Grand || _level.cave != null) return;
            float low = float.MaxValue, high = float.MinValue; // outside the caves it stands about seven metres tall
            foreach (var r in boss.GetComponentsInChildren<Renderer>())
            {
                if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;
                low = Mathf.Min(low, r.bounds.min.y);
                high = Mathf.Max(high, r.bounds.max.y);
            }
            if (high > low) boss.Grow(Mathf.Clamp(7f / (high - low), 1.25f, 2.3f), 0f);
        }
    }
}
