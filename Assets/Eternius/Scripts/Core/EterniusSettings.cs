using Eternius.Gameplay;
using Eternius.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Eternius.Core
{
    public enum GraphicsPreset { Low = 0, Medium = 1, High = 2 }
    public enum ShadowTier { Off = 0, Low = 1, Medium = 2, High = 3 }
    public enum ViewDistanceTier { Short = 0, Medium = 1, Far = 2 }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class EterniusSettings
    {
        private const string KeyInitialized = "Eternius_SettingsInitialized";
        private const string KeyPreset = "Eternius_GfxPreset";
        private const string KeyRenderScale = "Eternius_RenderScale";
        private const string KeyShadows = "Eternius_Shadows";
        private const string KeyPostFx = "Eternius_PostFx";
        private const string KeyWeather = "Eternius_WeatherFx";
        private const string KeyViewDist = "Eternius_ViewDist";
        private const string KeyTargetFps = "Eternius_TargetFps";
        private const string KeyResIdx = "Eternius_ResIndex";

        public static GraphicsPreset Preset { get; private set; } = GraphicsPreset.High;
        public static float RenderScale { get; private set; } = 1.0f;
        public static ShadowTier Shadows { get; private set; } = ShadowTier.High;
        public static bool PostProcessing { get; private set; } = true;
        public static bool WeatherEffects { get; private set; } = true;
        public static ViewDistanceTier ViewDistance { get; private set; } = ViewDistanceTier.Far;
        public static int TargetFps { get; private set; } = 60;
        public static int ResolutionIndex { get; private set; } = 0;

        public static bool IsInitialized => PlayerPrefs.GetInt(KeyInitialized, 0) == 1;

        public static readonly string[] ResolutionLabels = { "Native", "1920x1080", "1600x900", "1280x720" };

        private static bool _loaded;
        private static bool _hooked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void OnAfterSceneLoad()
        {
            Load();
            if (!_hooked)
            {
                SceneManager.sceneLoaded += HandleSceneLoaded;
                _hooked = true;
            }
            if (IsInitialized)
                ApplyAll(true);
            else
                ApplySceneOnly();
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Load();
            if (IsInitialized)
                ApplyAll(true);
            else
                ApplySceneOnly();
        }

        public static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            Preset = (GraphicsPreset)Mathf.Clamp(PlayerPrefs.GetInt(KeyPreset, (int)GraphicsPreset.High), 0, 2);
            RenderScale = Mathf.Clamp(PlayerPrefs.GetFloat(KeyRenderScale, 1.0f), 0.5f, 1.0f);
            Shadows = (ShadowTier)Mathf.Clamp(PlayerPrefs.GetInt(KeyShadows, (int)ShadowTier.High), 0, 3);
            PostProcessing = PlayerPrefs.GetInt(KeyPostFx, 1) == 1;
            WeatherEffects = PlayerPrefs.GetInt(KeyWeather, 1) == 1;
            ViewDistance = (ViewDistanceTier)Mathf.Clamp(PlayerPrefs.GetInt(KeyViewDist, (int)ViewDistanceTier.Far), 0, 2);
            TargetFps = PlayerPrefs.GetInt(KeyTargetFps, 60);
            ResolutionIndex = Mathf.Clamp(PlayerPrefs.GetInt(KeyResIdx, 0), 0, ResolutionLabels.Length - 1);
            EterniusAudio.LoadVolumeSettings();
        }

        private static void Save()
        {
            PlayerPrefs.SetInt(KeyInitialized, 1);
            PlayerPrefs.SetInt(KeyPreset, (int)Preset);
            PlayerPrefs.SetFloat(KeyRenderScale, RenderScale);
            PlayerPrefs.SetInt(KeyShadows, (int)Shadows);
            PlayerPrefs.SetInt(KeyPostFx, PostProcessing ? 1 : 0);
            PlayerPrefs.SetInt(KeyWeather, WeatherEffects ? 1 : 0);
            PlayerPrefs.SetInt(KeyViewDist, (int)ViewDistance);
            PlayerPrefs.SetInt(KeyTargetFps, TargetFps);
            PlayerPrefs.SetInt(KeyResIdx, ResolutionIndex);
            PlayerPrefs.Save();
        }

        public static void ApplyPreset(GraphicsPreset preset)
        {
            Load();
            Preset = preset;
            switch (preset)
            {
                case GraphicsPreset.Low:
                    RenderScale = 0.72f;
                    Shadows = ShadowTier.Low;
                    PostProcessing = false;
                    WeatherEffects = false;
                    ViewDistance = ViewDistanceTier.Short;
                    TargetFps = 45;
                    break;
                case GraphicsPreset.Medium:
                    RenderScale = 0.85f;
                    Shadows = ShadowTier.Medium;
                    PostProcessing = true;
                    WeatherEffects = true;
                    ViewDistance = ViewDistanceTier.Medium;
                    TargetFps = 60;
                    break;
                default:
                    RenderScale = 1.0f;
                    Shadows = ShadowTier.High;
                    PostProcessing = true;
                    WeatherEffects = true;
                    ViewDistance = ViewDistanceTier.Far;
                    TargetFps = 60;
                    break;
            }
            Save();
            ApplyAll(true);
        }

        public static void SetRenderScale(float scale)
        {
            Load();
            RenderScale = Mathf.Clamp(scale, 0.5f, 1.0f);
            Save();
            ApplyAll(true);
        }

        public static void SetShadows(ShadowTier tier)
        {
            Load();
            Shadows = tier;
            Save();
            ApplyAll(true);
        }

        public static void SetPostProcessing(bool enabled)
        {
            Load();
            PostProcessing = enabled;
            Save();
            ApplyAll(false);
        }

        public static void SetWeatherEffects(bool enabled)
        {
            Load();
            WeatherEffects = enabled;
            Save();
            ApplyAll(false);
        }

        public static void SetViewDistance(ViewDistanceTier tier)
        {
            Load();
            ViewDistance = tier;
            Save();
            ApplyAll(false);
        }

        public static void SetTargetFps(int fps)
        {
            Load();
            TargetFps = fps;
            Save();
            ApplyAll(false);
        }

        public static void ApplyDisplay(bool fullscreen, int resIndex)
        {
            Load();
            ResolutionIndex = Mathf.Clamp(resIndex, 0, ResolutionLabels.Length - 1);
            int w, h;
            switch (ResolutionIndex)
            {
                case 1: w = 1920; h = 1080; break;
                case 2: w = 1600; h = 900; break;
                case 3: w = 1280; h = 720; break;
                default:
                    w = Display.main != null ? Display.main.systemWidth : Screen.currentResolution.width;
                    h = Display.main != null ? Display.main.systemHeight : Screen.currentResolution.height;
                    break;
            }
            if (w > 320 && h > 200)
                Screen.SetResolution(w, h, fullscreen);
            else
                Screen.fullScreen = fullscreen;
            Save();
        }

        public static void CycleResolution()
        {
            int next = (ResolutionIndex + 1) % ResolutionLabels.Length;
            ApplyDisplay(Screen.fullScreen, next);
        }

        public static void ResetToDefaults()
        {
            _loaded = true;
            Preset = GraphicsPreset.High;
            RenderScale = 1.0f;
            Shadows = ShadowTier.High;
            PostProcessing = true;
            WeatherEffects = true;
            ViewDistance = ViewDistanceTier.Far;
            TargetFps = 60;
            ResolutionIndex = 0;
            Save();
            ApplyAll(true);

            if (EterniusAudio.Instance != null)
            {
                EterniusAudio.Instance.SetMuted(false);
                EterniusAudio.Instance.ApplyVolumeSettings(1.0f, 0.55f, 0.90f);
            }
            else
            {
                PlayerPrefs.SetInt("Eternius_Muted", 0);
                PlayerPrefs.SetFloat("Eternius_MasterVol", 1.0f);
                PlayerPrefs.SetFloat("Eternius_MusicVol", 0.55f);
                PlayerPrefs.SetFloat("Eternius_SfxVol", 0.90f);
                PlayerPrefs.Save();
                EterniusAudio.LoadVolumeSettings();
            }
        }

        public static void ApplyAll(bool applyQualityAssets = true)
        {
            Load();

            if (applyQualityAssets)
            {
                int qCount = QualitySettings.names.Length;
                if (qCount > 0)
                {
                    int targetQ = Preset == GraphicsPreset.Low ? 0 : qCount - 1;
                    if (QualitySettings.GetQualityLevel() != targetQ)
                        QualitySettings.SetQualityLevel(targetQ, true);
                }

                float shadowDist = Shadows switch
                {
                    ShadowTier.Off => 0f,
                    ShadowTier.Low => 28f,
                    ShadowTier.Medium => 52f,
                    _ => 85f,
                };
                int msaa = Preset == GraphicsPreset.Low ? 1 : (Preset == GraphicsPreset.Medium ? 2 : 4);

                ApplyToUrpAsset(GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset, shadowDist, msaa);
                var qRp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
                if (qRp != null && qRp != GraphicsSettings.currentRenderPipeline)
                    ApplyToUrpAsset(qRp, shadowDist, msaa);

                QualitySettings.shadows = Shadows switch
                {
                    ShadowTier.Off => UnityEngine.ShadowQuality.Disable,
                    ShadowTier.Low => UnityEngine.ShadowQuality.HardOnly,
                    _ => UnityEngine.ShadowQuality.All,
                };
            }

            if (TargetFps > 0)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = TargetFps;
            }
            else
            {
                QualitySettings.vSyncCount = 1;
                Application.targetFrameRate = -1;
            }

            ApplySceneOnly();
        }

        private static void ApplyToUrpAsset(UniversalRenderPipelineAsset urp, float shadowDist, int msaa)
        {
            if (urp == null) return;
            urp.renderScale = Mathf.Clamp(RenderScale, 0.5f, 1.0f);
            urp.msaaSampleCount = msaa;
            urp.shadowDistance = shadowDist;
        }

        private static void ApplySceneOnly()
        {
            Light sun = RenderSettings.sun;
            if (sun == null)
            {
                foreach (var l in Object.FindObjectsByType<Light>())
                    if (l.type == LightType.Directional) { sun = l; break; }
            }
            if (sun != null)
            {
                sun.shadows = Shadows switch
                {
                    ShadowTier.Off => LightShadows.None,
                    ShadowTier.Low => LightShadows.Hard,
                    _ => LightShadows.Soft,
                };
            }

            var cam = Camera.main;
            if (cam != null)
            {
                var uacd = cam.GetComponent<UniversalAdditionalCameraData>();
                if (uacd != null) uacd.renderPostProcessing = PostProcessing;

                bool isOpenWorld = SceneManager.GetActiveScene().name == "OpenWorld";
                cam.farClipPlane = isOpenWorld
                    ? ViewDistance switch { ViewDistanceTier.Short => 280f, ViewDistanceTier.Medium => 480f, _ => 800f }
                    : ViewDistance switch { ViewDistanceTier.Short => 130f, ViewDistanceTier.Medium => 210f, _ => 300f };
            }

            float pxErr = ViewDistance switch { ViewDistanceTier.Short => 12f, ViewDistanceTier.Medium => 7f, _ => 4f };
            float baseDist = ViewDistance switch { ViewDistanceTier.Short => 140f, ViewDistanceTier.Medium => 260f, _ => 500f };
            float treeDist = ViewDistance switch { ViewDistanceTier.Short => 160f, ViewDistanceTier.Medium => 300f, _ => 500f };
            float detailDist = ViewDistance switch { ViewDistanceTier.Short => 40f, ViewDistanceTier.Medium => 75f, _ => 120f };
            foreach (var t in Object.FindObjectsByType<Terrain>())
            {
                if (t == null) continue;
                t.heightmapPixelError = pxErr;
                t.basemapDistance = baseDist;
                t.treeDistance = treeDist;
                t.detailObjectDistance = detailDist;
            }

            var bw = Object.FindAnyObjectByType<EterniusBiomeWeather>();
            if (bw != null) bw.SetEffectsEnabled(WeatherEffects);
        }
    }
}
