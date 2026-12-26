using System.Collections.Generic;
using UnityEngine;

namespace Eternius.World
{
    /// <summary>The look of each of the 14 gate levels: its ground, rock, plants and light.</summary>
    public static class EterniusLevelThemes
    {
        public sealed class Theme
        {
            public string Name;
            public string Soft;            // which surface picture the open ground uses
            public Color Ground, Path, Verge, Rock, Leaf, Sun, Sky, Fog;
            public float SunPower = 2.4f, Haze = 0.006f, Exposure = 0.55f;
        }

        private static Color C(float r, float g, float b) => new Color(r, g, b, 1f);

        private static Theme T(string name, string soft, Color ground, Color path, Color verge, Color rock, Color leaf,
                               Color sun, Color sky, Color fog, float sunPower = 2.4f, float haze = 0.006f, float exposure = 0.55f) =>
            new Theme { Name = name, Soft = soft, Ground = ground, Path = path, Verge = verge, Rock = rock, Leaf = leaf,
                        Sun = sun, Sky = sky, Fog = fog, SunPower = sunPower, Haze = haze, Exposure = exposure };

        private static readonly Theme[] All =
        {
            // 1 green village
            T("Green village", "moss", C(.42f,.60f,.24f), C(.56f,.47f,.34f), C(.40f,.56f,.24f), C(.44f,.38f,.32f), C(1f,1f,1f),
              C(1f,.84f,.60f), C(.55f,.64f,.86f), C(.40f,.46f,.60f), 2.5f, .005f, .9f),
            // 2 drowned swamp
            T("Drowned swamp", "moss", C(.16f,.36f,.30f), C(.26f,.32f,.30f), C(.12f,.24f,.20f), C(.20f,.32f,.30f), C(.30f,.66f,.50f),
              C(.70f,1f,.88f), C(.34f,.66f,.60f), C(.12f,.36f,.32f), 1.9f, .012f),
            // 3 golden desert
            T("Golden desert", "sand", C(.86f,.72f,.48f), C(.70f,.56f,.36f), C(.74f,.60f,.38f), C(.78f,.56f,.32f), C(.80f,.62f,.24f),
              C(1f,.94f,.72f), C(.62f,.78f,.90f), C(.82f,.70f,.48f), 2.2f, .004f, .15f),
            // 4 basalt cavern with a red glow
            T("Lava cavern", "rock", C(.17f,.13f,.14f), C(.40f,.20f,.13f), C(.14f,.09f,.10f), C(.20f,.14f,.16f), C(.36f,.14f,.18f),
              C(1f,.50f,.24f), C(.44f,.24f,.52f), C(.24f,.07f,.05f), 2.2f, .010f, .7f),
            // 5 moonlit archive
            T("Moonlit archive", "tile", C(.30f,.27f,.46f), C(.44f,.40f,.60f), C(.20f,.18f,.34f), C(.30f,.26f,.46f), C(.40f,.34f,.80f),
              C(.66f,.70f,1f), C(.40f,.36f,.70f), C(.14f,.11f,.30f), 2.0f, .009f, .75f),
            // 6 royal palace gardens
            T("Royal gardens", "moss", C(.46f,.56f,.22f), C(.82f,.60f,.32f), C(.62f,.30f,.16f), C(.66f,.34f,.22f), C(.95f,.62f,.16f),
              C(1f,.78f,.40f), C(.90f,.66f,.46f), C(.55f,.24f,.14f), 2.7f, .005f),
            // 7 frozen forge
            T("Snow", "snow", C(.68f,.74f,.88f), C(.44f,.40f,.40f), C(.56f,.64f,.82f), C(.62f,.68f,.82f), C(.92f,.98f,1.12f),
              C(1f,.90f,.78f), C(.66f,.78f,.98f), C(.66f,.74f,.90f), 1.7f, .008f, .05f),
            // 8 storm heights
            T("Storm", "rock", C(.22f,.30f,.40f), C(.32f,.40f,.52f), C(.17f,.22f,.30f), C(.24f,.34f,.46f), C(.28f,.44f,.62f),
              C(.62f,.82f,1f), C(.36f,.54f,.74f), C(.13f,.22f,.36f), 1.9f, .011f, .7f),
            // 9 prismatic highland
            T("Prism highland", "moss", C(.56f,.40f,.66f), C(.84f,.76f,.92f), C(.34f,.58f,.56f), C(.66f,.52f,.80f), C(.95f,.45f,.95f),
              C(1f,.92f,.90f), C(.86f,.74f,.98f), C(.58f,.40f,.70f), 2.4f, .006f),
            // 10 volcanic ash
            T("Volcanic ash", "rock", C(.24f,.21f,.21f), C(.52f,.18f,.08f), C(.14f,.11f,.11f), C(.16f,.11f,.11f), C(.20f,.14f,.13f),
              C(1f,.44f,.18f), C(.66f,.30f,.24f), C(.34f,.10f,.06f), 2.4f, .010f, .7f),
            // 11 misty moorland
            T("Misty moor", "moss", C(.26f,.42f,.34f), C(.50f,.50f,.48f), C(.24f,.34f,.30f), C(.42f,.48f,.50f), C(.40f,.62f,.56f),
              C(.86f,.90f,1f), C(.62f,.68f,.86f), C(.46f,.52f,.66f), 1.9f, .013f),
            // 12 red desert
            T("Red desert", "sand", C(.82f,.38f,.22f), C(.60f,.38f,.24f), C(.62f,.26f,.16f), C(.70f,.28f,.14f), C(.82f,.34f,.14f),
              C(1f,.72f,.42f), C(.84f,.58f,.46f), C(.64f,.30f,.16f), 2.2f, .006f, .2f),
            // 13 sunlit flats under a deep blue sky
            T("Sun temple", "sand", C(.82f,.76f,.58f), C(.96f,.78f,.40f), C(.46f,.54f,.62f), C(.50f,.60f,.74f), C(.72f,.82f,.60f),
              C(1f,.95f,.70f), C(.50f,.70f,1f), C(.24f,.40f,.72f), 2.2f, .005f, .15f),
            // 14 the last dark forest
            T("Dark forest", "moss", C(.24f,.22f,.20f), C(.34f,.24f,.26f), C(.20f,.12f,.20f), C(.24f,.16f,.24f), C(.55f,.08f,.20f),
              C(.95f,.62f,.82f), C(.54f,.36f,.56f), C(.20f,.06f,.12f), 2.0f, .012f, .75f),
        };

