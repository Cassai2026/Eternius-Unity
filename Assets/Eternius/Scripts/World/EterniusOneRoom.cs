using System.Collections.Generic;
using Eternius.Gameplay;
using UnityEngine;

namespace Eternius.World
{
    /// <summary>Only the platform the hero is on is drawn, with any that touch it. The others stay solid but unseen,
    /// so nothing hangs in the distance; walking through a portal swaps them.</summary>
    public class EterniusOneRoom : MonoBehaviour
    {
        private readonly List<List<Transform>> _things = new List<List<Transform>>();
        private List<Vector3> _centres;
        private int[] _group;
        private int _shown = -1;

        /// <summary>Tiles closer together than this are one place.</summary>
        public void Init(List<Vector3> centres, List<Transform> tiles, IEnumerable<Transform> others, float width)
        {
            _centres = centres;
            _group = new int[centres.Count];
            for (int i = 0; i < _group.Length; i++) _group[i] = i;
            for (int i = 0; i < _group.Length; i++)
                for (int j = 0; j < i; j++)
                    if (Flat(centres[i], centres[j]) < width * 1.1f && _group[i] != _group[j])
                    {
                        int from = _group[i], to = _group[j];
                        for (int k = 0; k < _group.Length; k++) if (_group[k] == from) _group[k] = to;
                    }
            for (int i = 0; i < _group.Length; i++) _things.Add(new List<Transform>());
            for (int i = 0; i < tiles.Count && i < _group.Length; i++) if (tiles[i] != null) _things[_group[i]].Add(tiles[i]);
            foreach (var t in others) _things[_group[Nearest(t.position)]].Add(t);
        }

        private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        private int Nearest(Vector3 at)
        {
            int best = 0;
            float least = float.MaxValue;
            for (int i = 0; i < _centres.Count; i++)
            {
                float d = (_centres[i] - at).sqrMagnitude;
                if (d < least) { least = d; best = i; }
            }
            return best;
        }

        // the views beyond the walls belong to the platform they were set round
        private void Gather()
        {
            var extra = transform.parent != null ? transform.parent.Find("ExtraModels") : null;
            if (extra != null)
                foreach (Transform t in extra)
                    if (t.name.StartsWith("sight_")) _things[_group[Nearest(t.position)]].Add(t);

            // a sea of mist under and all round, so walls and far sights rise out of something
            _mist = new GameObject("Mist").transform;
            _mist.SetParent(transform, false);
            var cloud = CloudPicture();
            for (int layer = 0; layer < Layers; layer++)
            {
                var go = new GameObject("Layer");
                go.transform.SetParent(_mist, false);
                go.transform.localPosition = Vector3.up * (-8f + layer * 2.2f);
                go.AddComponent<MeshFilter>().sharedMesh = MistDisc(140f + layer * 50f);
                var mat = new Material(EterniusVFX.Shade()) { mainTexture = cloud };
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", cloud);
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                _layers[layer] = r;
            }
        }

        private void Drift()
        {
            var tone = RenderSettings.fogColor;
            for (int i = 0; i < Layers; i++)
            {
                _layers[i].transform.localRotation = Quaternion.Euler(0f, i * 70f + Time.time * (0.35f + 0.2f * i) * (i % 2 == 0 ? 1f : -1f), 0f);
                var c = Color.Lerp(tone * 0.7f, tone * 1.15f, i / (Layers - 1f));
                c.a = i == 0 ? 1f : 0.75f;
                var m = _layers[i].sharedMaterial;
                m.color = c;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            }
        }

        public static Mesh MistDisc(float grain)
        {
            const int round = 48;
            float[] out_ = { 0f, 60f, 160f, 300f, 460f };
            float[] solid = { 1f, 1f, 0.9f, 0.5f, 0f };
            var v = new List<Vector3>(); var c = new List<Color>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int j = 0; j < out_.Length; j++)
                for (int i = 0; i <= round; i++)
                {
                    float a = i * Mathf.PI * 2f / round;
                    var p = new Vector3(Mathf.Cos(a) * out_[j], 0f, Mathf.Sin(a) * out_[j]);
                    v.Add(p); c.Add(new Color(1f, 1f, 1f, solid[j])); uv.Add(new Vector2(p.x, p.z) / grain);
                    if (j == 0 || i == 0) continue;
                    int q = v.Count - 1, w = q - round - 1;
                    tri.AddRange(new[] { w, q, w - 1, w - 1, q, q - 1 });
                }
            var m = new Mesh { name = "MistDisc" };
            m.SetVertices(v); m.SetColors(c); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }

        public static Texture2D CloudPicture()
        {
            const int n = 128;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Mirror };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float s = 0f, k = 0.55f, f = 3f / n;
                    for (int o = 0; o < 4; o++) { s += Mathf.PerlinNoise(x * f + 7f * o, y * f + 3f * o) * k; k *= 0.5f; f *= 2f; }
                    px[y * n + x] = new Color(1f, 1f, 1f, Mathf.SmoothStep(0.25f, 1f, Mathf.InverseLerp(0.25f, 0.7f, s)));
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        private const int Layers = 4;
        private readonly Renderer[] _layers = new Renderer[Layers];
        private Transform _mist;

        private void LateUpdate()
        {
            var hero = EterniusHeroController.Instance;
            if (hero == null || _centres == null || _centres.Count == 0) return;
            int near = Nearest(hero.transform.position), here = _group[near];
            if (Flat(_centres[near], hero.transform.position) > 300f) here = -2; // away on a connected level: every hidden room is unseen
            if (_mist == null) Gather();
            Drift();
            if (here == _shown) return;
            _shown = here;
            _mist.gameObject.SetActive(here >= 0);
            Vector3 middle = Vector3.zero;
            int count = 0;
            for (int i = 0; i < _centres.Count; i++) if (_group[i] == here) { middle += _centres[i]; count++; }
            if (count > 0) _mist.position = middle / count;
            for (int g = 0; g < _things.Count; g++)
                foreach (var t in _things[g])
                {
                    if (t == null) continue;
                    foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = g != here;
                    foreach (var l in t.GetComponentsInChildren<Light>(true)) l.enabled = g == here;
                }
        }
    }
}
