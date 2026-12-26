using System.Collections.Generic;
using Eternius.Data;
using Eternius.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace Eternius.World
{
    /// <summary>
    /// A level made of rock terraces, stairs and a bridge standing in a lake of lava, climbing to a
    /// crater at the top with a volcano behind. The walkable shapes come from the level's data.
    /// </summary>
    public class EterniusSummit : MonoBehaviour
    {
        private const float WallHeight = 4f;

        private readonly List<SummitShape> _shapes = new List<SummitShape>();
        private readonly List<Object> _owned = new List<Object>();
        private readonly EterniusBoxes _steps = new EterniusBoxes(), _stones = new EterniusBoxes(), _iron = new EterniusBoxes();
        private System.Random _random;
        private Core.EterniusAssetCatalog _catalog;
        private Material _lava, _fall;
        private float _lavaY;

        public static void Build(EterniusLevelLoader loader, LevelData data)
        {
            if (data?.summit?.shapes == null) return;
            var root = new GameObject("Summit");
            root.transform.SetParent(loader.transform, false);
            root.AddComponent<EterniusSummit>().Make(data, loader.catalog);
        }

        private float R(float a, float b) => a + (float)_random.NextDouble() * (b - a);

        private void Make(LevelData data, Core.EterniusAssetCatalog catalog)
        {
            _random = new System.Random(15);
            _catalog = catalog;
            _lavaY = data.summit.lavaY;
            _shapes.AddRange(data.summit.shapes);

            var rock = Surface("rock", new Color(0.55f, 0.43f, 0.42f));
            var floor = Surface("rock", new Color(0.55f, 0.47f, 0.48f));
            var plank = Surface("bark", new Color(0.55f, 0.36f, 0.26f));
            var stair = Surface("rock", new Color(0.74f, 0.64f, 0.6f));
            var black = Surface(null, new Color(0.05f, 0.035f, 0.05f), 0.55f);

            foreach (var shape in _shapes) Terrace(shape, floor, rock, plank);
            foreach (var shape in _shapes) Rim(shape);
            _steps.Attach(transform, "Steps", stair);
            _stones.Attach(transform, "Parapets", rock);
            _iron.Attach(transform, "Ironwork", black);

            Lava();
            Volcano(rock);
            Peaks(rock);
            Spires(black);
            Statues();
            Braziers(black);
        }

        // ---------------------------------------------------------------- ground

        private static Vector3 V(float[] p) => new Vector3(p[0], p[1], p[2]);

        private void Terrace(SummitShape shape, Material floor, Material rock, Material plank)
        {
            var top = new List<Vector3>();
            foreach (var p in shape.pts) top.Add(V(p));
            Vector3 middle = Vector3.zero;
            foreach (var p in top) middle += p;
            middle /= top.Count;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            void Tri(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, Vector3 outwards)
            {
                int n = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                uvs.Add(ua); uvs.Add(ub); uvs.Add(uc);
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), outwards) >= 0f) { tris.Add(n); tris.Add(n + 1); tris.Add(n + 2); }
                else { tris.Add(n); tris.Add(n + 2); tris.Add(n + 1); }
            }
            Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z) / 7f;

            for (int i = 0; i < top.Count; i++)
            {
                Vector3 a = top[i], b = top[(i + 1) % top.Count];
                Tri(middle, a, b, Flat(middle), Flat(a), Flat(b), Vector3.up);
            }
            var walk = Solid(shape.name, verts, uvs, tris, shape.kind == "bridge" ? plank : floor, true);
            walk.layer = gameObject.layer;

            if (shape.kind == "bridge") { Bridge(top, middle); return; }

            // the rock it stands on: two ragged rings going down into the lava
            verts = new List<Vector3>();
            uvs = new List<Vector2>();
            tris = new List<int>();
            var rim = new List<Vector3>();
            for (int i = 0; i < top.Count; i++)
            {
                Vector3 a = top[i], b = top[(i + 1) % top.Count];
                int cuts = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(a, b) / 4f));
                for (int c = 0; c < cuts; c++) rim.Add(Vector3.Lerp(a, b, c / (float)cuts));
            }
            float bottom = _lavaY - 3f;
            const int rings = 4;
            var grid = new Vector3[rings + 1, rim.Count];
            for (int r = 0; r <= rings; r++)
                for (int i = 0; i < rim.Count; i++)
                {
                    var p = rim[i];
                    var away = new Vector3(p.x - middle.x, 0f, p.z - middle.z).normalized;
                    float t = r / (float)rings;
                    var q = p + away * (r == 0 ? 0f : R(-0.4f, 1.6f) + t * 2.5f);
                    q.y = Mathf.Lerp(p.y - 0.02f, bottom, t) + (r > 0 && r < rings ? R(-1.2f, 1.2f) : 0f);
                    grid[r, i] = q;
                }
            float run = 0f;
            for (int i = 0; i < rim.Count; i++)
            {
                int j = (i + 1) % rim.Count;
                float next = run + Vector3.Distance(rim[i], rim[j]);
                var outwards = (rim[i] + rim[j]) * 0.5f - middle;
                outwards.y = 0f;
                for (int r = 0; r < rings; r++)
                {
                    Vector3 a = grid[r, i], b = grid[r, j], c = grid[r + 1, j], d = grid[r + 1, i];
                    Tri(a, b, c, new Vector2(run, a.y) / 7f, new Vector2(next, b.y) / 7f, new Vector2(next, c.y) / 7f, outwards);
                    Tri(a, c, d, new Vector2(run, a.y) / 7f, new Vector2(next, c.y) / 7f, new Vector2(run, d.y) / 7f, outwards);
                }
                run = next;
            }
            Solid(shape.name + " rock", verts, uvs, tris, rock, false);

            if (shape.kind == "stair") Steps(top);
        }

        private GameObject Solid(string name, List<Vector3> verts, List<Vector2> uvs, List<int> tris, Material mat, bool collide)
        {
            var mesh = new Mesh { name = name };
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            _owned.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (collide) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        // stair corners arrive as far-left, far-right, near-right, near-left
        private void Steps(List<Vector3> top)
        {
            Vector3 far = (top[0] + top[1]) * 0.5f, near = (top[3] + top[2]) * 0.5f;
            float width = Vector3.Distance(top[0], top[1]);
            int n = Mathf.Max(6, Mathf.RoundToInt(Mathf.Abs(far.y - near.y) / 0.34f));
            var flat = far - near;
            flat.y = 0f;
            var turn = Quaternion.LookRotation(flat.normalized);
            float run = flat.magnitude / n, lift = Mathf.Abs(far.y - near.y) / n;
            for (int i = 0; i < n; i++)
            {
                var p = Vector3.Lerp(near, far, (i + 0.5f) / n);
                _steps.Box(p + Vector3.up * (lift * 0.5f - 0.32f), new Vector3(width, 0.64f, run + 0.03f), turn);
            }
        }

        private void Bridge(List<Vector3> top, Vector3 middle)
        {
            float x0 = top[0].x, x1 = top[1].x, z0 = top[0].z, z1 = top[2].z, y = middle.y;
            for (float x = x0 + 0.6f; x < x1; x += 1.2f)
                _iron.Box(new Vector3(x, y - 0.22f, middle.z), new Vector3(0.14f, 0.4f, z1 - z0 + 0.6f), Quaternion.identity);
            foreach (float z in new[] { z0, z1 })
            {
                for (float x = x0; x <= x1 + 0.1f; x += 4f)
                {
                    _iron.Box(new Vector3(x, y + 0.75f, z), new Vector3(0.45f, 1.9f, 0.45f), Quaternion.identity);
                    _iron.Box(new Vector3(x, y - 8f, z), new Vector3(0.3f, 15f, 0.3f), Quaternion.identity);
                }
                for (float x = x0; x < x1; x += 1f) // sagging chains
                {
                    float t = Mathf.Repeat(x - x0, 4f) / 4f, sag = 4f * t * (1f - t) * 0.45f;
                    _iron.Box(new Vector3(x + 0.5f, y + 1.45f - sag, z), new Vector3(1.05f, 0.11f, 0.11f), Quaternion.identity);
                }
            }
        }

        private bool Inside(float x, float z, SummitShape except)
        {
            foreach (var s in _shapes)
            {
                if (s == except) continue;
                bool inside = false;
                for (int i = 0, j = s.pts.Count - 1; i < s.pts.Count; j = i++)
                {
                    float xi = s.pts[i][0], zi = s.pts[i][2], xj = s.pts[j][0], zj = s.pts[j][2];
                    if ((zi > z) != (zj > z) && x < (xj - xi) * (z - zi) / (zj - zi) + xi) inside = !inside;
                }
                if (inside) return true;
            }
            return false;
        }

        // Every edge that does not lead to another piece gets an unseen wall and broken stonework.
        private void Rim(SummitShape shape)
        {
            Vector3 middle = Vector3.zero;
            foreach (var p in shape.pts) middle += V(p);
            middle /= shape.pts.Count;

            for (int i = 0; i < shape.pts.Count; i++)
            {
                Vector3 a = V(shape.pts[i]), b = V(shape.pts[(i + 1) % shape.pts.Count]);
                var along = b - a;
                var flat = new Vector3(along.x, 0f, along.z);
                if (flat.magnitude < 0.1f) continue;
                var outwards = Vector3.Cross(Vector3.up, flat.normalized);
                if (Vector3.Dot(outwards, (a + b) * 0.5f - middle) < 0f) outwards = -outwards;

                int pieces = Mathf.Max(1, Mathf.CeilToInt(flat.magnitude / 1.6f));
                for (int k = 0; k < pieces; k++)
                {
                    Vector3 p = Vector3.Lerp(a, b, (k + 0.5f) / pieces);
                    if (Inside(p.x + outwards.x * 0.7f, p.z + outwards.z * 0.7f, shape)) continue;
                    float length = along.magnitude / pieces;
                    var turn = Quaternion.LookRotation(along.normalized);

                    var wall = new GameObject("Edge");
                    wall.transform.SetParent(transform, false);
                    wall.transform.SetPositionAndRotation(p + outwards * 0.25f + Vector3.up * (WallHeight * 0.5f - 0.3f), turn);
                    wall.AddComponent<BoxCollider>().size = new Vector3(0.45f, WallHeight, length + 0.15f);

                    if (shape.kind == "bridge" || _random.NextDouble() < 0.18) continue; // gaps where stones have fallen
                    float tall = shape.kind == "stair" ? 1.3f : R(0.55f, 1.15f);
                    _stones.Box(p + outwards * 0.3f + Vector3.up * (tall * 0.5f - 0.25f), new Vector3(R(0.55f, 0.8f), tall, length * 0.92f), turn);
                    if (shape.kind != "stair" && _random.NextDouble() < 0.16)
                        _stones.Box(p + outwards * 0.3f + Vector3.up * 1.1f, new Vector3(0.95f, 2.4f, 0.95f), turn);
                }
            }
        }

        // ---------------------------------------------------------------- lava

        private Texture2D Cracks(int size, float scale, float crust)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Repeat };
            var pixels = new Color[size * size];
            // blended with shifted copies of itself so it repeats without a seam
            float N(float u, float v)
            {
                float a = Mathf.PerlinNoise(u * scale + 3f, v * scale + 7f), b = Mathf.PerlinNoise((u - 1f) * scale + 3f, v * scale + 7f);
                float c = Mathf.PerlinNoise(u * scale + 3f, (v - 1f) * scale + 7f), d = Mathf.PerlinNoise((u - 1f) * scale + 3f, (v - 1f) * scale + 7f);
                return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
            }
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size;
                    float wob = (N(v, u) - 0.5f) * 0.12f;
                    float ridge = 1f - Mathf.Abs(N(Mathf.Repeat(u + wob, 1f), Mathf.Repeat(v - wob, 1f)) - 0.5f) * 2f;
                    float heat = Mathf.Pow(Mathf.Clamp01((ridge - crust) / (1f - crust)), 1.6f);
                    Color dark = Color.Lerp(new Color(0.07f, 0.015f, 0.01f), new Color(0.2f, 0.04f, 0.01f), N(u, v));
                    Color hot = Color.Lerp(new Color(0.9f, 0.16f, 0.01f), new Color(1f, 0.82f, 0.2f), heat * heat);
                    pixels[y * size + x] = Color.Lerp(dark, hot, Mathf.Clamp01(heat * 1.5f));
                }
            tex.SetPixels(pixels);
            tex.Apply();
            _owned.Add(tex);
            return tex;
        }

        private Material Glow(Texture2D tex, float strength, Vector2 tiling)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            mat.SetTexture("_BaseMap", tex);
            mat.SetTextureScale("_BaseMap", tiling);
            mat.SetColor("_BaseColor", new Color(strength, strength * 0.92f, strength * 0.85f, 1f));
            _owned.Add(mat);
            return mat;
        }

        private void Lava()
        {
            _lava = Glow(Cracks(512, 6f, 0.62f), 2.1f, new Vector2(11f, 11f));
            var lake = GameObject.CreatePrimitive(PrimitiveType.Quad);
            lake.name = "LavaLake";
            Destroy(lake.GetComponent<Collider>());
            lake.transform.SetParent(transform, false);
            lake.transform.position = new Vector3(0f, _lavaY, -30f);
            lake.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            lake.transform.localScale = new Vector3(520f, 520f, 1f);
            lake.GetComponent<Renderer>().sharedMaterial = _lava;
            lake.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            _fall = Glow(Cracks(256, 5f, 0.45f), 2.6f, new Vector2(1f, 1f));

            // light thrown up from the lake onto the rock and the underside of the bridge
            foreach (var at in new[] { new Vector2(0, 63), new Vector2(-34, 26), new Vector2(34, 40), new Vector2(18, 7), new Vector2(-58, 8),
                                       new Vector2(18, -14), new Vector2(62, -30), new Vector2(-36, -52), new Vector2(30, -66), new Vector2(-28, 80) })
            {
                var light = new GameObject("LavaLight").AddComponent<Light>();
                light.transform.SetParent(transform, false);
                light.transform.position = new Vector3(at.x, _lavaY + 6f, at.y);
                light.type = LightType.Point;
                light.color = new Color(1f, 0.34f, 0.07f);
                light.intensity = 60f;
                light.range = 34f;
                light.shadows = LightShadows.None;
            }
        }

        private void Update()
        {
            float t = Time.time;
            if (_lava != null) _lava.SetTextureOffset("_BaseMap", new Vector2(Mathf.Sin(t * 0.11f) * 0.04f + t * 0.004f, t * 0.009f));
            if (_fall != null) _fall.SetTextureOffset("_BaseMap", new Vector2(0f, t * 0.22f));
        }

        // ---------------------------------------------------------------- the mountain

        private void Volcano(Material rock)
        {
            var centre = new Vector3(0f, _lavaY - 2f, -235f);
            const int around = 96, up = 24;
            const float foot = 150f, mouth = 24f, height = 135f;
            Vector3 At(int i, int j, float lift)
            {
                float a = i / (float)around * Mathf.PI * 2f, t = j / (float)up;
                float radius = Mathf.Lerp(foot, mouth, Mathf.Pow(t, 0.62f));
                float ridges = (Mathf.PerlinNoise(i % around * 0.42f, j * 0.21f) - 0.5f) * 30f + (Mathf.PerlinNoise(i % around * 1.3f, j * 0.6f) - 0.5f) * 9f;
                radius += ridges * (1f - t * 0.6f) + lift;
                float y = height * t + (j == up ? Mathf.PerlinNoise(i % around * 0.5f, 3f) * 12f - 6f : 0f);
                return centre + new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius);
            }

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int i = 0; i < around; i++)
                for (int j = 0; j < up; j++)
                {
                    int n = verts.Count;
                    verts.Add(At(i, j, 0f)); verts.Add(At(i + 1, j, 0f)); verts.Add(At(i + 1, j + 1, 0f)); verts.Add(At(i, j + 1, 0f));
                    uvs.Add(new Vector2(i, j) * 0.7f); uvs.Add(new Vector2(i + 1, j) * 0.7f); uvs.Add(new Vector2(i + 1, j + 1) * 0.7f); uvs.Add(new Vector2(i, j + 1) * 0.7f);
                    tris.AddRange(new[] { n, n + 2, n + 1, n, n + 3, n + 2 });
                }
            Solid("Volcano", verts, uvs, tris, rock, false);

            // three streams of lava down the face that looks at the climb
            foreach (int start in new[] { 19, 25, 30 })
            {
                verts = new List<Vector3>(); uvs = new List<Vector2>(); tris = new List<int>();
                int column = start;
                for (int j = up; j >= 0; j--)
                {
                    Vector3 left = At(column, j, 1.4f), right = At(column + 1, j, 1.4f);
                    var mid = (left + right) * 0.5f;
                    float half = 0.22f + (up - j) * 0.012f;
                    verts.Add(Vector3.LerpUnclamped(mid, left, half * 2f)); verts.Add(Vector3.LerpUnclamped(mid, right, half * 2f));
                    uvs.Add(new Vector2(0f, j * 0.3f)); uvs.Add(new Vector2(0.6f, j * 0.3f));
                    int n = verts.Count - 4;
                    if (n >= 0) tris.AddRange(new[] { n, n + 1, n + 2, n + 1, n + 3, n + 2, n, n + 2, n + 1, n + 1, n + 2, n + 3 });
                    if (j % 5 == 2) column += _random.Next(-1, 2);
                }
                Solid("LavaStream", verts, uvs, tris, _fall, false);
            }

            var crater = new GameObject("CraterGlow").transform;
            crater.SetParent(transform, false);
            crater.position = centre + Vector3.up * (height - 6f);
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(disc.GetComponent<Collider>());
            disc.transform.SetParent(crater, false);
            disc.transform.localScale = new Vector3(mouth * 2f, 0.2f, mouth * 2f);
            disc.GetComponent<Renderer>().sharedMaterial = _fall;
            Smoke(crater);
        }

        private void Smoke(Transform parent)
        {
            var go = new GameObject("Smoke");
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 16f;
            main.startSpeed = 5f;
            main.startSize = new ParticleSystem.MinMaxCurve(16f, 34f);
            main.startColor = new Color(0.16f, 0.09f, 0.09f, 0.55f);
            main.maxParticles = 90;
            main.prewarm = true;
            var emission = ps.emission;
            emission.rateOverTime = 4f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = 14f;
            shape.angle = 12f;
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.6f, 0.4f), 0f), new GradientColorKey(Color.white, 0.4f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = EterniusVFX.SoftMaterial();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void Peaks(Material rock)
        {
            foreach (var p in new[] { new Vector4(-135, -40, 48, 62), new Vector4(-120, -120, 55, 90), new Vector4(-105, 45, 36, 40), new Vector4(-150, 40, 55, 55),
                                      new Vector4(135, -55, 52, 70), new Vector4(118, -140, 60, 96), new Vector4(110, 30, 38, 44), new Vector4(155, 60, 55, 58) })
                Cone("Peak", new Vector3(p.x, _lavaY - 2f, p.y), p.z, p.w, 40, rock);
        }

        private void Cone(string name, Vector3 foot, float radius, float height, int around, Material mat)
        {
            const int up = 9;
            float seed = R(0f, 50f);
            Vector3 At(int i, int j)
            {
                float a = i % around / (float)around * Mathf.PI * 2f, t = j / (float)up;
                float r = radius * (1f - t) * (1f + (Mathf.PerlinNoise(seed + i % around * 0.37f, j * 0.55f) - 0.5f) * 0.85f);
                float y = height * t + (j > 0 && j < up ? (Mathf.PerlinNoise(i % around * 0.51f, seed + j) - 0.5f) * height * 0.13f : 0f);
                return foot + new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            }
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int i = 0; i < around; i++)
                for (int j = 0; j < up; j++)
                {
                    int n = verts.Count;
                    verts.Add(At(i, j)); verts.Add(At(i + 1, j)); verts.Add(At(i + 1, j + 1)); verts.Add(At(i, j + 1));
                    uvs.Add(new Vector2(i, j) * 0.8f); uvs.Add(new Vector2(i + 1, j) * 0.8f); uvs.Add(new Vector2(i + 1, j + 1) * 0.8f); uvs.Add(new Vector2(i, j + 1) * 0.8f);
                    tris.AddRange(new[] { n, n + 2, n + 1, n, n + 3, n + 2 });
                }
            Solid(name, verts, uvs, tris, mat, false);
        }

        // black glass teeth rising out of the lake beside the path
        private void Spires(Material black)
        {
            var avoid = new List<Vector4>();
            foreach (var s in _shapes)
            {
                var box = new Vector4(float.MaxValue, float.MaxValue, float.MinValue, float.MinValue);
                foreach (var p in s.pts) box = new Vector4(Mathf.Min(box.x, p[0]), Mathf.Min(box.y, p[2]), Mathf.Max(box.z, p[0]), Mathf.Max(box.w, p[2]));
                avoid.Add(box);
            }
            int placed = 0;
            for (int tries = 0; tries < 600 && placed < 55; tries++)
            {
                float x = R(-95f, 95f), z = R(-135f, 105f);
                if (avoid.Exists(b => x > b.x - 9f && x < b.z + 9f && z > b.y - 9f && z < b.w + 9f)) continue;
                float tall = R(6f, 17f);
                if (z > 30f) tall *= 0.6f; // keep the near ones low so they never hide the hero
                Cone("Spire", new Vector3(x, _lavaY - 1f, z), R(1.6f, 4.5f), tall, 8, black);
                placed++;
            }
        }

        // ---------------------------------------------------------------- dressing

        private void Statues()
        {
            var goddess = _catalog != null ? _catalog.GetPrefab("Models/Characters/summit_goddess.glb") : null;
            var odin = _catalog != null ? _catalog.GetPrefab("Models/Characters/odin.glb") : null;
            var gothic = _catalog != null ? _catalog.GetPrefab("Models/Props/gothic_statue.glb") : null;
            var obsidian = Surface(null, new Color(0.16f, 0.1f, 0.09f), 0.6f);
            obsidian.EnableKeyword("_EMISSION");
            obsidian.SetColor("_EmissionColor", new Color(0.11f, 0.025f, 0.004f));

            void Stand(GameObject prefab, Vector3 at, float height, float yaw, bool recolour)
            {
                if (prefab == null) return;
                var figure = Instantiate(prefab, transform);
                figure.name = "Colossus";
                figure.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                var bounds = BoundsOf(figure);
                if (bounds.size.y < 0.01f) return;
                figure.transform.localScale *= height / bounds.size.y;
                bounds = BoundsOf(figure);
                figure.transform.position += Vector3.up * (at.y - bounds.min.y);
                foreach (var c in figure.GetComponentsInChildren<Collider>()) Destroy(c);
                foreach (var a in figure.GetComponentsInChildren<Animation>()) a.enabled = false;
                foreach (var a in figure.GetComponentsInChildren<Animator>()) a.enabled = false;
                if (!recolour) return;
                foreach (var r in figure.GetComponentsInChildren<Renderer>())
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = obsidian;
                    r.sharedMaterials = mats;
                }
            }

            // goddesses rising from the lake to either side of the Crown Stair, watching the climb
            foreach (float side in new[] { -1f, 1f })
            {
                Cone("Plinth", new Vector3(side * 47f, _lavaY - 1f, -68f), 13f, 26f, 10, obsidian);
                Stand(goddess, new Vector3(side * 47f, 8f, -68f), 34f, 0f, true);
                Stand(odin, new Vector3(side * 14.5f, 38f, -105f), 11f, 0f, true);
                Stand(gothic, new Vector3(side * 11.5f, 0f, 71.5f), 5.5f, side < 0 ? 90f : -90f, false);
            }
        }

        private static Bounds BoundsOf(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds();
            var b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }

        private void Braziers(Material black)
        {
            var spots = new List<Vector3>();
            foreach (var s in _shapes)
            {
                if (s.kind == "ground") continue;
                foreach (var p in s.pts)
                {
                    var at = V(p);
                    float inward = at.x < (s.pts[0][0] + s.pts[1][0]) * 0.5f ? -0.7f : 0.7f;
                    spots.Add(at + new Vector3(inward, 0f, 0f));
                }
            }
            for (int i = 0; i < 8; i++) // a ring of fire round the dragon's court
            {
                float a = (i + 0.5f) / 8f * Mathf.PI * 2f;
                spots.Add(new Vector3(Mathf.Cos(a) * 26f, 38f, -92f + Mathf.Sin(a) * 26f));
            }
            var pillars = new EterniusBoxes();
            foreach (var at in spots)
            {
                pillars.Box(at + Vector3.up * 1f, new Vector3(0.8f, 2.4f, 0.8f), Quaternion.identity);
                pillars.Box(at + Vector3.up * 2.35f, new Vector3(1.25f, 0.3f, 1.25f), Quaternion.Euler(0f, 45f, 0f));
                var flame = new GameObject("Brazier").transform;
                flame.SetParent(transform, false);
                flame.position = at + Vector3.up * 2.55f;
                EterniusVFX.AttachTorchFlame(flame, Vector3.zero, true, 10f, new Color(1f, 0.36f, 0.05f));
            }
            pillars.Attach(transform, "Braziers", black);
        }

        private Material Surface(string picture, Color tint, float smooth = 0.08f)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            if (picture != null && _catalog != null)
            {
                var tex = _catalog.GetTexture($"Textures/Surfaces/{picture}.png");
                var normal = _catalog.GetTexture($"Textures/Surfaces/{picture}_normal.png");
                if (tex != null) mat.SetTexture("_BaseMap", tex);
                if (normal != null) { mat.SetTexture("_BumpMap", normal); mat.EnableKeyword("_NORMALMAP"); }
            }
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Smoothness", smooth);
            _owned.Add(mat);
            return mat;
        }

        // ---------------------------------------------------------------- light and air

        private System.Collections.IEnumerator Start()
        {
            yield return new WaitForSeconds(1.2f); // after the weather has had its say
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.3f, 0.1f, 0.06f);
            RenderSettings.fogDensity = 0.0042f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.85f, 0.62f, 0.72f);
            RenderSettings.ambientEquatorColor = new Color(0.9f, 0.48f, 0.32f);
            RenderSettings.ambientGroundColor = new Color(0.7f, 0.28f, 0.1f);

            foreach (var sun in FindObjectsByType<Light>())
            {
                if (sun.type != LightType.Directional) continue;
                sun.color = new Color(1f, 0.7f, 0.52f);
                sun.intensity = 2.4f;
                sun.transform.rotation = Quaternion.Euler(48f, -148f, 0f); // from in front, so faces seen by the camera are lit
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.75f;
            }

            var volume = new GameObject("SummitGrade").AddComponent<Volume>();
            volume.transform.SetParent(transform, false);
            volume.isGlobal = true;
            volume.priority = 60f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = profile.Add<UnityEngine.Rendering.Universal.Bloom>(true);
            bloom.intensity.Override(0.9f);
            bloom.threshold.Override(1.05f);
            bloom.scatter.Override(0.66f);
            var colour = profile.Add<UnityEngine.Rendering.Universal.ColorAdjustments>(true);
            colour.contrast.Override(8f);
            colour.saturation.Override(8f);
            colour.postExposure.Override(1.05f);
            volume.sharedProfile = profile;
            _owned.Add(profile);
        }

        private void OnDestroy()
        {
            foreach (var o in _owned) if (o != null) Destroy(o);
        }
    }
}
