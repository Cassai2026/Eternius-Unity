using System.Collections;
using System.Collections.Generic;
using Eternius.Core;
using Eternius.Data;
using UnityEngine;

namespace Eternius.World
{
    /// <summary>Gives levels 2-14 textured ground and scenery, with a different look for each.</summary>
    public class EterniusSceneryDresser : MonoBehaviour
    {
        // 0 moss, 1 cobble road, 2 mud, 3 rock
        public TerrainLayer[] layers;
        public Material terrainMaterial;
        public GameObject[] leafTrees, pines, deadTrees, bushes, grass, rocks, pebbles, clutter;

        private struct Theme
        {
            public Color ground, road, verge;
            public int leaf, pine, dead, bush, grass, rock, clutter;
            public Theme(Color g, Color r, Color v, int leaf, int pine, int dead, int bush, int grass, int rock, int clutter)
            { ground = g; road = r; verge = v; this.leaf = leaf; this.pine = pine; this.dead = dead; this.bush = bush; this.grass = grass; this.rock = rock; this.clutter = clutter; }
        }

        private static Color C(float r, float g, float b) => new Color(r, g, b, 1f);

        // levels 2..14 in order
        private static readonly Theme[] Themes =
        {
            new Theme(C(.30f,.42f,.34f), C(.40f,.42f,.42f), C(.24f,.22f,.18f),  60,  20, 90, 260, 700,  60, 40), // 2 drowned village
            new Theme(C(.80f,.62f,.36f), C(.70f,.56f,.38f), C(.74f,.55f,.32f),   0,   0, 60,  30,  80, 220, 70), // 3 desert caravan
            new Theme(C(.26f,.20f,.20f), C(.36f,.28f,.26f), C(.22f,.15f,.13f),   0,   0,110,   0,   0, 260, 20), // 4 basalt
            new Theme(C(.30f,.36f,.30f), C(.42f,.40f,.40f), C(.22f,.20f,.20f),  90,  60, 90, 200, 500,  60, 60), // 5 lantern quarter
            new Theme(C(.40f,.55f,.28f), C(.66f,.52f,.40f), C(.42f,.32f,.22f), 170,   0,  0, 320, 800,  40, 40), // 6 gardens
            new Theme(C(.38f,.44f,.28f), C(.52f,.44f,.36f), C(.34f,.26f,.18f), 120,  80, 10, 220, 600,  90, 80), // 7 forge village
            new Theme(C(.34f,.40f,.44f), C(.46f,.48f,.54f), C(.28f,.30f,.34f),   0, 110, 60,  60, 200, 200, 20), // 8 storm
            new Theme(C(.34f,.48f,.34f), C(.56f,.48f,.46f), C(.30f,.24f,.22f), 160,  60,  0, 300, 800,  50, 60), // 9 rain village
            new Theme(C(.34f,.28f,.26f), C(.44f,.34f,.30f), C(.28f,.19f,.15f),   0,   0,140,   0,  40, 200, 30), // 10 ash
            new Theme(C(.78f,.84f,.92f), C(.60f,.64f,.72f), C(.70f,.76f,.86f),   0, 220, 40,   0,   0, 140, 40), // 11 cold village
            new Theme(C(.84f,.66f,.40f), C(.72f,.58f,.40f), C(.78f,.58f,.34f),   0,   0, 50,  20,  40, 260, 30), // 12 dunes
            new Theme(C(.26f,.32f,.26f), C(.36f,.34f,.34f), C(.18f,.16f,.16f),  40, 120,120, 140, 350,  80, 50), // 13 raven street
            new Theme(C(.30f,.26f,.36f), C(.42f,.36f,.44f), C(.20f,.15f,.22f),  60,  60,150, 160, 350,  90, 30), // 14 crossroads
        };

