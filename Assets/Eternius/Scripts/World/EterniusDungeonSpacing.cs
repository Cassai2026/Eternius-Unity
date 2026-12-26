using System.Collections;
using System.Collections.Generic;
using Eternius.Data;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eternius.World
{
    /// <summary>
    /// Opens up the gate levels (2-14): pushes houses and big props back from the road so the
    /// streets are wide enough to fight in, moves clutter off the walking route, then rebuilds the NavMesh.
    /// Level 1 is left exactly as designed.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class EterniusDungeonSpacing : MonoBehaviour
    {
        private static bool _hooked;
        private static EterniusDungeonSpacing _instance;

        private const float RoadHalf = 2.6f;
        public static int LastMoved { get; private set; }
        public static int LastHidden { get; private set; }

        private struct Seg { public Vector3 a, b; }
        private readonly List<Seg> _roads = new List<Seg>();
        private readonly List<Bounds> _buildingBounds = new List<Bounds>();
        private EterniusLevelLoader _loader;
        private float _half;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (!_hooked)
            {
                SceneManager.sceneLoaded += OnSceneLoaded;
                _hooked = true;
            }
            TrySpawn(SceneManager.GetActiveScene().name);
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => TrySpawn(scene.name);

        private static void TrySpawn(string sceneName)
        {
            if (sceneName == "StartMenu" || sceneName == EterniusOpenWorld.SceneName || _instance != null) return;
            var go = new GameObject("EterniusDungeonSpacing");
            _instance = go.AddComponent<EterniusDungeonSpacing>();
        }

        private IEnumerator Start()
        {
            _loader = FindAnyObjectByType<EterniusLevelLoader>();
            var lvl = _loader != null ? _loader.LoadedLevel : null;
            if (lvl == null || lvl.levelNumber <= 1 || lvl.roadSegmentsMeters == null || lvl.summit != null || lvl.journey != null || lvl.tiles != null || lvl.cave != null) yield break;

            _half = lvl.terrain != null && lvl.terrain.worldSizeMeters > 1f ? lvl.terrain.worldSizeMeters * 0.5f : 60f;
            foreach (var s in lvl.roadSegmentsMeters)
                if (s != null && s.Length >= 2)
                {
                    var a = EterniusCoords.ToUnityPos(s[0]); a.y = 0f;
                    var b = EterniusCoords.ToUnityPos(s[1]); b.y = 0f;
                    _roads.Add(new Seg { a = a, b = b });
                }
            if (_roads.Count == 0) yield break;

            int moved = 0, hidden = 0;
            Spread("Buildings", 3.4f, 7.5f, true, ref moved, ref hidden);
            Spread("Wells", 2.0f, 5f, true, ref moved, ref hidden);
            Spread("ExtraModels", 0.8f, 5f, false, ref moved, ref hidden);
            Spread("Props", 0.8f, 5f, false, ref moved, ref hidden);
            Spread("Clutter", 0.6f, 4f, false, ref moved, ref hidden);
            LastMoved = moved;
            LastHidden = hidden;

            Physics.SyncTransforms();
            _loader.RebuildNavMeshIfPresent();
            Debug.Log($"[EterniusDungeonSpacing] Level {lvl.levelNumber}: moved {moved} objects off the road, hid {hidden}.");

            // scenery that the dresser/foliage pass put where a house now stands gets tidied away
            yield return new WaitForSeconds(2.5f);
            ClearInsideBuildings("Foliage");
            ClearInsideBuildings("Trees");
            var dressed = GameObject.Find("DressedScenery");
            if (dressed != null) ClearInside(dressed.transform);
        }

        private void Spread(string groupName, float gap, float maxPush, bool isBuilding, ref int moved, ref int hidden)
        {
            var group = _loader.transform.Find(groupName);
            if (group == null) return;

            for (int i = 0; i < group.childCount; i++)
            {
                var c = group.GetChild(i);
                if (!c.gameObject.activeSelf) continue;
                string n = c.name.ToLowerInvariant();
                // gateways deliberately span the road; landmarks are the level's centrepiece
                if (n.Contains("arch") || n.Contains("gate") || n.Contains("lm_") || n.Contains("landmark") || n.Contains("banner")) continue;

                if (!TryBounds(c, out var bnd)) continue;
                Vector3 center = bnd.center; center.y = 0f;
                Vector3 ext = bnd.extents;

                float dist = NearestRoad(center, out var closest, out var segDir);
                Vector3 nrm = center - closest; nrm.y = 0f;
                if (nrm.sqrMagnitude < 0.0025f) nrm = new Vector3(-segDir.z, 0f, segDir.x);
                nrm.Normalize();
                float support = Mathf.Abs(nrm.x) * ext.x + Mathf.Abs(nrm.z) * ext.z;
                float required = RoadHalf + gap + support;
                if (dist >= required)
                {
                    if (isBuilding) _buildingBounds.Add(bnd);
                    continue;
                }

                float push = required - dist;
                if (push > maxPush)
                {
                    if (!isBuilding) { c.gameObject.SetActive(false); hidden++; continue; }
                    push = maxPush;
                }

                Vector3 target = center + nrm * push;
                // do not shove it onto another road or off the map
                float otherDist = NearestRoad(target, out _, out _);
                bool offMap = Mathf.Abs(target.x) > _half - 2f || Mathf.Abs(target.z) > _half - 2f;
                if (otherDist < RoadHalf + support * 0.8f || offMap)
                {
                    if (!isBuilding) { c.gameObject.SetActive(false); hidden++; }
                    else _buildingBounds.Add(bnd);
                    continue;
                }

                Vector3 oldPos = c.position;
                float oldGround = GroundY(oldPos, oldPos.y);
                Vector3 newPos = oldPos + nrm * push;
                float newGround = GroundY(newPos, oldGround);
                newPos.y = newGround + (oldPos.y - oldGround);
                c.position = newPos;
                moved++;

                if (isBuilding)
                {
                    bnd.center += new Vector3(nrm.x * push, newGround - oldGround, nrm.z * push);
                    _buildingBounds.Add(bnd);
                }
            }
        }

        private void ClearInsideBuildings(string groupName)
        {
            var g = _loader != null ? _loader.transform.Find(groupName) : null;
            if (g != null) ClearInside(g);
        }

        private void ClearInside(Transform root)
        {
            if (_buildingBounds.Count == 0) return;
            for (int i = 0; i < root.childCount; i++)
            {
                var c = root.GetChild(i);
                Vector3 p = c.position;
                for (int k = 0; k < _buildingBounds.Count; k++)
                {
                    var b = _buildingBounds[k];
                    if (p.x > b.min.x + 0.3f && p.x < b.max.x - 0.3f && p.z > b.min.z + 0.3f && p.z < b.max.z - 0.3f)
                    {
                        c.gameObject.SetActive(false);
                        break;
                    }
                }
            }
        }

        private float NearestRoad(Vector3 p, out Vector3 closest, out Vector3 dir)
        {
            float best = float.MaxValue;
            closest = p;
            dir = Vector3.forward;
            for (int i = 0; i < _roads.Count; i++)
            {
                var s = _roads[i];
                Vector3 ab = s.b - s.a;
                float l2 = ab.sqrMagnitude;
                float t = l2 > 0.0001f ? Mathf.Clamp01(Vector3.Dot(p - s.a, ab) / l2) : 0f;
                Vector3 q = s.a + ab * t;
                float d = new Vector2(p.x - q.x, p.z - q.z).magnitude;
                if (d < best)
                {
                    best = d;
                    closest = q;
                    dir = l2 > 0.0001f ? ab.normalized : Vector3.forward;
                }
            }
            return best;
        }

        private float GroundY(Vector3 p, float fallback)
        {
            var terrRoot = _loader.TerrainRoot != null ? _loader.TerrainRoot.transform : null;
            var hits = Physics.RaycastAll(new Vector3(p.x, p.y + 40f, p.z), Vector3.down, 120f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MinValue;
            for (int i = 0; i < hits.Length; i++)
            {
                var t = hits[i].collider.transform;
                bool ground = (terrRoot != null && t.IsChildOf(terrRoot)) || t.name == "DressedGround";
                if (ground && hits[i].point.y > best) best = hits[i].point.y;
            }
            return best > float.MinValue ? best : fallback;
        }

        private static bool TryBounds(Transform t, out Bounds b)
        {
            b = default;
            bool init = false;
            foreach (var r in t.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer) continue;
                if (!init) { b = r.bounds; init = true; }
                else b.Encapsulate(r.bounds);
            }
            return init;
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }
    }
}
