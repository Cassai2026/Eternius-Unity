using System;
using System.Collections;
using System.Collections.Generic;
using Eternius.Core;
using Eternius.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Eternius.World
{
    /// <summary>
    /// Upgrades the 14 Open World dungeon gates and in-dungeon RunicBarrier energy walls
    /// with animated runic portals, gothic stonework, braziers, and sky beacons.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class EterniusGateVisuals : MonoBehaviour
    {
        private static bool _hooked;
        private static EterniusGateVisuals _instance;

        private static readonly string[] GateColorsHex =
        {
            "#F0B84C", // 1  Janus
            "#3FD8C0", // 2  Jormungandr
            "#FFD666", // 3  Anubis
            "#FF582A", // 4  Apep
            "#9D66FF", // 5  Raven
            "#E83B2E", // 6  Ravana
            "#88C6FF", // 7  Vali
            "#4DD2FF", // 8  Vritra
            "#E699FF", // 9  Iris
            "#FF6A22", // 10 Iblis
            "#7E94FF", // 11 Sigyn
            "#E07834", // 12 Set
            "#FFE270", // 13 Horus
            "#E04A7A"  // 14 Morrigan
        };

        private readonly List<UnityEngine.Object> _ownedAssets = new List<UnityEngine.Object>();
        private readonly List<AnimatedPortal> _portals = new List<AnimatedPortal>();
        private readonly List<AnimatedBarrier> _barriers = new List<AnimatedBarrier>();

        private Texture2D _portalCoreTex;
        private Texture2D _portalRingTex;
        private Texture2D _barrierTex;
        private Texture2D _beaconTex;

        private struct AnimatedPortal
        {
            public Transform ring;
            public Material coreMat;
            public Material ringMat;
            public Color baseColor;
            public float phase;
            public Light portalLight;
            public float baseLightIntensity;
        }

        private struct AnimatedBarrier
        {
            public Material mat;
            public Color baseColor;
            public float phase;
        }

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
            if (sceneName == "StartMenu" || _instance != null) return;
            var go = new GameObject("EterniusGateVisuals");
            _instance = go.AddComponent<EterniusGateVisuals>();
        }

        private IEnumerator Start()
        {
            yield return null; // wait for OpenWorld / LevelLoader / GameLoop setup

            _portalCoreTex = BuildPortalCoreTexture(256);
            _portalRingTex = BuildPortalRingTexture(256);
            _barrierTex = BuildBarrierTexture(128);
            _beaconTex = BuildBeaconTexture(64, 128);
            _ownedAssets.Add(_portalCoreTex);
            _ownedAssets.Add(_portalRingTex);
            _ownedAssets.Add(_barrierTex);
            _ownedAssets.Add(_beaconTex);

            if (SceneManager.GetActiveScene().name == "OpenWorld")
                UpgradeOpenWorldGates();
            else
                UpgradeDungeonBarriers();
        }

        private void UpgradeOpenWorldGates()
        {
            var ow = FindAnyObjectByType<EterniusOpenWorld>();
            if (ow == null || ow.dungeonGates == null || ow.dungeonGates.Count == 0) return;

            var catalog = ow.catalog;
            var loop = EterniusGameLoop.Instance;
            var cleared = EterniusSaveSystem.Current?.clearedGateIds;

            var pillarPrefab = catalog?.GetPrefab("Packs/KayKitDungeon/pillar_decorated.gltf.glb");
            var archPrefab = catalog?.GetPrefab("Packs/KayKitDungeon/wall_arched.gltf.glb");
            var brazierPrefab = catalog?.GetPrefab("Models/Props/stone_fire_pit.glb");
            var rockTex = catalog?.GetTexture("Textures/Surfaces/rock.png");
            var rockNrm = catalog?.GetTexture("Textures/Surfaces/rock_normal.png");

            var basaltMat = CreateBasaltMaterial(rockTex, rockNrm, new Color(0.24f, 0.23f, 0.28f, 1f));
            var darkArchMat = CreateBasaltMaterial(rockTex, rockNrm, new Color(0.20f, 0.19f, 0.24f, 1f));
            var villageCenter = new Vector3(33.78f, 0f, 38.51f);
            var terr = Terrain.activeTerrain;
            float terrY = terr != null ? terr.transform.position.y : 0f;

            for (int i = 0; i < ow.dungeonGates.Count; i++)
            {
                var gate = ow.dungeonGates[i];
                if (gate == null || gate.Find("GateVisualsRoot") != null) continue;

                Color tint = ParseHex(GateColorsHex[i % GateColorsHex.Length], new Color(0.94f, 0.72f, 0.30f));
                var gateEntry = loop != null ? loop.GetGateEntry(i) : null;
                bool isCleared = false;
                if (cleared != null && gateEntry != null)
                {
                    if (!string.IsNullOrEmpty(gateEntry.id) && cleared.Contains(gateEntry.id)) isCleared = true;
                    else if (!string.IsNullOrEmpty(gateEntry.name) && cleared.Contains(gateEntry.name)) isCleared = true;
                }
                if (isCleared)
                    tint = Color.Lerp(tint, new Color(0.35f, 0.92f, 0.60f), 0.35f);

                // Darken stacked Rock_Medium_* pieces to weathered basalt
                foreach (var r in gate.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null || r.name == "Portal") continue;
                    string rn = r.gameObject.name;
                    if (rn.Contains("Rock_Medium") || (r.transform.parent != null && r.transform.parent.name.Contains("Rock_Medium")))
                    {
                        r.sharedMaterial = basaltMat;
                    }
                }

                var vRoot = new GameObject("GateVisualsRoot").transform;
                vRoot.SetParent(gate, false);

                // Gothic KayKit decorated pillars framing the stone doorway
                if (pillarPrefab != null)
                {
                    foreach (float zSide in new[] { -3.2f, 3.2f })
                    {
                        var p = Instantiate(pillarPrefab, vRoot);
                        p.name = zSide < 0f ? "GothicPillarL" : "GothicPillarR";
                        p.transform.localPosition = new Vector3(0f, -0.15f, zSide);
                        p.transform.localRotation = Quaternion.identity;
                        p.transform.localScale = new Vector3(1.18f, 1.55f, 1.18f);
                        StripColliders(p);
                        ApplyMaterial(p, basaltMat);
                    }
                }

                // Note: KayKit wall_arched.gltf.glb is a solid wall (no opening), so keep the portal archway completely clear!
                // We frame the swirling vortex using the dark basalt rocks + flanking KayKit decorated pillars + braziers.

                // Flanking stone fire-pit braziers on the side facing the village road
                if (brazierPrefab != null)
                {
                    float sideX = (villageCenter.x - gate.position.x) >= 0f ? 2.3f : -2.3f;
                    foreach (float zSide in new[] { -3.9f, 3.9f })
                    {
                        var b = Instantiate(brazierPrefab, vRoot);
                        b.name = zSide < 0f ? "GateBrazierL" : "GateBrazierR";
                        Vector3 worldPos = gate.TransformPoint(new Vector3(sideX, 0f, zSide));
                        if (terr != null)
                            worldPos.y = terr.SampleHeight(worldPos) + terrY - 0.08f;
                        b.transform.position = worldPos;
                        b.transform.localScale = Vector3.one * 0.92f;
                        StripColliders(b);
                        Color flameCol = Color.Lerp(new Color(1f, 0.56f, 0.16f), tint, 0.45f);
                        EterniusVFX.AttachTorchFlame(b.transform, new Vector3(0f, 0.45f, 0f), i == 0, 10f, flameCol);
                    }
                }

                // Replace flat yellow Portal quad with deep swirling runic vortex
                var portalTr = gate.Find("Portal");
                Material coreMat = CreateTransparentUnlit(_portalCoreTex, tint, 1.15f, additive: false, queue: 3020);
                Material ringMat = CreateTransparentUnlit(_portalRingTex, tint, 1.85f, additive: true, queue: 3030);

                if (portalTr != null)
                {
                    portalTr.localPosition = new Vector3(0f, 2.55f, 0f);
                    portalTr.localScale = new Vector3(4.8f, 5.2f, 1f);
                    var pr = portalTr.GetComponent<Renderer>();
                    if (pr != null)
                    {
                        pr.sharedMaterial = coreMat;
                        pr.shadowCastingMode = ShadowCastingMode.Off;
                        pr.receiveShadows = false;
                    }
                }

                // Inner additive rotating rune ring quad
                var ringQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(ringQuad.GetComponent<Collider>());
                ringQuad.name = "PortalRunes";
                ringQuad.transform.SetParent(vRoot, false);
                ringQuad.transform.localPosition = new Vector3(0f, 2.55f, 0f);
                ringQuad.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
                ringQuad.transform.localScale = new Vector3(4.5f, 4.5f, 1f);
                var rr = ringQuad.GetComponent<Renderer>();
                rr.sharedMaterial = ringMat;
                rr.shadowCastingMode = ShadowCastingMode.Off;
                rr.receiveShadows = false;

                // Match PortalLight to biome tint
                Light pLight = null;
                var plTr = gate.Find("PortalLight");
                if (plTr != null)
                {
                    pLight = plTr.GetComponent<Light>();
                    if (pLight != null)
                    {
                        pLight.color = tint;
                        pLight.intensity = 3.8f;
                        pLight.range = 18f;
                        pLight.shadows = LightShadows.None;
                    }
                }

                // Subtle rising arcane motes at the gate threshold
                EterniusVFX.AttachAmbientAura(vRoot, tint, 2.0f, i == 0 ? 12f : 5f);

                // Slender translucent 18m sky beacon for clear overworld navigation
                var beaconMat = CreateTransparentUnlit(_beaconTex, new Color(tint.r, tint.g, tint.b, 0.24f), 1.35f, additive: true, queue: 3010);
                var beaconRoot = new GameObject("SkyBeacon").transform;
                beaconRoot.SetParent(vRoot, false);
                beaconRoot.localPosition = new Vector3(0f, 14.2f, 0f);
                for (int q = 0; q < 2; q++)
                {
                    var bq = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Destroy(bq.GetComponent<Collider>());
                    bq.name = $"BeaconPlane_{q}";
                    bq.transform.SetParent(beaconRoot, false);
                    bq.transform.localRotation = Quaternion.Euler(0f, q * 90f, 0f);
                    bq.transform.localScale = new Vector3(1.85f, 18f, 1f);
                    var br = bq.GetComponent<Renderer>();
                    br.sharedMaterial = beaconMat;
                    br.shadowCastingMode = ShadowCastingMode.Off;
                    br.receiveShadows = false;
                }

                _portals.Add(new AnimatedPortal
                {
                    ring = ringQuad.transform,
                    coreMat = coreMat,
                    ringMat = ringMat,
                    baseColor = tint,
                    phase = i * 1.13f,
                    portalLight = pLight,
                    baseLightIntensity = pLight != null ? pLight.intensity : 3.8f
                });
            }
        }

        private void UpgradeDungeonBarriers()
        {
            var loader = FindAnyObjectByType<EterniusLevelLoader>();
            if (loader == null || loader.SpawnedBarriers == null) return;

            Color accent = ParseHex(loader.LoadedLevel?.colors?.colour, new Color(1f, 0.78f, 0.32f));
            for (int i = 0; i < loader.SpawnedBarriers.Count; i++)
            {
                var b = loader.SpawnedBarriers[i];
                if (b == null) continue;
                var wall = b.transform.Find("EnergyWall");
                if (wall == null) continue;
                var r = wall.GetComponent<Renderer>();
                if (r == null) continue;

                // no more glowing slab
                r.enabled = false;
                BuildRockfall(b.transform, wall.localScale.x, loader.catalog);
                var aura = b.GetComponentInChildren<ParticleSystem>();
                if (aura != null) aura.gameObject.SetActive(false);
                continue;
#pragma warning disable CS0162
                var mat = CreateTransparentUnlit(_barrierTex, new Color(accent.r, accent.g, accent.b, 0.72f), 1.4f, additive: true, queue: 3025);
                if (mat.HasProperty("_BaseMap"))
                {
                    float tilesX = Mathf.Max(1.5f, wall.localScale.x * 0.45f);
                    float tilesY = Mathf.Max(1.2f, wall.localScale.y * 0.45f);
                    mat.SetTextureScale("_BaseMap", new Vector2(tilesX, tilesY));
                }
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;

                _barriers.Add(new AnimatedBarrier
                {
                    mat = mat,
                    baseColor = accent,
                    phase = i * 0.85f
                });
            }
        }

        // the way ahead is blocked by a fall of rock, which clears when the stage is won
        private static void BuildRockfall(Transform barrier, float width, EterniusAssetCatalog catalog)
        {
            if (catalog == null || barrier.Find("Rockfall") != null) return;
            var root = new GameObject("Rockfall").transform;
            root.SetParent(barrier, false);
            var random = new System.Random(barrier.name.GetHashCode());
            float Next(float lo, float hi) => lo + (float)random.NextDouble() * (hi - lo);
            for (int row = 0; row < 3; row++)
            {
                int count = Mathf.CeilToInt(width / 1.1f) - row;
                for (int i = 0; i < count; i++)
                {
                    var prefab = catalog.GetPrefab($"Packs/QuaterniusNature/Rock_Medium_{random.Next(1, 4)}.gltf");
                    if (prefab == null) continue;
                    var rock = Instantiate(prefab, root);
                    float x = count <= 1 ? 0f : Mathf.Lerp(-width * 0.5f, width * 0.5f, i / (count - 1f)) * (1f - row * 0.2f);
                    rock.transform.localPosition = new Vector3(x + Next(-0.3f, 0.3f), row * 0.8f - 0.25f, Next(-0.5f, 0.5f));
                    rock.transform.localRotation = Quaternion.Euler(Next(-25f, 25f), Next(0f, 360f), Next(-25f, 25f));
                    rock.transform.localScale = Vector3.one * Next(0.7f, 1.25f) * (row == 0 ? 1.15f : 0.85f);
                    foreach (var c in rock.GetComponentsInChildren<Collider>()) Destroy(c);
                }
            }
        }

        private void Update()
        {
            float t = Time.time;

            for (int i = 0; i < _portals.Count; i++)
            {
                var p = _portals[i];
                if (p.ring != null)
                {
                    float zRot = (t * 22f + p.phase * 57f) % 360f;
                    p.ring.localRotation = Quaternion.Euler(0f, -90f, zRot);
                }

                float pulse = 0.88f + Mathf.Sin(t * 2.1f + p.phase) * 0.12f;
                if (p.coreMat != null)
                {
                    Color c = p.baseColor * (1.05f * pulse);
                    c.a = 0.92f;
                    SetBaseColor(p.coreMat, c);
                }
                if (p.ringMat != null)
                {
                    Color rc = p.baseColor * (1.65f + Mathf.Sin(t * 3.1f + p.phase) * 0.30f);
                    rc.a = 0.86f;
                    SetBaseColor(p.ringMat, rc);
                }
                if (p.portalLight != null)
                {
                    p.portalLight.intensity = p.baseLightIntensity * (0.90f + Mathf.Sin(t * 2.6f + p.phase) * 0.10f);
                }
            }

            for (int i = 0; i < _barriers.Count; i++)
            {
                var b = _barriers[i];
                if (b.mat == null) continue;
                Vector2 offset = new Vector2(t * 0.10f + b.phase, -t * 0.16f);
                if (b.mat.HasProperty("_BaseMap"))
                    b.mat.SetTextureOffset("_BaseMap", offset);
                float pulse = 0.62f + Mathf.Sin(t * 2.8f + b.phase) * 0.14f;
                Color c = b.baseColor * 1.45f;
                c.a = pulse;
                SetBaseColor(b.mat, c);
            }
        }

        private Material CreateBasaltMaterial(Texture2D diffuse, Texture2D normal, Color tint)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(shader);
            m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
            if (diffuse != null && m.HasProperty("_BaseMap"))
            {
                m.SetTexture("_BaseMap", diffuse);
                m.SetTextureScale("_BaseMap", new Vector2(2f, 2f));
            }
            if (normal != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", normal);
                m.SetTextureScale("_BumpMap", new Vector2(2f, 2f));
                m.SetFloat("_BumpScale", 0.85f);
                m.EnableKeyword("_NORMALMAP");
            }
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.24f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.08f);
            _ownedAssets.Add(m);
            return m;
        }

        private Material CreateTransparentUnlit(Texture2D tex, Color color, float intensity, bool additive, int queue)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var m = new Material(shader);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
            Color c = new Color(color.r * intensity, color.g * intensity, color.b * intensity, color.a);
            SetBaseColor(m, c);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", additive ? 2f : 0f);
            if (m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetInt("_DstBlend", (int)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (m.HasProperty("_ZWrite")) m.SetInt("_ZWrite", 0);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            m.renderQueue = queue;
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _ownedAssets.Add(m);
            return m;
        }

        private static void SetBaseColor(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            else if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        private static void StripColliders(GameObject go)
        {
            foreach (var col in go.GetComponentsInChildren<Collider>(true))
                Destroy(col);
        }

        private static void ApplyMaterial(GameObject go, Material mat)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterial = mat;
        }

        private static Texture2D BuildPortalCoreTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var cols = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f; // -1 bottom .. +1 top
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;

                    // Arched gateway mask: flat near bottom, rounded gothic arch above center
                    float archY = ny > -0.15f ? (ny + 0.15f) / 1.12f : 0f;
                    float dist = Mathf.Sqrt(nx * nx * 1.15f + archY * archY);
                    if (ny < -0.15f)
                        dist = Mathf.Max(Mathf.Abs(nx) * 1.08f, (-0.15f - ny) * 1.12f);

                    float mask = 1f - Mathf.SmoothStep(0.68f, 0.98f, dist);
                    if (mask <= 0.002f)
                    {
                        cols[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    // Swirling vortex energy around a mysterious deep center
                    float cx = nx;
                    float cy = ny * 0.92f;
                    float r = Mathf.Sqrt(cx * cx + cy * cy);
                    float ang = Mathf.Atan2(cy, cx);

                    float swirl = 0.5f + 0.5f * Mathf.Sin(ang * 5f + r * 11f);
                    float swirl2 = 0.5f + 0.5f * Mathf.Sin(ang * 3f - r * 7.5f + 1.4f);
                    float rim = Mathf.Exp(-Mathf.Pow((r - 0.66f) * 7.0f, 2f));
                    float core = Mathf.Exp(-r * r * 5.2f);
                    float darkWell = Mathf.Clamp01(0.28f + r * 0.55f);

                    float lum = Mathf.Clamp01(darkWell * 0.35f + swirl * 0.28f + swirl2 * 0.18f + rim * 0.85f + core * 0.62f);
                    // Bright crisp white-tinted highlight along the inner vortex rim & center
                    float whiteMix = Mathf.Clamp01(rim * 0.55f + core * 0.45f);
                    byte cr = (byte)Mathf.RoundToInt(Mathf.Lerp(lum, 1f, whiteMix * 0.4f) * 255f);
                    byte cg = (byte)Mathf.RoundToInt(Mathf.Lerp(lum, 1f, whiteMix * 0.4f) * 255f);
                    byte cb = (byte)Mathf.RoundToInt(Mathf.Lerp(lum, 1f, whiteMix * 0.4f) * 255f);
                    byte ca = (byte)Mathf.RoundToInt(Mathf.Clamp01(mask * (0.72f + rim * 0.28f)) * 255f);
                    cols[y * size + x] = new Color32(cr, cg, cb, ca);
                }
            }
            tex.SetPixels32(cols);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D BuildPortalRingTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var cols = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float ang = Mathf.Atan2(ny, nx);

                    // Outer rune ring + segmented arcane dashes
                    float outerRing = Mathf.Exp(-Mathf.Pow((r - 0.78f) * 24f, 2f));
                    float dashes = (Mathf.Sin(ang * 14f) * 0.5f + 0.5f) >= 0.18f ? 1f : 0f;
                    float innerRing = Mathf.Exp(-Mathf.Pow((r - 0.52f) * 20f, 2f));
                    float spokes = Mathf.Pow(Mathf.Abs(Mathf.Sin(ang * 4f)), 6f) * Mathf.Exp(-Mathf.Pow((r - 0.65f) * 9f, 2f));
                    float wisps = Mathf.Exp(-Mathf.Pow((r - 0.34f) * 7f, 2f)) * (0.5f + 0.5f * Mathf.Sin(ang * 6f - r * 14f));

                    float a = Mathf.Clamp01(outerRing * (0.35f + dashes * 0.65f) + innerRing * 0.75f + spokes * 0.65f + wisps * 0.55f);
                    byte v = (byte)Mathf.RoundToInt(a * 255f);
                    cols[y * size + x] = new Color32(255, 255, 255, v);
                }
            }
            tex.SetPixels32(cols);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D BuildBarrierTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            var cols = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    // Runic diamond lattice + subtle horizontal energy sigil bands
                    float d1 = Mathf.Abs(Mathf.Sin((u + v) * Mathf.PI * 4f));
                    float d2 = Mathf.Abs(Mathf.Sin((u - v) * Mathf.PI * 4f));
                    float lattice = Mathf.Pow(1f - Mathf.Min(d1, d2), 4f);
                    float bands = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(v * Mathf.PI * 6f), 5f) * 0.55f;
                    float glyphs = ((Mathf.Sin(u * Mathf.PI * 10f) * Mathf.Cos(v * Mathf.PI * 8f) * 0.5f + 0.5f) >= 0.62f ? 1f : 0f) * 0.35f;

                    float a = Mathf.Clamp01(0.14f + lattice * 0.62f + bands + glyphs);
                    cols[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(cols);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D BuildBeaconTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var cols = new Color32[w * h];

            for (int y = 0; y < h; y++)
            {
                float vy = y / (float)(h - 1);
                float vFade = Mathf.Clamp01(vy * 4f) * Mathf.Pow(1f - vy, 1.85f);
                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)(w - 1)) * 2f - 1f;
                    float hFade = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(nx)), 2.2f);
                    byte a = (byte)Mathf.RoundToInt(vFade * hFade * 255f);
                    cols[y * w + x] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(cols);
            tex.Apply(false, true);
            return tex;
        }

        private static Color ParseHex(string hex, Color fallback)
        {
            if (string.IsNullOrEmpty(hex)) return fallback;
            if (ColorUtility.TryParseHtmlString(hex, out var col)) return col;
            return fallback;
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
