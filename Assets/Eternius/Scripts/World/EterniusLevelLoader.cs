using System.Collections.Generic;
using System.IO;
using Eternius.Core;
using Eternius.Data;
using Eternius.Gameplay;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Rendering;

namespace Eternius.World
{
    public class EterniusLevelLoader : MonoBehaviour
    {
        public EterniusAssetCatalog catalog;
        public string levelFile = "Levels/Data/level_01_janus.json";
        public bool loadOnAwakeIfEmpty = true;

        private EterniusElevation _shape;
        public EterniusElevation Shape => _shape;
        public LevelData LoadedLevel { get; private set; }
        public List<GameObject> SpawnedBarriers { get; } = new List<GameObject>();
        public List<GameObject> SpawnedChests { get; } = new List<GameObject>();
        public GameObject TerrainRoot { get; private set; }
        public GameObject BarriersRoot { get; private set; }
        public GameObject FencesRoot { get; private set; }

        public int BuildingsCount { get; private set; }
        public int PropsCount { get; private set; }
        public int ExtraModelsCount { get; private set; }
        public int TreesCount { get; private set; }
        public int ClutterCount { get; private set; }
        public int FoliageCount { get; private set; }
        public int FencesCount { get; private set; }
        public int MissingPrefabsCount { get; private set; }

        private void Awake()
        {
            EterniusSessionConfig.EnsureInitialized();
            bool switchLevel = !string.IsNullOrEmpty(EterniusSessionConfig.ActiveLevelFile) &&
                !string.Equals(EterniusSessionConfig.ActiveLevelFile, levelFile, System.StringComparison.OrdinalIgnoreCase);

            // always build at play time, so nothing saved in the scene keeps the old, smaller layout
            if (switchLevel) levelFile = EterniusSessionConfig.ActiveLevelFile;
            BuildLevelInScene();
            EnlargeGround();
            RebuildNavMeshIfPresent();

            ApplyBiomeIfPossible();
        }

        // The painted ground belongs to the scene, so it is stretched on a copy to match the bigger layout.
        private void EnlargeGround()
        {
            if (!Application.isPlaying || _shape != null) return; // a shaped level has already made its ground
            foreach (var terrain in Terrain.activeTerrains)
            {
                if (terrain.name != "PBR_UnityTerrain") continue;
                var data = Instantiate(terrain.terrainData);
                var size = data.size;
                data.size = new Vector3(size.x * EterniusLevelScale.Factor, size.y, size.z * EterniusLevelScale.Factor);
                terrain.terrainData = data;
                var collider = terrain.GetComponent<TerrainCollider>();
                if (collider != null) collider.terrainData = data;
                var p = terrain.transform.position;
                terrain.transform.position = new Vector3(p.x * EterniusLevelScale.Factor, p.y, p.z * EterniusLevelScale.Factor);
                // level 1 is painted on this terrain, so the plain mesh under it only supplies the collision
                var plain = TerrainRoot != null ? TerrainRoot.transform.Find("Terrain") : null;
                if (LoadedLevel != null && LoadedLevel.levelNumber <= 1 && plain != null)
                    foreach (var r in plain.GetComponentsInChildren<Renderer>()) r.enabled = false;
            }
        }

        public void RebuildNavMeshIfPresent()
        {
            var nav = GetComponent<Unity.AI.Navigation.NavMeshSurface>();
            if (nav == null) return;
            SetBarrierCollidersEnabled(false);
            Physics.SyncTransforms();
            nav.BuildNavMesh();
            SetBarrierCollidersEnabled(true);
        }

        public void ApplyBiomeIfPossible()
        {
            if (LoadedLevel == null) return;
            var bw = FindAnyObjectByType<EterniusBiomeWeather>();
            if (bw != null) bw.ApplyBiome(LoadedLevel, catalog);
        }

        public LevelData LoadJsonOnly()
        {
            string fullPath = Path.Combine(Application.streamingAssetsPath, "Eternius", levelFile.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(fullPath))
            {
                Debug.LogError($"[EterniusLevelLoader] Level JSON not found: {fullPath}");
                return null;
            }
            string json = File.ReadAllText(fullPath);
            LoadedLevel = JsonConvert.DeserializeObject<LevelData>(json);
            _shape = EterniusElevation.For(LoadedLevel);
            EterniusLevelScale.Apply(LoadedLevel, _shape);
            return LoadedLevel;
        }

