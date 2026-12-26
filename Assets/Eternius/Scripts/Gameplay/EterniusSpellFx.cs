using UnityEngine;
using UnityEngine.Rendering;

namespace Eternius.Gameplay
{
    /// <summary>Layered spell effects built in code: comets, shockwaves, embers, smoke, scorch marks and lightning.</summary>
    public static class EterniusSpellFx
    {
        private static Texture2D _ringTex;
        private static Mesh _quad;

        /// <summary>A bolt: white-hot core, coloured halo, long tapering tail and shed sparks.</summary>
        public static void Comet(Transform bolt, Color colour, float size)
        {
            var follow = new GameObject("Comet").AddComponent<FollowFx>();
            follow.transform.position = bolt.position;
            follow.Target = bolt;

            // a strongly coloured bolt keeps a coloured heart; the white-hot core would wash it out
            Color.RGBToHSV(colour, out _, out float depth, out _);
            bool deep = depth > 0.75f;
            Color core = deep ? Color.Lerp(colour, Color.white, 0.15f) * 1.5f : Color.Lerp(colour, Color.white, 0.75f) * 2.4f;
            Glow(follow.transform, core, size * 2.2f);
            Glow(follow.transform, colour * (deep ? 1.1f : 1.4f), size * 6f);

            Tail(follow.transform, colour * (deep ? 1.4f : 2f), size * 2.6f, 0.28f);
            Tail(follow.transform, deep ? core : Color.white * 1.8f, size * 0.9f, 0.14f);

            var sparks = Particles(follow.transform, "Sparks", true);
            var main = sparks.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.3f, size * 0.9f);
            main.startColor = colour * (deep ? 1.3f : 2f);
            main.gravityModifier = 0.35f;
            var emission = sparks.emission;
            emission.rateOverTime = 55f;
            var shape = sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = size * 0.6f;
            sparks.Play();
            follow.Sparks = sparks;
        }

