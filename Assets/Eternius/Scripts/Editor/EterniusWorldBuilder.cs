using System.Collections.Generic;
using System.Linq;
using Eternius.Gameplay;
using Eternius.World;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Eternius.EditorTools
{
    /// <summary>Builds Assets/Scenes/OpenWorld.unity from the Quaternius packs.</summary>
    public static class EterniusWorldBuilder
    {
        const string Packs = "Assets/Eternius/Packs/World/";
        const string Out = "Assets/Eternius/World_Open";
        static readonly Vector3 Village = new Vector3(33.78f, 0f, 38.51f); // hero spawn
        const float Size = 1000f, Height = 110f, Base = 12f;
        static readonly Vector3 Origin = new Vector3(Village.x - 500f, -Base, Village.z - 500f);
        const int SmallLayer = 2; // grass and pebbles: only drawn close up
        // 14 dungeon gates: Janus down the west road, the rest on a widening spiral
        static readonly Vector3[] Gates = MakeGates();
        static Vector3[] MakeGates()
        {
            var g = new Vector3[14];
            g[0] = new Vector3(-62f, 0f, 38.5f);
            for (int i = 1; i < 14; i++)
            {
                float a = 0.4f + i * 0.78f, r = 120f + i * 23f;
                g[i] = Village + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            }
            return g;
        }
        static Terrain _terrain;

        [MenuItem("Eternius/Build Open World")]
        public static string Build()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Level01_Janus.unity", OpenSceneMode.Single);
            var oldLoader = Object.FindAnyObjectByType<EterniusLevelLoader>();
            var catalog = oldLoader.catalog;
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/OpenWorld.unity");
            Object.DestroyImmediate(oldLoader.gameObject);
            var stage = Object.FindAnyObjectByType<EterniusStageManager>();
            if (stage != null) Object.DestroyImmediate(stage);
            var hero = Object.FindAnyObjectByType<EterniusHeroController>();
            hero.levelLoader = null;

            if (!AssetDatabase.IsValidFolder(Out)) AssetDatabase.CreateFolder("Assets/Eternius", "World_Open");
            var root = new GameObject("World").transform;
            Random.InitState(1406);

            BuildTerrain(root);
            BuildVillage(root);
            var gates = Gates.Select((p, i) => BuildGate(root, p, i)).ToList();
            var camps = new List<Vector3> { Ground(5, 62), Ground(-18, 18), Ground(-34, 62) };
            for (int tries = 0; camps.Count < 36 && tries < 4000; tries++)
            {
                float x = Random.Range(Origin.x + 90, Origin.x + Size - 90), z = Random.Range(Origin.z + 90, Origin.z + Size - 90);
                float road = DistToRoad(x, z);
                if (road < 12f || road > 45f || Vector2.Distance(new Vector2(x, z), new Vector2(Village.x, Village.z)) < 60f) continue;
                camps.Add(Ground(x, z));
            }
            Scatter(root, camps);
            Lighting();
            WorldCamera();

            var nav = root.gameObject.AddComponent<NavMeshSurface>();
            nav.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            nav.overrideVoxelSize = true;
            nav.voxelSize = 0.3f;
            nav.BuildNavMesh();
            AssetDatabase.DeleteAsset(Out + "/NavMesh.asset");
            AssetDatabase.CreateAsset(nav.navMeshData, Out + "/NavMesh.asset");

            var world = root.gameObject.AddComponent<EterniusOpenWorld>();
            world.catalog = catalog;
            world.dungeonGates = gates;
            world.camps = camps;

            EditorSceneManager.SaveScene(scene);
            var list = EditorBuildSettings.scenes.ToList();
            foreach (var path in new[] { "Assets/Scenes/Level01_Janus.unity", "Assets/Scenes/OpenWorld.unity" })
                if (!list.Any(s => s.path == path)) list.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
            AssetDatabase.SaveAssets();
            return $"OpenWorld built: {root.GetComponentsInChildren<Renderer>().Length} renderers, navmesh={(nav.navMeshData != null)}";
        }

        static float DistToRoad(float x, float z)
        {
            float d = Seg(x, z, Village + Vector3.right * 14f, Gates[0]);
            d = Mathf.Min(d, Seg(x, z, Village + Vector3.right * 14f, Gates[1]));
            for (int i = 2; i < Gates.Length; i++) d = Mathf.Min(d, Seg(x, z, Gates[i - 1], Gates[i]));
            return d;
        }

        static float Seg(float x, float z, Vector3 a, Vector3 b)
        {
            Vector2 p = new Vector2(x, z), s = new Vector2(a.x, a.z), e = new Vector2(b.x, b.z);
            float t = Mathf.Clamp01(Vector2.Dot(p - s, e - s) / (e - s).sqrMagnitude);
            return Vector2.Distance(p, s + (e - s) * t);
        }

        static float HeightAt(float x, float z)
        {
            float hills = (Mathf.PerlinNoise(x * 0.022f + 11f, z * 0.022f + 7f) - 0.45f) * 9f
                        + (Mathf.PerlinNoise(x * 0.07f, z * 0.07f) - 0.5f) * 1.6f;
            float flat = Mathf.Min(Vector2.Distance(new Vector2(x, z), new Vector2(Village.x, Village.z)) - 30f, DistToRoad(x, z) - 4f);
            foreach (var g in Gates) flat = Mathf.Min(flat, Vector2.Distance(new Vector2(x, z), new Vector2(g.x, g.z)) - 14f);
            float h = hills * Mathf.SmoothStep(0f, 1f, flat / 18f);
            // mountain rim so you cannot walk off the edge
            float edge = Mathf.Min(x - Origin.x, Origin.x + Size - x, z - Origin.z, Origin.z + Size - z);
            // mountain ranges well away from roads
            float ridge = Mathf.Clamp01((Mathf.PerlinNoise(x * 0.006f + 31f, z * 0.006f + 17f) - 0.5f) * 3.4f);
            h += ridge * 38f * Mathf.SmoothStep(0f, 1f, (flat - 14f) / 40f);
            return h + Mathf.Pow(Mathf.Clamp01(1f - edge / 34f), 1.6f) * 24f;
        }

        static Vector3 Ground(float x, float z) => new Vector3(x, HeightAt(x, z), z);

        static void BuildTerrain(Transform root)
        {
            var data = new TerrainData { heightmapResolution = 1025 };
            data.size = new Vector3(Size, Height, Size);
            int r = data.heightmapResolution;
            var hs = new float[r, r];
            for (int j = 0; j < r; j++)
                for (int i = 0; i < r; i++)
                    hs[j, i] = Mathf.Clamp01((HeightAt(Origin.x + Size * i / (r - 1), Origin.z + Size * j / (r - 1)) + Base) / Height);
            data.SetHeights(0, 0, hs);

            var layers = new[] { "Layer_MossEarth", "Layer_CobbleRoad", "Layer_CliffRock" }
                .Select(n => AssetDatabase.LoadAssetAtPath<TerrainLayer>($"Assets/Eternius/Terrain/Layers/{n}.terrainlayer"))
                .Select(l => { var c = new TerrainLayer { diffuseTexture = l.diffuseTexture, normalMapTexture = l.normalMapTexture, tileSize = l.tileSize }; return c; })
                .ToArray();
            // grass green, warm road, grey cliffs
            var tints = new[] { new Vector4(0.62f, 0.85f, 0.42f, 1f), new Vector4(0.95f, 0.82f, 0.64f, 1f), new Vector4(0.8f, 0.8f, 0.82f, 1f) };
            for (int i = 0; i < layers.Length; i++)
            {
                layers[i].diffuseRemapMax = tints[i];
                layers[i].smoothness = 0f;
                AssetDatabase.DeleteAsset($"{Out}/Ground{i}.terrainlayer");
                AssetDatabase.CreateAsset(layers[i], $"{Out}/Ground{i}.terrainlayer");
            }
            AssetDatabase.DeleteAsset(Out + "/Terrain.asset");
            AssetDatabase.CreateAsset(data, Out + "/Terrain.asset");
            data.terrainLayers = layers;
            data.alphamapResolution = 1024;
            var a = new float[1024, 1024, 3];
            for (int j = 0; j < 1024; j++)
                for (int i = 0; i < 1024; i++)
                {
                    float x = Origin.x + Size * i / 1023f, z = Origin.z + Size * j / 1023f;
                    float road = Mathf.Clamp01((3.6f - DistToRoad(x, z) + Mathf.PerlinNoise(x * 0.4f, z * 0.4f) * 1.6f - 0.8f) / 1.4f);
                    float cliff = Mathf.Clamp01((data.GetSteepness(i / 1023f, j / 1023f) - 26f) / 12f);
                    a[j, i, 2] = cliff;
                    a[j, i, 1] = road * (1f - cliff);
                    a[j, i, 0] = 1f - a[j, i, 1] - cliff;
                }
            data.SetAlphamaps(0, 0, a);

            var go = Terrain.CreateTerrainGameObject(data);
            go.transform.SetParent(root, false);
            go.transform.position = Origin;
            _terrain = go.GetComponent<Terrain>();
            _terrain.materialTemplate = GraphicsSettings.currentRenderPipeline.defaultTerrainMaterial;
        }

        static GameObject Put(string path, Transform parent, Vector3 pos, float yaw, float scale = 1f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Packs + path + ".gltf");
            if (prefab == null) { Debug.LogWarning("Missing pack piece " + path); return new GameObject(path + "_missing"); }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * prefab.transform.localRotation;
            go.transform.localScale = prefab.transform.localScale * scale;
            return go;
        }

        // 6 x 8 m timber house from modular walls, gables and a tiled roof
        static void House(Transform parent, Vector3 pos, float yaw, int style)
        {
            var h = new GameObject("House").transform;
            h.SetParent(parent, false);
            h.position = pos;
            string w = style % 2 == 0 ? "Village/Wall_Plaster_" : "Village/Wall_UnevenBrick_";
            for (int i = 0; i < 3; i++)
            {
                float x = -2f + i * 2f;
                Put(w + (i == 1 ? "Door_Round" : "Window_Wide_Round"), h, new Vector3(x, 0, 4f), 0f);
                Put(w + "Straight", h, new Vector3(x, 0, -4f), 180f);
            }
            for (int i = 0; i < 4; i++)
            {
                float z = -3f + i * 2f;
                string side = (i + style) % 2 == 0 ? "Window_Wide_Round" : "Straight";
                Put(w + side, h, new Vector3(3f, 0, z), 90f);
                Put(w + side, h, new Vector3(-3f, 0, z), -90f);
            }
            foreach (var cx in new[] { -3f, 3f })
                foreach (var cz in new[] { -4f, 4f })
                    Put("Village/Corner_Exterior_Wood", h, new Vector3(cx, 0, cz), 0f);
            Put("Village/Roof_RoundTiles_6x8", h, new Vector3(0, 3f, 0), 0f);
            Put("Village/Roof_Front_Brick6", h, new Vector3(0, 3f, 4f), 0f);
            Put("Village/Roof_Front_Brick6", h, new Vector3(0, 3f, -4f), 180f);
            Put("Village/Prop_Chimney", h, new Vector3(1.8f, 4.4f, -1.5f), 0f);
            var box = h.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0, 3f, 0);
            box.size = new Vector3(6.4f, 6f, 8.4f);
            h.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        static void BuildVillage(Transform root)
        {
            var v = new GameObject("Village").transform;
            v.SetParent(root, false);
            var spots = new[] { // x, z, yaw (door faces the square or road)
                new Vector3(20, 52, 180), new Vector3(34, 55, 180), new Vector3(48, 51, 200),
                new Vector3(20, 25, 0), new Vector3(34, 22, 0), new Vector3(49, 26, -25), new Vector3(54, 39, -90) };
            for (int i = 0; i < spots.Length; i++) House(v, Ground(spots[i].x, spots[i].y), spots[i].z, i);
            // hamlets beside some of the far gates
            foreach (int gi in new[] { 3, 6, 9, 12 })
                for (int k = 0; k < 4; k++)
                {
                    float ang = 0.8f + k * 1.57f;
                    var hp = Gates[gi] + new Vector3(Mathf.Cos(ang) * 17f, 0f, Mathf.Sin(ang) * 17f);
                    if (DistToRoad(hp.x, hp.z) < 7f) continue;
                    House(v, Ground(hp.x, hp.z), Random.Range(0f, 360f), gi + k);
                }

            string[] props = { "Barrel", "Barrel_Apples", "Crate_Wooden", "FarmCrate_Carrot", "Bench", "Bucket_Wooden_1", "Anvil_Log", "Stall_Empty", "Stall_Cart_Empty", "WeaponStand" };
            for (int i = 0; i < 34; i++)
            {
                float ang = i * 0.55f, rad = 9f + (i % 3) * 1.6f;
                var p = Village + new Vector3(Mathf.Cos(ang) * rad + 1f, 0, Mathf.Sin(ang) * rad);
                if (DistToRoad(p.x, p.z) < 3.5f) continue;
                var go = Put("Props/" + props[i % props.Length], v, Ground(p.x, p.z), Random.Range(0f, 360f));
                AddBox(go);
            }
            foreach (var p in new[] { new Vector2(27, 43), new Vector2(42, 34), new Vector2(12, 43), new Vector2(-8, 34), new Vector2(-30, 43), new Vector2(-50, 34) })
            {
                var lamp = new GameObject("RoadLight");
                lamp.transform.SetParent(v, false);
                lamp.transform.position = Ground(p.x, p.y) + Vector3.up * 2.4f;
                var l = lamp.AddComponent<Light>();
                l.type = LightType.Point; l.color = new Color(1f, 0.62f, 0.28f); l.range = 10f; l.intensity = 2.2f;
                Put("Props/Torch_Metal", v, Ground(p.x, p.y) + Vector3.up * 1.4f, 0f, 1.6f);
                Put("Village/Corner_Exterior_Wood", v, Ground(p.x, p.y), 0f, 0.55f);
            }
        }

        static void AddBox(GameObject go)
        {
            var rs = go.GetComponentsInChildren<MeshFilter>();
            foreach (var mf in rs)
                if (mf.sharedMesh != null) mf.gameObject.AddComponent<BoxCollider>();
        }

        static Transform BuildGate(Transform root, Vector3 at, int index)
        {
            var g = new GameObject("DungeonGate_" + (index + 1)).transform;
            g.SetParent(root, false);
            g.position = Ground(at.x, at.z);
            // two stone pillars and a lintel, opening faces the road
            foreach (var side in new[] { -3.2f, 3.2f })
            {
                for (int i = 0; i < 3; i++)
                {
                    var rock = Put("Nature/Rock_Medium_" + (i + 1), g, new Vector3(0, i * 1.7f, side), i * 70f, 0.85f);
                    if (i == 0) foreach (var mf in rock.GetComponentsInChildren<MeshFilter>()) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                }
            }
            for (int i = -1; i <= 1; i++) Put("Nature/Rock_Medium_" + (i + 2), g, new Vector3(0, 5f, i * 2.2f), i * 40f, 0.8f);

            var veil = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(veil.GetComponent<Collider>());
            veil.name = "Portal";
            veil.transform.SetParent(g, false);
            veil.transform.localPosition = new Vector3(0, 2.4f, 0);
            veil.transform.localRotation = Quaternion.Euler(0, -90f, 0);
            veil.transform.localScale = new Vector3(4.6f, 4.8f, 1f);
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m.SetColor("_BaseColor", new Color(1f, 0.72f, 0.24f) * 1.7f);
            m.SetFloat("_Cull", 0f);
            AssetDatabase.DeleteAsset($"{Out}/Portal{index}.mat");
            AssetDatabase.CreateAsset(m, $"{Out}/Portal{index}.mat");
            veil.GetComponent<Renderer>().sharedMaterial = m;

            var l = new GameObject("PortalLight").AddComponent<Light>();
            l.transform.SetParent(g, false);
            l.transform.localPosition = new Vector3(2f, 3f, 0);
            l.type = LightType.Point; l.color = new Color(1f, 0.7f, 0.3f); l.range = 18f; l.intensity = 5f;
            return g;
        }

        // Final Fantasy VIII style: camera high and far back, hero small on the land
        static void WorldCamera()
        {
            var rig = Object.FindAnyObjectByType<EterniusCameraRig>();
            rig.exploreRadius = 22f; rig.bossRadius = 22f; rig.minRadius = 8f; rig.maxRadius = 45f;
            rig.startPitch = 38f;
            var cm = rig.GetComponent<Unity.Cinemachine.CinemachineCamera>();
            cm.Lens.FarClipPlane = 800f;
            Camera.main.farClipPlane = 800f;
        }

        static void Scatter(Transform root, List<Vector3> camps)
        {
            var nature = new GameObject("Nature").transform;
            nature.SetParent(root, false);
            var clear = new List<Vector3>(camps);
            clear.AddRange(Gates);
            foreach (int gi in new[] { 3, 6, 9, 12 }) { clear.Add(Gates[gi] + new Vector3(12f, 0, 12f)); clear.Add(Gates[gi] - new Vector3(12f, 0, 12f)); clear.Add(Gates[gi] + new Vector3(12f, 0, -12f)); clear.Add(Gates[gi] + new Vector3(-12f, 0, 12f)); }

            void Spread(string[] names, int count, float roadGap, float minScale, float maxScale, float colliderRadius, bool cluster, float nearRoad = 0f)
            {
                int placed = 0;
                for (int tries = 0; tries < count * 6 && placed < count; tries++)
                {
                    float x = Random.Range(Origin.x + 8, Origin.x + Size - 8), z = Random.Range(Origin.z + 8, Origin.z + Size - 8);
                    if (cluster && Mathf.PerlinNoise(x * 0.035f + 3f, z * 0.035f + 9f) < 0.47f) continue;
                    float road = DistToRoad(x, z);
                    if (road < roadGap || (nearRoad > 0f && road > nearRoad)) continue;
                    if (HeightAt(x, z) > 22f && roadGap > 2f && colliderRadius < 1f) continue; // bare mountain tops
                    if (Vector2.Distance(new Vector2(x, z), new Vector2(Village.x, Village.z)) < (roadGap > 2f ? 26f : 8f)) continue;
                    if (roadGap > 2f && clear.Any(c => Vector2.Distance(new Vector2(x, z), new Vector2(c.x, c.z)) < 8f)) continue;
                    var go = Put("Nature/" + names[Random.Range(0, names.Length)], nature, Ground(x, z), Random.Range(0f, 360f), Random.Range(minScale, maxScale));
                    if (colliderRadius > 0f)
                    {
                        var c = new GameObject("Trunk").AddComponent<CapsuleCollider>();
                        c.transform.SetParent(nature, false);
                        c.transform.position = go.transform.position + Vector3.up * 1.5f;
                        c.radius = colliderRadius; c.height = 3f;
                    }
                    if (colliderRadius <= 0f && nearRoad > 0f)
                        foreach (var tr in go.GetComponentsInChildren<Transform>()) tr.gameObject.layer = SmallLayer;
                    else
                    {
                        var lod = go.AddComponent<LODGroup>(); // drop it once it is a speck
                        lod.SetLODs(new[] { new LOD(0.018f, go.GetComponentsInChildren<Renderer>()) });
                        lod.RecalculateBounds();
                    }
                    placed++;
                }
            }

            Spread(new[] { "CommonTree_1", "CommonTree_2", "CommonTree_3", "Pine_1", "Pine_2", "Pine_3" }, 4200, 8f, 1f, 1.6f, 0.45f, true);
            Spread(new[] { "DeadTree_1", "TwistedTree_1", "TwistedTree_2" }, 180, 8f, 0.8f, 1.2f, 0.5f, false);
            Spread(new[] { "Rock_Medium_1", "Rock_Medium_2", "Rock_Medium_3" }, 600, 7f, 0.8f, 3f, 1.1f, false);
            Spread(new[] { "Bush_Common", "Bush_Common_Flowers", "Fern_1" }, 1200, 4.5f, 0.6f, 1.1f, 0f, false, 40f);
            Spread(new[] { "Grass_Common_Short", "Grass_Wispy_Short", "Clover_1", "Grass_Common_Short" }, 5000, 3f, 0.5f, 0.9f, 0f, false, 22f);
            Spread(new[] { "Pebble_Round_1", "Pebble_Round_2", "Pebble_Square_1" }, 600, 1.5f, 0.8f, 1.6f, 0f, false, 8f);
        }

        static void Lighting()
        {
            foreach (var l in Object.FindObjectsByType<Light>())
                if (l.type == LightType.Directional)
                {
                    l.color = new Color(1f, 0.82f, 0.6f);
                    l.intensity = 1.55f;
                    l.shadows = LightShadows.Soft;
                    l.transform.rotation = Quaternion.Euler(34f, -55f, 0f);
                    RenderSettings.sun = l;
                }
            var sky = new Material(Shader.Find("Skybox/Procedural"));
            sky.SetColor("_SkyTint", new Color(0.55f, 0.6f, 0.72f));
            sky.SetColor("_GroundColor", new Color(0.3f, 0.28f, 0.26f));
            sky.SetFloat("_AtmosphereThickness", 1.15f);
            sky.SetFloat("_Exposure", 1.05f);
            AssetDatabase.DeleteAsset(Out + "/Sky.mat");
            AssetDatabase.CreateAsset(sky, Out + "/Sky.mat");
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.62f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.45f, 0.42f, 0.4f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.18f, 0.15f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.62f, 0.6f, 0.62f);
            RenderSettings.fogDensity = 0.0028f;

            var vol = Object.FindAnyObjectByType<Volume>();
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.DeleteAsset(Out + "/Look.asset");
            AssetDatabase.CreateAsset(profile, Out + "/Look.asset");
            var tone = profile.Add<Tonemapping>(true); tone.mode.value = TonemappingMode.ACES;
            var bloom = profile.Add<Bloom>(true); bloom.intensity.value = 0.6f; bloom.threshold.value = 1.05f;
            var color = profile.Add<ColorAdjustments>(true); color.postExposure.value = 0.25f; color.contrast.value = 12f; color.saturation.value = 16f;
            var vig = profile.Add<Vignette>(true); vig.intensity.value = 0.24f;
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            vol.sharedProfile = profile;
        }
    }
}
