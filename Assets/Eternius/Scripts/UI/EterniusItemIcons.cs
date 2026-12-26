using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Eternius.UI
{
    /// <summary>Framed thumbnails for shop items and gear, drawn from the shape each item carries in its data.</summary>
    public static class EterniusItemIcons
    {
        private const int Size = 128;
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public const string HealthPotion = "M38 6h24v10h-4v18c18 6 30 20 30 36 0 16-16 26-38 26S12 86 12 70c0-16 12-30 30-36V16h-4z";
        public const string ManaPotion = "M40 6h20v10h-3v22l27 44c4 8-2 14-10 14H26c-8 0-14-6-10-14l27-44V16h-3z";

        public static Sprite Get(string id, string path, string rarity)
        {
            string key = id + "|" + rarity;
            if (Cache.TryGetValue(key, out var found) && found != null) return found;
            var picture = Resources.Load<Texture2D>("ItemIcons/" + id); // a picture of the thing itself, where there is one
            if (picture != null)
                return Cache[key] = Sprite.Create(picture, new Rect(0, 0, picture.width, picture.height), new Vector2(0.5f, 0.5f));
            var sprite = Draw(string.IsNullOrEmpty(path) ? "M50 10L90 50L50 90L10 50z" : path, Frame(rarity), Metal(id));
            Cache[key] = sprite;
            return sprite;
        }

        private static Color Frame(string rarity) => rarity switch
        {
            "Rare" => new Color(0.24f, 0.52f, 0.95f),
            "Epic" => new Color(0.66f, 0.30f, 0.92f),
            "Legendary" => new Color(0.98f, 0.68f, 0.14f),
            _ => new Color(0.55f, 0.58f, 0.64f)
        };

        private static Color Metal(string id) => id switch
        {
            "potion_health" or "heart" or "heartg" or "leech" => new Color(0.96f, 0.26f, 0.32f),
            "potion_mana" or "mind" or "needles" => new Color(0.30f, 0.66f, 1f),
            "ember" or "ring" => new Color(1f, 0.50f, 0.14f),
            "spear" or "fork" or "eternal" or "crown" or "wings" => new Color(1f, 0.82f, 0.34f),
            "fang" => new Color(0.55f, 0.88f, 0.45f),
            "robe" or "circlet" => new Color(0.76f, 0.56f, 1f),
            "boots" => new Color(0.55f, 0.90f, 0.80f),
            _ => new Color(0.80f, 0.84f, 0.92f)
        };

        private static Sprite Draw(string path, Color frame, Color metal)
        {
            var lines = Parse(path, out var closed);
            bool anyClosed = closed.Contains(true);
            const float scale = 0.0066f; // the shape sits inside the frame with a margin
            for (int l = 0; l < lines.Count; l++)
                for (int i = 0; i < lines[l].Count; i++)
                {
                    var p = lines[l][i];
                    lines[l][i] = new Vector2(0.17f + p.x * scale, 0.83f - p.y * scale);
                }

            var pixels = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    var p = new Vector2((x + 0.5f) / Size, (y + 0.5f) / Size);

                    // rounded tile
                    Vector2 q = new Vector2(Mathf.Abs(p.x - 0.5f), Mathf.Abs(p.y - 0.5f)) - new Vector2(0.36f, 0.36f);
                    float tile = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - 0.13f;
                    float alpha = Mathf.Clamp01(0.5f - tile * Size);
                    if (alpha <= 0f) { pixels[y * Size + x] = Color.clear; continue; }

                    float fromMiddle = Vector2.Distance(p, new Vector2(0.5f, 0.56f));
                    Color c = Color.Lerp(frame * 0.55f, new Color(0.05f, 0.03f, 0.09f), Mathf.Clamp01(fromMiddle * 1.7f));
                    if (tile > -0.06f) c = Color.Lerp(frame * 0.6f, Color.Lerp(frame, Color.white, 0.35f), p.y);
                    if (tile > -0.072f && tile <= -0.06f) c = new Color(0.03f, 0.02f, 0.05f);

                    // signed distance to the emblem: below zero is inside it
                    float near = 9f;
                    bool inside = false;
                    for (int l = 0; l < lines.Count; l++)
                    {
                        var line = lines[l];
                        int last = closed[l] ? line.Count : line.Count - 1;
                        for (int i = 0; i < last; i++)
                        {
                            Vector2 a = line[i], b = line[(i + 1) % line.Count], ab = b - a;
                            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-8f, ab.sqrMagnitude));
                            near = Mathf.Min(near, (p - a - ab * t).magnitude);
                            if (closed[l] && (a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
                        }
                    }
                    float shape = near - (anyClosed ? 0.008f : 0.03f);
                    foreach (var shut in closed) if (!shut && anyClosed) { shape = Mathf.Min(shape, OpenDistance(p, lines, closed) - 0.026f); break; }
                    if (inside) shape = -Mathf.Max(near, 0.001f);

                    c = Color.Lerp(c, metal, Mathf.Clamp01(1f - shape / 0.13f) * 0.35f); // glow
                    c = Color.Lerp(c, new Color(0.04f, 0.02f, 0.06f), Mathf.Clamp01((0.026f - shape) * Size));
                    if (shape < 0.5f / Size)
                    {
                        float shine = Mathf.Clamp01((p.y - 0.2f) / 0.62f);
                        Color body = Color.Lerp(metal * 0.55f, Color.Lerp(metal, Color.white, 0.45f), shine);
                        body = Color.Lerp(body, Color.white, Mathf.Clamp01(1f - Mathf.Abs(p.x + p.y - 1.12f) / 0.05f) * 0.45f); // glint
                        body = Color.Lerp(metal * 0.4f, body, Mathf.Clamp01(-shape / 0.022f)); // bevelled edge
                        c = Color.Lerp(c, body, Mathf.Clamp01(0.5f - shape * Size));
                    }
                    c.a = alpha;
                    pixels[y * Size + x] = c;
                }

            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static float OpenDistance(Vector2 p, List<List<Vector2>> lines, List<bool> closed)
        {
            float near = 9f;
            for (int l = 0; l < lines.Count; l++)
            {
                if (closed[l]) continue;
                for (int i = 0; i + 1 < lines[l].Count; i++)
                {
                    Vector2 a = lines[l][i], ab = lines[l][i + 1] - a;
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-8f, ab.sqrMagnitude));
                    near = Mathf.Min(near, (p - a - ab * t).magnitude);
                }
            }
            return near;
        }

        // Reads the path commands the item data uses: M L H V C S Q A Z, absolute or relative.
        private static List<List<Vector2>> Parse(string d, out List<bool> closed)
        {
            var lines = new List<List<Vector2>>();
            var shut = new List<bool>();
            int at = 0;
            char command = 'M';
            Vector2 pen = Vector2.zero, start = Vector2.zero, lastControl = Vector2.zero;
            List<Vector2> line = null;

            void Skip() { while (at < d.Length && (d[at] == ' ' || d[at] == ',')) at++; }
            float Number()
            {
                Skip();
                int from = at;
                if (at < d.Length && (d[at] == '-' || d[at] == '+')) at++;
                bool dot = false;
                while (at < d.Length && (char.IsDigit(d[at]) || (d[at] == '.' && !dot))) { dot |= d[at] == '.'; at++; }
                return at > from ? float.Parse(d.Substring(from, at - from), CultureInfo.InvariantCulture) : 0f;
            }
            bool Flag() { Skip(); return at < d.Length && d[at++] == '1'; }
            Vector2 Point(bool relative) { float x = Number(), y = Number(); return relative ? pen + new Vector2(x, y) : new Vector2(x, y); }
            void Open() { line = new List<Vector2> { pen }; lines.Add(line); shut.Add(false); }
            void To(Vector2 p) { if (line == null) Open(); line.Add(p); pen = p; }
            void Cubic(Vector2 c1, Vector2 c2, Vector2 end)
            {
                Vector2 from = pen;
                for (int i = 1; i <= 10; i++)
                {
                    float t = i / 10f, u = 1f - t;
                    To(u * u * u * from + 3f * u * u * t * c1 + 3f * u * t * t * c2 + t * t * t * end);
                }
                lastControl = c2;
            }

            while (true)
            {
                Skip();
                if (at >= d.Length) break;
                int before = at;
                if (char.IsLetter(d[at])) command = d[at++];
                bool rel = char.IsLower(command);
                char kind = char.ToUpperInvariant(command);
                switch (kind)
                {
                    case 'M':
                        pen = start = Point(rel);
                        Open();
                        command = rel ? 'l' : 'L';
                        break;
                    case 'L': To(Point(rel)); break;
                    case 'H': { float x = Number(); To(new Vector2(rel ? pen.x + x : x, pen.y)); break; }
                    case 'V': { float y = Number(); To(new Vector2(pen.x, rel ? pen.y + y : y)); break; }
                    case 'C': { var a = Point(rel); var b = Point(rel); Cubic(a, b, Point(rel)); break; }
                    case 'S': { var a = pen * 2f - lastControl; var b = Point(rel); Cubic(a, b, Point(rel)); break; }
                    case 'Q':
                    {
                        var q = Point(rel);
                        var end = Point(rel);
                        Cubic(pen + (q - pen) * (2f / 3f), end + (q - end) * (2f / 3f), end);
                        break;
                    }
                    case 'A':
                    {
                        float rx = Number(), ry = Number();
                        Number(); // the data never rotates its arcs
                        bool large = Flag(), sweep = Flag();
                        Arc(rx, ry, large, sweep, Point(rel));
                        break;
                    }
                    case 'Z':
                        if (line != null) { shut[shut.Count - 1] = true; pen = start; line = null; }
                        break;
                }
                if (at == before) at++; // never stick on an unknown mark
            }

            void Arc(float rx, float ry, bool large, bool sweep, Vector2 end)
            {
                Vector2 from = pen;
                rx = Mathf.Abs(rx); ry = Mathf.Abs(ry);
                if (rx < 0.01f || ry < 0.01f || (end - from).sqrMagnitude < 0.0001f) { To(end); return; }
                Vector2 half = (from - end) * 0.5f;
                float grow = half.x * half.x / (rx * rx) + half.y * half.y / (ry * ry);
                if (grow > 1f) { rx *= Mathf.Sqrt(grow); ry *= Mathf.Sqrt(grow); }
                float under = rx * rx * half.y * half.y + ry * ry * half.x * half.x;
                float k = Mathf.Sqrt(Mathf.Max(0f, (rx * rx * ry * ry - under) / under)) * (large == sweep ? -1f : 1f);
                var c = new Vector2(k * rx * half.y / ry, -k * ry * half.x / rx);
                var centre = c + (from + end) * 0.5f;
                float a0 = Mathf.Atan2((half.y - c.y) / ry, (half.x - c.x) / rx);
                float a1 = Mathf.Atan2((-half.y - c.y) / ry, (-half.x - c.x) / rx);
                float turn = a1 - a0;
                if (sweep && turn < 0f) turn += Mathf.PI * 2f;
                if (!sweep && turn > 0f) turn -= Mathf.PI * 2f;
                for (int i = 1; i <= 18; i++)
                {
                    float a = a0 + turn * i / 18f;
                    To(centre + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry));
                }
            }

            closed = shut;
            return lines;
        }
    }
}