        public static Theme For(int level) => All[Mathf.Clamp(level - 1, 0, All.Length - 1)];

        private static readonly Dictionary<Texture, Texture2D> Greys = new Dictionary<Texture, Texture2D>();

        // A black-and-white copy of a picture, keeping its cut-out shape. Made once and kept.
        private static Texture2D Grey(Texture source)
        {
            if (Greys.TryGetValue(source, out var done) && done != null) return done;
            int w = Mathf.Min(source.width, 512), h = Mathf.Min(source.height, 512);
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(source, rt);
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var grey = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = source.name + "_Grey", wrapMode = source.wrapMode };
            grey.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            var px = grey.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                byte v = (byte)Mathf.Min(255, px[i].r * 0.3f + px[i].g * 0.59f + px[i].b * 0.11f);
                px[i] = new Color32(v, v, v, px[i].a);
            }
            grey.SetPixels32(px);
            grey.Apply(true);
            Greys[source] = grey;
            return grey;
        }

        /// <summary>Colours the plants and rocks under the given objects, sharing one material per look.</summary>
        public static void Paint(Theme theme, List<Object> owned, params Transform[] roots)
        {
            var made = new Dictionary<Material, Material>();
            foreach (var root in roots)
            {
                if (root == null) continue;
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var mats = r.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var m = mats[i];
                        if (m == null || !m.HasProperty("baseColorFactor")) continue;
                        string name = m.name.ToLowerInvariant();
                        bool plant = name.Contains("leaf") || name.Contains("leaves") || name.Contains("grass") || name.Contains("fern") || name.Contains("plant");
                        plant |= name.Contains("flower") && theme.Soft != "moss";
                        bool stone = name.Contains("rock") || name.Contains("boulder") || name.Contains("pebble");
                        if (!plant && !stone) continue;
                        if (!made.TryGetValue(m, out var copy))
                        {
                            copy = new Material(m);
                            Color c = m.GetColor("baseColorFactor");
                            // stones take the rock's hue without getting as dark as the cliff
                            Color tint = plant ? theme.Leaf : Color.Lerp(Color.white, theme.Rock * 1.9f, 0.8f);
                            // a leaf picture keeps its own green or red, so strip it to grey before recolouring
                            if (plant && theme.Leaf != Color.white && m.HasProperty("baseColorTexture"))
                            {
                                var picture = m.GetTexture("baseColorTexture");
                                if (picture != null)
                                {
                                    copy.SetTexture("baseColorTexture", Grey(picture));
                                    tint *= 1.9f; // grey leaves are darker than the colour asked for
                                }
                            }
                            copy.SetColor("baseColorFactor", new Color(c.r * tint.r, c.g * tint.g, c.b * tint.b, c.a));
                            made[m] = copy;
                            owned.Add(copy);
                        }
                        mats[i] = copy;
                        changed = true;
                    }
                    if (changed) r.sharedMaterials = mats;
                }
            }
        }
    }
}
