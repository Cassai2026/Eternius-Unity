using System.Collections.Generic;
using Eternius.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eternius.World
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class EterniusLevelWildlife : MonoBehaviour
    {
        private static bool _hooked;
        private static EterniusLevelWildlife _instance;

        private enum Kind { Bird, Bat, Butterfly, Firefly }

        private struct Creature
        {
            public Transform root;
            public Transform wingL;
            public Transform wingR;
            public Kind kind;
            public int index;
            public float phase;
            public float radius;
            public float heightOffset;
            public float speed;
            public Vector2 offsetXZ;
            public Renderer matRenderer;
        }

        private readonly List<Creature> _creatures = new List<Creature>();
        private Mesh _wingMeshL;
        private Mesh _wingMeshR;
        private readonly List<Material> _mats = new List<Material>();
        private GameObject _container;
        private bool _initialized;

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
            var go = new GameObject("EterniusLevelWildlife");
            _instance = go.AddComponent<EterniusLevelWildlife>();
        }

        private void Start()
        {
            BuildWingMeshes();
            SpawnForCurrentLevel();
        }

        private void SpawnForCurrentLevel()
        {
            if (_initialized) return;
            _initialized = true;

            _container = new GameObject("WildlifeFlock");
            _container.transform.SetParent(transform, false);

            var loader = FindAnyObjectByType<EterniusLevelLoader>();
            var biome = loader?.LoadedLevel?.biome;
            bool isOpenWorld = SceneManager.GetActiveScene().name == "OpenWorld";
            bool dark = biome != null && (biome.ground == "lava" || biome.edge == "cave");
            bool cold = biome != null && (biome.ground == "snow" || biome.ground == "storm");
            bool dry = biome != null && (biome.ground == "sand" || biome.ground == "redsand");

            var unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Material MakeMat(Color c)
            {
                var m = new Material(unlit) { color = c };
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                _mats.Add(m);
                return m;
            }

            if (dark)
            {
                var batMat = MakeMat(new Color(0.14f, 0.08f, 0.12f));
                for (int i = 0; i < 12; i++)
                    AddCreature(Kind.Bat, i, batMat, 0.42f, 5.5f + Hash(i, 3) * 5.5f, 7f + Hash(i, 5) * 6f, 0.65f + Hash(i, 7) * 0.45f);
            }
            else if (cold)
            {
                var owlMat = MakeMat(new Color(0.88f, 0.92f, 1.0f));
                for (int i = 0; i < 10; i++)
                    AddCreature(Kind.Bird, i, owlMat, 0.56f, 9f + Hash(i, 3) * 7f, 11f + Hash(i, 5) * 8f, 0.25f + Hash(i, 7) * 0.12f);
            }
            else
            {
                var crowMat = MakeMat(new Color(0.10f, 0.09f, 0.14f));
                int birdCount = isOpenWorld ? 14 : 12;
                for (int i = 0; i < birdCount; i++)
                    AddCreature(Kind.Bird, i, crowMat, isOpenWorld ? 0.80f : 0.54f, (isOpenWorld ? 18f : 10f) + (i / 6) * 2.8f, 10f + (i / 6) * 5.5f, 0.22f + Hash(i, 7) * 0.09f);

                if (!dry)
                {
                    Color[] butterColors =
                    {
                        new Color(1f, 0.72f, 0.28f),
                        new Color(0.48f, 0.85f, 1f),
                        new Color(1f, 0.52f, 0.72f),
                        new Color(0.86f, 1f, 0.52f),
                    };
                    var fireflyMat = MakeMat(new Color(0.95f, 1f, 0.52f));
                    for (int i = 0; i < 14; i++)
                    {
                        bool isFirefly = i % 2 == 0;
                        var mat = isFirefly ? fireflyMat : MakeMat(butterColors[i % butterColors.Length]);
                        AddCreature(isFirefly ? Kind.Firefly : Kind.Butterfly, i, mat, isFirefly ? 0.10f : 0.18f, 1.1f + Hash(i, 9) * 1.8f, 0f, 0.5f + Hash(i, 11) * 0.6f);
                    }
                }
            }
        }

        private void AddCreature(Kind kind, int i, Material mat, float scale, float height, float radius, float speed)
        {
            var root = new GameObject($"{kind}_{i}");
            root.transform.SetParent(_container.transform, false);
            root.transform.localScale = Vector3.one * scale;

            Transform wL = null, wR = null;
            Renderer mr = null;

            if (kind == Kind.Firefly)
            {
                var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                dot.name = "Glow";
                var col = dot.GetComponent<Collider>();
                if (col != null) Destroy(col);
                dot.transform.SetParent(root.transform, false);
                dot.transform.localScale = Vector3.one;
                mr = dot.GetComponent<Renderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            else
            {
                var goL = new GameObject("WingL");
                goL.transform.SetParent(root.transform, false);
                goL.AddComponent<MeshFilter>().sharedMesh = _wingMeshL;
                var rL = goL.AddComponent<MeshRenderer>();
                rL.sharedMaterial = mat;
                rL.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                var goR = new GameObject("WingR");
                goR.transform.SetParent(root.transform, false);
                goR.AddComponent<MeshFilter>().sharedMesh = _wingMeshR;
                var rR = goR.AddComponent<MeshRenderer>();
                rR.sharedMaterial = mat;
                rR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                wL = goL.transform;
                wR = goR.transform;
                mr = rL;
            }

            _creatures.Add(new Creature
            {
                root = root.transform,
                wingL = wL,
                wingR = wR,
                kind = kind,
                index = i,
                phase = Hash(i, 17) * Mathf.PI * 2f,
                radius = radius,
                heightOffset = height,
                speed = speed,
                offsetXZ = new Vector2((Hash(i, 21) - 0.5f) * 28f, (Hash(i, 23) - 0.5f) * 28f),
                matRenderer = mr,
            });
        }

        private void Update()
        {
            if (_container == null) return;
            bool visible = !EterniusSettings.IsInitialized || EterniusSettings.WeatherEffects;
            if (_container.activeSelf != visible) _container.SetActive(visible);
            if (!visible) return;

            var focus = Gameplay.EterniusHeroController.Instance != null
                ? Gameplay.EterniusHeroController.Instance.transform
                : (Camera.main != null ? Camera.main.transform : null);
            if (focus == null) return;

            Vector3 center = focus.position;
            float t = Time.time;

            for (int k = 0; k < _creatures.Count; k++)
            {
                var c = _creatures[k];
                if (c.root == null) continue;

                if (c.kind == Kind.Butterfly || c.kind == Kind.Firefly)
                {
                    float wx = Wrap(c.offsetXZ.x + Mathf.Sin(t * c.speed + c.phase) * 2.6f, 28f);
                    float wz = Wrap(c.offsetXZ.y + Mathf.Cos(t * c.speed * 0.85f + c.phase) * 2.6f, 28f);
                    float wy = c.heightOffset + Mathf.Sin(t * 2.2f + c.phase) * 0.35f;
                    c.root.position = new Vector3(center.x + wx, center.y + wy, center.z + wz);

                    if (c.kind == Kind.Butterfly)
                    {
                        float flap = Mathf.Sin(t * 16f + c.phase) * 58f;
                        if (c.wingL != null) c.wingL.localRotation = Quaternion.Euler(0f, 0f, flap);
                        if (c.wingR != null) c.wingR.localRotation = Quaternion.Euler(0f, 0f, -flap);
                        c.root.rotation = Quaternion.Euler(0f, (t * 36f + c.index * 53f) % 360f, 0f);
                    }
                    else
                    {
                        float pulse = 0.45f + 0.55f * Mathf.Max(0f, Mathf.Sin(t * 2.1f + c.phase * 2f));
                        c.root.localScale = Vector3.one * (0.07f + pulse * 0.09f);
                    }
                }
                else
                {
                    bool bat = c.kind == Kind.Bat;
                    float turn = t * c.speed * (bat && c.index % 2 == 1 ? -1f : 1f) + c.phase;
                    float lag = bat ? 0f : (c.index % 6) * 0.14f;
                    float rOff = bat ? 0f : ((c.index % 6) % 2 == 0 ? 1f : -1f) * (c.index % 3) * 0.95f;
                    float r = c.radius + rOff;
                    float x = center.x + Mathf.Cos(turn - lag) * r + (bat ? Mathf.Sin(t * 2.3f + c.index) * 1.8f : 0f);
                    float z = center.z + Mathf.Sin(turn - lag) * r * 0.72f;
                    float y = center.y + c.heightOffset + Mathf.Sin(t * (bat ? 3.1f : 1.0f) + c.phase) * (bat ? 1.1f : 0.65f);
                    c.root.position = new Vector3(x, y, z);

                    float heading = -(turn - lag) * Mathf.Rad2Deg + (bat && c.index % 2 == 1 ? 180f : 0f);
                    c.root.rotation = Quaternion.Euler(0f, heading, 0f);

                    float flap = Mathf.Sin(t * (bat ? 14f : 5.5f) + c.phase) * (bat ? 48f : 32f);
                    if (c.wingL != null) c.wingL.localRotation = Quaternion.Euler(0f, 0f, flap);
                    if (c.wingR != null) c.wingR.localRotation = Quaternion.Euler(0f, 0f, -flap);
                }
            }
        }

        private void BuildWingMeshes()
        {
            _wingMeshL = MakeDoubleSidedTriangle(
                new Vector3(0f, 0f, -0.32f),
                new Vector3(-1.05f, 0f, 0.18f),
                new Vector3(0f, 0f, 0.36f));
            _wingMeshR = MakeDoubleSidedTriangle(
                new Vector3(0f, 0f, -0.32f),
                new Vector3(0f, 0f, 0.36f),
                new Vector3(1.05f, 0f, 0.18f));
        }

        private static Mesh MakeDoubleSidedTriangle(Vector3 a, Vector3 b, Vector3 c)
        {
            var m = new Mesh();
            m.vertices = new[] { a, b, c, a, c, b };
            m.triangles = new[] { 0, 1, 2, 3, 4, 5 };
            m.RecalculateNormals();
            return m;
        }

        private static float Hash(int i, int k)
        {
            float v = Mathf.Sin(i * 127.1f + k * 311.7f) * 43758.5453f;
            return v - Mathf.Floor(v);
        }

        private static float Wrap(float v, float span)
        {
            return ((((v + span * 0.5f) % span) + span) % span) - span * 0.5f;
        }

        private void OnDestroy()
        {
            if (_wingMeshL != null) Destroy(_wingMeshL);
            if (_wingMeshR != null) Destroy(_wingMeshR);
            for (int i = 0; i < _mats.Count; i++)
                if (_mats[i] != null) Destroy(_mats[i]);
            _mats.Clear();
            if (_instance == this) _instance = null;
        }
    }
}
