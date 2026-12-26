using System.Collections.Generic;
using UnityEngine;

namespace Eternius.Gameplay
{
    public enum BossElement { Fire, Ice, Venom, Storm, Shadow, Light, Sand, Root, Blood, Water }

    /// <summary>A warning painted on the floor. It fills up, then what it warned of happens to anyone still inside.
    /// Circles, rings, cones and lines are all this one thing. Some leave a pool behind.</summary>
    public class EterniusBossMark : MonoBehaviour
    {
        private Vector3 _centre, _way;
        private float _inner, _outer, _half, _length, _wide; // _half: half the angle of a cone; _length: a line when above zero
        private float _delay, _damage, _linger, _t, _tick;
        private bool _burst;
        private static float _lastBlow = -10f, _lastBurn = -10f;
        private BossElement _element;
        private Color _colour;
        private Transform _follow;
        private float _followFor;
        private Mesh _mesh;
        private Material _mat;
        private Color[] _shades;
        private float[] _along;
        private bool[] _rim;

        public static Color Of(BossElement e) => e switch
        {
            BossElement.Fire => new Color(1f, 0.42f, 0.10f),
            BossElement.Ice => new Color(0.50f, 0.85f, 1f),
            BossElement.Venom => new Color(0.42f, 0.95f, 0.25f),
            BossElement.Storm => new Color(0.45f, 0.65f, 1f),
            BossElement.Shadow => new Color(0.66f, 0.30f, 1f),
            BossElement.Light => new Color(1f, 0.80f, 0.28f),
            BossElement.Sand => new Color(0.95f, 0.70f, 0.32f),
            BossElement.Root => new Color(0.62f, 0.80f, 0.28f),
            BossElement.Blood => new Color(1f, 0.16f, 0.22f),
            _ => new Color(0.25f, 0.60f, 1f),
        };

        /// <summary>The element whose colour is closest to this one.</summary>
        public static BossElement Nearest(Color c)
        {
            var best = BossElement.Fire;
            float near = float.MaxValue;
            foreach (BossElement e in System.Enum.GetValues(typeof(BossElement)))
            {
                var o = Of(e);
                float d = (o.r - c.r) * (o.r - c.r) + (o.g - c.g) * (o.g - c.g) + (o.b - c.b) * (o.b - c.b);
                if (d < near) { near = d; best = e; }
            }
            return best;
        }

        public static EterniusBossMark Circle(BossFight f, Vector3 at, float radius, float delay, float damage, BossElement e, float linger = 0f)
            => Make(f, at, Vector3.forward, 0f, radius, 180f, 0f, 0f, delay, damage, e, linger);
        public static EterniusBossMark Ring(BossFight f, Vector3 at, float inner, float outer, float delay, float damage, BossElement e)
            => Make(f, at, Vector3.forward, inner, outer, 180f, 0f, 0f, delay, damage, e, 0f);
        public static EterniusBossMark Cone(BossFight f, Vector3 at, Vector3 way, float angle, float reach, float delay, float damage, BossElement e)
            => Make(f, at, way, 0f, reach, angle * 0.5f, 0f, 0f, delay, damage, e, 0f);
        public static EterniusBossMark Line(BossFight f, Vector3 from, Vector3 way, float length, float wide, float delay, float damage, BossElement e, float linger = 0f)
            => Make(f, from, way, 0f, 0f, 0f, length, wide, delay, damage, e, linger);

        private static EterniusBossMark Make(BossFight f, Vector3 at, Vector3 way, float inner, float outer, float half, float length, float wide, float delay, float damage, BossElement e, float linger)
        {
            way.y = 0f;
            var go = new GameObject("BossMark");
            var m = go.AddComponent<EterniusBossMark>();
            at.y = f.Floor(at);
            go.transform.position = at;
            m._centre = at; m._way = way.sqrMagnitude > 0.001f ? way.normalized : Vector3.forward;
            m._inner = inner; m._outer = outer; m._half = half; m._length = length; m._wide = wide;
            m._delay = delay; m._damage = damage; m._linger = linger; m._element = e; m._colour = Of(e);
            m.Draw(f);
            f.Marks.Add(go);
            return m;
        }

        /// <summary>Stays under the hero for a while before it settles.</summary>
        public EterniusBossMark Chase(Transform who, float seconds) { _follow = who; _followFor = seconds; return this; }

