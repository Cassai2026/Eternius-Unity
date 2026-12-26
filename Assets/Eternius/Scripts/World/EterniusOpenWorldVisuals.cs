using System.Collections;
using System.Collections.Generic;
using Eternius.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Eternius.World
{
    /// <summary>
    /// Refines the Open World overworld: scales village buildings down to miniature
    /// FF8/FF9 village proportions, grounds props flush on terrain, and places
    /// curated Polyhaven cliffs and boulder outcrops framing the valley and gates.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class EterniusOpenWorldVisuals : MonoBehaviour
    {
        private static bool _hooked;
        private static EterniusOpenWorldVisuals _instance;

        private static readonly Vector2 VillageSquare = new Vector2(36f, 39f);
        private static readonly Vector3 VillageCenter = new Vector3(33.78f, 0f, 38.51f);

        private readonly List<UnityEngine.Object> _ownedAssets = new List<UnityEngine.Object>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (!_hooked)
            {
                SceneManager.sceneLoaded += OnSceneLoaded;
                _hooked = true;
            }
            TrySpawn(SceneManager.GetActiveScene().name);
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            TrySpawn(scene.name);
        }

        private static void TrySpawn(string sceneName)
        {
            if (sceneName != "OpenWorld" || _instance != null) return;
            var go = new GameObject("EterniusOpenWorldVisuals");
            _instance = go.AddComponent<EterniusOpenWorldVisuals>();
        }

        private IEnumerator Start()
        {
            yield return null; // wait for OpenWorld & Terrain setup

            var ow = FindAnyObjectByType<EterniusOpenWorld>();
            var terr = Terrain.activeTerrain;
            if (terr == null) yield break;

            ScaleVillages(terr);
            if (ow != null && ow.catalog != null)
                PlaceCliffsAndBoulders(ow, terr);
        }

        private void ScaleVillages(Terrain terr)
        {
            var villageObj = GameObject.Find("World/Village") ?? GameObject.Find("Village");
            if (villageObj == null) return;

            var vt = villageObj.transform;
            float terrY = terr.transform.position.y;
            int houseIdx = 0;

            var roofCache = new Dictionary<Material, Material>();
            Material DarkenRoofMaterial(Material orig)
            {
                if (orig == null) return null;
                if (roofCache.TryGetValue(orig, out var cached)) return cached;

                var clone = new Material(orig);
                string prop = clone.HasProperty("baseColorFactor") ? "baseColorFactor"
                    : clone.HasProperty("_BaseColor") ? "_BaseColor"
                    : clone.HasProperty("_Color") ? "_Color" : null;
                if (prop != null)
                {
                    Color col = clone.GetColor(prop);
                    // Gently mute bright cartoon red/orange tiles toward dark weathered terracotta-slate
                    if (col.r > 0.35f && col.r > col.b * 1.35f)
                    {
                        Color muted = new Color(col.r * 0.44f, col.g * 0.46f, Mathf.Max(col.b * 0.72f, 0.14f), col.a);
                        clone.SetColor(prop, muted);
                        if (clone.HasProperty("_Smoothness")) clone.SetFloat("_Smoothness", 0.22f);
                        if (clone.HasProperty("roughnessFactor")) clone.SetFloat("roughnessFactor", 0.85f);
                    }
                }
                _ownedAssets.Add(clone);
                roofCache[orig] = clone;
                return clone;
            }

            for (int i = 0; i < vt.childCount; i++)
            {
                var child = vt.GetChild(i);
                string cname = child.name;

                if (cname == "House")
                {
                    float scale = 0.46f + (houseIdx % 3) * 0.03f;
                    child.localScale = Vector3.one * scale;
                    Vector3 pos = child.position;
                    pos.y = terr.SampleHeight(pos) + terrY - 0.14f;
                    child.position = pos;

                    // Soften neon-red roofs so miniature villages blend naturally with cliffs & dark gates
                    foreach (var r in child.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == null) continue;
                        string rn = r.name.ToLowerInvariant();
                        string pn = r.transform.parent != null ? r.transform.parent.name.ToLowerInvariant() : "";
                        bool isRoof = rn.Contains("roof") || pn.Contains("roof");
                        if (!isRoof) continue;

                        var mats = r.sharedMaterials;
                        bool changed = false;
                        for (int m = 0; m < mats.Length; m++)
                        {
                            if (mats[m] == null) continue;
                            string mn = mats[m].name.ToLowerInvariant();
                            if (mn.Contains("roof") || mn.Contains("red") || mn.Contains("tile") || mn.Contains("brick"))
                            {
                                mats[m] = DarkenRoofMaterial(mats[m]);
                                changed = true;
                            }
                        }
                        if (changed) r.sharedMaterials = mats;
                    }

                    var oldLook = child.GetComponentsInChildren<Renderer>(true);
                    var catalog = FindAnyObjectByType<EterniusOpenWorld>()?.catalog;
                    if (EterniusNewHouses.Place(child, catalog, EterniusNewHouses.Home(houseIdx), 8f))
                        foreach (var r in oldLook) r.enabled = false;

                    houseIdx++;
                }
                else if (cname != "RoadLight" && !cname.Contains("Torch_Metal") && !cname.Contains("Corner_Exterior_Wood"))
                {
                    // Scale village decorative props (stalls, barrels, crates, benches) to match miniature houses
                    child.localScale *= 0.62f;
                    Vector3 pos = child.position;
                    pos.y = terr.SampleHeight(pos) + terrY - 0.04f;
                    child.position = pos;
                }
            }
        }

        private void PlaceCliffsAndBoulders(EterniusOpenWorld ow, Terrain terr)
        {
            if (GameObject.Find("OpenWorldCliffsRoot") != null) return;

            var catalog = ow.catalog;
            var cliffA = catalog.GetPrefab("Models/Props/rock_face_01.glb");
            var cliffB = catalog.GetPrefab("Models/Props/rock_face_02.glb");
            var boulderA = catalog.GetPrefab("Models/Props/namaqualand_boulder_03.glb");
            var boulderB = catalog.GetPrefab("Models/Props/rock_07.glb");
            var boulderC = catalog.GetPrefab("Models/Props/rock_09.glb");

            var cliffs = new List<GameObject>();
            if (cliffA != null) cliffs.Add(cliffA);
            if (cliffB != null) cliffs.Add(cliffB);

            var boulders = new List<GameObject>();
            if (boulderA != null) boulders.Add(boulderA);
            if (boulderB != null) boulders.Add(boulderB);
            if (boulderC != null) boulders.Add(boulderC);

            if (cliffs.Count == 0 && boulders.Count == 0) return;

            var root = new GameObject("OpenWorldCliffsRoot").transform;
            var rng = new System.Random(4207);
            float terrY = terr.transform.position.y;
            int placed = 0;

            float RandRange(float min, float max) => min + (float)rng.NextDouble() * (max - min);

            bool IsClear(Vector3 p, float gateMinDist, float villageMinDist)
            {
                Vector2 p2 = new Vector2(p.x, p.z);
                if (Vector2.Distance(p2, VillageSquare) < villageMinDist) return false;

                // Keep the main west village-to-Gate-1 road completely open
                if (p.z >= 30f && p.z <= 48f && p.x >= -68f && p.x <= 42f) return false;

                if (ow.dungeonGates != null)
                {
                    for (int i = 0; i < ow.dungeonGates.Count; i++)
                    {
                        var g = ow.dungeonGates[i];
                        if (g == null) continue;
                        if (Vector2.Distance(p2, new Vector2(g.position.x, g.position.z)) < gateMinDist)
                            return false;
                    }
                }

                if (ow.camps != null)
                {
                    for (int i = 0; i < ow.camps.Count; i++)
                    {
                        if (Vector2.Distance(p2, new Vector2(ow.camps[i].x, ow.camps[i].z)) < 7.5f)
                            return false;
                    }
                }

                return true;
            }

            void SpawnRock(GameObject prefab, Vector3 pos, float yaw, float scale, float sink, bool castShadows)
            {
                if (prefab == null) return;
                pos.y = terr.SampleHeight(pos) + terrY - sink;
                var go = Instantiate(prefab, root);
                go.transform.position = pos;
                go.transform.rotation = Quaternion.Euler(RandRange(-4f, 4f), yaw, RandRange(-4f, 4f));
                go.transform.localScale = Vector3.one * scale;
                foreach (var c in go.GetComponentsInChildren<Collider>(true))
                    Destroy(c);
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    r.receiveShadows = true;
                }
                placed++;
            }

            // 1. Monumental Valley Rim outcrops framing the starting miniature village (leave west road exit open)
            // Use 360° solid boulders (namaqualand/rock_07/rock_09) so silhouettes look thick and solid from EVERY angle!
            int rimSlots = 24;
            for (int i = 0; i < rimSlots; i++)
            {
                float ang = (i / (float)rimSlots) * Mathf.PI * 2f + RandRange(-0.12f, 0.12f);
                float dx = Mathf.Cos(ang);
                float dz = Mathf.Sin(ang);
                if (dx < -0.52f && Mathf.Abs(dz) < 0.40f) continue; // road out to Gate 1

                float radius = RandRange(46f, 88f);
                Vector3 pos = VillageCenter + new Vector3(dx * radius, 0f, dz * radius);
                if (!IsClear(pos, 15f, 26f)) continue;

                // Use rock_face ONLY where terrain rises gently and stays low enough not to poke a paper edge into the sky
                bool useBoulder = boulders.Count > 0;
                var prefab = useBoulder ? boulders[rng.Next(boulders.Count)] : cliffs[rng.Next(cliffs.Count)];
                float yaw = RandRange(0f, 360f);
                float scale = useBoulder ? RandRange(12f, 22f) : RandRange(10f, 16f);
                float sink = scale * 0.22f;
                SpawnRock(prefab, pos, yaw, scale, sink, radius < 68f);
            }

            // 2. Solid crags and boulders flanking & framing behind each of the 14 dungeon gates
            if (ow.dungeonGates != null)
            {
                for (int gi = 0; gi < ow.dungeonGates.Count; gi++)
                {
                    var g = ow.dungeonGates[gi];
                    if (g == null) continue;

                    Vector3 away = g.position - VillageCenter;
                    away.y = 0f;
                    if (away.sqrMagnitude < 0.1f) away = Vector3.left;
                    away.Normalize();
                    Vector3 side = new Vector3(-away.z, 0f, away.x);

                    int count = gi == 0 ? 4 : 3;
                    for (int k = 0; k < count; k++)
                    {
                        float backDist = RandRange(18f, 32f);
                        float lat = (k - (count - 1) * 0.5f) * RandRange(13f, 20f);
                        Vector3 pos = g.position + away * backDist + side * lat;
                        if (!IsClear(pos, 13.5f, 24f)) continue;

                        var prefab = boulders.Count > 0 ? boulders[rng.Next(boulders.Count)] : cliffs[rng.Next(cliffs.Count)];
                        float yaw = RandRange(0f, 360f);
                        float scale = RandRange(14f, 24f);
                        float sink = scale * 0.24f;
                        SpawnRock(prefab, pos, yaw, scale, sink, gi == 0);
                    }
                }
            }

            // 3. Elevated rolling ridge outcrops & boulders across the bare distant hills (100% solid 360° rocks!)
            int ridgeAdded = 0;
            for (int tries = 0; tries < 400 && ridgeAdded < 44; tries++)
            {
                float r = RandRange(72f, 340f);
                float a = RandRange(0f, Mathf.PI * 2f);
                Vector3 pos = VillageCenter + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                float h = terr.SampleHeight(pos) + terrY;
                if (h < 4f) continue;
                if (!IsClear(pos, 16f, 34f)) continue;

                var prefab = boulders.Count > 0 ? boulders[rng.Next(boulders.Count)] : cliffs[rng.Next(cliffs.Count)];
                float scale = RandRange(16f, 30f);
                SpawnRock(prefab, pos, RandRange(0f, 360f), scale, scale * 0.28f, false);
                ridgeAdded++;
            }

            Debug.Log($"[EterniusOpenWorldVisuals] Scaled {terr.name} village houses & placed {placed} cliffs/boulders.");
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _ownedAssets.Count; i++)
            {
                if (_ownedAssets[i] != null)
                    Destroy(_ownedAssets[i]);
            }
            _ownedAssets.Clear();
            if (_instance == this) _instance = null;
        }
    }
}
