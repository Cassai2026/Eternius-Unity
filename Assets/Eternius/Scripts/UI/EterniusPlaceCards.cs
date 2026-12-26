using System.Collections;
using Eternius.Gameplay;
using Eternius.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eternius.UI
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class EterniusPlaceCards : MonoBehaviour
    {
        private static bool _hooked;
        private static EterniusPlaceCards _instance;

        private CanvasGroup _group;
        private RectTransform _lineTop;
        private RectTransform _lineBot;
        private UnityEngine.UI.Text _eyebrow;
        private UnityEngine.UI.Text _placeTxt;
        private int _lastStageIdx = -1;
        private Coroutine _routine;
        private bool _suppressedByBoss;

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
            if (sceneName == "StartMenu" || sceneName == "OpenWorld" || _instance != null) return;
            var go = new GameObject("EterniusPlaceCards");
            _instance = go.AddComponent<EterniusPlaceCards>();
        }

        private void Awake()
        {
            _instance = this;
            BuildUI();
        }

        private void OnEnable()
        {
            EterniusBoss.BossAwakened += HandleBossAwakened;
        }

        private void OnDisable()
        {
            EterniusBoss.BossAwakened -= HandleBossAwakened;
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private void HandleBossAwakened(EterniusBoss boss)
        {
            _suppressedByBoss = true;
            if (_routine != null) StopCoroutine(_routine);
            if (_group != null)
            {
                _group.alpha = 0f;
                _group.gameObject.SetActive(false);
            }
        }

        private void Update()
        {
            if (_suppressedByBoss) return;
            var sm = EterniusStageManager.Instance;
            if (sm == null || sm.TotalStages <= 0) return;

            if (sm.CurrentStageIndex != _lastStageIdx && !string.IsNullOrEmpty(sm.CurrentStageName))
            {
                _lastStageIdx = sm.CurrentStageIndex;
                var loader = FindAnyObjectByType<EterniusLevelLoader>();
                var lvl = loader?.LoadedLevel;

                string eyebrow;
                if (_lastStageIdx == 0 && lvl != null)
                {
                    string gate = string.IsNullOrEmpty(lvl.gateTitle) ? $"Gate {lvl.levelNumber}" : lvl.gateTitle;
                    string place = string.IsNullOrEmpty(lvl.placeName) ? gate : $"{lvl.placeName}  —  {gate}";
                    eyebrow = place.ToUpperInvariant();
                }
                else
                {
                    eyebrow = $"STAGE {_lastStageIdx + 1} OF {sm.TotalStages}";
                }

                Show(eyebrow, sm.CurrentStageName.ToUpperInvariant());
            }
        }

        private void Show(string eyebrow, string placeName)
        {
            if (_group == null) return;
            _eyebrow.text = eyebrow;
            _placeTxt.text = placeName;
            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(Animate());
        }

        private IEnumerator Animate()
        {
            _group.gameObject.SetActive(true);
            float fadeIn = 0.45f;
            float t = 0f;
            while (t < fadeIn)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / fadeIn);
                float ease = 1f - Mathf.Pow(1f - u, 3f);
                _group.alpha = ease;
                float w = Mathf.Lerp(180f, 620f, ease);
                _lineTop.sizeDelta = new Vector2(w, 1.5f);
                _lineBot.sizeDelta = new Vector2(w, 1.5f);
                yield return null;
            }
            _group.alpha = 1f;

            t = 0f;
            while (t < 2.8f)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }

            float fadeOut = 0.65f;
            t = 0f;
            while (t < fadeOut)
            {
                t += Time.unscaledDeltaTime;
                _group.alpha = 1f - Mathf.Clamp01(t / fadeOut);
                yield return null;
            }
            _group.alpha = 0f;
            _group.gameObject.SetActive(false);
        }

        private void BuildUI()
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvasGo = new GameObject("PlaceCardsCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 17;
            var scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var card = new GameObject("PlaceCard");
            card.transform.SetParent(canvasGo.transform, false);
            var rt = card.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -158f);
            rt.sizeDelta = new Vector2(760f, 94f);

            var bg = card.AddComponent<UnityEngine.UI.Image>();
            bg.color = new Color(0.04f, 0.03f, 0.07f, 0.42f);
            bg.raycastTarget = false;

            _group = card.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;

            Color gold = new Color(0.95f, 0.80f, 0.42f, 0.85f);
            _lineTop = MakeLine(card.transform, "LineTop", 1f, gold);
            _lineBot = MakeLine(card.transform, "LineBot", 0f, gold);

            _eyebrow = MakeText(card.transform, "Eyebrow", font, 14, gold, FontStyle.Bold);
            SetAnchor(_eyebrow.rectTransform, 0.05f, 0.62f, 0.95f, 0.96f);

            _placeTxt = MakeText(card.transform, "PlaceName", font, 34, new Color(0.96f, 0.93f, 0.86f), FontStyle.Bold);
            SetAnchor(_placeTxt.rectTransform, 0.05f, 0.08f, 0.95f, 0.66f);

            card.SetActive(false);
        }

        private static RectTransform MakeLine(Transform parent, string name, float anchorY, Color col)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, anchorY);
            rt.anchorMax = new Vector2(0.5f, anchorY);
            rt.pivot = new Vector2(0.5f, anchorY);
            rt.sizeDelta = new Vector2(560f, 1.5f);
            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.color = col;
            img.raycastTarget = false;
            return rt;
        }

        private static UnityEngine.UI.Text MakeText(Transform parent, string name, Font font, int size, Color color, FontStyle style)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var t = go.AddComponent<UnityEngine.UI.Text>();
            t.font = font;
            t.fontStyle = style;
            t.fontSize = size;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = color;
            t.raycastTarget = false;
            var sh = go.AddComponent<UnityEngine.UI.Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            sh.effectDistance = new Vector2(0f, -2f);
            return t;
        }

        private static void SetAnchor(RectTransform rt, float xMin, float yMin, float xMax, float yMax)
        {
            rt.anchorMin = new Vector2(xMin, yMin);
            rt.anchorMax = new Vector2(xMax, yMax);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