        private void RebuildRuntimeRefs()
        {
            SpawnedBarriers.Clear();
            SpawnedChests.Clear();
            var bRoot = transform.Find("Barriers");
            if (bRoot != null)
            {
                BarriersRoot = bRoot.gameObject;
                foreach (Transform c in bRoot) SpawnedBarriers.Add(c.gameObject);
            }
            var cRoot = transform.Find("Chests");
            if (cRoot != null)
            {
                foreach (Transform c in cRoot) SpawnedChests.Add(c.gameObject);
            }
            var tRoot = transform.Find("LevelTerrainMesh");
            if (tRoot != null) TerrainRoot = tRoot.gameObject;
            var fRoot = transform.Find("Fences");
            if (fRoot != null) FencesRoot = fRoot.gameObject;
        }

        public bool OpenBarrier(int index)
        {
            if (index < 0 || index >= SpawnedBarriers.Count) return false;
            var go = SpawnedBarriers[index];
            if (go == null) return false;
            if (Application.isPlaying)
                EterniusVFX.SpawnGateUnlockBurst(go.transform.position, 4.5f, new Color(1f, 0.85f, 0.34f));
            go.SetActive(false);
            return true;
        }

        public void SetBarrierCollidersEnabled(bool enabled)
        {
            foreach (var b in SpawnedBarriers)
            {
                if (b == null) continue;
                foreach (var col in b.GetComponentsInChildren<Collider>(true))
                    col.enabled = enabled;
            }
        }

