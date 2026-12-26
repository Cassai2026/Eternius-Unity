using System.Collections.Generic;
using Eternius.Core;
using Eternius.Data;
using Eternius.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Eternius.UI
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class EterniusMenusUI : MonoBehaviour
    {
        public static EterniusMenusUI Instance { get; private set; }

        private enum MenuTab { Gates, Heroes, Shop, Talents, Settings }

        private GameObject _overlay;
        private Transform _contentRoot;
        private Text _headerStatus;
        private MenuTab _tab = MenuTab.Gates;
        private Font _font;
        private EterniusGameLoop _gl;
        private bool _open;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            _gl = EterniusGameLoop.Instance;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildShell();
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && !Eternius.Core.EterniusKeys.PanelOpen)
                ToggleMenu();
        }

        public void ToggleMenu()
        {
            SetOpen(!_open);
        }

        public void OpenTab(string tabName)
        {
            if (tabName == "Shop") _tab = MenuTab.Shop;
            else if (tabName == "Heroes") _tab = MenuTab.Heroes;
            else if (tabName == "Talents") _tab = MenuTab.Talents;
            else if (tabName == "Settings") _tab = MenuTab.Settings;
            else _tab = MenuTab.Gates;
            SetOpen(true);
        }

        public void SetOpen(bool open)
        {
            _open = open;
            if (_overlay != null) _overlay.SetActive(open);
            if (_gl != null) _gl.SetPaused(open);
            if (open) RebuildTab();
        }

        private void BuildShell()
        {
            var canvasGo = new GameObject("EterniusMenusCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 25;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = Screen.width > Screen.height * 1.78f ? 1f : 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            _overlay = MakeRect(canvasGo.transform, "MenuOverlay", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.04f, 0.03f, 0.09f, 0.88f));
            var oRt = _overlay.GetComponent<RectTransform>();
            oRt.offsetMin = oRt.offsetMax = Vector2.zero;

            var frame = MakeRect(_overlay.transform, "MenuFrame", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1430f, 880f), Color.white).GetComponent<Image>();
            frame.sprite = Resources.Load<Sprite>("UI/StartMenu/ui_panel_frame");
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = 1.5f;
            var card = MakeRect(_overlay.transform, "MenuCard", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1280f, 760f), Color.clear);

            // Top Nav Bar (7 buttons centered symmetrically inside 1240px width)
            var nav = MakeRect(card.transform, "NavBar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -44f), new Vector2(-40f, 64f), Color.clear);
            MakeButton(nav.transform, "Resume", new Vector2(-532f, 0f), new Vector2(136f, 44f), new Color(0.28f, 0.56f, 0.36f), Color.white, () => { EterniusAudio.Instance?.PlayUiBack(); SetOpen(false); });
            MakeButton(nav.transform, "Gates", new Vector2(-380f, 0f), new Vector2(136f, 44f), new Color(0.32f, 0.24f, 0.52f), Color.white, () => { EterniusAudio.Instance?.PlayUiClick(); _tab = MenuTab.Gates; RebuildTab(); });
            MakeButton(nav.transform, "Character", new Vector2(-228f, 0f), new Vector2(136f, 44f), new Color(0.55f, 0.38f, 0.14f), Color.white, () => { EterniusAudio.Instance?.PlayUiClick(); SetOpen(false); EterniusCharacterPage.Instance?.Toggle(); });
            MakeButton(nav.transform, "Heroes", new Vector2(-76f, 0f), new Vector2(136f, 44f), new Color(0.32f, 0.24f, 0.52f), Color.white, () => { EterniusAudio.Instance?.PlayUiClick(); _tab = MenuTab.Heroes; RebuildTab(); });
            MakeButton(nav.transform, "Shop", new Vector2(76f, 0f), new Vector2(136f, 44f), new Color(0.55f, 0.38f, 0.14f), Color.white, () => { EterniusAudio.Instance?.PlayUiClick(); _tab = MenuTab.Shop; RebuildTab(); });
            MakeButton(nav.transform, "Talents", new Vector2(228f, 0f), new Vector2(136f, 44f), new Color(0.24f, 0.48f, 0.34f), Color.white, () => { EterniusAudio.Instance?.PlayUiClick(); _tab = MenuTab.Talents; RebuildTab(); });
            MakeButton(nav.transform, "Settings", new Vector2(380f, 0f), new Vector2(136f, 44f), new Color(0.20f, 0.42f, 0.54f), Color.white, () => { EterniusAudio.Instance?.PlayUiClick(); _tab = MenuTab.Settings; RebuildTab(); });
            MakeButton(nav.transform, "Restart", new Vector2(532f, 0f), new Vector2(136f, 44f), new Color(0.45f, 0.18f, 0.24f), Color.white, () => { EterniusAudio.Instance?.PlayUiConfirm(); SetOpen(false); _gl?.RestartRun(); });

            _headerStatus = MakeText(card.transform, "StatusText", "", 20, TextAnchor.MiddleRight, new Color(1f, 0.86f, 0.38f));
            var hRt = _headerStatus.rectTransform;
            hRt.anchorMin = new Vector2(1f, 1f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.pivot = new Vector2(1f, 1f);
            hRt.anchoredPosition = new Vector2(20f, 108f); // above the card, clear of the buttons
            hRt.sizeDelta = new Vector2(400f, 44f);

            // ScrollView
            var scrollGo = MakeRect(card.transform, "ScrollView", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.07f, 0.05f, 0.12f, 0.9f));
            var sRt = scrollGo.GetComponent<RectTransform>();
            sRt.offsetMin = new Vector2(24f, 24f);
            sRt.offsetMax = new Vector2(-24f, -92f);
            var sr = scrollGo.AddComponent<ScrollRect>();
            sr.horizontal = false;
            scrollGo.AddComponent<Mask>().showMaskGraphic = true;

            var contentGo = new GameObject("Content");
            contentGo.transform.SetParent(scrollGo.transform, false);
            var cRt = contentGo.AddComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(0.5f, 1f);
            cRt.anchoredPosition = Vector2.zero;
            cRt.sizeDelta = new Vector2(0f, 900f);
            var vlg = contentGo.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(14, 14, 14, 14);
            vlg.spacing = 10f;
            vlg.childControlWidth = true;
            vlg.childForceExpandWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandHeight = false;
            var csf = contentGo.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            sr.viewport = sRt;
            sr.content = cRt;
            _contentRoot = contentGo.transform;

            _overlay.SetActive(false);
        }

        private void RebuildTab()
        {
            if (_contentRoot == null || _gl == null) return;
            for (int i = _contentRoot.childCount - 1; i >= 0; i--)
                Destroy(_contentRoot.GetChild(i).gameObject);

            var save = EterniusSaveSystem.Current;
            _headerStatus.text = $"Lv {save.level}  •  Coins {save.coins}  •  Cleared {save.clearedGateIds.Count}/{_gl.LevelsCatalog?.gates?.Count ?? 14}";

            switch (_tab)
            {
                case MenuTab.Gates: BuildGatesTab(save); break;
                case MenuTab.Heroes: BuildHeroesTab(save); break;
                case MenuTab.Shop: BuildShopTab(save); break;
                case MenuTab.Talents: BuildTalentsTab(save); break;
                case MenuTab.Settings: BuildSettingsTab(); break;
            }
        }

        private void BuildGatesTab(EterniusSaveData save)
        {
            var diffRow = MakeRow(54f, new Color(0.14f, 0.10f, 0.22f, 1f));
            var diffLabel = MakeText(diffRow.transform, "DiffLabel", "Difficulty:", 19, TextAnchor.MiddleLeft, Color.white);
            SetAnchor(diffLabel.rectTransform, 0.02f, 0f, 0.16f, 1f);
            string[] diffs = { "Awakening", "Ascended", "Eternium" };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                bool active = EterniusSessionConfig.ActiveDifficultyIndex == idx;
                MakeRowButton(diffRow.transform, diffs[i], 0.18f + i * 0.16f, 0.32f + i * 0.16f, active ? new Color(0.84f, 0.62f, 0.18f) : new Color(0.24f, 0.19f, 0.35f), () =>
                {
                    EterniusSessionConfig.SelectDifficulty(idx);
                    RebuildTab();
                });
            }
            string unlockTxt = save.unlockAllGates ? "All Gates: UNLOCKED" : "All Gates: PROGRESSION";
            MakeRowButton(diffRow.transform, unlockTxt, 0.72f, 0.98f, save.unlockAllGates ? new Color(0.22f, 0.52f, 0.38f) : new Color(0.32f, 0.26f, 0.42f), () =>
            {
                save.unlockAllGates = !save.unlockAllGates;
                EterniusSaveSystem.Save();
                RebuildTab();
            });

            if (_gl.LevelsCatalog?.gates == null) return;
            for (int i = 0; i < _gl.LevelsCatalog.gates.Count; i++)
            {
                int idx = i;
                var g = _gl.LevelsCatalog.gates[i];
                bool unlocked = g.alwaysOpen || save.unlockAllGates || idx <= save.highestUnlockedLevel;
                bool cleared = save.clearedGateIds.Contains(g.id);
                bool current = idx == EterniusSessionConfig.ActiveLevelIndex;

                var row = MakeRow(64f, current ? new Color(0.22f, 0.16f, 0.32f, 1f) : new Color(0.12f, 0.09f, 0.19f, 1f));
                string tag = cleared ? " [CLEARED]" : (current ? " [ACTIVE]" : "");
                var title = MakeText(row.transform, "Title", $"Gate {g.levelNumber}: {g.name} — {g.gateTitle}{tag}", 20, TextAnchor.MiddleLeft, cleared ? new Color(0.55f, 1f, 0.68f) : new Color(1f, 0.86f, 0.40f));
                SetAnchor(title.rectTransform, 0.02f, 0.42f, 0.78f, 0.96f);
                var sub = MakeText(row.transform, "Sub", $"{g.virtue}  vs  {g.sin}   •   {g.rule}", 15, TextAnchor.MiddleLeft, new Color(0.82f, 0.78f, 0.90f));
                SetAnchor(sub.rectTransform, 0.02f, 0.05f, 0.78f, 0.45f);

                if (unlocked)
                {
                    MakeRowButton(row.transform, "PLAY", 0.82f, 0.97f, new Color(0.82f, 0.60f, 0.16f), () =>
                    {
                        SetOpen(false);
                        _gl.LoadGate(idx);
                    });
                }
                else
                {
                    var lockTxt = MakeText(row.transform, "Locked", "LOCKED", 16, TextAnchor.MiddleCenter, new Color(0.6f, 0.55f, 0.68f));
                    SetAnchor(lockTxt.rectTransform, 0.82f, 0f, 0.97f, 1f);
                }
            }
        }

        private void BuildHeroesTab(EterniusSaveData save)
        {
            if (_gl.HeroesDb?.heroes == null) return;
            var order = new List<HeroData>(_gl.HeroesDb.heroes.FindAll(x => x.isClass));
            int classes = order.Count;
            order.AddRange(_gl.HeroesDb.heroes.FindAll(x => !x.isClass));
            for (int n = 0; n < order.Count; n++)
            {
                var h = order[n];
                string id = h.id;
                bool earned = h.isClass || EterniusClasses.Earned(id, _gl.HeroesDb);
                bool playing = EterniusSessionConfig.ActiveHeroId == id;
                bool active = playing || (!h.isClass && earned && save.chosenPower == id);
                if (n == 0 || n == classes)
                {
                    var head = MakeRow(38f, new Color(0.18f, 0.12f, 0.28f, 1f));
                    var words = MakeText(head.transform, "H", n == 0 ? "YOUR CLASS" : "POWERS TO EARN   (press T to become the one you choose)", 18, TextAnchor.MiddleLeft, new Color(1f, 0.85f, 0.35f));
                    SetAnchor(words.rectTransform, 0.02f, 0f, 0.98f, 1f);
                }
                var row = MakeRow(72f, active ? new Color(0.22f, 0.16f, 0.34f, 1f) : new Color(0.12f, 0.09f, 0.19f, 1f));
                float left = EterniusPortraits.Add(row.transform, id, 66f, 0.02f);
                var t = MakeText(row.transform, "Title", $"{h.displayName}{(h.isClass ? $"  ({h.role}, {h.weapon})" : "")}", 21, TextAnchor.MiddleLeft, new Color(1f, 0.86f, 0.40f));
                SetAnchor(t.rectTransform, left, 0.48f, 0.78f, 0.96f);

                string abSummary = "";
                if (h.abilities != null && h.abilities.Count >= 3)
                    abSummary = $"Q: {h.abilities[0].name}   |   E: {h.abilities[1].name}   |   R: {h.abilities[2].name}";
                var sub = MakeText(row.transform, "Sub", earned ? $"{h.powerSummary}\n{abSummary}" : EterniusClasses.HowTo(h), 14, TextAnchor.MiddleLeft, new Color(0.84f, 0.80f, 0.92f));
                SetAnchor(sub.rectTransform, left, 0.04f, 0.78f, 0.52f);

                if (h.isClass)
                {
                    foreach (var figure in new[] { "male", "female" })
                    {
                        string body = figure;
                        bool me = playing && save.figure == body;
                        MakeRowButton(row.transform, body == "male" ? "MAN" : "WOMAN", body == "male" ? 0.80f : 0.89f, body == "male" ? 0.88f : 0.97f, me ? new Color(0.26f, 0.55f, 0.38f) : new Color(0.45f, 0.30f, 0.72f), () =>
                        {
                            if (me) return;
                            EterniusClasses.SetFigure(body);
                            EterniusSessionConfig.SelectHero(id);
                            SetOpen(false);
                            _gl.RestartRun();
                        });
                    }
                    continue;
                }
                MakeRowButton(row.transform, !earned ? "LOCKED" : playing ? "PLAYING" : active ? "YOUR POWER" : "SET POWER", 0.81f, 0.97f, !earned ? new Color(0.2f, 0.19f, 0.24f) : active ? new Color(0.26f, 0.55f, 0.38f) : new Color(0.45f, 0.30f, 0.72f), () =>
                {
                    if (!earned || playing) return;
                    save.chosenPower = id;
                    EterniusSaveSystem.Save();
                    SetOpen(false);
                    _gl.ShowBanner($"{h.displayName} is your power", 2.4f);
                });
            }
        }

        private const float TextLeft = 0.13f; // room for the thumbnail at the start of a shop row

        // A square picture at the left of a shop row.
        private static void Thumbnail(Transform row, string id, string shape, string rarity)
        {
            var go = new GameObject("Thumbnail", typeof(RectTransform));
            go.transform.SetParent(row, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(8f, 0f);
            rect.sizeDelta = new Vector2(68f, 68f);
            var image = go.AddComponent<UnityEngine.UI.Image>();
            image.sprite = EterniusItemIcons.Get(id, shape, rarity);
            image.preserveAspect = true;
            image.raycastTarget = false;
        }

        private void BuildShopTab(EterniusSaveData save)
        {
            if (_gl.ItemsDb == null) return;

            // Potions quick-buy section
            var pHeader = MakeRow(40f, new Color(0.18f, 0.12f, 0.28f, 1f));
            var pl = MakeText(pHeader.transform, "H", $"POTIONS   (Coins: {save.coins}  •  Max 9 each)", 19, TextAnchor.MiddleLeft, new Color(1f, 0.85f, 0.35f));
            SetAnchor(pl.rectTransform, 0.02f, 0f, 0.98f, 1f);

            var hpRow = MakeRow(72f, new Color(0.16f, 0.09f, 0.14f, 1f));
            Thumbnail(hpRow.transform, "potion_health", EterniusItemIcons.HealthPotion, "Common");
            var hpT = MakeText(hpRow.transform, "T", $"Health Potion  (Owned: x{save.healthPotions})  —  Press {Eternius.Core.EterniusKeys.Label(Eternius.Core.EterniusKeys.Act.HealthPotion)} to restore 45% Health", 17, TextAnchor.MiddleLeft, new Color(1f, 0.56f, 0.62f));
            SetAnchor(hpT.rectTransform, TextLeft, 0f, 0.76f, 1f);
            MakeRowButton(hpRow.transform, save.healthPotions >= 9 ? "FULL" : "BUY 30c", 0.79f, 0.97f, save.coins >= 30 && save.healthPotions < 9 ? new Color(0.76f, 0.22f, 0.32f) : new Color(0.24f, 0.20f, 0.28f), () =>
            {
                if (save.healthPotions < 9 && save.coins >= 30)
                {
                    save.coins -= 30;
                    EterniusSaveSystem.AddPotions(1, 0);
                    _gl.NotifyGearChanged();
                    EterniusAudio.Instance?.PlayPickup();
                    RebuildTab();
                }
            });

            var mpRow = MakeRow(72f, new Color(0.09f, 0.12f, 0.20f, 1f));
            Thumbnail(mpRow.transform, "potion_mana", EterniusItemIcons.ManaPotion, "Common");
            var mpT = MakeText(mpRow.transform, "T", $"Mana Potion  (Owned: x{save.manaPotions})  —  Press {Eternius.Core.EterniusKeys.Label(Eternius.Core.EterniusKeys.Act.ManaPotion)} to restore 55% Mana", 17, TextAnchor.MiddleLeft, new Color(0.56f, 0.78f, 1f));
            SetAnchor(mpT.rectTransform, TextLeft, 0f, 0.76f, 1f);
            MakeRowButton(mpRow.transform, save.manaPotions >= 9 ? "FULL" : "BUY 25c", 0.79f, 0.97f, save.coins >= 25 && save.manaPotions < 9 ? new Color(0.22f, 0.44f, 0.78f) : new Color(0.24f, 0.20f, 0.28f), () =>
            {
                if (save.manaPotions < 9 && save.coins >= 25)
                {
                    save.coins -= 25;
                    EterniusSaveSystem.AddPotions(0, 1);
                    _gl.NotifyGearChanged();
                    EterniusAudio.Instance?.PlayPickup();
                    RebuildTab();
                }
            });

            var wHeader = MakeRow(40f, new Color(0.18f, 0.12f, 0.28f, 1f));
            var wl = MakeText(wHeader.transform, "H", $"WEAPONS   (Coins: {save.coins})", 19, TextAnchor.MiddleLeft, new Color(1f, 0.85f, 0.35f));
            SetAnchor(wl.rectTransform, 0.02f, 0f, 0.98f, 1f);

            if (_gl.ItemsDb.shopWeapons != null)
            {
                foreach (var w in _gl.ItemsDb.shopWeapons)
                {
                    string id = w.id;
                    int cost = w.costCoins;
                    bool owned = EterniusSaveSystem.IsOwned(id);
                    bool equipped = save.equippedWeaponId == id;
                    if (w.reward && !owned) continue; // these have to be won
                    bool fits = EterniusClasses.CanUse(w);
                    if (!fits) equipped = false;
                    var row = MakeRow(76f, equipped ? new Color(0.20f, 0.18f, 0.30f, 1f) : new Color(0.12f, 0.09f, 0.19f, 1f));
                    Thumbnail(row.transform, w.id, w.svgIconPath, w.rarity);
                    var t = MakeText(row.transform, "T", $"{w.name} ({w.rarity})", 18, TextAnchor.MiddleLeft, RarityColor(w.rarity));
                    SetAnchor(t.rectTransform, TextLeft, 0.44f, 0.76f, 0.95f);
                    var sub = MakeText(row.transform, "S", (w.reward ? $"[{w.fits}] " : "") + w.description, 14, TextAnchor.MiddleLeft, new Color(0.84f, 0.80f, 0.92f));
                    SetAnchor(sub.rectTransform, TextLeft, 0.05f, 0.76f, 0.46f);

                    string btnLabel = !fits ? "OTHER CLASS" : equipped ? "EQUIPPED" : (owned ? "EQUIP" : $"BUY {cost}c");
                    Color btnCol = equipped ? new Color(0.24f, 0.52f, 0.36f) : (owned ? new Color(0.36f, 0.30f, 0.56f) : (save.coins >= cost ? new Color(0.80f, 0.56f, 0.14f) : new Color(0.24f, 0.20f, 0.28f)));
                    MakeRowButton(row.transform, btnLabel, 0.79f, 0.97f, btnCol, () =>
                    {
                        if (!fits) return;
                        if (owned) EterniusSaveSystem.EquipWeapon(id);
                        else if (EterniusSaveSystem.BuyItem(id, cost)) EterniusSaveSystem.EquipWeapon(id);
                        _gl.NotifyGearChanged();
                        RebuildTab();
                    });
                }
            }

            var gHeader = MakeRow(40f, new Color(0.18f, 0.12f, 0.28f, 1f));
            var glTxt = MakeText(gHeader.transform, "H", "ARMOR & CHARMS", 19, TextAnchor.MiddleLeft, new Color(1f, 0.85f, 0.35f));
            SetAnchor(glTxt.rectTransform, 0.02f, 0f, 0.98f, 1f);

            if (_gl.ItemsDb.shopGear != null)
            {
                foreach (var g in _gl.ItemsDb.shopGear)
                {
                    if (g.found && !EterniusSaveSystem.IsOwned(g.id)) continue; // still to be found
                    string id = g.id;
                    string slot = g.slot;
                    int cost = g.costCoins;
                    bool owned = EterniusSaveSystem.IsOwned(id);
                    bool equipped = save.equippedGearBySlot != null && save.equippedGearBySlot.TryGetValue(slot, out string eq) && eq == id;
                    var row = MakeRow(76f, equipped ? new Color(0.20f, 0.18f, 0.30f, 1f) : new Color(0.12f, 0.09f, 0.19f, 1f));
                    Thumbnail(row.transform, g.id, g.svgIconPath, g.rarity);
                    var t = MakeText(row.transform, "T", $"[{slot}] {g.name} ({g.rarity})", 18, TextAnchor.MiddleLeft, RarityColor(g.rarity));
                    SetAnchor(t.rectTransform, TextLeft, 0.44f, 0.76f, 0.95f);
                    var sub = MakeText(row.transform, "S", g.description, 14, TextAnchor.MiddleLeft, new Color(0.84f, 0.80f, 0.92f));
                    SetAnchor(sub.rectTransform, TextLeft, 0.05f, 0.76f, 0.46f);

                    string btnLabel = equipped ? "EQUIPPED" : (owned ? "EQUIP" : $"BUY {cost}c");
                    Color btnCol = equipped ? new Color(0.24f, 0.52f, 0.36f) : (owned ? new Color(0.36f, 0.30f, 0.56f) : (save.coins >= cost ? new Color(0.80f, 0.56f, 0.14f) : new Color(0.24f, 0.20f, 0.28f)));
                    MakeRowButton(row.transform, btnLabel, 0.79f, 0.97f, btnCol, () =>
                    {
                        if (owned) EterniusSaveSystem.EquipGear(slot, id);
                        else if (EterniusSaveSystem.BuyItem(id, cost)) EterniusSaveSystem.EquipGear(slot, id);
                        _gl.NotifyGearChanged();
                        RebuildTab();
                    });
                }
            }
        }

        private void BuildTalentsTab(EterniusSaveData save)
        {
            int avail = EterniusSaveSystem.GetAvailableTalentPoints();
            int spent = EterniusSaveSystem.GetSpentTalentPoints();

            var hdr = MakeRow(48f, new Color(0.18f, 0.12f, 0.28f, 1f));
            var hl = MakeText(hdr.transform, "H", $"HERO TALENTS   •   Available Points: {avail}   (Spent: {spent} / Level {save.level})", 19, TextAnchor.MiddleLeft, avail > 0 ? new Color(0.55f, 1f, 0.68f) : new Color(1f, 0.85f, 0.35f));
            SetAnchor(hl.rectTransform, 0.02f, 0f, 0.74f, 1f);
            MakeRowButton(hdr.transform, "Reset Points", 0.77f, 0.98f, new Color(0.45f, 0.24f, 0.24f), () =>
            {
                EterniusSaveSystem.ResetTalents();
                _gl.RecalculateStats(false);
                EterniusAudio.Instance?.PlayUiBack();
                RebuildTab();
            });

            for (int i = 0; i < EterniusTalents.All.Length; i++)
            {
                var td = EterniusTalents.All[i];
                int rank = EterniusSaveSystem.GetTalentRank(td.id);
                bool canBuy = avail > 0 && rank < td.maxRank;

                string pips = "";
                for (int r = 0; r < td.maxRank; r++) pips += r < rank ? "■" : "□";

                var row = MakeRow(66f, rank > 0 ? new Color(0.16f, 0.15f, 0.25f, 1f) : new Color(0.12f, 0.09f, 0.19f, 1f));
                var t = MakeText(row.transform, "T", $"{td.name}   [{pips}]  ({rank}/{td.maxRank})", 20, TextAnchor.MiddleLeft, rank > 0 ? new Color(1f, 0.86f, 0.40f) : Color.white);
                SetAnchor(t.rectTransform, 0.02f, 0.44f, 0.76f, 0.95f);
                var sub = MakeText(row.transform, "S", td.desc, 15, TextAnchor.MiddleLeft, new Color(0.84f, 0.80f, 0.92f));
                SetAnchor(sub.rectTransform, 0.02f, 0.05f, 0.76f, 0.46f);

                string btnLbl = rank >= td.maxRank ? "MAXED" : "+1 RANK";
                Color btnCol = rank >= td.maxRank ? new Color(0.24f, 0.52f, 0.36f) : (canBuy ? new Color(0.82f, 0.60f, 0.16f) : new Color(0.24f, 0.20f, 0.28f));
                MakeRowButton(row.transform, btnLbl, 0.79f, 0.97f, btnCol, () =>
                {
                    if (EterniusSaveSystem.TryUpgradeTalent(td.id, td.maxRank))
                    {
                        _gl.RecalculateStats(false);
                        EterniusAudio.Instance?.PlayPickup();
                        RebuildTab();
                    }
                    else
                    {
                        EterniusAudio.Instance?.PlayUiDisabled();
                    }
                });
            }
        }

        private void BuildSettingsTab()
        {
            EterniusSettings.Load();
            EterniusAudio.LoadVolumeSettings();

            Color colActive = new Color(0.84f, 0.62f, 0.18f);
            Color colIdle = new Color(0.24f, 0.19f, 0.35f);
            Color colOn = new Color(0.22f, 0.54f, 0.38f);
            Color colOff = new Color(0.38f, 0.20f, 0.26f);

            // SOUND SECTION
            var sHeader = MakeRow(40f, new Color(0.18f, 0.12f, 0.28f, 1f));
            var sl = MakeText(sHeader.transform, "H", "SOUND", 19, TextAnchor.MiddleLeft, new Color(1f, 0.85f, 0.35f));
            SetAnchor(sl.rectTransform, 0.02f, 0f, 0.6f, 1f);
            bool muted = EterniusAudio.Muted;
            MakeRowButton(sHeader.transform, muted ? "MUTED" : "SOUND ON", 0.78f, 0.98f, muted ? colOff : colOn, () =>
            {
                EterniusAudio.Instance?.SetMuted(!EterniusAudio.Muted);
                RebuildTab();
            });

            MakeSliderRow("Master Volume", EterniusAudio.MasterVolume, v =>
                EterniusAudio.Instance?.ApplyVolumeSettings(v, EterniusAudio.MusicVolume, EterniusAudio.SfxVolume));
            MakeSliderRow("Music Volume", EterniusAudio.MusicVolume, v =>
                EterniusAudio.Instance?.ApplyVolumeSettings(EterniusAudio.MasterVolume, v, EterniusAudio.SfxVolume));
            MakeSliderRow("SFX Volume", EterniusAudio.SfxVolume, v =>
                EterniusAudio.Instance?.ApplyVolumeSettings(EterniusAudio.MasterVolume, EterniusAudio.MusicVolume, v));

            // GRAPHICS SECTION
            var gHeader = MakeRow(40f, new Color(0.18f, 0.12f, 0.28f, 1f));
            var glLbl = MakeText(gHeader.transform, "H", "GRAPHICS (Lower settings run cooler on laptops)", 19, TextAnchor.MiddleLeft, new Color(1f, 0.85f, 0.35f));
            SetAnchor(glLbl.rectTransform, 0.02f, 0f, 0.98f, 1f);

            var presetRow = MakeRow(54f, new Color(0.12f, 0.09f, 0.19f, 1f));
            var pLbl = MakeText(presetRow.transform, "L", "Quality Preset:", 18, TextAnchor.MiddleLeft, Color.white);
            SetAnchor(pLbl.rectTransform, 0.02f, 0f, 0.28f, 1f);
            var presetLabels = new[] { "Low (Laptop)", "Medium", "High" };
            for (int i = 0; i < 3; i++)
            {
                var p = (GraphicsPreset)i;
                bool active = EterniusSettings.Preset == p;
                MakeRowButton(presetRow.transform, presetLabels[i], 0.30f + i * 0.23f, 0.51f + i * 0.23f, active ? colActive : colIdle, () =>
                {
                    EterniusSettings.ApplyPreset(p);
                    EterniusAudio.Instance?.PlayUiToggle(true);
                    RebuildTab();
                });
            }

            var rsRow = MakeRow(54f, new Color(0.12f, 0.09f, 0.19f, 1f));
            var rsLbl = MakeText(rsRow.transform, "L", "Resolution Scale:", 18, TextAnchor.MiddleLeft, Color.white);
            SetAnchor(rsLbl.rectTransform, 0.02f, 0f, 0.28f, 1f);
            float[] scales = { 0.65f, 0.75f, 0.85f, 1.0f };
            for (int i = 0; i < scales.Length; i++)
            {
                float sc = scales[i];
                bool active = Mathf.Abs(EterniusSettings.RenderScale - sc) < 0.04f;
                MakeRowButton(rsRow.transform, $"{Mathf.RoundToInt(sc * 100f)}%", 0.30f + i * 0.17f, 0.45f + i * 0.17f, active ? colActive : colIdle, () =>
                {
                    EterniusSettings.SetRenderScale(sc);
                    EterniusAudio.Instance?.PlayUiClick();
                    RebuildTab();
                });
            }

            var shRow = MakeRow(54f, new Color(0.12f, 0.09f, 0.19f, 1f));
            var shLbl = MakeText(shRow.transform, "L", "Shadows:", 18, TextAnchor.MiddleLeft, Color.white);
            SetAnchor(shLbl.rectTransform, 0.02f, 0f, 0.28f, 1f);
            string[] shNames = { "Off", "Low", "Med", "High" };
            for (int i = 0; i < 4; i++)
            {
                var st = (ShadowTier)i;
                bool active = EterniusSettings.Shadows == st;
                MakeRowButton(shRow.transform, shNames[i], 0.30f + i * 0.17f, 0.45f + i * 0.17f, active ? colActive : colIdle, () =>
                {
                    EterniusSettings.SetShadows(st);
                    EterniusAudio.Instance?.PlayUiClick();
                    RebuildTab();
                });
            }

            var fxRow = MakeRow(54f, new Color(0.12f, 0.09f, 0.19f, 1f));
            var fxLbl = MakeText(fxRow.transform, "L", "Visual Effects:", 18, TextAnchor.MiddleLeft, Color.white);
            SetAnchor(fxLbl.rectTransform, 0.02f, 0f, 0.28f, 1f);
            bool pp = EterniusSettings.PostProcessing;
            MakeRowButton(fxRow.transform, pp ? "Post-FX: ON" : "Post-FX: OFF", 0.30f, 0.62f, pp ? colOn : colOff, () =>
            {
                EterniusSettings.SetPostProcessing(!EterniusSettings.PostProcessing);
                EterniusAudio.Instance?.PlayUiToggle(EterniusSettings.PostProcessing);
                RebuildTab();
            });
            bool wf = EterniusSettings.WeatherEffects;
            MakeRowButton(fxRow.transform, wf ? "Weather & Mist: ON" : "Weather & Mist: OFF", 0.65f, 0.97f, wf ? colOn : colOff, () =>
            {
                EterniusSettings.SetWeatherEffects(!EterniusSettings.WeatherEffects);
                EterniusAudio.Instance?.PlayUiToggle(EterniusSettings.WeatherEffects);
                RebuildTab();
            });

            var vdRow = MakeRow(54f, new Color(0.12f, 0.09f, 0.19f, 1f));
            var vdLbl = MakeText(vdRow.transform, "L", "View Distance:", 18, TextAnchor.MiddleLeft, Color.white);
            SetAnchor(vdLbl.rectTransform, 0.02f, 0f, 0.28f, 1f);
            string[] vdNames = { "Short", "Medium", "Far" };
            for (int i = 0; i < 3; i++)
            {
                var vt = (ViewDistanceTier)i;
                bool active = EterniusSettings.ViewDistance == vt;
                MakeRowButton(vdRow.transform, vdNames[i], 0.30f + i * 0.23f, 0.51f + i * 0.23f, active ? colActive : colIdle, () =>
                {
                    EterniusSettings.SetViewDistance(vt);
                    EterniusAudio.Instance?.PlayUiClick();
                    RebuildTab();
                });
            }

            var fpsRow = MakeRow(54f, new Color(0.12f, 0.09f, 0.19f, 1f));
            var fpsLbl = MakeText(fpsRow.transform, "L", "FPS Cap (Heat):", 18, TextAnchor.MiddleLeft, Color.white);
            SetAnchor(fpsLbl.rectTransform, 0.02f, 0f, 0.28f, 1f);
            int[] fpsOpts = { 30, 45, 60, 0 };
            string[] fpsLabels = { "30 FPS", "45 FPS", "60 FPS", "Max" };
            for (int i = 0; i < fpsOpts.Length; i++)
            {
                int target = fpsOpts[i];
                bool active = EterniusSettings.TargetFps == target;
                MakeRowButton(fpsRow.transform, fpsLabels[i], 0.30f + i * 0.17f, 0.45f + i * 0.17f, active ? colActive : colIdle, () =>
                {
                    EterniusSettings.SetTargetFps(target);
                    EterniusAudio.Instance?.PlayUiClick();
                    RebuildTab();
                });
            }

            // DISPLAY SECTION
            var dHeader = MakeRow(40f, new Color(0.18f, 0.12f, 0.28f, 1f));
            var dl = MakeText(dHeader.transform, "H", "DISPLAY", 19, TextAnchor.MiddleLeft, new Color(1f, 0.85f, 0.35f));
            SetAnchor(dl.rectTransform, 0.02f, 0f, 0.98f, 1f);

            var dispRow = MakeRow(54f, new Color(0.12f, 0.09f, 0.19f, 1f));
            var dLbl = MakeText(dispRow.transform, "L", "Window & Size:", 18, TextAnchor.MiddleLeft, Color.white);
            SetAnchor(dLbl.rectTransform, 0.02f, 0f, 0.28f, 1f);
            bool fs = Screen.fullScreen;
            MakeRowButton(dispRow.transform, fs ? "Fullscreen: ON" : "Fullscreen: OFF", 0.30f, 0.62f, fs ? colOn : colIdle, () =>
            {
                EterniusSettings.ApplyDisplay(!Screen.fullScreen, EterniusSettings.ResolutionIndex);
                EterniusAudio.Instance?.PlayUiToggle(!fs);
                RebuildTab();
            });
            string resLbl = EterniusSettings.ResolutionLabels[Mathf.Clamp(EterniusSettings.ResolutionIndex, 0, EterniusSettings.ResolutionLabels.Length - 1)];
            MakeRowButton(dispRow.transform, $"Resolution: {resLbl}", 0.65f, 0.97f, colIdle, () =>
            {
                EterniusSettings.CycleResolution();
                EterniusAudio.Instance?.PlayUiClick();
                RebuildTab();
            });

            // ACTIONS ROW
            var actRow = MakeRow(58f, new Color(0.14f, 0.10f, 0.22f, 1f));
            MakeRowButton(actRow.transform, "Reset Defaults", 0.02f, 0.30f, new Color(0.45f, 0.24f, 0.24f), () =>
            {
                EterniusSettings.ResetToDefaults();
                EterniusAudio.Instance?.PlayUiBack();
                RebuildTab();
            });
            if (Application.CanStreamedLevelBeLoaded("StartMenu"))
            {
                MakeRowButton(actRow.transform, "Main Menu", 0.70f, 0.98f, new Color(0.32f, 0.24f, 0.52f), () =>
                {
                    EterniusAudio.Instance?.PlayUiConfirm();
                    SetOpen(false);
                    Time.timeScale = 1f;
                    EterniusCombatTarget.ActiveTargets.Clear();
                    SceneManager.LoadScene("StartMenu");
                });
            }
        }

        private void MakeSliderRow(string label, float initialValue, System.Action<float> onChanged)
        {
            var row = MakeRow(52f, new Color(0.12f, 0.09f, 0.19f, 1f));
            var lbl = MakeText(row.transform, "Label", label, 18, TextAnchor.MiddleLeft, Color.white);
            SetAnchor(lbl.rectTransform, 0.02f, 0f, 0.28f, 1f);

            var sliderGo = new GameObject("Slider");
            sliderGo.transform.SetParent(row.transform, false);
            var slRt = sliderGo.AddComponent<RectTransform>();
            SetAnchor(slRt, 0.30f, 0.28f, 0.87f, 0.72f);

            var bg = new GameObject("Background");
            bg.transform.SetParent(sliderGo.transform, false);
            var bgRt = bg.AddComponent<RectTransform>();
            SetAnchor(bgRt, 0f, 0f, 1f, 1f);
            bg.AddComponent<Image>().color = new Color(0.06f, 0.05f, 0.12f, 1f);

            var fillArea = new GameObject("Fill Area");
            fillArea.transform.SetParent(sliderGo.transform, false);
            var faRt = fillArea.AddComponent<RectTransform>();
            SetAnchor(faRt, 0f, 0f, 1f, 1f);
            faRt.offsetMin = new Vector2(2f, 2f);
            faRt.offsetMax = new Vector2(-2f, -2f);

            var fill = new GameObject("Fill");
            fill.transform.SetParent(fillArea.transform, false);
            var fRt = fill.AddComponent<RectTransform>();
            SetAnchor(fRt, 0f, 0f, 1f, 1f);
            fill.AddComponent<Image>().color = new Color(0.84f, 0.62f, 0.18f, 1f);

            var handleArea = new GameObject("Handle Slide Area");
            handleArea.transform.SetParent(sliderGo.transform, false);
            SetAnchor(handleArea.AddComponent<RectTransform>(), 0f, 0f, 1f, 1f);

            var handle = new GameObject("Handle");
            handle.transform.SetParent(handleArea.transform, false);
            var hRt = handle.AddComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(18f, 28f);
            var hImg = handle.AddComponent<Image>();
            hImg.color = new Color(1f, 0.89f, 0.56f, 1f);

            var valTxt = MakeText(row.transform, "Value", $"{Mathf.RoundToInt(initialValue * 100f)}%", 18, TextAnchor.MiddleRight, new Color(1f, 0.86f, 0.38f));
            SetAnchor(valTxt.rectTransform, 0.89f, 0f, 0.98f, 1f);

            var slider = sliderGo.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.fillRect = fRt;
            slider.handleRect = hRt;
            slider.targetGraphic = hImg;
            slider.value = Mathf.Clamp01(initialValue);
            slider.onValueChanged.AddListener(v =>
            {
                valTxt.text = $"{Mathf.RoundToInt(v * 100f)}%";
                onChanged?.Invoke(v);
            });
        }

        private static Color RarityColor(string rarity)
        {
            return (rarity ?? "").ToLowerInvariant() switch
            {
                "legendary" => new Color(1f, 0.72f, 0.20f),
                "epic" => new Color(0.82f, 0.48f, 1f),
                "rare" => new Color(0.45f, 0.78f, 1f),
                _ => new Color(0.92f, 0.90f, 0.96f),
            };
        }

        private GameObject MakeRow(float height, Color color)
        {
            var go = new GameObject("Row");
            go.transform.SetParent(_contentRoot, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(0f, height);
            var le = go.AddComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;
            go.AddComponent<Image>().color = color;
            var line = go.AddComponent<Outline>(); // a thin gold edge
            line.effectColor = new Color(0.78f, 0.58f, 0.26f, 0.35f);
            line.effectDistance = new Vector2(1f, -1f);
            return go;
        }

        // The start menu's gold frame, washed with the button's own colour.
        private static void Gild(GameObject go, Color colour, float thin)
        {
            var sprite = Resources.Load<Sprite>("UI/StartMenu/ui_button_normal");
            if (sprite == null) return;
            go.GetComponent<Image>().color = Color.clear; // still takes the click
            var frame = new GameObject("Frame");
            frame.transform.SetParent(go.transform, false);
            var rt = frame.AddComponent<RectTransform>();
            SetAnchor(rt, 0f, 0f, 1f, 1f);
            rt.offsetMin = new Vector2(-15f, -7f); // the picture has clear space round it
            rt.offsetMax = new Vector2(15f, 7f);
            var img = frame.AddComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = thin;
            img.raycastTarget = false;
            go.GetComponent<Button>().targetGraphic = img;
            var wash = new GameObject("Wash");
            wash.transform.SetParent(frame.transform, false);
            var w = wash.AddComponent<RectTransform>();
            SetAnchor(w, 0f, 0f, 1f, 1f);
            w.offsetMin = new Vector2(27f, 14f);
            w.offsetMax = new Vector2(-27f, -14f);
            var fill = wash.AddComponent<Image>();
            fill.color = new Color(colour.r, colour.g, colour.b, 0.62f);
            fill.raycastTarget = false;
        }

        private void MakeRowButton(Transform parent, string label, float xMin, float xMax, Color color, System.Action onClick)
        {
            var go = new GameObject(label);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            SetAnchor(rt, xMin, 0.15f, xMax, 0.85f);
            go.AddComponent<Image>().color = color;
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            Gild(go, color, 3.4f);
            if (label == "LOCKED")
            {
                btn.interactable = false;
                btn.targetGraphic.color = new Color(0.42f, 0.42f, 0.46f);
            }
            var txt = MakeText(go.transform, "Lbl", label, 16, TextAnchor.MiddleCenter, label == "LOCKED" ? new Color(0.55f, 0.53f, 0.6f) : Color.white);
            SetAnchor(txt.rectTransform, 0f, 0f, 1f, 1f);
        }

        private void MakeButton(Transform parent, string label, Vector2 pos, Vector2 size, Color color, Color textColor, System.Action onClick)
        {
            var go = MakeRect(parent, label, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size, color);
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            Gild(go, color, 3.4f);
            var txt = MakeText(go.transform, "Lbl", label, 17, TextAnchor.MiddleCenter, textColor);
            SetAnchor(txt.rectTransform, 0f, 0f, 1f, 1f);
        }

        private GameObject MakeRect(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            go.AddComponent<Image>().color = color;
            return go;
        }

        private Text MakeText(Transform parent, string name, string content, int size, TextAnchor align, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var t = go.AddComponent<Text>();
            t.raycastTarget = false;
            t.font = _font;
            t.text = content;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private static void SetAnchor(RectTransform rt, float xMin, float yMin, float xMax, float yMax)
        {
            rt.anchorMin = new Vector2(xMin, yMin);
            rt.anchorMax = new Vector2(xMax, yMax);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
