using System.Collections.Generic;
using Eternius.Data;
using UnityEngine;

namespace Eternius.World
{
    /// <summary>
    /// A level made of square terrain tiles set edge to edge, walked along the paths drawn on them.
    /// Each tile gets a smooth walking surface read from its own top, blocks where its trunks and
    /// rocks stand, and an invisible wall along any side with no neighbour.
    /// </summary>
    public static class EterniusTileLevel
    {
        private const int Cells = 40;

        public static void Build(EterniusLevelLoader loader, LevelData data)
        {
            if (data?.tiles == null || data.tiles.Count == 0) return;
            var root = new GameObject("Tiles");
            root.transform.SetParent(loader.transform, false);
            var planted = GameObject.Find("Level1Scenery"); // saved in the scene for level one
            if (planted != null && Application.isPlaying) planted.SetActive(false);

            var centres = new List<Vector3>();
            foreach (var t in data.tiles) centres.Add(EterniusCoords.ToUnityPos(t.posMeters));
            for (int i = 0; i < data.tiles.Count; i++) Tile(loader, root.transform, data, i, centres);
            if (data.portals != null && Application.isPlaying)
                foreach (var p in data.portals) EterniusTilePortal.Spawn(root.transform, p, loader);
            if (!Application.isPlaying) return;
            var tiles = new List<Transform>();
            for (int i = 0; i < data.tiles.Count; i++) tiles.Add(root.transform.Find($"Tile_{i}"));
            var others = new List<Transform>();
            foreach (Transform child in root.transform) if (!tiles.Contains(child)) others.Add(child);
            root.AddComponent<EterniusOneRoom>().Init(centres, tiles, others, data.tileSizeMeters);
        }

