using UnityEngine;

namespace Eternius.Gameplay
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class EterniusVFX
    {
        private static Material _additiveMat;
        private static Material _alphaMat;
        private static Texture2D _softDot;

        private static Texture2D GetSoftDot()
        {
            if (_softDot != null) return _softDot;
            int s = 32;
            _softDot = new Texture2D(s, s, TextureFormat.RGBA32, false);
            var cols = new Color32[s * s];
            float half = (s - 1) * 0.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float d = Mathf.Clamp01(Vector2.Distance(new Vector2(x, y), new Vector2(half, half)) / half);
                    float a = Mathf.Pow(1f - d, 2.1f);
                    cols[y * s + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            _softDot.SetPixels32(cols);
            _softDot.Apply(false);
            return _softDot;
        }

        public static Material SoftMaterial() => GetParticleMat(false);
        public static Material GlowMaterial() => GetParticleMat(true);

        private static Material GetParticleMat(bool additive)
        {
            if (additive && _additiveMat != null) return _additiveMat;
            if (!additive && _alphaMat != null) return _alphaMat;

            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Particles/Standard Unlit")
                ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader);
            mat.mainTexture = GetSoftDot();
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", GetSoftDot());
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            mat.renderQueue = 3050;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); // without this it draws as a solid square

            if (additive) _additiveMat = mat;
            else _alphaMat = mat;
            return mat;
        }

        public static Material Glow() => GetParticleMat(true); // soft additive dot
        public static Material Shade() => GetParticleMat(false); // soft see-through dot

        private static ParticleSystem CreateBurstPS(string name, Vector3 pos, float life, bool additive)
        {
            var go = new GameObject(name);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = GetParticleMat(additive);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            Object.Destroy(go, life + 0.35f);
            return ps;
        }

        public static void SpawnHitBurst(Vector3 pos, Color color)
        {
            var ps = CreateBurstPS("Vfx_HitBurst", pos, 0.42f, true);
            var main = ps.main;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.38f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 7.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.30f);
            main.startColor = new Color(color.r * 1.6f, color.g * 1.6f, color.b * 1.6f, 1f);
            main.gravityModifier = 0.25f;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.15f;
            AddSizeFade(ps);
            ps.Play();
        }

        public static void SpawnSlashArc(Vector3 pos, Quaternion rot, Color color)
        {
            var ps = CreateBurstPS("Vfx_SlashArc", pos, 0.32f, true);
            ps.transform.rotation = rot;
            var main = ps.main;
            main.loop = false;
            main.startLifetime = 0.22f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 4.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.38f);
            main.startColor = new Color(color.r * 1.8f, color.g * 1.8f, color.b * 1.8f, 0.95f);
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 12) });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 38f;
            sh.radius = 0.35f;
            AddSizeFade(ps);
            ps.Play();
        }

        public static void SpawnNovaBurst(Vector3 pos, float radius, Color color)
        {
            EterniusHeroController.SpawnExpandingRing(pos, radius, color, 0.42f);

            var ps = CreateBurstPS("Vfx_NovaBurst", pos + Vector3.up * 0.25f, 0.85f, true);
            var main = ps.main;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.78f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(radius * 0.7f, radius * 1.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.55f);
            main.startColor = new Color(color.r * 1.8f, color.g * 1.8f, color.b * 1.8f, 1f);
            main.gravityModifier = -0.15f;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 36) });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = 0.4f;
            sh.arc = 360f;
            AddSizeFade(ps);
            ps.Play();

            SpawnFlashLight(pos + Vector3.up * 1.0f, color, 5.5f, radius * 2.2f, 0.32f);
        }

        public static void SpawnSpellExplosion(Vector3 pos, float radius, Color color)
        {
            EterniusSpellFx.Explosion(pos, Mathf.Max(1.6f, radius), color);
            SpawnFlashLight(pos, color, 6f, Mathf.Max(7f, radius * 3f), 0.3f);
        }

        public static void SpawnDeathPuff(Vector3 pos, Color color)
        {
            var ps = CreateBurstPS("Vfx_DeathPuff", pos + Vector3.up * 0.9f, 1.15f, false);
            var main = ps.main;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 1.05f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 4.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.95f);
            main.startColor = new Color(color.r, color.g, color.b, 0.80f);
            main.gravityModifier = -0.18f;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 22) });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.45f;
            AddSizeFade(ps);
            ps.Play();

            SpawnHitBurst(pos + Vector3.up * 0.9f, new Color(1f, 0.82f, 0.35f));
        }

        public static void SpawnGateUnlockBurst(Vector3 pos, float width, Color color)
        {
            var ps = CreateBurstPS("Vfx_GateUnlock", pos + Vector3.up * 2.4f, 1.4f, true);
            var main = ps.main;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 6.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.56f);
            main.startColor = new Color(color.r * 1.9f, color.g * 1.9f, color.b * 1.9f, 1f);
            main.gravityModifier = -0.12f;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 42) });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(Mathf.Max(2f, width), 3.8f, 0.6f);
            AddSizeFade(ps);
            ps.Play();
            SpawnFlashLight(pos + Vector3.up * 2.5f, color, 7f, 16f, 0.55f);
        }

        public static void SpawnTransformPillar(Vector3 pos, Color color)
        {
            var ps = CreateBurstPS("Vfx_TransformPillar", pos + Vector3.up * 0.4f, 1.15f, true);
            var main = ps.main;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 8.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.52f);
            main.startColor = new Color(color.r * 1.9f, color.g * 1.9f, color.b * 1.9f, 1f);
            main.gravityModifier = -0.25f;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 40) });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 18f;
            sh.radius = 0.85f;
            ps.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            AddSizeFade(ps);
            ps.Play();
            EterniusHeroController.SpawnExpandingRing(pos + Vector3.up * 0.25f, 5.2f, color, 0.45f);
            SpawnFlashLight(pos + Vector3.up * 1.5f, color, 6.5f, 14f, 0.48f);
        }

        public static void AttachTorchFlame(Transform parent, Vector3 localPos, bool addPointLight, float lightRange = 9.5f, Color? flameColor = null)
        {
            Color col = flameColor ?? new Color(1f, 0.56f, 0.14f);
            var go = new GameObject("TorchFlameFX");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            var ps = go.AddComponent<ParticleSystem>();
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = GetParticleMat(true);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var main = ps.main;
            main.loop = true;
            main.maxParticles = 18;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.72f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 1.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.48f);
            main.startColor = new Color(col.r * 1.8f, col.g * 1.6f, col.b * 1.1f, 0.95f);
            main.gravityModifier = -0.25f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission;
            em.rateOverTime = 14f;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 12f;
            sh.radius = 0.10f;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            AddSizeFade(ps);
            ps.Play();

            if (addPointLight)
            {
                var lGo = new GameObject("TorchLight");
                lGo.transform.SetParent(go.transform, false);
                lGo.transform.localPosition = new Vector3(0f, 0f, 0.25f);
                var light = lGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = col;
                light.intensity = 4.2f;
                light.range = lightRange;
                light.shadows = LightShadows.None;
                var fl = lGo.AddComponent<EterniusLightFlicker>();
                fl.BaseIntensity = 4.2f;
                fl.Amplitude = 0.85f;
                fl.Speed = 6.2f;
            }
        }

        public static void AttachProjectileTrail(Transform parent, Color color, float size = 0.18f)
        {
            var go = new GameObject("BoltTrailFX");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            var ps = go.AddComponent<ParticleSystem>();
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = GetParticleMat(true);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var main = ps.main;
            main.loop = true;
            main.maxParticles = 24;
            main.startLifetime = 0.22f;
            main.startSpeed = 0.2f;
            main.startSize = size;
            main.startColor = new Color(color.r * 1.6f, color.g * 1.6f, color.b * 1.6f, 0.85f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 26f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = size * 0.35f;
            AddSizeFade(ps);
            ps.Play();
        }

        public static void AttachAmbientAura(Transform parent, Color color, float radius = 0.9f, float rate = 12f)
        {
            var go = new GameObject("AuraParticlesFX");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.3f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = GetParticleMat(true);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var main = ps.main;
            main.loop = true;
            main.maxParticles = 28;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
            main.startColor = new Color(color.r * 1.6f, color.g * 1.6f, color.b * 1.6f, 0.85f);
            main.gravityModifier = -0.18f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = rate;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = radius;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            AddSizeFade(ps);
            ps.Play();
        }

        private static void SpawnFlashLight(Vector3 pos, Color col, float intensity, float range, float dur)
        {
            var go = new GameObject("Vfx_FlashLight");
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            var fade = go.AddComponent<EterniusLightFade>();
            fade.Duration = dur;
            fade.StartIntensity = intensity;
        }

        private static void AddSizeFade(ParticleSystem ps)
        {
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            var curve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            sol.size = new ParticleSystem.MinMaxCurve(1f, curve);
        }
    }

    public class EterniusLightFlicker : MonoBehaviour
    {
        public float BaseIntensity = 4.2f;
        public float Amplitude = 0.85f;
        public float Speed = 6.2f;
        private Light _light;
        private float _seed;

        private void Awake()
        {
            _light = GetComponent<Light>();
            _seed = Mathf.Abs(transform.position.x * 13.7f + transform.position.z * 7.3f) % 100f;
        }

        private void Update()
        {
            if (_light == null) return;
            float n = Mathf.PerlinNoise(_seed, Time.time * Speed);
            _light.intensity = BaseIntensity + (n - 0.5f) * 2f * Amplitude;
        }
    }

    public class EterniusLightFade : MonoBehaviour
    {
        public float Duration = 0.3f;
        public float StartIntensity = 5f;
        private Light _light;
        private float _t;

        private void Awake() => _light = GetComponent<Light>();

        private void Update()
        {
            _t += Time.deltaTime;
            if (_light != null) _light.intensity = Mathf.Lerp(StartIntensity, 0f, Mathf.Clamp01(_t / Mathf.Max(0.01f, Duration)));
            if (_t >= Duration) Destroy(gameObject);
        }
    }
}
