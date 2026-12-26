using System.Collections.Generic;
using Eternius.Core;
using Eternius.Data;
using UnityEngine;
using UnityEngine.Rendering;

namespace Eternius.World
{
    // Dark-fantasy pass: surface relief, grimmer colours, dead grass and pebbles, moody light and fog.
    public static class EterniusCinematicLook
    {
        private const string Nature = "Packs/QuaterniusNature/";
        private static readonly int BaseColor = Shader.PropertyToID("baseColorFactor");

        public static void Dress(EterniusLevelLoader loader, EterniusAssetCatalog catalog)
        {
            if (loader == null || catalog == null) return;
            var normals = new Dictionary<Texture, Texture2D>();
            var seenMats = new HashSet<Material>();
            var copies = new Dictionary<Material, Material>();
            var meshes = new HashSet<Mesh>();

            foreach (var group in new[] { "LevelTerrainMesh/Terrain", "Props", "Trees", "Buildings", "ExtraModels", "Wells" })
            {
                var root = loader.transform.Find(group);
                if (root == null) continue;
                bool ground = group.StartsWith("LevelTerrain");

                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var mats = r.sharedMaterials;
                    bool relief = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var src = mats[i];
                        if (src == null || !src.HasProperty("normalTexture")) continue;
                        if (!copies.TryGetValue(src, out var m))
                        {
                            m = seenMats.Contains(src) ? src : new Material(src);
                            copies[src] = m;
                            seenMats.Add(m);
                            var albedo = m.HasProperty("baseColorTexture") ? m.GetTexture("baseColorTexture") : null;
                            if (albedo != null && m.GetTexture("normalTexture") == null)
                            {
                                if (!normals.TryGetValue(albedo, out var n)) normals[albedo] = n = MakeNormalMap(albedo, ground ? 3.2f : 2.4f);
                                m.SetTexture("normalTexture", n);
                                if (m.HasProperty("normalTexture_ST")) m.SetVector("normalTexture_ST", m.GetVector("baseColorTexture_ST"));
                            }
                            if (m.HasProperty(BaseColor))
                            {
                                var c = m.GetColor(BaseColor);
                                m.SetColor(BaseColor, ground ? c * new Color(1.02f, 0.94f, 0.72f, 1f) : Grim(c, 0.05f, 1.08f));
                            }
                        }
                        mats[i] = m;
                        relief |= m.GetTexture("normalTexture") != null;
                    }
                    r.sharedMaterials = mats;

                    var mf = r.GetComponent<MeshFilter>();
                    if (relief && mf != null && mf.sharedMesh != null && mf.sharedMesh.isReadable
                        && mf.sharedMesh.uv.Length > 0 && mf.sharedMesh.tangents.Length == 0)
                    {
                        var copy = Object.Instantiate(mf.sharedMesh);
                        copy.RecalculateTangents();
                        mf.sharedMesh = copy;
                        meshes.Add(copy);
                    }
                }
            }

