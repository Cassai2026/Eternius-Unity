using System.Collections.Generic;
using Eternius.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Eternius.UI
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class EterniusDamageMeter : MonoBehaviour
    {
        private const int MaxRows = 5;
        private const float CombatGapSec = 5.0f;

        private static bool _hooked;
        private static EterniusDamageMeter _instance;

        public static float LastTotalDamage { get; private set; }
        public static float LastDps { get; private set; }

        private readonly Dictionary<string, float> _byAbility = new Dictionary<string, float>();
        private readonly List<KeyValuePair<string, float>> _sorted = new List<KeyValuePair<string, float>>();

        private float _totalDamage;
        private float _combatSeconds;
        private float _lastHitTime = -99f;
        private float _uiRefreshTimer;
        private bool _dirty;
        private bool _collapsed;

        // Zero-edit cooldown polling state for ability attribution
        private float _prevStrikeCd;
        private float _prevNovaCd;
        private float _prevVolleyCd;
        private float _prevShieldCd;
        private float _strikeWindowUntil = -1f;
        private float _burstWindowUntil = -1f;
        private float _volleyWindowUntil = -1f;
        private string _recentBurstName;
        private string _lastVolleyAbility;

        private Font _font;
        private GameObject _bodyGo;
        private RectTransform _panelRt;
        private UnityEngine.UI.Text _summaryTxt;
        private UnityEngine.UI.Text _collapseLbl;
        private GameObject[] _rowGos;
        private UnityEngine.UI.Text[] _rowNames;
        private UnityEngine.UI.Text[] _rowVals;
        private RectTransform[] _rowFills;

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
            var go = new GameObject("EterniusDamageMeter");
            _instance = go.AddComponent<EterniusDamageMeter>();
        }

        private void Awake()
        {
            _instance = this;
            LastTotalDamage = 0f;
            LastDps = 0f;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildUI();
            RefreshUI();
        }

        private void OnEnable()
        {
            EterniusCombatTarget.AnyTargetDamaged += HandleTargetDamaged;
        }

        private void OnDisable()
        {
            EterniusCombatTarget.AnyTargetDamaged -= HandleTargetDamaged;
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        public void ResetMeter()
        {
            _byAbility.Clear();
            _sorted.Clear();
            _totalDamage = 0f;
            _combatSeconds = 0f;
            _lastHitTime = -99f;
            _dirty = true;
            RefreshUI();
        }

        public void ToggleCollapsed()
        {
            _collapsed = !_collapsed;
            if (_bodyGo != null) _bodyGo.SetActive(!_collapsed);
            if (_panelRt != null) _panelRt.sizeDelta = new Vector2(268f, _collapsed ? 32f : 196f);
            if (_collapseLbl != null) _collapseLbl.text = _collapsed ? "+" : "–";
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f8Key.wasPressedThisFrame)
                ToggleCollapsed();

            PollHeroCooldowns();

            if (_lastHitTime > 0f && Time.time - _lastHitTime <= CombatGapSec)
            {
                _combatSeconds += Time.deltaTime;
                _dirty = true;
            }

            _uiRefreshTimer += Time.unscaledDeltaTime;
            if (_dirty && _uiRefreshTimer >= 0.2f)
            {
                _uiRefreshTimer = 0f;
                _dirty = false;
                RefreshUI();
            }
        }

        private void PollHeroCooldowns()
        {
            var hero = EterniusHeroController.Instance;
            if (hero == null) return;

            if (hero.StrikeCd > _prevStrikeCd + 0.5f)
                _strikeWindowUntil = Time.time + 0.35f;

            CheckSlotCd(hero, 0, hero.NovaCd, _prevNovaCd);
            CheckSlotCd(hero, 1, hero.VolleyCd, _prevVolleyCd);
            CheckSlotCd(hero, 2, hero.ShieldCd, _prevShieldCd);

            _prevStrikeCd = hero.StrikeCd;
            _prevNovaCd = hero.NovaCd;
            _prevVolleyCd = hero.VolleyCd;
            _prevShieldCd = hero.ShieldCd;
        }

        private void CheckSlotCd(EterniusHeroController hero, int slot, float curCd, float prevCd)
        {
            if (curCd <= prevCd + 0.5f) return;
            string label = hero.GetAbilityLabel(slot);
            if (string.IsNullOrEmpty(label)) label = slot == 0 ? "Nova" : (slot == 1 ? "Volley" : "Shield");

            string kind = "";
            if (hero.ActiveHeroData?.abilities != null && slot < hero.ActiveHeroData.abilities.Count)
                kind = (hero.ActiveHeroData.abilities[slot].kind ?? "").ToLowerInvariant();

            if (kind == "volley" || kind == "chain" || kind == "beam")
            {
                _lastVolleyAbility = label;
                _volleyWindowUntil = Time.time + 2.5f;
            }
            else if (kind != "shield" && kind != "heal" && kind != "haste" && kind != "blink" && kind != "orbit")
            {
                _recentBurstName = label;
                _burstWindowUntil = Time.time + 0.25f;
            }
        }

        private void HandleTargetDamaged(EterniusCombatTarget target, float rawAmount, float finalDmg, bool isCrit, bool isWeakPoint)
        {
            if (finalDmg <= 0f) return;
            PollHeroCooldowns();

            string ability = AttributeAbility(rawAmount);
            if (_byAbility.TryGetValue(ability, out float prev))
                _byAbility[ability] = prev + finalDmg;
            else
                _byAbility[ability] = finalDmg;

            _totalDamage += finalDmg;
            _lastHitTime = Time.time;
            if (_combatSeconds < 0.5f) _combatSeconds = 0.5f;
            _dirty = true;
        }

        private string AttributeAbility(float rawAmount)
        {
            var hero = EterniusHeroController.Instance;
            float dm = hero != null ? Mathf.Max(0.1f, hero.DamageMult) : 1f;

            if (Time.time < _strikeWindowUntil && rawAmount >= 20f * dm)
                return "Lightning Strike";
            if (Time.time < _burstWindowUntil && !string.IsNullOrEmpty(_recentBurstName))
                return _recentBurstName;
            if (Mathf.Abs(rawAmount - 8f * dm) <= 1.2f)
                return "Orbiting Blades";
            if (Time.time < _volleyWindowUntil && !string.IsNullOrEmpty(_lastVolleyAbility) &&
                (Mathf.Abs(rawAmount - 17f * dm) <= 1.5f || Mathf.Abs(rawAmount - 28f * dm) <= 1.5f))
                return _lastVolleyAbility;

            string primary = hero?.ActiveHeroData?.attack?.name;
            return string.IsNullOrEmpty(primary) ? "Primary Attack" : primary;
        }

        private void RefreshUI()
        {
            if (_summaryTxt == null) return;
            float dps = _combatSeconds > 0.01f ? _totalDamage / _combatSeconds : 0f;
            LastTotalDamage = _totalDamage;
            LastDps = dps;
            _summaryTxt.text = $"Total: {Mathf.RoundToInt(_totalDamage):N0}   |   DPS: {dps:F1}";

            _sorted.Clear();
            foreach (var kv in _byAbility) _sorted.Add(kv);
            _sorted.Sort((a, b) => b.Value.CompareTo(a.Value));

            for (int i = 0; i < MaxRows; i++)
            {
                if (i < _sorted.Count && _totalDamage > 0.01f)
                {
                    var kv = _sorted[i];
                    float pct = Mathf.Clamp01(kv.Value / _totalDamage);
                    _rowGos[i].SetActive(true);
                    _rowNames[i].text = Truncate(kv.Key, 17);
                    _rowVals[i].text = $"{Mathf.RoundToInt(kv.Value):N0} ({pct * 100f:F0}%)";
                    _rowFills[i].anchorMax = new Vector2(pct, 1f);
                }
                else
                {
                    _rowGos[i].SetActive(false);
                }
            }
        }

        private static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Length <= max ? s : s.Substring(0, max - 1) + "…";
        }

        private void BuildUI()
        {
            var canvasGo = new GameObject("DamageMeterCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 19;
            var scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<UnityEngine.UI.GraphicRaycaster>();

            // Obsidian & antique-bronze card anchored top-right below minimap
            var panel = new GameObject("MeterPanel");
            panel.transform.SetParent(canvasGo.transform, false);
            _panelRt = panel.AddComponent<RectTransform>();
            _panelRt.anchorMin = new Vector2(1f, 1f);
            _panelRt.anchorMax = new Vector2(1f, 1f);
            _panelRt.pivot = new Vector2(1f, 1f);
            _panelRt.anchoredPosition = new Vector2(-16f, -246f);
            _panelRt.sizeDelta = new Vector2(268f, 196f);
            var pImg = panel.AddComponent<UnityEngine.UI.Image>();
            pImg.color = new Color(0.06f, 0.05f, 0.09f, 0.84f);
            var outline = panel.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = new Color(0.58f, 0.44f, 0.22f, 0.80f);
            outline.effectDistance = new Vector2(1f, -1f);

            // Header bar
            var hdr = MakeRect(panel.transform, "Header", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(0f, 30f), new Color(0.12f, 0.09f, 0.16f, 0.94f));
            var hRt = hdr.GetComponent<RectTransform>();
            hRt.pivot = new Vector2(0.5f, 1f);
            hRt.anchoredPosition = Vector2.zero;

            var title = MakeText(hdr.transform, "Title", "DAMAGE METER", 13, TextAnchor.MiddleLeft, new Color(0.95f, 0.80f, 0.44f), FontStyle.Bold);
            SetAnchor(title.rectTransform, 0.04f, 0f, 0.62f, 1f);

            var resetBtn = MakeSmallBtn(hdr.transform, "ResetBtn", "Reset", 0.63f, 0.85f, ResetMeter);
            resetBtn.name = "ResetBtn";
            var colBtn = MakeSmallBtn(hdr.transform, "CollapseBtn", "–", 0.87f, 0.97f, ToggleCollapsed);
            _collapseLbl = colBtn.transform.Find("Lbl")?.GetComponent<UnityEngine.UI.Text>();

            // Body
            _bodyGo = new GameObject("Body");
            _bodyGo.transform.SetParent(panel.transform, false);
            var bRt = _bodyGo.AddComponent<RectTransform>();
            bRt.anchorMin = Vector2.zero;
            bRt.anchorMax = Vector2.one;
            bRt.offsetMin = new Vector2(8f, 8f);
            bRt.offsetMax = new Vector2(-8f, -34f);

            _summaryTxt = MakeText(_bodyGo.transform, "Summary", "Total: 0   |   DPS: 0.0", 13, TextAnchor.MiddleCenter, new Color(0.95f, 0.92f, 0.86f), FontStyle.Bold);
            SetAnchor(_summaryTxt.rectTransform, 0f, 0.84f, 1f, 1f);

            _rowGos = new GameObject[MaxRows];
            _rowNames = new UnityEngine.UI.Text[MaxRows];
            _rowVals = new UnityEngine.UI.Text[MaxRows];
            _rowFills = new RectTransform[MaxRows];

            for (int i = 0; i < MaxRows; i++)
            {
                float yTop = 0.80f - i * 0.16f;
                float yBot = yTop - 0.145f;

                var row = new GameObject($"Row_{i}");
                row.transform.SetParent(_bodyGo.transform, false);
                var rRt = row.AddComponent<RectTransform>();
                SetAnchor(rRt, 0f, yBot, 1f, yTop);
                var bg = row.AddComponent<UnityEngine.UI.Image>();
                bg.color = new Color(0.10f, 0.08f, 0.14f, 0.90f);
                bg.raycastTarget = false;

                var fill = new GameObject("Fill");
                fill.transform.SetParent(row.transform, false);
                var fRt = fill.AddComponent<RectTransform>();
                fRt.anchorMin = new Vector2(0f, 0f);
                fRt.anchorMax = new Vector2(0f, 1f);
                fRt.offsetMin = Vector2.zero;
                fRt.offsetMax = Vector2.zero;
                var fImg = fill.AddComponent<UnityEngine.UI.Image>();
                fImg.color = Color.Lerp(new Color(0.76f, 0.54f, 0.18f, 0.78f), new Color(0.48f, 0.34f, 0.22f, 0.70f), i / (float)MaxRows);
                fImg.raycastTarget = false;

                var nameTxt = MakeText(row.transform, "Name", "", 11, TextAnchor.MiddleLeft, new Color(0.96f, 0.93f, 0.86f), FontStyle.Normal);
                SetAnchor(nameTxt.rectTransform, 0.03f, 0f, 0.60f, 1f);

                var valTxt = MakeText(row.transform, "Val", "", 11, TextAnchor.MiddleRight, new Color(1f, 0.88f, 0.54f), FontStyle.Bold);
                SetAnchor(valTxt.rectTransform, 0.58f, 0f, 0.97f, 1f);

                _rowGos[i] = row;
                _rowNames[i] = nameTxt;
                _rowVals[i] = valTxt;
                _rowFills[i] = fRt;
                row.SetActive(false);
            }
        }

        private GameObject MakeSmallBtn(Transform parent, string name, string label, float xMin, float xMax, System.Action onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            SetAnchor(rt, xMin, 0.16f, xMax, 0.84f);
            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.color = new Color(0.24f, 0.18f, 0.14f, 0.92f);
            var btn = go.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick?.Invoke());
            var txt = MakeText(go.transform, "Lbl", label, 11, TextAnchor.MiddleCenter, new Color(0.95f, 0.88f, 0.72f), FontStyle.Bold);
            SetAnchor(txt.rectTransform, 0f, 0f, 1f, 1f);
            return go;
        }

        private GameObject MakeRect(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.color = color;
            img.raycastTarget = false;
            return go;
        }

        private UnityEngine.UI.Text MakeText(Transform parent, string name, string content, int size, TextAnchor align, Color color, FontStyle style)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var t = go.AddComponent<UnityEngine.UI.Text>();
            t.font = _font;
            t.fontStyle = style;
            t.text = content;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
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
