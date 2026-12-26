using System.Collections;
using System.Collections.Generic;
using Eternius.Data;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Eternius.World
{
    /// <summary>
    /// Gives each gate level (2-14) its own look and a horizon:
    /// - a per-level colour grade (bright and warm in the desert, cold in the snow, ember-red in the volcano)
    ///   instead of the dark Level 1 night grade;
    /// - a wide ground skirt so the map never ends in black void;
    /// - a ring of cliffs and boulders round the edge of the map and far-off mountains in the fog.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class EterniusDungeonBackdrop : MonoBehaviour
    {
        private static bool _hooked;
        private static EterniusDungeonBackdrop _instance;

        public static int LastRocks { get; private set; }

        private readonly List<Object> _owned = new List<Object>();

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
            var go = new GameObject("EterniusDungeonBackdrop");
            _instance = go.AddComponent<EterniusDungeonBackdrop>();
        }

        private IEnumerator Start()
        {
            yield return null; // let the loader and biome weather finish
            var loader = FindAnyObjectByType<EterniusLevelLoader>();
            var lvl = loader != null ? loader.LoadedLevel : null;
            if (lvl == null || lvl.levelNumber <= 1 || lvl.summit != null || lvl.journey != null || lvl.tiles != null || lvl.cave != null) yield break;

            ApplyGrade(lvl);
            float half = lvl.terrain != null && lvl.terrain.worldSizeMeters > 1f ? lvl.terrain.worldSizeMeters * 0.5f : 60f;
            float minH = lvl.terrain != null ? lvl.terrain.minHeightMeters : 0f;
            BuildGroundSkirt(lvl, half, minH);
            BuildHorizon(loader, lvl, half, minH);
        }

        private void ApplyGrade(LevelData lvl)
        {
            var b = lvl.biome;
            Color sun = EterniusCoords.ParseHex(b?.sun, Color.white);
            Color hemiGround = EterniusCoords.ParseHex(b?.hemiGround, new Color(0.2f, 0.2f, 0.25f));
            float sunInt = b != null ? b.sunInt : 2f;
            bool bright = sunInt >= 2.7f;
            bool gloomy = sunInt < 1.6f;

            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            prof.name = "DungeonGrade_" + lvl.id;
            _owned.Add(prof);

            var ca = prof.Add<ColorAdjustments>(true);
            ca.postExposure.Override(bright ? 0.38f : gloomy ? 0.45f : 0.32f);
            ca.contrast.Override(bright ? 12f : 8f);
            ca.saturation.Override(bright ? 6f : 0f);
            ca.colorFilter.Override(Color.Lerp(Color.white, sun, 0.14f));

            var vg = prof.Add<Vignette>(true);
            vg.intensity.Override(0.22f);
            vg.smoothness.Override(0.5f);

            var st = prof.Add<SplitToning>(true);
            st.shadows.Override(Color.Lerp(new Color(0.5f, 0.5f, 0.5f), hemiGround, 0.35f));
            st.highlights.Override(Color.Lerp(new Color(0.5f, 0.5f, 0.5f), sun, 0.45f));
            st.balance.Override(10f);

            var go = new GameObject("DungeonGradeVolume");
            go.transform.SetParent(transform, false);
            var vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 5f;
            vol.sharedProfile = prof;
        }

        private void BuildGroundSkirt(LevelData lvl, float half, float minH)
        {
            Color low = EterniusCoords.ParseHex(lvl.biome?.low, new Color(0.3f, 0.28f, 0.25f));
            Color fog = RenderSettings.fogColor;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(shader);
            Color c = Color.Lerp(low, fog, 0.25f) * 0.9f; c.a = 1f;
            m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.08f);
            _owned.Add(m);

            var skirt = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(skirt.GetComponent<Collider>());
            skirt.name = "DungeonGroundSkirt";
            skirt.transform.SetParent(transform, false);
            skirt.transform.position = new Vector3(0f, minH - 0.35f, 0f);
            skirt.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            skirt.transform.localScale = new Vector3(1100f, 1100f, 1f);
            var r = skirt.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void BuildHorizon(EterniusLevelLoader loader, LevelData lvl, float half, float minH)
        {
            var cat = loader.catalog;
            if (cat == null) return;
            var rocks = new List<GameObject>();
            foreach (var key in new[] { "Models/Props/namaqualand_boulder_03.glb", "Models/Props/rock_07.glb", "Models/Props/rock_09.glb" })
            {
                var p = cat.GetPrefab(key);
                if (p != null) rocks.Add(p);
            }
            if (rocks.Count == 0) return;

            Color tint = Color.Lerp(Color.white,
                EterniusCoords.ParseHex(lvl.biome?.high, Color.white), 0.45f);
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", tint);
            mpb.SetColor("baseColorFactor", tint);
            mpb.SetColor("_Color", tint);

            var roads = new List<Vector3>();
            if (lvl.roadSegmentsMeters != null)
                foreach (var s in lvl.roadSegmentsMeters)
                    if (s != null && s.Length >= 2) { roads.Add(EterniusCoords.ToUnityPos(s[0])); roads.Add(EterniusCoords.ToUnityPos(s[1])); }

            var root = new GameObject("DungeonHorizon").transform;
            root.SetParent(transform, false);
            var rng = new System.Random(7700 + lvl.levelNumber);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            int count = 0;
            var terrRoot = loader.TerrainRoot != null ? loader.TerrainRoot.transform : null;

            float Ground(Vector3 p)
            {
                var hits = Physics.RaycastAll(new Vector3(p.x, 80f, p.z), Vector3.down, 200f, ~0, QueryTriggerInteraction.Ignore);
                float best = float.MinValue;
                foreach (var h in hits)
                {
                    var t = h.collider.transform;
                    if (((terrRoot != null && t.IsChildOf(terrRoot)) || t.name == "DressedGround") && h.point.y > best) best = h.point.y;
                }
                return best > float.MinValue ? best : minH;
            }

            bool NearRoadEnd(Vector3 p)
            {
                for (int i = 0; i < roads.Count; i++)
                    if (new Vector2(p.x - roads[i].x, p.z - roads[i].z).sqrMagnitude < 10f * 10f) return true;
                return false;
            }

            void Place(Vector3 p, float scale, float sink)
            {
                var go = Instantiate(rocks[rng.Next(rocks.Count)], root);
                p.y = Ground(p) - sink;
                go.transform.position = p;
                go.transform.rotation = Quaternion.Euler(R(-5f, 5f), R(0f, 360f), R(-5f, 5f));
                go.transform.localScale = Vector3.one * scale;
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.SetPropertyBlock(mpb);
                }
                count++;
            }

            // 1. cliff wall hugging the edge of the playable map (just outside it)
            float step = 9f;
            for (float t = -half; t <= half; t += step)
            {
                foreach (var side in new[] { 0, 1, 2, 3 })
                {
                    float off = half + R(1.5f, 8f);
                    float along = t + R(-3f, 3f);
                    Vector3 p = side switch
                    {
                        0 => new Vector3(along, 0f, off),
                        1 => new Vector3(along, 0f, -off),
                        2 => new Vector3(off, 0f, along),
                        _ => new Vector3(-off, 0f, along)
                    };
                    if (NearRoadEnd(p)) continue;
                    float s = R(11f, 22f);
                    Place(p, s, s * 0.18f);
                }
            }

            // 2. far mountains fading into the fog
            for (int i = 0; i < 22; i++)
            {
                float a = i / 22f * Mathf.PI * 2f + R(-0.1f, 0.1f);
                float rad = R(half + 55f, half + 140f);
                var p = new Vector3(Mathf.Cos(a) * rad, 0f, Mathf.Sin(a) * rad);
                float s = R(45f, 95f);
                Place(p, s, s * 0.22f);
            }

            LastRocks = count;
        }

        private void OnDestroy()
        {
            foreach (var o in _owned) if (o != null) Destroy(o);
            _owned.Clear();
            if (_instance == this) _instance = null;
        }
    }
}