        private IEnumerator Start()
        {
            EterniusSessionConfig.EnsureInitialized();
            int index = EterniusSessionConfig.ActiveLevelIndex;
            if (index < 1 || index > 13) yield break; // level 1 is dressed in its scene
            yield return null; // let the loader build and the hero settle

            var loader = FindAnyObjectByType<EterniusLevelLoader>();
            var level = loader != null ? loader.LoadedLevel : null;
            if (level?.roadSegmentsMeters == null) yield break;

            var roads = new List<Vector3[]>();
            foreach (var s in level.roadSegmentsMeters)
                if (s != null && s.Length >= 2) roads.Add(new[] { EterniusCoords.ToUnityPos(s[0]), EterniusCoords.ToUnityPos(s[1]) });
            if (roads.Count == 0) yield break;

            // oversized hall banners block the view from the hero's camera
            foreach (var t in loader.GetComponentsInChildren<Transform>())
                if (t.name.StartsWith("banner_")) t.localScale *= 0.55f;

            Random.InitState(200 + index);
            var theme = Themes[index - 1];
            var ground = loader.transform.Find("LevelTerrainMesh/Terrain");
            var groundCol = ground != null ? ground.GetComponentInChildren<MeshCollider>() : null;
            if (groundCol == null) yield break;
            BuildGround(groundCol, ground, roads, theme);
            Scenery(groundCol, roads, theme);
        }

        private void BuildGround(MeshCollider col, Transform mesh, List<Vector3[]> roads, Theme theme)
        {
            if (layers == null || layers.Length < 4) return;
            var b = col.bounds;
            const int Res = 257, Map = 512;
            var data = new TerrainData { heightmapResolution = Res };
            float height = Mathf.Max(1f, b.size.y + 1f);
            data.size = new Vector3(b.size.x, height, b.size.z);
            var hs = new float[Res, Res];
            for (int j = 0; j < Res; j++)
                for (int i = 0; i < Res; i++)
                {
                    var p = new Vector3(b.min.x + b.size.x * i / (Res - 1), b.max.y + 5f, b.min.z + b.size.z * j / (Res - 1));
                    float y = col.Raycast(new Ray(p, Vector3.down), out var hit, height + 10f) ? hit.point.y : b.min.y;
                    hs[j, i] = Mathf.Clamp01((y - b.min.y) / height);
                }
            data.SetHeights(0, 0, hs);

            var tints = new[] { theme.ground, theme.road, theme.verge, theme.road * 0.75f };
            var own = new TerrainLayer[4];
            for (int i = 0; i < 4; i++)
            {
                own[i] = new TerrainLayer
                {
                    // sand and snow use the rock grain so they are not green underneath the tint
                    diffuseTexture = (i == 0 && theme.ground.r > theme.ground.g ? layers[2] : layers[i]).diffuseTexture,
                    normalMapTexture = (i == 0 && theme.ground.r > theme.ground.g ? layers[2] : layers[i]).normalMapTexture,
                    tileSize = layers[i].tileSize,
                    diffuseRemapMax = new Vector4(tints[i].r, tints[i].g, tints[i].b, 1f),
                };
            }
            data.terrainLayers = own;
            data.alphamapResolution = Map;
            var a = new float[Map, Map, 4];
            for (int j = 0; j < Map; j++)
                for (int i = 0; i < Map; i++)
                {
                    float x = b.min.x + b.size.x * i / (Map - 1), z = b.min.z + b.size.z * j / (Map - 1);
                    float d = DistToRoad(new Vector3(x, 0f, z), roads) + (Mathf.PerlinNoise(x * .35f, z * .35f) - .5f) * 2.2f;
                    float road = Mathf.Clamp01((3.4f - d) / 1.1f);
                    float verge = Mathf.Clamp01((6.5f - d) / 2.5f) * (1f - road);
                    float cliff = Mathf.Clamp01((data.GetSteepness(i / (Map - 1f), j / (Map - 1f)) - 28f) / 12f);
                    a[j, i, 1] = road * (1f - cliff);
                    a[j, i, 2] = verge * (1f - cliff);
                    a[j, i, 3] = cliff;
                    a[j, i, 0] = Mathf.Max(0f, 1f - a[j, i, 1] - a[j, i, 2] - cliff);
                }
            data.SetAlphamaps(0, 0, a);

            var go = new GameObject("DressedGround");
            go.transform.position = new Vector3(b.min.x, b.min.y + 0.03f, b.min.z);
            var terrain = go.AddComponent<Terrain>(); // picture only: the old mesh still does the colliding
            terrain.terrainData = data;
            terrain.materialTemplate = terrainMaterial;
            foreach (var r in mesh.GetComponentsInChildren<Renderer>()) r.enabled = false;
        }

