using Eternius.Data;
using Eternius.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Eternius.EditorTools
{
    /// <summary>Lines Level 1's roads with trees, undergrowth, rocks and village clutter.</summary>
    public static class EterniusLevel1Scenery
    {
        const string Packs = "Assets/Eternius/Packs/World/";

        [MenuItem("Eternius/Dress Level 1 Scenery")]
        public static string Dress()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Level01_Janus.unity", OpenSceneMode.Single);
            var old = GameObject.Find("Level1Scenery");
            if (old != null) Object.DestroyImmediate(old);
            var loader = Object.FindAnyObjectByType<EterniusLevelLoader>();
            var level = loader.LoadedLevel ?? loader.LoadJsonOnly();
            var root = new GameObject("Level1Scenery");
            Random.InitState(101);
            Physics.SyncTransforms();

            int total = 0;
            total += Line(level, root.transform, 260, 7f, 17f, 0.8f, 1.3f, true, "Nature/CommonTree_1", "Nature/Pine_1", "Nature/Pine_2", "Nature/DeadTree_1", "Nature/TwistedTree_1");
            total += Line(level, root.transform, 320, 4.5f, 12f, 0.5f, 1f, false, "Nature/Bush_Common", "Nature/Fern_1", "Nature/Bush_Common_Flowers");
            total += Line(level, root.transform, 800, 3.2f, 10f, 0.35f, 0.65f, false, "Nature/Grass_Common_Short", "Nature/Grass_Wispy_Short", "Nature/Clover_1");
            total += Line(level, root.transform, 90, 4.5f, 14f, 0.3f, 0.9f, false, "Nature/Rock_Medium_1", "Nature/Rock_Medium_2", "Nature/Rock_Medium_3");
            total += Line(level, root.transform, 300, 1f, 4f, 0.7f, 1.3f, false, "Nature/Pebble_Round_1", "Nature/Pebble_Round_2", "Nature/Pebble_Square_1");
            total += Line(level, root.transform, 70, 3.8f, 7f, 0.9f, 1.1f, false, "Props/Barrel", "Props/Crate_Wooden", "Props/Bench", "Props/Bucket_Wooden_1", "Props/FarmCrate_Empty", "Village/Prop_Wagon", "Village/Prop_Crate", "Village/Prop_WoodenFence_Single");

            root.AddComponent<EterniusLevelOnly>().levelIndex = 0;
            AddDresser();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return $"Level 1 scenery: {total} pieces";
        }

        // levels 2-14 load into this same scene, so their dresser lives here too
        static void AddDresser()
        {
            var old = GameObject.Find("SceneryDresser");
            if (old != null) Object.DestroyImmediate(old);
            var d = new GameObject("SceneryDresser").AddComponent<EterniusSceneryDresser>();
            string[] layers = { "MossEarth", "CobbleRoad", "MudSlate", "CliffRock" };
            d.layers = System.Array.ConvertAll(layers, n => AssetDatabase.LoadAssetAtPath<TerrainLayer>($"Assets/Eternius/Terrain/Layers/Layer_{n}.terrainlayer"));
            d.terrainMaterial = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.defaultTerrainMaterial;
            d.leafTrees = Load("Nature/CommonTree_1", "Nature/CommonTree_2", "Nature/CommonTree_3");
            d.pines = Load("Nature/Pine_1", "Nature/Pine_2", "Nature/Pine_3");
            d.deadTrees = Load("Nature/DeadTree_1", "Nature/DeadTree_2", "Nature/TwistedTree_1", "Nature/TwistedTree_2");
            d.bushes = Load("Nature/Bush_Common", "Nature/Fern_1", "Nature/Bush_Common_Flowers");
            d.grass = Load("Nature/Grass_Common_Short", "Nature/Grass_Wispy_Short", "Nature/Clover_1");
            d.rocks = Load("Nature/Rock_Medium_1", "Nature/Rock_Medium_2", "Nature/Rock_Medium_3");
            d.pebbles = Load("Nature/Pebble_Round_1", "Nature/Pebble_Round_2", "Nature/Pebble_Square_1");
            d.clutter = Load("Props/Barrel", "Props/Crate_Wooden", "Props/Bench", "Props/Bucket_Wooden_1", "Village/Prop_Wagon", "Village/Prop_Crate", "Village/Prop_WoodenFence_Single");
        }

        static GameObject[] Load(params string[] names) =>
            System.Array.ConvertAll(names, n => AssetDatabase.LoadAssetAtPath<GameObject>(Packs + n + ".gltf"));

        static int Line(LevelData level, Transform root, int count, float near, float far, float minScale, float maxScale, bool tree, params string[] names)
        {
            int placed = 0;
            var roads = level.roadSegmentsMeters;
            for (int tries = 0; tries < count * 8 && placed < count; tries++)
            {
                var seg = roads[Random.Range(0, roads.Count)];
                Vector3 a = EterniusCoords.ToUnityPos(seg[0]), b = EterniusCoords.ToUnityPos(seg[1]);
                Vector3 side = Vector3.Cross(Vector3.up, (b - a).normalized);
                Vector3 p = Vector3.Lerp(a, b, Random.value) + side * Random.Range(near, far) * (Random.value < 0.5f ? -1f : 1f);

                bool onRoad = false;
                foreach (var r in roads)
                    if (Distance(p, EterniusCoords.ToUnityPos(r[0]), EterniusCoords.ToUnityPos(r[1])) < near) { onRoad = true; break; }
                if (onRoad) continue;
                // the first thing under the point must be open ground, not a roof or a wall
                if (!Physics.Raycast(p + Vector3.up * 40f, Vector3.down, out var hit, 80f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (!(hit.collider is TerrainCollider) && hit.collider.name != "Terrain") continue;
                if (tree && Physics.CheckSphere(hit.point + Vector3.up * 3f, 1.6f, ~0, QueryTriggerInteraction.Ignore)) continue;

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Packs + names[Random.Range(0, names.Length)] + ".gltf");
                if (prefab == null) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                go.transform.SetParent(root, false);
                go.transform.position = hit.point;
                go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * prefab.transform.localRotation;
                go.transform.localScale = prefab.transform.localScale * Random.Range(minScale, maxScale);
                placed++;
            }
            return placed;
        }

        static float Distance(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector2 q = new Vector2(p.x, p.z), s = new Vector2(a.x, a.z), e = new Vector2(b.x, b.z);
            float t = Mathf.Clamp01(Vector2.Dot(q - s, e - s) / Mathf.Max(0.01f, (e - s).sqrMagnitude));
            return Vector2.Distance(q, s + (e - s) * t);
        }
    }
}