        private void Draw(BossFight f)
        {
            // the floor rolls a little, so its height is read at a few spots and the paint is laid over it
            float reach = _length > 0f ? _length : _outer;
            Vector3 mid = _length > 0f ? _centre + _way * (_length * 0.5f) : _centre;
            float span = _length > 0f ? _length * 0.5f + _wide : _outer;
            const int n = 7;
            var ground = new float[n, n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                    ground[i, j] = f.Floor(mid + new Vector3((i / (n - 1f) * 2f - 1f) * span, 0f, (j / (n - 1f) * 2f - 1f) * span));
            float High(Vector3 p)
            {
                float x = Mathf.Clamp(((p.x - mid.x) / span + 1f) * 0.5f * (n - 1), 0f, n - 1.001f), z = Mathf.Clamp(((p.z - mid.z) / span + 1f) * 0.5f * (n - 1), 0f, n - 1.001f);
                int i = (int)x, j = (int)z;
                return Mathf.Lerp(Mathf.Lerp(ground[i, j], ground[i + 1, j], x - i), Mathf.Lerp(ground[i, j + 1], ground[i + 1, j + 1], x - i), z - j);
            }

            var v = new List<Vector3>(); var tri = new List<int>(); var along = new List<float>(); var rim = new List<bool>();
            var side = Vector3.Cross(Vector3.up, _way);
            bool line = _length > 0f;
            int across, down;
            float edge = 0.3f; // metres of bright rim
            var steps = new List<float>();
            if (line)
            {
                down = Mathf.Clamp(Mathf.RoundToInt(_length / 1.5f), 6, 26);
                steps.AddRange(new[] { -1f, -1f + edge * 2f / _wide, 0f, 1f - edge * 2f / _wide, 1f });
                across = steps.Count;
                for (int j = 0; j <= down; j++)
                    for (int i = 0; i < across; i++)
                    {
                        var p = _centre + _way * (_length * j / down) + side * (steps[i] * _wide * 0.5f);
                        v.Add(p); along.Add(j / (float)down); rim.Add(i == 0 || i == across - 1);
                    }
            }
            else
            {
                float wide = _outer - _inner;
                int rings = Mathf.Clamp(Mathf.RoundToInt(wide * 0.8f), 5, 10);
                bool whole = _half >= 179f;
                steps.Add(0f);
                if (_inner > 0f) steps.Add(edge / wide);
                for (int i = 1; i < rings; i++) steps.Add(Mathf.Lerp(_inner > 0f ? edge / wide : 0f, 1f - edge / wide, i / (float)rings));
                steps.Add(1f - edge / wide); steps.Add(1f);
                across = steps.Count;
                down = Mathf.Clamp(Mathf.RoundToInt(_outer * 6f * _half / 180f), 16, 72);
                float from = Mathf.Atan2(_way.x, _way.z) * Mathf.Rad2Deg - _half;
                for (int j = 0; j <= down; j++)
                    for (int i = 0; i < across; i++)
                    {
                        float a = (from + 2f * _half * j / down) * Mathf.Deg2Rad, r = _inner + steps[i] * wide;
                        v.Add(_centre + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * r);
                        along.Add(steps[i]);
                        rim.Add(i == across - 1 || (_inner > 0f && i == 0) || (!whole && (j == 0 || j == down)));
                    }
            }
            for (int j = 1; j <= down; j++)
                for (int i = 1; i < across; i++)
                {
                    int q = j * across + i, w = q - across;
                    tri.AddRange(new[] { w - 1, q - 1, q, w - 1, q, w });
                }
            for (int i = 0; i < v.Count; i++) { var p = v[i]; p.y = High(p) + 0.14f; v[i] = p - _centre; }

            _mesh = new Mesh { name = "BossMark" };
            _mesh.SetVertices(v); _mesh.SetTriangles(tri, 0);
            var uv = new Vector2[v.Count];
            for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(v[i].x, v[i].z) / 7f;
            _mesh.SetUVs(0, uv);
            _along = along.ToArray(); _rim = rim.ToArray(); _shades = new Color[v.Count];
            _mesh.RecalculateBounds();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var show = gameObject.AddComponent<MeshRenderer>();
            _mat = new Material(EterniusVFX.Shade()) { mainTexture = Veins };
            if (_mat.HasProperty("_BaseMap")) _mat.SetTexture("_BaseMap", Veins);
            if (_mat.HasProperty("_Cull")) _mat.SetFloat("_Cull", 0f);
            show.sharedMaterial = _mat;
            show.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            show.receiveShadows = false;
            Paint(0f);
        }

        private void Paint(float full)
        {
            float beat = 0.85f + 0.15f * Mathf.Sin(Time.time * 14f);
            for (int i = 0; i < _shades.Length; i++)
            {
                var c = _rim[i] ? Color.Lerp(_colour, Color.white, 0.25f) : _colour;
                if (_burst) c.a = (_rim[i] ? 0.15f : 0.34f + 0.12f * Mathf.Sin(Time.time * 3f + i)) * Mathf.Clamp01((_delay + _linger - _t) / 0.6f);
                else
                {
                    float front = Mathf.Clamp01(1f - Mathf.Abs(_along[i] - full) * 7f); // a bright line runs outward as it fills
                    c.a = _rim[i] ? 1f : (_along[i] <= full ? 0.8f * beat : 0.42f) + front * 0.4f;
                    if (_along[i] > full && !_rim[i]) c = new Color(c.r * 0.55f, c.g * 0.55f, c.b * 0.55f, c.a);
                }
                if (_rim[i] && !_burst) c = new Color(c.r * 2.4f, c.g * 2.4f, c.b * 2.4f, c.a); // the edge has to be plain to see
                _shades[i] = c;
            }
            _mesh.SetColors(_shades);
            var drift = new Vector2(Mathf.Sin(_t * 0.7f) * 0.1f, _t * 0.09f); // the glow crawls
            _mat.mainTextureOffset = drift;
            if (_mat.HasProperty("_BaseMap")) _mat.SetTextureOffset("_BaseMap", drift);
        }

        // Bright cracks in a dim haze, made once and repeated without a join.
        private static Texture2D _veins;
        public static Texture2D Veins
        {
            get
            {
                if (_veins != null) return _veins;
                const int n = 256;
                _veins = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "BossMarkVeins", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
                var rng = new System.Random(7);
                var dots = new Vector2[26];
                for (int i = 0; i < dots.Length; i++) dots[i] = new Vector2((float)rng.NextDouble(), (float)rng.NextDouble());
                var px = new Color32[n * n];
                const float w = Mathf.PI * 2f;
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float u = x / (float)n, v = y / (float)n;
                        float a = u + 0.022f * Mathf.Sin(w * (3f * v + u)) + 0.012f * Mathf.Sin(w * (7f * v - 2f * u)), b = v + 0.022f * Mathf.Sin(w * (3f * u - v)) + 0.012f * Mathf.Sin(w * (8f * u + v));
                        float one = 9f, two = 9f;
                        foreach (var d in dots)
                        {
                            float dx = Mathf.Abs(Mathf.Repeat(a - d.x + 0.5f, 1f) - 0.5f), dy = Mathf.Abs(Mathf.Repeat(b - d.y + 0.5f, 1f) - 0.5f);
                            float r = Mathf.Sqrt(dx * dx + dy * dy);
                            if (r < one) { two = one; one = r; } else if (r < two) two = r;
                        }
                        float crack = Mathf.Exp(-(two - one) * 55f), haze = 0.5f + 0.5f * Mathf.Sin(w * (2f * a + b)) * Mathf.Sin(w * (a - 2f * b));
                        float al = Mathf.Clamp01(0.48f + 0.22f * haze + 0.7f * crack), hot = 0.30f + 0.70f * crack; // dark between the cracks, so it shows on pale floors too
                        px[y * n + x] = new Color(hot, hot, hot, al);
                    }
                _veins.SetPixels32(px);
                _veins.Apply(true, true);
                return _veins;
            }
        }