            ScatterGroundCover(loader, catalog);
        }

        // Call after the biome has set its colours. Keeps each level's hue but pulls it darker and greyer.
        public static void Grade(Light sun, float biomeFogDensity)
        {
            RenderSettings.ambientSkyColor = Grim(RenderSettings.ambientSkyColor, 0.2f, 1.05f);
            RenderSettings.ambientEquatorColor = Grim(RenderSettings.ambientEquatorColor, 0.2f, 1.05f);
            RenderSettings.ambientGroundColor = Grim(RenderSettings.ambientGroundColor, 0.2f, 1.05f);
            RenderSettings.fogColor = Grim(RenderSettings.fogColor, 0.15f, 1f);
            RenderSettings.fogDensity = Mathf.Clamp(biomeFogDensity * 1.6f, 0.007f, 0.011f);
            if (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_Exposure"))
                RenderSettings.skybox.SetFloat("_Exposure", 1f);
            if (sun != null)
            {
                sun.color = Color.Lerp(sun.color, new Color(1f, 0.82f, 0.6f), 0.55f);
                sun.intensity = 2.3f;
                sun.shadowStrength = 0.8f;
            }
        }

        private static Color Grim(Color c, float desaturate, float brightness)
        {
            float grey = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
            var o = Color.Lerp(c, new Color(grey, grey, grey, c.a), desaturate) * brightness;
            o.a = c.a;
            return o;
        }

        // Height from brightness, so flat painted stone catches the light.
        private static Texture2D MakeNormalMap(Texture source, float strength)
        {
            const int size = 512;
            var rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(source, rt);
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var read = new Texture2D(size, size, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            read.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);

            var px = read.GetPixels32();
            var result = new Color32[px.Length];
            float H(int x, int y)
            {
                var p = px[((y + size) % size) * size + (x + size) % size];
                return (p.r * 0.3f + p.g * 0.59f + p.b * 0.11f) / 255f;
            }
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var n = new Vector3((H(x - 1, y) - H(x + 1, y)) * strength, (H(x, y - 1) - H(x, y + 1)) * strength, 1f).normalized;
                result[y * size + x] = new Color32((byte)((n.x * 0.5f + 0.5f) * 255), (byte)((n.y * 0.5f + 0.5f) * 255), (byte)((n.z * 0.5f + 0.5f) * 255), 255);
            }
            Object.DestroyImmediate(read);

            var map = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { name = source.name + "_Normal", wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 };
            map.SetPixels32(result);
            map.Apply(true);
            return map;
        }

        private static void ScatterGroundCover(EterniusLevelLoader loader, EterniusAssetCatalog catalog)
        {
            var terrain = loader.transform.Find("LevelTerrainMesh/Terrain");
            var old = loader.transform.Find("GroundCover");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            if (terrain == null) return;
            var filter = terrain.GetComponentInChildren<MeshFilter>();
            var collider = terrain.GetComponentInChildren<Collider>();
            if (filter == null || collider == null) return;

            // name, share of placements, scale
            var kinds = new (string name, int weight, float scale)[]
            {
                ("Grass_Common_Short", 5, 0.75f), ("Grass_Wispy_Short", 5, 0.8f), ("Grass_Wispy_Tall", 1, 0.55f),
                ("Pebble_Round_1", 2, 0.9f), ("Pebble_Round_3", 2, 0.9f), ("Pebble_Square_1", 1, 0.9f), ("Fern_1", 1, 0.5f),
            };
            var bag = new List<(GameObject prefab, float scale)>();
            foreach (var k in kinds)
            {
                var prefab = catalog.GetPrefab(Nature + k.name + ".gltf");
                if (prefab != null) for (int i = 0; i < k.weight; i++) bag.Add((prefab, k.scale));
            }
            if (bag.Count == 0) return;

            var mats = new Dictionary<Material, Material>();
            var cells = new Dictionary<(Material, int, int), List<CombineInstance>>();
            var roads = loader.LoadedLevel?.roadSegmentsMeters;
            var rng = new System.Random(1701);
            float Next(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var bounds = filter.GetComponent<Renderer>().bounds;
            Physics.SyncTransforms();

            for (int patch = 0; patch < 4000; patch++)
            {
                var centre = new Vector2(Next(bounds.min.x, bounds.max.x), Next(bounds.min.z, bounds.max.z));
                var pick = bag[rng.Next(bag.Count)];
                for (int blade = 0; blade < 6; blade++)
                {
                    float x = centre.x + Next(-1.3f, 1.3f), z = centre.y + Next(-1.3f, 1.3f);
                    if (NearRoad(roads, x, z, 2.6f)) continue;
                    var ray = new Ray(new Vector3(x, bounds.max.y + 30f, z), Vector3.down);
                    if (!Physics.Raycast(ray, out var hit, 100f) || hit.collider != collider) continue;

                    var place = Matrix4x4.TRS(hit.point, Quaternion.Euler(0f, Next(0f, 360f), 0f), Vector3.one * pick.scale * Next(0.7f, 1.3f));
                    foreach (var part in pick.prefab.GetComponentsInChildren<MeshFilter>(true))
                    {
                        var src = part.GetComponent<MeshRenderer>();
                        if (src == null || src.sharedMaterial == null || part.sharedMesh == null) continue;
                        if (!mats.TryGetValue(src.sharedMaterial, out var m))
                        {
                            m = new Material(src.sharedMaterial) { enableInstancing = true };
                            if (m.HasProperty(BaseColor)) m.SetColor(BaseColor, m.GetColor(BaseColor) * new Color(0.80f, 0.70f, 0.48f, 1f));
                            mats[src.sharedMaterial] = m;
                        }
                        var key = (m, Mathf.FloorToInt(x / 30f), Mathf.FloorToInt(z / 30f));
                        if (!cells.TryGetValue(key, out var list)) cells[key] = list = new List<CombineInstance>();
                        var local = pick.prefab.transform.worldToLocalMatrix * part.transform.localToWorldMatrix;
                        list.Add(new CombineInstance { mesh = part.sharedMesh, transform = loader.transform.worldToLocalMatrix * place * local });
                    }
                }
            }

            var holder = new GameObject("GroundCover").transform;
            holder.SetParent(loader.transform, false);
            foreach (var cell in cells)
            {
                var mesh = new Mesh { name = "GroundCover", indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(cell.Value.ToArray(), true, true);
                var go = new GameObject("Cover");
                go.transform.SetParent(holder, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = cell.Key.Item1;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static bool NearRoad(List<float[][]> roads, float x, float z, float within)
        {
            if (roads == null) return false;
            var p = new Vector2(x, z);
            foreach (var s in roads)
            {
                var a3 = EterniusCoords.ToUnityPos(s[0]);
                var b3 = EterniusCoords.ToUnityPos(s[1]);
                Vector2 a = new Vector2(a3.x, a3.z), ab = new Vector2(b3.x, b3.z) - a;
                float t = ab.sqrMagnitude < 0.0001f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                if ((a + ab * t - p).sqrMagnitude < within * within) return true;
            }
            return false;
        }
    }
}
