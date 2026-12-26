using System.Collections.Generic;
using Eternius.Data;
using UnityEngine;

namespace Eternius.World
{
    /// <summary>Builds a level on several heights. The road climbs and drops by stone stairs from one
    /// area to the next; away from the road each change of height is a rock cliff.</summary>
    public class EterniusElevation
    {
        private readonly struct Flight
        {
            public readonly float From, To, Rise;
            public Flight(float from, float length, float rise) { From = from; To = from + length; Rise = rise; }
        }

        private const float RoadHalf = 5.6f; // half the width of a stair

        private readonly List<Vector2> _a = new List<Vector2>(), _b = new List<Vector2>();
        private readonly List<float> _start = new List<float>(); // metres of road before each segment
        private readonly List<Flight> _flights = new List<Flight>();
        private readonly List<Vector3> _pads = new List<Vector3>(); // x, z, radius that stays level
        private readonly List<float> _padHeight = new List<float>();

        /// <summary>The shape of a level, or null where it has not been designed yet. Call before the level is scaled.</summary>
        public static EterniusElevation For(LevelData d)
        {
            if (!Application.isPlaying || d == null || d.levelNumber < 1 || d.levelNumber > 14 || d.summit != null || d.roadSegmentsMeters == null || d.barriers == null || d.barriers.Count < 3) return null;
            var e = new EterniusElevation();
            float k = EterniusLevelScale.Factor, total = 0f;
            Vector2 At(float[] p) => new Vector2(p[0] * k * EterniusCoords.XSign, p[2] * k); // as placed in the world
            foreach (var s in d.roadSegmentsMeters)
            {
                var a = At(s[0]);
                var b = At(s[1]);
                e._a.Add(a);
                e._b.Add(b);
                e._start.Add(total);
                total += Vector2.Distance(a, b);
            }

            var gates = new List<float>();
            foreach (var barrier in d.barriers) gates.Add(e.Along(At(barrier.posMeters)));
            e.Plan(d.levelNumber, gates);

            void Pad(float[] p, float radius)
            {
                var at = At(p);
                float h = e.Height(at.x, at.y);
                foreach (var edge in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right })
                    if (Mathf.Abs(e.Height(at.x + edge.x * radius, at.y + edge.y * radius) - h) > 0.6f) return; // never flatten across a wall
                e._pads.Add(new Vector3(at.x, at.y, radius));
                e._padHeight.Add(h);
            }
            if (d.buildings != null) foreach (var b in d.buildings) Pad(b.posMeters, 6.5f);
            if (d.wells != null) foreach (var w in d.wells) Pad(w.posMeters, 3.5f);
            if (d.chests != null) foreach (var c in d.chests) Pad(c.posMeters, 2.5f);
            if (d.ponds != null) foreach (var pond in d.ponds) Pad(pond.posMeters, pond.radiusMeters * k + 1f);
            return e;
        }

        // Each level's climbs, in metres: a step before the first gate, the climb through it, one more in the
        // second area, then one through each later gate.
        private static readonly float[][] Climbs =
        {
            new[] { 2.5f, 3.5f, 2f, -5f, 5.5f },          // 1 village, graveyard, forest, temple
            new[] { -2.5f, -3f, 1.5f, -3f, 4f },          // 2 down into the swamp
            new[] { 3f, 3f, 2f, -3f, 5f },                // 3 desert rises
            new[] { -3f, -4f, -2f, -3f, 6f, 3f },         // 4 deep into the cavern and out
            new[] { 2f, 4f, 2f, 4f, 3f, 3f },             // 5 the tall archive
            new[] { 2.5f, 2.5f, 2.5f, 2.5f, 4f, 3f },     // 6 palace terraces
            new[] { 3f, 4f, 3f, 3f, -2f, 3f, 4f },        // 7 up the snow
            new[] { 4f, 5f, -3f, 4f, 5f },                // 8 storm heights
            new[] { 2f, -3f, 4f, 3f, -3f },               // 9 prism highland, up and down
            new[] { -3f, 5f, -2f, 4f, 4f },               // 10 cinder court
            new[] { 2f, 2f, -3f, 3f, 3f },                // 11 rolling moor
            new[] { 3f, -4f, 4f, 3f, 5f },                // 12 red desert canyons
            new[] { 4f, 4f, 3f, 3f, 5f },                 // 13 the sun temple climb
            new[] { -4f, -4f, 3f, 5f, 6f },               // 14 the last descent and the final rise
        };

        private float _floor; // lifts a level that goes downhill so its lowest ground stays at zero