        /// <summary>A ring of force racing out across the ground.</summary>
        public static void Shockwave(Vector3 pos, float radius, Color colour, float duration)
        {
            pos = OnGround(pos) + Vector3.up * 0.09f;
            Decal(pos, radius * 2.1f, colour * 1.4f, Ring(), true, duration + 0.15f, 0.15f, 1f);
            Decal(pos + Vector3.up * 0.02f, radius * 1.5f, colour * 0.7f, Ring(), true, duration * 1.5f, 0.1f, 1f);
            Decal(pos, radius * 1.6f, colour * 0.45f, null, true, duration, 0.5f, 1f);

            var dust = Particles(null, "Dust", false);
            dust.transform.SetPositionAndRotation(pos, Quaternion.Euler(-90f, 0f, 0f));
            var main = dust.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(radius * 1.2f, radius * 2.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
            main.startColor = new Color(0.45f, 0.38f, 0.3f, 0.35f);
            Burst(dust, 26);
            var shape = dust.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.4f;
            var drag = dust.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 3f;
            Fade(dust);
            dust.Play();
            Object.Destroy(dust.gameObject, 1.2f);
        }

        /// <summary>Flash, streaking embers, rolling smoke and a mark left on the ground.</summary>
        public static void Explosion(Vector3 pos, float radius, Color colour)
        {
            var flash = new GameObject("Flash").AddComponent<FadeFx>();
            flash.transform.position = pos;
            Glow(flash.transform, Color.Lerp(colour, Color.white, 0.6f) * 2.5f, radius * 1.3f);
            flash.Duration = 0.18f;
            flash.Grow = 1.6f;

            var embers = Particles(null, "Embers", true);
            embers.transform.position = pos;
            var main = embers.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(radius * 1.2f, radius * 3.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
            main.startColor = new ParticleSystem.MinMaxGradient(colour * 2.5f, Color.Lerp(colour, Color.white, 0.7f) * 2f);
            main.gravityModifier = 1.1f;
            Burst(embers, 46);
            var shape = embers.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.25f;
            embers.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var streak = embers.GetComponent<ParticleSystemRenderer>();
            streak.renderMode = ParticleSystemRenderMode.Stretch;
            streak.velocityScale = 0.06f;
            streak.lengthScale = 1.5f;
            Fade(embers);
            embers.Play();
            Object.Destroy(embers.gameObject, 1.3f);

            var smoke = Particles(null, "Smoke", false);
            smoke.transform.position = pos;
            main = smoke.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(radius * 0.35f, radius * 0.75f);
            main.startColor = new Color(0.12f, 0.09f, 0.11f, 0.45f);
            main.gravityModifier = -0.08f;
            Burst(smoke, 10);
            shape = smoke.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius * 0.2f;
            Fade(smoke);
            smoke.Play();
            Object.Destroy(smoke.gameObject, 1.8f);

            Shockwave(pos, radius, colour, 0.34f);
            Decal(OnGround(pos) + Vector3.up * 0.05f, radius * 1.3f, new Color(0.02f, 0.01f, 0.01f, 0.7f), null, false, 4f, 1f, 1f);
        }

        /// <summary>A forked bolt from the sky.</summary>
        public static void Lightning(Vector3 target, Color colour)
        {
            var root = new GameObject("Lightning").AddComponent<BoltFx>();
            root.Top = target + new Vector3(Random.Range(-2f, 2f), 14f, Random.Range(-2f, 2f));
            root.Bottom = target;
            root.Colour = colour;
            Explosion(target + Vector3.up * 0.4f, 3f, colour);
        }

        /// <summary>Motes of light rising around someone being healed or strengthened.</summary>
        public static void Motes(Transform around, Color colour)
        {
            var motes = Particles(around, "Motes", true);
            motes.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var main = motes.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.2f);
            main.startColor = colour * 2.2f;
            main.duration = 0.8f;
            var emission = motes.emission;
            emission.rateOverTime = 45f;
            var shape = motes.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.9f;
            Fade(motes);
            motes.Play();
            Object.Destroy(motes.gameObject, 2.4f);
        }

        private static Vector3 OnGround(Vector3 p)
        {
            var hits = Physics.RaycastAll(p + Vector3.up * 1.5f, Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            var result = new Vector3(p.x, p.y - 0.3f, p.z);
            var hero = EterniusHeroController.Instance;
            foreach (var h in hits)
                if (h.distance < best && (hero == null || !h.collider.transform.IsChildOf(hero.transform)))
                {
                    best = h.distance;
                    result = h.point;
                }
            return result;
        }

        private static Material Additive() => EterniusVFX.GlowMaterial();

        private static void Glow(Transform parent, Color colour, float size)
        {
            var ps = Particles(parent, "Glow", true);
            var main = ps.main;
            main.loop = true;
            main.startLifetime = 10f;
            main.startSpeed = 0f;
            main.startSize = size;
            main.startColor = colour;
            main.maxParticles = 1;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            var shape = ps.shape;
            shape.enabled = false;
            ps.Play();
        }

        private static void Tail(Transform parent, Color colour, float width, float time)
        {
            var go = new GameObject("Tail");
            go.transform.SetParent(parent, false);
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = Additive();
            trail.time = time;
            trail.widthCurve = AnimationCurve.Linear(0f, width, 1f, 0f);
            trail.startColor = colour;
            trail.endColor = new Color(colour.r, colour.g, colour.b, 0f);
            trail.minVertexDistance = 0.08f;
            trail.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static ParticleSystem Particles(Transform parent, string name, bool additive)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = additive ? Additive() : EterniusVFX.SoftMaterial();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        private static void Burst(ParticleSystem ps, short count)
        {
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, count) });
        }

        private static void Fade(ParticleSystem ps)
        {
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;
        }

