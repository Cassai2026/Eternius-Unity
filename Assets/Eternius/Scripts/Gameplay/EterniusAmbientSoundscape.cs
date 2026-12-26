using System.Collections.Generic;
using Eternius.Data;
using Eternius.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eternius.Gameplay
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class EterniusAmbientSoundscape : MonoBehaviour
    {
        private static bool _hooked;
        private static EterniusAmbientSoundscape _instance;

        private AudioSource _windSrc;
        private AudioSource _fireSrc;
        private AudioSource _waterSrc;
        private AudioClip _windClip;
        private AudioClip _fireClip;
        private AudioClip _waterClip;

        private readonly List<Vector3> _firePoints = new List<Vector3>();
        private readonly List<Vector3> _waterPoints = new List<Vector3>();
        private float _baseWind = 0.14f;
        private float _pollTimer;
        private bool _scanned;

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

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            TrySpawn(scene.name);
        }

        private static void TrySpawn(string sceneName)
        {
            if (sceneName == "StartMenu" || _instance != null) return;
            var go = new GameObject("EterniusAmbientSoundscape");
            _instance = go.AddComponent<EterniusAmbientSoundscape>();
        }

        private void Start()
        {
            _windClip = MakeLoopClip("amb_wind", 4f, true, false);
            _fireClip = MakeLoopClip("amb_fire", 4f, false, true);
            _waterClip = MakeLoopClip("amb_water", 4f, false, false);

            _windSrc = AddLoopSource("WindSrc", _windClip);
            _fireSrc = AddLoopSource("FireSrc", _fireClip);
            _waterSrc = AddLoopSource("WaterSrc", _waterClip);

            ScanLevelPoints();
        }

        private AudioSource AddLoopSource(string name, AudioClip clip)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.spatialBlend = 0f;
            src.volume = 0f;
            src.playOnAwake = false;
            src.Play();
            return src;
        }

        private void ScanLevelPoints()
        {
            if (_scanned) return;
            _scanned = true;
            _firePoints.Clear();
            _waterPoints.Clear();

            var loader = FindAnyObjectByType<EterniusLevelLoader>();
            var lvl = loader?.LoadedLevel;
            if (lvl == null) { _baseWind = 0.14f; return; }

            var b = lvl.biome;
            if (b != null)
            {
                if (b.ground == "snow" || b.ground == "storm") _baseWind = 0.24f;
                else if (b.ground == "lava" || b.edge == "cave") _baseWind = 0.18f;
                else _baseWind = 0.12f;
            }

            if (lvl.props != null)
                foreach (var p in lvl.props)
                    if (p.type == "lanternPost" || p.type == "torch")
                        _firePoints.Add(EterniusCoords.ToUnityPos(p.posMeters));

            if (lvl.clutter != null)
                foreach (var c in lvl.clutter)
                    if (c.type == "torch" || c.type == "campfire")
                        _firePoints.Add(EterniusCoords.ToUnityPos(c.posMeters));

            if (lvl.ponds != null)
                foreach (var p in lvl.ponds)
                    _waterPoints.Add(EterniusCoords.ToUnityPos(p.posMeters));
        }

        private void Update()
        {
            _pollTimer += Time.unscaledDeltaTime;
            if (_pollTimer < 0.15f) return;
            _pollTimer = 0f;

            bool muted = EterniusAudio.Muted || (EterniusGameLoop.Instance != null && EterniusGameLoop.Instance.IsPaused);
            if (muted)
            {
                SetVolumes(0f, 0f, 0f);
                return;
            }

            float master = EterniusAudio.MasterVolume * EterniusAudio.SfxVolume;
            float gust = 0.72f + 0.28f * Mathf.Sin(Time.time * 0.7f);
            float windVol = _baseWind * gust * master;

            float fireNear = 0f, waterNear = 0f;
            var hero = EterniusHeroController.Instance;
            if (hero != null)
            {
                Vector3 hp = hero.transform.position;
                fireNear = Proximity(_firePoints, hp, 12f);
                waterNear = Proximity(_waterPoints, hp, 20f);
            }

            SetVolumes(windVol, fireNear * 0.26f * master, waterNear * 0.22f * master);
        }

        private static float Proximity(List<Vector3> pts, Vector3 pos, float maxDist)
        {
            float best = 0f;
            float maxSq = maxDist * maxDist;
            for (int i = 0; i < pts.Count; i++)
            {
                float dx = pts[i].x - pos.x;
                float dz = pts[i].z - pos.z;
                float sq = dx * dx + dz * dz;
                if (sq < maxSq)
                {
                    float f = 1f - Mathf.Sqrt(sq) / maxDist;
                    if (f > best) best = f;
                }
            }
            return best * best;
        }

        private void SetVolumes(float w, float f, float wa)
        {
            if (_windSrc != null) _windSrc.volume = Mathf.Lerp(_windSrc.volume, w, 0.35f);
            if (_fireSrc != null) _fireSrc.volume = Mathf.Lerp(_fireSrc.volume, f, 0.35f);
            if (_waterSrc != null) _waterSrc.volume = Mathf.Lerp(_waterSrc.volume, wa, 0.35f);
        }

        private static AudioClip MakeLoopClip(string name, float seconds, bool wind, bool fire)
        {
            int sr = 22050;
            int n = Mathf.RoundToInt(sr * seconds);
            var raw = new float[n];
            var rng = new System.Random(name.GetHashCode());
            float lp1 = 0f, lp2 = 0f;

            for (int i = 0; i < n; i++)
            {
                float white = (float)rng.NextDouble() * 2f - 1f;
                float t = (float)i / sr;
                if (wind)
                {
                    lp1 += (white - lp1) * 0.025f;
                    lp2 += (lp1 - lp2) * 0.018f;
                    raw[i] = lp2 * 1.45f;
                }
                else if (fire)
                {
                    lp1 += (white - lp1) * 0.055f;
                    float pop = rng.NextDouble() < 0.0022 ? white * 0.65f : 0f;
                    raw[i] = Mathf.Clamp(lp1 * 0.9f + pop, -1f, 1f);
                }
                else
                {
                    lp1 += (white - lp1) * 0.08f;
                    float wave = 0.55f + 0.45f * Mathf.Sin(t * Mathf.PI * 2f * 0.75f);
                    raw[i] = lp1 * wave * 0.9f;
                }
            }

            // Crossfade tail into head for a click-free seamless loop
            int fade = Mathf.Min(sr / 3, n / 4);
            for (int i = 0; i < fade; i++)
            {
                float u = i / (float)fade;
                raw[i] = Mathf.Lerp(raw[n - fade + i], raw[i], u);
            }

            var clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(raw, 0);
            return clip;
        }

        private void OnDestroy()
        {
            if (_windClip != null) Destroy(_windClip);
            if (_fireClip != null) Destroy(_fireClip);
            if (_waterClip != null) Destroy(_waterClip);
            if (_instance == this) _instance = null;
        }
    }
}
