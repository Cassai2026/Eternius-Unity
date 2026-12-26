using System.Collections.Generic;
using Eternius.Gameplay;
using UnityEngine;

namespace Eternius.World
{
    /// <summary>A detailed treasure chest made in code: planks, iron bands and rivets, a lock, a domed lid and treasure inside.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class EterniusChestModel : MonoBehaviour
    {
        private const float W = 1.3f, D = 0.82f, H = 0.56f, Foot = 0.09f, Rise = 0.34f;

        private Transform _lid;
        private EterniusChestInteractable _chest;
        private float _open;

        private static Material _wood, _darkWood, _iron, _gold, _ruby, _amethyst, _velvet;
        private static Mesh _ball;

        public static GameObject Create(Transform parent, bool rare)
        {
            var root = new GameObject("ChestModel");
            root.transform.SetParent(parent, false);
            root.AddComponent<EterniusChestModel>().Build(rare);
            return root;
        }

        private void Build(bool rare)
        {
            Materials();
            Material wood = rare ? _darkWood : _wood, metal = rare ? _gold : _iron, trim = _gold;
            var body = new Parts();
            float top = Foot + H;

            // plank walls with a dark gap between each board, around an open box
            for (int i = 0; i < 4; i++)
            {
                float y = Foot + H * (i + 0.5f) / 4f, ph = H / 4f - 0.012f;
                body.Box(wood, new Vector3(0, y, D / 2 - 0.04f), new Vector3(W - 0.04f, ph, 0.07f));
                body.Box(wood, new Vector3(0, y, -D / 2 + 0.04f), new Vector3(W - 0.04f, ph, 0.07f));
                body.Box(wood, new Vector3(W / 2 - 0.04f, y, 0), new Vector3(0.07f, ph, D - 0.14f));
                body.Box(wood, new Vector3(-W / 2 + 0.04f, y, 0), new Vector3(0.07f, ph, D - 0.14f));
            }
            body.Box(_velvet, new Vector3(0, Foot + 0.04f, 0), new Vector3(W - 0.12f, 0.07f, D - 0.12f));

            // rims top and bottom
            foreach (float y in new[] { Foot + 0.025f, top - 0.025f })
            {
                body.Box(metal, new Vector3(0, y, D / 2), new Vector3(W + 0.02f, 0.06f, 0.035f));
                body.Box(metal, new Vector3(0, y, -D / 2), new Vector3(W + 0.02f, 0.06f, 0.035f));
                body.Box(metal, new Vector3(W / 2, y, 0), new Vector3(0.035f, 0.06f, D));
                body.Box(metal, new Vector3(-W / 2, y, 0), new Vector3(0.035f, 0.06f, D));
            }

            // corner irons, feet and upright straps, all riveted
            foreach (int sx in new[] { -1, 1 })
                foreach (int sz in new[] { -1, 1 })
                {
                    var c = new Vector3(sx * (W / 2 - 0.005f), Foot + H / 2, sz * (D / 2 - 0.005f));
                    body.Box(metal, c, new Vector3(0.10f, H + 0.02f, 0.10f));
                    body.Box(metal, new Vector3(c.x, Foot / 2, c.z), new Vector3(0.14f, Foot, 0.14f));
                    for (int r = 0; r < 3; r++)
                    {
                        float y = Foot + 0.09f + r * 0.19f;
                        body.Rivet(trim, new Vector3(c.x, y, sz * (D / 2 + 0.047f)), 0.036f);
                        body.Rivet(trim, new Vector3(sx * (W / 2 + 0.047f), y, c.z), 0.036f);
                    }
                }
            foreach (float x in new[] { -0.36f, 0.36f })
                foreach (int sz in new[] { -1, 1 })
                {
                    body.Box(metal, new Vector3(x, Foot + H / 2, sz * (D / 2 + 0.008f)), new Vector3(0.09f, H, 0.025f));
                    for (int r = 0; r < 4; r++) body.Rivet(trim, new Vector3(x, Foot + 0.08f + r * 0.133f, sz * (D / 2 + 0.024f)), 0.032f);
                }

            // lock plate with keyhole, and ring handles on the ends
            body.Box(trim, new Vector3(0, top - 0.15f, D / 2 + 0.025f), new Vector3(0.21f, 0.25f, 0.04f));
            body.Ball(_iron, new Vector3(0, top - 0.13f, D / 2 + 0.047f), new Vector3(0.055f, 0.055f, 0.02f));
            body.Box(_iron, new Vector3(0, top - 0.185f, D / 2 + 0.047f), new Vector3(0.024f, 0.07f, 0.012f));
            if (rare) body.Ball(_amethyst, new Vector3(0, top - 0.06f, D / 2 + 0.05f), Vector3.one * 0.07f);
            foreach (int sx in new[] { -1, 1 })
                for (int k = 0; k < 12; k++)
                {
                    float a = k / 12f * Mathf.PI * 2f;
                    body.Ball(trim, new Vector3(sx * (W / 2 + 0.06f), Foot + H * 0.55f + Mathf.Cos(a) * 0.09f, Mathf.Sin(a) * 0.09f), Vector3.one * 0.038f);
                }

            // treasure heaped inside, seen once the lid is up
            var rng = new System.Random(rare ? 7 : 3);
            float Next() => (float)rng.NextDouble();
            for (int i = 0; i < 260; i++)
            {
                float x = (Next() - 0.5f) * (W - 0.24f), z = (Next() - 0.5f) * (D - 0.24f);
                float heap = (1f - Mathf.Abs(x) / (W / 2)) * (1f - Mathf.Abs(z) / (D / 2));
                var at = new Vector3(x, Foot + H * 0.66f + heap * H * 0.62f * (0.75f + 0.25f * Next()), z);
                body.Coin(_gold, at, 0.11f, Quaternion.Euler(Next() * 50 - 25, Next() * 90, Next() * 50 - 25));
            }
            body.Box(_gold, new Vector3(0, Foot + H * 0.42f, 0), new Vector3(W - 0.14f, H * 0.72f, D - 0.14f));
            for (int i = 0; i < (rare ? 9 : 4); i++)
                body.Box(i % 2 == 0 ? _ruby : _amethyst, new Vector3((Next() - 0.5f) * 0.6f, top + 0.05f + Next() * 0.06f, (Next() - 0.5f) * 0.28f), Vector3.one * (0.065f + Next() * 0.03f), Quaternion.Euler(45, Next() * 90, 45));
            body.Finish(transform);

            // domed lid, hinged along the back edge; "Lid" is the name the chest looks for when it opens
            _lid = new GameObject("Lid").transform;
            _lid.SetParent(transform, false);
            _lid.localPosition = new Vector3(0, top, -D / 2);
            var lid = new Parts();
            const int boards = 9;
            var arc = new Vector3[boards + 1];
            for (int i = 0; i <= boards; i++)
            {
                float a = Mathf.PI * i / boards;
                arc[i] = new Vector3(0, Mathf.Sin(a) * Rise, D / 2 - Mathf.Cos(a) * D / 2);
            }
            for (int i = 0; i < boards; i++)
            {
                Vector3 mid = (arc[i] + arc[i + 1]) / 2, along = arc[i + 1] - arc[i];
                var turn = Quaternion.LookRotation(along.normalized, Vector3.Cross(along, Vector3.right).normalized);
                var out_ = turn * Vector3.up;
                if (Vector3.Dot(out_, mid - new Vector3(0, 0, D / 2)) < 0) out_ = -out_;
                lid.Box(wood, mid - out_ * 0.02f, new Vector3(W - 0.04f, 0.055f, along.magnitude - 0.008f), turn);
                foreach (float x in new[] { -W / 2 + 0.03f, -0.36f, 0.36f, W / 2 - 0.03f })
                {
                    lid.Box(metal, mid + out_ * 0.012f + Vector3.right * x, new Vector3(0.09f, 0.03f, along.magnitude + 0.018f), turn);
                    lid.Rivet(trim, mid + out_ * 0.03f + Vector3.right * x, 0.032f);
                }
                // the rounded ends of the lid, built up in steps
                float h = Mathf.Min(arc[i].y, arc[i + 1].y) + Mathf.Abs(arc[i + 1].y - arc[i].y) / 2 - 0.02f;
                if (h > 0.02f)
                    foreach (int sx in new[] { -1, 1 })
                        lid.Box(wood, new Vector3(sx * (W / 2 - 0.05f), h / 2, mid.z), new Vector3(0.06f, h, Mathf.Abs(along.z) + 0.004f));
            }
            lid.Box(metal, new Vector3(0, 0.02f, D), new Vector3(W + 0.02f, 0.055f, 0.04f));
            lid.Box(metal, new Vector3(0, 0.02f, 0), new Vector3(W + 0.02f, 0.055f, 0.04f));
            lid.Box(trim, new Vector3(0, -0.02f, D + 0.035f), new Vector3(0.11f, 0.13f, 0.025f));
            if (rare) lid.Ball(_ruby, new Vector3(0, Rise + 0.005f, D / 2), new Vector3(0.14f, 0.09f, 0.14f));
            lid.Finish(_lid);
        }

        private void LateUpdate()
        {
            if (_chest == null) _chest = GetComponentInParent<EterniusChestInteractable>();
            if (_chest == null || !_chest.Opened || _lid == null) return;
            _open = Mathf.MoveTowards(_open, 1f, Time.deltaTime * 2.2f);
            // swing up with a small bounce at the top
            float t = _open - 1f, ease = 1f + 2.4f * t * t * t + 1.4f * t * t;
            _lid.localRotation = Quaternion.Euler(-105f * ease, 0f, 0f);
        }

        /// <summary>Gathers pieces and joins them into one mesh per material.</summary>
        private class Parts
        {
            private readonly Dictionary<Material, List<CombineInstance>> _by = new Dictionary<Material, List<CombineInstance>>();
            private readonly List<Mesh> _temp = new List<Mesh>();

            private void Add(Material m, Mesh mesh, Matrix4x4 at)
            {
                if (!_by.TryGetValue(m, out var list)) _by[m] = list = new List<CombineInstance>();
                list.Add(new CombineInstance { mesh = mesh, transform = at });
            }

            public void Box(Material m, Vector3 at, Vector3 size) => Box(m, at, size, Quaternion.identity);

            public void Box(Material m, Vector3 at, Vector3 size, Quaternion turn)
            {
                var mesh = Bevelled(size);
                _temp.Add(mesh);
                Add(m, mesh, Matrix4x4.TRS(at, turn, Vector3.one));
            }

            public void Ball(Material m, Vector3 at, Vector3 size) => Add(m, _ball, Matrix4x4.TRS(at, Quaternion.identity, size));
            public void Coin(Material m, Vector3 at, float size, Quaternion turn) => Add(m, _ball, Matrix4x4.TRS(at, turn, new Vector3(size, size * 0.2f, size)));
            public void Rivet(Material m, Vector3 at, float size) => Ball(m, at, Vector3.one * size);

            public void Finish(Transform parent)
            {
                foreach (var kv in _by)
                {
                    var mesh = new Mesh { name = "Chest", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                    mesh.CombineMeshes(kv.Value.ToArray(), true, true);
                    var go = new GameObject(kv.Key.name);
                    go.transform.SetParent(parent, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterial = kv.Key;
                }
                foreach (var t in _temp) Destroy(t);
            }
        }

        /// <summary>A box with its edges cut off, so every board and strap catches the light.</summary>
        private static Mesh Bevelled(Vector3 size)
        {
            var h = size / 2;
            float b = Mathf.Min(0.014f, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.5f);
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();

            // the corner (sx,sy,sz) as it sits on the face that looks along the given axis
            Vector3 P(int axis, int sx, int sy, int sz)
            {
                var p = new Vector3(sx * (h.x - b), sy * (h.y - b), sz * (h.z - b));
                p[axis] = (axis == 0 ? sx : axis == 1 ? sy : sz) * h[axis];
                return p;
            }
            void Face(params Vector3[] q)
            {
                var mid = Vector3.zero;
                foreach (var p in q) mid += p;
                mid /= q.Length;
                var n = Vector3.Cross(q[1] - q[0], q[2] - q[0]);
                if (Vector3.Dot(n, mid) < 0) System.Array.Reverse(q);
                int start = v.Count;
                foreach (var p in q)
                {
                    v.Add(p);
                    // grain runs along x
                    uv.Add(Mathf.Abs(n.normalized.x) > 0.7f ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y + p.z) * 1f);
                }
                for (int i = 1; i < q.Length - 1; i++) { tri.Add(start); tri.Add(start + i); tri.Add(start + i + 1); }
            }

            foreach (int s in new[] { -1, 1 })
            {
                Face(P(0, s, -1, -1), P(0, s, 1, -1), P(0, s, 1, 1), P(0, s, -1, 1));
                Face(P(1, -1, s, -1), P(1, 1, s, -1), P(1, 1, s, 1), P(1, -1, s, 1));
                Face(P(2, -1, -1, s), P(2, 1, -1, s), P(2, 1, 1, s), P(2, -1, 1, s));
            }
            foreach (int a in new[] { -1, 1 })
                foreach (int c in new[] { -1, 1 })
                {
                    Face(P(0, a, c, -1), P(0, a, c, 1), P(1, a, c, 1), P(1, a, c, -1));
                    Face(P(0, a, -1, c), P(0, a, 1, c), P(2, a, 1, c), P(2, a, -1, c));
                    Face(P(1, -1, a, c), P(1, 1, a, c), P(2, 1, a, c), P(2, -1, a, c));
                    foreach (int d in new[] { -1, 1 }) Face(P(0, a, c, d), P(1, a, c, d), P(2, a, c, d));
                }

            var mesh = new Mesh();
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return mesh;
        }

        private static void Materials()
        {
            if (_wood != null && _ball != null) return;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var grain = Grain();
            Material Make(string name, Color colour, float metal, float smooth, Texture tex = null, float glow = 0f)
            {
                var m = new Material(shader) { name = name, color = colour };
                m.SetFloat("_Metallic", metal);
                m.SetFloat("_Smoothness", smooth);
                if (tex != null) m.mainTexture = tex;
                if (glow > 0f)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", colour * glow);
                }
                return m;
            }
            _wood = Make("Oak", new Color(0.62f, 0.38f, 0.18f), 0f, 0.28f, grain);
            _darkWood = Make("Ebony", new Color(0.30f, 0.15f, 0.24f), 0f, 0.45f, grain);
            _iron = Make("Iron", new Color(0.30f, 0.30f, 0.33f), 0.75f, 0.45f);
            _gold = Make("Gold", new Color(1f, 0.76f, 0.28f), 0.85f, 0.66f, null, 0.16f);
            _ruby = Make("Ruby", new Color(0.85f, 0.08f, 0.16f), 0.2f, 0.92f, null, 0.7f);
            _amethyst = Make("Amethyst", new Color(0.55f, 0.20f, 0.95f), 0.2f, 0.92f, null, 0.7f);
            _velvet = Make("Velvet", new Color(0.28f, 0.03f, 0.08f), 0f, 0.1f);

            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _ball = ball.GetComponent<MeshFilter>().sharedMesh;
            Destroy(ball);
        }

        private static Texture2D Grain()
        {
            var tex = new Texture2D(256, 256, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            var px = new Color[256 * 256];
            for (int y = 0; y < 256; y++)
                for (int x = 0; x < 256; x++)
                {
                    float wave = Mathf.PerlinNoise(x * 0.012f, y * 0.06f) * 5f;
                    float line = Mathf.Abs(Mathf.Sin(y * 0.19f + wave * 3f));
                    float speck = Mathf.PerlinNoise(x * 0.09f, y * 0.7f);
                    float k = 0.62f + 0.30f * Mathf.Sqrt(line) + 0.22f * (speck - 0.5f);
                    px[y * 256 + x] = new Color(k, k * 0.96f, k * 0.92f, 1f);
                }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }
    }
}