        private static Texture2D Ring()
        {
            if (_ringTex != null) return _ringTex;
            const int s = 256;
            _ringTex = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float u = (x + .5f) / s * 2f - 1f, v = (y + .5f) / s * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v), a = Mathf.Atan2(v, u);
                    float ragged = 0.82f + 0.18f * Mathf.PerlinNoise(a * 6f + 10f, r * 3f);
                    float edge = r < 0.92f ? Mathf.Pow(Mathf.Clamp01((r - 0.45f) / 0.47f), 4f) : Mathf.Clamp01((0.99f - r) / 0.07f);
                    px[y * s + x] = new Color(1f, 1f, 1f, edge * ragged);
                }
            _ringTex.SetPixels(px);
            _ringTex.Apply(true);
            return _ringTex;
        }

        // a flat picture laid on the ground that spreads out and fades
        private static void Decal(Vector3 pos, float size, Color colour, Texture2D tex, bool glow, float duration, float startScale, float endScale)
        {
            if (_quad == null)
            {
                _quad = new Mesh { name = "GroundQuad" };
                _quad.vertices = new[] { new Vector3(-.5f, 0f, -.5f), new Vector3(-.5f, 0f, .5f), new Vector3(.5f, 0f, .5f), new Vector3(.5f, 0f, -.5f) };
                _quad.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
                _quad.colors = new[] { Color.white, Color.white, Color.white, Color.white };
                _quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            }
            var go = new GameObject("GroundFx");
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, Random.value * 360f, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = _quad;
            var r = go.AddComponent<MeshRenderer>();
            var mat = new Material(glow ? Additive() : EterniusVFX.SoftMaterial());
            if (tex != null) { mat.mainTexture = tex; mat.SetTexture("_BaseMap", tex); }
            mat.SetColor("_BaseColor", colour);
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            var fx = go.AddComponent<FadeFx>();
            fx.Duration = duration;
            fx.From = size * startScale;
            fx.Grow = size * endScale;
            fx.Mat = mat;
            fx.Colour = colour;
        }

        private class FollowFx : MonoBehaviour
        {
            public Transform Target;
            public ParticleSystem Sparks;
            private float _gone = -1f;

            private void LateUpdate()
            {
                if (Target != null) { transform.position = Target.position; return; }
                if (_gone >= 0f) return;
                _gone = Time.time;
                if (Sparks != null) Sparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                foreach (var ps in GetComponentsInChildren<ParticleSystem>())
                    if (ps != Sparks) ps.gameObject.SetActive(false);
                Destroy(gameObject, 0.6f);
            }
        }

        private class FadeFx : MonoBehaviour
        {
            public float Duration = 0.3f, From = 0f, Grow = 1f;
            public Material Mat;
            public Color Colour;
            private float _t;

            private void Start() => Step(0f);

            private void Update()
            {
                _t += Time.deltaTime;
                float u = Mathf.Clamp01(_t / Duration);
                Step(u);
                if (u >= 1f) Destroy(gameObject);
            }

            private void Step(float u)
            {
                float spread = 1f - (1f - u) * (1f - u);
                transform.localScale = Vector3.one * Mathf.Max(0.05f, Mathf.Lerp(From > 0f ? From : 1f, Grow, spread));
                if (Mat == null) return;
                var c = Colour;
                c.a *= 1f - u * u;
                Mat.SetColor("_BaseColor", c);
            }

            private void OnDestroy()
            {
                if (Mat != null) Destroy(Mat);
            }
        }

        private class BoltFx : MonoBehaviour
        {
            public Vector3 Top, Bottom;
            public Color Colour;
            private LineRenderer[] _lines;
            private float _t, _next;

            private void Start()
            {
                _lines = new LineRenderer[3];
                for (int i = 0; i < 3; i++)
                {
                    var line = new GameObject("Fork").AddComponent<LineRenderer>();
                    line.transform.SetParent(transform, false);
                    line.sharedMaterial = Additive();
                    line.shadowCastingMode = ShadowCastingMode.Off;
                    line.positionCount = i == 0 ? 14 : 6;
                    line.widthMultiplier = i == 0 ? 0.55f : 0.22f;
                    _lines[i] = line;
                }
            }

            private void Update()
            {
                _t += Time.deltaTime;
                if (_t > 0.32f) { Destroy(gameObject); return; }
                if (Time.time < _next) return;
                _next = Time.time + 0.05f;
                var colour = Color.Lerp(Colour, Color.white, 0.6f) * 3f * (1f - _t / 0.4f);
                colour.a = 1f;
                for (int i = 0; i < 3; i++)
                {
                    var line = _lines[i];
                    Vector3 from = i == 0 ? Top : _lines[0].GetPosition(3 + i * 3);
                    Vector3 to = i == 0 ? Bottom : from + new Vector3(Random.Range(-2.5f, 2.5f), -Random.Range(1.5f, 3.5f), Random.Range(-2.5f, 2.5f));
                    for (int n = 0; n < line.positionCount; n++)
                    {
                        float u = n / (line.positionCount - 1f);
                        var jag = n == 0 || n == line.positionCount - 1 ? Vector3.zero : Random.insideUnitSphere * 0.55f;
                        line.SetPosition(n, Vector3.Lerp(from, to, u) + jag);
                    }
                    line.startColor = line.endColor = colour;
                }
            }
        }
    }
}
