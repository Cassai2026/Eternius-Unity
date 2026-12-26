using Eternius.Core;
using Eternius.Data;
using Eternius.Gameplay;
using UnityEngine;

namespace Eternius.World
{
    /// <summary>
    /// A stone arch at the end of one part of a tile level. When that part is cleared light swirls inside it
    /// and carries the hero to the next. A secret one is only a faint shimmer on the ground.
    /// </summary>
    public class EterniusTilePortal : MonoBehaviour
    {
        private const int Arms = 5, Points = 28;

        private Vector3 _to;
        private int _afterStage;
        private bool _open, _secret, _doorway;
        public bool Secret => _secret;
        private bool _wayOut;
        private string _title;
        /// <summary>The way back out of a hidden room: a tall bright column, so nobody gets lost in there.</summary>
        public bool WayOut => _wayOut;
        public int AfterStage => _afterStage;
        private Vector3 _look = Vector3.up * 2.4f;
        private Vector2 _size = Vector2.one;
        private static readonly Color Gold = new Color(1f, 0.78f, 0.34f);
        private Light _light;
        private Transform _swirl;
        private LineRenderer[] _lines;
        private ParticleSystem _motes;
        private EterniusHeroController _hero;
        private System.Action _enter; // a portal in the town: it is open from the start and leads to a level
        private bool _sealed;

