using Eternius.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eternius.UI
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class EterniusDamageNumbers : MonoBehaviour
    {
        private const int PoolSize = 36;
        private const float Lifetime = 0.85f;

        private static bool _hooked;
        private static EterniusDamageNumbers _instance;

        private struct Entry
        {
            public bool active;
            public UnityEngine.UI.Text text;
            public RectTransform rt;
            public Vector3 worldPos;
            public Vector3 drift;
            public float elapsed;
            public float startScale;
            public Color baseColor;
        }

        private Entry[] _pool;
        private int _nextIdx;
        private Font _font;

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
            var go = new GameObject("EterniusDamageNumbers");
            _instance = go.AddComponent<EterniusDamageNumbers>();
        }

        private void Awake()
        {
            _instance = this;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildPool();
        }

        private void OnEnable()
        {
            EterniusCombatTarget.AnyTargetDamaged += HandleTargetDamaged;
            EterniusGameLoop.PlayerDamaged += HandlePlayerDamaged;
            EterniusGameLoop.PlayerHealed += HandlePlayerHealed;
        }

        private void OnDisable()
        {
            EterniusCombatTarget.AnyTargetDamaged -= HandleTargetDamaged;
            EterniusGameLoop.PlayerDamaged -= HandlePlayerDamaged;
            EterniusGameLoop.PlayerHealed -= HandlePlayerHealed;
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private void BuildPool()
        {
            var canvasGo = new GameObject("DamageNumbersCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 18;
            var scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            // Intentionally no GraphicRaycaster so floating numbers never block clicks

            _pool = new Entry[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                var go = new GameObject($"DmgNum_{i}");
                go.transform.SetParent(canvasGo.transform, false);
                var rt = go.AddComponent<RectTransform>();
                rt.sizeDelta = new Vector2(220f, 52f);
                var txt = go.AddComponent<UnityEngine.UI.Text>();
                txt.font = _font;
                txt.fontStyle = FontStyle.Bold;
                txt.alignment = TextAnchor.MiddleCenter;
                txt.raycastTarget = false;
                txt.horizontalOverflow = HorizontalWrapMode.Overflow;
                txt.verticalOverflow = VerticalWrapMode.Overflow;

                var outline = go.AddComponent<UnityEngine.UI.Outline>();
                outline.effectColor = new Color(0f, 0f, 0f, 0.92f);
                outline.effectDistance = new Vector2(1.5f, -1.5f);

                var shadow = go.AddComponent<UnityEngine.UI.Shadow>();
                shadow.effectColor = new Color(0f, 0f, 0f, 0.72f);
                shadow.effectDistance = new Vector2(0f, -2f);

                go.SetActive(false);
                _pool[i] = new Entry { text = txt, rt = rt };
            }
        }

        private void HandleTargetDamaged(EterniusCombatTarget target, float raw, float finalDmg, bool isCrit, bool isWeakPoint)
        {
            if (target == null) return;
            Vector3 pos = target.TargetCenter + Vector3.up * (target.IsBoss ? 0.95f : 0.65f);
            pos += new Vector3(Random.Range(-0.45f, 0.45f), Random.Range(-0.1f, 0.25f), Random.Range(-0.45f, 0.45f));

            int val = Mathf.Max(1, Mathf.RoundToInt(finalDmg));
            if (isWeakPoint)
                Spawn(pos, $"{val} 2x!", new Color(1f, 0.67f, 0.13f), 35, 1.55f);
            else if (isCrit)
                Spawn(pos, $"{val}!", new Color(1f, 0.84f, 0.30f), 31, 1.45f);
            else
                Spawn(pos, val.ToString(), new Color(0.96f, 0.95f, 0.91f), 22, 1.15f);
        }

        private void HandlePlayerDamaged(float dmg, bool wasShielded)
        {
            var hero = EterniusHeroController.Instance;
            if (hero == null) return;
            Vector3 pos = hero.transform.position + Vector3.up * 2.1f + new Vector3(Random.Range(-0.35f, 0.35f), 0f, Random.Range(-0.35f, 0.35f));
            int val = Mathf.Max(1, Mathf.RoundToInt(dmg));
            if (wasShielded)
                Spawn(pos, $"BLOCKED -{val}", new Color(0.43f, 0.85f, 1f), 22, 1.2f);
            else
                Spawn(pos, $"-{val}", new Color(1f, 0.31f, 0.35f), 25, 1.3f);
        }

        private void HandlePlayerHealed(float amount)
        {
            var hero = EterniusHeroController.Instance;
            if (hero == null) return;
            Vector3 pos = hero.transform.position + Vector3.up * 2.25f + new Vector3(Random.Range(-0.3f, 0.3f), 0f, Random.Range(-0.3f, 0.3f));
            int val = Mathf.Max(1, Mathf.RoundToInt(amount));
            Spawn(pos, $"+{val}", new Color(0.32f, 0.91f, 0.51f), 22, 1.2f);
        }

        private void Spawn(Vector3 worldPos, string label, Color color, int fontSize, float startScale)
        {
            if (_pool == null || _pool.Length == 0) return;
            int idx = _nextIdx;
            _nextIdx = (_nextIdx + 1) % _pool.Length;

            ref var e = ref _pool[idx];
            e.active = true;
            e.worldPos = worldPos;
            e.drift = new Vector3(Random.Range(-0.45f, 0.45f), Random.Range(1.45f, 2.05f), Random.Range(-0.45f, 0.45f));
            e.elapsed = 0f;
            e.startScale = startScale;
            e.baseColor = color;
            e.text.text = label;
            e.text.fontSize = fontSize;
            e.text.color = color;
            e.rt.localScale = Vector3.one * startScale;
            e.text.gameObject.SetActive(true);
            PositionEntry(ref e);
        }

        private void Update()
        {
            if (_pool == null) return;
            float dt = Time.unscaledDeltaTime;
            var cam = Camera.main;

            for (int i = 0; i < _pool.Length; i++)
            {
                if (!_pool[i].active) continue;
                ref var e = ref _pool[i];
                e.elapsed += dt;
                if (e.elapsed >= Lifetime)
                {
                    e.active = false;
                    e.text.gameObject.SetActive(false);
                    continue;
                }

                float t = e.elapsed / Lifetime;
                e.worldPos += e.drift * (dt * (1f - t * 0.55f));

                float scale = t < 0.16f ? Mathf.Lerp(e.startScale, 1.0f, t / 0.16f) : 1.0f;
                e.rt.localScale = Vector3.one * scale;

                float alpha = t > 0.55f ? Mathf.Clamp01(1f - (t - 0.55f) / 0.45f) : 1f;
                var c = e.baseColor;
                c.a = alpha;
                e.text.color = c;

                if (cam != null)
                {
                    Vector3 sp = cam.WorldToScreenPoint(e.worldPos);
                    if (sp.z <= 0f)
                        e.text.enabled = false;
                    else
                    {
                        e.text.enabled = true;
                        e.rt.position = sp;
                    }
                }
            }
        }

        private static void PositionEntry(ref Entry e)
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 sp = cam.WorldToScreenPoint(e.worldPos);
            e.text.enabled = sp.z > 0f;
            if (sp.z > 0f) e.rt.position = sp;
        }
    }
}