        private void Plan(int level, List<float> gates)
        {
            var climbs = Climbs[level - 1];
            void Stair(float from, float rise, float limit)
            {
                float length = Mathf.Min(Mathf.Max(7f, Mathf.Abs(rise) * 2.6f), limit - from);
                if (length > 5f) _flights.Add(new Flight(from, length, rise));
            }
            Stair(Mathf.Min(42f, gates[0] * 0.45f), climbs[0], gates[0] - 4f);
            Stair(gates[0] + 4f, climbs[1], gates[1] - 4f);
            float mid = Mathf.Max(gates[0] + 48f, (gates[0] + gates[1]) * 0.5f);
            Stair(mid, climbs[2], gates[1] - 4f);
            for (int g = 1; g < gates.Count && g + 2 < climbs.Length; g++)
                Stair(gates[g] + 4f, climbs[g + 2], g + 1 < gates.Count ? gates[g + 1] - 4f : gates[g] + 22f);

            float h = 0f;
            foreach (var f in _flights) { h += f.Rise; _floor = Mathf.Max(_floor, -h); }
        }

        private float Nearest(Vector2 p, out float distance)
        {
            float best = float.MaxValue, along = 0f;
            for (int i = 0; i < _a.Count; i++)
            {
                Vector2 ab = _b[i] - _a[i];
                float t = Mathf.Clamp01(Vector2.Dot(p - _a[i], ab) / Mathf.Max(0.01f, ab.sqrMagnitude));
                float dist = (p - (_a[i] + ab * t)).sqrMagnitude;
                if (dist >= best) continue;
                best = dist;
                along = _start[i] + ab.magnitude * t;
            }
            distance = Mathf.Sqrt(best);
            return along;
        }

        private float Along(Vector2 p) => Nearest(p, out _);

        private float Profile(float along)
        {
            float h = _floor;
            foreach (var f in _flights) h += f.Rise * Mathf.Clamp01((along - f.From) / (f.To - f.From));
            return h;
        }

        /// <summary>Metres the ground is raised at this spot.</summary>
        public float Height(float x, float z)
        {
            for (int i = 0; i < _pads.Count; i++)
                if ((x - _pads[i].x) * (x - _pads[i].x) + (z - _pads[i].y) * (z - _pads[i].y) < _pads[i].z * _pads[i].z) return _padHeight[i];
            var p = new Vector2(x, z);
            float along = Nearest(p, out float d);
            float off = Mathf.Clamp01((d - RoadHalf - 0.2f) / 0.8f);
            if (off <= 0f) return Profile(along);
            float wild = Mathf.Clamp01((d - RoadHalf - 10f) / 6f); // cliffs wander beyond the walls
            p.x += (Mathf.PerlinNoise(x * 0.13f + 4f, z * 0.13f) - 0.5f) * 8f * wild;
            p.y += (Mathf.PerlinNoise(x * 0.13f, z * 0.13f + 9f) - 0.5f) * 8f * wild;
            return Mathf.Lerp(Profile(along), Terraces(Nearest(p, out _)), off);
        }

        private float Terraces(float along)
        {
            float h = _floor;
            foreach (var f in _flights) h += f.Rise * Mathf.Clamp01((along - (f.From + f.To) * 0.5f) / 1.1f + 0.5f);
            return h;
        }

        /// <summary>Swaps the painted ground for a finer copy, stretched to the level and raised to its heights.</summary>
        public void ShapeGround(Terrain terrain)
        {
            var old = terrain.terrainData;
            Vector3 at = terrain.transform.position, size = old.size;
            float k = EterniusLevelScale.Factor, top = 0f;
            foreach (var f in _flights) top += Mathf.Max(0f, f.Rise);
            const int res = 513;
            var data = new TerrainData { heightmapResolution = res };
            data.size = new Vector3(size.x * k, size.y + top + 1f, size.z * k);
            var corner = new Vector3(at.x * k, at.y, at.z * k);

            var heights = new float[res, res];
            for (int j = 0; j < res; j++)
                for (int i = 0; i < res; i++)
                {
                    float u = i / (res - 1f), v = j / (res - 1f);
                    float h = old.GetInterpolatedHeight(u, v) + Height(corner.x + u * data.size.x, corner.z + v * data.size.z);
                    heights[j, i] = Mathf.Clamp01(h / data.size.y);
                }
            data.SetHeights(0, 0, heights);

            data.terrainLayers = old.terrainLayers;
            int aw = old.alphamapWidth, ah = old.alphamapHeight, layers = old.alphamapLayers;
            data.alphamapResolution = aw;
            var paint = old.GetAlphamaps(0, 0, aw, ah);
            const int rockLayer = 2; // cliff rock
            if (layers > rockLayer)
                for (int j = 0; j < ah; j++)
                    for (int i = 0; i < aw; i++)
                    {
                        float u = i / (aw - 1f), v = j / (ah - 1f);
                        float rock = Mathf.Clamp01((data.GetSteepness(u, v) - 34f) / 14f);
                        if (rock <= 0f) continue;
                        for (int l = 0; l < layers; l++) paint[j, i, l] *= 1f - rock;
                        paint[j, i, rockLayer] += rock;
                    }
            data.SetAlphamaps(0, 0, paint);

            if (old.detailPrototypes.Length > 0 && old.detailWidth > 0)
            {
                data.SetDetailResolution(old.detailResolution, Mathf.Max(8, old.detailResolutionPerPatch));
                data.detailPrototypes = old.detailPrototypes;
                for (int l = 0; l < old.detailPrototypes.Length; l++)
                    data.SetDetailLayer(0, 0, l, old.GetDetailLayer(0, 0, old.detailWidth, old.detailHeight, l));
            }

            terrain.terrainData = data;
            terrain.transform.position = corner;
            var collider = terrain.GetComponent<TerrainCollider>();
            if (collider != null) collider.terrainData = data;
        }

