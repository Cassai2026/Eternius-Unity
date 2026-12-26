using System.Collections;
using System.Collections.Generic;
using Eternius.Gameplay;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Eternius.World
{
    /// <summary>
    /// Dungeon camera: sits further back and higher (Diablo-style) inside the gate levels,
    /// and hides any building, tree or prop that comes between the camera and the hero
    /// (it keeps its shadow), so the hero is never buried behind walls or lamp posts.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class EterniusDungeonCamera : MonoBehaviour
    {
        private static bool _hooked;
        private static EterniusDungeonCamera _instance;

        public const float ExploreRadius = 11.5f;
        public const float MinRadius = 7f;
        public const float MaxRadius = 20f;
        public const float BossRadius = 15f;
        public const float Pitch = 31f;
        public const float Fov = 55f;

        private static readonly HashSet<string> GroupNames = new HashSet<string>
        {
            "Buildings", "Wells", "Props", "ExtraModels", "Trees", "Clutter", "DressedScenery", "CaveRocks"
        };

        private readonly Dictionary<Renderer, ShadowCastingMode> _hidden = new Dictionary<Renderer, ShadowCastingMode>();
        private readonly Dictionary<Renderer, float> _lastBlocked = new Dictionary<Renderer, float>();
        private readonly HashSet<Renderer> _blockingNow = new HashSet<Renderer>();
        private readonly List<Renderer> _restore = new List<Renderer>();
        private readonly Dictionary<Transform, Renderer[]> _groupRenderers = new Dictionary<Transform, Renderer[]>();
        private readonly List<Renderer> _smallAll = new List<Renderer>();
        private readonly List<Renderer> _smallNear = new List<Renderer>();
        private float _nextScan;
        private float _nextCollect;
        private bool _ready;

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
            var go = new GameObject("EterniusDungeonCamera");
            _instance = go.AddComponent<EterniusDungeonCamera>();
        }

        private IEnumerator Start()
        {
            // wait until the hero has attached the camera to its pivot
            EterniusCameraRig rig = null;
            for (int i = 0; i < 120; i++)
            {
                rig = FindAnyObjectByType<EterniusCameraRig>();
                var cm = rig != null ? (rig.cmCamera != null ? rig.cmCamera : rig.GetComponent<CinemachineCamera>()) : null;
                if (cm != null && cm.Follow != null) break;
                yield return null;
            }
            ConfigureRig(rig);
            yield return new WaitForSeconds(1.5f); // let the scenery dresser finish
            CollectSmallRenderers();
            _ready = true;
        }

        private static void ConfigureRig(EterniusCameraRig rig)
        {
            if (rig == null) return;
            rig.minRadius = MinRadius;
            rig.maxRadius = MaxRadius;
            rig.exploreRadius = ExploreRadius;
            rig.bossRadius = BossRadius;
            rig.startPitch = Pitch;

            var cm = rig.cmCamera != null ? rig.cmCamera : rig.GetComponent<CinemachineCamera>();
            if (cm == null) return;
            var lens = cm.Lens;
            lens.FieldOfView = Fov;
            lens.FarClipPlane = Mathf.Max(lens.FarClipPlane, 650f);
            cm.Lens = lens;
            float yaw = rig.orbitalFollow != null ? rig.orbitalFollow.HorizontalAxis.Value : 0f;
            if (cm.Follow != null) rig.AttachTarget(cm.Follow, yaw);
            else rig.Radius = ExploreRadius;
        }

        private void CollectSmallRenderers()
        {
            _smallAll.Clear();
            var loader = FindAnyObjectByType<EterniusLevelLoader>();
            var roots = new List<Transform>();
            if (loader != null)
                foreach (Transform c in loader.transform)
                    if (GroupNames.Contains(c.name)) roots.Add(c);
            var dressed = GameObject.Find("DressedScenery");
            if (dressed != null) roots.Add(dressed.transform);

            foreach (var root in roots)
            {
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var s = r.bounds.size;
                    if (s.y < 1.6f) continue;               // grass, pebbles, low clutter never block the view
                    if (Mathf.Max(s.x, s.z) > 14f) continue; // big things have colliders and are handled by the sphere cast
                    _smallAll.Add(r);
                }
            }
        }

        private void LateUpdate()
        {
            if (!_ready) return;
            var cam = Camera.main;
            var hero = EterniusHeroController.Instance;
            if (cam == null || hero == null) return;

            if (Time.time >= _nextCollect)
            {
                _nextCollect = Time.time + 6f; // pick up anything spawned later
                CollectSmallRenderers();
            }

            Vector3 target = hero.transform.position + Vector3.up * 1.3f;
            Vector3 camPos = cam.transform.position;
            Vector3 d = camPos - target;
            float len = d.magnitude;
            if (len < 0.5f) return;
            Vector3 dir = d / len;

            _blockingNow.Clear();

            // 1. anything with a collider (houses, walls, wells, trees, large props)
            var hits = Physics.SphereCastAll(target, 0.5f, dir, len, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                var col = hits[i].collider;
                if (col == null || IsActor(col.transform)) continue;
                var group = GroupChild(col.transform);
                if (group == null) continue;
                if (!_groupRenderers.TryGetValue(group, out var rs) || rs == null)
                {
                    rs = group.GetComponentsInChildren<Renderer>(true);
                    _groupRenderers[group] = rs;
                }
                for (int k = 0; k < rs.Length; k++)
                    if (rs[k] != null && !(rs[k] is ParticleSystemRenderer)) _blockingNow.Add(rs[k]);
            }

            // 2. tall props without colliders (lamp posts, banners, statues)
            if (Time.time >= _nextScan)
            {
                _nextScan = Time.time + 0.4f;
                _smallNear.Clear();
                Vector3 hp = hero.transform.position;
                for (int i = 0; i < _smallAll.Count; i++)
                {
                    var r = _smallAll[i];
                    if (r == null) continue;
                    Vector3 c = r.bounds.center;
                    if ((c.x - hp.x) * (c.x - hp.x) + (c.z - hp.z) * (c.z - hp.z) < 26f * 26f) _smallNear.Add(r);
                }
            }
            var ray = new Ray(target, dir);
            for (int i = 0; i < _smallNear.Count; i++)
            {
                var r = _smallNear[i];
                if (r == null) continue;
                var b = r.bounds;
                b.Expand(0.6f);
                if ((b.IntersectRay(ray, out float dist) && dist < len) || b.Contains(camPos))
                    _blockingNow.Add(r);
            }

            float now = Time.time;
            foreach (var r in _blockingNow)
            {
                _lastBlocked[r] = now;
                if (_hidden.ContainsKey(r)) continue;
                _hidden[r] = r.shadowCastingMode;
                r.shadowCastingMode = ShadowCastingMode.ShadowsOnly; // invisible, but still casts its shadow
            }

            _restore.Clear();
            foreach (var kv in _hidden)
            {
                if (kv.Key == null) { _restore.Add(kv.Key); continue; }
                if (!_blockingNow.Contains(kv.Key) && now - _lastBlocked[kv.Key] > 0.3f) _restore.Add(kv.Key);
            }
            for (int i = 0; i < _restore.Count; i++)
            {
                var r = _restore[i];
                if (r != null) r.shadowCastingMode = _hidden[r];
                _hidden.Remove(r);
                _lastBlocked.Remove(r);
            }
        }

        private static bool IsActor(Transform t)
        {
            if (t.GetComponentInParent<EterniusHeroController>() != null) return true;
            if (t.GetComponentInParent<EterniusCombatTarget>() != null) return true;
            if (t.GetComponentInParent<CharacterController>() != null) return true;
            return false;
        }

        // The direct child of one of the scenery groups (one whole house, tree or prop)
        private static Transform GroupChild(Transform t)
        {
            while (t != null && t.parent != null)
            {
                if (GroupNames.Contains(t.parent.name)) return t;
                t = t.parent;
            }
            return null;
        }

        private void OnDestroy()
        {
            foreach (var kv in _hidden)
                if (kv.Key != null) kv.Key.shadowCastingMode = kv.Value;
            _hidden.Clear();
            if (_instance == this) _instance = null;
        }
    }
}
