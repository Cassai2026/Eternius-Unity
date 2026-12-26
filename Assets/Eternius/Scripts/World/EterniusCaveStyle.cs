using UnityEngine;

namespace Eternius.World
{
    public enum CaveOutline { Round, Octagon }

    /// <summary>
    /// Visual, lighting, sizing and layout settings for a closed or floating boss room built by EterniusCaveLevel.
    /// Level 17 uses "hollow", keeping its original values unchanged.
    /// </summary>
    public class CaveStyle
    {
        public string Name;
        public int Seed;
        public CaveOutline Outline = CaveOutline.Round;
        public float CeilingHeight = 35f;
        public bool HasCeiling = true;
        public bool HasWalls = true;

        // Surfaces
        public string FloorSurface = "rock";
        public Color FloorColor = new Color(0.30f, 0.52f, 0.78f);
        public float FloorSmoothness = 0.22f;
        public float FloorBumpScale = 0.35f;
        public float FloorTileScale = 16f;

        public string WallSurface = "rock";
        public Color WallColor = new Color(0.36f, 0.62f, 1f);
        public float WallSmoothness = 0.10f;

        public Color AccentColor = new Color(0.45f, 0.85f, 1f);
        public Color DangerColor = new Color(1f, 0.3f, 0.3f);

        // Atmosphere & lighting
        public Color FogColor = new Color(0.06f, 0.2f, 0.42f);
        public float FogDensity = 0.012f;
        public Color SkyColor = new Color(0.06f, 0.2f, 0.42f);
        public Color AmbientSky = new Color(0.55f, 0.82f, 1.3f);
        public Color AmbientEquator = new Color(0.42f, 0.68f, 1.15f);
        public Color AmbientGround = new Color(0.18f, 0.32f, 0.6f);
        public Color SunColor = new Color(0.55f, 0.75f, 1f);
        public float SunIntensity = 1.5f;
        public Vector3 SunEuler = new Vector3(55f, -20f, 0f);
        public float ShadowStrength = 0.6f;

        // Post-processing
        public float BloomIntensity = 1.1f;
        public float BloomThreshold = 1.05f;
        public float BloomScatter = 0.68f;
        public float Contrast = 10f;
        public float PostExposure = 0.3f;

        // Camera
        public float CameraPitch = 17f;
        public float CameraExploreRadius = 16f;
        public float CameraBossRadius = 20f;
        public float CameraMaxRadius = 24f;

        // Boss presentation
        public bool IsDarkGodRoom;
        public float BossTargetHeight = 7.2f;
        public float BossHoverWorld = 0f;
        public Color WakeBurstColor = new Color(0.45f, 0.85f, 1f);

        public static string Normalize(string style)
        {
            if (string.IsNullOrEmpty(style)) return "hollow";
            return style.Trim().ToLowerInvariant();
        }