        private bool Holds(Vector3 p)
        {
            var o = p - _centre; o.y = 0f;
            if (_length > 0f)
            {
                float a = Vector3.Dot(o, _way);
                return a > -0.2f && a < _length + 0.2f && Mathf.Abs(Vector3.Dot(o, Vector3.Cross(Vector3.up, _way))) < _wide * 0.5f + 0.15f;
            }
            float r = o.magnitude;
            return r <= _outer && r >= _inner && (_half >= 179f || r < 0.4f || Vector3.Angle(o, _way) <= _half);
        }

        private void Update()
        {
            _t += Time.deltaTime;
            var hero = EterniusHeroController.Instance;
            if (!_burst && _follow != null && _t < _followFor)
            {
                var to = _follow.position; to.y = _centre.y;
                _centre = Vector3.Lerp(_centre, to, 1f - Mathf.Exp(-7f * Time.deltaTime));
                transform.position = _centre;
            }
            if (!_burst && _t >= _delay)
            {
                _burst = true;
                if (hero != null && _damage > 0f && Mathf.Abs(Time.time - _lastBlow) > 0.15f && Holds(hero.transform.position)) { _lastBlow = Time.time; hero.ReceiveEnemyHit(_damage); } // marks that cross are one blow
                Burst();
                if (_linger <= 0f) { Destroy(gameObject); return; }
                _tick = 0.6f;
            }
            if (_burst)
            {
                _tick -= Time.deltaTime;
                if (_tick <= 0f) // a pool bites a little for as long as you stand in it
                {
                    _tick = 0.6f;
                    if (hero != null && Mathf.Abs(Time.time - _lastBurn) > 0.5f && Holds(hero.transform.position)) { _lastBurn = Time.time; hero.ReceiveEnemyHit(_damage * 0.3f); } // pools on top of each other burn no worse
                }
                if (_t > _delay + _linger) { Destroy(gameObject); return; }
            }
            Paint(Mathf.Clamp01(_t / Mathf.Max(0.05f, _delay)));
        }