        /// <summary>For levels whose ground is a mesh: swaps it for a finer one raised to the level's heights.</summary>
        public MeshCollider ShapeMesh(Transform ground)
        {
            var old = ground.GetComponentsInChildren<MeshCollider>();
            if (old.Length == 0) return null;
            Physics.SyncTransforms();
            var bounds = old[0].bounds;
            foreach (var c in old) bounds.Encapsulate(c.bounds);
            const int res = 385;
            var verts = new Vector3[res * res];
            var uvs = new Vector2[res * res];
            float last = bounds.min.y;
            for (int j = 0; j < res; j++)
                for (int i = 0; i < res; i++)
                {
                    float x = Mathf.Lerp(bounds.min.x + 0.01f, bounds.max.x - 0.01f, i / (res - 1f));
                    float z = Mathf.Lerp(bounds.min.z + 0.01f, bounds.max.z - 0.01f, j / (res - 1f));
                    var ray = new Ray(new Vector3(x, bounds.max.y + 5f, z), Vector3.down);
                    foreach (var c in old)
                        if (c.Raycast(ray, out var hit, bounds.size.y + 20f)) { last = hit.point.y; break; }
                    verts[j * res + i] = ground.InverseTransformPoint(new Vector3(x, last + Height(x, z), z));
                    uvs[j * res + i] = new Vector2(x, z) / 6f;
                }
            var tris = new int[(res - 1) * (res - 1) * 6];
            int t = 0;
            for (int j = 0; j < res - 1; j++)
                for (int i = 0; i < res - 1; i++)
                {
                    int a = j * res + i;
                    tris[t++] = a; tris[t++] = a + res; tris[t++] = a + 1;
                    tris[t++] = a + 1; tris[t++] = a + res; tris[t++] = a + res + 1;
                }
            var mesh = new Mesh { name = "RaisedGround", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            foreach (var r in ground.GetComponentsInChildren<Renderer>()) r.enabled = false;
            foreach (var c in old) Object.DestroyImmediate(c); // the dresser takes the first collider it finds
            var collider = ground.gameObject.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            return collider;
        }

        /// <summary>Stone steps and kerbs where the road changes height, and boulders against the cliffs.</summary>
        public void Dress(Transform level, Collider ground, Core.EterniusAssetCatalog catalog, int number)
        {
            var root = new GameObject("Elevation").transform;
            root.SetParent(level, false);
            float Ground(Vector2 p) => ground != null && ground.Raycast(new Ray(new Vector3(p.x, 80f, p.y), Vector3.down), out var hit, 200f) ? hit.point.y : Height(p.x, p.y);

            var rocks = new List<GameObject>();
            for (int i = 1; i <= 3; i++)
                if (catalog != null && catalog.GetPrefab($"Packs/QuaterniusNature/Rock_Medium_{i}.gltf") is GameObject r) rocks.Add(r);
            var rubble = new List<(Vector2 at, float low)>();
            var iron = Stone(null, null, new Color(0.09f, 0.08f, 0.08f));
            iron.SetFloat("_Metallic", 0.8f);
            iron.SetFloat("_Smoothness", 0.45f);
            var steps = new EterniusBoxes();
            var kerbs = new EterniusBoxes();
            foreach (var f in _flights)
            {
                int n = Mathf.Max(4, Mathf.RoundToInt(Mathf.Abs(f.Rise) / 0.28f));
                float run = (f.To - f.From) / n;
                for (int i = 0; i < n; i++)
                {
                    float mid = f.From + (i + 0.5f) * run;
                    Spot(mid, out var p, out var dir);
                    var turn = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.y));
                    float y = Ground(p) + Mathf.Abs(f.Rise) / n * 0.5f; // the tread sits level with the upper half of its step
                    steps.Box(new Vector3(p.x, y - 0.3f, p.y), new Vector3(RoadHalf * 2f, 0.62f, run + 0.04f), turn);
                    var across = new Vector2(-dir.y, dir.x);
                    foreach (float hand in new[] { 1f, -1f })
                    {
                        var edge = p + across * (hand * (RoadHalf + 0.35f));
                        float beside = Ground(p + across * (hand * (RoadHalf + 1.6f)));
                        float bottom = Mathf.Min(y, beside) - 0.5f, top = Mathf.Max(y, beside) + 0.6f;
                        kerbs.Box(new Vector3(edge.x, (bottom + top) * 0.5f, edge.y), new Vector3(0.7f, top - bottom, run + 0.06f), turn);
                        if (i == 0 || i == n - 1)
                        {
                            kerbs.Box(new Vector3(edge.x, top + 0.45f, edge.y), new Vector3(1.05f, 1.5f, 1.05f), turn);
                            kerbs.Box(new Vector3(edge.x, top + 1.33f, edge.y), new Vector3(1.3f, 0.28f, 1.3f), turn);
                            FireBowl(root, new Vector3(edge.x, top + 1.47f, edge.y), iron);
                        }
                    }
                }
                Walls((f.From + f.To) * 0.5f, Mathf.Sign(f.Rise), kerbs, Ground, rubble);
            }
            var stone = catalog != null ? catalog.GetTexture("Textures/Surfaces/rock.png") : null;
            var normal = catalog != null ? catalog.GetTexture("Textures/Surfaces/rock_normal.png") : null;
            steps.Attach(root, "Steps", Stone(stone, normal, number == 1 ? new Color(0.72f, 0.68f, 0.62f) : Color.Lerp(EterniusLevelThemes.For(number).Path, new Color(0.7f, 0.68f, 0.66f), 0.4f)));
            kerbs.Attach(root, "Kerbs", Stone(stone, normal, number == 1 ? new Color(0.46f, 0.44f, 0.43f) : Color.Lerp(EterniusLevelThemes.For(number).Rock, new Color(0.45f, 0.45f, 0.46f), 0.35f)));