        private void Scenery(MeshCollider ground, List<Vector3[]> roads, Theme theme)
        {
            var root = new GameObject("DressedScenery");
            Physics.SyncTransforms();
            Line(root, ground, roads, leafTrees, theme.leaf, 7f, 17f, .8f, 1.3f);
            Line(root, ground, roads, pines, theme.pine, 7f, 17f, .8f, 1.3f);
            Line(root, ground, roads, deadTrees, theme.dead, 6f, 17f, .7f, 1.2f);
            Line(root, ground, roads, bushes, theme.bush, 4.5f, 12f, .5f, 1f);
            Line(root, ground, roads, grass, theme.grass * 6 / 10, 3.2f, 10f, .35f, .65f);
            Line(root, ground, roads, rocks, theme.rock, 4.5f, 15f, .3f, 1f);
            Line(root, ground, roads, pebbles, 260, 1f, 4f, .7f, 1.3f);
            Line(root, ground, roads, clutter, theme.clutter, 3.8f, 7f, .9f, 1.1f);
            // shadows on grass, pebbles and far-off trees cost more than they show
            foreach (var r in root.GetComponentsInChildren<Renderer>())
                if (r.bounds.size.y < 2.5f || DistToRoad(r.bounds.center, roads) > 10f)
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            StaticBatchingUtility.Combine(root);
        }

        private static void Line(GameObject root, MeshCollider ground, List<Vector3[]> roads, GameObject[] set, int count, float near, float far, float min, float max)
        {
            if (set == null || set.Length == 0) return;
            int placed = 0;
            count *= 2; // the levels are twice as long
            for (int tries = 0; tries < count * 8 && placed < count; tries++)
            {
                var seg = roads[Random.Range(0, roads.Count)];
                Vector3 side = Vector3.Cross(Vector3.up, (seg[1] - seg[0]).normalized);
                Vector3 p = Vector3.Lerp(seg[0], seg[1], Random.value) + side * Random.Range(near, far) * (Random.value < .5f ? -1f : 1f);
                if (DistToRoad(p, roads) < near) continue;
                // only where the ground itself is the first thing under the point (not a roof or wall)
                if (!Physics.Raycast(p + Vector3.up * 40f, Vector3.down, out var hit, 80f, ~0, QueryTriggerInteraction.Ignore) || hit.collider != ground) continue;
                var prefab = set[Random.Range(0, set.Length)];
                if (prefab == null) continue;
                var go = Instantiate(prefab, hit.point, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * prefab.transform.rotation, root.transform);
                go.transform.localScale = prefab.transform.localScale * Random.Range(min, max);
                placed++;
            }
        }

        private static float DistToRoad(Vector3 p, List<Vector3[]> roads)
        {
            float best = float.MaxValue;
            var q = new Vector2(p.x, p.z);
            foreach (var r in roads)
            {
                Vector2 s = new Vector2(r[0].x, r[0].z), e = new Vector2(r[1].x, r[1].z);
                float t = Mathf.Clamp01(Vector2.Dot(q - s, e - s) / Mathf.Max(.01f, (e - s).sqrMagnitude));
                best = Mathf.Min(best, Vector2.Distance(q, s + (e - s) * t));
            }
            return best;
        }
    }
}
