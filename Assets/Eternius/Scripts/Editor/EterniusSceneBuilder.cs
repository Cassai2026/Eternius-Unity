using System.IO;
using Eternius.Core;
using Eternius.Data;
using Eternius.Gameplay;
using Eternius.UI;
using Eternius.World;
using Unity.AI.Navigation;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Eternius.EditorTools
{
    public static class EterniusSceneBuilder
    {
        public const string CatalogPath = "Assets/Eternius/EterniusAssetCatalog.asset";
        public const string VolumeProfilePath = "Assets/Eternius/Settings/EterniusVolumeProfile.asset";
        public const string SkyJanusMatPath = "Assets/Eternius/Materials/Sky_Janus.mat";
        public const string Level01ScenePath = "Assets/Scenes/Level01_Janus.unity";
        public const string TerrainDataPath = "Assets/Eternius/Terrain/Level01_TerrainData.asset";

        [MenuItem("Eternius/Rebuild Asset Catalog")]
        public static EterniusAssetCatalog RebuildAssetCatalog()
        {
            GenerateSurfaceNormalMaps();

            var catalog = AssetDatabase.LoadAssetAtPath<EterniusAssetCatalog>(CatalogPath);
            if (catalog == null)
            {
                EnsureFolder("Assets/Eternius");
                catalog = ScriptableObject.CreateInstance<EterniusAssetCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            catalog.prefabs.Clear();
            catalog.textures.Clear();
            catalog.modelNames.Clear();
            catalog.textureNames.Clear();

            AddGlbFolder(catalog, "Assets/Eternius/Models", "Models");
            AddGlbFolder(catalog, "Assets/Eternius/Levels/Meshes", "Levels/Meshes");
            AddGlbFolder(catalog, "Assets/Eternius/Packs", "Packs");
            AddTextureFolder(catalog, "Assets/Eternius/Textures/Skies", "Textures/Skies");
            AddTextureFolder(catalog, "Assets/Eternius/Textures/Surfaces", "Textures/Surfaces");

            catalog.InvalidateCache();
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log($"[EterniusSceneBuilder] Catalog rebuilt: {catalog.modelNames.Count} prefabs, {catalog.textureNames.Count} textures.");
            return catalog;
        }

        private static void GenerateSurfaceNormalMaps()
        {
            string[] names = { "rock", "tile", "moss", "bark", "worn_metal", "cloth", "sand", "snow", "lava" };
            bool anyCreated = false;
            foreach (var n in names)
            {
                string srcPath = $"Assets/Eternius/Textures/Surfaces/{n}.png";
                string dstPath = $"Assets/Eternius/Textures/Surfaces/{n}_normal.png";
                if (!File.Exists(srcPath) || File.Exists(dstPath)) continue;

                byte[] bytes = File.ReadAllBytes(srcPath);
                var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!src.LoadImage(bytes)) { Object.DestroyImmediate(src); continue; }

                int w = src.width, h = src.height;
                var px = src.GetPixels32();
                var nrm = new Color32[w * h];
                float strength = 2.6f;

                float SampleLum(int x, int y)
                {
                    x = (x % w + w) % w;
                    y = (y % h + h) % h;
                    var c = px[y * w + x];
                    return (c.r * 0.299f + c.g * 0.587f + c.b * 0.114f) / 255f;
                }

                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        float tl = SampleLum(x - 1, y + 1), tc = SampleLum(x, y + 1), tr = SampleLum(x + 1, y + 1);
                        float ml = SampleLum(x - 1, y), mr = SampleLum(x + 1, y);
                        float bl = SampleLum(x - 1, y - 1), bc = SampleLum(x, y - 1), br = SampleLum(x + 1, y - 1);
                        float dx = (tr + 2f * mr + br) - (tl + 2f * ml + bl);
                        float dy = (tl + 2f * tc + tr) - (bl + 2f * bc + br);
                        Vector3 v = new Vector3(-dx * strength, -dy * strength, 1f).normalized;
                        nrm[y * w + x] = new Color32(
                            (byte)Mathf.Clamp(Mathf.RoundToInt((v.x * 0.5f + 0.5f) * 255f), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt((v.y * 0.5f + 0.5f) * 255f), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt((v.z * 0.5f + 0.5f) * 255f), 0, 255),
                            255);
                    }
                }

                var outTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                outTex.SetPixels32(nrm);
                outTex.Apply();
                File.WriteAllBytes(dstPath, outTex.EncodeToPNG());
                Object.DestroyImmediate(src);
                Object.DestroyImmediate(outTex);
                anyCreated = true;
            }

            if (anyCreated)
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                foreach (var n in names)
                {
                    string dstPath = $"Assets/Eternius/Textures/Surfaces/{n}_normal.png";
                    var imp = AssetImporter.GetAtPath(dstPath) as TextureImporter;
                    if (imp != null && imp.textureType != TextureImporterType.NormalMap)
                    {
                        imp.textureType = TextureImporterType.NormalMap;
                        imp.wrapMode = TextureWrapMode.Repeat;
                        imp.SaveAndReimport();
                    }
                }
            }
        }

        private static void UpgradeUrpQuality()
        {
            var names = QualitySettings.names;
            int pcIdx = -1;
            for (int i = 0; i < names.Length; i++)
                if (names[i].ToLowerInvariant().Contains("pc")) { pcIdx = i; break; }
            if (pcIdx < 0) pcIdx = names.Length - 1;
            QualitySettings.SetQualityLevel(pcIdx, true);

            var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            if (rp != null)
            {
                rp.msaaSampleCount = 4;
                rp.shadowDistance = 85f;
                rp.supportsHDR = true;
                EditorUtility.SetDirty(rp);
            }

            var rend = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
            if (rend != null && rend.rendererFeatures != null)
            {
                foreach (var f in rend.rendererFeatures)
                {
                    if (f == null || !f.name.Contains("AmbientOcclusion")) continue;
                    var so = new SerializedObject(f);
                    var settings = so.FindProperty("m_Settings");
                    if (settings != null)
                    {
                        var intensity = settings.FindPropertyRelative("Intensity");
                        var radius = settings.FindPropertyRelative("Radius");
                        var direct = settings.FindPropertyRelative("DirectLightingStrength");
                        if (intensity != null) intensity.floatValue = 0.55f;
                        if (radius != null) radius.floatValue = 0.45f;
                        if (direct != null) direct.floatValue = 0.20f;
                        so.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(f);
                    }
                }
                EditorUtility.SetDirty(rend);
            }
        }

        [MenuItem("Eternius/Apply Level 1 Realism Assets")]
        public static string ApplyLevel1RealismAssets()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<EterniusAssetCatalog>(CatalogPath);
            UpgradeUrpQuality();
            ApplyPostProcessingValues();

            var skyMat = AssetDatabase.LoadAssetAtPath<Material>(SkyJanusMatPath);
            if (skyMat != null)
            {
                skyMat.SetFloat("_Exposure", 0.55f);
                EditorUtility.SetDirty(skyMat);
            }

            // Update TerrainLayer assets non-destructively (keeps Level1Scenery & SceneryDresser intact!)
            const string brickDiffPath = "Assets/Eternius/Packs/World/Village/T_UnevenBrick_BaseColor.png";
            const string brickNrmPath = "Assets/Eternius/Packs/World/Village/T_UnevenBrick_Normal.png";
            var brickDiff = AssetDatabase.LoadAssetAtPath<Texture2D>(brickDiffPath) ?? (catalog != null ? catalog.GetTexture("Textures/Surfaces/tile.png") : null);
            var brickNrm = AssetDatabase.LoadAssetAtPath<Texture2D>(brickNrmPath) ?? (catalog != null ? catalog.GetTexture("Textures/Surfaces/tile_normal.png") : null);
            var mossDiff = catalog != null ? catalog.GetTexture("Textures/Surfaces/moss.png") : null;
            var mossNrm = catalog != null ? catalog.GetTexture("Textures/Surfaces/moss_normal.png") : null;
            var rockDiff = catalog != null ? catalog.GetTexture("Textures/Surfaces/rock.png") : null;
            var rockNrm = catalog != null ? catalog.GetTexture("Textures/Surfaces/rock_normal.png") : null;
            var barkDiff = catalog != null ? catalog.GetTexture("Textures/Surfaces/bark.png") : null;
            var barkNrm = catalog != null ? catalog.GetTexture("Textures/Surfaces/bark_normal.png") : null;

            EnsureAniso(brickDiff, 8);
            EnsureAniso(brickNrm, 8);
            EnsureAniso(mossDiff, 8);
            EnsureAniso(mossNrm, 8);
            EnsureAniso(rockDiff, 8);
            EnsureAniso(rockNrm, 8);
            EnsureAniso(barkDiff, 8);
            EnsureAniso(barkNrm, 8);

            MakeTerrainLayer("Layer_MossEarth", mossDiff, mossNrm, new Vector2(3.6f, 3.6f), new Color(0.34f, 0.39f, 0.28f, 1f), 0.22f, 1.3f);
            MakeTerrainLayer("Layer_CobbleRoad", brickDiff, brickNrm, new Vector2(2.0f, 2.0f), new Color(0.42f, 0.39f, 0.36f, 1f), 0.48f, 1.6f);
            MakeTerrainLayer("Layer_CliffRock", rockDiff, rockNrm, new Vector2(4.0f, 4.0f), new Color(0.32f, 0.31f, 0.34f, 1f), 0.28f, 1.3f);
            MakeTerrainLayer("Layer_MudSlate", barkDiff, barkNrm, new Vector2(3.2f, 3.2f), new Color(0.24f, 0.21f, 0.18f, 1f), 0.55f, 1.3f);

            bool updatedScene = false;
            var activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (!EditorApplication.isPlaying && activeScene.path == Level01ScenePath)
            {
                ApplyLevel1Lighting();
                EditorSceneManager.MarkSceneDirty(activeScene);
                EditorSceneManager.SaveScene(activeScene);
                updatedScene = true;
            }

            AssetDatabase.SaveAssets();
            return $"Applied Level 1 realism assets (brick={(brickDiff != null ? brickDiff.name : "fallback")}, sceneUpdated={updatedScene}, isPlaying={EditorApplication.isPlaying})";
        }

        private static void EnsureAniso(Texture2D tex, int level)
        {
            if (tex == null) return;
            string path = AssetDatabase.GetAssetPath(tex);
            if (string.IsNullOrEmpty(path)) return;
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null && imp.anisoLevel < level)
            {
                imp.anisoLevel = level;
                imp.SaveAndReimport();
            }
        }

        private static void ApplyPostProcessingValues()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }
            if (!profile.TryGet<Tonemapping>(out var tone)) tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            if (!profile.TryGet<ColorAdjustments>(out var ca)) ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.28f);
            ca.contrast.Override(14f);
            ca.saturation.Override(-12f);

            if (!profile.TryGet<SplitToning>(out var st)) st = profile.Add<SplitToning>(true);
            st.shadows.Override(EterniusCoords.ParseHex("#2B3548", new Color(0.17f, 0.21f, 0.28f)));
            st.highlights.Override(EterniusCoords.ParseHex("#F5C48C", new Color(0.96f, 0.77f, 0.55f)));
            st.balance.Override(-5f);

            if (!profile.TryGet<Bloom>(out var bloom)) bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.42f);
            bloom.threshold.Override(1.15f);
            bloom.scatter.Override(0.62f);

            if (!profile.TryGet<Vignette>(out var vig)) vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.38f);
            vig.smoothness.Override(0.55f);

            if (!profile.TryGet<FilmGrain>(out var fg)) fg = profile.Add<FilmGrain>(true);
            fg.type.Override(FilmGrainLookup.Thin1);
            fg.intensity.Override(0.14f);

            EditorUtility.SetDirty(profile);
        }

        private static void ApplyLevel1Lighting()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = EterniusCoords.ParseHex("#46536E", new Color(0.27f, 0.33f, 0.43f));
            RenderSettings.ambientEquatorColor = EterniusCoords.ParseHex("#2D3548", new Color(0.18f, 0.21f, 0.28f));
            RenderSettings.ambientGroundColor = EterniusCoords.ParseHex("#18171E", new Color(0.09f, 0.09f, 0.12f));
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = EterniusCoords.ParseHex("#13161E", new Color(0.075f, 0.086f, 0.118f));
            RenderSettings.fogDensity = 0.0085f;

            var sun = RenderSettings.sun;
            if (sun == null)
            {
                foreach (var l in Object.FindObjectsByType<Light>())
                    if (l.type == LightType.Directional) { sun = l; break; }
            }
            if (sun != null)
            {
                sun.color = EterniusCoords.ParseHex("#C8D4E6", new Color(0.78f, 0.83f, 0.90f));
                sun.intensity = 1.85f;
                sun.shadowStrength = 0.88f;
                sun.shadows = LightShadows.Soft;
                sun.transform.rotation = Quaternion.Euler(36f, -125f, 0f);
                RenderSettings.sun = sun;
            }
        }

        private static TerrainLayer MakeTerrainLayer(string assetName, Texture2D diffuse, Texture2D normal, Vector2 tileSize, Color tint, float smoothness, float normalScale = 1.3f)
        {
            EnsureFolder("Assets/Eternius/Terrain/Layers");
            string path = $"Assets/Eternius/Terrain/Layers/{assetName}.terrainlayer";
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (layer == null)
            {
                layer = new TerrainLayer();
                AssetDatabase.CreateAsset(layer, path);
            }
            layer.diffuseTexture = diffuse;
            layer.normalMapTexture = normal;
            layer.normalScale = normalScale;
            layer.tileSize = tileSize;
            layer.diffuseRemapMax = tint;
            layer.smoothness = smoothness;
            layer.metallic = 0.04f;
            EditorUtility.SetDirty(layer);
            return layer;
        }

        private static void BuildPbrTerrainForLevel(EterniusLevelLoader loader, LevelData data, EterniusAssetCatalog catalog)
        {
            if (loader == null || data?.terrain == null || catalog == null) return;
            var meshTerr = loader.transform.Find("LevelTerrainMesh/Terrain");
            var mc = meshTerr != null ? meshTerr.GetComponentInChildren<MeshCollider>() : null;
            if (mc == null) return;

            EnsureFolder("Assets/Eternius/Terrain");

            float size = Mathf.Max(40f, data.terrain.worldSizeMeters);
            float minY = data.terrain.minHeightMeters;
            float rangeY = Mathf.Max(2f, data.terrain.heightRangeMeters);
            int res = 129;

            // Sample exact heights from LevelTerrainMesh/Terrain MeshCollider (100% zero-flip alignment!)
            var heights = new float[res, res];
            float half = size * 0.5f;
            for (int z = 0; z < res; z++)
            {
                float wz = -half + (z / (float)(res - 1)) * size;
                for (int x = 0; x < res; x++)
                {
                    float wx = -half + (x / (float)(res - 1)) * size;
                    Vector3 origin = new Vector3(wx, minY + rangeY + 25f, wz);
                    if (mc.Raycast(new Ray(origin, Vector3.down), out var hit, rangeY + 60f))
                        heights[z, x] = Mathf.Clamp01((hit.point.y - minY) / rangeY);
                    else
                        heights[z, x] = Mathf.Clamp01((0f - minY) / rangeY);
                }
            }

            var td = AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainDataPath);
            if (td == null)
            {
                td = new TerrainData();
                AssetDatabase.CreateAsset(td, TerrainDataPath);
            }
            td.heightmapResolution = res;
            td.size = new Vector3(size, rangeY, size);
            td.SetHeights(0, 0, heights);

            // 4 normal-mapped gothic TerrainLayers (real medieval uneven cobble + damp mud + dark moss + slate)
            var brickDiff = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Eternius/Packs/World/Village/T_UnevenBrick_BaseColor.png") ?? catalog.GetTexture("Textures/Surfaces/tile.png");
            var brickNrm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Eternius/Packs/World/Village/T_UnevenBrick_Normal.png") ?? catalog.GetTexture("Textures/Surfaces/tile_normal.png");
            var lMoss = MakeTerrainLayer("Layer_MossEarth", catalog.GetTexture("Textures/Surfaces/moss.png"), catalog.GetTexture("Textures/Surfaces/moss_normal.png"), new Vector2(3.6f, 3.6f), new Color(0.34f, 0.39f, 0.28f, 1f), 0.22f, 1.3f);
            var lRoad = MakeTerrainLayer("Layer_CobbleRoad", brickDiff, brickNrm, new Vector2(2.0f, 2.0f), new Color(0.42f, 0.39f, 0.36f, 1f), 0.48f, 1.6f);
            var lRock = MakeTerrainLayer("Layer_CliffRock", catalog.GetTexture("Textures/Surfaces/rock.png"), catalog.GetTexture("Textures/Surfaces/rock_normal.png"), new Vector2(4.0f, 4.0f), new Color(0.32f, 0.31f, 0.34f, 1f), 0.28f, 1.3f);
            var lMud = MakeTerrainLayer("Layer_MudSlate", catalog.GetTexture("Textures/Surfaces/bark.png"), catalog.GetTexture("Textures/Surfaces/bark_normal.png"), new Vector2(3.2f, 3.2f), new Color(0.24f, 0.21f, 0.18f, 1f), 0.55f, 1.3f);
            td.terrainLayers = new[] { lMoss, lRoad, lRock, lMud };

            // Precompute road segments in XZ
            var segs = new System.Collections.Generic.List<(Vector2 a, Vector2 b)>();
            if (data.roadSegmentsMeters != null)
            {
                foreach (var s in data.roadSegmentsMeters)
                {
                    if (s == null || s.Length < 2) continue;
                    Vector3 a = EterniusCoords.ToUnityPos(s[0]);
                    Vector3 b = EterniusCoords.ToUnityPos(s[1]);
                    segs.Add((new Vector2(a.x, a.z), new Vector2(b.x, b.z)));
                }
            }

            Vector2 DistToPos(float[] p)
            {
                var u = EterniusCoords.ToUnityPos(p);
                return new Vector2(u.x, u.z);
            }
            Vector2 startXZ = data.start?.posMeters != null ? DistToPos(data.start.posMeters) : Vector2.zero;
            Vector2 bossXZ = data.bossCourt?.posMeters != null ? DistToPos(data.bossCourt.posMeters) : Vector2.zero;
            Vector2 gateXZ = data.greatGate?.posMeters != null ? DistToPos(data.greatGate.posMeters) : Vector2.zero;
            float bossR = data.bossCourt != null ? data.bossCourt.radiusMeters : 10f;

            // Paint 256x256 organic splatmap
            int am = 256;
            td.alphamapResolution = am;
            var alpha = new float[am, am, 4];
            for (int az = 0; az < am; az++)
            {
                float nv = az / (float)(am - 1);
                float wz = -half + nv * size;
                for (int ax = 0; ax < am; ax++)
                {
                    float nu = ax / (float)(am - 1);
                    float wx = -half + nu * size;
                    Vector2 p = new Vector2(wx, wz);

                    float dRoad = 999f;
                    foreach (var s in segs)
                    {
                        float d = DistToSegment(p, s.a, s.b);
                        if (d < dRoad) dRoad = d;
                    }
                    float noise = Mathf.PerlinNoise(wx * 0.14f + 11.3f, wz * 0.14f + 5.7f);
                    float dMod = dRoad + (noise - 0.5f) * 1.15f;

                    float wRoad = 1f - Mathf.SmoothStep(2.0f, 3.3f, dMod);
                    if (Vector2.Distance(p, startXZ) < 4.5f) wRoad = Mathf.Max(wRoad, 0.88f);
                    if (Vector2.Distance(p, bossXZ) < bossR * 0.85f) wRoad = Mathf.Max(wRoad, 0.78f);
                    if (Vector2.Distance(p, gateXZ) < 5.5f) wRoad = Mathf.Max(wRoad, 0.9f);
                    if (data.plazas != null)
                    {
                        foreach (var pl in data.plazas)
                        {
                            float dp = Vector2.Distance(p, DistToPos(pl.posMeters));
                            if (dp < pl.radiusMeters * 0.95f)
                                wRoad = Mathf.Max(wRoad, 1f - Mathf.SmoothStep(pl.radiusMeters * 0.55f, pl.radiusMeters * 0.95f, dp));
                        }
                    }

                    float wMud = Mathf.Clamp01(1f - Mathf.Abs(dMod - 3.3f) / 1.8f) * 0.65f + Mathf.Max(0f, noise - 0.58f) * 0.55f;
                    float slope = td.GetSteepness(nu, nv);
                    float wRock = Mathf.SmoothStep(16f, 28f, slope) + (noise > 0.72f ? 0.25f : 0f);
                    float wMoss = Mathf.Clamp01(1f - wRoad * 0.95f - wRock * 0.8f);

                    float sum = wMoss + wRoad + wRock + wMud;
                    if (sum < 0.001f) { wMoss = 1f; sum = 1f; }
                    alpha[az, ax, 0] = wMoss / sum;
                    alpha[az, ax, 1] = wRoad / sum;
                    alpha[az, ax, 2] = wRock / sum;
                    alpha[az, ax, 3] = wMud / sum;
                }
            }
            td.SetAlphamaps(0, 0, alpha);
            EditorUtility.SetDirty(td);

            var tGo = Terrain.CreateTerrainGameObject(td);
            tGo.name = "PBR_UnityTerrain";
            tGo.transform.SetParent(loader.transform, false);
            tGo.transform.localPosition = new Vector3(-half, minY, -half);
            var terrain = tGo.GetComponent<Terrain>();
            var tShader = Shader.Find("Universal Render Pipeline/Terrain/Lit");
            if (tShader != null)
            {
                string matPath = "Assets/Eternius/Terrain/EterniusTerrainLit.mat";
                var tMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (tMat == null)
                {
                    tMat = new Material(tShader);
                    AssetDatabase.CreateAsset(tMat, matPath);
                }
                terrain.materialTemplate = tMat;
            }
            terrain.heightmapPixelError = 4f;
            terrain.drawTreesAndFoliage = true;

            // Disable old faceted glTF terrain renderer & collider (keep Ponds water!)
            foreach (var r in meshTerr.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            foreach (var c in meshTerr.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        }

        private static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float l2 = ab.sqrMagnitude;
            if (l2 < 0.0001f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2);
            return Vector2.Distance(p, a + ab * t);
        }

        [MenuItem("Eternius/Build Level 01 Scene")]
        public static string RebuildCatalogAndLevel01()
        {
            var catalog = RebuildAssetCatalog();
            EnsureFolder("Assets/Eternius/Settings");
            EnsureFolder("Assets/Eternius/Materials");
            EnsureFolder("Assets/Scenes");

            UpgradeUrpQuality();

            // Panoramic twilight skybox (dimmed for Diablo 4 / Aion 2 mood)
            var skyTexPath = "Assets/Eternius/Textures/Skies/sky_janus.png";
            var importer = AssetImporter.GetAtPath(skyTexPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.wrapModeU = TextureWrapMode.Repeat;
                importer.wrapModeV = TextureWrapMode.Clamp;
                importer.maxTextureSize = 2048;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            var skyTex = AssetDatabase.LoadAssetAtPath<Texture2D>(skyTexPath);
            var skyMat = AssetDatabase.LoadAssetAtPath<Material>(SkyJanusMatPath);
            if (skyMat == null)
            {
                skyMat = new Material(Shader.Find("Skybox/Panoramic"));
                AssetDatabase.CreateAsset(skyMat, SkyJanusMatPath);
            }
            if (skyTex != null) skyMat.SetTexture("_MainTex", skyTex);
            skyMat.SetFloat("_Exposure", 0.55f);
            skyMat.SetFloat("_Mapping", 1f);
            EditorUtility.SetDirty(skyMat);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Diablo 4 / Aion 2 raking moonlight & deep midnight slate shadows
            RenderSettings.skybox = skyMat;
            var sunGo = new GameObject("Directional Light");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            RenderSettings.sun = sun;
            ApplyLevel1Lighting();

            // Global URP Post-Processing Volume (ACES + Split Toning + Film Grain + Bloom + Vignette)
            ApplyPostProcessingValues();
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);

            var volGo = new GameObject("Global Volume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;

            // Build Level 1 world via EterniusLevelLoader
            catalog = AssetDatabase.LoadAssetAtPath<EterniusAssetCatalog>(CatalogPath);
            var levelRoot = new GameObject("LevelRoot");
            var loader = levelRoot.AddComponent<EterniusLevelLoader>();
            loader.catalog = catalog;
            loader.levelFile = "Levels/Data/level_01_janus.json";
            var data = loader.BuildLevelInScene();

            // Replace faceted glTF ground with multi-layer normal-mapped Unity Terrain!
            BuildPbrTerrainForLevel(loader, data, catalog);

            // Re-bake NavMesh across the smooth Unity Terrain + buildings + fences + tree trunks
            var nav = levelRoot.AddComponent<NavMeshSurface>();
            nav.collectObjects = CollectObjects.Children;
            nav.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            loader.SetBarrierCollidersEnabled(false);
            Physics.SyncTransforms();
            nav.BuildNavMesh();
            loader.SetBarrierCollidersEnabled(true);

            // Cinematic low third-person action-RPG camera looking down Village Street
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 52f;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 300f;
            camGo.AddComponent<AudioListener>();
            var uacd = camGo.AddComponent<UniversalAdditionalCameraData>();
            uacd.renderPostProcessing = true;
            camGo.AddComponent<CinemachineBrain>();

            Vector3 startPos = data?.start != null ? EterniusCoords.ToUnityPos(data.start.posMeters) : new Vector3(33.78f, 0f, 38.51f);
            float yaw = data?.start != null ? -data.start.yawDeg : -90f;
            Quaternion startRot = Quaternion.Euler(0f, yaw, 0f);
            camGo.transform.position = startPos + Vector3.up * 2.8f - (startRot * Vector3.forward) * 7.2f;
            camGo.transform.LookAt(startPos + Vector3.up * 1.4f + (startRot * Vector3.forward) * 10f);

            var cmGo = new GameObject("HeroFollowCam");
            var cmCam = cmGo.AddComponent<CinemachineCamera>();
            cmCam.Lens.FieldOfView = 52f;
            var orbital = cmGo.AddComponent<CinemachineOrbitalFollow>();
            orbital.Radius = 7.2f;
            orbital.HorizontalAxis.Value = yaw;
            orbital.VerticalAxis.Value = 17f;
            cmGo.AddComponent<CinemachineRotationComposer>();
            var camRig = cmGo.AddComponent<EterniusCameraRig>();
            camRig.cmCamera = cmCam;
            camRig.orbitalFollow = orbital;

            // Gameplay Core
            var gameRoot = new GameObject("GameRoot");
            var audio = gameRoot.AddComponent<EterniusAudio>();
            var gameLoop = gameRoot.AddComponent<EterniusGameLoop>();
            var stageMgr = gameRoot.AddComponent<EterniusStageManager>();
            stageMgr.catalog = catalog;
            stageMgr.levelLoader = loader;
            stageMgr.gameLoop = gameLoop;

            var heroGo = new GameObject("Hero");
            heroGo.transform.position = startPos;
            heroGo.transform.rotation = startRot;
            heroGo.AddComponent<CharacterController>();
            var hero = heroGo.AddComponent<EterniusHeroController>();
            hero.catalog = catalog;
            hero.levelLoader = loader;
            hero.gameLoop = gameLoop;
            hero.audioPlayer = audio;
            hero.cameraRig = camRig;

            var hud = gameRoot.AddComponent<EterniusHUD>();
            hud.gameLoop = gameLoop;
            hud.stageManager = stageMgr;
            hud.hero = hero;

            gameRoot.AddComponent<EterniusBiomeWeather>();
            gameRoot.AddComponent<EterniusMinimap>();
            gameRoot.AddComponent<EterniusMenusUI>();

            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            DynamicGI.UpdateEnvironment();
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, Level01ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Level01ScenePath, true) };

            string summary = $"Built {Level01ScenePath}: buildings={loader.BuildingsCount}, props={loader.PropsCount}, extra={loader.ExtraModelsCount}, trees={loader.TreesCount}, foliage={loader.FoliageCount}, clutter={loader.ClutterCount}, fences={loader.FencesCount}, barriers={loader.SpawnedBarriers.Count}, chests={loader.SpawnedChests.Count}, missing={loader.MissingPrefabsCount}, navMesh={(nav.navMeshData != null ? "OK" : "NULL")}";
            Debug.Log("[EterniusSceneBuilder] " + summary);
            return summary;
        }

        private static void AddGlbFolder(EterniusAssetCatalog catalog, string rootAssetPath, string keyPrefix)
        {
            if (!AssetDatabase.IsValidFolder(rootAssetPath)) return;
            var guids = AssetDatabase.FindAssets("t:GameObject", new[] { rootAssetPath });
            foreach (var guid in guids)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                if (!assetPath.EndsWith(".glb", System.StringComparison.OrdinalIgnoreCase) &&
                    !assetPath.EndsWith(".gltf", System.StringComparison.OrdinalIgnoreCase)) continue;
                string rel = assetPath.Substring(rootAssetPath.Length).TrimStart('/').Replace('\\', '/');
                string key = string.IsNullOrEmpty(keyPrefix) ? rel : $"{keyPrefix}/{rel}";
                catalog.modelNames.Add(key);
            }
        }

        private static void AddTextureFolder(EterniusAssetCatalog catalog, string rootAssetPath, string keyPrefix)
        {
            if (!AssetDatabase.IsValidFolder(rootAssetPath)) return;
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { rootAssetPath });
            foreach (var guid in guids)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                string rel = assetPath.Substring(rootAssetPath.Length).TrimStart('/').Replace('\\', '/');
                string key = string.IsNullOrEmpty(keyPrefix) ? rel : $"{keyPrefix}/{rel}";
                catalog.textureNames.Add(key);
            }
        }

        private static void EnsureFolder(string assetFolder)
        {
            if (AssetDatabase.IsValidFolder(assetFolder)) return;
            string parent = Path.GetDirectoryName(assetFolder)?.Replace('\\', '/');
            string leaf = Path.GetFileName(assetFolder);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
