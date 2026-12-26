using System.Collections.Generic;
using Eternius.Core;
using UnityEngine;

namespace Eternius.World
{
    // Level 1 Dark-Fantasy Realism enricher:
    // 1. Repaints Quaternius Village Buildings & Wells (dark damp slate roofs, basalt stone, charred wood, warm candlelit glass).
    // 2. Stops Quaternius Nature grass/leaves/rocks from crushing to pure black in shadows.
    // 3. Tones down street lantern white-box glare and bright-red KayKit chest saturation.
    // 4. Tracks all runtime-instantiated Materials on a cleanup component so reloads/gate switches never leak GPU memory.
    public static class EterniusVisualEnricher
    {
        public static void EnrichLevel(EterniusLevelLoader loader, EterniusAssetCatalog catalog)
        {
            if (loader == null || catalog == null) return;

            var cleanup = loader.GetComponent<EterniusMaterialTracker>() ?? loader.gameObject.AddComponent<EterniusMaterialTracker>();
            cleanup.DisposeAll();

            var rockTex = catalog.GetTexture("Textures/Surfaces/rock.png");
            var rockNrm = catalog.GetTexture("Textures/Surfaces/rock_normal.png");
            var tileTex = catalog.GetTexture("Textures/Surfaces/tile.png");
            var tileNrm = catalog.GetTexture("Textures/Surfaces/tile_normal.png");
            var barkTex = catalog.GetTexture("Textures/Surfaces/bark.png");
            var barkNrm = catalog.GetTexture("Textures/Surfaces/bark_normal.png");
            var mossTex = catalog.GetTexture("Textures/Surfaces/moss.png");
            var mossNrm = catalog.GetTexture("Textures/Surfaces/moss_normal.png");
            var clothTex = catalog.GetTexture("Textures/Surfaces/cloth.png");
            var clothNrm = catalog.GetTexture("Textures/Surfaces/cloth_normal.png");
            var metalTex = catalog.GetTexture("Textures/Surfaces/worn_metal.png");
            var metalNrm = catalog.GetTexture("Textures/Surfaces/worn_metal_normal.png");

            var matCache = new Dictionary<string, Material>();
            Material CloneMat(Material src)
            {
                var m = new Material(src);
                cleanup.Track(m);
                return m;
            }

            // 1. Ponds -> deep glossy twilight mirror water
            var ponds = loader.transform.Find("LevelTerrainMesh/Ponds");
            if (ponds != null)
            {
                var waterColor = new Color(0.06f, 0.10f, 0.15f, 1f);
                foreach (var r in ponds.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.sharedMaterial == null) continue;
                    var m = CloneMat(r.sharedMaterial);
                    SetColor(m, waterColor);
                    if (m.HasProperty("metallicFactor")) m.SetFloat("metallicFactor", 0.35f);
                    if (m.HasProperty("roughnessFactor")) m.SetFloat("roughnessFactor", 0.08f);
                    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.35f);
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.92f);
                    r.sharedMaterial = m;
                }
            }

            // 2. Village Buildings & Wells -> replace cartoon red roofs, outlined stone & flat white windows
            _pal = BuildPalette(loader.LoadedLevel);
            EnrichVillageGroup(loader.transform.Find("Buildings"), rockTex, rockNrm, tileTex, tileNrm, barkTex, barkNrm, matCache, CloneMat);
            EnrichVillageGroup(loader.transform.Find("Wells"), rockTex, rockNrm, tileTex, tileNrm, barkTex, barkNrm, matCache, CloneMat);

            // 3. Procedural Props (walls, arches, tombs, columns, lanternPosts)
            var props = loader.transform.Find("Props");
            if (props != null)
            {
                Color gothicSlate = new Color(0.32f, 0.31f, 0.36f, 1f);
                Color darkRoof = new Color(0.22f, 0.23f, 0.28f, 1f);

                foreach (var r in props.GetComponentsInChildren<Renderer>(true))
                {
                    bool isLantern = (r.transform.root != null && r.name.ToLowerInvariant().Contains("lantern"))
                        || (r.transform.parent != null && r.transform.parent.name.StartsWith("lanternPost"));
                    var mats = r.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var orig = mats[i];
                        if (orig == null || HasTexture(orig)) continue;

                        string mn = (orig.name ?? "").ToLowerInvariant();
                        string key = (isLantern ? "lp_" : "pr_") + mn + "_" + orig.GetHashCode();
                        if (matCache.TryGetValue(key, out var cached))
                        {
                            mats[i] = cached;
                            changed = true;
                            continue;
                        }

                        var m = CloneMat(orig);
                        if (mn.Contains("glow") || mn.Contains("win"))
                        {
                            Color glow = new Color(0.92f, 0.52f, 0.16f);
                            SetColor(m, glow);
                            if (m.HasProperty("emissiveFactor")) m.SetColor("emissiveFactor", glow * 1.15f);
                            if (m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", glow * 1.15f); }
                        }
                        else if (isLantern)
                        {
                            // Wrought-iron streetlamp post
                            ApplyPbr(m, metalTex, metalNrm, new Vector2(2f, 2f), new Color(0.20f, 0.20f, 0.24f), 0.48f, 1.1f);
                            if (m.HasProperty("metallicFactor")) m.SetFloat("metallicFactor", 0.65f);
                        }
                        else if (mn.Contains("wood"))
                        {
                            ApplyPbr(m, barkTex, barkNrm, new Vector2(2f, 2f), new Color(0.34f, 0.26f, 0.21f), 0.90f, 1.15f);
                        }
                        else if (mn.Contains("cloth"))
                        {
                            ApplyPbr(m, clothTex, clothNrm, new Vector2(2f, 2f), new Color(0.40f, 0.25f, 0.20f), 0.92f, 1.0f);
                        }
                        else if (mn.Contains("trim"))
                        {
                            ApplyPbr(m, metalTex, metalNrm, new Vector2(2f, 2f), new Color(0.36f, 0.33f, 0.30f), 0.52f, 1.1f);
                            if (m.HasProperty("metallicFactor")) m.SetFloat("metallicFactor", 0.58f);
                        }
                        else if (mn.Contains("roof"))
                        {
                            ApplyPbr(m, tileTex, tileNrm, new Vector2(2.8f, 2.8f), darkRoof, 0.74f, 1.25f);
                        }
                        else
                        {
                            ApplyPbr(m, rockTex, rockNrm, new Vector2(2.4f, 2.4f), gothicSlate, 0.88f, 1.25f);
                        }

                        matCache[key] = m;
                        mats[i] = m;
                        changed = true;
                    }
                    if (changed) r.sharedMaterials = mats;
                }
            }

            // 4. Desaturate stylized KayKit chests & clutter so they sit naturally in dark fantasy
            ToneStylizedGroup(loader.transform.Find("Chests"), new Color(0.58f, 0.52f, 0.46f, 1f), 0.78f, matCache, CloneMat);
            ToneStylizedGroup(loader.transform.Find("Clutter"), new Color(0.68f, 0.64f, 0.58f, 1f), 0.85f, matCache, CloneMat);

            // 5. Trees & Ground Foliage (readable olive/pine & warm basalt, never crushed pure black)
            ToneFoliageRoot(loader.transform.Find("Trees"), barkTex, barkNrm, mossTex, mossNrm, rockNrm, matCache, CloneMat);
            ToneFoliageRoot(loader.transform.Find("Foliage"), barkTex, barkNrm, mossTex, mossNrm, rockNrm, matCache, CloneMat);

            // 6. Warm village porch lights (rich amber pools against dark midnight stone; avoid duplicating on prebuilt scenes)
            var blds = loader.transform.Find("Buildings");
            if (blds != null)
            {
                int litCount = 0;
                foreach (Transform b in blds)
                {
                    if (litCount >= 4) break;
                    var existing = b.Find("BuildingWarmLight");
                    if (existing != null)
                    {
                        var el = existing.GetComponent<Light>();
                        if (el != null)
                        {
                            el.color = new Color(1f, 0.58f, 0.18f);
                            el.intensity = 5.4f;
                            el.range = 13f;
                        }
                        litCount++;
                        continue;
                    }
                    var lGo = new GameObject("BuildingWarmLight");
                    lGo.transform.SetParent(b, false);
                    lGo.transform.localPosition = new Vector3(0f, 2.6f, 3.4f);
                    var l = lGo.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = new Color(1f, 0.58f, 0.18f);
                    l.intensity = 5.4f;
                    l.range = 13f;
                    l.shadows = LightShadows.None;
                    litCount++;
                }
            }
        }

        // Building palette: Level 1 keeps the dark gothic slate; Levels 2-14 take their colours from the biome
        // (sandstone in the desert, frosted stone in the snow, ember-red in the volcano...) so no gate looks like Janus at night.
        private struct BuildingPalette { public Color roof, stone, wood, plaster, other; }
        private static BuildingPalette _pal;

        private static BuildingPalette BuildPalette(Eternius.Data.LevelData level)
        {
            var p = new BuildingPalette
            {
                roof = new Color(0.24f, 0.25f, 0.30f, 1f),
                stone = new Color(0.42f, 0.40f, 0.45f, 1f),
                wood = new Color(0.32f, 0.24f, 0.19f, 1f),
                plaster = new Color(0.48f, 0.44f, 0.39f, 1f),
                other = new Color(0.55f, 0.52f, 0.50f, 1f)
            };
            if (level == null || level.levelNumber <= 1 || level.biome == null) return p;
            var b = level.biome;
            Color high = Eternius.Data.EterniusCoords.ParseHex(b.high, new Color(0.7f, 0.65f, 0.55f));
            Color low = Eternius.Data.EterniusCoords.ParseHex(b.low, new Color(0.4f, 0.35f, 0.3f));
            Color path = Eternius.Data.EterniusCoords.ParseHex(b.path, Color.Lerp(high, low, 0.5f));
            Color grey = new Color(0.5f, 0.5f, 0.5f, 1f);
            Color Lift(Color c, float minLum)
            {
                float lum = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                if (lum < minLum && lum > 0.001f) c *= minLum / lum;
                c.a = 1f;
                return c;
            }
            p.roof = Lift(Color.Lerp(low, grey, 0.35f) * 0.85f, 0.26f);
            p.stone = Lift(Color.Lerp(path, grey, 0.25f), 0.42f);
            p.plaster = Lift(Color.Lerp(high, grey, 0.20f), 0.55f);
            p.wood = Lift(Color.Lerp(new Color(0.36f, 0.26f, 0.18f), low, 0.30f), 0.24f);
            p.other = Lift(Color.Lerp(high, grey, 0.35f), 0.50f);
            return p;
        }

        private static void EnrichVillageGroup(
            Transform root,
            Texture2D rockTex, Texture2D rockNrm,
            Texture2D tileTex, Texture2D tileNrm,
            Texture2D barkTex, Texture2D barkNrm,
            Dictionary<string, Material> cache,
            System.Func<Material, Material> cloneMat)
        {
            if (root == null) return;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var orig = mats[i];
                    if (orig == null) continue;
                    string mn = (orig.name ?? "").ToLowerInvariant();
                    string key = "vil_" + mn + "_" + orig.GetHashCode();
                    if (cache.TryGetValue(key, out var cached))
                    {
                        mats[i] = cached;
                        changed = true;
                        continue;
                    }

                    var m = cloneMat(orig);
                    if (mn.Contains("roof"))
                    {
                        // Kill bright red/lime cartoon shingles -> damp dark gothic slate
                        ApplyPbr(m, tileTex, tileNrm, new Vector2(3.5f, 3.5f), _pal.roof, 0.68f, 1.35f);
                    }
                    else if (mn.Contains("stone"))
                    {
                        // Replace cartoon outlined pebbles -> weathered dark basalt stonework
                        ApplyPbr(m, rockTex, rockNrm, new Vector2(2.8f, 2.8f), _pal.stone, 0.88f, 1.30f);
                    }
                    else if (mn.Contains("wood"))
                    {
                        ApplyPbr(m, barkTex, barkNrm, new Vector2(2.2f, 2.2f), _pal.wood, 0.92f, 1.15f);
                    }
                    else if (mn.Contains("plaster"))
                    {
                        SetColor(m, _pal.plaster);
                        ApplyNormalOnly(m, rockNrm, new Vector2(3f, 3f), 0.45f);
                        if (m.HasProperty("roughnessFactor")) m.SetFloat("roughnessFactor", 0.94f);
                    }
                    else if (mn.Contains("glass"))
                    {
                        // Replace flat untextured white windows -> warm candlelit stained glass
                        Color glassCol = new Color(0.28f, 0.16f, 0.08f, 1f);
                        Color warmGlow = new Color(0.86f, 0.46f, 0.14f, 1f);
                        SetColor(m, glassCol);
                        if (m.HasProperty("roughnessFactor")) m.SetFloat("roughnessFactor", 0.16f);
                        if (m.HasProperty("emissiveFactor")) m.SetColor("emissiveFactor", warmGlow * 0.95f);
                        if (m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", warmGlow * 0.95f); }
                    }
                    else
                    {
                        SetColor(m, _pal.other);
                    }

                    cache[key] = m;
                    mats[i] = m;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        private static void ToneStylizedGroup(Transform root, Color tint, float rough, Dictionary<string, Material> cache, System.Func<Material, Material> cloneMat)
        {
            if (root == null) return;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var orig = mats[i];
                    if (orig == null) continue;
                    string key = "sty_" + orig.GetHashCode() + "_" + tint.GetHashCode();
                    if (cache.TryGetValue(key, out var cached))
                    {
                        mats[i] = cached;
                        changed = true;
                        continue;
                    }
                    var m = cloneMat(orig);
                    Color baseCol = m.HasProperty("baseColorFactor") ? m.GetColor("baseColorFactor") : m.color;
                    SetColor(m, baseCol * tint);
                    if (m.HasProperty("roughnessFactor")) m.SetFloat("roughnessFactor", rough);
                    cache[key] = m;
                    mats[i] = m;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        private static void ToneFoliageRoot(
            Transform root,
            Texture2D barkTex, Texture2D barkNrm,
            Texture2D mossTex, Texture2D mossNrm,
            Texture2D rockNrm,
            Dictionary<string, Material> cache,
            System.Func<Material, Material> cloneMat)
        {
            if (root == null) return;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var orig = mats[i];
                    if (orig == null) continue;
                    string mn = (orig.name ?? "").ToLowerInvariant();
                    string key = "fol_" + mn + "_" + orig.GetHashCode();
                    if (cache.TryGetValue(key, out var cached))
                    {
                        mats[i] = cached;
                        changed = true;
                        continue;
                    }

                    var m = cloneMat(orig);
                    if (HasTexture(orig))
                    {
                        bool isLeaf = mn.Contains("leaf") || mn.Contains("leaves") || mn.Contains("grass") || mn.Contains("bush") || mn.Contains("fern");
                        bool isRock = mn.Contains("rock") || mn.Contains("pebble") || mn.Contains("path");
                        if (isLeaf)
                        {
                            // Keep readable muted olive/pine (avoid crushing to #050608 silhouette black)
                            SetColor(m, new Color(0.68f, 0.70f, 0.54f, 1f));
                            if (m.HasProperty("roughnessFactor")) m.SetFloat("roughnessFactor", 0.86f);
                        }
                        else if (isRock)
                        {
                            SetColor(m, new Color(0.58f, 0.56f, 0.54f, 1f));
                            ApplyNormalOnly(m, rockNrm, new Vector2(2f, 2f), 0.9f);
                            if (m.HasProperty("roughnessFactor")) m.SetFloat("roughnessFactor", 0.88f);
                        }
                        else if (mn.Contains("bark"))
                        {
                            SetColor(m, new Color(0.62f, 0.56f, 0.50f, 1f));
                            if (m.HasProperty("roughnessFactor")) m.SetFloat("roughnessFactor", 0.92f);
                        }
                    }
                    else
                    {
                        Color c = orig.HasProperty("baseColorFactor") ? orig.GetColor("baseColorFactor") : orig.color;
                        bool isLeaf = mn.Contains("leaf") || mn.Contains("moss") || (c.g > c.r * 1.05f && c.g > c.b);
                        if (isLeaf) ApplyPbr(m, mossTex, mossNrm, new Vector2(3f, 3f), new Color(0.42f, 0.48f, 0.34f), 0.90f, 1.0f);
                        else ApplyPbr(m, barkTex, barkNrm, new Vector2(2f, 3f), new Color(0.40f, 0.33f, 0.27f), 0.94f, 1.2f);
                    }
                    cache[key] = m;
                    mats[i] = m;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        private static bool HasTexture(Material m)
        {
            if (m.HasProperty("baseColorTexture") && m.GetTexture("baseColorTexture") != null) return true;
            if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null) return true;
            if (m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null) return true;
            return false;
        }

        private static void SetColor(Material m, Color c)
        {
            m.color = c;
            if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", c);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        }

        private static void ApplyNormalOnly(Material m, Texture2D normal, Vector2 tiling, float normalScale)
        {
            if (normal == null) return;
            if (m.HasProperty("normalTexture"))
            {
                m.SetTexture("normalTexture", normal);
                if (m.HasProperty("normalTexture_ST")) m.SetVector("normalTexture_ST", new Vector4(tiling.x, tiling.y, 0f, 0f));
                if (m.HasProperty("normalTexture_scale")) m.SetFloat("normalTexture_scale", normalScale);
            }
            if (m.HasProperty("_BumpMap"))
            {
                m.EnableKeyword("_NORMALMAP");
                m.SetTexture("_BumpMap", normal);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", normalScale);
            }
        }

        private static void ApplyPbr(Material m, Texture2D albedo, Texture2D normal, Vector2 tiling, Color tint, float rough, float normalScale)
        {
            SetColor(m, tint);
            if (albedo != null)
            {
                if (m.HasProperty("baseColorTexture"))
                {
                    m.SetTexture("baseColorTexture", albedo);
                    if (m.HasProperty("baseColorTexture_ST")) m.SetVector("baseColorTexture_ST", new Vector4(tiling.x, tiling.y, 0f, 0f));
                }
                if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", albedo); m.SetTextureScale("_BaseMap", tiling); }
                if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", albedo); m.SetTextureScale("_MainTex", tiling); }
            }
            ApplyNormalOnly(m, normal, tiling, normalScale);
            if (m.HasProperty("roughnessFactor")) m.SetFloat("roughnessFactor", rough);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 1f - rough);
        }
    }

    public class EterniusMaterialTracker : MonoBehaviour
    {
        private readonly List<Material> _owned = new List<Material>();

        public void Track(Material m)
        {
            if (m != null) _owned.Add(m);
        }

        public void DisposeAll()
        {
            for (int i = 0; i < _owned.Count; i++)
            {
                if (_owned[i] == null) continue;
                if (Application.isPlaying) Destroy(_owned[i]);
                else DestroyImmediate(_owned[i]);
            }
            _owned.Clear();
        }

        private void OnDestroy()
        {
            DisposeAll();
        }
    }
}
