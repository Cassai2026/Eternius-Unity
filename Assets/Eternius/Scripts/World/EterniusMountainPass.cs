using System.Collections;
using System.Collections.Generic;
using Eternius.Core;
using Eternius.Data;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Eternius.World
{
    /// <summary>Turns each level into a mountain pass: rocky cliffs and peaks rise on both sides of the
    /// path, boulders gather at their feet, and the light is lifted so it can all be seen.</summary>
    public class EterniusMountainPass : MonoBehaviour
    {
        private const float Cell = 2.2f;
        private const float Margin = 55f;

        private readonly List<Vector2> _a = new List<Vector2>(), _b = new List<Vector2>();
        private readonly List<Vector3> _keep = new List<Vector3>(); // x, z, radius that must stay open
        private readonly List<Object> _owned = new List<Object>();
        private float _base, _oldShadowDistance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            SceneManager.sceneLoaded -= Loaded;
            SceneManager.sceneLoaded += Loaded;
            Loaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private static void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == "StartMenu" || scene.name == EterniusOpenWorld.SceneName) return;
            if (FindAnyObjectByType<EterniusMountainPass>() == null) new GameObject("EterniusMountainPass").AddComponent<EterniusMountainPass>();
        }

        private IEnumerator Start()
        {
            yield return new WaitForSeconds(1.2f); // after the level and its dressing are in place
            var loader = FindAnyObjectByType<EterniusLevelLoader>();
            var data = loader != null ? loader.LoadedLevel : null;
            if (data == null || data.roadSegmentsMeters == null || data.roadSegmentsMeters.Count == 0) yield break;
            if (data.summit != null || data.journey != null || data.cave != null) yield break;
            if (data.tiles != null) 
            {
                // floating tiles need no cliffs round them, only more light than a walled road
                // the version 2 levels (1-14 on platforms) are lit like the arenas, whose floors carry their own colour
                bool arenaLit = data.levelNumber > 21 || data.levelNumber <= 14;
                Brighten(data.levelNumber > 21 ? 22 : data.levelNumber);
                if (arenaLit) yield break;
                if (data.levelNumber == 21)
                {
                    // less candy colour and glare, more shade and shape
                    var grade = new GameObject("Grade").AddComponent<Volume>();
                    grade.transform.SetParent(transform, false);
                    grade.isGlobal = true;
                    grade.priority = 61f;
                    var look = ScriptableObject.CreateInstance<VolumeProfile>();
                    var tone = look.Add<ColorAdjustments>(true);
                    tone.postExposure.Override(EterniusLevelThemes.For(data.levelNumber).Exposure - 0.65f);
                    tone.contrast.Override(18f);
                    tone.saturation.Override(-16f);
                    grade.sharedProfile = look;
                    _owned.Add(look);
                    yield break;
                }
                if (data.levelNumber == 16) RenderSettings.ambientGroundColor = new Color(0.3f, 0.24f, 0.36f); // so shadows are not black
                foreach (var sun in FindObjectsByType<Light>())
                    if (sun.type == LightType.Directional) sun.intensity *= 1.6f;
                RenderSettings.ambientSkyColor *= 1.5f;
                RenderSettings.ambientEquatorColor *= 1.6f;
                RenderSettings.fogDensity *= 0.6f;
                if (data.levelNumber == 16) MistBelow(new Color(0.27f, 0.17f, 0.32f));
                yield break;
            } // builds its own mountain

            Gather(loader, data);
            Brighten(data.levelNumber);
            var pipeline = UniversalRenderPipeline.asset;
            if (pipeline != null)
            {
                _oldShadowDistance = pipeline.shadowDistance;
                pipeline.shadowDistance = Mathf.Min(_oldShadowDistance, 36f); // far shadows are hardly seen and cost frames
            }
            var mountains = BuildMountains(loader);
            yield return null;
            Physics.SyncTransforms();
            SettleScenery(loader, mountains);
            PlaceBoulders(loader, mountains, data.levelNumber);
            LoosenUp(loader, data.levelNumber);
            EterniusStonework.Dress(loader.transform.Find("Props"), loader.catalog);
            var dressed = GameObject.Find("DressedScenery");
            EterniusLevelThemes.Paint(EterniusLevelThemes.For(data.levelNumber), _owned,
                loader.transform, transform.Find("Boulders"), dressed != null ? dressed.transform : null);
            loader.Shape?.ClearStairs(loader.transform);
        }

        private void Gather(EterniusLevelLoader loader, LevelData data)
        {
            foreach (var seg in data.roadSegmentsMeters)
            {
                if (seg == null || seg.Length < 2) continue;
                Vector3 p = EterniusCoords.ToUnityPos(seg[0]), q = EterniusCoords.ToUnityPos(seg[1]);
                _a.Add(new Vector2(p.x, p.z));
                _b.Add(new Vector2(q.x, q.z));
                _base = p.y;
            }
            void Keep(float[] pos, float radius)
            {
                var p = EterniusCoords.ToUnityPos(pos);
                _keep.Add(new Vector3(p.x, p.z, radius));
            }
            if (data.buildings != null) foreach (var b in data.buildings) Keep(b.posMeters, 8f);
            if (data.wells != null) foreach (var w in data.wells) Keep(w.posMeters, 6f);
            if (data.chests != null) foreach (var c in data.chests) Keep(c.posMeters, 5f);
            foreach (var t in Gameplay.EterniusCombatTarget.ActiveTargets)
                if (t != null) _keep.Add(new Vector3(t.transform.position.x, t.transform.position.z, 6f));
        }

        // metres from the open ground (road, houses, chests)
        private float Clear(float x, float z)
        {
            var p = new Vector2(x, z);
            float best = float.MaxValue;
            for (int i = 0; i < _a.Count; i++)
            {
                Vector2 ab = _b[i] - _a[i];
                float t = Mathf.Clamp01(Vector2.Dot(p - _a[i], ab) / Mathf.Max(0.01f, ab.sqrMagnitude));
                best = Mathf.Min(best, Vector2.Distance(p, _a[i] + ab * t));
            }
            foreach (var k in _keep)
                best = Mathf.Min(best, Vector2.Distance(p, new Vector2(k.x, k.y)) + 9f - k.z);
            return best;
        }

        private const float Room = 13f; // metres of open ground each side of the road

        private float Height(float x, float z)
        {
            float d = Clear(x, z);
            if (d < Room) return -2f; // hidden under the level's own ground
            float rough = Mathf.PerlinNoise(x * 0.11f + 31f, z * 0.11f + 7f);
            float peaks = Mathf.PerlinNoise(x * 0.035f + 3f, z * 0.035f + 91f);
            float ledge = Mathf.SmoothStep(0f, 1f, (d - Room) / 5f);          // the cliff face
            float mountain = Mathf.SmoothStep(0f, 1f, (d - Room - 11.5f) / 22f);      // the range behind
            float crag = 1f - Mathf.Abs(Mathf.PerlinNoise(x * 0.23f + 11f, z * 0.23f + 5f) * 2f - 1f); // sharp ridges
            float h = ledge * (1.2f + rough * 2.6f + crag * crag * 2.4f) + mountain * (5f + peaks * peaks * 36f);
            h = Mathf.Lerp(h, Mathf.Round(h / 1.7f) * 1.7f, 0.65f); // layers of rock
            return h + (Mathf.PerlinNoise(x * 0.47f, z * 0.47f) - 0.5f) * 2.6f * ledge - 0.3f;
        }

        private MeshCollider BuildMountains(EterniusLevelLoader loader)
        {
            float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            foreach (var list in new[] { _a, _b })
                foreach (var p in list)
                {
                    minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                    minZ = Mathf.Min(minZ, p.y); maxZ = Mathf.Max(maxZ, p.y);
                }
            minX -= Margin; minZ -= Margin; maxX += Margin; maxZ += Margin;
            int nx = Mathf.CeilToInt((maxX - minX) / Cell), nz = Mathf.CeilToInt((maxZ - minZ) / Cell);

            var grid = new Vector3[nx + 1, nz + 1];
            var hidden = new bool[nx + 1, nz + 1];
            for (int i = 0; i <= nx; i++)
                for (int j = 0; j <= nz; j++)
                {
                    // nudge the points so the rock does not look like a grid
                    float x = minX + i * Cell + (Mathf.PerlinNoise(i * 0.73f, j * 0.73f) - 0.5f) * Cell * 1.1f;
                    float z = minZ + j * Cell + (Mathf.PerlinNoise(i * 0.61f + 50f, j * 0.61f) - 0.5f) * Cell * 1.1f;
                    float h = Height(x, z);
                    grid[i, j] = new Vector3(x, Ground(loader, x, z) + h, z);
                    hidden[i, j] = h < -1f;
                }

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            void Triangle(Vector3 p, Vector3 q, Vector3 r)
            {
                                Vector3 n = Vector3.Cross(q - p, r - p);
                float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
                foreach (var v in new[] { p, q, r })
                {
                    tris.Add(verts.Count);
                    verts.Add(v);
                    uvs.Add((ay >= ax && ay >= az ? new Vector2(v.x, v.z) : ax >= az ? new Vector2(v.z, v.y) : new Vector2(v.x, v.y)) / 7f);
                }
            }
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    if (!(hidden[i, j] && hidden[i, j + 1] && hidden[i + 1, j + 1]))
                        Triangle(grid[i, j], grid[i, j + 1], grid[i + 1, j + 1]);
                    if (!(hidden[i, j] && hidden[i + 1, j + 1] && hidden[i + 1, j]))
                        Triangle(grid[i, j], grid[i + 1, j + 1], grid[i + 1, j]);
                }

            var mesh = new Mesh { name = "MountainPass", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();

            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            var rock = loader.catalog != null ? loader.catalog.GetTexture("Textures/Surfaces/rock.png") : null;
            var normal = loader.catalog != null ? loader.catalog.GetTexture("Textures/Surfaces/rock_normal.png") : null;
            if (rock != null) mat.SetTexture("_BaseMap", rock);
            if (normal != null) { mat.SetTexture("_BumpMap", normal); mat.EnableKeyword("_NORMALMAP"); }
            mat.SetColor("_BaseColor", EterniusLevelThemes.For(loader.LoadedLevel.levelNumber).Rock);
            mat.SetFloat("_Smoothness", 0.08f);

            var go = new GameObject("Mountains");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            var collider = go.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            _owned.Add(mesh);
            _owned.Add(mat);
            return collider;
        }

        // the level's own ground, which already has hills of its own
        private float Ground(EterniusLevelLoader loader, float x, float z)
        {
            float best = float.MinValue;
            foreach (var hit in Physics.RaycastAll(new Vector3(x, _base + 120f, z), Vector3.down, 250f, ~0, QueryTriggerInteraction.Ignore))
                if ((hit.collider is TerrainCollider || (loader.TerrainRoot != null && hit.collider.transform.IsChildOf(loader.TerrainRoot.transform))) && hit.point.y > best)
                    best = hit.point.y;
            return best > float.MinValue ? best : _base;
        }

        // trees and rocks that the cliffs swallowed are lifted to stand on the slopes
        private void SettleScenery(EterniusLevelLoader loader, MeshCollider mountains)
        {
            foreach (var name in new[] { "Trees", "Clutter", "Props", "ExtraModels" })
            {
                var group = loader.transform.Find(name);
                if (group == null) continue;
                foreach (Transform t in group)
                {
                    var ray = new Ray(new Vector3(t.position.x, _base + 90f, t.position.z), Vector3.down);
                    if (mountains.Raycast(ray, out var hit, 200f) && hit.point.y > t.position.y + 0.3f)
                        t.position = hit.point + Vector3.down * 0.3f;
                }
            }
        }

        private void PlaceBoulders(EterniusLevelLoader loader, MeshCollider mountains, int level)
        {
            if (loader.catalog == null) return;
            var rocks = new List<GameObject>();
            for (int i = 1; i <= 3; i++)
            {
                var r = loader.catalog.GetPrefab($"Packs/QuaterniusNature/Rock_Medium_{i}.gltf");
                if (r != null) rocks.Add(r);
            }
            if (rocks.Count == 0) return;

            var trees = new List<GameObject>();
            foreach (var n in new[] { "Pine_1", "Pine_3", "DeadTree_1", "TwistedTree_1" })
            {
                var t = loader.catalog.GetPrefab($"Packs/QuaterniusNature/{n}.gltf");
                if (t != null) trees.Add(t);
            }

            var random = new System.Random(level * 97 + 5);
            float Next(float lo, float hi) => lo + (float)random.NextDouble() * (hi - lo);
            var parent = new GameObject("Boulders").transform;
            parent.SetParent(transform, false);
            int placed = 0;
            for (int s = 0; s < _a.Count && placed < 520; s++)
            {
                Vector2 along = _b[s] - _a[s];
                float length = along.magnitude;
                if (length < 0.5f) continue;
                var side = new Vector2(-along.y, along.x) / length;
                for (float at = 0f; at < length && placed < 520; at += Next(1.6f, 4.5f))
                    foreach (float flip in new[] { -1f, 1f })
                    {
                        var p = _a[s] + along * (at / length) + side * flip * Next(Room + 0.3f, Room + 6f);
                        if (Clear(p.x, p.y) < Room + 0.1f) continue;
                        float cluster = Mathf.PerlinNoise(p.x * 0.09f + level, p.y * 0.09f);
                        if (cluster < 0.4f) continue; // leave gaps
                        float y = Ground(loader, p.x, p.y);
                        var ray = new Ray(new Vector3(p.x, _base + 90f, p.y), Vector3.down);
                        if (mountains.Raycast(ray, out var hit, 200f)) y = Mathf.Max(hit.point.y, y);

                        bool tree = trees.Count > 0 && Next(0f, 1f) < 0.28f;
                        var prefab = tree ? trees[random.Next(trees.Count)] : rocks[random.Next(rocks.Count)];
                        var item = Instantiate(prefab, new Vector3(p.x, y - 0.35f, p.y),
                            Quaternion.Euler(tree ? 0f : Next(-14f, 14f), Next(0f, 360f), tree ? 0f : Next(-14f, 14f)), parent);
                        bool spire = !tree && Next(0f, 1f) < 0.07f;
                        float size = tree ? Next(0.9f, 1.7f) : Next(0.35f, 1.5f) * (0.6f + cluster);
                        item.transform.localScale = spire
                            ? new Vector3(Next(1.1f, 1.7f), Next(3.5f, 5f), Next(1.1f, 1.7f))
                            : Vector3.one * size;
                        foreach (var c in item.GetComponentsInChildren<Collider>()) Destroy(c);
                        placed++;
                    }
            }
        }

        // break up the straight rows, and make some levels open mountain country with no village
        private void LoosenUp(EterniusLevelLoader loader, int level)
        {
            var random = new System.Random(level * 31 + 9);
            var props = loader.transform.Find("Props");
            if (props != null)
            {
                int lamp = 0;
                foreach (Transform t in props)
                {
                    if (!t.name.StartsWith("lanternPost")) continue;
                    if (lamp++ % 2 == 1) { t.gameObject.SetActive(false); continue; }
                    t.position += new Vector3((float)random.NextDouble() * 1.4f - 0.7f, 0f, (float)random.NextDouble() * 3f - 1.5f);
                    t.rotation *= Quaternion.Euler((float)random.NextDouble() * 8f - 4f, 0f, (float)random.NextDouble() * 8f - 4f);
                }
            }

            bool wild = level == 4 || level == 8 || level >= 10 && level <= 13;
            var buildings = loader.transform.Find("Buildings");
            if (!wild || buildings == null || loader.catalog == null) return;
            var outcrops = new GameObject("Outcrops").transform;
            outcrops.SetParent(transform, false);
            foreach (Transform house in buildings)
            {
                house.gameObject.SetActive(false);
                for (int i = 0; i < 4; i++)
                {
                    var prefab = loader.catalog.GetPrefab($"Packs/QuaterniusNature/Rock_Medium_{random.Next(1, 4)}.gltf");
                    if (prefab == null) continue;
                    var at = house.position + new Vector3((float)random.NextDouble() * 5f - 2.5f, -0.3f, (float)random.NextDouble() * 5f - 2.5f);
                    var rock = Instantiate(prefab, at, Quaternion.Euler(0f, random.Next(360), 0f), outcrops);
                    rock.transform.localScale = Vector3.one * (0.7f + (float)random.NextDouble() * 1.5f);
                }
            }
        }

        // A sea of mist far under floating ground, so it does not hang in solid black.
        private void MistBelow(Color colour)
        {
            RenderSettings.fogColor = colour;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", colour);
            mat.SetFloat("_Smoothness", 0f);
            _owned.Add(mat);
            var sea = GameObject.CreatePrimitive(PrimitiveType.Plane);
            sea.name = "MistBelow";
            Destroy(sea.GetComponent<Collider>());
            sea.transform.SetParent(transform, false);
            sea.transform.position = new Vector3(0f, -45f, 0f);
            sea.transform.localScale = Vector3.one * 400f;
            var r = sea.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        private void Brighten(int loader_level)
        {
            // a soft cool light from over the camera's shoulder so nothing is pitch black
            var fill = new GameObject("FillLight").AddComponent<Light>();
            fill.transform.SetParent(transform, false);
            fill.transform.rotation = Quaternion.Euler(48f, -20f, 0f);
            fill.type = LightType.Directional;
            fill.color = new Color(0.86f, 0.86f, 0.95f);
            fill.intensity = loader_level <= 1 ? 1.1f : 0.95f;
            fill.shadows = LightShadows.None;
            RenderSettings.ambientEquatorColor *= 1.5f;
            RenderSettings.ambientGroundColor *= 1.5f;
            var go = new GameObject("Lift");
            go.transform.SetParent(transform, false);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 60f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var colour = profile.Add<ColorAdjustments>(true);
            colour.active = true;
            colour.postExposure.Override(EterniusLevelThemes.For(loader_level).Exposure + (loader_level == 16 ? 0.6f : 0f)); // the grove's stone is very dark
            colour.contrast.Override(14f);
            colour.saturation.Override(4f);
            volume.sharedProfile = profile;
            _owned.Add(profile);
            RenderSettings.ambientLight = Color.Lerp(RenderSettings.ambientLight, new Color(0.45f, 0.48f, 0.62f), 0.6f);
            RenderSettings.fogDensity *= 0.6f;
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.24f);
            Warm(fill, loader_level);
        }

        // Each level has its own sun, sky, haze and ground.
        private void Warm(Light fill, int level)
        {
            var theme = EterniusLevelThemes.For(level);
            foreach (var sun in FindObjectsByType<Light>())
            {
                if (sun == fill || sun.type != LightType.Directional) continue;
                sun.color = Color.Lerp(theme.Sun, Color.white, 0.3f);
                sun.intensity = theme.SunPower;
                sun.shadowStrength = 0.8f;
            }
            fill.color = Color.Lerp(theme.Sky, Color.white, 0.4f);
            RenderSettings.ambientSkyColor = Color.Lerp(theme.Sky, new Color(0.7f, 0.7f, 0.72f), 0.3f);
            RenderSettings.ambientEquatorColor = Color.Lerp(theme.Sky, theme.Fog, 0.5f) * 0.8f;
            RenderSettings.ambientGroundColor = theme.Ground * 0.35f;
            RenderSettings.fog = true;
            RenderSettings.fogColor = theme.Fog;
            RenderSettings.fogDensity = theme.Haze;

            // Tint a copy of the ground: green moss in the village, warm earth elsewhere, sandy paths.
            var terrain = Terrain.activeTerrain;
            if (terrain == null) return;
            var data = Instantiate(terrain.terrainData);
            var layers = data.terrainLayers;
            // order: ground, path, verge, cliff
            var tints = new[] { theme.Ground, theme.Path, theme.Verge, theme.Rock };
            var catalog = FindAnyObjectByType<EterniusLevelLoader>()?.catalog;
            var picture = catalog != null ? catalog.GetTexture($"Textures/Surfaces/{theme.Soft}.png") : null;
            var bumps = catalog != null ? catalog.GetTexture($"Textures/Surfaces/{theme.Soft}_normal.png") : null;
            for (int i = 0; i < layers.Length && i < tints.Length; i++)
            {
                if (layers[i] == null) continue;
                layers[i] = Instantiate(layers[i]);
                layers[i].diffuseRemapMax = new Vector4(tints[i].r, tints[i].g, tints[i].b, 1f);
                layers[i].smoothness = 0f;
                if (i == 0 || i == 2)
                {
                    if (picture != null)
                    {
                        layers[i].diffuseTexture = picture;
                        layers[i].normalMapTexture = bumps;
                    }
                }
                _owned.Add(layers[i]);
            }
            data.terrainLayers = layers;
            PaintPath(data, terrain.transform.position);
            terrain.terrainData = data;
            _owned.Add(data);
        }

        // A worn track along the road, with ragged edges so it doesn't look ruled.
        private void PaintPath(TerrainData data, Vector3 origin)
        {
            if (data.alphamapLayers < 2) return;
            var map = data.GetAlphamaps(0, 0, data.alphamapWidth, data.alphamapHeight);
            for (int z = 0; z < data.alphamapHeight; z++)
                for (int x = 0; x < data.alphamapWidth; x++)
                {
                    var p = new Vector2(origin.x + x / (data.alphamapWidth - 1f) * data.size.x, origin.z + z / (data.alphamapHeight - 1f) * data.size.z);
                    float near = 999f;
                    for (int s = 0; s < _a.Count; s++)
                    {
                        Vector2 along = _b[s] - _a[s];
                        if (along.sqrMagnitude < 0.25f) continue;
                        float t = Mathf.Clamp01(Vector2.Dot(p - _a[s], along) / along.sqrMagnitude);
                        near = Mathf.Min(near, Vector2.Distance(p, _a[s] + along * t));
                    }
                    float ragged = (Mathf.PerlinNoise(p.x * 0.35f, p.y * 0.35f) - 0.5f) * 2.2f;
                    float track = Mathf.Clamp01((2.4f + ragged - near) / 1.1f);
                    if (track <= 0f) continue;
                    for (int i = 0; i < data.alphamapLayers; i++) map[z, x, i] *= 1f - track;
                    map[z, x, 1] += track;
                }
            data.SetAlphamaps(0, 0, map);
        }

        private void OnDestroy()
        {
            if (_oldShadowDistance > 0f && UniversalRenderPipeline.asset != null) UniversalRenderPipeline.asset.shadowDistance = _oldShadowDistance;
            foreach (var o in _owned)
                if (o != null) Destroy(o);
        }
    }
}