        private static void Tile(EterniusLevelLoader loader, Transform root, LevelData data, int index, List<Vector3> centres)
        {
            var spec = data.tiles[index];
            var prefab = loader.catalog.GetPrefab(spec.model);
            if (prefab == null) { Debug.LogError($"[EterniusTileLevel] Missing tile {spec.model}"); return; }
            float width = data.tileSizeMeters * (spec.grow > 0f ? spec.grow : 1f);
            var centre = centres[index];

            var holder = new GameObject($"Tile_{index}");
            holder.transform.SetParent(root, false);
            var model = Object.Instantiate(prefab, holder.transform);
            model.transform.localPosition = Vector3.zero;

            // Tripo tiles come out turned: square them up to the grid, then turn by whole quarters
            if (spec.skew != null && spec.skew.Length == 2) Reshape(model, p => new Vector3(p.x + spec.skew[0] * p.z, p.y, p.z + spec.skew[1] * p.x));
            var verts = Vertices(model);
            float square = spec.round > 0f ? 0f : Squared(verts); // a round piece has no sides to line up
            model.transform.rotation = Quaternion.Euler(0f, square + spec.rotYDeg, 0f);
            verts = Vertices(model);
            var bounds = Bounds(verts);
            float scale = width * 1.09f / Mathf.Max(bounds.size.x, bounds.size.z); // a slight overlap hides the joins
            model.transform.localScale *= scale;

            // the volcano was painted nearly black, so its rock is lifted enough to see where you are standing
            bool dark = string.IsNullOrEmpty(spec.tint) && spec.model != null && spec.model.Contains("arena_volcano");
            if (dark || !string.IsNullOrEmpty(spec.tint))
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                {
                    var block = new MaterialPropertyBlock();
                    var wash = dark ? new Color(1.9f, 1.75f, 1.7f) : EterniusCoords.ParseHex(spec.tint, Color.white);
                    block.SetColor("baseColorFactor", wash);
                    block.SetColor("_BaseColor", wash);
                    r.SetPropertyBlock(block);
                }

            var solid = new List<MeshCollider>();
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
            {
                var c = filter.gameObject.AddComponent<MeshCollider>();
                c.sharedMesh = filter.sharedMesh;
                solid.Add(c);
            }
            bounds = Bounds(Vertices(model));
            model.transform.position += new Vector3(centre.x - bounds.center.x, 0f, centre.z - bounds.center.z);
            Physics.SyncTransforms();

            // the walking level is the middle height of the open top
            bounds = Bounds(Vertices(model));
            var heights = new List<float>();
            for (int j = 4; j <= Cells - 4; j += 2)
                for (int i = 4; i <= Cells - 4; i += 2)
                    if (spec.floorMiddle && (Mathf.Abs(i - Cells / 2) > Cells / 6 || Mathf.Abs(j - Cells / 2) > Cells / 6)) continue;
                    else if (Down(solid, Node(centre, width, i, j), bounds.max.y + 1f, out float y)) heights.Add(y);
            heights.Sort();
            float level = heights.Count > 0 ? heights[heights.Count * 2 / 5] : bounds.center.y;
            model.transform.position += Vector3.up * (centre.y - level + (index % 2) * 0.015f);
            Physics.SyncTransforms();

            var doors = Doors(data, centres, index, width);
            if (spec.arena) Arena(holder.transform, model, centre, spec.round * width, !spec.floorMiddle);
            if (doors.Count > 0) Reshape(model, p => // nothing of this place may stand in the next one, or in the way through
            {
                foreach (var d in doors)
                {
                    var o = p - centre;
                    float along = Vector3.Dot(o, d.way), across = Mathf.Abs(Vector3.Dot(o, d.side));
                    if (new Vector2(along - d.apart, across).magnitude < d.radius + 1.5f) return new Vector3(p.x, Mathf.Min(p.y, centre.y - 1.6f), p.z);
                    if (!d.first && across < Gap - 0.1f && along > spec.round * width - 2.5f && along < d.apart) return new Vector3(p.x, Mathf.Min(p.y, centre.y - 0.06f), p.z);
                    if (d.way.z < -0.5f && along > 0f && o.y > 0.3f) // this wall stands between the two places: low beside the opening
                        p.y = centre.y + Mathf.Lerp(o.y, 0.3f + (o.y - 0.3f) * 0.05f, Mathf.InverseLerp(Gap + 8f, Gap + 3f, across));
                    // what leans over the camera's side of the way through is brought down, so it never hides it
                    float lean = Mathf.InverseLerp(16f, 9f, Mathf.Abs(along - d.apart * 0.5f)) * Mathf.InverseLerp(-Gap + 1f, -Gap - 1f, o.z);
                    if (Mathf.Abs(d.way.x) > 0.5f && lean > 0f && o.y > 0.3f) p.y = centre.y + Mathf.Lerp(o.y, 0.3f + (o.y - 0.3f) * 0.03f, lean);
                }
                return p;
            });
            if (doors.Count > 0) Cut(model, p => // and no slab may still hang across it
            {
                if (p.y < centre.y + 0.2f) return false;
                foreach (var d in doors)
                {
                    var o = p - centre;
                    float along = Vector3.Dot(o, d.way), across = Mathf.Abs(Vector3.Dot(o, d.side));
                    if (new Vector2(along - d.apart, across).magnitude < d.radius - 0.3f) return true;
                    if (!d.first && across < Gap - 0.1f && along > spec.round * width - 3f && along < d.apart) return true;
                }
                return false;
            });
            if (spec.floorMiddle) // an indoor room: hang a warm lamp over it
            {
                var lamp = new GameObject("RoomLamp").AddComponent<Light>();
                lamp.transform.SetParent(holder.transform, false);
                lamp.transform.position = centre + Vector3.up * (11f * EterniusLevelScale.Wider);
                lamp.color = new Color(1f, 0.78f, 0.5f);
                lamp.range = width * 0.9f;
                lamp.intensity = 90f * EterniusLevelScale.Wider * EterniusLevelScale.Wider;
                lamp.gameObject.AddComponent<EterniusRoomView>().radius = spec.round * width + 4f;
            }

            var ground = new float[Cells + 1, Cells + 1];
            for (int j = 0; j <= Cells; j++)
                for (int i = 0; i <= Cells; i++)
                    ground[i, j] = Down(solid, Node(centre, width, i, j), centre.y + 0.9f, out float y)
                        ? Mathf.Clamp(y - centre.y, -0.45f, 0.45f) : 0f;
            void Level() // the way through is flat, and the floor stops short of the next place
            {
                foreach (var d in doors)
                    for (int j = 0; j <= Cells; j++)
                        for (int i = 0; i <= Cells; i++)
                        {
                            var o = Node(centre, width, i, j) - centre;
                            float along = Vector3.Dot(o, d.way), across = Mathf.Abs(Vector3.Dot(o, d.side));
                            if (new Vector2(along - d.apart, across).magnitude < d.radius + 0.5f) ground[i, j] = -1.5f;
                            else if (across < Gap + 1.5f && along > spec.round * width - 3f) ground[i, j] = 0f;
                        }
            }
            Level();
            for (int pass = 0; pass < 2; pass++) ground = Smoothed(ground);
            Level();

            // trunks and large rocks: anything of the model standing between knee and head height
            var blocked = new bool[Cells, Cells];
            foreach (var v in Vertices(model))
            {
                float up = v.y - centre.y;
                if (up < 1.5f || up > 2.6f) continue;
                int i = Mathf.FloorToInt((v.x - centre.x + width * 0.5f) / width * Cells);
                int j = Mathf.FloorToInt((v.z - centre.z + width * 0.5f) / width * Cells);
                if (i >= 0 && i < Cells && j >= 0 && j < Cells) blocked[i, j] = true;
            }

            if (spec.dress) Dress(loader, holder.transform, solid, centre, width, index);
            foreach (var c in solid) { c.enabled = false; Drop(c); } // only used to read the top

            // a sloping tile is lifted more the further up it you go, so trunks and cliffs stay upright
            var heading = Quaternion.Euler(0f, spec.climb, 0f) * Vector3.forward;
            float Lift(Vector3 p) => spec.rise * Mathf.Clamp01(Vector3.Dot(p - centre, heading) / width + 0.5f);
            if (spec.rise != 0f) Reshape(model, p => new Vector3(p.x, p.y + Lift(p), p.z));

            Walk(holder.transform, centre, width, ground, Lift);
            Blocks(holder.transform, centre, width, blocked, Lift);
            if (spec.round > 0f) Ring(holder.transform, centre, spec.round * width, doors);
            foreach (var d in doors) if (d.first) Passage(loader, holder.transform, centre, spec.round * width, d);
            if (spec.round > 0f && !string.IsNullOrEmpty(spec.wall)) EterniusElementWall.Build(loader, holder.transform, centre, spec.round * width, spec.wall, !spec.arena, doors);
            else Sides(holder.transform, centre, width, centres, index, spec.rise);
        }

