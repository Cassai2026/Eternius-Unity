using System.Collections;
using System.Collections.Generic;
using Eternius.Data;
using Eternius.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace Eternius.World
{
    /// <summary>
    /// Style-driven boss room builder: supports level 17's "hollow" (unchanged) as well as
    /// level 18 ("scales"), level 19 ("forge") and level 20 ("archive").
    /// </summary>
    public class EterniusCaveLevel : MonoBehaviour
    {
        public static EterniusCaveLevel Active { get; private set; }

        private readonly List<Object> _owned = new List<Object>();
        private readonly List<Transform> _beads = new List<Transform>();
        private readonly List<Transform> _ripples = new List<Transform>();
        private System.Random _random;
        private LevelData _data;
        private CaveStyle _style;
        private CaveRoomFeature _room;
        private float _radius;
        private float _entryWidth;
        private float _entryLength;
        private Vector3 _lair;
        private GameObject _waiting;
        private bool _phase2Triggered;
        private bool _phase2Subscribed;

        public string StyleName => _style?.Name ?? "hollow";
        public CaveStyle Style => _style;
        public float Radius => _radius;
        public float EntryWidth => _entryWidth;
        public float EntryLength => _entryLength;
        public Vector3 Lair => _lair;

        public static void Build(EterniusLevelLoader loader, LevelData data)
        {
            if (data?.cave == null) return;
            var root = new GameObject("Cave");
            root.transform.SetParent(loader.transform, false);
            var planted = GameObject.Find("Level1Scenery"); // saved in the scene for level one
            if (planted != null && Application.isPlaying) planted.SetActive(false);
            root.AddComponent<EterniusCaveLevel>().Make(data, loader.catalog);
        }

        internal float R(float a, float b) => a + (float)_random.NextDouble() * (b - a);
        internal void Track(Object o) { if (o != null) _owned.Add(o); }
        internal void SetWaiting(GameObject go) { _waiting = go; }

        /// <summary>Tips the hanging scales in Anubis's hall (-1 left, +1 right, 0 level).</summary>
        public void TipScales(int side, float duration) => _room?.TipScales(side, duration);

        private void Make(LevelData data, Core.EterniusAssetCatalog catalog)
        {
            Active = this;
            _data = data;
            _style = CaveStyle.For(data.cave.style);
            _random = new System.Random(_style.Seed);
            _radius = data.cave.radius > 1f ? data.cave.radius : 32f;
            _entryWidth = data.cave.entryWidth;
            _entryLength = data.cave.entryLength;
            _lair = EterniusCoords.ToUnityPos(data.bossCourt.posMeters);

            var floorMat = SurfaceLit(catalog, _style.FloorSurface, _style.FloorColor, _style.FloorSmoothness, _style.FloorBumpScale);
            var wallMat = SurfaceLit(catalog, _style.WallSurface, _style.WallColor, _style.WallSmoothness, 1f);

            if (_style.Name == "hollow")
            {
                // Level 17: exact original build path so nothing changes visually or mechanically
                var rock = catalog.GetTexture("Textures/Surfaces/rock.png");
                var normal = catalog.GetTexture("Textures/Surfaces/rock_normal.png");
                var spireMat = Lit(rock, normal, new Color(0.42f, 0.72f, 1.1f), 0.2f);
                FloorRound(floorMat, false);
                WallsHollow(wallMat);
                Spires(spireMat);
                Rocks(catalog);
                Strands();
                Rings();
                if (Application.isPlaying) WaitingHollow(catalog);
                return;
            }

            bool hasEntry = _entryWidth > 0.1f && _entryLength > 0.1f;

            if (_style.Outline == CaveOutline.Octagon)
                FloorOctagon(floorMat, hasEntry);
            else
                FloorRound(floorMat, hasEntry);

            if (hasEntry)
                FloorEntry(floorMat);

            if (_style.HasWalls)
            {
                if (_style.Outline == CaveOutline.Octagon)
                    WallsOctagon(wallMat, hasEntry);
                else
                    WallsDomeWithEntry(wallMat, hasEntry);
            }

            _room = _style.Name switch
            {
                "scales" => new ScalesRoom(),
                "forge" => new ForgeRoom(),
                "archive" => new ArchiveRoom(),
                _ => null,
            };
            _room?.Build(this, catalog);

            if (Application.isPlaying)
            {
                EterniusBoss.BossEnteredPhase2 += HandlePhase2;
                _phase2Subscribed = true;
            }
        }

        private void HandlePhase2(EterniusBoss boss)
        {
            if (_phase2Triggered || boss == null) return;
            _phase2Triggered = true;
            _room?.OnPhase2(boss);
        }

        // ---------------------------------------------------------------- shared floor & walls

        private void FloorRound(Material mat, bool hasEntry)
        {
            const int around = 64, out_ = 12;
            float visualRadius = _style.HasWalls ? _radius + 3f : _radius;
            var verts = new List<Vector3> { Vector3.zero };
            var uvs = new List<Vector2> { Vector2.zero };
            var tris = new List<int>();
            for (int r = 1; r <= out_; r++)
                for (int i = 0; i < around; i++)
                {
                    float a = i * Mathf.PI * 2f / around, d = visualRadius * r / out_;
                    var p = new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                    verts.Add(p);
                    uvs.Add(new Vector2(p.x, p.z) / _style.FloorTileScale);
                }
            for (int i = 0; i < around; i++) { tris.Add(0); tris.Add(1 + (i + 1) % around); tris.Add(1 + i); }
            for (int r = 1; r < out_; r++)
                for (int i = 0; i < around; i++)
                {
                    int a = 1 + (r - 1) * around + i, b = 1 + (r - 1) * around + (i + 1) % around;
                    int c = a + around, d = b + around;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(b); tris.Add(d); tris.Add(c);
                }
            Solid("Floor", verts, uvs, tris, mat, true);

            // the edge of the floor is as far as anyone can go
            const int sides = 48;
            if (!hasEntry)
            {
                float length = _radius * Mathf.PI * 2f / sides * 1.15f;
                for (int i = 0; i < sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    AddEdgeCollider(
                        new Vector3(Mathf.Cos(a) * (_radius + 0.5f), 2.5f, Mathf.Sin(a) * (_radius + 0.5f)),
                        Quaternion.Euler(0f, 90f - a * Mathf.Rad2Deg, 0f),
                        new Vector3(length, 5f, 1f));
                }
                return;
            }

            float hw = _entryWidth * 0.5f;
            float openHalfAngle = Mathf.Asin(Mathf.Clamp(hw / _radius, 0f, 0.9f));
            float startA = -Mathf.PI * 0.5f + openHalfAngle;
            float endA = Mathf.PI * 1.5f - openHalfAngle;
            float totalArc = endA - startA;
            float stepA = totalArc / sides;
            float segLen = _radius * stepA * 1.18f;
            for (int i = 0; i < sides; i++)
            {
                float a = startA + (i + 0.5f) * stepA;
                AddEdgeCollider(
                    new Vector3(Mathf.Cos(a) * (_radius + 0.5f), 2.5f, Mathf.Sin(a) * (_radius + 0.5f)),
                    Quaternion.Euler(0f, 90f - a * Mathf.Rad2Deg, 0f),
                    new Vector3(segLen, 5f, 1f));
            }
        }

        private void FloorOctagon(Material mat, bool hasEntry)
        {
            // Flat sides face N, NE, E, SE, S, SW, W, NW; apothem = _radius (centre to flat wall)
            const int sides = 8;
            float cornerRadius = (_radius + 1.5f) / Mathf.Cos(Mathf.PI / 8f);
            var verts = new List<Vector3> { Vector3.zero };
            var uvs = new List<Vector2> { Vector2.zero };
            var tris = new List<int>();
            const int rings = 6;
            for (int r = 1; r <= rings; r++)
            {
                float d = cornerRadius * r / rings;
                for (int i = 0; i < sides; i++)
                {
                    float a = (i + 0.5f) * Mathf.PI * 2f / sides;
                    var p = new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                    verts.Add(p);
                    uvs.Add(new Vector2(p.x, p.z) / _style.FloorTileScale);
                }
            }
            for (int i = 0; i < sides; i++) { tris.Add(0); tris.Add(1 + (i + 1) % sides); tris.Add(1 + i); }
            for (int r = 1; r < rings; r++)
                for (int i = 0; i < sides; i++)
                {
                    int a = 1 + (r - 1) * sides + i, b = 1 + (r - 1) * sides + (i + 1) % sides;
                    int c = a + sides, d = b + sides;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(b); tris.Add(d); tris.Add(c);
                }
            Solid("Floor", verts, uvs, tris, mat, true);

            float sideLen = 2f * _radius * Mathf.Tan(Mathf.PI / 8f);
            float hw = _entryWidth * 0.5f;
            for (int i = 0; i < sides; i++)
            {
                float midA = (i + 1f) * Mathf.PI * 2f / sides;
                bool southEdge = i == 5; // corners 5 (247.5°) -> 6 (292.5°), midA = 270° (-Z)
                if (southEdge && hasEntry)
                {
                    float sideHalf = sideLen * 0.5f;
                    float wing = Mathf.Max(0.5f, sideHalf - hw);
                    foreach (float s in new[] { -1f, 1f })
                    {
                        float cx = s * (hw + wing * 0.5f);
                        AddEdgeCollider(new Vector3(cx, 2.5f, -(_radius + 0.5f)), Quaternion.identity, new Vector3(wing + 0.6f, 5f, 1f));
                    }
                    continue;
                }
                var centre = new Vector3(Mathf.Cos(midA) * (_radius + 0.5f), 2.5f, Mathf.Sin(midA) * (_radius + 0.5f));
                AddEdgeCollider(centre, Quaternion.Euler(0f, 90f - midA * Mathf.Rad2Deg, 0f), new Vector3(sideLen + 1.0f, 5f, 1f));
            }
        }

        private void FloorEntry(Material mat)
        {
            float hw = _entryWidth * 0.5f;
            float visualHalfW = _style.HasWalls ? hw + 0.75f : hw;
            float zSouth = -_radius - _entryLength;
            float zJoin = _style.Outline == CaveOutline.Octagon
                ? -_radius
                : -Mathf.Sqrt(Mathf.Max(1f, _radius * _radius - hw * hw));
            float zNorth = zJoin + 2.5f; // slight overlap into arena for seamless walking & NavMesh
            float y = -0.004f; // avoid z-fighting with main floor

            var verts = new List<Vector3>
            {
                new Vector3(-visualHalfW, y, zSouth),
                new Vector3(visualHalfW, y, zSouth),
                new Vector3(visualHalfW, y, zNorth),
                new Vector3(-visualHalfW, y, zNorth),
            };
            var uvs = new List<Vector2>();
            foreach (var p in verts) uvs.Add(new Vector2(p.x, p.z) / _style.FloorTileScale);
            var tris = new List<int> { 0, 3, 2, 0, 2, 1 };
            Solid("EntryFloor", verts, uvs, tris, mat, true);

            // Side and back invisible walls around the entry
            float len = zJoin - zSouth + 0.8f;
            float midZ = (zSouth + zJoin) * 0.5f;
            AddEdgeCollider(new Vector3(-(hw + 0.5f), 2.5f, midZ), Quaternion.identity, new Vector3(1f, 5f, len));
            AddEdgeCollider(new Vector3(hw + 0.5f, 2.5f, midZ), Quaternion.identity, new Vector3(1f, 5f, len));
            AddEdgeCollider(new Vector3(0f, 2.5f, zSouth - 0.5f), Quaternion.identity, new Vector3(_entryWidth + 2f, 5f, 1f));
        }

        internal void AddEdgeCollider(Vector3 localPos, Quaternion localRot, Vector3 size)
        {
            var go = new GameObject("Edge");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.AddComponent<BoxCollider>().size = size;
        }

        // Exact Level 17 dome walls (unchanged)
        private void WallsHollow(Material mat)
        {
            const int around = 72;
            float[] reach = { 1.06f, 1.14f, 1.10f, 1.02f, 0.86f, 0.62f, 0.34f, 0.02f };
            float[] high = { -0.5f, 7f, 15f, 22f, 27f, 31f, 34f, 35f };
            var grid = new Vector3[reach.Length, around];
            for (int r = 0; r < reach.Length; r++)
                for (int i = 0; i < around; i++)
                {
                    float a = i * Mathf.PI * 2f / around;
                    float d = _radius * reach[r] + (r == 0 ? R(0f, 1.5f) : r < reach.Length - 1 ? R(-2.6f, 2.6f) : 0f);
                    grid[r, i] = new Vector3(Mathf.Cos(a) * d, high[r] + (r > 0 ? R(-1.4f, 1.4f) : 0f), Mathf.Sin(a) * d);
                }
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                int n = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                foreach (var p in new[] { a, b, c }) uvs.Add(new Vector2(Mathf.Atan2(p.z, p.x) * _radius, p.y + new Vector2(p.x, p.z).magnitude) / 11f);
                var inwards = new Vector3(0f, 8f, 0f) - (a + b + c) / 3f;
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), inwards) >= 0f) { tris.Add(n); tris.Add(n + 1); tris.Add(n + 2); }
                else { tris.Add(n); tris.Add(n + 2); tris.Add(n + 1); }
            }
            for (int r = 0; r < reach.Length - 1; r++)
                for (int i = 0; i < around; i++)
                {
                    int j = (i + 1) % around;
                    Tri(grid[r, i], grid[r, j], grid[r + 1, j]);
                    Tri(grid[r, i], grid[r + 1, j], grid[r + 1, i]);
                }
            var wall = Solid("Walls", verts, uvs, tris, mat, false);
            wall.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // Round domed cavern with an opening cut at the south for an ice split / corridor.
        // Single-sided facing inward so the camera can sit beyond the near wall and still see in.
        private void WallsDomeWithEntry(Material mat, bool hasEntry)
        {
            const int around = 72;
            float hScale = _style.CeilingHeight / 35f;
            float[] reach = { 1.05f, 1.12f, 1.08f, 1.00f, 0.84f, 0.60f, 0.32f, 0.02f };
            float[] high = { -0.5f, 7f * hScale, 15f * hScale, 22f * hScale, 27f * hScale, 31f * hScale, 34f * hScale, _style.CeilingHeight };
            var grid = new Vector3[reach.Length, around];
            for (int r = 0; r < reach.Length; r++)
                for (int i = 0; i < around; i++)
                {
                    float a = i * Mathf.PI * 2f / around;
                    float d = _radius * reach[r] + (r == 0 ? R(0f, 1.2f) : r < reach.Length - 1 ? R(-2.2f, 2.2f) : 0f);
                    grid[r, i] = new Vector3(Mathf.Cos(a) * d, high[r] + (r > 0 ? R(-1.1f, 1.1f) : 0f), Mathf.Sin(a) * d);
                }

            float hw = _entryWidth * 0.5f + 0.8f;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                int n = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                foreach (var p in new[] { a, b, c }) uvs.Add(new Vector2(Mathf.Atan2(p.z, p.x) * _radius, p.y + new Vector2(p.x, p.z).magnitude) / 11f);
                var inwards = new Vector3(0f, 8f, 0f) - (a + b + c) / 3f;
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), inwards) >= 0f) { tris.Add(n); tris.Add(n + 1); tris.Add(n + 2); }
                else { tris.Add(n); tris.Add(n + 2); tris.Add(n + 1); }
            }
            for (int r = 0; r < reach.Length - 1; r++)
                for (int i = 0; i < around; i++)
                {
                    int j = (i + 1) % around;
                    var mid = (grid[r, i] + grid[r, j] + grid[r + 1, j] + grid[r + 1, i]) * 0.25f;
                    // Leave a clean doorway opening in the bottom two rings facing south
                    if (hasEntry && r <= 1 && mid.z < -_radius * 0.7f && Mathf.Abs(mid.x) < hw) continue;
                    Tri(grid[r, i], grid[r, j], grid[r + 1, j]);
                    Tri(grid[r, i], grid[r + 1, j], grid[r + 1, i]);
                }
            var wall = Solid("Walls", verts, uvs, tris, mat, false);
            wall.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // Eight-sided buried temple walls + ceiling, single-sided facing inward with a south doorway.
        private void WallsOctagon(Material mat, bool hasEntry)
        {
            const int sides = 8;
            float wallApothem = _radius + 1.2f;
            float cornerR = wallApothem / Mathf.Cos(Mathf.PI / 8f);
            float h = _style.CeilingHeight;
            var corners = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / sides;
                corners[i] = new Vector3(Mathf.Cos(a) * cornerR, 0f, Mathf.Sin(a) * cornerR);
            }

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            void QuadInward(Vector3 bl, Vector3 br, Vector3 tr, Vector3 tl, Vector3 inwardRef)
            {
                int n = verts.Count;
                verts.Add(bl); verts.Add(br); verts.Add(tr); verts.Add(tl);
                float w = Vector3.Distance(bl, br) / 8f;
                float ht = Mathf.Abs(tr.y - bl.y) / 8f;
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(w, 0f)); uvs.Add(new Vector2(w, ht)); uvs.Add(new Vector2(0f, ht));
                var mid = (bl + br + tr + tl) * 0.25f;
                if (Vector3.Dot(Vector3.Cross(br - bl, tr - bl), inwardRef - mid) >= 0f)
                    tris.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
                else
                    tris.AddRange(new[] { n, n + 2, n + 1, n, n + 3, n + 2 });
            }

            var centerMid = new Vector3(0f, h * 0.5f, 0f);
            float hw = _entryWidth * 0.5f;
            const float doorH = 10f;

            for (int i = 0; i < sides; i++)
            {
                var a = corners[i];
                var b = corners[(i + 1) % sides];
                bool south = i == 5;
                if (south && hasEntry)
                {
                    // Split south wall into left panel, right panel, and lintel panel above doorway
                    float z = a.z;
                    float xMin = Mathf.Min(a.x, b.x);
                    float xMax = Mathf.Max(a.x, b.x);
                    QuadInward(new Vector3(xMin, -0.5f, z), new Vector3(-hw, -0.5f, z), new Vector3(-hw, h, z), new Vector3(xMin, h, z), centerMid);
                    QuadInward(new Vector3(hw, -0.5f, z), new Vector3(xMax, -0.5f, z), new Vector3(xMax, h, z), new Vector3(hw, h, z), centerMid);
                    QuadInward(new Vector3(-hw, doorH, z), new Vector3(hw, doorH, z), new Vector3(hw, h, z), new Vector3(-hw, h, z), centerMid);
                }
                else
                {
                    QuadInward(a + Vector3.down * 0.5f, b + Vector3.down * 0.5f, b + Vector3.up * h, a + Vector3.up * h, centerMid);
                }
            }

            // Coffered ceiling sloping slightly up toward centre
            var apex = new Vector3(0f, h + 2.5f, 0f);
            for (int i = 0; i < sides; i++)
            {
                var a = corners[i] + Vector3.up * h;
                var b = corners[(i + 1) % sides] + Vector3.up * h;
                int n = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(apex);
                uvs.Add(new Vector2(a.x, a.z) / 10f); uvs.Add(new Vector2(b.x, b.z) / 10f); uvs.Add(Vector2.zero);
                if (Vector3.Dot(Vector3.Cross(b - a, apex - a), Vector3.down) >= 0f)
                    tris.AddRange(new[] { n, n + 1, n + 2 });
                else
                    tris.AddRange(new[] { n, n + 2, n + 1 });
            }

            var wall = Solid("Walls", verts, uvs, tris, mat, false);
            wall.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // ---------------------------------------------------------------- hollow (level 17) pieces

        private void Spires(Material mat)
        {
            var root = new GameObject("CaveRocks").transform;
            root.SetParent(transform, false);
            for (int i = 0; i < 46; i++)
            {
                float a = R(0f, Mathf.PI * 2f);
                if (Mathf.Sin(a) < -0.35f) continue; // the near side stays clear for the camera
                float d = _radius + R(0.5f, 3.5f);
                Spire(root, mat, new Vector3(Mathf.Cos(a) * d, -0.5f, Mathf.Sin(a) * d), R(1f, 2.6f), R(4f, 13f));
            }
            for (int i = 0; i < 80; i++)
            {
                float a = R(0f, Mathf.PI * 2f), d = R(5f, _radius * 0.95f);
                float roof = d < _radius * 0.35f ? 34f : d < _radius * 0.62f ? 31f : d < _radius * 0.86f ? 27f : 23f;
                Spire(root, mat, new Vector3(Mathf.Cos(a) * d, roof + 1.5f, Mathf.Sin(a) * d), R(0.6f, 2f), -R(3f, 9f));
            }
        }

        internal void Spire(Transform parent, Material mat, Vector3 at, float wide, float tall)
        {
            const int sides = 7;
            var ring = new Vector3[2, sides];
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                var side = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                ring[0, i] = side * wide * R(0.8f, 1.25f);
                ring[1, i] = side * wide * R(0.3f, 0.55f) + Vector3.up * tall * R(0.45f, 0.65f);
            }
            var tip = new Vector3(R(-0.6f, 0.6f), tall, R(-0.6f, 0.6f));
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                int n = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                foreach (var p in new[] { a, b, c }) uvs.Add(new Vector2(p.x + p.z, p.y) / 4f);
                var mid = (a + b + c) / 3f;
                var outwards = new Vector3(mid.x, 0f, mid.z);
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), outwards) >= 0f) { tris.Add(n); tris.Add(n + 1); tris.Add(n + 2); }
                else { tris.Add(n); tris.Add(n + 2); tris.Add(n + 1); }
            }
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                Tri(ring[0, i], ring[0, j], ring[1, j]);
                Tri(ring[0, i], ring[1, j], ring[1, i]);
                Tri(ring[1, i], ring[1, j], tip);
            }
            var go = Solid("Spire", verts, uvs, tris, mat, false, parent);
            go.transform.localPosition = at;
        }

        private void Rocks(Core.EterniusAssetCatalog catalog)
        {
            var root = transform.Find("CaveRocks");
            string[] names = { "rock_07", "rock_09", "rock_face_01", "rock_face_02", "namaqualand_boulder_03" };
            var block = new MaterialPropertyBlock();
            var wash = new Color(1f, 1.8f, 3f);
            block.SetColor("_BaseColor", wash);
            block.SetColor("baseColorFactor", wash);
            for (int i = 0; i < 40; i++)
            {
                float a = i * Mathf.PI * 2f / 40f + R(-0.05f, 0.05f);
                var prefab = catalog.GetPrefab($"Models/Props/{names[i % names.Length]}.glb");
                if (prefab == null) continue;
                bool near = Mathf.Sin(a) < -0.35f;
                var go = Instantiate(prefab, root);
                var renderers = go.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0) continue;
                var bounds = renderers[0].bounds;
                foreach (var r in renderers) { bounds.Encapsulate(r.bounds); r.SetPropertyBlock(block); }
                float size = near ? R(2f, 3.5f) : R(5f, 10f);
                go.transform.localScale *= size / Mathf.Max(0.01f, Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z));
                go.transform.localRotation = Quaternion.Euler(0f, R(0f, 360f), 0f);
                go.transform.localPosition = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (_radius + (near ? 3f : 1.8f)) + Vector3.down * 0.4f;
                foreach (var c in go.GetComponentsInChildren<Collider>()) c.enabled = false;
            }
        }

        private void Strands()
        {
            var glow = Unlit(new Color(0.35f, 1.1f, 2.4f));
            var bright = Unlit(new Color(1.2f, 2.4f, 3.4f));
            for (int i = 0; i < 46; i++)
            {
                float a = R(0f, Mathf.PI * 2f), d = R(1.5f, 13f);
                var at = _lair + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                float bottom = d < 6f ? R(11f, 18f) : R(7f, 20f), top = 35f;
                var strand = Shape(PrimitiveType.Cylinder, "Strand", glow);
                strand.position = new Vector3(at.x, (bottom + top) * 0.5f, at.z);
                strand.localScale = new Vector3(0.05f, (top - bottom) * 0.5f, 0.05f);
                for (int b = 0; b < 4; b++)
                {
                    var bead = Shape(PrimitiveType.Sphere, "Bead", bright);
                    bead.position = new Vector3(at.x, Mathf.Lerp(bottom, top, R(0f, 1f)), at.z);
                    bead.localScale = Vector3.one * R(0.12f, 0.28f);
                    _beads.Add(bead);
                }
            }
        }

        private void Rings()
        {
            var line = Unlit(new Color(0.2f, 0.75f, 1.5f));
            var faint = Unlit(new Color(0.09f, 0.3f, 0.6f));
            Ring(_lair, 7.5f, 0.22f, line);
            Ring(_lair, 9f, 0.1f, faint);
            for (int i = 0; i < 3; i++) _ripples.Add(Ring(_lair, 1f, 0.012f, faint));
        }

        internal Transform Ring(Vector3 at, float radius, float thick, Material mat, int around = 72, Transform parent = null)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int i = 0; i < around; i++)
            {
                float a = i * Mathf.PI * 2f / around;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                verts.Add(dir * radius); verts.Add(dir * (radius + thick));
                uvs.Add(Vector2.zero); uvs.Add(Vector2.one);
                int n = i * 2, m = (i + 1) % around * 2;
                tris.Add(n); tris.Add(m); tris.Add(n + 1);
                tris.Add(n + 1); tris.Add(m); tris.Add(m + 1);
            }
            var go = Solid("Ring", verts, uvs, tris, mat, false, parent);
            go.transform.localPosition = at + Vector3.up * 0.04f;
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        // ---------------------------------------------------------------- waiting bosses

        private void WaitingHollow(Core.EterniusAssetCatalog catalog)
        {
            _waiting = new GameObject("Sleeper");
            _waiting.transform.SetParent(transform, false);
            _waiting.transform.position = _lair;

            var prefab = catalog.GetPrefab(Serpent);
            if (prefab != null)
            {
                var body = Instantiate(prefab, _waiting.transform);
                body.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                var renderers = Fit(body, 12.5f, out var bounds);
                body.transform.position += _lair + Vector3.up * 9f - bounds.center; // hung in the middle of the bubble
                var block = new MaterialPropertyBlock();
                var wash = new Color(1.6f, 2f, 2f);
                block.SetColor("_BaseColor", wash);
                block.SetColor("baseColorFactor", wash);
                foreach (var r in renderers) r.SetPropertyBlock(block);
                foreach (var c in body.GetComponentsInChildren<Collider>()) c.enabled = false;
                body.AddComponent<EterniusSerpentMotion>();
                EterniusBoss.BodyOverride = Serpent; // the same creature wakes when the guards fall
            }

            var skin = ClearGlow(new Color(0.3f, 0.7f, 1f, 0.16f), new Color(0.06f, 0.22f, 0.45f), 0.85f);
            if (skin != null)
            {
                var bubble = Shape(PrimitiveType.Sphere, "Bubble", skin, _waiting.transform);
                bubble.localPosition = Vector3.up * 9f;
                bubble.localScale = Vector3.one * 18f;
            }
            var lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.transform.SetParent(_waiting.transform, false);
            lamp.transform.localPosition = new Vector3(0f, 5f, -4f);
            lamp.type = LightType.Point;
            lamp.color = new Color(0.45f, 0.85f, 1f);
            lamp.range = 24f;
            lamp.intensity = 90f;
            lamp.shadows = LightShadows.None;
        }

        private const string Serpent = "Models/Tripo/et_jormungandr.glb";

        /// <summary>Spawns a still dark-god stand-in figure for levels 18, 19 and 20 while the guards are alive.</summary>
        internal GameObject SpawnWaitingBossFigure(
            Core.EterniusAssetCatalog catalog,
            Transform parent,
            string bossId,
            float targetHeight,
            Vector3 footWorldPos,
            float yawDeg,
            Color darkGlow)
        {
            GameObject prefab = null;
            string chosenPath = null;
            if (catalog != null)
            {
                string heroPath = EterniusBodies.BossModel(catalog, bossId);
                prefab = catalog.GetPrefab(heroPath);
                if (prefab != null) chosenPath = heroPath;
                if (prefab == null)
                {
                    string mixPath = bossId switch
                    {
                        "anubis" => "Models/Characters/warrok.glb",
                        "vali" => "Models/Characters/paladin.glb",
                        "raven" => "Models/Characters/ganfaul.glb",
                        _ => null,
                    };
                    if (mixPath != null) { prefab = catalog.GetPrefab(mixPath); chosenPath = mixPath; }
                }
                if (prefab == null)
                {
                    string procPath = $"Models/Heroes_Procedural/{bossId}.glb";
                    prefab = catalog.GetPrefab(procPath);
                    chosenPath = procPath;
                }
            }

            GameObject body;
            if (prefab != null)
            {
                body = Instantiate(prefab, parent);
                body.name = $"WaitingBoss_{bossId}";
                bool procBackwards = chosenPath != null && chosenPath.Contains("Heroes_Procedural");
                body.transform.position = footWorldPos;
                body.transform.rotation = Quaternion.Euler(0f, procBackwards ? yawDeg + 180f : yawDeg, 0f);
                foreach (var c in body.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                foreach (var a in body.GetComponentsInChildren<Animator>(true)) a.enabled = false;
                foreach (var anim in body.GetComponentsInChildren<Animation>(true))
                {
                    anim.playAutomatically = false;
                    foreach (AnimationState st in anim)
                    {
                        if (st != null && st.name.ToLowerInvariant().Contains("idle"))
                        {
                            anim.Play(st.name);
                            anim.Sample();
                            break;
                        }
                    }
                    anim.Stop();
                }

                if (TryMeshBounds(body, out var b))
                {
                    if (b.size.y > 0.05f) body.transform.localScale *= targetHeight / b.size.y;
                    if (TryMeshBounds(body, out b))
                        body.transform.position += new Vector3(footWorldPos.x - b.center.x, footWorldPos.y - b.min.y, footWorldPos.z - b.center.z);
                }
            }
            else
            {
                body = Shape(PrimitiveType.Capsule, $"WaitingBoss_{bossId}", Lit(null, null, new Color(0.18f, 0.16f, 0.22f), 0.3f), parent).gameObject;
                body.transform.position = footWorldPos + Vector3.up * (targetHeight * 0.5f);
                body.transform.localScale = new Vector3(targetHeight * 0.35f, targetHeight * 0.5f, targetHeight * 0.35f);
            }

            if (chosenPath != EterniusBodies.DarkModel(bossId)) EterniusBoss.ApplyDarkGodLook(body, darkGlow, m => _owned.Add(m));
            return body;
        }

        private static Renderer[] Fit(GameObject body, float length, out Bounds bounds)
        {
            var renderers = body.GetComponentsInChildren<Renderer>();
            bounds = new Bounds(body.transform.position, Vector3.zero);
            if (renderers.Length == 0) return renderers;
            bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            body.transform.localScale *= length / Mathf.Max(0.01f, Mathf.Max(bounds.size.x, bounds.size.z));
            bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            return renderers;
        }

        // ---------------------------------------------------------------- lighting & camera

        private IEnumerator Start()
        {
            if (!Application.isPlaying || _style == null) yield break;
            yield return new WaitForSeconds(1.2f); // after the weather has had its say

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = _style.FogColor;
            RenderSettings.fogDensity = _style.FogDensity;
            EterniusLevelAtmosphere.UseFog(_style.FogDensity);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = _style.AmbientSky;
            RenderSettings.ambientEquatorColor = _style.AmbientEquator;
            RenderSettings.ambientGroundColor = _style.AmbientGround;
            foreach (var sun in FindObjectsByType<Light>())
            {
                if (sun.type != LightType.Directional) continue;
                sun.color = _style.SunColor;
                sun.intensity = _style.SunIntensity;
                sun.transform.rotation = Quaternion.Euler(_style.SunEuler);
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = _style.ShadowStrength;
            }
            var view = Camera.main;
            if (view != null)
            {
                view.clearFlags = CameraClearFlags.SolidColor;
                view.backgroundColor = _style.SkyColor;
            }

            var volume = new GameObject("CaveGrade").AddComponent<Volume>();
            volume.transform.SetParent(transform, false);
            volume.isGlobal = true;
            volume.priority = 60f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = profile.Add<UnityEngine.Rendering.Universal.Bloom>(true);
            bloom.intensity.Override(_style.BloomIntensity);
            bloom.threshold.Override(_style.BloomThreshold);
            bloom.scatter.Override(_style.BloomScatter);
            var colour = profile.Add<UnityEngine.Rendering.Universal.ColorAdjustments>(true);
            colour.contrast.Override(_style.Contrast);
            colour.postExposure.Override(_style.PostExposure);
            volume.sharedProfile = profile;
            _owned.Add(profile);

            // pulled back and tipped up, so the walls, the roof light and the boss are all in view
            var rig = FindAnyObjectByType<EterniusCameraRig>();
            if (rig != null)
            {
                rig.startPitch = _style.CameraPitch;
                rig.exploreRadius = _style.CameraExploreRadius;
                rig.bossRadius = _style.CameraBossRadius;
                rig.maxRadius = _style.CameraMaxRadius;
                var cm = rig.cmCamera != null ? rig.cmCamera : rig.GetComponent<Unity.Cinemachine.CinemachineCamera>();
                float yaw = rig.orbitalFollow != null ? rig.orbitalFollow.HorizontalAxis.Value : 0f;
                if (cm != null && cm.Follow != null) rig.AttachTarget(cm.Follow, yaw);
            }
        }

        private void Update()
        {
            if (_style != null && _style.Name == "hollow")
            {
                foreach (var bead in _beads)
                {
                    var p = bead.position;
                    p.y -= 3.5f * Time.deltaTime;
                    if (p.y < 8f) p.y += 26f;
                    bead.position = p;
                }
                for (int i = 0; i < _ripples.Count; i++)
                {
                    float t = (Time.time * 0.22f + i / 3f) % 1f;
                    _ripples[i].localScale = new Vector3(1f + t * 13f, 1f, 1f + t * 13f);
                }
            }
            else
            {
                _room?.Tick(Time.deltaTime);
            }

            if (_waiting != null && EterniusStageManager.Instance != null && EterniusStageManager.Instance.BossSpawned)
            {
                EterniusVFX.SpawnGateUnlockBurst(_lair + Vector3.up * 3f, 6f, _style.WakeBurstColor);
                Destroy(_waiting);
                _waiting = null;

                var boss = FindAnyObjectByType<EterniusBoss>();
                if (boss != null)
                {
                    if (_style.Name == "hollow")
                    {
                        // Level 17 exact wake behaviour
                        boss.Grow(3.1f, EterniusBoss.BodyOverride != null ? 0f : 1.2f);
                    }
                    else
                    {
                        ScaleBossToRoom(boss);
                        _room?.OnBossSpawned(boss);
                    }
                }
            }
        }

        private static bool TryMeshBounds(GameObject root, out Bounds bounds)
        {
            bounds = default;
            bool hasAny = false;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (!hasAny) { bounds = r.bounds; hasAny = true; }
                else bounds.Encapsulate(r.bounds);
            }
            return hasAny;
        }

        private void ScaleBossToRoom(EterniusBoss boss)
        {
            if (boss == null || _style.BossTargetHeight <= 0.5f) return;
            float curHeight = 2.6f;
            if (TryMeshBounds(boss.gameObject, out var b) && b.size.y > 0.4f)
                curHeight = b.size.y;

            float by = Mathf.Clamp(_style.BossTargetHeight / curHeight, 1.5f, 3.0f);
            boss.Grow(by, 0f);
            if (_style.BossHoverWorld > 0.05f)
                boss.SetHoverWorldHeight(_style.BossHoverWorld);

            // Ensure feet never sink below the floor after scaling
            if (_style.BossHoverWorld <= 0.05f && TryMeshBounds(boss.gameObject, out var scaled))
            {
                float sink = boss.transform.position.y - scaled.min.y;
                if (sink > 0.05f && boss.transform.childCount > 0)
                    boss.LiftBodyWorld(sink);
            }
        }

        // ---------------------------------------------------------------- pieces & materials

        internal Transform Shape(PrimitiveType type, string name, Material mat, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var c = go.GetComponent<Collider>();
            c.enabled = false; // Destroy waits for the end of the frame, and monsters are put on the ground before that
            if (Application.isPlaying) Destroy(c); else DestroyImmediate(c);
            go.transform.SetParent(parent != null ? parent : transform, false);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        internal GameObject Solid(string name, List<Vector3> verts, List<Vector2> uvs, List<int> tris, Material mat, bool collide, Transform parent = null)
        {
            var mesh = new Mesh { name = name };
            if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            _owned.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(parent != null ? parent : transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (collide) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        internal Material SurfaceLit(Core.EterniusAssetCatalog catalog, string surface, Color colour, float smooth, float bumpScale = 1f)
        {
            Texture tex = catalog != null && !string.IsNullOrEmpty(surface) ? catalog.GetTexture($"Textures/Surfaces/{surface}.png") : null;
            Texture normal = catalog != null && !string.IsNullOrEmpty(surface) ? catalog.GetTexture($"Textures/Surfaces/{surface}_normal.png") : null;
            return Lit(tex, normal, colour, smooth, bumpScale);
        }

        internal Material Lit(Texture tex, Texture normal, Color colour, float smooth, float bumpScale = 1f)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = colour };
            if (tex != null) mat.SetTexture("_BaseMap", tex);
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.EnableKeyword("_NORMALMAP");
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale);
            }
            mat.SetColor("_BaseColor", colour);
            mat.SetFloat("_Smoothness", smooth);
            _owned.Add(mat);
            return mat;
        }

        internal Material Unlit(Color colour)
        {
            var kept = Resources.Load<Material>("ShaderKeep/unlit");
            var mat = kept != null ? new Material(kept) : new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            mat.SetColor("_BaseColor", colour);
            _owned.Add(mat);
            return mat;
        }

        internal Material ClearGlow(Color baseColor, Color emissionColor, float smoothness = 0.85f)
        {
            var source = Resources.Load<Material>("ShaderKeep/lit_clear_glow");
            Material mat;
            if (source != null)
            {
                mat = new Material(source);
            }
            else
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                if (mat.HasProperty("_Surface"))
                {
                    mat.SetFloat("_Surface", 1f);
                    mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                    mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                    mat.SetInt("_ZWrite", 0);
                    mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.renderQueue = (int)RenderQueue.Transparent;
                }
                mat.EnableKeyword("_EMISSION");
            }
            mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emissionColor);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            _owned.Add(mat);
            return mat;
        }

        private void OnDestroy()
        {
            if (Active == this) Active = null;
            if (_phase2Subscribed)
            {
                EterniusBoss.BossEnteredPhase2 -= HandlePhase2;
                _phase2Subscribed = false;
            }
            EterniusBoss.BodyOverride = null; // other levels keep their own bosses
            foreach (var o in _owned)
                if (o != null) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }
        }
    }
}
