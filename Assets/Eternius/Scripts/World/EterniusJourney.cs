using System.Collections;
using System.Collections.Generic;
using Eternius.Data;
using Eternius.Gameplay;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace Eternius.World
{
    /// <summary>
    /// One big connected place made whole in Blender: a cave, platforms, bridges and stairs climbing to a boss arena.
    /// One model is what you see, a plainer one is what you stand on. This adds the edges, the frozen gates between
    /// parts, the light and the storm, and hides whatever comes between the camera and the hero.
    /// </summary>
    public class EterniusJourney : MonoBehaviour
    {
        private readonly List<Object> _owned = new List<Object>();
        private readonly List<Transform> _bolts = new List<Transform>();
        private readonly Dictionary<Vector3Int, List<Renderer>> _where = new Dictionary<Vector3Int, List<Renderer>>();
        private readonly Dictionary<Renderer, float> _hidden = new Dictionary<Renderer, float>();
        private readonly List<Renderer> _back = new List<Renderer>();
        private readonly List<Collider> _floors = new List<Collider>();
        private readonly List<Renderer> _mist = new List<Renderer>();
        private JourneyData _data;
        private Transform _see;
        private Light _flash, _lantern;
        private Vector3 _safe, _start;
        private static EterniusJourney _here;
        private float _nextBolt = 3f, _off;
        private const float Cell = 3f;

        public static void Build(EterniusLevelLoader loader, LevelData data)
        {
            if (data?.journey == null) return;
            var planted = GameObject.Find("Level1Scenery"); // saved in the scene for level one
            if (planted != null && Application.isPlaying) planted.SetActive(false);
            var root = new GameObject("Journey");
            root.transform.SetParent(loader.transform, false);
            var journey = root.AddComponent<EterniusJourney>();
            if (data.start != null) journey._start = EterniusCoords.ToUnityPos(data.start.posMeters);
            journey.Make(loader, data.journey);
        }

        private Transform Put(EterniusLevelLoader loader, string model, string name)
        {
            var prefab = loader.catalog.GetPrefab(model);
            if (prefab == null) { Debug.LogError($"[EterniusJourney] Missing {model}"); return null; }
            var go = Instantiate(prefab, transform);
            go.name = name;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            return go.transform;
        }

        private void Make(EterniusLevelLoader loader, JourneyData data)
        {
            _data = data;
            _here = this;
            float wide = data.wider > 0f ? data.wider : 1f;
            transform.localScale = new Vector3(wide, 1f, wide); // more room to fight; steps stay the height they were
            _see = Put(loader, data.model, "Seen");
            var walk = Put(loader, data.walk, "Walked");
            if (_see == null || walk == null) return;

            foreach (var f in walk.GetComponentsInChildren<MeshFilter>())
            {
                var c = f.gameObject.AddComponent<MeshCollider>();
                c.sharedMesh = f.sharedMesh;
                _floors.Add(c);
                f.GetComponent<Renderer>().enabled = false;
            }
            Causeways();
            Physics.SyncTransforms();
            Tidy();
            Dress();
            Stairs(loader, data);
            Lamps(loader, data);
            Gates(loader, data);
        }

        // Where an arena has a raised rim the pack lays a plain slab over it. Instead an opening is cut through the rim,
        // the stone bridge is what you see, and the slab, laid flat and unseen, only fills any crack underfoot.
        private void Causeways()
        {
            if (_data.court == null) return;
            foreach (var f in _see.GetComponentsInChildren<MeshFilter>())
            {
                if (!f.name.StartsWith("causeway")) continue;
                var court = new Vector3(_data.court[0], _data.court[2], _data.court[1]);
                var mesh = Instantiate(f.sharedMesh);
                _owned.Add(mesh);
                var toWorld = f.transform.localToWorldMatrix;
                var v = mesh.vertices;
                var middle = Vector3.zero;
                for (int i = 0; i < v.Length; i++) { v[i] = toWorld.MultiplyPoint3x4(v[i]); middle += v[i] / v.Length; }
                var way = court - middle; way.y = 0f; way.Normalize();
                float outer = float.MaxValue, inner = float.MinValue, reach = Vector3.Dot(court - middle, way);
                foreach (var p in v) { float s = Vector3.Dot(p - middle, way); outer = Mathf.Min(outer, s); inner = Mathf.Max(inner, s); }

                var from = middle + way * outer;
                float deep = (reach - outer) * 0.55f;
                foreach (var c in _floors) if (c.name.StartsWith("arena")) ((MeshCollider)c).sharedMesh = Opened(((MeshCollider)c).sharedMesh, c.transform, from, way, deep, court.y);
                foreach (var r in _see.GetComponentsInChildren<MeshRenderer>())
                    if (Court(r) && !r.name.StartsWith("under") && !r.name.StartsWith("cave") && !r.name.StartsWith("rock"))
                    { var seen = r.GetComponent<MeshFilter>(); seen.sharedMesh = Opened(seen.sharedMesh, r.transform, from, way, deep, court.y); }
                Physics.SyncTransforms();

                float end = inner;
                for (float s = outer + 3f; s < inner; s += 0.5f)
                {
                    bool level = true;
                    for (float on = 0f; on <= 2f && level; on += 1f)
                        for (int side = -2; side <= 2 && level; side += 2)
                            level = Level(middle + way * (s + on) + Vector3.Cross(Vector3.up, way) * side, court.y);
                    if (level) { end = s + 1f; break; }
                }
                var back = f.transform.worldToLocalMatrix;
                for (int i = 0; i < v.Length; i++)
                {
                    float s = Vector3.Dot(v[i] - middle, way);
                    if (s > end) v[i] -= way * (s - end);
                    v[i].y = Mathf.Min(v[i].y, court.y + 0.04f);
                    v[i] = back.MultiplyPoint3x4(v[i]);
                }
                mesh.vertices = v;
                mesh.RecalculateBounds();
                f.GetComponent<Renderer>().enabled = false;
                var slab = f.gameObject.AddComponent<MeshCollider>();
                slab.sharedMesh = mesh;
                _floors.Add(slab);
            }
        }

        private Mesh Opened(Mesh mesh, Transform at, Vector3 from, Vector3 way, float deep, float floor)
        {
            var v = mesh.vertices;
            var side = Vector3.Cross(Vector3.up, way);
            var m = at.localToWorldMatrix;
            var inWay = new bool[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var p = m.MultiplyPoint3x4(v[i]);
                float s = Vector3.Dot(p - from, way);
                inWay[i] = p.y > floor + 0.45f && s > -6f && s < deep && Mathf.Abs(Vector3.Dot(p - from, side)) < 4.6f;
            }
            var keep = new List<int>();
            var t = mesh.triangles;
            for (int i = 0; i < t.Length; i += 3)
                if (!inWay[t[i]] && !inWay[t[i + 1]] && !inWay[t[i + 2]]) { keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]); }
            if (keep.Count == t.Length) return mesh;
            var cut = Part(mesh, keep);
            _owned.Add(cut);
            return cut;
        }

        private bool Level(Vector3 p, float y)
        {
            foreach (var c in _floors)
                if (c.name.StartsWith("arena") && c.Raycast(new Ray(new Vector3(p.x, y + 3.5f, p.z), Vector3.down), out var hit, 8f)) return Mathf.Abs(hit.point.y - y) < 0.45f;
            return false;
        }

        // nothing hangs in the distance with no way to it: spare platforms, what stood on them, and rocks in mid air
        private void Tidy()
        {
            var gone = new List<Bounds>();
            var all = _see.GetComponentsInChildren<MeshRenderer>();
            var middles = new List<Vector3>(); // no crystal stands in the middle of a raised floor where there is a fight
            foreach (var c in _floors) if (c.name.StartsWith("walk_platform_two_level")) middles.Add(c.bounds.center);
            foreach (var r in all)
                if (r.name.StartsWith("crystal"))
                    foreach (var m in middles)
                        if (Vector2.Distance(new Vector2(m.x, m.z), new Vector2(r.bounds.center.x, r.bounds.center.z)) < 7f && OnFloor(r.bounds)) r.gameObject.SetActive(false);
            foreach (var r in all)
            {
                bool drop = r.name.StartsWith("rock_hanging") || _data.hide != null && _data.hide.Exists(h => r.name.StartsWith(h));
                if (!drop && r.name.StartsWith("platform_"))
                {
                    var b = r.bounds;
                    drop = !_floors.Exists(c => Vector2.Distance(new Vector2(c.bounds.center.x, c.bounds.center.z), new Vector2(b.center.x, b.center.z)) < 3f && Mathf.Abs(c.bounds.max.y - b.max.y) < 4f);
                    if (drop) gone.Add(b);
                }
                if (drop) r.gameObject.SetActive(false);
            }
            foreach (var r in all)
            {
                if (!r.gameObject.activeSelf || r.name.StartsWith("cave_")) continue;
                var b = r.bounds;
                foreach (var g in gone)
                    if (Vector2.Distance(new Vector2(b.center.x, b.center.z), new Vector2(g.center.x, g.center.z)) < Mathf.Max(g.extents.x, g.extents.z) + 1f
                        && b.center.y > g.min.y - 6f && b.min.y < g.max.y + 3f && Mathf.Max(b.size.x, b.size.z) < 16f && !OnFloor(b)) { r.gameObject.SetActive(false); break; }
            }
        }

        private Color Glow => EterniusCoords.ParseHex(_data.glow, new Color(0.45f, 0.82f, 1f));
        private BossElement Made => System.Enum.TryParse<BossElement>(_data.element, out var e) ? e : BossElement.Ice;

        private bool Court(Renderer r) => r.name.StartsWith("arena") || _data.court != null && Mathf.Max(r.bounds.size.x, r.bounds.size.z) > 35f
            && Vector2.Distance(new Vector2(r.bounds.center.x, r.bounds.center.z), new Vector2(_data.court[0], _data.court[1])) < 12f;

        // ------------------------------------------------------------------ what it is made of

        private void Dress()
        {
            var tint = _data.tint != null && _data.tint.Length == 3 ? new Color(_data.tint[0], _data.tint[1], _data.tint[2]) : Color.white;
            var ice = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            ice.SetTexture("_BaseMap", IcePicture());
            ice.SetFloat("_Smoothness", 0.82f);
            ice.EnableKeyword("_EMISSION");
            ice.SetTexture("_EmissionMap", ice.GetTexture("_BaseMap"));
            ice.SetColor("_EmissionColor", new Color(0.10f, 0.16f, 0.22f));
            _owned.Add(ice);

            foreach (var r in _see.GetComponentsInChildren<MeshRenderer>())
            {
                string n = r.name;
                if (n.StartsWith("lightning"))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    _bolts.Add(r.transform);
                    r.enabled = false; // they strike now and then
                    continue;
                }
                if (n.StartsWith("crystal") || n.StartsWith("under_crystal"))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    if (n.StartsWith("crystal") && OnFloor(r.bounds)) Solid(r, n);
                    continue;
                }
                if (n.StartsWith("frozen_wave"))
                {
                    var f = r.GetComponent<MeshFilter>();
                    f.sharedMesh = Streaked(f.sharedMesh);
                    r.sharedMaterial = ice;
                    Map(r, 0f);
                    continue;
                }
                var block = new MaterialPropertyBlock();
                bool court = Court(r) && !n.StartsWith("under") && !n.StartsWith("cave") && !n.StartsWith("rock");
                bool storm = n.StartsWith("arena_frozen_storm"); // pale ice, so darker again; the others carry their own colours
                var own = !court ? tint : storm ? new Color(tint.r * 0.72f, tint.g * 0.72f, tint.b * 0.72f) : Color.white * (_data.arenaLight > 0f ? _data.arenaLight : 0.9f);
                block.SetColor("baseColorFactor", own);
                block.SetColor("_BaseColor", own);
                r.SetPropertyBlock(block);

                bool cave = n.Contains("chamber") || n.Contains("tunnel");
                if (cave) { Open(r, block, r.transform.position.y); continue; }
                if (court) { Open(r, block, _data.court != null ? _data.court[2] : r.transform.position.y); continue; }
                bool floor = n.Contains("platform") || n.Contains("bridge") || n.StartsWith("causeway") || n.StartsWith("under");
                if (floor) continue;

                Map(r, 0f);
                // rocks that stand on a platform are solid; the far ones are only scenery
                var b = r.bounds;
                if (Mathf.Max(b.size.x, b.size.z) < 13f && OnFloor(b) && !n.Contains("bush") && !n.Contains("mound")) Solid(r, n);
            }
        }

        private static void Solid(Renderer r, string n)
        {
            if (!n.Contains("tree") && !n.Contains("mushroom")) { r.gameObject.AddComponent<MeshCollider>().sharedMesh = r.GetComponent<MeshFilter>().sharedMesh; return; }
            var b = r.bounds; // only the trunk is in the way, not the leaves
            var go = new GameObject("Trunk");
            go.transform.position = b.center;
            go.transform.SetParent(r.transform, true);
            var c = go.AddComponent<BoxCollider>();
            var s = go.transform.lossyScale;
            c.size = new Vector3(1.4f / s.x, b.size.y / s.y, 1.4f / s.z);
        }

        private bool OnFloor(Bounds b)
        {
            foreach (var c in _floors)
                if (c.Raycast(new Ray(b.center + Vector3.up * (b.extents.y + 1f), Vector3.down), out var hit, b.size.y + 3f) && hit.point.y > b.min.y - 1.5f) return true;
            return false;
        }

        // A cave keeps its floor, and its walls and roof are cut into blocks, so only the block in the way disappears.
        private void Open(MeshRenderer r, MaterialPropertyBlock block, float ground)
        {
            var filter = r.GetComponent<MeshFilter>();
            var mesh = filter.sharedMesh;
            var v = mesh.vertices;
            var m = r.transform.localToWorldMatrix;
            var world = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++) world[i] = m.MultiplyPoint3x4(v[i]);
            var tris = mesh.triangles;
            var parts = new Dictionary<Vector3Int, List<int>>();
            for (int i = 0; i < tris.Length; i += 3)
            {
                var c = (world[tris[i]] + world[tris[i + 1]] + world[tris[i + 2]]) / 3f;
                var key = c.y < ground + 1.2f ? new Vector3Int(9999, 0, 0) : new Vector3Int(Mathf.FloorToInt(c.x / 8f), c.y > ground + 7f ? 1 : 0, Mathf.FloorToInt(c.z / 8f));
                if (!parts.TryGetValue(key, out var list)) parts[key] = list = new List<int>();
                list.Add(tris[i]); list.Add(tris[i + 1]); list.Add(tris[i + 2]);
            }
            foreach (var part in parts)
            {
                var own = Part(mesh, part.Value);
                _owned.Add(own);
                var go = new GameObject("Cave");
                go.transform.SetParent(r.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = own;
                var pr = go.AddComponent<MeshRenderer>();
                pr.sharedMaterials = r.sharedMaterials;
                pr.SetPropertyBlock(block);
                if (part.Key.x != 9999) MapTriangles(pr, world, part.Value, -999f);
            }
            r.enabled = false;
        }

        private static Mesh Part(Mesh from, List<int> tris)
        {
            Vector3[] v = from.vertices, n = from.normals;
            Vector2[] uv = from.uv;
            Vector4[] tan = from.tangents;
            var map = new Dictionary<int, int>();
            var keep = new List<int>();
            var t = new int[tris.Count];
            for (int i = 0; i < t.Length; i++)
            {
                if (!map.TryGetValue(tris[i], out int k)) { map[tris[i]] = k = keep.Count; keep.Add(tris[i]); }
                t[i] = k;
            }
            T[] Pick<T>(T[] a) { var o = new T[keep.Count]; for (int i = 0; i < o.Length; i++) o[i] = a[keep[i]]; return o; }
            var m = new Mesh { indexFormat = IndexFormat.UInt32, vertices = Pick(v) };
            if (n.Length == v.Length) m.normals = Pick(n);
            if (uv.Length == v.Length) m.uv = Pick(uv);
            if (tan.Length == v.Length) m.tangents = Pick(tan);
            m.triangles = t;
            m.RecalculateBounds();
            return m;
        }

        // the wave is dark and deep at its foot and pale at the crest, with long streaks running up it
        private Mesh Streaked(Mesh from)
        {
            var mesh = Instantiate(from);
            var v = mesh.vertices;
            var b = mesh.bounds;
            var uv = new Vector2[v.Length];
            for (int i = 0; i < v.Length; i++)
                uv[i] = new Vector2((v[i].x + v[i].z * 0.35f) / Mathf.Max(1f, b.size.x) * 3f, (v[i].y - b.min.y) / Mathf.Max(0.1f, b.size.y) * 0.98f + 0.01f);
            mesh.uv = uv;
            _owned.Add(mesh);
            return mesh;
        }

        private Texture2D IcePicture()
        {
            const int n = 256;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapModeU = TextureWrapMode.Mirror, wrapModeV = TextureWrapMode.Clamp, anisoLevel = 6 };
            var px = new Color[n * n];
            Color deep = new Color(0.02f, 0.09f, 0.22f), mid = new Color(0.10f, 0.36f, 0.58f), crest = new Color(0.86f, 0.95f, 1f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float up = y / (n - 1f);
                    float streak = Mathf.PerlinNoise(x * 0.11f, up * 2.2f) * 0.6f + Mathf.PerlinNoise(x * 0.37f + 9f, up * 5f) * 0.4f;
                    float h = Mathf.Clamp01(up + (streak - 0.5f) * 0.55f);
                    var c = h < 0.55f ? Color.Lerp(deep, mid, h / 0.55f) : Color.Lerp(mid, crest, Mathf.Pow((h - 0.55f) / 0.45f, 1.4f));
                    px[y * n + x] = c * Mathf.Lerp(0.8f, 1.15f, streak);
                }
            t.SetPixels(px);
            t.Apply(true, true);
            _owned.Add(t);
            return t;
        }

        // ------------------------------------------------------------------ stairs and lamps

        // the pack's own staircase, made smaller and set against a raised middle
        private void Stairs(EterniusLevelLoader loader, JourneyData data)
        {
            if (data.stairs == null) return;
            MeshFilter seen = null, walked = null;
            foreach (var f in _see.GetComponentsInChildren<MeshFilter>()) if (f.name.StartsWith("platform_stairs")) { seen = f; break; }
            foreach (var c in _floors) if (c.name.StartsWith("walk_platform_stairs")) { walked = c.GetComponent<MeshFilter>(); break; }
            if (seen == null || walked == null) return;
            var block = new MaterialPropertyBlock();
            seen.GetComponent<Renderer>().GetPropertyBlock(block);
            foreach (var s in data.stairs)
            {
                Vector3 top = new Vector3(s[0], s[4], s[1]), foot = new Vector3(s[2], s[4], s[3]);
                var way = top - foot;
                var size = walked.sharedMesh.bounds;
                foreach (var f in new[] { seen, walked })
                {
                    var go = new GameObject("Stair");
                    go.transform.SetParent(loader.transform, false);
                    go.transform.SetPositionAndRotation((top + foot) * 0.5f, Quaternion.LookRotation(way.normalized) * Quaternion.Euler(0f, 90f, 0f));
                    go.transform.localScale = new Vector3((way.magnitude + 0.6f) / size.size.x, s[5] / size.max.y, 0.72f);
                    if (f == seen)
                    {
                        go.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
                        var r = go.AddComponent<MeshRenderer>();
                        r.sharedMaterials = f.GetComponent<Renderer>().sharedMaterials;
                        r.SetPropertyBlock(block);
                    }
                    else
                    {
                        var c = go.AddComponent<MeshCollider>();
                        c.sharedMesh = Ramp(way.magnitude, s[5], size.size.z * 0.72f);
                        go.transform.SetPositionAndRotation(foot, Quaternion.LookRotation(way.normalized));
                        go.transform.localScale = Vector3.one;
                        _floors.Add(c);
                    }
                }
            }
            Physics.SyncTransforms();
        }

        // What is walked on under the steps: a smooth slope along their edges, so nobody catches on a tall step.
        private Mesh Ramp(float run, float climb, float width)
        {
            float w = width * 0.5f;
            var v = new List<Vector3>();
            foreach (var p in new[] { new Vector2(-0.3f, -0.05f), new Vector2(run - 0.1f, climb), new Vector2(run + 0.5f, climb), new Vector2(run + 0.5f, -0.3f), new Vector2(-0.3f, -0.3f) })
            { v.Add(new Vector3(-w, p.y, p.x)); v.Add(new Vector3(w, p.y, p.x)); }
            var tri = new List<int>();
            for (int i = 0; i < 5; i++) { int a = i * 2, b = (i + 1) % 5 * 2; tri.AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 }); }
            tri.AddRange(new[] { 0, 4, 2, 0, 6, 4, 0, 8, 6, 1, 3, 5, 1, 5, 7, 1, 7, 9 });
            var mesh = new Mesh { name = "Ramp" };
            mesh.SetVertices(v);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _owned.Add(mesh);
            return mesh;
        }

        private void Lamps(EterniusLevelLoader loader, JourneyData data)
        {
            if (data.lamps == null) return;
            var rng = new System.Random(5);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            foreach (var p in data.lamps)
            {
                var root = new GameObject("IceLamp");
                root.transform.SetParent(loader.transform, false);
                root.transform.position = new Vector3(p[0], p[2] - 0.15f, p[1]);
                for (int i = 0; i < 6; i++)
                {
                    var s = new GameObject("Ice");
                    s.transform.SetParent(root.transform, false);
                    float a = i * 1.1f, r = i == 0 ? 0f : 0.55f;
                    s.transform.localPosition = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                    s.transform.localRotation = Quaternion.Euler(Mathf.Sin(a) * 24f * r, R(0f, 360f), -Mathf.Cos(a) * 24f * r);
                    s.transform.localScale = new Vector3(0.45f, i == 0 ? 2.6f : R(0.9f, 1.8f), 0.45f);
                    s.AddComponent<MeshFilter>().sharedMesh = EterniusBossSpikes.Point;
                    s.AddComponent<MeshRenderer>().sharedMaterial = EterniusBossSpikes.Look(Made);
                }
                var l = new GameObject("Glow").AddComponent<Light>();
                l.transform.SetParent(root.transform, false);
                l.transform.localPosition = Vector3.up * 3f;
                l.color = Color.Lerp(Glow, Color.white, 0.3f);
                l.range = 20f; l.intensity = 60f; l.shadows = LightShadows.None;
            }
        }

        // ------------------------------------------------------------------ frozen gates between the parts

        private void Gates(EterniusLevelLoader loader, JourneyData data)
        {
            if (data.gates == null) return;
            var rng = new System.Random(22);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            foreach (var g in data.gates)
            {
                var at = new Vector3(g[0], 0f, g[1]);
                at.y = Floor(at, g[4]);
                var go = new GameObject("FrozenGate");
                go.transform.SetParent(loader.transform, false);
                go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, g[2], 0f));
                float width = g[3];
                int n = Mathf.RoundToInt(width / 0.75f);
                for (int row = 0; row < 2; row++)
                    for (int i = 0; i <= n; i++)
                    {
                        var s = new GameObject("Ice");
                        s.transform.SetParent(go.transform, false);
                        float x = (i / (float)n - 0.5f) * width, middle = 1f - Mathf.Abs(x) / width;
                        s.transform.localPosition = new Vector3(x + R(-0.3f, 0.3f), -0.3f, row * 0.9f - 0.45f + R(-0.2f, 0.2f));
                        s.transform.localRotation = Quaternion.Euler(R(-9f, 9f), R(0f, 360f), R(-12f, 12f));
                        float w = R(0.6f, 1.15f);
                        s.transform.localScale = new Vector3(w, R(2.2f, 5.2f) * middle + 0.6f, w);
                        s.AddComponent<MeshFilter>().sharedMesh = EterniusBossSpikes.Point;
                        s.AddComponent<MeshRenderer>().sharedMaterial = EterniusBossSpikes.Look(Made);
                    }
                var box = go.AddComponent<BoxCollider>();
                box.center = Vector3.up * 3f;
                box.size = new Vector3(width + 1f, 9f, 1.4f);
                var glow = new GameObject("Glow").AddComponent<Light>();
                glow.transform.SetParent(go.transform, false);
                glow.transform.localPosition = new Vector3(0f, 2.5f, -2f);
                glow.color = Glow;
                glow.range = 14f; glow.intensity = 22f;
                loader.SpawnedBarriers.Add(go);
            }
        }

        private float Floor(Vector3 at, float near)
        {
            float best = near;
            float off = 4f;
            foreach (var c in _floors)
                if (c.Raycast(new Ray(new Vector3(at.x, near + 4f, at.z), Vector3.down), out var hit, 9f) && Mathf.Abs(hit.point.y - near) < off) { off = Mathf.Abs(hit.point.y - near); best = hit.point.y; }
            return best;
        }

        // ------------------------------------------------------------------ edges you cannot fall off

        // The walkable floor is already worked out for the monsters: a see-through wall stands along its outline.
        private void Edges()
        {
            var net = NavMesh.CalculateTriangulation();
            var weld = new Dictionary<Vector3Int, int>();
            var at = new List<Vector3>();
            var of = new int[net.vertices.Length];
            for (int i = 0; i < of.Length; i++)
            {
                var p = net.vertices[i];
                var key = new Vector3Int(Mathf.RoundToInt(p.x * 20f), Mathf.RoundToInt(p.y * 5f), Mathf.RoundToInt(p.z * 20f));
                if (!weld.TryGetValue(key, out of[i])) { weld[key] = of[i] = at.Count; at.Add(p); }
            }
            var used = new Dictionary<(int, int), int>();
            var inside = new Dictionary<(int, int), Vector3>();
            for (int i = 0; i < net.indices.Length; i += 3)
                for (int e = 0; e < 3; e++)
                {
                    int a = of[net.indices[i + e]], b = of[net.indices[i + (e + 1) % 3]];
                    if (a == b) continue;
                    var k = a < b ? (a, b) : (b, a);
                    used.TryGetValue(k, out int times);
                    used[k] = times + 1;
                    inside[k] = at[of[net.indices[i + (e + 2) % 3]]];
                }
            var v = new List<Vector3>();
            var tri = new List<int>();
            foreach (var u in used)
            {
                if (u.Value != 1) continue;
                Vector3 a = at[u.Key.Item1], b = at[u.Key.Item2];
                var side = Vector3.Cross(Vector3.up, b - a).normalized * 1.6f;
                var mid = (a + b) * 0.5f;
                var beyond = side.normalized * (Vector3.Dot(side, inside[u.Key] - mid) > 0f ? -1f : 1f);
                if (Walks(mid + beyond * 0.45f) && Walks(mid + beyond * 0.9f)) continue; // only a seam: the way goes on past it
                // the outline is where a body's middle may go, so the wall stands half a body further out
                var away = side.normalized * (Vector3.Dot(side, inside[u.Key] - mid) > 0f ? -0.5f : 0.5f);
                var along = (b - a).normalized * 0.25f;
                a += away - along;
                b += away + along;
                int bits = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / 0.4f));
                for (int i = 0; i < bits; i++)
                {
                    Vector3 p0 = Vector3.Lerp(a, b, i / (float)bits), p1 = Vector3.Lerp(a, b, (i + 1f) / bits);
                    float tall = Mathf.Min(Room(p0), Mathf.Min(Room((p0 + p1) * 0.5f), Room(p1)));
                    if (tall <= 0f) continue;
                    int q = v.Count;
                    v.Add(p0 + Vector3.down * 0.6f); v.Add(p1 + Vector3.down * 0.6f); v.Add(p1 + Vector3.up * tall); v.Add(p0 + Vector3.up * tall);
                    tri.AddRange(new[] { q, q + 1, q + 2, q, q + 2, q + 3, q, q + 2, q + 1, q, q + 3, q + 2 });
                }
            }
            var mesh = new Mesh { name = "Edges", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(v);
            mesh.SetTriangles(tri, 0);
            _owned.Add(mesh);
            var go = new GameObject("Edges") { layer = 2 };
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.transform.SetParent(transform, true);
        }

        // How tall a wall may stand here: none within half a body of a place you walk, and it stops under any floor above.
        private static float Room(Vector3 p)
        {
            for (float up = -0.6f; up <= 5f; up += 0.7f)
                if (NavMesh.SamplePosition(p + Vector3.up * up, out var on, 0.62f, NavMesh.AllAreas)
                    && new Vector2(on.position.x - p.x, on.position.z - p.z).magnitude < 0.44f)
                    return on.position.y - p.y < 1.5f ? 0f : on.position.y - p.y - 0.4f;
            return 5f;
        }

        /// <summary>Moves a place for a monster, light or well onto floor that can be walked to, at the height it was meant for,
        /// not up on the nearest rock. False when this is not a journey level.</summary>
        public static bool Stand(ref Vector3 place)
        {
            if (_here == null || Mathf.Abs(place.x) > 1000f) return false; // hidden rooms have plain floors
            bool known = NavMesh.SamplePosition(_here._start, out var from, 4f, NavMesh.AllAreas);
            var path = new NavMeshPath();
            for (float up = 1.3f; up < 4f; up += 1.3f)
                for (int ring = 0; ring < 9; ring++)
                    for (int i = 0; i < (ring == 0 ? 1 : 10); i++)
                    {
                        var q = place + Quaternion.Euler(0f, i * 36f + ring * 13f, 0f) * Vector3.forward * ring * 1.3f;
                        if (!NavMesh.SamplePosition(q, out var on, up + 0.3f, NavMesh.AllAreas) || Mathf.Abs(on.position.y - place.y) > up) continue;
                        if (NavMesh.FindClosestEdge(on.position, out var edge, NavMesh.AllAreas) && edge.distance < 0.4f) continue;
                        if (known && (!NavMesh.CalculatePath(from.position, on.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)) continue;
                        place = on.position;
                        return true;
                    }
            return false;
        }

        private static bool Walks(Vector3 p) => NavMesh.SamplePosition(p, out var on, 0.7f, NavMesh.AllAreas)
            && new Vector2(on.position.x - p.x, on.position.z - p.z).magnitude < 0.2f;

        // ------------------------------------------------------------------ light, air and weather

        private IEnumerator Start()
        {
            yield return null;
            Edges();
            yield return new WaitForSeconds(1.2f); // after the weather has had its say
            var air = EterniusCoords.ParseHex(_data.fog, new Color(0.10f, 0.17f, 0.29f));
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = air;
            RenderSettings.fogDensity = _data.fogDensity > 0f ? _data.fogDensity : 0.0062f;
            EterniusLevelAtmosphere.UseFog(RenderSettings.fogDensity);
            var up = EterniusCoords.ParseHex(_data.sky, new Color(0.88f, 0.94f, 1f)) * 1.05f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = up;
            RenderSettings.ambientEquatorColor = up * 0.74f;
            RenderSettings.ambientGroundColor = up * 0.4f;
            foreach (var sun in FindObjectsByType<Light>())
            {
                if (sun.type != LightType.Directional) continue;
                sun.color = EterniusCoords.ParseHex(_data.sun, new Color(0.93f, 0.96f, 1f));
                sun.intensity = 2.2f;
                sun.transform.rotation = Quaternion.Euler(46f, 38f, 0f);
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.8f;
            }
            var volume = new GameObject("JourneyGrade").AddComponent<Volume>();
            volume.transform.SetParent(transform, false);
            volume.isGlobal = true;
            volume.priority = 62f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = profile.Add<UnityEngine.Rendering.Universal.Bloom>(true);
            bloom.intensity.Override(0.8f);
            bloom.threshold.Override(1.1f);
            bloom.scatter.Override(0.62f);
            var tone = profile.Add<UnityEngine.Rendering.Universal.ColorAdjustments>(true);
            tone.contrast.Override(16f);
            tone.saturation.Override(-20f);
            tone.postExposure.Override(_data.exposure != 0f ? _data.exposure : 0.3f);
            volume.sharedProfile = profile;
            _owned.Add(profile);

            _flash = new GameObject("Flash").AddComponent<Light>();
            _flash.transform.SetParent(transform, false);
            _flash.type = LightType.Directional;
            _flash.transform.rotation = Quaternion.Euler(58f, 200f, 0f);
            _flash.color = new Color(0.75f, 0.86f, 1f);
            _flash.intensity = 0f;
            _flash.shadows = LightShadows.None;
            Glows();
            _lantern = new GameObject("Lantern").AddComponent<Light>(); // so the hero is never only a dark shape
            _lantern.transform.SetParent(transform, false);
            _lantern.color = new Color(1f, 0.93f, 0.82f);
            _lantern.range = 9f;
            _lantern.intensity = 9f;
            _lantern.shadows = LightShadows.None;
            Mist(air);
        }

        // one small lamp for every few crystals, so the stone near them is lit by them
        private void Glows()
        {
            var lit = new List<Vector3>();
            foreach (var r in _see.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.name.StartsWith("crystal") || lit.Count >= 26) continue;
                var p = r.bounds.center + Vector3.up * (r.bounds.extents.y + 0.6f);
                if (lit.Exists(q => (q - p).sqrMagnitude < 100f)) continue;
                lit.Add(p);
                var l = new GameObject("CrystalGlow").AddComponent<Light>();
                l.transform.SetParent(transform, true);
                l.transform.position = p;
                l.color = Glow;
                l.range = 11f;
                l.intensity = 14f;
                l.shadows = LightShadows.None;
            }
        }

        // cloud far below, so the platforms stand out of something and nothing hangs in empty sky
        private void Mist(Color tone)
        {
            var cloud = EterniusOneRoom.CloudPicture();
            var disc = EterniusOneRoom.MistDisc(170f);
            _owned.Add(cloud); _owned.Add(disc);
            float grey = (tone.r + tone.g + tone.b) / 3f;
            tone = Color.Lerp(tone, new Color(grey, grey, grey), 0.3f);
            for (int i = 0; i < 4; i++)
            {
                var go = new GameObject("Mist");
                go.transform.SetParent(transform, true);
                go.AddComponent<MeshFilter>().sharedMesh = disc;
                var mat = new Material(EterniusVFX.Shade()) { mainTexture = cloud };
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", cloud);
                var c = Color.Lerp(tone * 1.1f, tone * (grey > 0.3f ? 1.7f : 3f), i / 3f);
                c.a = i == 0 ? 1f : 0.7f;
                mat.color = c;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
                _owned.Add(mat);
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                _mist.Add(r);
            }
        }

        // ------------------------------------------------------------------ every frame

        private void LateUpdate()
        {
            var hero = EterniusHeroController.Instance;
            if (hero == null) return;
            var at = hero.transform.position;
            for (int i = 0; i < _mist.Count; i++)
            {
                _mist[i].transform.position = new Vector3(at.x, -30f + i * 4.5f, at.z);
                _mist[i].transform.rotation = Quaternion.Euler(0f, i * 70f + Time.time * (0.4f + 0.2f * i) * (i % 2 == 0 ? 1f : -1f), 0f);
            }

            // should anyone get over an edge all the same, they are put back where they last stood
            if (NavMesh.SamplePosition(at, out var stood, 0.8f, NavMesh.AllAreas)) { _safe = stood.position; _off = 0f; }
            else if (_safe != Vector3.zero && ((_off += Time.deltaTime) > 1.5f || at.y < _safe.y - 5f))
            {
                _off = 0f;
                var cc = hero.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                hero.transform.position = _safe + Vector3.up * 0.1f;
                Physics.SyncTransforms();
                if (cc != null) cc.enabled = true;
            }

            var cam = Camera.main;
            if (_lantern != null && cam != null)
            {
                var back = cam.transform.position - at;
                back.y = 0f;
                _lantern.transform.position = at + back.normalized * 2.6f + Vector3.up * 3.2f;
            }
            Storm(at);
            See(at + Vector3.up * 1.3f);
        }

        private void Storm(Vector3 hero)
        {
            if (_flash == null || _bolts.Count == 0) return;
            _flash.intensity = Mathf.MoveTowards(_flash.intensity, 0f, Time.deltaTime * 7f);
            _nextBolt -= Time.deltaTime;
            if (_nextBolt > 0f) return;
            _nextBolt = Random.Range(2.5f, 7f);
            _bolts.Sort((a, b) => (a.position - hero).sqrMagnitude.CompareTo((b.position - hero).sqrMagnitude));
            StartCoroutine(Strike(_bolts[Random.Range(0, Mathf.Min(6, _bolts.Count))].GetComponent<Renderer>()));
        }

        private IEnumerator Strike(Renderer bolt)
        {
            for (int i = 0; i < 3; i++)
            {
                bolt.enabled = true;
                if (_flash != null) _flash.intensity = i == 0 ? 1.6f : 0.9f;
                yield return new WaitForSeconds(Random.Range(0.05f, 0.13f));
                bolt.enabled = false;
                yield return new WaitForSeconds(Random.Range(0.03f, 0.09f));
            }
        }

        private void Map(Renderer r, float above)
        {
            var f = r.GetComponent<MeshFilter>();
            if (f == null || f.sharedMesh == null) return;
            var v = f.sharedMesh.vertices;
            var m = r.transform.localToWorldMatrix;
            for (int i = 0; i < v.Length; i++) v[i] = m.MultiplyPoint3x4(v[i]);
            MapTriangles(r, v, f.sharedMesh.triangles, above == 0f ? -999f : above);
        }

        // notes which 3 m blocks of space each piece passes through
        private void MapTriangles(Renderer r, Vector3[] v, IList<int> t, float above)
        {
            for (int i = 0; i < t.Count; i += 3)
            {
                Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max((a - b).magnitude, (a - c).magnitude, (b - c).magnitude) / 2f), 1, 12);
                for (int x = 0; x <= n; x++)
                    for (int y = 0; y <= n - x; y++)
                    {
                        var p = a + (b - a) * (x / (float)n) + (c - a) * (y / (float)n);
                        if (p.y < above) continue;
                        var k = Block(p);
                        if (!_where.TryGetValue(k, out var list)) _where[k] = list = new List<Renderer>();
                        if (list.Count == 0 || list[list.Count - 1] != r) if (!list.Contains(r)) list.Add(r);
                    }
            }
        }

        private static Vector3Int Block(Vector3 p) => new Vector3Int(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.y / Cell), Mathf.FloorToInt(p.z / Cell));

        private void See(Vector3 hero)
        {
            var cam = Camera.main;
            if (cam == null) return;
            var to = cam.transform.position - hero;
            float far = to.magnitude, now = Time.time;
            for (float d = 2.5f; d <= far + 1f; d += 1.2f)
                if (_where.TryGetValue(Block(hero + to / far * d), out var list))
                    foreach (var r in list)
                    {
                        if (r == null) continue;
                        if (!_hidden.ContainsKey(r)) r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                        _hidden[r] = now;
                    }
            _back.Clear();
            foreach (var h in _hidden) if (now - h.Value > 0.35f) _back.Add(h.Key);
            foreach (var r in _back) { _hidden.Remove(r); if (r != null) r.shadowCastingMode = ShadowCastingMode.On; }
        }

        private void OnDestroy()
        {
            foreach (var o in _owned) if (o != null) Destroy(o);
        }
    }
}