        private void Burst()
        {
            var spots = new List<Vector3>();
            float size;
            if (_length > 0f)
            {
                int n = Mathf.Clamp(Mathf.RoundToInt(_length / 4.5f), 1, 6);
                for (int i = 0; i < n; i++) spots.Add(_centre + _way * (_length * (i + 0.5f) / n));
                size = Mathf.Max(1.4f, _wide * 0.7f);
            }
            else if (_inner <= 0f && _half >= 179f) { spots.Add(_centre); size = Mathf.Min(_outer, 7f); }
            else
            {
                float r = (_inner + _outer) * 0.5f;
                int n = Mathf.Clamp(Mathf.RoundToInt(r * _half / 180f), 3, 8);
                float from = Mathf.Atan2(_way.x, _way.z) * Mathf.Rad2Deg - _half;
                for (int i = 0; i < n; i++)
                {
                    float a = (from + 2f * _half * (i + 0.5f) / n) * Mathf.Deg2Rad;
                    spots.Add(_centre + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * r);
                }
                size = Mathf.Min(3.5f, (_outer - _inner) * 0.5f);
            }
            bool spiky = _element == BossElement.Ice || _element == BossElement.Root || _element == BossElement.Shadow || _element == BossElement.Sand;
            foreach (var s in spots)
            {
                if (_element == BossElement.Storm) EterniusSpellFx.Lightning(s, _colour);
                else if (spiky) EterniusBossSpikes.Rise(s, size * 0.75f, Mathf.Clamp(size * 1.1f, 1.6f, 4.5f), _element);
                else EterniusVFX.SpawnSpellExplosion(s + Vector3.up * 0.4f, size, _colour);
            }
            if (spiky && spots.Count > 0) EterniusVFX.SpawnNovaBurst(_centre + Vector3.up * 0.3f, Mathf.Clamp(size, 2f, 5f), _colour);
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_mat != null) Destroy(_mat);
        }
    }

    /// <summary>Jagged points of ice, root, bone or stone that burst out of the floor and sink again.</summary>
    public class EterniusBossSpikes : MonoBehaviour
    {
        private static Mesh _shape;
        private static readonly Dictionary<BossElement, Material> Looks = new Dictionary<BossElement, Material>();
        private float _t;
        private Vector3 _full;

        public static Mesh Point => _shape != null ? _shape : _shape = Shape();

        public static Material Look(BossElement e)
        {
            if (!Looks.TryGetValue(e, out var mat) || mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                mat.SetColor("_BaseColor", e == BossElement.Ice ? new Color(0.62f, 0.85f, 1f) : e == BossElement.Root ? new Color(0.27f, 0.19f, 0.11f) : e == BossElement.Sand ? new Color(0.62f, 0.45f, 0.25f) : new Color(0.13f, 0.08f, 0.20f));
                mat.SetFloat("_Smoothness", e == BossElement.Ice ? 0.85f : 0.2f);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", EterniusBossMark.Of(e) * (e == BossElement.Ice ? 0.35f : e == BossElement.Shadow ? 0.12f : 0.06f));
                Looks[e] = mat;
            }
            return mat;
        }

        public static void Rise(Vector3 at, float spread, float tall, BossElement e)
        {
            var mat = Look(e);
            var root = new GameObject("BossSpikes");
            root.transform.position = at + Vector3.down * 0.1f;
            int n = Mathf.Clamp(Mathf.RoundToInt(3 + spread * 1.6f), 4, 9);
            for (int i = 0; i < n; i++)
            {
                var go = new GameObject("Spike");
                go.transform.SetParent(root.transform, false);
                float a = i * 2.4f, r = spread * Mathf.Sqrt(i / (float)n);
                go.transform.localPosition = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                go.transform.localRotation = Quaternion.Euler(Random.Range(-16f, 16f) + Mathf.Sin(a) * 14f, Random.Range(0f, 360f), Random.Range(-16f, 16f) - Mathf.Cos(a) * 14f);
                float w = Random.Range(0.35f, 0.6f) * Mathf.Clamp(tall * 0.35f, 0.7f, 1.5f);
                go.transform.localScale = new Vector3(w, tall * Random.Range(0.55f, 1.1f) * (1f - 0.35f * i / n), w);
                go.AddComponent<MeshFilter>().sharedMesh = Point;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
            var me = root.AddComponent<EterniusBossSpikes>();
            root.transform.localScale = new Vector3(1f, 0.02f, 1f);
        }

        private void Update()
        {
            _t += Time.deltaTime;
            float up = _t < 0.12f ? _t / 0.12f : _t < 0.9f ? 1f : 1f - (_t - 0.9f) / 0.45f;
            if (_t > 1.35f) { Destroy(gameObject); return; }
            transform.localScale = new Vector3(1f, Mathf.Max(0.02f, up), 1f);
        }

        private static Mesh Shape()
        {
            const int sides = 6;
            var v = new List<Vector3>(); var tri = new List<int>();
            for (int i = 0; i < sides; i++)
            {
                Vector3 P(int k, float r, float y) { float a = k * Mathf.PI * 2f / sides; return new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r); }
                foreach (var face in new[] { new[] { P(i, 0.8f, 0f), P(i + 1, 0.8f, 0f), P(i + 1, 0.45f, 0.5f) }, new[] { P(i, 0.8f, 0f), P(i + 1, 0.45f, 0.5f), P(i, 0.45f, 0.5f) }, new[] { P(i, 0.45f, 0.5f), P(i + 1, 0.45f, 0.5f), new Vector3(0.08f, 1f, 0.05f) } })
                    foreach (var p in face) { tri.Add(v.Count); v.Add(p); }
            }
            var m = new Mesh { name = "BossSpike" };
            m.SetVertices(v); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
    }

    /// <summary>A wall of force that rolls outward. Jump it, dash it, or stand where the gap is.</summary>
    public class EterniusBossWave : MonoBehaviour
    {
        private const int Points = 90;
        private float _r = 1.5f, _speed, _far, _damage, _gapAt, _gap;
        private bool _hit;
        private BossFight _f;
        private LineRenderer _low, _high;
        private Color _colour;

        public static void Roll(BossFight f, Vector3 at, float far, float speed, float damage, BossElement e, float gapAt = 0f, float gap = 0f)
        {
            var go = new GameObject("BossWave");
            at.y = f.Floor(at);
            go.transform.position = at;
            var w = go.AddComponent<EterniusBossWave>();
            w._f = f; w._far = far; w._speed = speed; w._damage = damage; w._gapAt = gapAt; w._gap = gap;
            w._colour = EterniusBossMark.Of(e);
            w._low = w.Band(2.6f, 0.9f, EterniusVFX.Glow());
            w._high = w.Band(1.1f, 1f, EterniusVFX.Glow());
            f.Marks.Add(go);
        }

        private LineRenderer Band(float wide, float alpha, Material mat)
        {
            var l = new GameObject("Band").AddComponent<LineRenderer>();
            l.transform.SetParent(transform, false);
            l.sharedMaterial = mat;
            l.positionCount = Points;
            l.widthMultiplier = wide;
            l.startColor = l.endColor = new Color(_colour.r, _colour.g, _colour.b, alpha);
            l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return l;
        }

        private void Update()
        {
            _r += _speed * Time.deltaTime;
            if (_r > _far) { Destroy(gameObject); return; }
            for (int i = 0; i < Points; i++)
            {
                float a = (_gapAt + _gap * 0.5f + (360f - _gap) * i / (Points - 1f)) * Mathf.Deg2Rad;
                var p = transform.position + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * _r;
                _low.SetPosition(i, p + Vector3.up * 0.35f);
                _high.SetPosition(i, p + Vector3.up * (0.75f + 0.15f * Mathf.Sin(i * 0.9f + Time.time * 12f)));
            }
            var hero = EterniusHeroController.Instance;
            if (_hit || hero == null) return;
            var o = hero.transform.position - transform.position;
            float high = o.y; o.y = 0f;
            if (Mathf.Abs(o.magnitude - _r) > 0.6f) return;
            if (high > 0.9f) return; // jumped it
            if (_gap > 0f && Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(o.x, o.z) * Mathf.Rad2Deg, _gapAt)) < _gap * 0.5f) return;
            _hit = true;
            hero.ReceiveEnemyHit(_damage);
        }
    }

    /// <summary>A bolt with a mind of its own: it can wait, chase, curve, weave, or come back.</summary>
    public class EterniusBossBolt : MonoBehaviour
    {
        public float Damage, Speed = 11f, Life = 3f, Wait, Homing, Curve, Weave;
        public bool AimOnLaunch, Returns;
        public Transform Around; // circles this while it waits
        public float Orbit, OrbitAt;
        private Vector3 _dir;
        private float _t, _born;
        private bool _gone;
        private static float _lastHit = -10f;

        public static EterniusBossBolt Fire(BossFight f, Vector3 from, Vector3 way, float damage, Color colour, float size = 0.26f)
        {
            var go = new GameObject("BossBolt");
            go.transform.position = from;
            go.transform.localScale = Vector3.one * (size * 2f);
            var b = go.AddComponent<EterniusBossBolt>();
            way.y = 0f;
            b._dir = way.sqrMagnitude > 0.001f ? way.normalized : Vector3.forward;
            b.Damage = damage;
            EterniusSpellFx.Comet(go.transform, colour, size);
            f.Marks.Add(go);
            return b;
        }

        private void Update()
        {
            var hero = EterniusHeroController.Instance;
            _t += Time.deltaTime;
            if (hero == null) { Destroy(gameObject); return; }
            Vector3 aim = hero.transform.position + Vector3.up;
            if (_t < Wait)
            {
                if (Around != null)
                {
                    float a = (OrbitAt + _t * 40f) * Mathf.Deg2Rad;
                    transform.position = Around.position + new Vector3(Mathf.Sin(a) * Orbit, 1.3f, Mathf.Cos(a) * Orbit);
                }
                return;
            }
            if (!_gone)
            {
                _gone = true;
                _born = _t;
                if (AimOnLaunch) { _dir = aim - transform.position; _dir.y = 0f; _dir.Normalize(); }
            }
            float age = _t - _born;
            if (age > Life) { Destroy(gameObject); return; }
            if (Returns && age > Life * 0.5f) { _dir = -_dir; Returns = false; }
            if (Homing > 0f)
            {
                var to = aim - transform.position; to.y = 0f;
                _dir = Vector3.RotateTowards(_dir, to.normalized, Homing * Mathf.Deg2Rad * Time.deltaTime, 0f);
            }
            if (Curve != 0f) _dir = Quaternion.Euler(0f, Curve * Time.deltaTime, 0f) * _dir;
            var step = _dir * Speed;
            if (Weave > 0f) step += Vector3.Cross(Vector3.up, _dir) * (Mathf.Cos(age * 7f) * Weave);
            step.y = Mathf.Clamp(aim.y - transform.position.y, -1f, 1f) * 4f; // settles to chest height
            transform.position += step * Time.deltaTime;
            if ((aim - transform.position).sqrMagnitude > 0.95f * 0.95f) return;
            if (Damage > 0f && Mathf.Abs(Time.time - _lastHit) > 0.3f) { _lastHit = Time.time; hero.ReceiveEnemyHit(Damage); } // a whole volley landing together is one blow
            Destroy(gameObject);
        }
    }
}
