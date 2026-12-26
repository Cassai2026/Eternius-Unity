using System.Collections;
using Eternius.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eternius.UI
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class EterniusBossDrama : MonoBehaviour
    {
        private static bool _hooked;
        private static EterniusBossDrama _instance;

        private CanvasGroup _cardGroup;
        private RectTransform _cardRt;
        private UnityEngine.UI.Image _topLine;
        private UnityEngine.UI.Image _botLine;
        private UnityEngine.UI.Text _titleTxt;
        private UnityEngine.UI.Text _subTxt;
        private UnityEngine.UI.Image _flashImg;
        private Font _font;

        private Coroutine _bannerRoutine;
        private Coroutine _slowMoRoutine;
        private bool _slowMoActive;

        private float _shakeIntensity;
        private float _shakeLeft;
        private float _shakeDuration;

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
            var go = new GameObject("EterniusBossDrama");
            _instance = go.AddComponent<EterniusBossDrama>();
        }

        private void Awake()
        {
            _instance = this;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildUI();
        }

        private void OnEnable()
        {
            EterniusBoss.BossAwakened += HandleBossAwakened;
            EterniusBoss.BossEnteredPhase2 += HandlePhase2;
            EterniusBoss.BossSlain += HandleBossSlain;
        }

        private void OnDisable()
        {
            EterniusBoss.BossAwakened -= HandleBossAwakened;
            EterniusBoss.BossEnteredPhase2 -= HandlePhase2;
            EterniusBoss.BossSlain -= HandleBossSlain;
        }

        private void OnDestroy()
        {
            if (_slowMoActive)
            {
                _slowMoActive = false;
                if (EterniusGameLoop.Instance == null || !EterniusGameLoop.Instance.IsPaused)
                    Time.timeScale = 1f;
            }
            if (_instance == this) _instance = null;
        }

        private void HandleBossAwakened(EterniusBoss boss)
        {
            if (boss == null) return;
            ShowCard(boss.DisplayName.ToUpperInvariant(), "GATE GUARDIAN AWAKENS", boss.AccentColor, 3.2f, false);
        }

        private void HandlePhase2(EterniusBoss boss)
        {
            if (boss == null) return;
            TriggerShake(0.28f, 0.38f);
            ShowCard(boss.DisplayName.ToUpperInvariant(), "PHASE II — ENRAGED", boss.AccentColor, 2.8f, true);
        }

        private void HandleBossSlain(EterniusBoss boss)
        {
            if (boss == null) return;
            TriggerShake(0.22f, 0.28f);
            ShowCard(boss.DisplayName.ToUpperInvariant(), "GUARDIAN VANQUISHED", new Color(1f, 0.84f, 0.36f), 3.4f, true);
            if (_slowMoRoutine != null) StopCoroutine(_slowMoRoutine);
            _slowMoRoutine = StartCoroutine(KillSlowMo());
        }

        private void TriggerShake(float intensity, float duration)
        {
            _shakeIntensity = Mathf.Max(_shakeIntensity, intensity);
            _shakeDuration = Mathf.Max(0.05f, duration);
            _shakeLeft = duration;
        }

        private void LateUpdate()
        {
            if (_shakeLeft <= 0f) return;
            _shakeLeft -= Time.unscaledDeltaTime;
            var cam = Camera.main;
            if (cam == null) return;
            float fade = Mathf.Clamp01(_shakeLeft / _shakeDuration);
            float mag = _shakeIntensity * fade * fade;
            cam.transform.position += new Vector3(
                Random.Range(-mag, mag),
                Random.Range(-mag * 0.65f, mag * 0.65f),
                Random.Range(-mag, mag));
            if (_shakeLeft <= 0f) _shakeIntensity = 0f;
        }

        private void ShowCard(string title, string subtitle, Color accent, float holdSec, bool withFlash)
        {
            if (_bannerRoutine != null) StopCoroutine(_bannerRoutine);
            _bannerRoutine = StartCoroutine(AnimateCard(title, subtitle, accent, holdSec, withFlash));
        }

        private IEnumerator AnimateCard(string title, string subtitle, Color accent, float holdSec, bool withFlash)
        {
            _titleTxt.text = title;
            _subTxt.text = subtitle;
            _topLine.color = accent;
            _botLine.color = accent;
            _cardGroup.gameObject.SetActive(true);

            Vector2 basePos = new Vector2(0f, -118f);
            float fadeIn = 0.38f;
            float t = 0f;
            while (t < fadeIn)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / fadeIn);
                float ease = 1f - Mathf.Pow(1f - u, 3f);
                _cardGroup.alpha = ease;
                _cardRt.anchoredPosition = basePos + new Vector2(0f, Mathf.Lerp(26f, 0f, ease));
                if (withFlash && _flashImg != null)
                    _flashImg.color = new Color(accent.r, accent.g, accent.b, (1f - u) * 0.24f);
                yield return null;
            }
            if (_flashImg != null) _flashImg.color = new Color(accent.r, accent.g, accent.b, 0f);
            _cardGroup.alpha = 1f;
            _cardRt.anchoredPosition = basePos;

            t = 0f;
            while (t < holdSec)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }

            float fadeOut = 0.55f;
            t = 0f;
            while (t < fadeOut)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / fadeOut);
                _cardGroup.alpha = 1f - u;
                yield return null;
            }
            _cardGroup.alpha = 0f;
            _cardGroup.gameObject.SetActive(false);
        }

        private IEnumerator KillSlowMo()
        {
            _slowMoActive = true;
            if (EterniusGameLoop.Instance == null || !EterniusGameLoop.Instance.IsPaused)
                Time.timeScale = 0.25f;

            float hold = 0.95f;
            float t = 0f;
            while (t < hold)
            {
                if (EterniusGameLoop.Instance == null || !EterniusGameLoop.Instance.IsPaused)
                {
                    Time.timeScale = 0.25f;
                    t += Time.unscaledDeltaTime;
                }
                yield return null;
            }

            float ramp = 0.45f;
            t = 0f;
            while (t < ramp)
            {
                if (EterniusGameLoop.Instance == null || !EterniusGameLoop.Instance.IsPaused)
                {
                    t += Time.unscaledDeltaTime;
                    Time.timeScale = Mathf.Lerp(0.25f, 1.0f, Mathf.Clamp01(t / ramp));
                }
                yield return null;
            }

            if (EterniusGameLoop.Instance == null || !EterniusGameLoop.Instance.IsPaused)
                Time.timeScale = 1.0f;
            _slowMoActive = false;
        }

        private void BuildUI()
        {
            var canvasGo = new GameObject("BossDramaCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 22;
            var scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            // Intentionally no GraphicRaycaster

            // Fullscreen flash overlay
            var flashGo = new GameObject("FlashOverlay");
            flashGo.transform.SetParent(canvasGo.transform, false);
            var fRt = flashGo.AddComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;
            _flashImg = flashGo.AddComponent<UnityEngine.UI.Image>();
            _flashImg.color = new Color(1f, 0.85f, 0.35f, 0f);
            _flashImg.raycastTarget = false;

            // Boss title strip
            var card = new GameObject("BossCard");
            card.transform.SetParent(canvasGo.transform, false);
            _cardRt = card.AddComponent<RectTransform>();
            _cardRt.anchorMin = new Vector2(0.5f, 1f);
            _cardRt.anchorMax = new Vector2(0.5f, 1f);
            _cardRt.pivot = new Vector2(0.5f, 1f);
            _cardRt.anchoredPosition = new Vector2(0f, -118f);
            _cardRt.sizeDelta = new Vector2(960f, 126f);

            var bg = card.AddComponent<UnityEngine.UI.Image>();
            bg.color = new Color(0.05f, 0.04f, 0.08f, 0.86f);
            bg.raycastTarget = false;

            _cardGroup = card.AddComponent<CanvasGroup>();
            _cardGroup.alpha = 0f;
            _cardGroup.blocksRaycasts = false;
            _cardGroup.interactable = false;

            _topLine = MakeLine(card.transform, "TopLine", 1f, new Vector2(0f, 0f));
            _botLine = MakeLine(card.transform, "BotLine", 0f, new Vector2(0f, 0f));

            _titleTxt = MakeText(card.transform, "Title", "", 38, new Color(0.97f, 0.94f, 0.86f), FontStyle.Bold);
            SetAnchor(_titleTxt.rectTransform, 0.05f, 0.42f, 0.95f, 0.94f);

            _subTxt = MakeText(card.transform, "Subtitle", "", 20, new Color(1f, 0.82f, 0.36f), FontStyle.Bold);
            SetAnchor(_subTxt.rectTransform, 0.05f, 0.08f, 0.95f, 0.44f);

            card.SetActive(false);
        }

        private UnityEngine.UI.Image MakeLine(Transform parent, string name, float anchorY, Vector2 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.04f, anchorY);
            rt.anchorMax = new Vector2(0.96f, anchorY);
            rt.pivot = new Vector2(0.5f, anchorY);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(0f, 2.5f);
            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.color = new Color(1f, 0.82f, 0.32f);
            img.raycastTarget = false;
            return img;
        }

        private UnityEngine.UI.Text MakeText(Transform parent, string name, string content, int size, Color color, FontStyle style)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var t = go.AddComponent<UnityEngine.UI.Text>();
            t.font = _font;
            t.fontStyle = style;
            t.text = content;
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
