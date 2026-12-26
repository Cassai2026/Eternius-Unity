using UnityEngine;

namespace Eternius.Gameplay
{
    /// <summary>
    /// Supplies the fantasy ability bar art: gilded ability medallions, coiled dragon endcaps,
    /// and the ornate bar plinth loaded from Resources/UI with a procedural medallion fallback.
    /// </summary>
    public static class EterniusAbilityArt
    {
        private const int Size = 128;

        private static readonly Sprite[] _medallions = new Sprite[7];
        private static Sprite _dragonEndcap;
        private static Sprite _barPlinth;

        // 0 attack, 1 wave, 2 veil, 3 vortex, 4 form, 5 dash
        private static readonly Color[] Jewels =
        {
            new Color(.55f, .12f, .10f), new Color(.34f, .12f, .55f), new Color(.08f, .30f, .52f),
            new Color(.30f, .06f, .34f), new Color(.60f, .40f, .06f), new Color(.08f, .40f, .28f), new Color(.70f, .52f, .10f),
        };

        public static Sprite DragonEndcap()
        {
            if (_dragonEndcap == null)
                _dragonEndcap = LoadResourceSprite("UI/ability_dragon_left");
            return _dragonEndcap;
        }

        public static Sprite BarPlinth()
        {
            if (_barPlinth == null)
                _barPlinth = LoadResourceSprite("UI/ability_bar_plinth");
            return _barPlinth;
        }

        public static Sprite Medallion(int slot)
        {
            int idx = Mathf.Clamp(slot, 0, 6);
            if (_medallions[idx] != null) return _medallions[idx];

            var loaded = LoadResourceSprite($"UI/ability_medallion_{idx}");
            _medallions[idx] = loaded != null ? loaded : BuildProceduralMedallion(idx);
            return _medallions[idx];
        }

        private static readonly System.Collections.Generic.Dictionary<string, Sprite> _icons = new();

        /// <summary>The picture for one ability: its own if it has one, or else the one for its kind.</summary>
        public static Sprite Icon(string name, string kind)
        {
            string key = (name ?? "").ToLowerInvariant().Replace(' ', '_') + "|" + kind;
            if (_icons.TryGetValue(key, out var icon) && icon != null) return icon;
            icon = LoadResourceSprite("UI/ability_" + key.Substring(0, key.IndexOf('|'))) ?? LoadResourceSprite("UI/ability_kind_" + kind);
            if (icon == null) icon = Medallion(kind == "shield" ? 2 : kind == "vortex" ? 3 : 1);
            return _icons[key] = icon;
        }

        private static Sprite LoadResourceSprite(string resourcePath)
        {
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null) return null;
            return Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite BuildProceduralMedallion(int slot)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float u = (x + .5f) / Size * 2f - 1f, v = (y + .5f) / Size * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    var c = Color.clear;
                    if (r < .99f)
                    {
                        if (r > .80f)
                        {
                            float light = .55f + .45f * (v / Mathf.Max(r, .001f)) + .15f * Mathf.Sin(Mathf.Atan2(v, u) * 16f);
                            c = Color.Lerp(new Color(.32f, .20f, .06f), new Color(1f, .86f, .46f), Mathf.Clamp01(light));
                            if (r > .95f || r < .84f) c *= .45f;
                        }
                        else
                        {
                            float glow = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + (v - .25f) * (v - .25f)));
                            c = Color.Lerp(Jewels[slot] * .35f, Jewels[slot] * 1.5f, glow);
                            float s = Symbol(slot, u / .62f, v / .62f);
                            c = Color.Lerp(c, new Color(1f, .95f, .78f), s);
                        }
                        c.a = Mathf.Clamp01((.99f - r) * 40f);
                    }
                    px[y * Size + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(.5f, .5f));
        }

        private static float Segment(Vector2 p, Vector2 a, Vector2 b, float width)
        {
            float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude);
            return Mathf.Clamp01((width - Vector2.Distance(p, a + (b - a) * t)) * 30f);
        }

        private static float Symbol(int slot, float u, float v)
        {
            var p = new Vector2(u, v);
            float r = p.magnitude, a = Mathf.Atan2(v, u), s = 0f;
            switch (slot)
            {
                case 0: // sword
                    s = Mathf.Max(Segment(p, new Vector2(-.45f, -.45f), new Vector2(.6f, .6f), .13f), Segment(p, new Vector2(-.55f, -.05f), new Vector2(-.05f, -.55f), .09f));
                    return Mathf.Max(s, Segment(p, new Vector2(-.45f, -.45f), new Vector2(-.7f, -.7f), .08f));
                case 1: // three spreading waves
                    for (int i = 0; i < 3; i++)
                    {
                        var q = p - new Vector2(0f, -.65f);
                        if (Mathf.Abs(Mathf.Atan2(q.x, q.y)) < .95f) s = Mathf.Max(s, Mathf.Clamp01((.085f - Mathf.Abs(q.magnitude - (.45f + i * .38f))) * 30f));
                    }
                    return s;
                case 2: // shield
                    var top = new Vector2(0f, .72f); var l = new Vector2(-.6f, .48f); var rr = new Vector2(.6f, .48f); var bot = new Vector2(0f, -.75f);
                    s = Mathf.Max(Segment(p, l, top, .1f), Segment(p, top, rr, .1f));
                    s = Mathf.Max(s, Mathf.Max(Segment(p, l, new Vector2(-.48f, -.25f), .1f), Segment(p, rr, new Vector2(.48f, -.25f), .1f)));
                    s = Mathf.Max(s, Mathf.Max(Segment(p, new Vector2(-.48f, -.25f), bot, .1f), Segment(p, new Vector2(.48f, -.25f), bot, .1f)));
                    return Mathf.Max(s, Segment(p, new Vector2(0f, .35f), new Vector2(0f, -.3f), .1f));
                case 3: // vortex
                    if (r > .8f) return 0f;
                    return Mathf.Clamp01((Mathf.Sin(a * 3f + r * 11f) - .35f) * 3f) * Mathf.Clamp01((.8f - r) * 6f);
                case 4: // wings
                    for (int side = -1; side <= 1; side += 2)
                        for (int i = 0; i < 4; i++)
                            s = Mathf.Max(s, Segment(p, new Vector2(side * .1f, -.35f + i * .06f), new Vector2(side * (.85f - i * .08f), .65f - i * .3f), .075f));
                    return s;
                case 6: // lightning bolt
                    s = Mathf.Max(Segment(p, new Vector2(.2f, .75f), new Vector2(-.3f, 0f), .12f), Segment(p, new Vector2(-.3f, 0f), new Vector2(.25f, .05f), .12f));
                    return Mathf.Max(s, Segment(p, new Vector2(.25f, .05f), new Vector2(-.2f, -.75f), .12f));
                default: // double chevron
                    for (int i = 0; i < 2; i++)
                    {
                        float x = -.45f + i * .55f;
                        s = Mathf.Max(s, Mathf.Max(Segment(p, new Vector2(x, .5f), new Vector2(x + .45f, 0f), .12f), Segment(p, new Vector2(x, -.5f), new Vector2(x + .45f, 0f), .12f)));
                    }
                    return s;
            }
        }
    }
}
