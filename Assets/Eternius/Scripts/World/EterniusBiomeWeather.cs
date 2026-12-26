using Eternius.Core;
using Eternius.Data;
using UnityEngine;
using UnityEngine.Rendering;

namespace Eternius.World
{
    public class EterniusBiomeWeather : MonoBehaviour
    {
        private ParticleSystem _weatherPs;
        private ParticleSystem _mistPs;
        private Material _skyMat;
        private Material _particleMat;
        private Material _mistMat;
        private Texture2D _mistTex;
        private Transform _followTarget;
        private bool _effectsEnabled = true;

        public void SetFollowTarget(Transform target)
        {
            _followTarget = target;
        }

        public void SetEffectsEnabled(bool enabled)
        {
            _effectsEnabled = enabled;
            if (_weatherPs != null)
            {
                if (enabled) { if (!_weatherPs.isPlaying) _weatherPs.Play(); }
                else _weatherPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            if (_mistPs != null)
            {
                if (enabled) { if (!_mistPs.isPlaying) _mistPs.Play(); }
                else _mistPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        public void ApplyBiome(LevelData level, EterniusAssetCatalog catalog)
        {
            if (level == null) return;
            var b = level.biome;

            if (catalog != null)
            {
                var skyTex = catalog.GetTexture($"Textures/Skies/sky_{level.id}.png");
                if (skyTex != null)
                {
                    if (_skyMat == null)
                    {
                        var skyShader = Shader.Find("Skybox/Panoramic");
                        if (skyShader != null) _skyMat = new Material(skyShader);
                    }
                    if (_skyMat != null)
                    {
                        _skyMat.SetTexture("_MainTex", skyTex);
                        _skyMat.SetFloat("_Mapping", 1f);
                        _skyMat.SetFloat("_Exposure", level.levelNumber <= 1 ? 0.55f : 0.72f);
                        RenderSettings.skybox = _skyMat;
                    }
                }
            }

            if (b != null)
            {
                Color fogCol;
                if (level.levelNumber <= 1)
                {
                    // Dark-fantasy raking moonlight & deep readable slate shadows (never pitch black, never snow wash)
                    RenderSettings.ambientMode = AmbientMode.Trilight;
                    RenderSettings.ambientSkyColor = EterniusCoords.ParseHex("#46536E", new Color(0.27f, 0.33f, 0.43f));
                    RenderSettings.ambientEquatorColor = EterniusCoords.ParseHex("#2D3548", new Color(0.18f, 0.21f, 0.28f));
                    RenderSettings.ambientGroundColor = EterniusCoords.ParseHex("#18171E", new Color(0.09f, 0.09f, 0.12f));

                    RenderSettings.fog = true;
                    RenderSettings.fogMode = FogMode.ExponentialSquared;
                    fogCol = EterniusCoords.ParseHex("#13161E", new Color(0.075f, 0.086f, 0.118f));
                    RenderSettings.fogColor = fogCol;
                    RenderSettings.fogDensity = 0.0085f;
                }
                else
                {
                    // Levels 2-14: use each level's real biome palette
                    Color skyCol = EterniusCoords.ParseHex(b.hemiSky, new Color(0.42f, 0.49f, 0.66f));
                    Color gndCol = EterniusCoords.ParseHex(b.hemiGround, new Color(0.11f, 0.13f, 0.19f));
                    RenderSettings.ambientMode = AmbientMode.Trilight;
                    RenderSettings.ambientSkyColor = skyCol;
                    RenderSettings.ambientGroundColor = gndCol;
                    RenderSettings.ambientEquatorColor = Color.Lerp(skyCol, gndCol, 0.55f);

                    RenderSettings.fog = true;
                    RenderSettings.fogMode = FogMode.ExponentialSquared;
                    fogCol = EterniusCoords.ParseHex(b.fog, new Color(0.11f, 0.13f, 0.19f));
                    RenderSettings.fogColor = fogCol;
                    RenderSettings.fogDensity = b.fogDensity > 0f ? Mathf.Clamp(b.fogDensity * 55f, 0.0045f, 0.025f) : 0.0068f;
                }

                Light sun = RenderSettings.sun;
                if (sun == null)
                {
                    foreach (var l in FindObjectsByType<Light>())
                        if (l.type == LightType.Directional) { sun = l; break; }
                }
                if (sun != null)
                {
                    if (level.levelNumber <= 1)
                    {
                        sun.color = EterniusCoords.ParseHex("#C8D4E6", new Color(0.78f, 0.83f, 0.90f));
                        sun.intensity = 1.85f;
                        sun.shadowStrength = 0.88f;
                        sun.shadows = LightShadows.Soft;
                        sun.transform.rotation = Quaternion.Euler(36f, -125f, 0f);
                    }
                    else
                    {
                        sun.color = EterniusCoords.ParseHex(b.sun, Color.white);
                        sun.intensity = b.sunInt > 0.05f ? Mathf.Clamp(b.sunInt * 0.85f, 1.15f, 2.55f) : 1.95f;
                        sun.shadows = LightShadows.Soft;
                        if (b.sunDir != null && b.sunDir.Length >= 3)
                        {
                            Vector3 dir = new Vector3(-b.sunDir[0] * EterniusCoords.XSign, -Mathf.Abs(b.sunDir[1]), -b.sunDir[2]);
                            if (dir.sqrMagnitude > 0.0001f)
                                sun.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                        }
                    }
                }

                ConfigureWeather(b.weather ?? "dust");
                ConfigureGroundMist(fogCol);
            }

            DynamicGI.UpdateEnvironment();
        }

        private void LateUpdate()
        {
            if (_followTarget == null && Camera.main != null) _followTarget = Camera.main.transform;
            if (_followTarget == null) return;

            if (_weatherPs != null)
                _weatherPs.transform.position = _followTarget.position + Vector3.up * 8.5f;
            if (_mistPs != null)
                _mistPs.transform.position = new Vector3(_followTarget.position.x, _followTarget.position.y + 0.65f, _followTarget.position.z);
        }

        private void ConfigureGroundMist(Color mistTint)
        {
            Color mistColor = new Color(
                Mathf.Clamp01(mistTint.r * 1.65f + 0.06f),
                Mathf.Clamp01(mistTint.g * 1.65f + 0.06f),
                Mathf.Clamp01(mistTint.b * 1.65f + 0.06f),
                0.14f);
            if (_mistPs != null)
            {
                var existingMain = _mistPs.main;
                existingMain.startColor = mistColor;
                return;
            }

            _mistTex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            var cols = new Color32[32 * 32];
            for (int y = 0; y < 32; y++)
            {
                for (int x = 0; x < 32; x++)
                {
                    float d = Mathf.Clamp01(Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f)) / 15.5f);
                    float a = Mathf.Pow(1f - d, 2.4f);
                    cols[y * 32 + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            _mistTex.SetPixels32(cols);
            _mistTex.Apply(false);

            var go = new GameObject("GroundMistFX");
            go.transform.SetParent(transform, false);
            _mistPs = go.AddComponent<ParticleSystem>();
            var r = go.GetComponent<ParticleSystemRenderer>();
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            _mistMat = new Material(shader);
            _mistMat.mainTexture = _mistTex;
            if (_mistMat.HasProperty("_BaseMap")) _mistMat.SetTexture("_BaseMap", _mistTex);
            if (_mistMat.HasProperty("_Surface")) _mistMat.SetFloat("_Surface", 1f);
            if (_mistMat.HasProperty("_SrcBlend")) _mistMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (_mistMat.HasProperty("_DstBlend")) _mistMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            if (_mistMat.HasProperty("_ZWrite")) _mistMat.SetInt("_ZWrite", 0);
            _mistMat.renderQueue = 3000;
            _mistMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); // without this the mist is solid blue squares
            r.sharedMaterial = _mistMat;
            r.shadowCastingMode = ShadowCastingMode.Off;

            var main = _mistPs.main;
            main.loop = true;
            main.maxParticles = 28;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.5f, 8.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
            main.startSize = new ParticleSystem.MinMaxCurve(5.5f, 9.5f);
            main.startColor = mistColor;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = _mistPs.emission;
            em.rateOverTime = 4.2f;

            var sh = _mistPs.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(34f, 1.2f, 34f);

            var col = _mistPs.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) }
            );
            col.color = grad;
            _effectsEnabled = EterniusSettings.IsInitialized ? EterniusSettings.WeatherEffects : _effectsEnabled;
            if (_effectsEnabled) _mistPs.Play();
            else _mistPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void ConfigureWeather(string weather)
        {
            if (_weatherPs == null)
            {
                var go = new GameObject("BiomeWeatherFX");
                go.transform.SetParent(transform, false);
                _weatherPs = go.AddComponent<ParticleSystem>();
                var renderer = go.GetComponent<ParticleSystemRenderer>();
                _particleMat = new Material(Gameplay.EterniusVFX.SoftMaterial()); // soft dot, not a square
                if (renderer != null && _particleMat != null) renderer.sharedMaterial = _particleMat;
            }

            string w = (weather ?? "dust").ToLowerInvariant();
            Color col = new Color(0.88f, 0.80f, 0.65f, 0.35f);
            float size = 0.09f;
            float gravity = 0.03f;
            float speed = 0.7f;
            float rate = 16f;

            switch (w)
            {
                case "snow": col = new Color(0.85f, 0.90f, 1f, 0.70f); size = 0.12f; gravity = 0.18f; speed = 0.7f; rate = 24f; break;
                case "ash": col = new Color(0.45f, 0.42f, 0.46f, 0.55f); size = 0.10f; gravity = 0.06f; speed = 0.8f; rate = 22f; break;
                case "embers": col = new Color(1f, 0.42f, 0.12f, 0.85f); size = 0.10f; gravity = -0.18f; speed = 1.0f; rate = 20f; break;
                case "rain":
                case "spray": col = new Color(0.65f, 0.78f, 0.95f, 0.48f); size = 0.07f; gravity = 1.3f; speed = 3.2f; rate = 34f; break;
                case "sand": col = new Color(0.82f, 0.68f, 0.46f, 0.40f); size = 0.12f; gravity = 0.05f; speed = 2.4f; rate = 22f; break;
                case "pages": col = new Color(0.92f, 0.86f, 0.72f, 0.65f); size = 0.18f; gravity = 0.08f; speed = 1.1f; rate = 20f; break;
                case "prism": col = new Color(0.88f, 0.72f, 1f, 0.62f); size = 0.11f; gravity = -0.08f; speed = 0.9f; rate = 22f; break;
                case "fireflies": col = new Color(0.95f, 0.92f, 0.42f, 0.85f); size = 0.10f; gravity = -0.04f; speed = 0.6f; rate = 20f; break;
                case "redsand": col = new Color(0.80f, 0.42f, 0.22f, 0.48f); size = 0.12f; gravity = 0.05f; speed = 2.6f; rate = 26f; break;
                case "sunmotes": col = new Color(1f, 0.90f, 0.50f, 0.65f); size = 0.10f; gravity = -0.06f; speed = 0.5f; rate = 20f; break;
                case "leaves": col = new Color(0.72f, 0.20f, 0.32f, 0.70f); size = 0.14f; gravity = 0.14f; speed = 1.2f; rate = 22f; break;
                default: col = new Color(0.95f, 0.72f, 0.38f, 0.45f); size = 0.09f; gravity = -0.05f; speed = 0.6f; rate = 14f; break;
            }

            if (_particleMat != null)
            {
                _particleMat.color = col;
                if (_particleMat.HasProperty("_BaseColor")) _particleMat.SetColor("_BaseColor", col);
            }

            var main = _weatherPs.main;
            main.loop = true;
            main.maxParticles = 70;
            main.startLifetime = 4.2f;
            main.startSpeed = speed;
            main.startSize = size;
            main.startColor = col;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = _weatherPs.emission;
            emission.rateOverTime = rate;

            var shape = _weatherPs.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(30f, 3f, 30f);

            _effectsEnabled = EterniusSettings.IsInitialized ? EterniusSettings.WeatherEffects : _effectsEnabled;
            if (_effectsEnabled)
            {
                if (!_weatherPs.isPlaying) _weatherPs.Play();
            }
            else
            {
                _weatherPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private void OnDestroy()
        {
            if (_skyMat != null) Destroy(_skyMat);
            if (_particleMat != null) Destroy(_particleMat);
            if (_mistMat != null) Destroy(_mistMat);
            if (_mistTex != null) Destroy(_mistTex);
        }
    }
}