        /// <summary>A portal standing in the town. A sealed one is a dark arch that goes nowhere yet.</summary>
        public static void SpawnInTown(Transform parent, Vector3 at, EterniusAssetCatalog catalog, bool isSealed, System.Action enter)
        {
            var go = new GameObject("TownPortal");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 180f, 0f)); // facing the camera
            var p = go.AddComponent<EterniusTilePortal>();
            p._enter = enter;
            p._sealed = isSealed;
            p.Build(catalog);
            p.Show(!isSealed);
        }

        public static void Spawn(Transform parent, PortalData data, EterniusLevelLoader loader)
        {
            var go = new GameObject(data.secret ? "SecretPortal" : "Portal");
            go.transform.SetParent(parent, false);
            go.transform.position = EterniusCoords.ToUnityPos(data.posMeters);
            var p = go.AddComponent<EterniusTilePortal>();
            p._to = EterniusCoords.ToUnityPos(data.toPosMeters);
            p._afterStage = data.afterStage;
            p._secret = data.secret;
            p._title = data.title;
            p._doorway = data.doorway;
            p._wayOut = data.secret && go.transform.position.x > 750f * EterniusLevelScale.Factor * EterniusLevelScale.Wider; // the hidden rooms are all built far off to one side
            if (data.doorway)
            {
                p._look = new Vector3(0f, data.lookUp, data.lookAhead);
                p._size = new Vector2(data.lookWide, data.lookTall);
            }
            p.Build(loader.catalog);
        }

        private void Build(EterniusAssetCatalog catalog)
        {
            var arch = _secret || _doorway ? null : catalog.GetPrefab("Models/Scenery/arch_v2.glb");
            if (arch != null)
            {
                var stone = Instantiate(arch, transform);
                var rs = stone.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    var b = rs[0].bounds;
                    foreach (var r in rs) b.Encapsulate(r.bounds);
                    if (b.size.z > b.size.x) stone.transform.rotation = Quaternion.Euler(0f, 90f, 0f) * stone.transform.rotation; // face the path
                    stone.transform.localScale *= 6f / Mathf.Max(0.01f, b.size.y);
                    b = rs[0].bounds;
                    foreach (var r in rs) b.Encapsulate(r.bounds);
                    stone.transform.position += transform.position - new Vector3(b.center.x, b.min.y, b.center.z);
                }
                // its own colour reads as a flat pink, so it gets the game's rock surface
                var rock = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                rock.SetColor("_BaseColor", new Color(0.46f, 0.43f, 0.46f));
                rock.SetFloat("_Smoothness", 0.12f);
                var face = catalog.GetTexture("Textures/Surfaces/rock.png");
                if (face != null) { rock.SetTexture("_BaseMap", face); rock.SetTextureScale("_BaseMap", new Vector2(2f, 2f)); }
                var bumps = catalog.GetTexture("Textures/Surfaces/rock_normal.png");
                if (bumps != null) { rock.SetTexture("_BumpMap", bumps); rock.SetTextureScale("_BumpMap", new Vector2(2f, 2f)); rock.EnableKeyword("_NORMALMAP"); }
                foreach (var r in rs)
                {
                    var all = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < all.Length; i++) all[i] = rock;
                    r.sharedMaterials = all;
                }
                foreach (var c in stone.GetComponentsInChildren<Collider>()) Destroy(c);
            }

            var glow = EterniusVFX.Glow();
            if (!_secret)
            {
                _swirl = new GameObject("Swirl").transform;
                _swirl.SetParent(transform, false);
                _swirl.localPosition = _look;
                _swirl.localScale = new Vector3(_size.x, _size.y, 1f);
                for (int layer = 0; layer < 3; layer++) // a dark gateway behind, so the light shows against any view
                {
                    var hole = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Destroy(hole.GetComponent<Collider>());
                    hole.transform.SetParent(_swirl, false);
                    hole.transform.localPosition = Vector3.forward * (0.12f + layer * 0.02f);
                    hole.transform.localScale = new Vector3(4.6f - layer * 0.7f, 6.2f - layer * 0.9f, 1f);
                    var dark = new Material(EterniusVFX.Shade());
                    var tone = _doorway ? new Color(0.45f + layer * 0.2f, 0.28f + layer * 0.16f, 0.06f + layer * 0.05f, 1f)
                        : new Color(0.07f + layer * 0.05f, 0.01f, 0.16f + layer * 0.1f, 1f);
                    dark.color = tone;
                    if (dark.HasProperty("_BaseColor")) dark.SetColor("_BaseColor", tone);
                    hole.GetComponent<Renderer>().sharedMaterial = dark;
                }
                _lines = new LineRenderer[Arms];
                for (int a = 0; a < Arms; a++)
                {
                    var line = new GameObject("Arm").AddComponent<LineRenderer>();
                    line.transform.SetParent(_swirl, false);
                    line.useWorldSpace = false;
                    line.sharedMaterial = glow;
                    line.positionCount = Points;
                    line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.05f), new Keyframe(0.5f, 0.75f), new Keyframe(1f, 0.02f));
                    line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    _lines[a] = line;
                }
            }

            var go = new GameObject("Motes");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = _secret ? Vector3.up * 0.1f : _look;
            go.transform.localRotation = Quaternion.Euler(_secret ? -90f : 0f, 0f, 0f);
            _motes = go.AddComponent<ParticleSystem>();
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = glow;
            var main = _motes.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
            main.startSpeed = _secret ? new ParticleSystem.MinMaxCurve(_wayOut ? 1.6f : 0.4f, _wayOut ? 3.2f : 1.1f) : new ParticleSystem.MinMaxCurve(-1.2f, -0.4f);
            main.startSize = _secret ? new ParticleSystem.MinMaxCurve(_wayOut ? 0.12f : 0.05f, _wayOut ? 0.34f : 0.14f) : new ParticleSystem.MinMaxCurve(0.08f, 0.26f);
            var sh = _motes.shape;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = _secret ? 0.8f : 1.9f * _size.x;

            _light = new GameObject("Glow").AddComponent<Light>();
            _light.transform.SetParent(transform, false);
            _light.transform.localPosition = _secret ? Vector3.up * 0.6f : _look + Vector3.back * (_doorway ? 1.5f : 0f);
            _light.type = LightType.Point;
            _light.range = _wayOut ? 12f : _secret ? 5f : 13f;
            _light.shadows = LightShadows.None;
            Show(false);
        }

        // a few dim embers until the part is cleared, then the whole swirl
        private void Show(bool open)
        {
            _open = open;
            var colour = _secret ? new Color(1f, 0.82f, 0.38f) : open ? (_doorway ? Gold : new Color(0.62f, 0.42f, 1f)) : new Color(0.3f, 0.26f, 0.38f);
            var main = _motes.main;
            main.startColor = new ParticleSystem.MinMaxGradient(colour, Color.Lerp(colour, new Color(0.45f, 0.9f, 1f), _secret || _doorway ? 0f : 0.6f));
            var em = _motes.emission;
            em.rateOverTime = _wayOut ? 90f : _secret ? 9f : open ? 70f : 6f;
            if (_swirl != null) _swirl.gameObject.SetActive(open);
            _light.color = colour;
            _light.intensity = _wayOut ? 6f : _secret ? 1.6f : open ? 4.5f : 0.5f;
        }

        private void Update()
        {
            if (_enter != null)
            {
                if (_hero == null) _hero = FindAnyObjectByType<EterniusHeroController>();
                bool seen = _hero != null && (_hero.transform.position - transform.position).sqrMagnitude < 32f * 32f;
                _light.enabled = seen; // there can be thirty of these
                if (!seen || _sealed) return;
            }
            if (!_open)
            {
                var stages = EterniusStageManager.Instance;
                if (stages == null || stages.ClearedStages <= _afterStage) return;
                Show(true);
            }
            if (_lines != null)
            {
                for (int a = 0; a < Arms; a++)
                {
                    var line = _lines[a];
                    for (int i = 0; i < Points; i++)
                    {
                        float s = i / (Points - 1f);
                        float angle = a * Mathf.PI * 2f / Arms + s * 4.2f - Time.time * 1.9f;
                        float wobble = 1f + 0.06f * Mathf.Sin(Time.time * 5f + i * 0.6f + a);
                        line.SetPosition(i, new Vector3(Mathf.Cos(angle) * 1.55f * s * wobble, Mathf.Sin(angle) * 2.15f * s * wobble, 0f));
                    }
                    var tint = _doorway ? Color.Lerp(Gold, new Color(1f, 0.95f, 0.7f), 0.5f + 0.5f * Mathf.Sin(Time.time * 1.3f + a))
                        : Color.Lerp(new Color(0.5f, 0.25f, 1f), new Color(0.3f, 0.85f, 1f), 0.5f + 0.5f * Mathf.Sin(Time.time * 1.3f + a));
                    line.startColor = new Color(1f, 1f, 1f, 0.9f);
                    line.endColor = new Color(tint.r, tint.g, tint.b, 0.55f);
                }
            }

            if (_hero == null) _hero = FindAnyObjectByType<EterniusHeroController>();
            if (_hero == null) return;
            var gap = _hero.transform.position - transform.position;
            if (_enter != null) // walk into the light itself, so passing by is safe
            {
                if (Mathf.Abs(gap.x) > 1.4f || Mathf.Abs(gap.z) > 0.9f || Mathf.Abs(gap.y) > 3f) return;
                _sealed = true;
                _enter();
                return;
            }
            float near = _secret ? 1.4f : 2.4f;
            if (Mathf.Abs(gap.y) > 4f || new Vector2(gap.x, gap.z).sqrMagnitude > near * near) return;

            var body = _hero.GetComponent<CharacterController>();
            if (body != null) body.enabled = false;
            _hero.transform.SetPositionAndRotation(_to + Vector3.up * 0.6f, Quaternion.identity);
            Physics.SyncTransforms();
            if (body != null) body.enabled = true;
            EterniusGameLoop.Instance?.ShowBanner(_wayOut ? "Back to the path" : _secret ? (string.IsNullOrEmpty(_title) ? "You found a hidden place" : "You found " + _title) : "The way carries you onward", 3f);
            if (!_secret) EterniusStageManager.Instance?.OnPortalUsed(_afterStage);
        }
    }
}