        /// <summary>A way through from one round place into the one beside it.</summary>
        public struct Door
        {
            public Vector3 way, side; // towards the other place, and across the gap
            public float apart, radius; // to its middle, and how far it reaches
            public bool first; // each way through is built once
        }

        public const float Gap = 5f; // half the width of a way through

        private static List<Door> Doors(LevelData data, List<Vector3> centres, int index, float width)
        {
            var doors = new List<Door>();
            for (int k = 0; k < data.tiles.Count; k++)
            {
                if (k == index || (data.tiles[index].joins != k + 1 && data.tiles[k].joins != index + 1)) continue;
                var to = centres[k] - centres[index];
                to.y = 0f;
                var way = to.normalized;
                doors.Add(new Door { way = way, side = Vector3.Cross(Vector3.up, way), apart = to.magnitude, radius = data.tiles[k].round * width, first = index < k });
            }
            return doors;
        }

        // The floor, sides and broken gateway between two places that touch.
        private static void Passage(EterniusLevelLoader loader, Transform parent, Vector3 centre, float radius, Door d)
        {
            var root = new GameObject("Passage").transform;
            root.SetParent(parent, false);
            float from = radius - 0.5f, to = d.apart - d.radius + 2f, length = to - from;
            var middle = centre + d.way * (from + to) * 0.5f;
            var turn = Quaternion.LookRotation(d.way);

            var stone = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            stone.SetColor("_BaseColor", new Color(0.55f, 0.62f, 0.36f));
            stone.SetFloat("_Smoothness", 0.1f);
            var face = loader.catalog.GetTexture("Textures/Surfaces/tile.png") ?? loader.catalog.GetTexture("Textures/Surfaces/rock.png");
            if (face != null) { stone.SetTexture("_BaseMap", face); stone.SetTextureScale("_BaseMap", new Vector2(2f, 2f)); }
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Floor";
            floor.transform.SetParent(root, false);
            floor.transform.SetPositionAndRotation(middle + Vector3.down * 0.5f, turn);
            floor.transform.localScale = new Vector3(Gap * 2f + 1.5f, 1f, length);
            floor.GetComponent<Renderer>().sharedMaterial = stone;

            foreach (float s in new[] { -1f, 1f })
            {
                var edge = new GameObject("Edge");
                edge.transform.SetParent(root, false);
                edge.transform.SetPositionAndRotation(middle + d.side * (s * (Gap + 0.5f)) + Vector3.up * 2f, turn);
                edge.AddComponent<BoxCollider>().size = new Vector3(0.8f, 6f, length + 1f);

                // a pillar each side where it comes out; the pair nearest the camera is broken off low
                bool near = (d.side * s).z < -0.5f;
                foreach (float end in new[] { to - 1.2f })
                    Stand(loader, root, stone, near ? "Models/Scenery/column_v2.glb" : "Models/Scenery/column_v0.glb",
                        centre + d.way * end + d.side * (s * (Gap + 0.9f)), near ? 2.6f : 6.5f, end * 37f);
            }
        }

