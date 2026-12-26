using System.Collections.Generic;
using Eternius.Gameplay;
using UnityEngine;

namespace Eternius.World
{
    /// <summary>
    /// The wall round an arena: jagged spikes with fire, ice or void rising off them. The side nearest
    /// the camera is kept low so the fight is never hidden.
    /// </summary>
    public static class EterniusElementWall
    {
        private struct Look
        {
            public Color stone, glow, flame, flameEnd;
            public float smooth, rate, rise, size, height;
        }

        public static void Build(EterniusLevelLoader loader, Transform parent, Vector3 centre, float radius, string kind, bool spikes = true, List<EterniusTileLevel.Door> doors = null)
        {
            var look = Of(kind);
            float big = Mathf.Max(1f, radius / 14f); // taller round a wider floor
            look.height *= big;
            var root = new GameObject("Wall_" + kind).transform;
            root.SetParent(parent, false);
            root.position = centre;

            var stone = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            stone.SetColor("_BaseColor", look.stone);
            stone.SetFloat("_Smoothness", look.smooth);
            var face = loader.catalog.GetTexture("Textures/Surfaces/rock.png");
            if (face != null && kind != "ice") stone.SetTexture("_BaseMap", face);
            var bumps = loader.catalog.GetTexture("Textures/Surfaces/rock_normal.png");
            if (bumps != null) { stone.SetTexture("_BumpMap", bumps); stone.EnableKeyword("_NORMALMAP"); }
            stone.EnableKeyword("_EMISSION");
            stone.SetColor("_EmissionColor", look.glow);

            var rng = new System.Random(311 + Mathf.RoundToInt(centre.x + centre.z));
            float Between(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var shapes = new[] { Spike(rng), Spike(rng), Spike(rng), Spike(rng) };

            int count = Mathf.RoundToInt(2f * Mathf.PI * radius / 1.15f);
            for (int i = 0; spikes && i < count; i++)
            {
                float a = i * Mathf.PI * 2f / count;
                var out_ = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                if (EterniusTileLevel.Open(out_ * radius, doors, 1.4f)) continue;
                float front = Mathf.InverseLerp(0.1f, -0.7f, out_.z); // 1 on the camera's side
                float tall = look.height * Mathf.Lerp(1f, 0.22f, front) * Between(0.55f, 1.35f);
                for (int s = 0; s < 2; s++)
                {
                    var go = new GameObject("Spike");
                    go.transform.SetParent(root, false);
                    go.transform.localPosition = out_ * (radius + 0.35f + s * 1.1f + Between(-0.3f, 0.3f)) + Vector3.down * 0.4f;
                    go.transform.localRotation = Quaternion.LookRotation(out_) * Quaternion.Euler(Between(-4f, 24f), Between(-40f, 40f), Between(-14f, 14f));
                    float wide = Between(0.8f, 1.5f);
                    go.transform.localScale = new Vector3(wide, tall * (s == 0 ? 0.6f : 1f), wide);
                    go.AddComponent<MeshFilter>().sharedMesh = shapes[rng.Next(shapes.Length)];
                    go.AddComponent<MeshRenderer>().sharedMaterial = stone;
                }
            }

            if (!Application.isPlaying) return;

            var fx = new GameObject("Rising");
            fx.transform.SetParent(root, false);
            fx.transform.localPosition = Vector3.up * 0.3f;
            fx.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = fx.AddComponent<ParticleSystem>();
            fx.GetComponent<ParticleSystemRenderer>().sharedMaterial = EterniusVFX.Glow();
            var main = ps.main;
            main.maxParticles = 1500;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.6f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(look.size * 0.5f, look.size * 1.4f);
            main.startColor = look.flame;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.prewarm = true;
            var em = ps.emission;
            em.rateOverTime = look.rate * radius / 15f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = radius + 0.6f;
            sh.radiusThickness = 0.08f;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            vel.y = new ParticleSystem.MinMaxCurve(look.rise * 0.5f, look.rise * 1.4f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(look.flameEnd, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            var shrink = ps.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.25f));
            ps.Play();

            for (int i = 0; i < 5; i++) // lamps round the back and sides
            {
                float a = -2.1f + i * 1.05f;
                var lamp = new GameObject("Lamp").AddComponent<Light>();
                lamp.transform.SetParent(root, false);
                lamp.transform.localPosition = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * (radius - 1f) + Vector3.up * 1.6f;
                lamp.type = LightType.Point;
                lamp.color = look.flame;
                lamp.range = 9f * big;
                lamp.intensity = 3f * big;
                lamp.shadows = LightShadows.None;
            }
        }

        private static Look Of(string kind)
        {
            if (kind == "ice")
                return new Look { stone = new Color(0.55f, 0.75f, 0.9f), glow = new Color(0.03f, 0.12f, 0.2f), smooth = 0.82f, height = 3.4f,
                    flame = new Color(0.55f, 0.85f, 1f, 0.7f), flameEnd = new Color(0.8f, 0.9f, 1f), rate = 70f, rise = 0.5f, size = 0.28f };
            if (kind == "void")
                return new Look { stone = new Color(0.12f, 0.07f, 0.18f), glow = new Color(0.07f, 0f, 0.16f), smooth = 0.45f, height = 3f,
                    flame = new Color(0.55f, 0.2f, 0.95f, 0.75f), flameEnd = new Color(0.25f, 0.05f, 0.6f), rate = 230f, rise = 0.9f, size = 0.85f };
            if (kind == "fire")
                return new Look { stone = new Color(0.14f, 0.09f, 0.07f), glow = new Color(0.14f, 0.025f, 0f), smooth = 0.1f, height = 2.2f,
                    flame = new Color(1f, 0.5f, 0.1f, 0.9f), flameEnd = new Color(0.8f, 0.08f, 0f), rate = 330f, rise = 2.2f, size = 0.75f };
            return new Look { stone = new Color(0.36f, 0.34f, 0.33f), glow = Color.black, smooth = 0.1f, height = 2.6f, // plain crags
                flame = new Color(0.9f, 0.85f, 0.6f, 0.5f), flameEnd = new Color(0.9f, 0.85f, 0.6f), rate = 14f, rise = 0.4f, size = 0.12f };
        }

        // a rough six-sided spike one unit tall, flat shaded
        private static Mesh Spike(System.Random rng)
        {
            float Between(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            const int sides = 6;
            var low = new Vector3[sides];
            var mid = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                low[i] = d * Between(0.55f, 0.85f);
                mid[i] = d * Between(0.3f, 0.6f) + Vector3.up * Between(0.35f, 0.65f);
            }
            var tip = new Vector3(Between(-0.2f, 0.2f), 1f, Between(-0.2f, 0.2f));
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            void Face(Vector3 a, Vector3 b, Vector3 c)
            {
                foreach (var p in new[] { a, b, c }) { v.Add(p); uv.Add(new Vector2(p.x + p.z, p.y * 2f)); }
            }
            for (int i = 0; i < sides; i++)
            {
                int n = (i + 1) % sides;
                Face(low[i], low[n], mid[n]);
                Face(low[i], mid[n], mid[i]);
                Face(mid[i], mid[n], tip);
            }
            var tris = new int[v.Count];
            for (int i = 0; i < tris.Length; i++) tris[i] = i;
            var mesh = new Mesh { name = "Spike" };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return mesh;
        }
    }
}