        public void ClearChildren()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i).gameObject;
                // level 1's painted grass is saved in the scene; nothing can rebuild it, so keep it
                if (child.name == "PBR_UnityTerrain" && LoadedLevel != null && LoadedLevel.levelNumber <= 1 && LoadedLevel.tiles == null) continue;
                if (Application.isPlaying)
                {
                    child.SetActive(false);
                    child.transform.SetParent(null, false);
                    Destroy(child);
                }
                else DestroyImmediate(child);
            }
            Physics.SyncTransforms();
            SpawnedBarriers.Clear();
            SpawnedChests.Clear();
            BuildingsCount = PropsCount = ExtraModelsCount = TreesCount = ClutterCount = FoliageCount = FencesCount = MissingPrefabsCount = 0;
        }

        public LevelData BuildLevelInScene()
        {
            if (catalog == null)
            {
                Debug.LogError("[EterniusLevelLoader] Missing EterniusAssetCatalog reference.");
                return null;
            }

            var data = LoadJsonOnly();
            if (data == null) return null;

            ClearChildren();

            // 1. Level terrain mesh (used as exact raycast source for Unity native PBR Terrain + Ponds)
            if (data.terrain != null && !string.IsNullOrEmpty(data.terrain.levelMeshGlb))
            {
                var lvlPrefab = catalog.GetPrefab(data.terrain.levelMeshGlb);
                if (lvlPrefab != null)
                {
                    TerrainRoot = Instantiate(lvlPrefab, transform);
                    TerrainRoot.name = "LevelTerrainMesh";
                    TerrainRoot.transform.localPosition = Vector3.zero;
                    TerrainRoot.transform.localRotation = Quaternion.identity;
                    TerrainRoot.transform.localScale = new Vector3(EterniusLevelScale.Factor, 1f, EterniusLevelScale.Factor);

                    string[] stripNames = { "GateBarriers", "Spawns", "Buildings", "Wells", "Props", "ExtraModels", "Trees", "Chests" };
                    foreach (var name in stripNames)
                    {
                        var node = TerrainRoot.transform.Find(name);
                        if (node != null)
                        {
                            if (Application.isPlaying) Destroy(node.gameObject);
                            else DestroyImmediate(node.gameObject);
                        }
                    }

                    var terr = TerrainRoot.transform.Find("Terrain");
                    if (terr != null)
                    {
                        foreach (var mf in terr.GetComponentsInChildren<MeshFilter>())
                        {
                            if (mf.sharedMesh == null) continue;
                            var mc = mf.gameObject.GetComponent<MeshCollider>();
                            if (mc == null) mc = mf.gameObject.AddComponent<MeshCollider>();
                            mc.sharedMesh = mf.sharedMesh;
                        }
                    }
                }
                else
                {
                    MissingPrefabsCount++;
                }
            }
            var shapedGround = ShapeGround();
            EterniusSummit.Build(this, data);
            EterniusJourney.Build(this, data);
            EterniusTileLevel.Build(this, data);
            EterniusCaveLevel.Build(this, data);
            Physics.SyncTransforms();

            var accentColor = EterniusCoords.ParseHex(data.colors?.colour, new Color(0.84f, 0.66f, 0.28f));

            // 2. Buildings (Quaternius village pieces, sunk -0.22m so foundations never float on slopes)
            var bldRoot = MakeGroup("Buildings");
            if (data.buildings != null)
            {
                for (int i = 0; i < data.buildings.Count; i++)
                {
                    var b = data.buildings[i];
                    GameObject go = null;
                    if (EterniusNewHouses.Swap(b.modelPath, i, out var model, out var width))
                    {
                        go = new GameObject($"{b.kind}_{i}");
                        go.transform.SetParent(bldRoot.transform, false);
                        go.transform.SetPositionAndRotation(EterniusCoords.ToUnityPos(b.posMeters), EterniusCoords.ToUnityRotY(b.rotYDeg));
                        if (!EterniusNewHouses.Place(go.transform, catalog, model, width)) { Destroy(go); go = null; }
                    }
                    if (go == null) go = SpawnPrefab(b.modelPath, bldRoot.transform, $"{b.kind}_{i}", b.posMeters, b.rotYDeg, new Vector3(1f, b.scaleY > 0.01f ? b.scaleY : 1f, 1f));
                    if (go == null) continue;
                    go.transform.position += Vector3.down * 0.22f;
                    AddFittedBoxCollider(go, 0.92f);
                    BuildingsCount++;
                }
            }

            // 3. Wells
            var wellRoot = MakeGroup("Wells");
            if (data.wells != null)
            {
                for (int i = 0; i < data.wells.Count; i++)
                {
                    var w = data.wells[i];
                    var go = SpawnPrefab(w.modelPath, wellRoot.transform, $"well_{i}", w.posMeters, w.rotYDeg, Vector3.one);
                    if (go == null) continue;
                    go.transform.position += Vector3.down * 0.14f;
                    AddFittedBoxCollider(go, 0.85f);
                }
            }

            // 4. Procedural Props & Landmarks (sunk slightly into terrain + flickering flames on street lanterns!)
            var propRoot = MakeGroup("Props");
            int lanternLights = 0;
            if (data.props != null)
            {
                for (int i = 0; i < data.props.Count; i++)
                {
                    var p = data.props[i];
                    float s = p.scale > 0.01f ? p.scale : 1f;
                    var go = SpawnPrefab(p.modelPath, propRoot.transform, $"{p.type}_{i}", p.posMeters, p.rotYDeg, Vector3.one * s);
                    if (go == null) continue;
                    go.transform.position += Vector3.down * 0.18f;
                    if (p.type == "lanternPost")
                    {
                        bool addLight = lanternLights < 8;
                        if (addLight) lanternLights++;
                        EterniusVFX.AttachTorchFlame(go.transform, new Vector3(0f, 3.05f, 0f), addLight, 13.5f, new Color(1f, 0.60f, 0.20f));
                    }
                    PropsCount++;
                }
            }

            // 5. Photoscanned Polyhaven Extra Models (normalized to targetHeightMeters, sunk slightly into slopes)
            var extraRoot = MakeGroup("ExtraModels");
            if (data.extraModels != null)
            {
                for (int i = 0; i < data.extraModels.Count; i++)
                {
                    var m = data.extraModels[i];
                    var go = SpawnPrefab(m.modelPath, extraRoot.transform, $"{m.name}_{i}", m.posMeters, m.rotYDeg, Vector3.one);
                    if (go == null) continue;
                    if (m.targetHeightMeters > 0.05f && TryGetBounds(go, out var bounds) && bounds.size.y > 0.01f)
                    {
                        float k = m.targetHeightMeters / bounds.size.y;
                        go.transform.localScale = Vector3.one * k;
                    }
                    if (m.name != null && m.name.StartsWith("sight_secret") && m.modelPath.StartsWith("Models/Scenery/")) Surface(go, m.modelPath);
                    go.transform.position += Vector3.down * 0.16f;
                    if (m.name != null && (m.name.Contains("rock") || m.name.Contains("boulder") || m.name.Contains("statue") || m.name.Contains("stump") || m.name.Contains("barrel")))
                        AddFittedBoxCollider(go, 0.78f);
                    ExtraModelsCount++;
                }
            }

            // 6. REAL Quaternius Nature Trees (replaces flat procedural stick cones!)
            var treeRoot = MakeGroup("Trees");
            var aliveTrees = LoadPrefabs(
                "Packs/QuaterniusNature/Pine_1.gltf",
                "Packs/QuaterniusNature/Pine_2.gltf",
                "Packs/QuaterniusNature/Pine_3.gltf",
                "Packs/QuaterniusNature/TwistedTree_1.gltf",
                "Packs/QuaterniusNature/TwistedTree_2.gltf",
                "Packs/QuaterniusNature/CommonTree_1.gltf",
                "Packs/QuaterniusNature/CommonTree_2.gltf"
            );
            var graveTrees = LoadPrefabs(
                "Packs/QuaterniusNature/DeadTree_1.gltf",
                "Packs/QuaterniusNature/DeadTree_2.gltf",
                "Packs/QuaterniusNature/DeadTree_3.gltf",
                "Packs/QuaterniusNature/TwistedTree_1.gltf",
                "Packs/QuaterniusNature/TwistedTree_3.gltf"
            );
            if (data.trees != null)
            {
                for (int i = 0; i < data.trees.Count; i++)
                {
                    var t = data.trees[i];
                    Vector3 pos = EterniusCoords.ToUnityPos(t.posMeters);
                    bool isGraveZone = data.levelNumber <= 1 && pos.z >= 4f && pos.z <= 25f;
                    var pool = (isGraveZone && graveTrees.Count > 0) ? graveTrees : aliveTrees;

                    GameObject go;
                    if (pool.Count > 0)
                    {
                        var prefab = pool[(i + t.variant * 3) % pool.Count];
                        go = Instantiate(prefab, treeRoot.transform);
                        go.name = $"tree_nat_{i}";
                        go.transform.position = pos + Vector3.down * 0.24f;
                        go.transform.rotation = EterniusCoords.ToUnityRotY(t.rotYDeg);
                        float scale = Mathf.Clamp((t.scale > 0.1f ? t.scale : 1f) * (1.12f + (i % 5) * 0.10f), 1.0f, 1.75f);
                        go.transform.localScale = Vector3.one * scale;
                    }
                    else
                    {
                        float s = t.scale > 0.01f ? t.scale : 1f;
                        go = SpawnPrefab(t.modelPath, treeRoot.transform, $"tree_{i}", t.posMeters, t.rotYDeg, Vector3.one * s);
                    }
                    if (go == null) continue;
                    var cap = go.AddComponent<CapsuleCollider>();
                    cap.radius = 0.26f;
                    cap.height = 3.2f;
                    cap.center = new Vector3(0f, 1.6f, 0f);
                    TreesCount++;
                }
            }

            // 7. Ground-level realistic clutter: Polyhaven barrels/firepits/rocks + KayKit banners (NO brown blobs!)
            var clutterRoot = MakeGroup("Clutter");
            var kkBanner = catalog.GetPrefab("Packs/KayKitDungeon/banner_patternA_yellow.gltf.glb") ?? catalog.GetPrefab("Packs/KayKitDungeon/banner_yellow.gltf.glb");
            var phFirePit = catalog.GetPrefab("Models/Props/stone_fire_pit.glb");
            var phBarrels = catalog.GetPrefab("Models/Props/wooden_barrels_01.glb");
            var phRock = catalog.GetPrefab("Models/Props/rock_07.glb");
            var phStatue = catalog.GetPrefab("Models/Props/gothic_statue.glb");
            int brazierLights = 0;
            if (data.clutter != null)
            {
                for (int i = 0; i < data.clutter.Count; i++)
                {
                    var c = data.clutter[i];
                    float s = c.scale > 0.01f ? c.scale : 1f;
                    GameObject go = null;
                    if (c.type == "banner" && kkBanner != null)
                    {
                        go = Instantiate(kkBanner, clutterRoot.transform);
                        go.name = $"banner_{i}";
                        go.transform.position = EterniusCoords.ToUnityPos(c.posMeters) + Vector3.down * 0.10f;
                        go.transform.rotation = EterniusCoords.ToUnityRotY(c.rotYDeg);
                        go.transform.localScale = Vector3.one * (1.15f * s);
                    }
                    else if ((c.type == "torch" || c.type == "campfire") && phFirePit != null)
                    {
                        go = Instantiate(phFirePit, clutterRoot.transform);
                        go.name = $"brazier_{i}";
                        go.transform.position = EterniusCoords.ToUnityPos(c.posMeters) + Vector3.down * 0.08f;
                        go.transform.rotation = EterniusCoords.ToUnityRotY(c.rotYDeg);
                        go.transform.localScale = Vector3.one * (c.type == "campfire" ? 1.0f : 0.62f);
                        bool addLight = c.type == "campfire" || (brazierLights < 6 && i % 3 == 0);
                        if (addLight) brazierLights++;
                        EterniusVFX.AttachTorchFlame(go.transform, new Vector3(0f, 0.38f, 0f), addLight, c.type == "campfire" ? 16f : 11f, new Color(1f, 0.56f, 0.16f));
                    }
                    else
                    {
                        go = SpawnPrefab(c.modelPath, clutterRoot.transform, $"{c.type}_{i}", c.posMeters, c.rotYDeg, Vector3.one * s);
                        if (go != null && c.type == "campfire")
                            EterniusVFX.AttachTorchFlame(go.transform, new Vector3(0f, 0.45f, 0f), true, 14f, new Color(1f, 0.56f, 0.16f));
                    }
                    if (go != null) ClutterCount++;
                }
            }

            // Photoscanned Polyhaven barrels beside cottages/manors & weathered rocks beside tombs
            if (data.buildings != null && phBarrels != null)
            {
                for (int i = 0; i < data.buildings.Count; i++)
                {
                    var b = data.buildings[i];
                    var rot = EterniusCoords.ToUnityRotY(b.rotYDeg);
                    var pos = EterniusCoords.ToUnityPos(b.posMeters) + rot * new Vector3((i % 2 == 0 ? 3.2f : -3.2f), 0f, 2.3f);
                    if (Physics.Raycast(pos + Vector3.up * 8f, Vector3.down, out var h, 20f, ~0, QueryTriggerInteraction.Ignore))
                        pos.y = h.point.y - 0.06f;
                    var br = Instantiate(phBarrels, clutterRoot.transform);
                    br.name = $"barrels_ph_{i}";
                    br.transform.position = pos;
                    br.transform.rotation = Quaternion.Euler(0f, i * 47f, 0f);
                    NormalizeHeight(br, 1.15f);
                }
            }
            if (data.props != null && phRock != null)
            {
                int rc = 0;
                for (int i = 0; i < data.props.Count && rc < 8; i++)
                {
                    if (data.props[i].type != "tomb" && data.props[i].type != "broken") continue;
                    var pos = EterniusCoords.ToUnityPos(data.props[i].posMeters) + new Vector3(1.5f, 0f, 1.0f);
                    if (Physics.Raycast(pos + Vector3.up * 8f, Vector3.down, out var h, 20f, ~0, QueryTriggerInteraction.Ignore))
                        pos.y = h.point.y - 0.10f;
                    var rk = Instantiate(phRock, clutterRoot.transform);
                    rk.name = $"rock_ph_{rc}";
                    rk.transform.position = pos;
                    rk.transform.rotation = Quaternion.Euler(0f, rc * 59f, 0f);
                    NormalizeHeight(rk, 0.72f + (rc % 3) * 0.18f);
                    rc++;
                }
            }

            // 8. Lush ground foliage scatter along road edges (zero colliders, shadows off for crisp laptop FPS)
            ScatterGroundFoliage(data);

            // 9. Invisible solid fence colliders keeping the player on the winding journey
            FencesRoot = MakeGroup("Fences");
            if (data.fenceSegmentsMeters != null)
            {
                for (int i = 0; i < data.fenceSegmentsMeters.Count; i++)
                {
                    var seg = data.fenceSegmentsMeters[i];
                    if (seg == null || seg.Length < 2) continue;
                    Vector3 a = EterniusCoords.ToUnityPos(seg[0]);
                    Vector3 b = EterniusCoords.ToUnityPos(seg[1]);
                    Vector3 dir = b - a;
                    float len = new Vector2(dir.x, dir.z).magnitude;
                    if (len < 0.05f) continue;

                    var f = new GameObject($"fence_{i}");
                    f.transform.SetParent(FencesRoot.transform, false);
                    f.transform.position = (a + b) * 0.5f + Vector3.up * 2.25f;
                    f.transform.rotation = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z).normalized, Vector3.up);
                    var col = f.AddComponent<BoxCollider>();
                    col.size = new Vector3(0.65f, _shape != null ? 13f : 4.5f, len + 0.35f); // tall enough for a stair
                    FencesCount++;
                }
            }

            // 10. Sleek dark-gold arcane barriers flanked by gothic stone statues/pillars
            BarriersRoot = MakeGroup("Barriers");
            var barrierMat = CreateEmissiveMaterial(new Color(0.95f, 0.72f, 0.25f, 0.22f), new Color(0.95f, 0.65f, 0.20f) * 1.4f, true);
            var kkPillar = catalog.GetPrefab("Packs/KayKitDungeon/pillar_decorated.gltf.glb");
            if (data.barriers != null)
            {
                for (int i = 0; i < data.barriers.Count; i++)
                {
                    var br = data.barriers[i];
                    var go = new GameObject($"RunicBarrier_{i}");
                    go.transform.SetParent(BarriersRoot.transform, false);
                    go.transform.position = EterniusCoords.ToUnityPos(br.posMeters);
                    go.transform.rotation = EterniusCoords.ToUnityRotY(br.rotYDeg);

                    float w = Mathf.Max(2f, br.widthMeters);
                    float h = Mathf.Max(3.5f, br.heightMeters);

                    var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    wall.name = "EnergyWall";
                    wall.transform.SetParent(go.transform, false);
                    wall.transform.localPosition = new Vector3(0f, h * 0.5f, 0f);
                    wall.transform.localScale = new Vector3(w, h, 0.10f);
                    wall.GetComponent<Renderer>().sharedMaterial = barrierMat;

                    foreach (float side in new[] { -1f, 1f })
                    {
                        var pierPrefab = phStatue ?? kkPillar;
                        if (pierPrefab != null)
                        {
                            var pInst = Instantiate(pierPrefab, go.transform);
                            pInst.name = side < 0 ? "RunePillarL" : "RunePillarR";
                            pInst.transform.localPosition = new Vector3(side * w * 0.52f, -0.15f, 0f);
                            pInst.transform.localRotation = Quaternion.Euler(0f, side < 0 ? 90f : -90f, 0f);
                            NormalizeHeight(pInst, h * 0.78f);
                        }
                    }

                    EterniusVFX.AttachAmbientAura(go.transform, new Color(1f, 0.72f, 0.25f), w * 0.36f, 10f);
                    SpawnedBarriers.Add(go);
                }
            }

            // 11. Chests (detailed chests built in code, with a subtle warm/violet aura)
            var chestRoot = MakeGroup("Chests");
            if (data.chests != null)
            {
                for (int i = 0; i < data.chests.Count; i++)
                {
                    var ch = data.chests[i];
                    var go = new GameObject(ch.gear ? $"Chest_Rare_Gear_{i}" : ch.rare ? $"Chest_Rare_{i}" : $"Chest_{i}");
                    go.transform.SetParent(chestRoot.transform, false);
                    go.transform.position = EterniusCoords.ToUnityPos(ch.posMeters) + Vector3.down * 0.02f;
                    go.transform.rotation = EterniusCoords.ToUnityRotY(ch.rotYDeg);
                    EterniusChestModel.Create(go.transform, ch.rare);
                    if (ch.gear) go.transform.localScale = Vector3.one * 1.5f;

                    Color auraCol = ch.rare ? new Color(0.75f, 0.38f, 1f) : new Color(1f, 0.78f, 0.26f);
                    EterniusVFX.AttachAmbientAura(go.transform, auraCol, 0.62f, 7f);
                    var clGo = new GameObject("ChestGlow");
                    clGo.transform.SetParent(go.transform, false);
                    clGo.transform.localPosition = new Vector3(0f, 1.0f, 0f);
                    var cl = clGo.AddComponent<Light>();
                    cl.type = LightType.Point;
                    cl.color = auraCol;
                    cl.intensity = 2.4f;
                    cl.range = 6.5f;
                    cl.shadows = LightShadows.None;

                    SpawnedChests.Add(go);
                }
            }

            // 12. Apply normal-mapped PBR materials, gothic stone deepening, dark water & Quaternius foliage toning
            EterniusVisualEnricher.EnrichLevel(this, catalog);
            if (shapedGround != null) _shape.Dress(transform, shapedGround, catalog, data.levelNumber);

            return data;
        }

        // The home-made pieces come out flat white, so in the hidden rooms they are given stone, dark metal, wood or crystal.
        private void Surface(GameObject go, string model)
        {
            bool crystal = model.Contains("crystal"), wood = model.Contains("campfire") || model.Contains("torch");
            bool metal = model.Contains("sword") || model.Contains("anvil") || model.Contains("spike") || model.Contains("brazier");
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", crystal ? new Color(0.42f, 0.24f, 0.85f) : metal ? new Color(0.22f, 0.21f, 0.26f) : wood ? new Color(0.30f, 0.19f, 0.11f) : new Color(0.44f, 0.41f, 0.43f));
            mat.SetFloat("_Smoothness", crystal ? 0.85f : metal ? 0.55f : 0.12f);
            if (metal) mat.SetFloat("_Metallic", 0.7f);
            if (crystal) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", new Color(0.30f, 0.12f, 0.75f)); }
            var face = catalog.GetTexture("Textures/Surfaces/rock.png");
            var bumps = catalog.GetTexture("Textures/Surfaces/rock_normal.png");
            if (face != null && !crystal && !metal) { mat.SetTexture("_BaseMap", face); mat.SetTextureScale("_BaseMap", Vector2.one * 2f); }
            if (bumps != null && !crystal) { mat.SetTexture("_BumpMap", bumps); mat.EnableKeyword("_NORMALMAP"); }
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var all = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < all.Length; i++) all[i] = mat;
                r.sharedMaterials = all;
            }
        }

        // Raises the painted ground for a level built on several heights, in place of the plain mesh under it.
        private Collider ShapeGround()
        {
            if (_shape == null) return null;
            var painted = transform.Find("PBR_UnityTerrain");
            var terrain = painted != null ? painted.GetComponent<Terrain>() : null;
            var plain = TerrainRoot != null ? TerrainRoot.transform.Find("Terrain") : null;
            Collider shaped = null;
            if (LoadedLevel.levelNumber > 1) shaped = plain != null ? _shape.ShapeMesh(plain) : null;
            else if (terrain != null)
            {
                _shape.ShapeGround(terrain);
                shaped = terrain.GetComponent<TerrainCollider>();
            }
            if (shaped == null) return null;
            if (LoadedLevel.levelNumber <= 1 && plain != null)
            {
                foreach (var r in plain.GetComponentsInChildren<Renderer>()) r.enabled = false;
                foreach (var c in plain.GetComponentsInChildren<Collider>()) c.enabled = false;
            }
            var ponds = TerrainRoot != null ? TerrainRoot.transform.Find("Ponds") : null;
            if (ponds != null)
                foreach (var r in ponds.GetComponentsInChildren<Renderer>())
                    r.transform.position += Vector3.up * _shape.Height(r.bounds.center.x, r.bounds.center.z);
            var scenery = GameObject.Find("Level1Scenery"); // planted in the scene, on the old flat ground
            if (scenery != null)
                foreach (Transform item in scenery.transform)
                    item.position += Vector3.up * _shape.Height(item.position.x, item.position.z);
            return shaped;
        }

        private void ScatterGroundFoliage(LevelData data)
        {
            if (data != null && data.levelNumber > 1) return; // Levels 2-14 are dressed by EterniusSceneryDresser
            var grassPool = LoadPrefabs(
                "Packs/QuaterniusNature/Grass_Common_Short.gltf",
                "Packs/QuaterniusNature/Grass_Wispy_Tall.gltf",
                "Packs/QuaterniusNature/Fern_1.gltf",
                "Packs/QuaterniusNature/Bush_Common.gltf"
            );
            var rockPool = LoadPrefabs(
                "Packs/QuaterniusNature/Rock_Medium_1.gltf",
                "Packs/QuaterniusNature/Rock_Medium_2.gltf",
                "Packs/QuaterniusNature/Rock_Medium_3.gltf",
                "Packs/QuaterniusNature/Pebble_Round_1.gltf",
                "Packs/QuaterniusNature/Pebble_Round_2.gltf"
            );
            if ((grassPool.Count == 0 && rockPool.Count == 0) || data.roadSegmentsMeters == null || data.roadSegmentsMeters.Count == 0)
                return;

            var folRoot = MakeGroup("Foliage");
            var rng = new System.Random(1337 + data.levelNumber * 97);
            int target = 420;
            // Raycast strictly against the terrain MeshCollider so foliage NEVER spawns on cottage roofs!
            var painted = transform.Find("PBR_UnityTerrain");
            Collider terrCol = _shape != null && painted != null ? painted.GetComponent<TerrainCollider>()
                : (Collider)(TerrainRoot != null ? TerrainRoot.transform.Find("Terrain")?.GetComponentInChildren<MeshCollider>() : null);

            for (int i = 0; i < target; i++)
            {
                var seg = data.roadSegmentsMeters[rng.Next(data.roadSegmentsMeters.Count)];
                if (seg == null || seg.Length < 2) continue;
                Vector3 a = EterniusCoords.ToUnityPos(seg[0]);
                Vector3 b = EterniusCoords.ToUnityPos(seg[1]);
                Vector3 segDir = b - a;
                float len = new Vector2(segDir.x, segDir.z).magnitude;
                if (len < 0.2f) continue;

                float t = (float)rng.NextDouble();
                Vector3 right = Vector3.Cross(Vector3.up, new Vector3(segDir.x, 0f, segDir.z).normalized);
                float side = rng.NextDouble() < 0.5 ? -1f : 1f;
                float offset = 3.2f + (float)rng.NextDouble() * 5.8f;
                Vector3 p = Vector3.Lerp(a, b, t) + right * (side * offset);

                if (terrCol != null && terrCol.Raycast(new Ray(p + Vector3.up * 20f, Vector3.down), out var h, 50f))
                    p.y = h.point.y - 0.06f;
                else
                    continue;

                // Skip foliage intersecting any building box collider
                if (Physics.CheckSphere(p + Vector3.up * 0.6f, 0.8f, ~0, QueryTriggerInteraction.Ignore))
                {
                    var hits = Physics.OverlapSphere(p + Vector3.up * 0.8f, 0.85f);
                    bool insideBuilding = false;
                    foreach (var oh in hits)
                        if (oh.transform.parent != null && oh.transform.parent.name == "Buildings") { insideBuilding = true; break; }
                    if (insideBuilding) continue;
                }

                bool isRock = rng.NextDouble() < 0.26 && rockPool.Count > 0;
                var pool = isRock ? rockPool : grassPool;
                if (pool.Count == 0) continue;

                var inst = Instantiate(pool[rng.Next(pool.Count)], folRoot.transform);
                inst.name = isRock ? $"rock_tuft_{i}" : $"grass_tuft_{i}";
                inst.transform.position = p;
                inst.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                float sc = isRock ? (0.48f + (float)rng.NextDouble() * 0.65f) : (0.28f + (float)rng.NextDouble() * 0.24f);
                inst.transform.localScale = Vector3.one * sc;

                foreach (var rnd in inst.GetComponentsInChildren<Renderer>(true))
                    rnd.shadowCastingMode = ShadowCastingMode.Off;

                FoliageCount++;
            }
        }

        private List<GameObject> LoadPrefabs(params string[] keys)
        {
            var list = new List<GameObject>();
            foreach (var k in keys)
            {
                var p = catalog.GetPrefab(k);
                if (p != null) list.Add(p);
            }
            return list;
        }

        private GameObject MakeGroup(string groupName)
        {
            var g = new GameObject(groupName);
            g.transform.SetParent(transform, false);
            return g;
        }

        private GameObject SpawnPrefab(string relPath, Transform parent, string objName, float[] posMeters, float rotYDeg, Vector3 scale)
        {
            var prefab = catalog.GetPrefab(relPath);
            if (prefab == null)
            {
                MissingPrefabsCount++;
                return null;
            }
            var go = Instantiate(prefab, parent);
            go.name = objName;
            go.transform.position = EterniusCoords.ToUnityPos(posMeters);
            go.transform.rotation = EterniusCoords.ToUnityRotY(rotYDeg);
            go.transform.localScale = scale;
            return go;
        }

        private static void NormalizeHeight(GameObject go, float targetHeight)
        {
            if (targetHeight <= 0.05f || !TryGetBounds(go, out var bounds) || bounds.size.y <= 0.01f) return;
            go.transform.localScale *= targetHeight / bounds.size.y;
        }

        private static bool TryGetBounds(GameObject go, out Bounds bounds)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                bounds = new Bounds(go.transform.position, Vector3.zero);
                return false;
            }
            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return true;
        }

        private static void AddFittedBoxCollider(GameObject go, float shrinkXZ)
        {
            if (!TryGetBounds(go, out var wb) || wb.size.sqrMagnitude < 0.001f) return;
            var bc = go.AddComponent<BoxCollider>();
            Vector3 localCenter = go.transform.InverseTransformPoint(wb.center);
            Vector3 s = go.transform.lossyScale;
            bc.center = localCenter;
            bc.size = new Vector3(
                (Mathf.Abs(s.x) > 0.001f ? wb.size.x / Mathf.Abs(s.x) : wb.size.x) * shrinkXZ,
                Mathf.Abs(s.y) > 0.001f ? wb.size.y / Mathf.Abs(s.y) : wb.size.y,
                (Mathf.Abs(s.z) > 0.001f ? wb.size.z / Mathf.Abs(s.z) : wb.size.z) * shrinkXZ
            );
        }

        private static Material CreateEmissiveMaterial(Color baseColor, Color emissionColor, bool transparent)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader) { color = baseColor };
            if (transparent && mat.HasProperty("_Surface"))
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = 3000;
            }
            if (emissionColor.maxColorComponent > 0.01f && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emissionColor);
            }
            return mat;
        }
    }
}