        private static void Stand(EterniusLevelLoader loader, Transform parent, Material stone, string model, Vector3 at, float tall, float turn)
        {
            var prefab = loader.catalog.GetPrefab(model);
            if (prefab == null) { Debug.LogError($"[EterniusTileLevel] Missing piece {model}"); return; }
            var go = Object.Instantiate(prefab, parent);
            foreach (var c in go.GetComponentsInChildren<Collider>()) Drop(c);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var all = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < all.Length; i++) all[i] = stone;
                r.sharedMaterials = all;
            }
            var b = Bounds(Vertices(go));
            var k = go.transform.localScale * (tall / Mathf.Max(0.01f, b.size.y));
            go.transform.localScale = new Vector3(k.x * 1.5f, k.y, k.z * 1.5f); // stout, to match the ruins
            go.transform.rotation = Quaternion.Euler(0f, turn, 0f) * go.transform.rotation;
            b = Bounds(Vertices(go));
            go.transform.position += at - new Vector3(b.center.x, b.min.y + 0.15f, b.center.z);
        }

        // Anything standing in the fighting space is pressed flat, the rim nearest the camera is lowered so it
        // never hides the fight, and a dark slab underneath fills any hole the model came with.
        private static void Arena(Transform parent, GameObject model, Vector3 centre, float radius, bool reshape)
        {
            if (reshape) Reshape(model, p => // indoor rooms keep their shelves and balcony
            {
                float up = p.y - centre.y;
                if (up <= 0.45f) return p;
                float dx = p.x - centre.x, dz = p.z - centre.z;
                if (dx * dx + dz * dz < radius * radius) return new Vector3(p.x, centre.y + 0.05f, p.z);
                float near = Mathf.InverseLerp(-radius * 0.2f, -radius * 0.75f, dz);
                return new Vector3(p.x, centre.y + up * Mathf.Lerp(1f, 0.22f, near), p.z);
            });

            var slab = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            slab.name = "Slab";
            Object.DestroyImmediate(slab.GetComponent<Collider>()); // at once: its capsule is a dome as wide as the room
            slab.transform.SetParent(parent, false);
            slab.transform.position = centre + Vector3.down * 0.75f;
            slab.transform.localScale = new Vector3(radius * 2f, 0.1f, radius * 2f);
            var dark = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            dark.SetColor("_BaseColor", new Color(0.09f, 0.07f, 0.08f));
            dark.SetFloat("_Smoothness", 0.05f);
            slab.GetComponent<Renderer>().sharedMaterial = dark;
        }

        // Takes out every face that passes through the given space.
        private static void Cut(GameObject model, System.Func<Vector3, bool> inside)
        {
            const int steps = 6;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = Object.Instantiate(filter.sharedMesh);
                var matrix = filter.transform.localToWorldMatrix;
                var v = mesh.vertices;
                for (int i = 0; i < v.Length; i++) v[i] = matrix.MultiplyPoint3x4(v[i]);
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var tris = mesh.GetTriangles(s);
                    var kept = new List<int>(tris.Length);
                    for (int i = 0; i < tris.Length; i += 3)
                    {
                        Vector3 a = v[tris[i]], b = v[tris[i + 1]], c = v[tris[i + 2]];
                        bool hit = false;
                        for (int m = 0; m <= steps && !hit; m++)
                            for (int n = 0; n <= steps - m && !hit; n++)
                                hit = inside(a + (b - a) * (m / (float)steps) + (c - a) * (n / (float)steps));
                        if (hit) continue;
                        kept.Add(tris[i]); kept.Add(tris[i + 1]); kept.Add(tris[i + 2]);
                    }
                    mesh.SetTriangles(kept, s);
                }
                filter.sharedMesh = mesh;
            }
        }

        private static void Reshape(GameObject model, System.Func<Vector3, Vector3> move)
        {
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = Object.Instantiate(filter.sharedMesh);
                var matrix = filter.transform.localToWorldMatrix;
                var back = matrix.inverse;
                var v = mesh.vertices;
                for (int i = 0; i < v.Length; i++)
                {
                    v[i] = back.MultiplyPoint3x4(move(matrix.MultiplyPoint3x4(v[i])));
                }
                mesh.vertices = v;
                mesh.RecalculateBounds();
                filter.sharedMesh = mesh;
            }
        }

        private static Vector3 Node(Vector3 centre, float width, int i, int j) =>
            centre + new Vector3((i / (float)Cells - 0.5f) * width, 0f, (j / (float)Cells - 0.5f) * width);

        private static bool Down(List<MeshCollider> solid, Vector3 at, float from, out float y)
        {
            y = float.MinValue;
            var ray = new Ray(new Vector3(at.x, from, at.z), Vector3.down);
            foreach (var c in solid)
                if (c.Raycast(ray, out var hit, 200f) && hit.point.y > y) y = hit.point.y;
            return y > float.MinValue;
        }

        private static float[,] Smoothed(float[,] from)
        {
            var to = new float[Cells + 1, Cells + 1];
            for (int j = 0; j <= Cells; j++)
                for (int i = 0; i <= Cells; i++)
                {
                    float sum = 0f;
                    int n = 0;
                    for (int a = -1; a <= 1; a++)
                        for (int b = -1; b <= 1; b++)
                        {
                            int x = i + a, z = j + b;
                            if (x < 0 || z < 0 || x > Cells || z > Cells) continue;
                            sum += from[x, z];
                            n++;
                        }
                    to[i, j] = sum / n;
                }
            return to;
        }

        private static void Walk(Transform parent, Vector3 centre, float width, float[,] ground, System.Func<Vector3, float> lift)
        {
            var verts = new Vector3[(Cells + 1) * (Cells + 1)];
            var tris = new int[Cells * Cells * 6];
            int t = 0;
            for (int j = 0; j <= Cells; j++)
                for (int i = 0; i <= Cells; i++)
                {
                    var at = Node(centre, width, i, j);
                    verts[j * (Cells + 1) + i] = at + Vector3.up * (ground[i, j] + lift(at));
                }
            for (int j = 0; j < Cells; j++)
                for (int i = 0; i < Cells; i++)
                {
                    int a = j * (Cells + 1) + i, b = a + Cells + 1;
                    tris[t++] = a; tris[t++] = b; tris[t++] = a + 1;
                    tris[t++] = a + 1; tris[t++] = b; tris[t++] = b + 1;
                }
            var mesh = new Mesh { name = "Walk", vertices = verts, triangles = tris };
            mesh.RecalculateNormals();
            var go = new GameObject("Walk");
            go.transform.SetParent(parent, false);
            go.transform.position = Vector3.zero;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        private static void Blocks(Transform parent, Vector3 centre, float width, bool[,] blocked, System.Func<Vector3, float> lift)
        {
            float cell = width / Cells;
            for (int j = 0; j < Cells; j++)
                for (int i = 0; i < Cells; i++)
                {
                    if (!blocked[i, j]) continue;
                    int end = i;
                    while (end + 1 < Cells && blocked[end + 1, j]) end++;
                    var at = centre + new Vector3((i + end + 1) * 0.5f * cell - width * 0.5f, 1.5f, (j + 0.5f) * cell - width * 0.5f);
                    // as tall as needed to stay standing on the slope under it
                    float low = lift(at - Vector3.right * (end - i) * 0.5f * cell), high = lift(at + Vector3.right * (end - i) * 0.5f * cell);
                    at.y += (low + high) * 0.5f;
                    Box(parent, "Block", at, new Vector3((end - i + 1) * cell, 3f + Mathf.Abs(high - low), cell));
                    i = end;
                }
        }

        private static void Sides(Transform parent, Vector3 centre, float width, List<Vector3> centres, int index, float rise)
        {
            foreach (var side in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            {
                bool joined = false;
                for (int k = 0; k < centres.Count; k++)
                {
                    var gap = centres[k] - (centre + side * width); // tiles that climb sit at different heights
                    if (k != index && new Vector2(gap.x, gap.z).magnitude < width * 0.25f) joined = true;
                }
                if (joined) continue;
                var along = side.x != 0f ? new Vector3(0.6f, 6f + rise, width) : new Vector3(width, 6f + rise, 0.6f);
                Box(parent, "Edge", centre + side * (width * 0.5f - 0.9f) + Vector3.up * (2f + rise * 0.5f), along);
            }
        }

        // A stretched model looks soft up close, so real 3D plants and stones go on top of it.
        private static void Dress(EterniusLevelLoader loader, Transform parent, List<MeshCollider> solid, Vector3 centre, float width, int seed)
        {
            var root = new GameObject("Dressing").transform;
            root.SetParent(parent, false);
            var rng = new System.Random(7919 + seed);
            float Between(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            void Scatter(int count, float minOut, float minUp, float maxUp, float low, float high, params string[] names)
            {
                var prefabs = new List<GameObject>();
                foreach (var n in names) { var p = loader.catalog.GetPrefab(n); if (p != null) prefabs.Add(p); }
                if (prefabs.Count == 0) return;
                for (int made = 0, tries = 0; made < count && tries < count * 6; tries++)
                {
                    float x = Between(-0.5f, 0.5f) * width, z = Between(-0.5f, 0.5f) * width;
                    if (Mathf.Abs(x) < minOut) continue; // leave the path clear
                    var ray = new Ray(centre + new Vector3(x, 40f, z), Vector3.down);
                    bool found = false;
                    RaycastHit top = default;
                    foreach (var c in solid)
                        if (c.Raycast(ray, out var hit, 90f) && (!found || hit.point.y > top.point.y)) { top = hit; found = true; }
                    if (!found || top.normal.y < 0.55f) continue;
                    float up = top.point.y - centre.y;
                    if (up < minUp || up > maxUp) continue;

                    var go = Object.Instantiate(prefabs[rng.Next(prefabs.Count)], root);
                    var rs = go.GetComponentsInChildren<Renderer>();
                    if (rs.Length == 0) { Drop(go); continue; }
                    var b = rs[0].bounds;
                    foreach (var r in rs) b.Encapsulate(r.bounds);
                    float k = Between(low, high) / Mathf.Max(0.01f, b.size.y);
                    go.transform.localScale *= k;
                    go.transform.rotation = Quaternion.Euler(0f, Between(0f, 360f), 0f) * go.transform.rotation;
                    go.transform.position = top.point + Vector3.down * 0.05f;
                    foreach (var c in go.GetComponentsInChildren<Collider>()) Drop(c);
                    made++;
                }
            }

            const string N = "Packs/QuaterniusNature/";
            // the open floor: low enough that fighters stay easy to see
            Scatter(1100, 2.6f, -0.6f, 0.7f, 0.28f, 0.6f, N + "Grass_Common_Short.gltf", N + "Grass_Wispy_Short.gltf");
            Scatter(130, 3.5f, -0.6f, 0.7f, 0.45f, 0.8f, N + "Grass_Common_Tall.gltf", N + "Grass_Wispy_Tall.gltf", N + "Fern_1.gltf");
            Scatter(80, 2f, -0.6f, 0.7f, 0.08f, 0.22f, "Models/Props/rock_07.glb", "Models/Props/rock_09.glb");
            // the banks and hills
            Scatter(110, 9f, 0.8f, 12f, 0.7f, 1.6f, N + "Fern_1.gltf", N + "Grass_Common_Tall.gltf");
            Scatter(34, 10f, 0.6f, 12f, 0.6f, 2f, "Models/Props/rock_07.glb", "Models/Props/rock_09.glb", "Models/Props/namaqualand_boulder_03.glb");
            Scatter(5, 10f, 0.5f, 8f, 0.6f, 1.1f, "Models/Props/tree_stump_01.glb", "Models/Props/dead_tree_trunk.glb");
            Scatter(30, 13f, 2f, 12f, 3.5f, 7f, N + "Pine_1.gltf", N + "Pine_2.gltf", N + "Pine_3.gltf");
        }

        // an invisible wall all the way round a round piece
        private static void Ring(Transform parent, Vector3 centre, float radius, List<Door> doors)
        {
            const int parts = 36;
            for (int i = 0; i < parts; i++)
            {
                var turn = Quaternion.Euler(0f, i * 360f / parts, 0f);
                if (Open(turn * Vector3.forward * radius, doors, 0f)) continue;
                var go = new GameObject("Edge");
                go.transform.SetParent(parent, false);
                go.transform.SetPositionAndRotation(centre + turn * Vector3.forward * (radius + 0.3f) + Vector3.up * 2f, turn);
                go.AddComponent<BoxCollider>().size = new Vector3(2f * Mathf.PI * radius / parts + 0.4f, 6f, 0.6f);
            }
        }

        /// <summary>True where a way through leaves the wall open.</summary>
        public static bool Open(Vector3 out_, List<Door> doors, float extra)
        {
            if (doors != null)
                foreach (var d in doors)
                    if (Vector3.Dot(out_, d.way) > 0f && Mathf.Abs(Vector3.Dot(out_, d.side)) < Gap + extra) return true;
            return false;
        }

        private static void Box(Transform parent, string name, Vector3 at, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            go.AddComponent<BoxCollider>().size = size;
        }

        private static List<Vector3> Vertices(GameObject model)
        {
            var all = new List<Vector3>();
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh == null) continue;
                var matrix = filter.transform.localToWorldMatrix;
                foreach (var v in filter.sharedMesh.vertices) all.Add(matrix.MultiplyPoint3x4(v));
            }
            return all;
        }

        private static Bounds Bounds(List<Vector3> verts)
        {
            var b = new Bounds(verts.Count > 0 ? verts[0] : Vector3.zero, Vector3.zero);
            foreach (var v in verts) b.Encapsulate(v);
            return b;
        }

        // The turn that gives the tile its smallest footprint, which is the one that lines up its sides.
        private static float Squared(List<Vector3> verts)
        {
            float best = 0f, smallest = float.MaxValue;
            for (int a = -45; a < 45; a++)
            {
                var turn = Quaternion.Euler(0f, a, 0f);
                float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
                for (int i = 0; i < verts.Count; i += 3)
                {
                    var p = turn * verts[i];
                    x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x);
                    z0 = Mathf.Min(z0, p.z); z1 = Mathf.Max(z1, p.z);
                }
                float area = (x1 - x0) * (z1 - z0);
                if (area < smallest) { smallest = area; best = a; }
            }
            return best;
        }

        private static void Drop(Object o)
        {
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }
    }
}
