using Eternius.Core;
using Eternius.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Eternius.Gameplay
{
    public class EterniusHUD : MonoBehaviour
    {
        public EterniusGameLoop gameLoop;
        public EterniusStageManager stageManager;
        public EterniusHeroController hero;

        public GameObject EndOverlay { get; private set; }
        public Text ObjectiveLabel { get; private set; }
        public GameObject BossBarRoot { get; private set; }

        private Font _font;
        private Sprite _whiteSprite;
        private Image _hpFill, _manaFill, _xpFill, _bossFill;
        private int _hpKey = -1, _manaKey = -1, _statsKey = -1;
        private Text _hpText, _manaText, _statsText, _bossName, _bannerText, _endTitle, _endSub;
        private Text[] _slotLabels = new Text[Slots];
        private const int Slots = 11; // LMB, Q, E, R, T, dash, RMB, then the four shared powers
        private static readonly int[] SlotColumn = { 0, 2, 3, 4, 5, 10, 1, 6, 7, 8, 9 };
        private readonly Text[] _slotKeys = new Text[Slots];
        private Text _heroName, _targetName, _targetHp;
        private string _faceOf; // whose picture is in the frame: it changes with the form
        private Image _portrait, _targetFill;
        private GameObject _targetFrame;
        private EterniusKeybindsUI _keybinds;
        private Text _hint;
        private GameObject _nextGateBtn;
        private float _bannerUntil;

        private void Start()
        {
            if (gameLoop == null) gameLoop = EterniusGameLoop.Instance;
            if (stageManager == null) stageManager = EterniusStageManager.Instance;
            if (hero == null) hero = EterniusHeroController.Instance;

            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            _whiteSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
            BuildCanvas();

            if (gameLoop != null)
            {
                gameLoop.BannerRequested += OnBanner;
                gameLoop.StateChanged += OnStateChanged;
            }
        }

        private void OnDestroy()
        {
            if (gameLoop != null)
            {
                gameLoop.BannerRequested -= OnBanner;
                gameLoop.StateChanged -= OnStateChanged;
            }
        }

        private void OnBanner(string msg, float dur)
        {
            if (_bannerText == null) return;
            _bannerText.text = msg;
            _bannerText.gameObject.SetActive(true);
            _bannerUntil = Time.unscaledTime + dur;
        }

        private void OnStateChanged(RunState state)
        {
            if (EndOverlay == null) return;
            if (state == RunState.Won)
            {
                EndOverlay.SetActive(true);
                _endTitle.text = "VICTORY";
                _endTitle.color = new Color(1f, 0.85f, 0.34f);
                _endSub.text = $"The gate guardian has fallen!\nLevel {gameLoop.Level}  |  {gameLoop.Coins} Coins  |  {gameLoop.ChestsOpened} Chests";
                if (_nextGateBtn != null) _nextGateBtn.SetActive(EterniusSessionConfig.ActiveLevelIndex < 13);
            }
            else if (state == RunState.Lost)
            {
                EndOverlay.SetActive(true);
                _endTitle.text = "DEFEATED";
                _endTitle.color = new Color(0.95f, 0.35f, 0.42f);
                _endSub.text = "The gate still stands.\nPress Enter or click Restart to try again.";
                if (_nextGateBtn != null) _nextGateBtn.SetActive(false);
            }
        }

        private void Update()
        {
            if (gameLoop == null) return;

            float hpR = Mathf.Clamp01(gameLoop.Hp / Mathf.Max(1f, gameLoop.MaxHp));
            float mpR = Mathf.Clamp01(gameLoop.Mana / Mathf.Max(1f, gameLoop.MaxMana));
            bool top = gameLoop.Level >= gameLoop.MaxLevel;
            float xpR = top ? 1f : Mathf.Clamp01((float)gameLoop.Xp / Mathf.Max(1, gameLoop.XpToNext));
            _hpFill.fillAmount = hpR;
            _manaFill.fillAmount = mpR;
            _xpFill.fillAmount = xpR;
            // the words are only rewritten when a number changes
            int hpKey = Mathf.CeilToInt(gameLoop.Hp) * 100003 + Mathf.CeilToInt(gameLoop.MaxHp);
            if (hpKey != _hpKey) { _hpKey = hpKey; _hpText.text = $"{Mathf.CeilToInt(gameLoop.Hp)} / {Mathf.CeilToInt(gameLoop.MaxHp)}"; }
            int manaKey = Mathf.FloorToInt(gameLoop.Mana) * 100003 + Mathf.CeilToInt(gameLoop.MaxMana);
            if (manaKey != _manaKey) { _manaKey = manaKey; _manaText.text = $"{Mathf.FloorToInt(gameLoop.Mana)} / {Mathf.CeilToInt(gameLoop.MaxMana)}"; }
            int statsKey = gameLoop.Coins * 1009 + gameLoop.ChestsOpened;
            if (statsKey != _statsKey) { _statsKey = statsKey; _statsText.text = $"Coins {gameLoop.Coins}   •   Chests {gameLoop.ChestsOpened}"; }
            UpdateFrames(top);

            if (stageManager != null && ObjectiveLabel != null)
                ObjectiveLabel.text = stageManager.ObjectiveText;

            var boss = gameLoop.ActiveBoss;
            if (BossBarRoot != null)
            {
                bool show = boss != null && boss.IsAlive;
                BossBarRoot.SetActive(show);
                if (show)
                {
                    _bossFill.fillAmount = Mathf.Clamp01(boss.Hp / Mathf.Max(1f, boss.MaxHp));
                    _bossName.text = boss.IsPhase2 ? $"{boss.DisplayName}  (Phase II)" : boss.DisplayName;
                }
            }

            if (_bannerText != null && _bannerText.gameObject.activeSelf && Time.unscaledTime >= _bannerUntil)
                _bannerText.gameObject.SetActive(false);

            if (hero != null)
            {
                Slot(0, hero.PrimaryCd, 0f);
                Slot(1, hero.NovaCd, 0f);
                Slot(2, hero.VolleyCd, 0f);
                Slot(3, hero.ShieldCd, hero.ShieldLeft);
                Slot(4, hero.TransformCd, hero.TransformLeft);
                Slot(5, hero.DashCd, 0f);
                Slot(6, hero.StrikeCd, 0f);
                Slot(7, hero.ChainCd, 0f);
                Slot(8, hero.FrostCd, 0f);
                Slot(9, hero.MeteorCd, 0f);
                Slot(10, hero.MendCd, 0f);
                UpdateTip();
            }
        }

        // Shades the medallion while it recharges; shows gold seconds while its effect is running.
        // ---- hover an ability to read what it does ----
        private readonly RectTransform[] _slotRects = new RectTransform[Slots];
        private GameObject _tip;
        private Text _tipText;
        private int _tipSlot = -1;
        private string _tipKeys = "";

        private void UpdateTip()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            int over = -1;
            if (mouse != null)
            {
                Vector2 at = mouse.position.ReadValue();
                for (int i = 0; i < Slots; i++)
                    if (_slotRects[i] != null && RectTransformUtility.RectangleContainsScreenPoint(_slotRects[i], at, null)) { over = i; break; }
            }
            if (over < 0)
            {
                if (_tip != null && _tip.activeSelf) _tip.SetActive(false);
                _tipSlot = -1;
                return;
            }
            if (_tip == null)
            {
                var canvas = _slotRects[over].GetComponentInParent<Canvas>().rootCanvas;
                _tip = MakePanel(canvas.transform, "AbilityTip", Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(340f, 132f), new Color(0.05f, 0.04f, 0.07f, 0.95f));
                _tip.GetComponent<Image>().raycastTarget = false;
                _tip.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0f);
                var edge = _tip.AddComponent<Outline>();
                edge.effectColor = new Color(0.78f, 0.6f, 0.26f, 0.95f);
                edge.effectDistance = new Vector2(1.5f, -1.5f);
                _tipText = MakeText(_tip.transform, "Words", "", 16, TextAnchor.UpperLeft, new Color(0.9f, 0.87f, 0.8f));
                _tipText.raycastTarget = false;
                _tipText.supportRichText = true;
                _tipText.horizontalOverflow = HorizontalWrapMode.Wrap;
                Stretch(_tipText.rectTransform, 12f, 10f);
            }
            string keys = _slotKeys[over] != null ? _slotKeys[over].text : "";
            if (over != _tipSlot || keys != _tipKeys)
            {
                _tipSlot = over;
                _tipKeys = keys;
                _tipText.text = TipWords(over, keys);
            }
            float scale = _tip.transform.lossyScale.y;
            var where = _slotRects[over].position + Vector3.up * (52f * scale);
            where.x = Mathf.Clamp(where.x, 180f * scale, Screen.width - 180f * scale);
            _tip.transform.position = where;
            _tip.transform.SetAsLastSibling();
            if (!_tip.activeSelf) _tip.SetActive(true);
        }

        private string TipWords(int slot, string key)
        {
            string name, does, mana = "", wait;
            var data = hero != null ? hero.ActiveHeroData : null;
            if (slot >= 1 && slot <= 3)
            {
                var ab = data?.abilities != null && slot - 1 < data.abilities.Count ? data.abilities[slot - 1] : null;
                string kind = ab?.kind ?? (slot == 1 ? "nova" : slot == 2 ? "volley" : "shield");
                name = !string.IsNullOrEmpty(ab?.name) ? ab.name : (slot == 1 ? "Nova" : slot == 2 ? "Volley" : "Shield");
                does = kind switch
                {
                    "nova" => "A blast all round you that hurts and stuns everything close.",
                    "volley" => "A spread of bolts at the enemies in front of you.",
                    "shield" => "A shield that soaks up damage for a few seconds.",
                    "beam" => "A beam that burns everything in a line.",
                    "vortex" => "Pulls enemies together and hurts them.",
                    "orbit" => "Spheres circle you and strike whatever comes near.",
                    "zone" => "Marks the ground: enemies standing in it keep taking damage.",
                    "summon" => "Calls an ally to fight beside you.",
                    "meteor" => "Drops a meteor on your target and everything near it.",
                    "freeze" => "Freezes nearby enemies in place.",
                    "haste" => "You move and attack faster for a short time.",
                    "blink" => "Teleports you a short way ahead.",
                    "turret" => "Places a turret that shoots at enemies.",
                    "drain" => "Steals health from your target and gives it to you.",
                    "wall" => "Raises a wall that blocks enemies.",
                    "heal" => "Heals you.",
                    "leap" => "Jump onto your target and hurt everything where you land.",
                    "chain" => "Lightning that jumps from enemy to enemy.",
                    "storm" => "A storm that strikes enemies around you again and again.",
                    _ => "One of this hero's own powers.",
                };
                mana = $"{Mathf.RoundToInt(ab != null ? Mathf.Clamp(ab.manaCost, 10f, 45f) : (slot == 1 ? 20f : slot == 2 ? 25f : 30f))} mana";
                float cd = ab != null && ab.cooldownSec > 0.5f ? ab.cooldownSec : (slot == 1 ? 4f : slot == 2 ? 5.5f : 9f);
                wait = $"{cd:0.#}s cooldown";
            }
            else
            {
                (name, does, mana, wait) = slot switch
                {
                    0 => ("Attack", "Your basic attack. Hold the button to keep firing at your target.", "No mana", "No cooldown"),
                    4 => ("Awakened Form", "Take your god form for a short time: stronger in every way.", "No mana", "25s cooldown"),
                    5 => ("Dash", "A quick burst of speed the way you are moving. Use it to dodge.", "No mana", "0.7s cooldown"),
                    6 => ("Lightning Strike", "A bolt on your target that also hurts those beside it. Reaches 16 metres.", "No mana", "4s cooldown"),
                    7 => ("Chain Lightning", "Hits your target, then jumps to up to 3 more enemies, weaker each time.", "22 mana", "7s cooldown"),
                    8 => ("Frost Ring", "Freezes every enemy round you for a moment, then slows them.", "25 mana", "12s cooldown"),
                    9 => ("Meteor", "Falls on your target and hurts everything within 5 metres.", "35 mana", "14s cooldown"),
                    _ => ("Mend", "Heals a third of your health.", "30 mana", "18s cooldown"),
                };
            }
            return $"<size=19><b><color=#ffd27a>{name}</color></b></size>   <color=#9a927e>[{key}]</color>\n{does}\n<color=#7ab8ff>{mana}</color>   <color=#c8c0a8>{wait}</color>";
        }

        private void Slot(int i, float cooldown, float active)
        {
            if (cooldown > _slotFull[i]) _slotFull[i] = cooldown;
            if (cooldown <= 0.05f) _slotFull[i] = 0f;
            _slotShades[i].fillAmount = active > 0f || cooldown <= 0.05f ? 0f : cooldown / Mathf.Max(0.01f, _slotFull[i]);
            _slotLabels[i].color = active > 0f ? new Color(1f, 0.85f, 0.3f) : Color.white;
            _slotLabels[i].text = active > 0f ? $"{active:F0}" : (cooldown > 0.3f ? (cooldown >= 1f ? $"{cooldown:F0}" : $"{cooldown:F1}") : "");
        }

        private readonly Image[] _slotShades = new Image[Slots];
        private readonly Image[] _slotArt = new Image[Slots];
        private string _artOf;
        private readonly float[] _slotFull = new float[Slots];

        private void BuildCanvas()
        {
            var canvasGo = new GameObject("EterniusHUDCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            Color panelBg = new Color(0.05f, 0.04f, 0.07f, 0.86f);
            Color gold = new Color(0.84f, 0.69f, 0.36f);

            // Top-left Menu button
            var menuGo = MakePanel(canvasGo.transform, "MenuButton", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-340f, -38f), new Vector2(160f, 44f), panelBg);
            var menuBtn = menuGo.AddComponent<Button>();
            menuBtn.onClick.AddListener(() => EterniusMenusUI.Instance?.ToggleMenu());
            var menuTxt = MakeText(menuGo.transform, "MenuText", "MENU (ESC)", 17, TextAnchor.MiddleCenter, gold);
            Stretch(menuTxt.rectTransform, 0f, 0f);

            if (Eternius.World.EterniusOpenWorld.InDungeon)
            {
                var outGo = MakePanel(canvasGo.transform, "LeaveButton", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-340f, -142f), new Vector2(160f, 44f), panelBg);
                outGo.AddComponent<Button>().onClick.AddListener(Eternius.World.EterniusOpenWorld.LeaveDungeon);
                var outTxt = MakeText(outGo.transform, "LeaveText", "OPEN WORLD (B)", 16, TextAnchor.MiddleCenter, gold);
                Stretch(outTxt.rectTransform, 0f, 0f);
            }

            _keybinds = gameObject.AddComponent<EterniusKeybindsUI>();
            var keysGo = MakePanel(canvasGo.transform, "KeysButton", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-340f, -90f), new Vector2(160f, 44f), panelBg);
            keysGo.AddComponent<Button>().onClick.AddListener(() => _keybinds.Toggle());
            var keysTxt = MakeText(keysGo.transform, "KeysText", "KEYS (K)", 17, TextAnchor.MiddleCenter, gold);
            Stretch(keysTxt.rectTransform, 0f, 0f);

            var character = gameObject.AddComponent<EterniusCharacterPage>();
            var charGo = MakePanel(canvasGo.transform, "CharacterButton", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-340f, Eternius.World.EterniusOpenWorld.InDungeon ? -194f : -142f), new Vector2(160f, 44f), panelBg);
            charGo.AddComponent<Button>().onClick.AddListener(character.Toggle);
            var charTxt = MakeText(charGo.transform, "CharacterText", "CHARACTER (C)", 16, TextAnchor.MiddleCenter, gold);
            Stretch(charTxt.rectTransform, 0f, 0f);

            // Top-center Objective Panel
            var objPanel = MakePanel(canvasGo.transform, "ObjectivePanel", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(760f, 52f), panelBg);
            ObjectiveLabel = MakeText(objPanel.transform, "ObjectiveText", "Loading Level 1...", 24, TextAnchor.MiddleCenter, gold);
            Stretch(ObjectiveLabel.rectTransform, 10f, 4f);

            // Boss Bar (hidden until Janus spawns)
            BossBarRoot = MakePanel(canvasGo.transform, "BossBar", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -108f), new Vector2(680f, 62f), new Color(0.10f, 0.05f, 0.14f, 0.88f));
            _bossName = MakeText(BossBarRoot.transform, "BossName", "Janus", 21, TextAnchor.MiddleCenter, new Color(1f, 0.88f, 0.52f));
            _bossName.rectTransform.anchorMin = new Vector2(0f, 0.52f);
            _bossName.rectTransform.anchorMax = new Vector2(1f, 1f);
            _bossName.rectTransform.offsetMin = _bossName.rectTransform.offsetMax = Vector2.zero;
            var bossBg = MakePanel(BossBarRoot.transform, "BossFillBg", new Vector2(0.5f, 0.25f), new Vector2(0.5f, 0.25f), Vector2.zero, new Vector2(640f, 20f), new Color(0.22f, 0.10f, 0.22f, 1f));
            _bossFill = MakeFill(bossBg.transform, new Color(0.84f, 0.26f, 0.62f));
            BossBarRoot.SetActive(false);

            // Toast Banner
            _bannerText = MakeText(canvasGo.transform, "ToastBanner", "", 30, TextAnchor.MiddleCenter, new Color(1f, 0.90f, 0.45f));
            _bannerText.rectTransform.anchorMin = new Vector2(0.5f, 0.655f); // clear of the boss and stage cards
            _bannerText.rectTransform.anchorMax = new Vector2(0.5f, 0.655f);
            _bannerText.rectTransform.sizeDelta = new Vector2(960f, 64f);
            _bannerText.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.85f);
            _bannerText.gameObject.SetActive(false);

            BuildFrames(canvasGo.transform, panelBg, gold);

            // Bottom-center Ability Bar: ornate gilded plinth flanked by twin coiled dragons and six jewelled medallions
            var abPanel = MakePanel(canvasGo.transform, "AbilityBar", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 66f), new Vector2(960f, 108f), new Color(0.07f, 0.05f, 0.09f, 0.92f));
            var abImg = abPanel.GetComponent<UnityEngine.UI.Image>();
            abImg.raycastTarget = false;
            Color trim = new Color(0.92f, 0.76f, 0.40f);
            Color keyBg = new Color(0.07f, 0.05f, 0.10f, 0.96f);

            var plinthSprite = EterniusAbilityArt.BarPlinth();
            if (plinthSprite != null)
            {
                abImg.sprite = plinthSprite;
                abImg.color = Color.white;
                abImg.preserveAspect = false;
                var abShadow = abPanel.AddComponent<Shadow>();
                abShadow.effectColor = new Color(0f, 0f, 0f, 0.68f);
                abShadow.effectDistance = new Vector2(0f, -4f);
            }
            else
            {
                foreach (var edge in new[] { new Vector2(0f, 24f), new Vector2(0f, -24f) })
                {
                    var tGo = MakePanel(abPanel.transform, "Trim", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), edge, new Vector2(938f, 3f), trim);
                    tGo.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
                }
            }

            // Twin original coiled fantasy dragons clasping the left and right gilded finials (total span +/-430px from center)
            var dragonSprite = EterniusAbilityArt.DragonEndcap();
            if (dragonSprite != null)
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    var dGo = MakePanel(
                        abPanel.transform,
                        side < 0f ? "DragonLeft" : "DragonRight",
                        new Vector2(0.5f, 0.5f),
                        new Vector2(0.5f, 0.5f),
                        new Vector2(side * 502f, 30f),
                        new Vector2(168f, 162f),
                        Color.white);
                    var dImg = dGo.GetComponent<UnityEngine.UI.Image>();
                    dImg.sprite = dragonSprite;
                    dImg.preserveAspect = true;
                    dImg.raycastTarget = false;
                    dGo.transform.localScale = new Vector3(side < 0f ? 1f : -1f, 1f, 1f);
                    var dShadow = dGo.AddComponent<Shadow>();
                    dShadow.effectColor = new Color(0f, 0f, 0f, 0.62f);
                    dShadow.effectDistance = new Vector2(side * -3f, -4f);
                }
            }

            int[] art = { 0, 1, 2, 3, 4, 5 };
            for (int i = 0; i < Slots; i++)
            {
                float x = (SlotColumn[i] - 5) * 82f; // RMB sits next to LMB, dash at the far end
                var slot = MakePanel(abPanel.transform, $"Slot_{i}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, 4f), new Vector2(78f, 78f), Color.white);
                var slotImg = slot.GetComponent<UnityEngine.UI.Image>();
                _slotRects[i] = slot.GetComponent<RectTransform>();
                slotImg.sprite = i < 6 ? EterniusAbilityArt.Medallion(art[i]) : EterniusAbilityArt.Icon(i == 6 ? "strike" : "", i == 7 ? "chain" : i == 8 ? "freeze" : i == 9 ? "meteor" : "heal");
                _slotArt[i] = slotImg;
                slotImg.raycastTarget = false;
                var slotShadow = slot.AddComponent<Shadow>();
                slotShadow.effectColor = new Color(0f, 0f, 0f, 0.72f);
                slotShadow.effectDistance = new Vector2(0f, -3f);

                var shade = MakePanel(slot.transform, "Cooldown", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64f, 64f), new Color(0f, 0f, 0f, 0.68f));
                _slotShades[i] = shade.GetComponent<UnityEngine.UI.Image>();
                _slotShades[i].sprite = slotImg.sprite;
                _slotShades[i].type = UnityEngine.UI.Image.Type.Filled;
                _slotShades[i].fillMethod = UnityEngine.UI.Image.FillMethod.Radial360;
                _slotShades[i].fillOrigin = (int)UnityEngine.UI.Image.Origin360.Top;
                _slotShades[i].fillAmount = 0f;
                _slotShades[i].raycastTarget = false;

                _slotLabels[i] = MakeText(slot.transform, "Time", "", 22, TextAnchor.MiddleCenter, Color.white);
                _slotLabels[i].raycastTarget = false;
                _slotLabels[i].gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.92f);
                Stretch(_slotLabels[i].rectTransform, 0f, 0f);

                var tag = MakePanel(slot.transform, "Key", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -4f), new Vector2(50f, 20f), keyBg);
                tag.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
                var tagOutline = tag.AddComponent<Outline>();
                tagOutline.effectColor = new Color(0.76f, 0.58f, 0.24f, 0.92f);
                tagOutline.effectDistance = new Vector2(1.2f, -1.2f);
                var key = MakeText(tag.transform, "KeyText", "", 13, TextAnchor.MiddleCenter, trim);
                key.fontStyle = FontStyle.Bold;
                key.raycastTarget = false;
                Stretch(key.rectTransform, 0f, 0f);
                _slotKeys[i] = key;

                if (i >= 7)
                {
                    var word = MakeText(slot.transform, "Word", new[] { "CHAIN", "FROST", "METEOR", "MEND" }[i - 7], 13, TextAnchor.LowerCenter, Color.white);
                    word.fontStyle = FontStyle.Bold;
                    word.raycastTarget = false;
                    word.gameObject.AddComponent<Outline>().effectColor = Color.black;
                    Stretch(word.rectTransform, -6f, 14f);
                }
            }

            var xpBg = MakePanel(canvasGo.transform, "XpBar", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 7f), new Vector2(960f, 8f), new Color(0.18f, 0.16f, 0.08f, 0.95f));
            _xpFill = MakeFill(xpBg.transform, gold);

            // Bottom-right controls hint
            var hint = _hint = MakeText(canvasGo.transform, "ControlsHint", "", 14, TextAnchor.MiddleRight, new Color(0.86f, 0.82f, 0.95f, 0.85f));
            hint.rectTransform.anchorMin = new Vector2(1f, 0f);
            hint.rectTransform.anchorMax = new Vector2(1f, 0f);
            hint.rectTransform.pivot = new Vector2(1f, 0f);
            hint.rectTransform.anchoredPosition = new Vector2(-24f, 18f);
            hint.rectTransform.sizeDelta = new Vector2(300f, 62f);

            // End Overlay (Win / Lose)
            EndOverlay = MakePanel(canvasGo.transform, "EndOverlay", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.05f, 0.03f, 0.10f, 0.82f));
            var eRect = EndOverlay.GetComponent<RectTransform>();
            eRect.anchorMin = Vector2.zero;
            eRect.anchorMax = Vector2.one;
            eRect.offsetMin = eRect.offsetMax = Vector2.zero;

            var card = MakePanel(EndOverlay.transform, "EndCard", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 320f), new Color(0.12f, 0.08f, 0.20f, 0.96f));
            _endTitle = MakeText(card.transform, "EndTitle", "VICTORY", 48, TextAnchor.MiddleCenter, gold);
            _endTitle.rectTransform.anchorMin = new Vector2(0f, 0.62f);
            _endTitle.rectTransform.anchorMax = new Vector2(1f, 0.94f);
            _endTitle.rectTransform.offsetMin = _endTitle.rectTransform.offsetMax = Vector2.zero;

            _endSub = MakeText(card.transform, "EndSub", "", 22, TextAnchor.MiddleCenter, Color.white);
            _endSub.rectTransform.anchorMin = new Vector2(0.08f, 0.34f);
            _endSub.rectTransform.anchorMax = new Vector2(0.92f, 0.64f);
            _endSub.rectTransform.offsetMin = _endSub.rectTransform.offsetMax = Vector2.zero;

            var btnGo = MakePanel(card.transform, "RestartButton", new Vector2(0.32f, 0.18f), new Vector2(0.32f, 0.18f), Vector2.zero, new Vector2(180f, 54f), new Color(0.84f, 0.62f, 0.18f, 1f));
            var btn = btnGo.AddComponent<Button>();
            btn.onClick.AddListener(() => gameLoop?.RestartRun());
            var btnLabel = MakeText(btnGo.transform, "Text", "RESTART", 21, TextAnchor.MiddleCenter, new Color(0.08f, 0.05f, 0.14f, 1f));
            Stretch(btnLabel.rectTransform, 0f, 0f);

            _nextGateBtn = MakePanel(card.transform, "NextGateButton", new Vector2(0.68f, 0.18f), new Vector2(0.68f, 0.18f), Vector2.zero, new Vector2(200f, 54f), new Color(0.26f, 0.62f, 0.40f, 1f));
            var ngBtn = _nextGateBtn.AddComponent<Button>();
            ngBtn.onClick.AddListener(() => gameLoop?.NextGate());
            var ngLabel = MakeText(_nextGateBtn.transform, "Text", "NEXT GATE ->", 20, TextAnchor.MiddleCenter, Color.white);
            Stretch(ngLabel.rectTransform, 0f, 0f);
            _nextGateBtn.SetActive(false);

            EndOverlay.SetActive(false);
        }

        // The hero's frame in the top left, with the target's frame under it.
        private void BuildFrames(Transform canvas, Color panelBg, Color gold)
        {
            var corner = new Vector2(0f, 1f);
            var frame = MakePanel(canvas, "PlayerFrame", corner, corner, new Vector2(236f, -74f), new Vector2(440f, 124f), panelBg);
            Trim(frame);
            var face = MakePanel(frame.transform, "Portrait", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(62f, 0f), new Vector2(104f, 104f), new Color(0.16f, 0.11f, 0.22f, 1f));
            Trim(face);
            _portrait = MakePanel(face.transform, "Face", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(98f, 98f), Color.clear).GetComponent<Image>();
            _portrait.preserveAspect = true;

            _heroName = MakeText(frame.transform, "Name", "", 22, TextAnchor.MiddleLeft, gold);
            Place(_heroName, new Vector2(274f, -20f), new Vector2(304f, 30f));
            _hpFill = Bar(frame.transform, "Hp", new Vector2(274f, -52f), new Vector2(304f, 28f), new Color(0.22f, 0.08f, 0.10f, 1f), new Color(0.16f, 0.66f, 0.24f), out _hpText, 17);
            _manaFill = Bar(frame.transform, "Mp", new Vector2(274f, -82f), new Vector2(304f, 22f), new Color(0.08f, 0.12f, 0.28f, 1f), new Color(0.24f, 0.50f, 0.95f), out _manaText, 15);
            _statsText = MakeText(frame.transform, "Stats", "", 15, TextAnchor.MiddleLeft, new Color(0.86f, 0.82f, 0.95f));
            Place(_statsText, new Vector2(274f, -108f), new Vector2(304f, 22f));

            _targetFrame = MakePanel(canvas, "TargetFrame", corner, corner, new Vector2(186f, -184f), new Vector2(340f, 70f), panelBg);
            Trim(_targetFrame);
            _targetName = MakeText(_targetFrame.transform, "Name", "", 19, TextAnchor.MiddleLeft, new Color(1f, 0.55f, 0.45f));
            Place(_targetName, new Vector2(170f, -19f), new Vector2(316f, 28f));
            _targetFill = Bar(_targetFrame.transform, "Hp", new Vector2(170f, -49f), new Vector2(316f, 22f), new Color(0.22f, 0.08f, 0.10f, 1f), new Color(0.80f, 0.20f, 0.18f), out _targetHp, 14);
            _targetFrame.SetActive(false);
        }

        private static void Trim(GameObject panel)
        {
            var outline = panel.AddComponent<Outline>();
            outline.effectColor = new Color(0.76f, 0.58f, 0.24f, 0.92f);
            outline.effectDistance = new Vector2(2f, -2f);
        }

        private static void Place(Text text, Vector2 fromTopLeft, Vector2 size)
        {
            var rt = text.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.anchoredPosition = fromTopLeft;
            rt.sizeDelta = size;
            text.raycastTarget = false;
        }

        private Image Bar(Transform parent, string name, Vector2 fromTopLeft, Vector2 size, Color back, Color fill, out Text label, int fontSize)
        {
            var bg = MakePanel(parent, name, new Vector2(0f, 1f), new Vector2(0f, 1f), fromTopLeft, size, back);
            var image = MakeFill(bg.transform, fill);
            label = MakeText(bg.transform, "Value", "", fontSize, TextAnchor.MiddleCenter, Color.white);
            label.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.9f);
            Stretch(label.rectTransform, 0f, 0f);
            return image;
        }

        private void UpdateFrames(bool top)
        {
            var data = hero != null ? hero.ActiveHeroData : null;
            if (data != null)
            {
                _heroName.text = $"{data.displayName}   Lv {gameLoop.Level}{(top ? " MAX" : "")}";
                if (_artOf != data.id && data.abilities != null)
                {
                    _artOf = data.id; // Q, E and R show this hero's own abilities
                    for (int i = 0; i < 3 && i < data.abilities.Count; i++)
                        _slotArt[i + 1].sprite = _slotShades[i + 1].sprite = EterniusAbilityArt.Icon(data.abilities[i].name, data.abilities[i].kind);
                }
                string look = EterniusClasses.Look(data.id);
                if (_faceOf != look)
                {
                    _faceOf = look;
                    _portrait.sprite = EterniusClasses.Badge(data);
                    _portrait.color = Color.white;
                    var tex = Resources.Load<Texture2D>("Portraits/portrait_" + look);
                    if (tex != null)
                    {
                        _portrait.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
                        _portrait.color = Color.white;
                    }
                }
            }

            var target = hero != null ? hero.Locked : null;
            _targetFrame.SetActive(target != null && target.IsAlive);
            if (_targetFrame.activeSelf)
            {
                _targetName.text = target.DisplayName;
                _targetFill.fillAmount = Mathf.Clamp01(target.Hp / Mathf.Max(1f, target.MaxHp));
                _targetHp.text = $"{Mathf.CeilToInt(target.Hp)} / {Mathf.CeilToInt(target.MaxHp)}";
            }

            var acts = new[] { EterniusKeys.Act.Ability1, EterniusKeys.Act.Ability2, EterniusKeys.Act.Ability3, EterniusKeys.Act.Form, EterniusKeys.Act.Dash };
            var shared = new[] { EterniusKeys.Act.Chain, EterniusKeys.Act.Frost, EterniusKeys.Act.Meteor, EterniusKeys.Act.Mend };
            _slotKeys[0].text = "LMB";
            _slotKeys[6].text = "RMB";
            for (int i = 0; i < 5; i++) _slotKeys[i + 1].text = EterniusKeys.Label(acts[i]);
            for (int i = 0; i < 4; i++) _slotKeys[i + 7].text = EterniusKeys.Label(shared[i]);
            _hint.text = $"Right-click or {EterniusKeys.Label(EterniusKeys.Act.Forward)}: move\nHold right and drag: camera\n{EterniusKeys.Label(EterniusKeys.Act.Interrupt)}: interrupt";
        }

        private GameObject MakePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = color;
            return go;
        }

        // Dresses a panel in Kenney's CC0 fantasy art; corner > 0 keeps the corners crisp when stretched.
        private static void Fantasy(GameObject panel, string art, float corner)
        {
            var tex = Resources.Load<Texture2D>("UI/" + art);
            if (tex == null) return;
            var img = panel.GetComponent<Image>();
            var border = corner > 0f ? Vector4.one * 20f : Vector4.zero;
            img.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            img.type = corner > 0f ? Image.Type.Sliced : Image.Type.Simple;
            img.pixelsPerUnitMultiplier = corner > 0f ? 1f / corner : 1f;
            img.color = Color.white;
        }

        private Image MakeFill(Transform parent, Color color)
        {
            var go = new GameObject("Fill");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            Stretch(rt, 0f, 0f);
            var img = go.AddComponent<Image>();
            img.sprite = _whiteSprite;
            img.color = color;
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillOrigin = (int)Image.OriginHorizontal.Left;
            img.fillAmount = 1f;
            return img;
        }

        private Text MakeText(Transform parent, string name, string content, int size, TextAnchor align, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.text = content;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private static void Stretch(RectTransform rt, float padX, float padY)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }
    }
}
