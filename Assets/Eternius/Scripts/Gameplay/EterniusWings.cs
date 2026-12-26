using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Eternius.Gameplay
{
    /// <summary>
    /// Layered angelic wings built procedurally with textured quilled feathers,
    /// multi-stop color gradients, a soft backlit glow, and drifting light feathers.
    /// </summary>
    public class EterniusWings : MonoBehaviour
    {
        private static Texture2D _featherTex;
        private static Texture2D _glowPlumeTex;

        private Transform _left, _right;
        private Material _featherMat;
        private Material _glowMat;
        private Material _driftMat;
        private Color _glowBaseColor;
        private Light _backLight;
        private float _baseLightIntensity;

        public static void Attach(Transform parent, Material material)
        {
            var root = new GameObject("Wings").AddComponent<EterniusWings>();
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0f, 1.40f, -0.20f); // shoulder blades
            root.transform.localScale = Vector3.one * 0.78f;

            Color accent = new Color(1f, 0.84f, 0.42f, 1f);
            if (material != null)
            {
                if (material.HasProperty("_BaseColor")) accent = material.GetColor("_BaseColor");
                else accent = material.color;
                // Normalize away dark multiplier so gradients stay luminous and clean
                float peak = Mathf.Max(accent.r, Mathf.Max(accent.g, accent.b));
                if (peak > 0.05f && peak < 0.92f) accent /= peak;
                accent.a = 1f;
            }

            root.Build(accent);
        }

        private void Build(Color accent)
        {
            var featherTex = GetFeatherTexture();
            var glowTex = GetGlowPlumeTexture();

            _featherMat = CreateFeatherMaterial(Texture2D.whiteTexture);
            _glowBaseColor = Color.Lerp(new Color(1f, 0.94f, 0.78f, 1f), accent, 0.38f);
            _glowMat = CreateAdditiveGlowMaterial(glowTex, _glowBaseColor);
            _driftMat = CreateDriftFeatherMaterial(featherTex);

            var wingMesh = BuildWingMesh(accent);
            var glowMesh = BuildGlowPlumeMesh(accent);

            _left = CreateWingSide("WingL", wingMesh, glowMesh, -1f);
            _right = CreateWingSide("WingR", wingMesh, glowMesh, 1f);

            AttachDriftingFeathers(accent);
            AttachSoftBackLight(accent);
        }

        private Transform CreateWingSide(string sideName, Mesh wingMesh, Mesh glowMesh, float side)
        {
            var go = new GameObject(sideName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(side * 0.11f, 0f, 0f);
            go.transform.localScale = new Vector3(side, 1f, 1f);

            go.AddComponent<MeshFilter>().sharedMesh = wingMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = _featherMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;

            // Soft feathered inner glow layer behind the wing arch (no solid discs or blocks)
            var glowGo = new GameObject("SoftGlow");
            glowGo.transform.SetParent(go.transform, false);
            glowGo.transform.localPosition = new Vector3(0f, 0f, -0.04f);
            glowGo.AddComponent<MeshFilter>().sharedMesh = glowMesh;
            var gr = glowGo.AddComponent<MeshRenderer>();
            gr.sharedMaterial = _glowMat;
            gr.shadowCastingMode = ShadowCastingMode.Off;
            gr.receiveShadows = false;

            return go.transform;
        }

        private void AttachDriftingFeathers(Color accent)
        {
            var go = new GameObject("DriftingLightFeathers");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.25f, -0.25f);

            var ps = go.AddComponent<ParticleSystem>();
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _driftMat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;

            var main = ps.main;
            main.loop = true;
            main.maxParticles = 14;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.0f, 3.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.24f);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
            main.gravityModifier = 0.045f;

            Color cA = Color.Lerp(new Color(1f, 0.98f, 0.90f, 0.95f), accent, 0.25f);
            Color cB = Color.Lerp(new Color(1f, 0.88f, 0.56f, 0.92f), accent, 0.55f);
            main.startColor = new ParticleSystem.MinMaxGradient(cA, cB);

            var em = ps.emission;
            em.rateOverTime = 3.8f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(2.2f, 1.15f, 0.45f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(-0.02f, 0.02f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.22f, -0.04f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.35f, -0.10f);

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-1.1f, 1.1f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.28f;
            noise.frequency = 0.65f;
            noise.quality = ParticleSystemNoiseQuality.Low;

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(new Color(1f, 0.95f, 0.80f), 0.6f),
                    new GradientColorKey(new Color(1f, 0.86f, 0.55f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.95f, 0.14f),
                    new GradientAlphaKey(0.75f, 0.72f),
                    new GradientAlphaKey(0f, 1f)
                });
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            ps.Play();
        }

        private void AttachSoftBackLight(Color accent)
        {
            var go = new GameObject("WingGlowLight");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.35f, -0.45f);
            _backLight = go.AddComponent<Light>();
            _backLight.type = LightType.Point;
            _backLight.color = Color.Lerp(new Color(1f, 0.90f, 0.68f), accent, 0.4f);
            _baseLightIntensity = 1.05f;
            _backLight.intensity = _baseLightIntensity;
            _backLight.range = 3.2f;
            _backLight.shadows = LightShadows.None;
        }

        private void Update()
        {
            float t = Time.time;
            float primary = Mathf.Sin(t * 2.5f);
            float secondary = Mathf.Sin(t * 5.0f - 0.7f) * 0.14f;
            float beat = primary + secondary;

            float yaw = 24f + beat * 15f;
            float pitch = 4f - primary * 4f;
            float roll = beat * 6.5f;

            if (_left != null)
                _left.localRotation = Quaternion.Euler(pitch, -yaw, -roll);
            if (_right != null)
                _right.localRotation = Quaternion.Euler(pitch, yaw, roll);

            float pulse = 0.88f + 0.18f * Mathf.Sin(t * 3.1f);
            if (_glowMat != null && _glowMat.HasProperty("_BaseColor"))
            {
                Color c = _glowBaseColor * (0.34f * pulse);
                c.a = 1f;
                _glowMat.SetColor("_BaseColor", c);
            }
            if (_backLight != null)
                _backLight.intensity = _baseLightIntensity * pulse;
        }

        private void OnDestroy()
        {
            if (_featherMat != null) Destroy(_featherMat);
            if (_glowMat != null) Destroy(_glowMat);
            if (_driftMat != null) Destroy(_driftMat);
        }

        // Builds a 4-layer sculpted right wing (+X) with curved 3D cambered feathers and per-vertex color gradients.
        private static Mesh BuildWingMesh(Color accent)
        {
            var verts = new List<Vector3>(720);
            var uvs = new List<Vector2>(720);
            var colors = new List<Color>(720);
            var tris = new List<int>(720);

            Color ivory = new Color(1.00f, 0.99f, 0.95f, 1f);
            Color pearlTip = new Color(1.12f, 1.08f, 0.98f, 1f); // soft sunlit highlight for bloom
            Color warmGold = Color.Lerp(new Color(0.98f, 0.78f, 0.36f, 1f), accent, 0.45f);
            Color deepAmber = Color.Lerp(new Color(0.80f, 0.50f, 0.20f, 1f), accent * 0.72f, 0.40f);
            Color softRoseGold = Color.Lerp(new Color(0.95f, 0.72f, 0.48f, 1f), accent, 0.30f);

            // Graceful arched wing spine sweeping outward, upward, and slightly back around the hero
            Vector3 Arm(float t)
            {
                float x = Mathf.Lerp(0.02f, 1.62f, t);
                float y = Mathf.Sin(t * 2.55f) * 0.84f - t * t * 0.08f + 0.05f;
                float z = -Mathf.Pow(t, 1.35f) * 0.46f;
                return new Vector3(x, y, z);
            }

            float Hash(int seed)
            {
                float s = Mathf.Sin(seed * 12.9898f + 78.233f) * 43758.5453f;
                return s - Mathf.Floor(s);
            }

            void AddFeather(
                Vector3 root,
                float angleDeg,
                float length,
                float width,
                float zOffset,
                float curveBack,
                float twistDeg,
                Color cRoot,
                Color cMid,
                Color cTip,
                float quillBoost)
            {
                float rad = angleDeg * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f);
                Vector3 across = new Vector3(-dir.y, dir.x, 0f);
                Vector3 normal = Vector3.forward;

                // Apply slight twist around feather length axis for natural 3D shingle overlap
                Quaternion twistQ = Quaternion.AngleAxis(twistDeg, dir);
                across = twistQ * across;
                normal = twistQ * normal;

                // 4 lengthwise stations x 3 widthwise stations (left, center quill, right)
                float[] sArr = { 0.00f, 0.32f, 0.70f, 1.00f };
                float[] wMul = { 0.45f, 1.00f, 0.82f, 0.06f };

                int baseIdx = verts.Count;
                for (int r = 0; r < 4; r++)
                {
                    float s = sArr[r];
                    float halfW = width * 0.5f * wMul[r];
                    // Graceful backward/outward arc along the feather length
                    float bendZ = -curveBack * s * s;
                    float bendDrop = -length * 0.05f * s * s;
                    Vector3 center = root + dir * (length * s) + new Vector3(0f, bendDrop, zOffset + bendZ);

                    Color rowCol = s < 0.45f
                        ? Color.Lerp(cRoot, cMid, s / 0.45f)
                        : Color.Lerp(cMid, cTip, (s - 0.45f) / 0.55f);

                    // Slight 3D V-camber: center quill raised subtly relative to edges
                    float camber = width * 0.08f * (1f - s * 0.4f);
                    Vector3 pL = center - across * halfW - normal * camber;
                    Vector3 pC = center + normal * camber;
                    Vector3 pR = center + across * halfW - normal * camber;

                    Color cEdge = rowCol * 0.5f; cEdge.a = 1f;
                    Color cQuill = Color.Lerp(rowCol, Color.white, quillBoost) * 0.85f; cQuill.a = 1f;

                    verts.Add(pL); uvs.Add(new Vector2(0.0f, s)); colors.Add(cEdge);
                    verts.Add(pC); uvs.Add(new Vector2(0.5f, s)); colors.Add(cQuill);
                    verts.Add(pR); uvs.Add(new Vector2(1.0f, s)); colors.Add(cEdge);
                }

                for (int r = 0; r < 3; r++)
                {
                    int i0 = baseIdx + r * 3;
                    int i1 = i0 + 3;
                    // Left strip quad
                    tris.Add(i0); tris.Add(i1); tris.Add(i1 + 1);
                    tris.Add(i0); tris.Add(i1 + 1); tris.Add(i0 + 1);
                    // Right strip quad
                    tris.Add(i0 + 1); tris.Add(i1 + 1); tris.Add(i1 + 2);
                    tris.Add(i0 + 1); tris.Add(i1 + 2); tris.Add(i0 + 2);
                }
            }

            // Layer 1: Primary Flight Feathers (14 long sweeping feathers fanning out to the wingtip)
            for (int i = 0; i < 14; i++)
            {
                float t = i / 13f;
                float jitter = (Hash(100 + i) - 0.5f);
                float angle = Mathf.Lerp(-86f, 14f, Mathf.Pow(t, 1.35f)) + jitter * 3f;
                float len = Mathf.Lerp(0.76f, 1.38f, Mathf.Sin(t * Mathf.PI * 0.72f + 0.2f));
                float wid = Mathf.Lerp(0.24f, 0.28f, t);
                Color cR = Color.Lerp(deepAmber, warmGold, 0.35f + jitter * 0.25f);
                Color cM = Color.Lerp(warmGold, ivory, 0.45f + t * 0.25f + jitter * 0.12f);
                Color cT = Color.Lerp(ivory, pearlTip, 0.55f + t * 0.45f);
                AddFeather(
                    Arm(Mathf.Lerp(0.10f, 1.00f, t)),
                    angle, len, wid,
                    zOffset: -0.01f - i * 0.008f,
                    curveBack: Mathf.Lerp(0.12f, 0.28f, t),
                    twistDeg: Mathf.Lerp(-8f, 12f, t),
                    cR, cM, cT, quillBoost: 0.28f);
            }

            // Layer 2: Secondary Feathers (13 lush mid-layer feathers creating the rich inner sweep)
            for (int i = 0; i < 13; i++)
            {
                float t = i / 12f;
                float jitter = (Hash(200 + i) - 0.5f);
                float angle = Mathf.Lerp(-98f, -14f, Mathf.Pow(t, 1.25f)) + jitter * 2.5f;
                float len = Mathf.Lerp(0.56f, 0.94f, Mathf.Sin(t * Mathf.PI * 0.78f + 0.15f));
                float wid = Mathf.Lerp(0.24f, 0.27f, t);
                Color cR = Color.Lerp(deepAmber, softRoseGold, 0.45f + jitter * 0.2f);
                Color cM = Color.Lerp(warmGold, ivory, 0.55f + jitter * 0.14f);
                Color cT = Color.Lerp(ivory, pearlTip, 0.35f + t * 0.35f);
                AddFeather(
                    Arm(Mathf.Lerp(0.04f, 0.88f, t)) + new Vector3(0f, 0.03f, 0f),
                    angle, len, wid,
                    zOffset: -0.065f - i * 0.006f,
                    curveBack: Mathf.Lerp(0.09f, 0.19f, t),
                    twistDeg: Mathf.Lerp(-12f, 6f, t),
                    cR, cM, cT, quillBoost: 0.24f);
            }

            // Layer 3: Greater Coverts (12 full overlapping plumes along the upper wing arch)
            for (int i = 0; i < 12; i++)
            {
                float t = i / 11f;
                float jitter = (Hash(300 + i) - 0.5f);
                float angle = Mathf.Lerp(-102f, -26f, t) + jitter * 3f;
                float len = Mathf.Lerp(0.38f, 0.62f, Mathf.Sin(t * Mathf.PI * 0.85f + 0.15f));
                float wid = 0.25f;
                Color cR = Color.Lerp(warmGold, ivory, 0.25f + jitter * 0.18f);
                Color cM = Color.Lerp(softRoseGold, ivory, 0.65f + jitter * 0.12f);
                Color cT = ivory;
                AddFeather(
                    Arm(Mathf.Lerp(0.02f, 0.78f, t)) + new Vector3(0f, 0.06f, 0f),
                    angle, len, wid,
                    zOffset: -0.115f - i * 0.005f,
                    curveBack: 0.10f,
                    twistDeg: Mathf.Lerp(-14f, 2f, t),
                    cR, cM, cT, quillBoost: 0.20f);
            }

            // Layer 4: Lesser Coverts / Shoulder Plumes (11 soft bright ivory-gold crest feathers)
            for (int i = 0; i < 11; i++)
            {
                float t = i / 10f;
                float jitter = (Hash(400 + i) - 0.5f);
                float angle = Mathf.Lerp(-104f, -38f, t) + jitter * 4f;
                float len = Mathf.Lerp(0.24f, 0.40f, Mathf.Sin(t * Mathf.PI * 0.9f + 0.1f));
                float wid = 0.22f;
                Color cR = Color.Lerp(ivory, warmGold, 0.28f + jitter * 0.12f);
                Color cM = ivory;
                Color cT = pearlTip;
                AddFeather(
                    Arm(Mathf.Lerp(0.0f, 0.66f, t)) + new Vector3(0f, 0.08f, 0f),
                    angle, len, wid,
                    zOffset: -0.155f - i * 0.003f,
                    curveBack: 0.06f,
                    twistDeg: -10f,
                    cR, cM, cT, quillBoost: 0.15f);
            }

            var mesh = new Mesh { name = "AngelWingFeathers" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // Builds a wispy additive plume aura nestled along the wing arch — zero solid discs or rectangles.
        private static Mesh BuildGlowPlumeMesh(Color accent)
        {
            var verts = new List<Vector3>(144);
            var uvs = new List<Vector2>(144);
            var colors = new List<Color>(144);
            var tris = new List<int>(144);

            Vector3 Arm(float t)
            {
                float x = Mathf.Lerp(0.05f, 1.50f, t);
                float y = Mathf.Sin(t * 2.55f) * 0.80f - t * t * 0.08f + 0.05f;
                float z = -Mathf.Pow(t, 1.35f) * 0.46f - 0.05f;
                return new Vector3(x, y, z);
            }

            Color innerCol = Color.Lerp(new Color(1f, 0.92f, 0.65f, 1f), accent, 0.35f);
            Color tipCol = new Color(1f, 0.98f, 0.88f, 1f);

            for (int i = 0; i < 10; i++)
            {
                float t = i / 9f;
                Vector3 root = Arm(t);
                float angle = Mathf.Lerp(-82f, 12f, Mathf.Pow(t, 1.3f)) * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                Vector3 across = new Vector3(-dir.y, dir.x, 0f);

                float len = Mathf.Lerp(0.85f, 1.48f, Mathf.Sin(t * Mathf.PI * 0.72f + 0.2f));
                float halfW = Mathf.Lerp(0.28f, 0.36f, t);
                Color c = Color.Lerp(innerCol, tipCol, t * 0.7f);

                int n = verts.Count;
                Vector3 mid = root + dir * (len * 0.5f) + new Vector3(0f, 0f, -0.06f);
                Vector3 tip = root + dir * len + new Vector3(0f, 0f, -0.22f);

                verts.Add(root - across * (halfW * 0.4f)); uvs.Add(new Vector2(0f, 0f)); colors.Add(c);
                verts.Add(root + across * (halfW * 0.4f)); uvs.Add(new Vector2(1f, 0f)); colors.Add(c);
                verts.Add(mid - across * halfW);           uvs.Add(new Vector2(0f, 0.5f)); colors.Add(c);
                verts.Add(mid + across * halfW);           uvs.Add(new Vector2(1f, 0.5f)); colors.Add(c);
                verts.Add(tip - across * (halfW * 0.35f)); uvs.Add(new Vector2(0f, 1f)); colors.Add(c);
                verts.Add(tip + across * (halfW * 0.35f)); uvs.Add(new Vector2(1f, 1f)); colors.Add(c);

                tris.Add(n); tris.Add(n + 2); tris.Add(n + 3);
                tris.Add(n); tris.Add(n + 3); tris.Add(n + 1);
                tris.Add(n + 2); tris.Add(n + 4); tris.Add(n + 5);
                tris.Add(n + 2); tris.Add(n + 5); tris.Add(n + 3);
            }

            var mesh = new Mesh { name = "AngelWingSoftGlow" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // Procedural 256x512 RGBA feather texture: visible central quill, angled barbs, edge notches & rim sheen.
        private static Texture2D GetFeatherTexture()
        {
            if (_featherTex != null) return _featherTex;

            const int W = 128;
            const int H = 256;
            _featherTex = new Texture2D(W, H, TextureFormat.RGBA32, true)
            {
                name = "ProceduralAngelFeather",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var px = new Color[W * H];
            // Natural barb split positions (left/right side, normalized height v, notch depth)
            float[] notchV = { 0.26f, 0.44f, 0.62f, 0.78f, 0.35f, 0.56f, 0.73f };
            float[] notchSide = { -1f, -1f, -1f, -1f, 1f, 1f, 1f };
            float[] notchDepth = { 0.24f, 0.32f, 0.26f, 0.20f, 0.28f, 0.30f, 0.22f };

            for (int y = 0; y < H; y++)
            {
                float v = (y + 0.5f) / H;
                // Organic feather width envelope: narrow quill root -> lush broad mid-vane -> graceful pointed tip
                float rootTaper = Mathf.SmoothStep(0.02f, 0.24f, v);
                float tipTaper = Mathf.Pow(Mathf.Clamp01((1.0f - v) / 0.82f), 0.68f);
                float halfWidth = 0.88f * rootTaper * tipTaper;
                // Subtle natural S-curve of the central quill
                float quillCenter = 0.035f * Mathf.Sin(v * Mathf.PI * 1.15f);

                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W * 2f - 1f; // -1..1
                    float dx = u - quillCenter;
                    float adx = Mathf.Abs(dx);
                    float side = dx >= 0f ? 1f : -1f;

                    // Slight natural asymmetry (leading vane narrower than trailing vane)
                    float vaneScale = side > 0f ? 1.05f : 0.93f;
                    float localHalfW = halfWidth * vaneScale;

                    // Diagonal barb coordinate sweeping upward & outward from quill
                    float barbCoord = v * 34f - adx * 16f;
                    float barbWave = 0.5f + 0.5f * Mathf.Sin(barbCoord * Mathf.PI * 2f);
                    float fineBarb = 0.5f + 0.5f * Mathf.Sin(barbCoord * Mathf.PI * 6f);

                    // Feather edge with subtle fine jaggedness and organic V-notches
                    float edgeLimit = localHalfW * (0.94f + 0.06f * barbWave);
                    for (int k = 0; k < notchV.Length; k++)
                    {
                        if (side * notchSide[k] > 0f)
                        {
                            // Notch angles upward-outward along barb slope
                            float shiftedV = v - adx * 0.22f;
                            float dv = Mathf.Abs(shiftedV - notchV[k]);
                            if (dv < 0.036f)
                            {
                                float notch = (1f - dv / 0.036f);
                                notch *= notch;
                                edgeLimit *= (1f - notch * notchDepth[k]);
                            }
                        }
                    }

                    // Central quill (rachis) runs all the way from base to near tip
                    float quillW = Mathf.Lerp(0.075f, 0.014f, v);
                    float quillMask = Mathf.Clamp01((quillW - adx) * 42f) * Mathf.Clamp01((0.97f - v) * 20f);
                    // Subtle groove shadow right alongside the quill
                    float quillGroove = Mathf.Clamp01(1f - Mathf.Abs(adx - quillW * 1.45f) * 26f) * (1f - v * 0.5f);

                    // Vane alpha
                    float vaneAlpha = localHalfW > 0.005f
                        ? Mathf.Clamp01((edgeLimit - adx) * 24f) * Mathf.Clamp01((v - 0.02f) * 14f) * Mathf.Clamp01((0.99f - v) * 22f)
                        : 0f;

                    float alpha = Mathf.Max(vaneAlpha, quillMask * Mathf.Clamp01((v - 0.01f) * 35f));

                    // Shading & highlights: bright quill, textured barbs, luminous rim highlight, airy tip
                    float normDist = localHalfW > 0.01f ? Mathf.Clamp01(adx / localHalfW) : 0f;
                    float rimHighlight = Mathf.SmoothStep(0.62f, 0.98f, normDist) * 0.24f;
                    float tipGlow = Mathf.SmoothStep(0.62f, 0.98f, v) * 0.16f;
                    float barbShade = 0.84f + 0.11f * barbWave + 0.05f * fineBarb;

                    float lum = barbShade - quillGroove * 0.14f + rimHighlight + tipGlow;
                    lum = Mathf.Lerp(lum, 1.18f, quillMask);

                    // Subtle warm-to-cool luminance tint in RGB (white-balanced so vertex colors drive hue cleanly)
                    float rCol = Mathf.Clamp01(lum * 1.02f);
                    float gCol = Mathf.Clamp01(lum * 1.00f);
                    float bCol = Mathf.Clamp01(lum * (0.94f + 0.08f * rimHighlight + 0.08f * quillMask));

                    px[y * W + x] = new Color(rCol, gCol, bCol, alpha);
                }
            }

            _featherTex.SetPixels(px);
            _featherTex.Apply(true, true);
            return _featherTex;
        }

        // Ultra-soft wispy plume texture for the additive backlight glow (zero hard borders).
        private static Texture2D GetGlowPlumeTexture()
        {
            if (_glowPlumeTex != null) return _glowPlumeTex;

            const int S = 64;
            _glowPlumeTex = new Texture2D(S, S, TextureFormat.RGBA32, false)
            {
                name = "AngelWingGlowPlume",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
            {
                float v = (y + 0.5f) / S;
                float longFade = Mathf.Sin(v * Mathf.PI);
                longFade = Mathf.Pow(Mathf.Clamp01(longFade), 1.35f);
                for (int x = 0; x < S; x++)
                {
                    float u = (x + 0.5f) / S * 2f - 1f;
                    float crossFade = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(u)), 2.2f);
                    float a = longFade * crossFade;
                    px[y * S + x] = new Color(1f, 0.97f, 0.90f, a);
                }
            }

            _glowPlumeTex.SetPixels(px);
            _glowPlumeTex.Apply(false, true);
            return _glowPlumeTex;
        }

        private static Material CreateFeatherMaterial(Texture2D tex)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Particles/Standard Unlit")
                ?? Shader.Find("Universal Render Pipeline/Unlit");
            var mat = new Material(shader) { name = "AngelWingFeatherMat" };
            mat.mainTexture = tex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f); // Opaque + AlphaClip -> perfect 3D layering from every angle
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
            if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.28f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f); // Double-sided
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.One);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.Zero);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 1);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.AlphaTest;
            return mat;
        }

        private static Material CreateAdditiveGlowMaterial(Texture2D tex, Color tint)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Particles/Standard Unlit")
                ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = "AngelWingGlowMat" };
            mat.mainTexture = tex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            Color c = tint * 0.34f; c.a = 1f;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3040;
            return mat;
        }

        private static Material CreateDriftFeatherMaterial(Texture2D tex)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Particles/Standard Unlit")
                ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = "DriftingFeatherMat" };
            mat.mainTexture = tex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(1.15f, 1.10f, 1.00f, 1f));
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f); // Alpha blend so fine barbs & quill stay crisp
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3060;
            return mat;
        }
    }
}
