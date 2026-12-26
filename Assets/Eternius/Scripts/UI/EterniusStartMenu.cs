using System.Collections;
using System.Collections.Generic;
using System.IO;
using Eternius.Core;
using Eternius.Data;
using Eternius.Gameplay;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Eternius.UI
{
    public class EterniusStartMenu : MonoBehaviour
    {
        private static readonly Color ColNormal = ParseHex("#F3E7CC", new Color(0.95f, 0.91f, 0.80f));
        private static readonly Color ColHover = ParseHex("#FFE48F", new Color(1f, 0.89f, 0.56f));
        private static readonly Color ColPressed = ParseHex("#D6A84E", new Color(0.84f, 0.66f, 0.31f));
        private static readonly Color ColDisabled = ParseHex("#7B748C", new Color(0.48f, 0.45f, 0.55f));
        private static readonly Color ColFade = ParseHex("#0B0816", new Color(0.043f, 0.031f, 0.086f));
        private static readonly Color ColMuted = ParseHex("#C8BFA8", new Color(0.78f, 0.75f, 0.66f));
        private static readonly Color ColGold = ParseHex("#F2C96B", new Color(0.95f, 0.79f, 0.42f));

        private Font _font;
        private UnityEngine.Sprite _bgSprite;
        private UnityEngine.Sprite _logoSprite;
        private UnityEngine.Sprite _btnNormalSprite;
        private UnityEngine.Sprite _btnHoverSprite;
        private UnityEngine.Sprite _panelSprite;

        private RectTransform _logoRt;
        private Vector2 _logoBasePos;
        private UnityEngine.UI.Image _fadeOverlay;
        private Texture2D _scrimTex;
        private UnityEngine.Sprite _scrimSprite;

        private readonly List<UnityEngine.UI.Button> _mainButtons = new List<UnityEngine.UI.Button>();
        private UnityEngine.UI.Button _continueBtn;
        private UnityEngine.UI.Text _continueSub;

        private GameObject _confirmModal;
        private GameObject _heroesModal;
        private bool _pickForNew; // the heroes page is asking who a new game is for
        private GameObject _optionsModal;
        private Transform _heroesContent;
        private Transform _optionsContent;

        private HeroesDatabase _heroesDb;
        private bool _transitioning;
        private bool _hasSave;
        private int _navIndex = 0;

        private void Awake()
        {
            Time.timeScale = 1f;
            EterniusAudio.LoadVolumeSettings();
            _hasSave = EterniusSaveSystem.HasSaveFile();
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            _bgSprite = Resources.Load<UnityEngine.Sprite>("UI/StartMenu/title_bg_1920x1080");
            _logoSprite = Resources.Load<UnityEngine.Sprite>("UI/StartMenu/eternius_logo");
            _btnNormalSprite = Resources.Load<UnityEngine.Sprite>("UI/StartMenu/ui_button_normal");
            _btnHoverSprite = Resources.Load<UnityEngine.Sprite>("UI/StartMenu/ui_button_hover");
            _panelSprite = Resources.Load<UnityEngine.Sprite>("UI/StartMenu/ui_panel_frame");

            LoadHeroesDatabase();
            BuildCanvas();
        }

        private void Start()
        {
            if (_hasSave && _continueBtn != null)
            {
                _navIndex = 1;
                SelectMainButton(_navIndex);
            }
            else if (_mainButtons.Count > 0)
            {
                _navIndex = 0;
                SelectMainButton(_navIndex);
            }

            StartCoroutine(FadeFromBlack(0.45f));
        }

        private void Update()
        {
            if (_logoRt != null)
            {
                float offset = Mathf.Sin(Time.unscaledTime * 1.15f) * 4f;
                _logoRt.anchoredPosition = _logoBasePos + new Vector2(0f, offset);
            }

            if (_transitioning) return;

            bool modalOpen = AnyModalOpen();
            var kb = Keyboard.current;
            var gp = Gamepad.current;

            bool back = (kb != null && kb.escapeKey.wasPressedThisFrame) ||
                        (gp != null && gp.buttonEast.wasPressedThisFrame);

            if (back && modalOpen)
            {
                CloseAllModals();
                return;
            }

            if (modalOpen) return;

            bool down = (kb != null && (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame)) ||
                        (gp != null && gp.dpad.down.wasPressedThisFrame);
            bool up = (kb != null && (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame)) ||
                      (gp != null && gp.dpad.up.wasPressedThisFrame);
            bool confirm = (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) ||
                           (gp != null && gp.buttonSouth.wasPressedThisFrame);

            if (down) MoveSelection(1);
            else if (up) MoveSelection(-1);
            else if (confirm && _navIndex >= 0 && _navIndex < _mainButtons.Count)
            {
                var b = _mainButtons[_navIndex];
                if (b != null && b.interactable) b.onClick.Invoke();
                else EterniusAudio.Instance?.PlayUiDisabled();
            }
        }

        private void MoveSelection(int dir)
        {
            if (_mainButtons.Count == 0) return;
            for (int step = 0; step < _mainButtons.Count; step++)
            {
                _navIndex = (_navIndex + dir + _mainButtons.Count) % _mainButtons.Count;
                if (_mainButtons[_navIndex].interactable)
                {
                    SelectMainButton(_navIndex);
                    EterniusAudio.Instance?.PlayUiHover();
                    break;
                }
            }
        }

        private void SelectMainButton(int idx)
        {
            if (idx < 0 || idx >= _mainButtons.Count) return;
            var btn = _mainButtons[idx];
            if (btn == null || !btn.interactable) return;
            var es = EventSystem.current;
            if (es != null) es.SetSelectedGameObject(btn.gameObject);
        }

        private bool AnyModalOpen()
        {
            return (_confirmModal != null && _confirmModal.activeSelf) ||
                   (_heroesModal != null && _heroesModal.activeSelf) ||
                   (_optionsModal != null && _optionsModal.activeSelf);
        }

        private void CloseAllModals()
        {
            bool wasOpen = AnyModalOpen();
            if (_confirmModal != null) _confirmModal.SetActive(false);
            if (_heroesModal != null) _heroesModal.SetActive(false);
            _pickForNew = false;
            if (_optionsModal != null) _optionsModal.SetActive(false);
            if (wasOpen) EterniusAudio.Instance?.PlayUiModal(false);
            SelectMainButton(_navIndex);
        }

        private void LoadHeroesDatabase()
        {
            try
            {
                string path = Path.Combine(Application.streamingAssetsPath, "Eternius", "Data", "heroes_and_abilities.json");
                if (File.Exists(path))
                    _heroesDb = JsonConvert.DeserializeObject<HeroesDatabase>(File.ReadAllText(path));
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[EterniusStartMenu] Could not read heroes database: {e.Message}");
            }
        }

        private void BuildCanvas()
        {
            var canvasGo = new GameObject("StartMenuCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = Screen.width > Screen.height * 1.78f ? 1f : 0.5f; // on a wide screen, size by the height or Quit falls off the bottom
            canvasGo.AddComponent<UnityEngine.UI.GraphicRaycaster>();

            // Background (full bleed, Envelope Parent)
            var bgGo = new GameObject("Background");
            bgGo.transform.SetParent(canvasGo.transform, false);
            var bgRt = bgGo.AddComponent<RectTransform>();
            StretchFull(bgRt);
            var bgImg = bgGo.AddComponent<UnityEngine.UI.Image>();
            bgImg.sprite = _bgSprite;
            bgImg.color = _bgSprite != null ? Color.white : ColFade;
            bgImg.raycastTarget = false;
            var arf = bgGo.AddComponent<UnityEngine.UI.AspectRatioFitter>();
            arf.aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.EnvelopeParent;
            arf.aspectRatio = 16f / 9f;

            // Smooth left-side gradient scrim for crisp typography contrast (no hard vertical edge)
            var scrimGo = new GameObject("LeftScrim");
            scrimGo.transform.SetParent(canvasGo.transform, false);
            var sRt = scrimGo.AddComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 0f);
            sRt.anchorMax = new Vector2(0.54f, 1f);
            sRt.offsetMin = Vector2.zero;
            sRt.offsetMax = Vector2.zero;
            var scrimImg = scrimGo.AddComponent<UnityEngine.UI.Image>();
            _scrimTex = new Texture2D(64, 2, TextureFormat.RGBA32, false);
            _scrimTex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[64 * 2];
            for (int x = 0; x < 64; x++)
            {
                float u = x / 63f;
                float a = Mathf.Pow(1f - u, 1.8f) * 0.56f;
                var c = new Color32(8, 6, 18, (byte)Mathf.RoundToInt(a * 255f));
                px[x] = c;
                px[64 + x] = c;
            }
            _scrimTex.SetPixels32(px);
            _scrimTex.Apply(false);
            _scrimSprite = UnityEngine.Sprite.Create(_scrimTex, new Rect(0f, 0f, 64f, 2f), new Vector2(0.5f, 0.5f));
            scrimImg.sprite = _scrimSprite;
            scrimImg.color = Color.white;
            scrimImg.raycastTarget = false;

            // Logo (x: 96, y: -100, size: 700 x 300, top-left anchored)
            var logoGo = new GameObject("Logo");
            logoGo.transform.SetParent(canvasGo.transform, false);
            _logoRt = logoGo.AddComponent<RectTransform>();
            _logoRt.anchorMin = new Vector2(0f, 1f);
            _logoRt.anchorMax = new Vector2(0f, 1f);
            _logoRt.pivot = new Vector2(0f, 1f);
            _logoBasePos = new Vector2(96f, -100f);
            _logoRt.anchoredPosition = _logoBasePos;
            _logoRt.sizeDelta = new Vector2(700f, 300f);
            var logoImg = logoGo.AddComponent<UnityEngine.UI.Image>();
            logoImg.sprite = _logoSprite;
            logoImg.preserveAspect = true;
            logoImg.raycastTarget = false;
            logoImg.enabled = _logoSprite != null;

            // Menu stack (x: 136, y: -435, 5 buttons 390x84, spacing 16)
            var stackGo = new GameObject("MenuStack");
            stackGo.transform.SetParent(canvasGo.transform, false);
            var stackRt = stackGo.AddComponent<RectTransform>();
            stackRt.anchorMin = new Vector2(0f, 1f);
            stackRt.anchorMax = new Vector2(0f, 1f);
            stackRt.pivot = new Vector2(0f, 1f);
            stackRt.anchoredPosition = new Vector2(136f, -435f);
            stackRt.sizeDelta = new Vector2(390f, 500f);
            var vlg = stackGo.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vlg.spacing = 16f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = false;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = false;
            vlg.childForceExpandHeight = false;

            var newBtn = CreateMenuButton(stackGo.transform, "NewGameButton", "New Game", 0, OnNewGameClicked, true);
            _continueBtn = CreateMenuButton(stackGo.transform, "ContinueButton", "Continue", 1, OnContinueClicked, _hasSave);
            if (_continueBtn != null)
            {
                _continueSub = CreateText(_continueBtn.transform, "Subtitle", BuildContinueSubtitle(), 14, TextAnchor.LowerCenter, _hasSave ? ColMuted : ColDisabled);
                var subRt = _continueSub.rectTransform;
                subRt.anchorMin = new Vector2(0.14f, 0.22f);
                subRt.anchorMax = new Vector2(0.86f, 0.48f);
                subRt.offsetMin = Vector2.zero;
                subRt.offsetMax = Vector2.zero;
                var mainLbl = _continueBtn.transform.Find("Label")?.GetComponent<UnityEngine.UI.Text>();
                if (mainLbl != null && _hasSave)
                {
                    mainLbl.rectTransform.anchorMin = new Vector2(0f, 0.4f);
                    mainLbl.rectTransform.anchorMax = new Vector2(1f, 0.94f);
                    mainLbl.rectTransform.offsetMin = Vector2.zero;
                    mainLbl.rectTransform.offsetMax = Vector2.zero;
                }
            }
            var heroesBtn = CreateMenuButton(stackGo.transform, "HeroesButton", "Heroes", 2, OnHeroesClicked, true);
            var optionsBtn = CreateMenuButton(stackGo.transform, "OptionsButton", "Options", 3, OnOptionsClicked, true);
            var quitBtn = CreateMenuButton(stackGo.transform, "QuitButton", "Quit", 4, OnQuitClicked, true);

            _mainButtons.Clear();
            _mainButtons.Add(newBtn);
            _mainButtons.Add(_continueBtn);
            _mainButtons.Add(heroesBtn);
            _mainButtons.Add(optionsBtn);
            _mainButtons.Add(quitBtn);

            // Footer hint
            var footer = CreateText(canvasGo.transform, "FooterHint",
                "v0.1  •  ↑/↓ Navigate  •  Enter Confirm  •  Esc Back",
                18, TextAnchor.LowerLeft, new Color(ColNormal.r, ColNormal.g, ColNormal.b, 0.72f));
            var fRt = footer.rectTransform;
            fRt.anchorMin = new Vector2(0f, 0f);
            fRt.anchorMax = new Vector2(0.6f, 0f);
            fRt.pivot = new Vector2(0f, 0f);
            fRt.anchoredPosition = new Vector2(48f, 28f);
            fRt.sizeDelta = new Vector2(900f, 40f);
            AddShadow(footer);

            // Modals
            BuildConfirmModal(canvasGo.transform);
            BuildHeroesModal(canvasGo.transform);
            BuildOptionsModal(canvasGo.transform);

            // Fullscreen fade overlay
            var fadeGo = new GameObject("FadeOverlay");
            fadeGo.transform.SetParent(canvasGo.transform, false);
            var fadeRt = fadeGo.AddComponent<RectTransform>();
            StretchFull(fadeRt);
            _fadeOverlay = fadeGo.AddComponent<UnityEngine.UI.Image>();
            _fadeOverlay.color = new Color(ColFade.r, ColFade.g, ColFade.b, 1f);
            _fadeOverlay.raycastTarget = false;
        }

        private string BuildContinueSubtitle()
        {
            if (!_hasSave) return "No saved journey";
            var s = EterniusSaveSystem.Current;
            string heroName = s.selectedHeroId;
            if (_heroesDb?.heroes != null)
            {
                foreach (var h in _heroesDb.heroes)
                    if (h.id == s.selectedHeroId) { heroName = h.displayName; break; }
            }
            if (string.IsNullOrEmpty(heroName)) heroName = "Lilieth";
            int cleared = s.clearedGateIds != null ? s.clearedGateIds.Count : 0;
            return $"{heroName} • Lv {s.level} • {cleared}/15 Gates";
        }

        private UnityEngine.UI.Button CreateMenuButton(Transform parent, string name, string label, int index, System.Action onClick, bool interactable)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(390f, 84f);

            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.sprite = _btnNormalSprite;
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 2.0f;
            img.color = interactable ? Color.white : new Color(1f, 1f, 1f, 0.45f);
            img.raycastTarget = true;

            var btn = go.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            btn.interactable = interactable;
            if (_btnHoverSprite != null)
            {
                btn.transition = UnityEngine.UI.Selectable.Transition.SpriteSwap;
                btn.spriteState = new UnityEngine.UI.SpriteState
                {
                    highlightedSprite = _btnHoverSprite,
                    selectedSprite = _btnHoverSprite,
                    pressedSprite = _btnHoverSprite,
                    disabledSprite = _btnNormalSprite,
                };
            }

            var lbl = CreateText(go.transform, "Label", label, 28, TextAnchor.MiddleCenter, interactable ? ColNormal : ColDisabled);
            lbl.fontStyle = FontStyle.Bold;
            StretchFull(lbl.rectTransform);
            AddShadow(lbl);

            var hook = go.AddComponent<StartMenuButtonHook>();
            hook.Init(this, btn, lbl, index, interactable);

            btn.onClick.AddListener(() =>
            {
                if (!btn.interactable)
                {
                    EterniusAudio.Instance?.PlayUiDisabled();
                    return;
                }
                onClick?.Invoke();
            });
            return btn;
        }

        private UnityEngine.UI.Button CreateModalButton(Transform parent, string name, string label, Vector2 anchoredPos, Vector2 size, System.Action onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.sprite = _btnNormalSprite;
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 2.2f;
            img.color = Color.white;

            var btn = go.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            if (_btnHoverSprite != null)
            {
                btn.transition = UnityEngine.UI.Selectable.Transition.SpriteSwap;
                btn.spriteState = new UnityEngine.UI.SpriteState
                {
                    highlightedSprite = _btnHoverSprite,
                    selectedSprite = _btnHoverSprite,
                    pressedSprite = _btnHoverSprite,
                    disabledSprite = _btnNormalSprite,
                };
            }

            var lbl = CreateText(go.transform, "Label", label, 22, TextAnchor.MiddleCenter, ColNormal);
            lbl.fontStyle = FontStyle.Bold;
            StretchFull(lbl.rectTransform);
            AddShadow(lbl);

            var hook = go.AddComponent<StartMenuButtonHook>();
            hook.Init(this, btn, lbl, -1, true);

            btn.onClick.AddListener(() => onClick?.Invoke());
            return btn;
        }

        private GameObject CreateModalShell(Transform canvasRoot, string name, Vector2 size, string title)
        {
            var backdrop = new GameObject(name);
            backdrop.transform.SetParent(canvasRoot, false);
            var bRt = backdrop.AddComponent<RectTransform>();
            StretchFull(bRt);
            var bImg = backdrop.AddComponent<UnityEngine.UI.Image>();
            bImg.color = new Color(0.03f, 0.02f, 0.07f, 0.72f);

            var panel = new GameObject("Panel");
            panel.transform.SetParent(backdrop.transform, false);
            var pRt = panel.AddComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0.5f, 0.5f);
            pRt.anchorMax = new Vector2(0.5f, 0.5f);
            pRt.pivot = new Vector2(0.5f, 0.5f);
            pRt.sizeDelta = size;
            var pImg = panel.AddComponent<UnityEngine.UI.Image>();
            pImg.sprite = _panelSprite;
            pImg.type = UnityEngine.UI.Image.Type.Sliced;
            pImg.color = _panelSprite != null ? Color.white : new Color(0.11f, 0.08f, 0.19f, 0.96f);

            var titleTxt = CreateText(panel.transform, "Title", title, 34, TextAnchor.MiddleCenter, ColGold);
            titleTxt.fontStyle = FontStyle.Bold;
            var tRt = titleTxt.rectTransform;
            tRt.anchorMin = new Vector2(0.08f, 1f);
            tRt.anchorMax = new Vector2(0.92f, 1f);
            tRt.pivot = new Vector2(0.5f, 1f);
            tRt.anchoredPosition = new Vector2(0f, -42f);
            tRt.sizeDelta = new Vector2(0f, 56f);
            AddShadow(titleTxt);

            backdrop.SetActive(false);
            return backdrop;
        }

        private void BuildConfirmModal(Transform canvasRoot)
        {
            _confirmModal = CreateModalShell(canvasRoot, "ConfirmNewGameModal", new Vector2(640f, 340f), "New Journey");
            var panel = _confirmModal.transform.Find("Panel");
            var body = CreateText(panel, "Body",
                "Begin a new journey?\nExisting progress will be overwritten.",
                23, TextAnchor.MiddleCenter, ColNormal);
            var bRt = body.rectTransform;
            bRt.anchorMin = new Vector2(0.1f, 0.36f);
            bRt.anchorMax = new Vector2(0.9f, 0.72f);
            bRt.offsetMin = Vector2.zero;
            bRt.offsetMax = Vector2.zero;
            AddShadow(body);

            CreateModalButton(panel, "ConfirmBtn", "Begin", new Vector2(-125f, -92f), new Vector2(210f, 64f), () =>
            {
                EterniusAudio.Instance?.PlayUiConfirm();
                StartFreshGame();
            });
            CreateModalButton(panel, "CancelBtn", "Cancel", new Vector2(125f, -92f), new Vector2(210f, 64f), () =>
            {
                EterniusAudio.Instance?.PlayUiBack();
                CloseAllModals();
            });
        }

        private void BuildHeroesModal(Transform canvasRoot)
        {
            _heroesModal = CreateModalShell(canvasRoot, "HeroesModal", new Vector2(1120f, 720f), "Heroes and Powers");
            var panel = _heroesModal.transform.Find("Panel");

            var scrollGo = new GameObject("ScrollView");
            scrollGo.transform.SetParent(panel, false);
            var sRt = scrollGo.AddComponent<RectTransform>();
            sRt.anchorMin = Vector2.zero;
            sRt.anchorMax = Vector2.one;
            sRt.offsetMin = new Vector2(78f, 128f);
            sRt.offsetMax = new Vector2(-78f, -116f);
            var sImg = scrollGo.AddComponent<UnityEngine.UI.Image>();
            sImg.color = new Color(0.05f, 0.04f, 0.10f, 0.52f);
            scrollGo.AddComponent<UnityEngine.UI.Mask>().showMaskGraphic = true;
            var sr = scrollGo.AddComponent<UnityEngine.UI.ScrollRect>();
            sr.horizontal = false;
            sr.scrollSensitivity = 36f;

            var contentGo = new GameObject("Content");
            contentGo.transform.SetParent(scrollGo.transform, false);
            var cRt = contentGo.AddComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(0.5f, 1f);
            cRt.anchoredPosition = Vector2.zero;
            cRt.sizeDelta = new Vector2(0f, 400f);
            var vlg = contentGo.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vlg.padding = new RectOffset(14, 14, 14, 14);
            vlg.spacing = 10f;
            vlg.childControlWidth = true;
            vlg.childForceExpandWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandHeight = false;
            var csf = contentGo.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            csf.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

            sr.viewport = sRt;
            sr.content = cRt;
            _heroesContent = contentGo.transform;

            CreateModalButton(panel, "CloseHeroesBtn", "Close", new Vector2(0f, -296f), new Vector2(220f, 62f), () =>
            {
                EterniusAudio.Instance?.PlayUiBack();
                CloseAllModals();
            });
        }

        private void RebuildHeroesList()
        {
            if (_heroesContent == null) return;
            for (int i = _heroesContent.childCount - 1; i >= 0; i--)
                Destroy(_heroesContent.GetChild(i).gameObject);

            if (_heroesDb?.heroes == null || _heroesDb.heroes.Count == 0)
            {
                var empty = CreateText(_heroesContent, "Empty", "Heroes list unavailable.", 22, TextAnchor.MiddleCenter, ColMuted);
                var le = empty.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
                le.preferredHeight = 60f;
                return;
            }

            string selectedId = EterniusSaveSystem.Current.selectedHeroId;
            string power = EterniusSaveSystem.Current.chosenPower;
            var order = new System.Collections.Generic.List<Eternius.Data.HeroData>(_heroesDb.heroes.FindAll(x => x.isClass));
            int classes = order.Count;
            if (!_pickForNew) order.AddRange(_heroesDb.heroes.FindAll(x => !x.isClass));
            for (int n = 0; n < order.Count; n++)
            {
                var h = order[n];
                string heroId = h.id;
                bool earned = h.isClass || Eternius.Gameplay.EterniusClasses.Earned(heroId, _heroesDb);
                bool isSelected = !_pickForNew && (heroId == selectedId || (!h.isClass && earned && heroId == power));
                if (n == 0 || n == classes)
                {
                    var head = CreateText(_heroesContent, "Head", n == 0 ? "Choose your class" : "Powers to earn: press T in a level to become the one you choose", 22, TextAnchor.MiddleLeft, ColHover);
                    head.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredHeight = 44f;
                    head.rectTransform.sizeDelta = new Vector2(0f, 44f);
                }

                var row = new GameObject($"Hero_{heroId}");
                row.transform.SetParent(_heroesContent, false);
                var rRt = row.AddComponent<RectTransform>();
                rRt.sizeDelta = new Vector2(0f, 84f);
                var le = row.AddComponent<UnityEngine.UI.LayoutElement>();
                le.minHeight = 84f;
                le.preferredHeight = 84f;
                var rImg = row.AddComponent<UnityEngine.UI.Image>();
                rImg.color = isSelected ? new Color(0.28f, 0.21f, 0.11f, 0.85f) : new Color(0.11f, 0.09f, 0.18f, 0.72f);

                float left = EterniusPortraits.Add(row.transform, heroId, 78f, 0.03f);

                string titleStr = h.isClass ? $"{h.displayName}   ({h.role}, {h.weapon})" : h.displayName;
                if (isSelected) titleStr += h.isClass || heroId == selectedId ? "   [YOU]" : "   [YOUR POWER]";
                var nameTxt = CreateText(row.transform, "Name", titleStr, 22, TextAnchor.MiddleLeft, isSelected ? ColHover : ColNormal);
                nameTxt.fontStyle = FontStyle.Bold;
                SetAnchor(nameTxt.rectTransform, left, 0.48f, 0.74f, 0.96f);

                string ab = "";
                if (h.abilities != null && h.abilities.Count >= 3)
                    ab = $"Q: {h.abilities[0].name}   |   E: {h.abilities[1].name}   |   R: {h.abilities[2].name}";
                var subTxt = CreateText(row.transform, "Summary", earned ? $"{h.powerSummary}\n{ab}" : Eternius.Gameplay.EterniusClasses.HowTo(h), 14, TextAnchor.MiddleLeft, ColMuted);
                SetAnchor(subTxt.rectTransform, left, 0.06f, 0.74f, 0.52f);

                foreach (var figure in h.isClass ? new[] { "male", "female" } : new[] { "" })
                {
                string body = figure;
                bool chosen = isSelected && (!h.isClass || EterniusSaveSystem.Current.figure == body);
                var selGo = new GameObject("SelectBtn");
                selGo.transform.SetParent(row.transform, false);
                var selRt = selGo.AddComponent<RectTransform>();
                SetAnchor(selRt, body == "female" ? 0.865f : h.isClass ? 0.735f : 0.77f, 0.1f, body == "male" ? 0.86f : 0.99f, 0.9f);
                var selImg = selGo.AddComponent<UnityEngine.UI.Image>();
                selImg.sprite = _btnNormalSprite;
                selImg.type = UnityEngine.UI.Image.Type.Sliced;
                selImg.pixelsPerUnitMultiplier = 2.6f; // a thinner frame, so the word fits inside
                selImg.color = chosen ? new Color(0.95f, 0.85f, 0.55f, 1f) : Color.white;
                var selBtn = selGo.AddComponent<UnityEngine.UI.Button>();
                selBtn.targetGraphic = selImg;
                var selLbl = CreateText(selGo.transform, "Lbl", h.isClass ? (body == "male" ? "Man" : "Woman") : !earned ? "Locked" : isSelected ? "Selected" : "Set power", 16, TextAnchor.MiddleCenter, chosen ? ColHover : ColNormal);
                StretchFull(selLbl.rectTransform);
                AddShadow(selLbl);
                selBtn.interactable = earned;
                selBtn.onClick.AddListener(() =>
                {
                    if (_pickForNew)
                    {
                        EterniusAudio.Instance?.PlayUiConfirm();
                        EterniusSaveSystem.ResetSave();
                        EterniusSessionConfig.ApplyFromSave();
                        Eternius.Gameplay.EterniusClasses.SetFigure(body);
                        EterniusSessionConfig.SelectHero(heroId);
                        LaunchTargetScene();
                        return;
                    }
                    if (h.isClass) { Eternius.Gameplay.EterniusClasses.SetFigure(body); EterniusSessionConfig.SelectHero(heroId); }
                    else { EterniusSaveSystem.Current.chosenPower = heroId; EterniusSaveSystem.Save(); }
                    EterniusAudio.Instance?.PlayUiPageFlip();
                    if (_continueSub != null) _continueSub.text = BuildContinueSubtitle();
                    RebuildHeroesList();
                });
                }
            }
        }

        private void BuildOptionsModal(Transform canvasRoot)
        {
            _optionsModal = CreateModalShell(canvasRoot, "OptionsModal", new Vector2(980f, 690f), "Settings");
            var panel = _optionsModal.transform.Find("Panel");

            var scrollGo = new GameObject("ScrollView");
            scrollGo.transform.SetParent(panel, false);
            var sRt = scrollGo.AddComponent<RectTransform>();
            sRt.anchorMin = Vector2.zero;
            sRt.anchorMax = Vector2.one;
            sRt.offsetMin = new Vector2(72f, 142f);
            sRt.offsetMax = new Vector2(-72f, -112f);
            var sImg = scrollGo.AddComponent<UnityEngine.UI.Image>();
            sImg.color = new Color(0.05f, 0.04f, 0.10f, 0.56f);
            scrollGo.AddComponent<UnityEngine.UI.Mask>().showMaskGraphic = true;
            var sr = scrollGo.AddComponent<UnityEngine.UI.ScrollRect>();
            sr.horizontal = false;
            sr.scrollSensitivity = 36f;

            var contentGo = new GameObject("Content");
            contentGo.transform.SetParent(scrollGo.transform, false);
            var cRt = contentGo.AddComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(0.5f, 1f);
            cRt.anchoredPosition = Vector2.zero;
            cRt.sizeDelta = new Vector2(0f, 700f);
            var vlg = contentGo.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vlg.padding = new RectOffset(14, 14, 12, 12);
            vlg.spacing = 8f;
            vlg.childControlWidth = true;
            vlg.childForceExpandWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandHeight = false;
            var csf = contentGo.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            csf.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

            sr.viewport = sRt;
            sr.content = cRt;
            _optionsContent = contentGo.transform;

            var ctrlTxt = CreateText(panel, "ControlsText",
                "WASD / Right-Click: Move  •  LMB / Q / E / R / F / T: Skills  •  M: Map  •  B: World  •  Esc: Pause",
                14, TextAnchor.MiddleCenter, ColMuted);
            var ctRt = ctrlTxt.rectTransform;
            ctRt.anchorMin = new Vector2(0.08f, 0.11f);
            ctRt.anchorMax = new Vector2(0.92f, 0.17f);
            ctRt.offsetMin = Vector2.zero;
            ctRt.offsetMax = Vector2.zero;

            CreateModalButton(panel, "CloseOptionsBtn", "Close", new Vector2(0f, -278f), new Vector2(236f, 64f), () =>
            {
                EterniusAudio.Instance?.PlayUiBack();
                CloseAllModals();
            });
        }

        private void RebuildOptionsList()
        {
            if (_optionsContent == null) return;
            for (int i = _optionsContent.childCount - 1; i >= 0; i--)
                Destroy(_optionsContent.GetChild(i).gameObject);

            EterniusSettings.Load();
            EterniusAudio.LoadVolumeSettings();

            Color colActive = new Color(0.84f, 0.62f, 0.18f, 0.96f);
            Color colIdle = new Color(0.18f, 0.14f, 0.27f, 0.92f);
            Color colOn = new Color(0.20f, 0.50f, 0.36f, 0.95f);
            Color colOff = new Color(0.38f, 0.18f, 0.24f, 0.95f);

            // SOUND
            var sHdr = MakeOptionRow(36f, new Color(0.20f, 0.15f, 0.28f, 0.85f));
            var sTitle = CreateText(sHdr.transform, "H", "SOUND", 18, TextAnchor.MiddleLeft, ColGold);
            sTitle.fontStyle = FontStyle.Bold;
            SetAnchor(sTitle.rectTransform, 0.03f, 0f, 0.6f, 1f);
            bool muted = EterniusAudio.Muted;
            MakeOptionButton(sHdr.transform, muted ? "MUTED" : "SOUND ON", 0.74f, 0.97f, muted ? colOff : colOn, () =>
            {
                EterniusAudio.Instance?.SetMuted(!EterniusAudio.Muted);
                RebuildOptionsList();
            });

            CreateOptionSliderRow("Master Volume", EterniusAudio.MasterVolume, v =>
                EterniusAudio.Instance?.ApplyVolumeSettings(v, EterniusAudio.MusicVolume, EterniusAudio.SfxVolume));
            CreateOptionSliderRow("Music Volume", EterniusAudio.MusicVolume, v =>
                EterniusAudio.Instance?.ApplyVolumeSettings(EterniusAudio.MasterVolume, v, EterniusAudio.SfxVolume));
            CreateOptionSliderRow("SFX Volume", EterniusAudio.SfxVolume, v =>
                EterniusAudio.Instance?.ApplyVolumeSettings(EterniusAudio.MasterVolume, EterniusAudio.MusicVolume, v));

            // GRAPHICS
            var gHdr = MakeOptionRow(36f, new Color(0.20f, 0.15f, 0.28f, 0.85f));
            var gTitle = CreateText(gHdr.transform, "H", "GRAPHICS (Lower = cooler on laptops)", 18, TextAnchor.MiddleLeft, ColGold);
            gTitle.fontStyle = FontStyle.Bold;
            SetAnchor(gTitle.rectTransform, 0.03f, 0f, 0.97f, 1f);

            var presetRow = MakeOptionRow(46f, new Color(0.11f, 0.09f, 0.18f, 0.78f));
            var pLbl = CreateText(presetRow.transform, "L", "Quality Preset", 17, TextAnchor.MiddleLeft, ColNormal);
            SetAnchor(pLbl.rectTransform, 0.03f, 0f, 0.30f, 1f);
            string[] pNames = { "Low (Laptop)", "Medium", "High" };
            for (int i = 0; i < 3; i++)
            {
                var p = (GraphicsPreset)i;
                bool active = EterniusSettings.Preset == p;
                MakeOptionButton(presetRow.transform, pNames[i], 0.32f + i * 0.22f, 0.52f + i * 0.22f, active ? colActive : colIdle, () =>
                {
                    EterniusSettings.ApplyPreset(p);
                    EterniusAudio.Instance?.PlayUiToggle(true);
                    RebuildOptionsList();
                });
            }

            var rsRow = MakeOptionRow(46f, new Color(0.11f, 0.09f, 0.18f, 0.78f));
            var rsLbl = CreateText(rsRow.transform, "L", "Render Scale", 17, TextAnchor.MiddleLeft, ColNormal);
            SetAnchor(rsLbl.rectTransform, 0.03f, 0f, 0.30f, 1f);
            float[] scales = { 0.65f, 0.75f, 0.85f, 1.0f };
            for (int i = 0; i < scales.Length; i++)
            {
                float sc = scales[i];
                bool active = Mathf.Abs(EterniusSettings.RenderScale - sc) < 0.04f;
                MakeOptionButton(rsRow.transform, $"{Mathf.RoundToInt(sc * 100f)}%", 0.32f + i * 0.165f, 0.465f + i * 0.165f, active ? colActive : colIdle, () =>
                {
                    EterniusSettings.SetRenderScale(sc);
                    EterniusAudio.Instance?.PlayUiClick();
                    RebuildOptionsList();
                });
            }

            var shRow = MakeOptionRow(46f, new Color(0.11f, 0.09f, 0.18f, 0.78f));
            var shLbl = CreateText(shRow.transform, "L", "Shadows", 17, TextAnchor.MiddleLeft, ColNormal);
            SetAnchor(shLbl.rectTransform, 0.03f, 0f, 0.30f, 1f);
            string[] shNames = { "Off", "Low", "Med", "High" };
            for (int i = 0; i < 4; i++)
            {
                var st = (ShadowTier)i;
                bool active = EterniusSettings.Shadows == st;
                MakeOptionButton(shRow.transform, shNames[i], 0.32f + i * 0.165f, 0.465f + i * 0.165f, active ? colActive : colIdle, () =>
                {
                    EterniusSettings.SetShadows(st);
                    EterniusAudio.Instance?.PlayUiClick();
                    RebuildOptionsList();
                });
            }

            var fxRow = MakeOptionRow(46f, new Color(0.11f, 0.09f, 0.18f, 0.78f));
            var fxLbl = CreateText(fxRow.transform, "L", "Effects", 17, TextAnchor.MiddleLeft, ColNormal);
            SetAnchor(fxLbl.rectTransform, 0.03f, 0f, 0.30f, 1f);
            bool pp = EterniusSettings.PostProcessing;
            MakeOptionButton(fxRow.transform, pp ? "Post-FX: ON" : "Post-FX: OFF", 0.32f, 0.63f, pp ? colOn : colOff, () =>
            {
                EterniusSettings.SetPostProcessing(!EterniusSettings.PostProcessing);
                EterniusAudio.Instance?.PlayUiToggle(EterniusSettings.PostProcessing);
                RebuildOptionsList();
            });
            bool wf = EterniusSettings.WeatherEffects;
            MakeOptionButton(fxRow.transform, wf ? "Weather & Mist: ON" : "Weather & Mist: OFF", 0.65f, 0.97f, wf ? colOn : colOff, () =>
            {
                EterniusSettings.SetWeatherEffects(!EterniusSettings.WeatherEffects);
                EterniusAudio.Instance?.PlayUiToggle(EterniusSettings.WeatherEffects);
                RebuildOptionsList();
            });

            var vdRow = MakeOptionRow(46f, new Color(0.11f, 0.09f, 0.18f, 0.78f));
            var vdLbl = CreateText(vdRow.transform, "L", "View Distance", 17, TextAnchor.MiddleLeft, ColNormal);
            SetAnchor(vdLbl.rectTransform, 0.03f, 0f, 0.30f, 1f);
            string[] vdNames = { "Short", "Medium", "Far" };
            for (int i = 0; i < 3; i++)
            {
                var vt = (ViewDistanceTier)i;
                bool active = EterniusSettings.ViewDistance == vt;
                MakeOptionButton(vdRow.transform, vdNames[i], 0.32f + i * 0.22f, 0.52f + i * 0.22f, active ? colActive : colIdle, () =>
                {
                    EterniusSettings.SetViewDistance(vt);
                    EterniusAudio.Instance?.PlayUiClick();
                    RebuildOptionsList();
                });
            }

            var fpsRow = MakeOptionRow(46f, new Color(0.11f, 0.09f, 0.18f, 0.78f));
            var fpsLbl = CreateText(fpsRow.transform, "L", "FPS Cap (Heat)", 17, TextAnchor.MiddleLeft, ColNormal);
            SetAnchor(fpsLbl.rectTransform, 0.03f, 0f, 0.30f, 1f);
            int[] fpsVals = { 30, 45, 60, 0 };
            string[] fpsLbls = { "30", "45", "60", "Max" };
            for (int i = 0; i < fpsVals.Length; i++)
            {
                int target = fpsVals[i];
                bool active = EterniusSettings.TargetFps == target;
                MakeOptionButton(fpsRow.transform, fpsLbls[i], 0.32f + i * 0.165f, 0.465f + i * 0.165f, active ? colActive : colIdle, () =>
                {
                    EterniusSettings.SetTargetFps(target);
                    EterniusAudio.Instance?.PlayUiClick();
                    RebuildOptionsList();
                });
            }

            // DISPLAY
            var dHdr = MakeOptionRow(36f, new Color(0.20f, 0.15f, 0.28f, 0.85f));
            var dTitle = CreateText(dHdr.transform, "H", "DISPLAY", 18, TextAnchor.MiddleLeft, ColGold);
            dTitle.fontStyle = FontStyle.Bold;
            SetAnchor(dTitle.rectTransform, 0.03f, 0f, 0.97f, 1f);

            var dispRow = MakeOptionRow(46f, new Color(0.11f, 0.09f, 0.18f, 0.78f));
            bool fs = Screen.fullScreen;
            MakeOptionButton(dispRow.transform, fs ? "Fullscreen: ON" : "Fullscreen: OFF", 0.03f, 0.36f, fs ? colOn : colIdle, () =>
            {
                EterniusSettings.ApplyDisplay(!Screen.fullScreen, EterniusSettings.ResolutionIndex);
                EterniusAudio.Instance?.PlayUiToggle(!fs);
                RebuildOptionsList();
            });
            string resLbl = EterniusSettings.ResolutionLabels[Mathf.Clamp(EterniusSettings.ResolutionIndex, 0, EterniusSettings.ResolutionLabels.Length - 1)];
            MakeOptionButton(dispRow.transform, $"Resolution: {resLbl}", 0.39f, 0.72f, colIdle, () =>
            {
                EterniusSettings.CycleResolution();
                EterniusAudio.Instance?.PlayUiClick();
                RebuildOptionsList();
            });
            MakeOptionButton(dispRow.transform, "Reset", 0.75f, 0.97f, new Color(0.45f, 0.24f, 0.24f, 0.95f), () =>
            {
                EterniusSettings.ResetToDefaults();
                EterniusAudio.Instance?.PlayUiBack();
                RebuildOptionsList();
            });
        }

        private GameObject MakeOptionRow(float height, Color color)
        {
            var go = new GameObject("OptionRow");
            go.transform.SetParent(_optionsContent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(0f, height);
            var le = go.AddComponent<UnityEngine.UI.LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;
            go.AddComponent<UnityEngine.UI.Image>().color = color;
            return go;
        }

        private void MakeOptionButton(Transform parent, string label, float xMin, float xMax, Color color, System.Action onClick)
        {
            var go = new GameObject(label);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            SetAnchor(rt, xMin, 0.14f, xMax, 0.86f);
            go.AddComponent<UnityEngine.UI.Image>().color = color;
            var btn = go.AddComponent<UnityEngine.UI.Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            var txt = CreateText(go.transform, "Lbl", label, 15, TextAnchor.MiddleCenter, ColNormal);
            SetAnchor(txt.rectTransform, 0f, 0f, 1f, 1f);
            AddShadow(txt);
        }

        private void CreateOptionSliderRow(string label, float initialValue, System.Action<float> onChanged)
        {
            var row = MakeOptionRow(44f, new Color(0.11f, 0.09f, 0.18f, 0.78f));
            var lbl = CreateText(row.transform, "Label", label, 17, TextAnchor.MiddleLeft, ColNormal);
            SetAnchor(lbl.rectTransform, 0.03f, 0f, 0.30f, 1f);

            var sliderGo = new GameObject("Slider");
            sliderGo.transform.SetParent(row.transform, false);
            var slRt = sliderGo.AddComponent<RectTransform>();
            SetAnchor(slRt, 0.32f, 0.25f, 0.86f, 0.75f);

            var bg = new GameObject("Background");
            bg.transform.SetParent(sliderGo.transform, false);
            StretchFull(bg.AddComponent<RectTransform>());
            bg.AddComponent<UnityEngine.UI.Image>().color = new Color(0.06f, 0.05f, 0.12f, 0.95f);

            var fillArea = new GameObject("Fill Area");
            fillArea.transform.SetParent(sliderGo.transform, false);
            var faRt = fillArea.AddComponent<RectTransform>();
            StretchFull(faRt);
            faRt.offsetMin = new Vector2(2f, 2f);
            faRt.offsetMax = new Vector2(-2f, -2f);

            var fill = new GameObject("Fill");
            fill.transform.SetParent(fillArea.transform, false);
            StretchFull(fill.AddComponent<RectTransform>());
            fill.AddComponent<UnityEngine.UI.Image>().color = ColGold;

            var handleArea = new GameObject("Handle Slide Area");
            handleArea.transform.SetParent(sliderGo.transform, false);
            StretchFull(handleArea.AddComponent<RectTransform>());

            var handle = new GameObject("Handle");
            handle.transform.SetParent(handleArea.transform, false);
            var hRt = handle.AddComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(18f, 28f);
            var hImg = handle.AddComponent<UnityEngine.UI.Image>();
            hImg.color = ColHover;

            var valTxt = CreateText(row.transform, "Value", $"{Mathf.RoundToInt(initialValue * 100f)}%", 16, TextAnchor.MiddleRight, ColGold);
            SetAnchor(valTxt.rectTransform, 0.88f, 0f, 0.97f, 1f);

            var slider = sliderGo.AddComponent<UnityEngine.UI.Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.handleRect = hRt;
            slider.targetGraphic = hImg;
            slider.value = Mathf.Clamp01(initialValue);
            slider.onValueChanged.AddListener(v =>
            {
                valTxt.text = $"{Mathf.RoundToInt(v * 100f)}%";
                onChanged?.Invoke(v);
            });
        }

        private void OnNewGameClicked()
        {
            if (_hasSave)
            {
                EterniusAudio.Instance?.PlayUiModal(true);
                if (_confirmModal != null) _confirmModal.SetActive(true);
            }
            else
            {
                EterniusAudio.Instance?.PlayUiConfirm();
                StartFreshGame();
            }
        }

        private void StartFreshGame()
        {
            // the old save is only cleared once a class has been picked
            CloseAllModals();
            _pickForNew = true;
            RebuildHeroesList();
            if (_heroesModal != null) _heroesModal.SetActive(true);
        }

        private void OnContinueClicked()
        {
            if (!_hasSave)
            {
                EterniusAudio.Instance?.PlayUiDisabled();
                return;
            }
            EterniusAudio.Instance?.PlayUiConfirm();
            EterniusSessionConfig.ApplyFromSave();
            LaunchTargetScene();
        }

        private void OnHeroesClicked()
        {
            EterniusAudio.Instance?.PlayUiModal(true);
            RebuildHeroesList();
            if (_heroesModal != null) _heroesModal.SetActive(true);
        }

        private void OnOptionsClicked()
        {
            EterniusAudio.Instance?.PlayUiModal(true);
            RebuildOptionsList();
            if (_optionsModal != null) _optionsModal.SetActive(true);
        }

        private void OnQuitClicked()
        {
            if (_transitioning) return;
            EterniusAudio.Instance?.PlayUiConfirm();
            StartCoroutine(QuitSequence());
        }

        private void LaunchTargetScene()
        {
            if (_transitioning) return;
            string sceneName = Application.CanStreamedLevelBeLoaded("OpenWorld") ? "OpenWorld" : "Level01_Janus";
            StartCoroutine(FadeAndLoadScene(sceneName, 0.35f));
        }

        private IEnumerator FadeFromBlack(float duration)
        {
            if (_fadeOverlay == null) yield break;
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float a = 1f - Mathf.Clamp01(t / duration);
                _fadeOverlay.color = new Color(ColFade.r, ColFade.g, ColFade.b, a);
                yield return null;
            }
            _fadeOverlay.color = new Color(ColFade.r, ColFade.g, ColFade.b, 0f);
        }

        private IEnumerator FadeAndLoadScene(string sceneName, float duration)
        {
            _transitioning = true;
            if (_fadeOverlay != null)
            {
                _fadeOverlay.raycastTarget = true;
                float t = 0f;
                while (t < duration)
                {
                    t += Time.unscaledDeltaTime;
                    float a = Mathf.Clamp01(t / duration);
                    _fadeOverlay.color = new Color(ColFade.r, ColFade.g, ColFade.b, a);
                    yield return null;
                }
            }
            SceneManager.LoadScene(sceneName);
        }

        private IEnumerator QuitSequence()
        {
            _transitioning = true;
            if (_fadeOverlay != null)
            {
                _fadeOverlay.raycastTarget = true;
                float t = 0f;
                while (t < 0.35f)
                {
                    t += Time.unscaledDeltaTime;
                    _fadeOverlay.color = new Color(ColFade.r, ColFade.g, ColFade.b, Mathf.Clamp01(t / 0.35f));
                    yield return null;
                }
            }
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        internal void OnButtonHovered(int index, UnityEngine.UI.Text label, bool interactable)
        {
            if (!interactable) return;
            if (index >= 0) _navIndex = index;
            if (label != null) label.color = ColHover;
            EterniusAudio.Instance?.PlayUiHover();
        }

        internal void OnButtonUnhovered(UnityEngine.UI.Text label, bool interactable)
        {
            if (label != null) label.color = interactable ? ColNormal : ColDisabled;
        }

        internal void OnButtonPressed(UnityEngine.UI.Text label, bool interactable)
        {
            if (label != null && interactable) label.color = ColPressed;
        }

        private UnityEngine.UI.Text CreateText(Transform parent, string name, string content, int fontSize, TextAnchor align, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var t = go.AddComponent<UnityEngine.UI.Text>();
            t.font = _font;
            t.text = content;
            t.fontSize = fontSize;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private static void AddShadow(UnityEngine.UI.Text txt)
        {
            var sh = txt.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.78f);
            sh.effectDistance = new Vector2(0f, -2f);
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetAnchor(RectTransform rt, float xMin, float yMin, float xMax, float yMax)
        {
            rt.anchorMin = new Vector2(xMin, yMin);
            rt.anchorMax = new Vector2(xMax, yMax);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static Color ParseHex(string hex, Color fallback)
        {
            return ColorUtility.TryParseHtmlString(hex, out var c) ? c : fallback;
        }

        private void OnDestroy()
        {
            if (_scrimSprite != null) Destroy(_scrimSprite);
            if (_scrimTex != null) Destroy(_scrimTex);
        }

        private class StartMenuButtonHook : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, ISelectHandler, IDeselectHandler
        {
            private EterniusStartMenu _menu;
            private UnityEngine.UI.Button _btn;
            private UnityEngine.UI.Text _lbl;
            private int _index;
            private bool _interactable;

            public void Init(EterniusStartMenu menu, UnityEngine.UI.Button btn, UnityEngine.UI.Text lbl, int index, bool interactable)
            {
                _menu = menu;
                _btn = btn;
                _lbl = lbl;
                _index = index;
                _interactable = interactable;
            }

            public void OnPointerEnter(PointerEventData eventData) => _menu?.OnButtonHovered(_index, _lbl, _interactable && _btn != null && _btn.interactable);
            public void OnPointerExit(PointerEventData eventData) => _menu?.OnButtonUnhovered(_lbl, _interactable && _btn != null && _btn.interactable);
            public void OnPointerDown(PointerEventData eventData) => _menu?.OnButtonPressed(_lbl, _interactable && _btn != null && _btn.interactable);
            public void OnSelect(BaseEventData eventData) => _menu?.OnButtonHovered(_index, _lbl, _interactable && _btn != null && _btn.interactable);
            public void OnDeselect(BaseEventData eventData) => _menu?.OnButtonUnhovered(_lbl, _interactable && _btn != null && _btn.interactable);
        }
    }
}