            if (rocks.Count == 0) return;
            var random = new System.Random(71);
            foreach (var (at, low) in rubble)
                Boulder(rocks, random, root, new Vector3(at.x, low - 0.15f, at.y), Vector3.one * (0.22f + (float)random.NextDouble() * 0.3f));
            float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            foreach (var p in _b) { minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); minZ = Mathf.Min(minZ, p.y); maxZ = Mathf.Max(maxZ, p.y); }
            for (float x = minX - 30f; x < maxX + 30f; x += 2.3f)
                for (float z = minZ - 30f; z < maxZ + 30f; z += 2.3f)
                {
                    float dx = Height(x + 1.2f, z) - Height(x - 1.2f, z), dz = Height(x, z + 1.2f) - Height(x, z - 1.2f);
                    float drop = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz));
                    if (drop < 1.4f) continue;
                    var spot = new Vector2(x + (float)random.NextDouble() - 0.5f, z + (float)random.NextDouble() - 0.5f);
                    Nearest(spot, out float fromRoad);
                    if (fromRoad < RoadHalf + 12f) continue;
                    Boulder(rocks, random, root, new Vector3(spot.x, Ground(spot) - 0.9f - drop * 0.2f, spot.y),
                        new Vector3(0.85f, 0.5f + drop * 0.22f, 0.85f) * (0.8f + (float)random.NextDouble() * 0.5f));
                }
        }

        // A stone retaining wall running out from each side of a stair, along the edge of the higher ground.
        private void Walls(float along, float uphill, EterniusBoxes stone, System.Func<Vector2, float> ground, List<(Vector2 at, float low)> rubble)
        {
            Spot(along, out var p, out var dir);
            var across = new Vector2(-dir.y, dir.x);
            var turn = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.y));
            var random = new System.Random((int)(along * 10f));
            foreach (float hand in new[] { 1f, -1f })
                for (float out_ = RoadHalf + 0.9f; out_ < RoadHalf + 12f; out_ += 1.5f)
                {
                    var at = p + across * (hand * (out_ + 0.75f));
                    float low = ground(at - dir * (uphill * 1.4f)), high = ground(at + dir * (uphill * 1.4f));
                    Nearest(at, out float fromRoad);
                    if (high - low < 0.9f || fromRoad < RoadHalf) continue;
                    var face = at - dir * (uphill * 0.55f);
                    float bottom = low - 0.5f, top = high + 0.15f;
                    int courses = Mathf.Max(1, Mathf.RoundToInt((top - bottom) / 0.75f));
                    float tall = (top - bottom) / courses;
                    for (int c = 0; c < courses; c++)
                    {
                        float jut = (float)random.NextDouble() * 0.16f;
                        stone.Box(new Vector3(face.x, bottom + (c + 0.5f) * tall, face.y), new Vector3(1.46f, tall - 0.05f, 0.9f + jut), turn);
                    }
                    stone.Box(new Vector3(face.x, top + 0.16f, face.y), new Vector3(1.52f, 0.32f, 1.25f), turn);
                    int block = Mathf.RoundToInt((out_ - RoadHalf - 0.9f) / 1.5f);
                    if (block % 3 == 2) // a buttress with a cap, so the wall isn't one flat face
                    {
                        var foot = face - dir * (uphill * 0.62f);
                        stone.Box(new Vector3(foot.x, (bottom + top) * 0.5f - 0.15f, foot.y), new Vector3(0.85f, top - bottom - 0.3f, 0.6f), turn);
                        stone.Box(new Vector3(foot.x, top - 0.25f, foot.y), new Vector3(1.05f, 0.24f, 0.8f), turn);
                    }
                    else if (random.NextDouble() < 0.55)
                        rubble.Add((face - dir * (uphill * 0.75f) + across * (hand * ((float)random.NextDouble() - 0.5f)), low));
                }
        }

        /// <summary>Takes plants, rocks and clutter off the stairs once all the scenery is down.</summary>
        public void ClearStairs(Transform level)
        {
            var doomed = new List<GameObject>();
            void Sweep(Transform group)
            {
                if (group == null) return;
                foreach (Transform item in group)
                {
                    var at = new Vector2(item.position.x, item.position.z);
                    float along = Nearest(at, out float d);
                    if (d > RoadHalf) continue;
                    foreach (var f in _flights)
                        if (along > f.From - 1f && along < f.To + 1f) { doomed.Add(item.gameObject); break; }
                }
            }
            Sweep(level.Find("Foliage"));
            Sweep(level.Find("Clutter"));
            Sweep(level.Find("Trees"));
            var dressed = GameObject.Find("DressedScenery");
            Sweep(dressed != null ? dressed.transform : null);
            var scenery = GameObject.Find("Level1Scenery");
            Sweep(scenery != null ? scenery.transform : null);
            foreach (var item in doomed) item.SetActive(false);
        }

        private static void FireBowl(Transform root, Vector3 at, Material iron)
        {
            var bowl = new GameObject("FireBowl").transform;
            bowl.SetParent(root, false);
            bowl.position = at;
            foreach (var (height, width, tall) in new[] { (0.1f, 0.45f, 0.1f), (0.3f, 0.85f, 0.13f) })
            {
                var part = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.Destroy(part.GetComponent<Collider>());
                part.transform.SetParent(bowl, false);
                part.transform.localPosition = Vector3.up * height;
                part.transform.localScale = new Vector3(width, tall, width);
                part.GetComponent<Renderer>().sharedMaterial = iron;
            }
            Gameplay.EterniusVFX.AttachTorchFlame(bowl, Vector3.up * 0.55f, true, 8f, new Color(1f, 0.36f, 0.05f));
        }

        private static GameObject Boulder(List<GameObject> rocks, System.Random random, Transform root, Vector3 at, Vector3 scale)
        {
            var rock = Object.Instantiate(rocks[random.Next(rocks.Count)], root);
            rock.transform.position = at;
            rock.transform.rotation = Quaternion.Euler((float)random.NextDouble() * 20f - 10f, (float)random.NextDouble() * 360f, (float)random.NextDouble() * 20f - 10f);
            rock.transform.localScale = scale;
            foreach (var c in rock.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            return rock;
        }

        private void Spot(float along, out Vector2 point, out Vector2 dir)
        {
            int i = _a.Count - 1;
            while (i > 0 && _start[i] > along) i--;
            dir = (_b[i] - _a[i]).normalized;
            point = _a[i] + dir * (along - _start[i]);
        }

        private static Material Stone(Texture2D tex, Texture2D normal, Color tint)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            if (tex != null) mat.SetTexture("_BaseMap", tex);
            if (normal != null) { mat.SetTexture("_BumpMap", normal); mat.EnableKeyword("_NORMALMAP"); }
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Smoothness", 0.1f);
            return mat;
        }
    }
}
