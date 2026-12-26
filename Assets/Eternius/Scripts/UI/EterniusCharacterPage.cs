using System.Collections.Generic;
using System.Linq;
using Eternius.Core;
using Eternius.Data;
using Eternius.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Eternius.UI
{
    /// <summary>The character page (C): the hero stands in the middle holding what they have equipped, with everything they
    /// own beside them. The other classes can be looked at here, and played as, too. The game waits while it is open.</summary>
    public class EterniusCharacterPage : MonoBehaviour
    {
        private static readonly Color Gold = new Color(1f, 0.85f, 0.42f), Pale = new Color(0.88f, 0.84f, 0.94f), Slate = new Color(0.10f, 0.08f, 0.16f, 0.94f);
        private static readonly Color Purple = new Color(0.36f, 0.27f, 0.58f), Green = new Color(0.24f, 0.52f, 0.36f), Amber = new Color(0.80f, 0.56f, 0.14f);
        private static readonly string[] Slots = { "Head", "Body", "Feet", "Charm" };
        private static readonly Vector3 Stage = new Vector3(0f, 6000f, 0f); // far above every level

        public static EterniusCharacterPage Instance { get; private set; }

        private EterniusGameLoop _game;
        private Font _font;
        private GameObject _root, _model, _studio;
        private Transform _slots, _classes, _list;
        private ScrollRect _scroll;
        private Text _name, _role, _stats, _note;
        private Camera _camera;
        private RenderTexture _picture;
        private Animation _moves;
        private Transform _bow;
        private bool _pausedBefore, _close;
        private float _turn = 20f;
        private string _hero, _figure, _filter = "Weapon";

        public bool IsOpen => _root != null && _root.activeSelf;

        private void Awake() => Instance = this;

        public void Toggle()
        {
            if (IsOpen) { _close = true; return; }
            _game = EterniusGameLoop.Instance;
            if (_game == null || _game.ItemsDb == null || _game.HeroesDb == null) return;
            if (_root == null) Build();
            _root.SetActive(true);
            EterniusKeys.PanelOpen = true;
            _pausedBefore = _game.IsPaused;
            _game.SetPaused(true);
            var save = EterniusSaveSystem.Current;
            _hero = _game.HeroesDb.heroes.Any(h => h.id == save.selectedHeroId && h.isClass) ? save.selectedHeroId : "class_warrior";
            _figure = save.figure == "female" ? "female" : "male";
            _filter = "Weapon";
            _turn = 20f;
            Refresh();
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (!IsOpen)
            {
                if (kb.cKey.wasPressedThisFrame && !EterniusKeys.PanelOpen && !EterniusKeys.Uses(Key.C)) Toggle();
                return;
            }
            if (kb.cKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame) _close = true;
            if (_model == null) return;
            _model.transform.rotation = Quaternion.Euler(0f, 180f + _turn, 0f);
            var idle = _moves != null ? _moves["idle"] : null; // the game's clock is stopped, so they breathe by the real one
            if (idle == null) return;
            idle.enabled = true;
            idle.weight = 1f;
            idle.time = Mathf.Repeat(Time.unscaledTime, idle.length);
            _moves.Sample();
            if (_bow != null) _bow.rotation = Quaternion.LookRotation(Quaternion.AngleAxis(8f, _model.transform.forward) * Vector3.up, _model.transform.forward); // kept upright, as in the level
        }

        // closed at the end of the frame, so the same key press does not also reach the game
        private void LateUpdate()
        {
            if (_close) Close();
        }

        private void Close()
        {
            _close = false;
            _root.SetActive(false);
            ClearModel();
            if (_studio != null) _studio.SetActive(false);
            EterniusKeys.PanelOpen = false;
            if (_game != null) _game.SetPaused(_pausedBefore);
        }

        private void OnDestroy()
        {
            if (IsOpen) { EterniusKeys.PanelOpen = false; if (_game != null) _game.SetPaused(_pausedBefore); }
            ClearModel();
            if (_studio != null) Destroy(_studio);
            if (_picture != null) { _picture.Release(); Destroy(_picture); }
            if (Instance == this) Instance = null;
        }

        // ---- what is on the page ----

        private bool Mine => _hero == EterniusSaveSystem.Current.selectedHeroId && _figure == (EterniusSaveSystem.Current.figure == "female" ? "female" : "male");
        private bool MyClass => _hero == EterniusSaveSystem.Current.selectedHeroId;
        private HeroData Who => _game.HeroesDb.heroes.Find(h => h.id == _hero);
        private bool Fits(ShopWeaponItem w) => string.IsNullOrEmpty(w.fits) || w.fits == Who.weapon;

        // What this class would be holding: a weapon made for someone else goes back to their own.
        private ShopWeaponItem Weapon()
        {
            var all = _game.ItemsDb.shopWeapons;
            return all.Find(w => w.id == EterniusSaveSystem.Current.equippedWeaponId && EterniusSaveSystem.IsOwned(w.id) && Fits(w)) ?? all[0];
        }

        private void Refresh()
        {
            var save = EterniusSaveSystem.Current;
            var who = Who;
            _name.text = who.displayName;
            _role.text = $"{who.role}   •   Level {save.level}   •   {save.coins} coins";
            BuildClasses(who);
            BuildSlots(save);
            BuildList(save);
            BuildStats(who);
            ShowModel(who);
        }

        private void BuildClasses(HeroData who)
        {
            Empty(_classes);
            var classes = _game.HeroesDb.heroes.FindAll(h => h.isClass);
            for (int i = 0; i < classes.Count; i++)
            {
                var h = classes[i];
                float x = i / (float)classes.Count;
                Button(_classes, h.displayName, x + 0.008f, 0.54f, x + 1f / classes.Count - 0.008f, 1f, h.id == _hero ? Amber : Purple, 18, () => { _hero = h.id; Refresh(); });
            }
            Button(_classes, "Man", 0.008f, 0f, 0.242f, 0.46f, _figure == "male" ? Amber : Purple, 17, () => { _figure = "male"; Refresh(); });
            Button(_classes, "Woman", 0.258f, 0f, 0.492f, 0.46f, _figure == "female" ? Amber : Purple, 17, () => { _figure = "female"; Refresh(); });
            if (Mine) Label(_classes, "You are playing this hero", 0.51f, 0f, 1f, 0.46f, 17, TextAnchor.MiddleCenter, new Color(0.55f, 1f, 0.68f));
            else Button(_classes, "Play as this hero", 0.508f, 0f, 0.992f, 0.46f, Green, 19, Play);
        }

        private void Play()
        {
            EterniusClasses.SetFigure(_figure);
            EterniusSessionConfig.SelectHero(_hero);
            _pausedBefore = false;
            Close();
            _game.RestartRun();
        }

        private void BuildSlots(EterniusSaveData save)
        {
            Empty(_slots);
            for (int i = 0; i <= Slots.Length; i++)
            {
                string slot = i == 0 ? "Weapon" : Slots[i - 1];
                float top = 1f - i * 0.2f;
                string title = "Empty", id = null, shape = null, rarity = "Common";
                if (i == 0)
                {
                    var w = Weapon();
                    title = w.id == "plain" ? "Your own " + Who.weapon.ToLowerInvariant() : w.name;
                    id = w.id; shape = w.svgIconPath; rarity = w.rarity;
                }
                else if (save.equippedGearBySlot != null && save.equippedGearBySlot.TryGetValue(slot, out string on) && !string.IsNullOrEmpty(on))
                {
                    var g = _game.ItemsDb.shopGear.Find(x => x.id == on);
                    if (g != null) { title = g.name; id = g.id; shape = g.svgIconPath; rarity = g.rarity; }
                }
                var card = Panel(_slots, slot, 0f, top - 0.188f, 1f, top, slot == _filter ? new Color(0.27f, 0.20f, 0.40f, 0.98f) : Slate);
                Edge(card, id != null ? Rarity(rarity) : new Color(0.5f, 0.45f, 0.6f), slot == _filter ? 2f : 1f);
                if (id != null) Picture(card.transform, id, shape, rarity, 10f, 84f);
                Label(card.transform, slot.ToUpperInvariant(), 0.31f, 0.60f, 0.98f, 0.92f, 15, TextAnchor.MiddleLeft, Gold);
                Label(card.transform, title, 0.31f, 0.06f, 0.98f, 0.64f, 17, TextAnchor.UpperLeft, id != null ? Rarity(rarity) : new Color(0.6f, 0.56f, 0.68f));
                Click(card, () => { _filter = slot; Refresh(); _scroll.verticalNormalizedPosition = 1f; });
            }
        }

        private void BuildList(EterniusSaveData save)
        {
            Empty(_list);
            int shown = 0;
            if (_filter == "Weapon")
            {
                foreach (var w in _game.ItemsDb.shopWeapons.Where(w => EterniusSaveSystem.IsOwned(w.id) && Fits(w)))
                {
                    string id = w.id;
                    Item(w.id, w.svgIconPath, w.rarity, id == "plain" ? "Your own " + Who.weapon.ToLowerInvariant() : w.name, Does(w), Weapon().id == id, () => EterniusSaveSystem.EquipWeapon(id));
                    shown++;
                }
                _note.text = shown > 1 ? "Click a weapon to equip it" : "Beat bosses, open rare chests or visit the Shop for more weapons";
                return;
            }
            string slot = _filter;
            foreach (var g in _game.ItemsDb.shopGear.Where(g => g.slot == slot && EterniusSaveSystem.IsOwned(g.id)))
            {
                string id = g.id;
                bool on = save.equippedGearBySlot != null && save.equippedGearBySlot.TryGetValue(slot, out string eq) && eq == id;
                Item(g.id, g.svgIconPath, g.rarity, g.name, g.description, on, () => EterniusSaveSystem.EquipGear(slot, on ? null : id));
                shown++;
            }
            _note.text = shown > 0 ? "Click to equip. Click again to take it off" : $"You have nothing for this slot yet. The Shop sells {slot.ToLowerInvariant()} items";
        }

        private static string Does(ShopWeaponItem w)
        {
            var m = w.modifiers;
            if (m == null) return w.description;
            var parts = new List<string>();
            int hit = Mathf.RoundToInt((m.damageMult - 1f) * 100f), fast = Mathf.RoundToInt((1f / Mathf.Max(0.1f, m.rateMult) - 1f) * 100f), far = Mathf.RoundToInt((m.rangeMult - 1f) * 100f);
            if (hit != 0) parts.Add($"{hit:+0;-0}% damage");
            if (fast != 0) parts.Add($"{fast:+0;-0}% attack speed");
            if (far != 0) parts.Add($"{far:+0;-0}% reach");
            if (m.extraShots > 0) parts.Add($"{m.extraShots} more shot{(m.extraShots > 1 ? "s" : "")}");
            if (m.pierce) parts.Add("goes through enemies");
            if (m.blastRadiusMeters > 0f) parts.Add("explodes");
            return parts.Count > 0 ? string.Join(", ", parts) : "The weapon you started with";
        }

        private void Item(string id, string shape, string rarity, string title, string does, bool on, System.Action put)
        {
            var row = Panel(_list, id, 0f, 0f, 1f, 1f, on ? new Color(0.17f, 0.27f, 0.24f, 0.98f) : Slate);
            var size = row.AddComponent<LayoutElement>();
            size.minHeight = size.preferredHeight = 96f;
            Edge(row, Rarity(rarity), on ? 2f : 1f);
            Picture(row.transform, id, shape, rarity, 8f, 80f);
            Label(row.transform, title, 0.21f, 0.50f, 0.98f, 0.94f, 19, TextAnchor.MiddleLeft, Rarity(rarity));
            Label(row.transform, does, 0.21f, 0.06f, 0.78f, 0.54f, 15, TextAnchor.UpperLeft, Pale);
            Label(row.transform, on ? "EQUIPPED" : "EQUIP", 0.76f, 0.08f, 0.97f, 0.46f, 15, TextAnchor.MiddleRight, on ? new Color(0.55f, 1f, 0.68f) : Gold);
            Click(row, () =>
            {
                put();
                EterniusAudio.Instance?.PlayUiConfirm();
                _game.NotifyGearChanged();
                Refresh();
            });
        }

        private void BuildStats(HeroData who)
        {
            if (!MyClass) { _stats.text = $"{who.powerSummary}"; return; }
            var hero = EterniusHeroController.Instance;
            float power = hero != null ? hero.DamageMult : 1f;
            int Gear(string stat) => EterniusSaveSystem.GetGearStatCount(stat, _game.ItemsDb);
            _stats.text = $"Health  <color=#ffffff>{Mathf.RoundToInt(_game.MaxHp)}</color>      Damage  <color=#ffffff>x{power:0.0}</color>      Armour  <color=#ffffff>{Gear("hide")}</color>      Speed  <color=#ffffff>+{Gear("feet")}</color>";
        }

        // ---- the hero in the middle ----

        private void ShowModel(HeroData who)
        {
            ClearModel();
            _studio.SetActive(true);
            var catalog = EterniusHeroController.Instance?.catalog;
            var save = EterniusSaveSystem.Current;
            string wasHero = save.selectedHeroId, wasFigure = save.figure; // the model and grip are looked up by who is chosen
            try
            {
                save.selectedHeroId = _hero;
                save.figure = _figure;
                var made = catalog != null ? catalog.GetPrefab(EterniusBodies.HeroModel(_hero)) : null;
                if (made == null) return;
                _model = Instantiate(made, Stage, Quaternion.Euler(0f, 180f + _turn, 0f));
                _model.name = "CharacterPageHero";
                _model.transform.localScale = Vector3.one * 2.05f;
                _moves = _model.GetComponentInChildren<Animation>();
                if (_moves != null) { _moves.playAutomatically = false; _moves.Stop(); _moves.cullingType = AnimationCullingType.AlwaysAnimate; }
                EterniusClasses.GiveWeapon(_model, who, Weapon().model);
                // the fighting poses belong to the hero in the level
                foreach (var arm in _model.GetComponentsInChildren<EterniusBladeArm>()) arm.enabled = false;
                foreach (var arm in _model.GetComponentsInChildren<EterniusBowArm>()) { arm.enabled = false; _bow = arm.transform; }
                foreach (var trail in _model.GetComponentsInChildren<TrailRenderer>()) trail.enabled = false;
            }
            finally
            {
                save.selectedHeroId = wasHero;
                save.figure = wasFigure;
            }
        }

        private void ClearModel()
        {
            if (_model != null) { _model.SetActive(false); Destroy(_model); }
            _model = null;
            _moves = null;
            _bow = null;
        }

        private void BuildStudio()
        {
            _studio = new GameObject("CharacterPageStudio");
            _studio.transform.position = Stage;
            _picture = new RenderTexture(900, 1080, 24) { antiAliasing = 4 };
            _camera = new GameObject("Camera").AddComponent<Camera>();
            _camera.transform.SetParent(_studio.transform, false);
            _camera.transform.localPosition = new Vector3(0f, 1.2f, -6f);
            _camera.transform.localRotation = Quaternion.Euler(1.5f, 0f, 0f);
            _camera.fieldOfView = 27f;
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = 14f;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.055f, 0.045f, 0.095f, 1f);
            _camera.targetTexture = _picture;
            Lamp(new Vector3(-1.9f, 2.9f, -2.6f), new Color(1f, 0.90f, 0.76f), 16f);
            Lamp(new Vector3(2.2f, 1.6f, -2.2f), new Color(0.62f, 0.72f, 1f), 8f);
            Lamp(new Vector3(0.6f, 2.8f, 2.4f), new Color(0.80f, 0.56f, 1f), 18f);
            // a round stone to stand on
            var stand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(stand.GetComponent<Collider>());
            stand.transform.SetParent(_studio.transform, false);
            stand.transform.localPosition = new Vector3(0f, -0.09f, 0f);
            stand.transform.localScale = new Vector3(2.1f, 0.09f, 2.1f);
            var stone = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            stone.SetColor("_BaseColor", new Color(0.20f, 0.17f, 0.27f));
            stone.SetFloat("_Smoothness", 0.35f);
            stand.GetComponent<Renderer>().material = stone;
        }

        private void Lamp(Vector3 at, Color colour, float strength)
        {
            var lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.transform.SetParent(_studio.transform, false);
            lamp.transform.localPosition = at;
            lamp.type = LightType.Point;
            lamp.range = 9f;
            lamp.color = colour;
            lamp.intensity = strength;
        }

        // ---- building the page ----

        private void Build()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildStudio();
            _root = new GameObject("CharacterPageCanvas");
            _root.transform.SetParent(transform, false);
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            var scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            _root.AddComponent<GraphicRaycaster>();

            Panel(_root.transform, "Dim", 0f, 0f, 1f, 1f, new Color(0.03f, 0.02f, 0.07f, 0.94f));
            var page = Box(_root.transform, "Page", new Vector2(1640f, 960f));
            var frame = Panel(page, "Frame", 0f, 0f, 1f, 1f, Color.white).GetComponent<Image>();
            frame.sprite = Resources.Load<Sprite>("UI/StartMenu/ui_panel_frame");
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = 1.5f;

            _name = Label(page, "", 0.30f, 0.885f, 0.64f, 0.945f, 40, TextAnchor.MiddleCenter, Gold);
            _role = Label(page, "", 0.30f, 0.85f, 0.64f, 0.885f, 18, TextAnchor.MiddleCenter, Pale);
            Label(page, "WEARING", 0.065f, 0.865f, 0.28f, 0.915f, 22, TextAnchor.MiddleLeft, Gold);
            Label(page, "YOUR ITEMS", 0.665f, 0.865f, 0.86f, 0.915f, 22, TextAnchor.MiddleLeft, Gold);
            Button(page, "Close (C)", 0.85f, 0.87f, 0.94f, 0.92f, new Color(0.45f, 0.18f, 0.24f), 16, () => _close = true);

            _slots = Panel(page, "Slots", 0.065f, 0.21f, 0.285f, 0.855f, Color.clear).transform;

            var view = new GameObject("Hero", typeof(RectTransform)).AddComponent<RawImage>();
            view.transform.SetParent(page, false);
            Place(view.rectTransform, 0.30f, 0.21f, 0.65f, 0.845f);
            view.texture = _picture;
            view.uvRect = new Rect(0f, 0f, 1f, 1f);
            var shape = view.gameObject.AddComponent<AspectRatioFitter>();
            shape.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            shape.aspectRatio = 900f / 1080f;
            view.gameObject.AddComponent<Spin>().Page = this;
            // the fitter fills its parent, so the picture needs one of its own
            var holder = Panel(page, "HeroHolder", 0.30f, 0.245f, 0.65f, 0.845f, Color.clear);
            holder.GetComponent<Image>().raycastTarget = false;
            view.transform.SetParent(holder.transform, false);
            Label(page, "Drag to turn", 0.30f, 0.215f, 0.65f, 0.245f, 15, TextAnchor.MiddleCenter, new Color(0.62f, 0.58f, 0.72f));

            var window = Panel(page, "List", 0.665f, 0.26f, 0.94f, 0.855f, new Color(0.05f, 0.04f, 0.09f, 0.55f));
            window.AddComponent<RectMask2D>();
            _scroll = window.AddComponent<ScrollRect>();
            _scroll.horizontal = false;
            _scroll.scrollSensitivity = 30f;
            var content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(window.transform, false);
            var rect = (RectTransform)content.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = Vector2.zero;
            var stack = content.AddComponent<VerticalLayoutGroup>();
            stack.padding = new RectOffset(8, 8, 8, 8);
            stack.spacing = 8f;
            stack.childControlWidth = stack.childControlHeight = true;
            stack.childForceExpandHeight = false;
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _scroll.viewport = (RectTransform)window.transform;
            _scroll.content = rect;
            _list = content.transform;
            _note = Label(page, "", 0.665f, 0.205f, 0.94f, 0.255f, 15, TextAnchor.MiddleCenter, Pale);

            _classes = Panel(page, "Classes", 0.30f, 0.065f, 0.65f, 0.20f, Color.clear).transform;
            _stats = Label(page, "", 0.665f, 0.07f, 0.94f, 0.19f, 18, TextAnchor.MiddleCenter, Gold);
            Label(page, "Click a slot to see what you have for it", 0.065f, 0.11f, 0.285f, 0.19f, 15, TextAnchor.MiddleCenter, Pale);
            _root.SetActive(false);
        }

        private class Spin : MonoBehaviour, IDragHandler
        {
            public EterniusCharacterPage Page;
            public void OnDrag(PointerEventData e) => Page._turn -= e.delta.x * 0.5f;
        }

        private static void Empty(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i).gameObject;
                child.SetActive(false); // gone from the layout now, not at the end of the frame
                Destroy(child);
            }
        }

        private static Color Rarity(string rarity) => (rarity ?? "").ToLowerInvariant() switch
        {
            "legendary" => new Color(1f, 0.72f, 0.20f),
            "epic" => new Color(0.82f, 0.48f, 1f),
            "rare" => new Color(0.45f, 0.78f, 1f),
            _ => new Color(0.92f, 0.90f, 0.96f),
        };

        private static void Place(RectTransform rect, float x0, float y0, float x1, float y1)
        {
            rect.anchorMin = new Vector2(x0, y0);
            rect.anchorMax = new Vector2(x1, y1);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static Transform Box(Transform parent, string name, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            ((RectTransform)go.transform).sizeDelta = size;
            return go.transform;
        }

        private static GameObject Panel(Transform parent, string name, float x0, float y0, float x1, float y1, Color colour)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, x0, y0, x1, y1);
            go.AddComponent<Image>().color = colour;
            return go;
        }

        private static void Edge(GameObject go, Color colour, float wide)
        {
            var line = go.AddComponent<Outline>();
            line.effectColor = new Color(colour.r, colour.g, colour.b, wide > 1f ? 0.95f : 0.45f);
            line.effectDistance = new Vector2(wide, -wide);
        }

        private static void Picture(Transform parent, string id, string shape, string rarity, float left, float size)
        {
            var go = new GameObject("Picture", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(left, 0f);
            rect.sizeDelta = new Vector2(size, size);
            var image = go.AddComponent<Image>();
            image.sprite = EterniusItemIcons.Get(id, shape, rarity);
            image.preserveAspect = true;
            image.raycastTarget = false;
        }

        private Text Label(Transform parent, string words, float x0, float y0, float x1, float y1, int size, TextAnchor align, Color colour)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, x0, y0, x1, y1);
            var text = go.AddComponent<Text>();
            text.font = _font;
            text.text = words;
            text.fontSize = size;
            text.alignment = align;
            text.color = colour;
            text.raycastTarget = false;
            text.supportRichText = true;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static void Click(GameObject go, System.Action then)
        {
            var button = go.AddComponent<UnityEngine.UI.Button>();
            var tint = button.colors;
            tint.highlightedColor = new Color(1.25f, 1.2f, 1.35f, 1f);
            tint.fadeDuration = 0.05f;
            button.colors = tint;
            button.onClick.AddListener(() => then());
        }

        private void Button(Transform parent, string words, float x0, float y0, float x1, float y1, Color colour, int size, System.Action then)
        {
            var go = Panel(parent, words, x0, y0, x1, y1, new Color(colour.r, colour.g, colour.b, 0.92f));
            Edge(go, Gold, 1f);
            Click(go, () => { EterniusAudio.Instance?.PlayUiClick(); then(); });
            Label(go.transform, words, 0f, 0f, 1f, 1f, size, TextAnchor.MiddleCenter, Color.white);
        }
    }
}