        public static CaveStyle For(string styleName)
        {
            switch (Normalize(styleName))
            {
                case "scales":
                    return new CaveStyle
                    {
                        Name = "scales",
                        Seed = 18,
                        Outline = CaveOutline.Octagon,
                        CeilingHeight = 28f,
                        HasCeiling = true,
                        HasWalls = true,
                        FloorSurface = "tile",
                        FloorColor = new Color(0.32f, 0.26f, 0.16f),
                        FloorSmoothness = 0.28f,
                        FloorBumpScale = 0.45f,
                        FloorTileScale = 12f,
                        WallSurface = "sand",
                        WallColor = new Color(0.56f, 0.42f, 0.20f),
                        WallSmoothness = 0.14f,
                        AccentColor = new Color(0.227f, 0.839f, 0.816f), // #3ad6d0 turquoise
                        DangerColor = new Color(0.627f, 0.361f, 1f),     // #a05cff violet
                        FogColor = new Color(0.14f, 0.10f, 0.045f),
                        FogDensity = 0.0085f,
                        SkyColor = new Color(0.14f, 0.10f, 0.045f),
                        AmbientSky = new Color(0.88f, 0.72f, 0.42f),
                        AmbientEquator = new Color(0.66f, 0.50f, 0.26f),
                        AmbientGround = new Color(0.26f, 0.19f, 0.09f),
                        SunColor = new Color(1f, 0.86f, 0.56f),
                        SunIntensity = 2.6f,
                        SunEuler = new Vector3(52f, -22f, 0f),
                        ShadowStrength = 0.55f,
                        BloomIntensity = 1.05f,
                        BloomThreshold = 1.05f,
                        BloomScatter = 0.66f,
                        Contrast = 12f,
                        PostExposure = 1.0f,
                        CameraPitch = 17f,
                        CameraExploreRadius = 16f,
                        CameraBossRadius = 21f,
                        CameraMaxRadius = 25f,
                        IsDarkGodRoom = true,
                        BossTargetHeight = 7.2f,
                        BossHoverWorld = 0f,
                        WakeBurstColor = new Color(0.627f, 0.361f, 1f),
                    };

                case "forge":
                    return new CaveStyle
                    {
                        Name = "forge",
                        Seed = 19,
                        Outline = CaveOutline.Round,
                        CeilingHeight = 30f,
                        HasCeiling = true,
                        HasWalls = true,
                        FloorSurface = "snow",
                        FloorColor = new Color(0.42f, 0.56f, 0.74f),
                        FloorSmoothness = 0.25f,
                        FloorBumpScale = 0.22f,
                        FloorTileScale = 14f,
                        WallSurface = "rock",
                        WallColor = new Color(0.64f, 0.80f, 0.96f),
                        WallSmoothness = 0.36f,
                        AccentColor = new Color(1f, 0.616f, 0.235f),    // #ff9d3c molten orange
                        DangerColor = new Color(1f, 0.231f, 0.231f),    // #ff3b3b red
                        FogColor = new Color(0.26f, 0.40f, 0.58f),
                        FogDensity = 0.0080f,
                        SkyColor = new Color(0.26f, 0.40f, 0.58f),
                        AmbientSky = new Color(0.48f, 0.60f, 0.80f),
                        AmbientEquator = new Color(0.40f, 0.50f, 0.68f),
                        AmbientGround = new Color(0.62f, 0.42f, 0.24f), // warm glow from below
                        SunColor = new Color(0.88f, 0.95f, 1f),
                        SunIntensity = 1.0f,
                        SunEuler = new Vector3(54f, -18f, 0f),
                        ShadowStrength = 0.45f,
                        BloomIntensity = 1.0f,
                        BloomThreshold = 1.3f,
                        BloomScatter = 0.64f,
                        Contrast = 10f,
                        PostExposure = -0.25f,
                        CameraPitch = 17f,
                        CameraExploreRadius = 16f,
                        CameraBossRadius = 21f,
                        CameraMaxRadius = 25f,
                        IsDarkGodRoom = true,
                        BossTargetHeight = 7.2f,
                        BossHoverWorld = 0f,
                        WakeBurstColor = new Color(0.75f, 0.92f, 1f),
                    };

                case "archive":
                    return new CaveStyle
                    {
                        Name = "archive",
                        Seed = 20,
                        Outline = CaveOutline.Round,
                        CeilingHeight = 34f,
                        HasCeiling = false,
                        HasWalls = false,
                        FloorSurface = "tile",
                        FloorColor = new Color(0.36f, 0.34f, 0.56f),
                        FloorSmoothness = 0.26f,
                        FloorBumpScale = 0.35f,
                        FloorTileScale = 12f,
                        WallSurface = "tile",
                        WallColor = new Color(0.28f, 0.25f, 0.46f),
                        WallSmoothness = 0.16f,
                        AccentColor = new Color(1f, 0.812f, 0.541f),    // #ffcf8a candle gold
                        DangerColor = new Color(1f, 0.251f, 0.345f),    // #ff4058 crimson red
                        FogColor = new Color(0.06f, 0.05f, 0.16f),
                        FogDensity = 0.0045f,
                        SkyColor = new Color(0.04f, 0.03f, 0.11f),
                        AmbientSky = new Color(0.58f, 0.54f, 0.92f),
                        AmbientEquator = new Color(0.46f, 0.42f, 0.72f),
                        AmbientGround = new Color(0.22f, 0.19f, 0.36f),
                        SunColor = new Color(0.80f, 0.82f, 1f),
                        SunIntensity = 1.55f,
                        SunEuler = new Vector3(44f, 180f, 0f), // moonlight from behind the boss
                        ShadowStrength = 0.48f,
                        BloomIntensity = 1.15f,
                        BloomThreshold = 1.05f,
                        BloomScatter = 0.68f,
                        Contrast = 10f,
                        PostExposure = 0.35f,
                        CameraPitch = 17f,
                        CameraExploreRadius = 16f,
                        CameraBossRadius = 21f,
                        CameraMaxRadius = 25f,
                        IsDarkGodRoom = true,
                        BossTargetHeight = 6.4f,
                        BossHoverWorld = 1.15f,
                        WakeBurstColor = new Color(1f, 0.251f, 0.345f),
                    };

                default: // "hollow" — Level 17, Jormungandr's Hollow (exact original settings)
                    return new CaveStyle
                    {
                        Name = "hollow",
                        Seed = 17,
                        Outline = CaveOutline.Round,
                        CeilingHeight = 35f,
                        HasCeiling = true,
                        HasWalls = true,
                        FloorSurface = "rock",
                        FloorColor = new Color(0.30f, 0.52f, 0.78f),
                        FloorSmoothness = 0.22f,
                        FloorBumpScale = 0.35f,
                        FloorTileScale = 16f,
                        WallSurface = "rock",
                        WallColor = new Color(0.36f, 0.62f, 1f),
                        WallSmoothness = 0.10f,
                        AccentColor = new Color(0.45f, 0.85f, 1f),
                        DangerColor = new Color(0.25f, 0.86f, 0.12f),
                        FogColor = new Color(0.06f, 0.2f, 0.42f),
                        FogDensity = 0.012f,
                        SkyColor = new Color(0.06f, 0.2f, 0.42f),
                        AmbientSky = new Color(0.55f, 0.82f, 1.3f),
                        AmbientEquator = new Color(0.42f, 0.68f, 1.15f),
                        AmbientGround = new Color(0.18f, 0.32f, 0.6f),
                        SunColor = new Color(0.55f, 0.75f, 1f),
                        SunIntensity = 1.5f,
                        SunEuler = new Vector3(55f, -20f, 0f),
                        ShadowStrength = 0.6f,
                        BloomIntensity = 1.1f,
                        BloomThreshold = 1.05f,
                        BloomScatter = 0.68f,
                        Contrast = 10f,
                        PostExposure = 0.3f,
                        CameraPitch = 17f,
                        CameraExploreRadius = 16f,
                        CameraBossRadius = 20f,
                        CameraMaxRadius = 24f,
                        IsDarkGodRoom = false,
                        BossTargetHeight = 0f,
                        BossHoverWorld = 0f,
                        WakeBurstColor = new Color(0.45f, 0.85f, 1f),
                    };
            }
        }
    }
}
