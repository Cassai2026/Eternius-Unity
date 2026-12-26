using System.Collections;
using System.Collections.Generic;
using Eternius.Gameplay;
using Eternius.Core;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Eternius.World
{
    /// <summary>
    /// Turns the flat open world into a landscape: mountains rise away from the roads,
    /// forests and grass grow in patches, and a low golden sun lights it.
    /// Works on a copy of the terrain, so the saved scene is never changed.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class EterniusOpenWorldLandscape : MonoBehaviour
    {
        private const float Cell = 4f;       // size of one distance-map square, metres
        private const float ViewRange = 85f;
        private static readonly Vector2 VillageHeart = new Vector2(31f, 53f); // beside the road, not on it
        private const float SmallRange = 48f; // tufts and bushes
        private const float Bucket = 40f;    // plants are drawn in squares this big

        private static bool _hooked;
        private static EterniusOpenWorldLandscape _instance;

        private sealed class Kind
        {
            public Mesh Mesh;
            public int Sub;
            public Material Material;
            public Matrix4x4 Local;
        }

        private sealed class Batch
        {
            public Kind Kind;
            public bool Shadows;
            public float Range = ViewRange;
            public Vector3 Centre;
            public readonly List<Matrix4x4> Items = new List<Matrix4x4>();
        }

        private readonly Dictionary<(Kind, bool, int, int), Batch> _batches = new Dictionary<(Kind, bool, int, int), Batch>();
        private readonly Dictionary<GameObject, List<Kind>> _kinds = new Dictionary<GameObject, List<Kind>>();
        private readonly List<Object> _owned = new List<Object>();
        private readonly List<Vector3> _keep = new List<Vector3>(); // x, z, radius

        private Terrain _terrain;
        private float _shadowDistance;
        private TerrainData _original;
        private float[,] _road;
        private int _cells;
        private System.Random _rng;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (!_hooked)
            {
                SceneManager.sceneLoaded += (s, m) => TrySpawn(s.name);
                _hooked = true;
            }
            TrySpawn(SceneManager.GetActiveScene().name);
        }

        private static void TrySpawn(string sceneName)
        {
            if (sceneName != EterniusOpenWorld.SceneName || _instance != null) return;
            _instance = new GameObject("EterniusOpenWorldLandscape").AddComponent<EterniusOpenWorldLandscape>();
        }

        private IEnumerator Start()
        {
            yield return null;
            var world = FindAnyObjectByType<EterniusOpenWorld>();
            _terrain = Terrain.activeTerrain;
            if (world == null || _terrain == null || world.catalog == null) yield break;
            _rng = new System.Random(9137);

            _keep.Add(new Vector3(36f, 39f, 21f)); // the village
            _keep.Add(new Vector3(VillageHeart.x, VillageHeart.y, 24f));
            foreach (var g in world.dungeonGates)
                if (g != null) _keep.Add(new Vector3(g.position.x, g.position.z, 20f));
            foreach (var c in world.camps) _keep.Add(new Vector3(c.x, c.z, 13f));

            _original = _terrain.terrainData;
            var data = Instantiate(_original);
            _owned.Add(data);
            MapRoads(data);
            Raise(data, world.catalog);
            _terrain.terrainData = data;
            var collider = _terrain.GetComponent<TerrainCollider>();
            if (collider != null) collider.terrainData = data;
            Physics.SyncTransforms();
            // the hills replace the old standalone rock slabs, which looked like cardboard cut-outs
            var slabs = GameObject.Find("OpenWorldCliffsRoot");
            if (slabs != null) slabs.SetActive(false);
            yield return null;

            Lived();
            Plant(world.catalog);

            // after the other look scripts have had their say
            yield return new WaitForSeconds(1.8f);
            Light();
            Frame();
        }

        // Distance in metres from every square to the nearest road or place people use.
        private void MapRoads(TerrainData data)
        {
            _cells = Mathf.CeilToInt(data.size.x / Cell);
            _road = new float[_cells, _cells];
            var alpha = data.GetAlphamaps(0, 0, data.alphamapWidth, data.alphamapHeight);
            Vector3 origin = _terrain.transform.position;

            for (int z = 0; z < _cells; z++)
                for (int x = 0; x < _cells; x++)
                {
                    int ax = Mathf.Clamp((int)((x + 0.5f) / _cells * data.alphamapWidth), 0, data.alphamapWidth - 1);
                    int az = Mathf.Clamp((int)((z + 0.5f) / _cells * data.alphamapHeight), 0, data.alphamapHeight - 1);
                    float d = alpha[az, ax, 1] > 0.3f ? 0f : 9999f;
                    var p = new Vector2(origin.x + (x + 0.5f) * Cell, origin.z + (z + 0.5f) * Cell);
                    foreach (var k in _keep)
                        d = Mathf.Min(d, Mathf.Max(0f, Vector2.Distance(p, new Vector2(k.x, k.y)) - k.z));
                    _road[z, x] = d;
                }

            float side = Cell, diagonal = Cell * 1.414f;
            for (int z = 0; z < _cells; z++)
                for (int x = 0; x < _cells; x++)
                {
                    float d = _road[z, x];
                    if (x > 0) d = Mathf.Min(d, _road[z, x - 1] + side);
                    if (z > 0) d = Mathf.Min(d, _road[z - 1, x] + side);
                    if (x > 0 && z > 0) d = Mathf.Min(d, _road[z - 1, x - 1] + diagonal);
                    if (x < _cells - 1 && z > 0) d = Mathf.Min(d, _road[z - 1, x + 1] + diagonal);
                    _road[z, x] = d;
                }
            for (int z = _cells - 1; z >= 0; z--)
                for (int x = _cells - 1; x >= 0; x--)
                {
                    float d = _road[z, x];
                    if (x < _cells - 1) d = Mathf.Min(d, _road[z, x + 1] + side);
                    if (z < _cells - 1) d = Mathf.Min(d, _road[z + 1, x] + side);
                    if (x < _cells - 1 && z < _cells - 1) d = Mathf.Min(d, _road[z + 1, x + 1] + diagonal);
                    if (x > 0 && z < _cells - 1) d = Mathf.Min(d, _road[z + 1, x - 1] + diagonal);
                    _road[z, x] = d;
                }
        }

        private float RoadDistance(float wx, float wz)
        {
            Vector3 origin = _terrain.transform.position;
            float fx = Mathf.Clamp((wx - origin.x) / Cell - 0.5f, 0f, _cells - 1.001f);
            float fz = Mathf.Clamp((wz - origin.z) / Cell - 0.5f, 0f, _cells - 1.001f);
            int x = (int)fx, z = (int)fz;
            return Mathf.Lerp(Mathf.Lerp(_road[z, x], _road[z, x + 1], fx - x),
                              Mathf.Lerp(_road[z + 1, x], _road[z + 1, x + 1], fx - x), fz - z);
        }

        private void Raise(TerrainData data, EterniusAssetCatalog catalog)
        {
            int res = data.heightmapResolution;
            var heights = data.GetHeights(0, 0, res, res);
            Vector3 origin = _terrain.transform.position;

            for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                {
                    float wx = origin.x + x / (res - 1f) * data.size.x;
                    float wz = origin.z + z / (res - 1f) * data.size.z;
                    float away = Mathf.SmoothStep(0f, 1f, (RoadDistance(wx, wz) - 12f) / 26f);
                    if (away <= 0f) continue;
                    float ridge = 1f - Mathf.Abs(Mathf.PerlinNoise(wx * 0.021f + 31f, wz * 0.021f + 7f) * 2f - 1f);
                    float broad = Mathf.PerlinNoise(wx * 0.008f + 3f, wz * 0.008f + 91f);
                    float crag = Mathf.PerlinNoise(wx * 0.09f, wz * 0.09f);
                    float lift = away * Mathf.Max(0f, ridge * ridge * 26f * Mathf.SmoothStep(0f, 1f, (broad - 0.3f) * 2.6f) + crag * 2.2f - 0.6f);
                    heights[z, x] = Mathf.Clamp01(heights[z, x] + lift / data.size.y);
                }
            data.SetHeights(0, 0, heights);

            // bare rock on the steep faces
            var rock = catalog.GetTexture("Textures/Surfaces/rock.png");
            if (rock == null) return;
            var layer = new TerrainLayer
            {
                diffuseTexture = rock,
                normalMapTexture = catalog.GetTexture("Textures/Surfaces/rock_normal.png"),
                tileSize = new Vector2(9f, 9f),
                diffuseRemapMax = new Vector4(0.82f, 0.76f, 0.72f, 1f)
            };
            _owned.Add(layer);
            var layers = new List<TerrainLayer>(data.terrainLayers) { layer };
            var old = data.GetAlphamaps(0, 0, data.alphamapWidth, data.alphamapHeight);
            data.terrainLayers = layers.ToArray();
            var mixed = new float[data.alphamapHeight, data.alphamapWidth, layers.Count];
            for (int z = 0; z < data.alphamapHeight; z++)
                for (int x = 0; x < data.alphamapWidth; x++)
                {
                    float u = x / (data.alphamapWidth - 1f), v = z / (data.alphamapHeight - 1f);
                    float stone = Mathf.Clamp01((data.GetSteepness(u, v) - 24f) / 14f);
                    for (int i = 0; i < layers.Count - 1; i++) mixed[z, x, i] = old[z, x, i] * (1f - stone);
                    mixed[z, x, layers.Count - 1] = stone;
                }
            data.SetAlphamaps(0, 0, mixed);
        }

        // Gathers the village into one tight cluster round a small green, set back from the road.
        private void Lived()
        {
            var village = GameObject.Find("World/Village") ?? GameObject.Find("Village");
            if (village == null) return;
            var houses = new List<Transform>();
            var things = new List<Transform>();
            foreach (Transform child in village.transform)
            {
                if (child.name == "House") houses.Add(child);
                else if (child.name != "RoadLight" && !child.name.Contains("Torch_Metal") && !child.name.Contains("Corner_Exterior_Wood")) things.Add(child);
            }
            if (houses.Count == 0) return;

            var heart = new Vector3(VillageHeart.x, 0f, VillageHeart.y);
            // two roomy arcs round the green, opening toward the road; spare houses are put away
            const int inner = 4, outer = 6;
            while (houses.Count > inner + outer)
            {
                houses[houses.Count - 1].gameObject.SetActive(false);
                houses.RemoveAt(houses.Count - 1);
            }
            for (int i = 0; i < houses.Count; i++)
            {
                var house = houses[i];
                var was = house.position;
                var front = new Vector3(0f, 0f, was.z > 39f ? -1f : 1f); // they were built facing the road
                bool near = i < inner;
                int place = near ? i : i - inner, row = near ? inner : outer;
                float angle = Mathf.Lerp(near ? -10f : 0f, near ? 190f : 180f, (place + 0.5f) / row) * Mathf.Deg2Rad;
                float radius = near ? 9.5f : 18f;
                var to = heart + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                to.y = was.y - GroundAt(was) + GroundAt(to);
                house.position = to;
                var facing = heart - to;
                facing.y = 0f;
                house.rotation = Quaternion.Euler(0f, Vector3.SignedAngle(front, facing, Vector3.up) + Range(-6f, 6f), 0f) * house.rotation;
            }

            for (int i = 0; i < things.Count; i++)
            {
                var thing = things[i];
                // belongings sit on the green, in front of one house or another
                var to = Vector3.Lerp(houses[i % houses.Count].position, heart, Range(0.3f, 0.65f))
                         + new Vector3(Range(-2f, 2f), 0f, Range(-2f, 2f));
                to.y = GroundAt(to) + (thing.position.y - GroundAt(thing.position));
                thing.position = to;
            }
            Physics.SyncTransforms();
        }

        private float GroundAt(Vector3 p) => _terrain.SampleHeight(p) + _terrain.transform.position.y;

        private float Range(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

        private void Plant(EterniusAssetCatalog catalog)
        {
            GameObject[] Load(params string[] names)
            {
                var list = new List<GameObject>();
                foreach (var n in names)
                {
                    var p = catalog.GetPrefab("Packs/QuaterniusNature/" + n + ".gltf");
                    if (p != null) list.Add(p);
                }
                return list.ToArray();
            }

            var pines = Load("Pine_1", "Pine_2", "Pine_3");
            var broad = Load("CommonTree_1", "CommonTree_2", "TwistedTree_1");
            var bushes = Load("Bush_Common", "Fern_1");
            var grass = Load("Grass_Common_Tall", "Grass_Wispy_Tall", "Grass_Common_Short", "Grass_Wispy_Short");
            var stones = Load("Rock_Medium_1", "Rock_Medium_2", "Rock_Medium_3");

            var origin = _terrain.transform.position;
            var size = _terrain.terrainData.size;

            void Scatter(float spacing, System.Action<float, float, float> visit)
            {
                for (float z = origin.z + 6f; z < origin.z + size.z - 6f; z += spacing)
                    for (float x = origin.x + 6f; x < origin.x + size.x - 6f; x += spacing)
                    {
                        float px = x + Range(-spacing, spacing) * 0.45f, pz = z + Range(-spacing, spacing) * 0.45f;
                        float d = RoadDistance(px, pz);
                        if (d < 90f) visit(px, pz, d);
                    }
            }

            // a belt of trees behind the village, clear of every roof
            var green = new Vector3(VillageHeart.x, 0f, VillageHeart.y);
            for (int i = 0; i < 22; i++)
            {
                float angle = Mathf.Lerp(-5f, 185f, i / 21f) * Mathf.Deg2Rad, radius = Range(25f, 30f);
                float x = green.x + Mathf.Cos(angle) * radius, z = green.z + Mathf.Sin(angle) * radius;
                Add(i % 3 == 0 ? broad : pines, x, z, Range(0.7f, 1.05f), true, 0.15f);
                Add(bushes, x + Range(-2f, 2f), z + Range(-2f, 2f), Range(0.7f, 1.2f), false, 0.05f);
            }

            // woods: thick clumps with open clearings between them
            Scatter(8.2f, (x, z, d) =>
            {
                if (d < 11f || Mathf.PerlinNoise(x * 0.028f + 51f, z * 0.028f + 13f) < 0.53f) return;
                var set = Mathf.PerlinNoise(x * 0.011f, z * 0.011f) > 0.45f ? pines : broad;
                Add(set, x, z, Range(0.75f, 1.35f), d < 26f, 0.15f);
                if (d < 30f) Trunk(x, z);
                if (_rng.NextDouble() < 0.45) Add(bushes, x + Range(-3f, 3f), z + Range(-3f, 3f), Range(0.8f, 1.5f), false, 0.05f);
            });

            // meadow: tufts in drifts, right up to the road edge
            Scatter(2.1f, (x, z, d) =>
            {
                if (d < 2.5f || d > 36f) return;
                float patch = Mathf.PerlinNoise(x * 0.085f + 7f, z * 0.085f + 77f);
                if (patch < 0.53f) return;
                Add(grass, x, z, Range(0.7f, 1.25f) * (0.6f + patch), false, 0.03f, true);
            });

            // stones at the feet of the slopes
            Scatter(11f, (x, z, d) =>
            {
                if (d < 7f || d > 30f || _rng.NextDouble() > 0.3) return;
                Add(stones, x, z, Range(0.6f, 2.2f), d < 20f, 0.25f);
            });
        }

        private void Trunk(float x, float z)
        {
            var trunk = new GameObject("Trunk").AddComponent<CapsuleCollider>();
            trunk.transform.SetParent(transform, false);
            trunk.transform.position = new Vector3(x, GroundAt(new Vector3(x, 0f, z)) + 2f, z);
            trunk.radius = 0.45f;
            trunk.height = 4f;
        }

        private void Add(GameObject[] set, float x, float z, float scale, bool shadows, float sink, bool small = false)
        {
            if (set.Length == 0) return;
            var prefab = set[_rng.Next(set.Length)];
            float y = _terrain.SampleHeight(new Vector3(x, 0f, z)) + _terrain.transform.position.y;
            var place = Matrix4x4.TRS(new Vector3(x, y - sink * scale, z), Quaternion.Euler(0f, Range(0f, 360f), 0f), Vector3.one * scale);
            int bx = Mathf.FloorToInt(x / Bucket), bz = Mathf.FloorToInt(z / Bucket);

            foreach (var kind in Kinds(prefab))
            {
                var key = (kind, shadows, bx, bz);
                if (!_batches.TryGetValue(key, out var batch))
                    _batches[key] = batch = new Batch { Kind = kind, Shadows = shadows, Centre = new Vector3((bx + 0.5f) * Bucket, y, (bz + 0.5f) * Bucket), Range = small ? SmallRange : ViewRange };
                batch.Items.Add(place * kind.Local);
            }
        }

        private List<Kind> Kinds(GameObject prefab)
        {
            if (_kinds.TryGetValue(prefab, out var list)) return list;
            _kinds[prefab] = list = new List<Kind>();
            var toRoot = prefab.transform.worldToLocalMatrix;
            foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer = filter.GetComponent<MeshRenderer>();
                if (renderer == null || filter.sharedMesh == null) continue;
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < filter.sharedMesh.subMeshCount && i < materials.Length; i++)
                {
                    if (materials[i] == null) continue;
                    var copy = new Material(materials[i]) { enableInstancing = true };
                    _owned.Add(copy);
                    list.Add(new Kind
                    {
                        Mesh = filter.sharedMesh,
                        Sub = i,
                        Material = copy,
                        Local = Matrix4x4.Scale(prefab.transform.localScale) * toRoot * filter.transform.localToWorldMatrix
                    });
                }
            }
            return list;
        }

        private void Update()
        {
            var cam = Camera.main;
            if (cam == null || _batches.Count == 0) return;
            Vector3 eye = cam.transform.position;

            foreach (var batch in _batches.Values)
            {
                float dx = batch.Centre.x - eye.x, dz = batch.Centre.z - eye.z;
                float far = dx * dx + dz * dz;
                if (far > batch.Range * batch.Range) continue;
                var rp = new RenderParams(batch.Kind.Material)
                {
                    shadowCastingMode = batch.Shadows && far < 40f * 40f ? ShadowCastingMode.On : ShadowCastingMode.Off,
                    receiveShadows = true,
                    worldBounds = new Bounds(batch.Centre, new Vector3(Bucket + 14f, 80f, Bucket + 14f))
                };
                Graphics.RenderMeshInstanced(rp, batch.Kind.Mesh, batch.Kind.Sub, batch.Items);
            }
        }

        // Low golden sun, long shadows, blue haze in the distance.
        private void Light()
        {
            foreach (var l in FindObjectsByType<Light>())
            {
                if (l.type != LightType.Directional) continue;
                l.color = new Color(1f, 0.86f, 0.64f);
                l.intensity = 2.3f;
                l.shadows = LightShadows.Soft;
                l.transform.rotation = Quaternion.Euler(32f, 322f, 0f);
                break;
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.66f, 0.86f);
            RenderSettings.ambientEquatorColor = new Color(0.48f, 0.46f, 0.5f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.2f, 0.16f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.6f, 0.66f, 0.76f);
            RenderSettings.fogDensity = 0.0075f;
        }

        // Lower and closer, so the hills and trees stand up around the hero.
        private void Frame()
        {
            // the haze hides the distance, so there is no need to draw it
            _terrain.heightmapPixelError = 9f;
            _terrain.basemapDistance = 160f;
            _terrain.treeDistance = 160f;
            var pipeline = GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (pipeline != null)
            {
                _shadowDistance = pipeline.shadowDistance;
                pipeline.shadowDistance = Mathf.Min(_shadowDistance, 45f);
            }
            var rig = FindAnyObjectByType<EterniusCameraRig>();
            if (rig == null) return;
            rig.minRadius = 8f;
            rig.maxRadius = 24f;
            rig.exploreRadius = 16f;
            rig.startPitch = 29f;
            var cm = rig.cmCamera != null ? rig.cmCamera : rig.GetComponent<CinemachineCamera>();
            if (cm == null || cm.Follow == null) return;
            var lens = cm.Lens;
            lens.FarClipPlane = 230f;
            cm.Lens = lens;
            float yaw = rig.orbitalFollow != null ? rig.orbitalFollow.HorizontalAxis.Value : 0f;
            rig.AttachTarget(cm.Follow, yaw);
        }

        private void OnDestroy()
        {
            foreach (var o in _owned)
                if (o != null) Destroy(o);
            var pipeline = GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (pipeline != null && _shadowDistance > 0f) pipeline.shadowDistance = _shadowDistance;
            if (_instance == this) _instance = null;
        }
    }
}
