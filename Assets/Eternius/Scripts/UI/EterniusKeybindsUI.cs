using Eternius.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Eternius.UI
{
    /// <summary>The key screen (K): click a row, press the new key. The game waits while it is open.</summary>
    public class EterniusKeybindsUI : MonoBehaviour
    {
        private static readonly Color Gold = new Color(0.90f, 0.75f, 0.42f);
        private GameObject _root;
        private Font _font;
        private Text[] _values;
        private Text _help;
        private int _waiting = -1;
        private bool _pausedBefore;
        private bool _close;

        private const string Help = "Click a key to change it. Backspace cancels.";

        public void Toggle()
        {
            if (_root == null) Build();
            if (_root.activeSelf) { _close = true; return; }
            _root.SetActive(true);
            EterniusKeys.PanelOpen = true;
            var game = Eternius.Gameplay.EterniusGameLoop.Instance;
            _pausedBefore = game != null && game.IsPaused;
            game?.SetPaused(true);
            _waiting = -1;
            _help.text = Help;
            Refresh();
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            bool open = _root != null && _root.activeSelf;
            if (!open)
            {
                if (kb.kKey.wasPressedThisFrame && !EterniusKeys.PanelOpen) Toggle();
                return;
            }
            if (_waiting < 0)
            {
                if (kb.kKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame) _close = true;
                return;
            }
            if (kb.backspaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame) { _waiting = -1; _help.text = Help; Refresh(); return; }
            foreach (var key in kb.allKeys)
            {
                if (key == null || !key.wasPressedThisFrame) continue;
                if (EterniusKeys.Set((EterniusKeys.Act)_waiting, key.keyCode)) { _waiting = -1; _help.text = Help; Refresh(); }
                else _help.text = "That key is used by the game. Press another.";
                break;
            }
        }

        // closed at the end of the frame, so the same key press does not also reach the game
        private void LateUpdate()
        {
            if (!_close) return;
            _close = false;
            _root.SetActive(false);
            EterniusKeys.PanelOpen = false;
            Eternius.Gameplay.EterniusGameLoop.Instance?.SetPaused(_pausedBefore);
        }

        private void OnDestroy()
        {
            if (!EterniusKeys.PanelOpen) return;
            EterniusKeys.PanelOpen = false;
            Eternius.Gameplay.EterniusGameLoop.Instance?.SetPaused(_pausedBefore);
        }

        private void Refresh()
        {
            for (int i = 0; i < _values.Length; i++)
                _values[i].text = i == _waiting ? "press a key" : EterniusKeys.Label((EterniusKeys.Act)i);
        }

        private void Build()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvasGo = new GameObject("KeybindsCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            int count = EterniusKeys.Names.Length;
            int rows = (count + 1) / 2;
            var shade = Box(canvasGo.transform, "Shade", Vector2.zero, new Vector2(8000f, 8000f), new Color(0f, 0f, 0f, 0.35f)); // stops clicks going through
            var panel = Box(shade.transform, "Panel", Vector2.zero, new Vector2(880f, 160f + rows * 50f), new Color(0.06f, 0.045f, 0.08f, 0.97f));
            var outline = panel.AddComponent<Outline>();
            outline.effectColor = Gold;
            outline.effectDistance = new Vector2(2f, -2f);
            float top = (160f + rows * 50f) * 0.5f;

            Label(panel.transform, "KEYS", 32, Gold, TextAnchor.MiddleCenter, new Vector2(0f, top - 34f), new Vector2(600f, 44f));
            _help = Label(panel.transform, Help, 18, Color.white, TextAnchor.MiddleCenter, new Vector2(0f, top - 72f), new Vector2(820f, 30f));

            _values = new Text[count];
            for (int i = 0; i < count; i++)
            {
                int index = i;
                float x = i < rows ? -215f : 215f;
                float y = top - 115f - (i % rows) * 50f;
                Label(panel.transform, EterniusKeys.Names[i], 20, Color.white, TextAnchor.MiddleLeft, new Vector2(x - 55f, y), new Vector2(240f, 40f));
                var button = Box(panel.transform, "Key_" + i, new Vector2(x + 130f, y), new Vector2(130f, 40f), new Color(0.17f, 0.13f, 0.22f, 1f));
                button.AddComponent<Button>().onClick.AddListener(() => { _waiting = index; Refresh(); });
                _values[i] = Label(button.transform, "", 19, Gold, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(130f, 40f));
            }

            var reset = Box(panel.transform, "Reset", new Vector2(-120f, -top + 34f), new Vector2(200f, 44f), new Color(0.17f, 0.13f, 0.22f, 1f));
            reset.AddComponent<Button>().onClick.AddListener(() => { EterniusKeys.ResetAll(); _waiting = -1; Refresh(); });
            Label(reset.transform, "RESET ALL", 18, Gold, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(200f, 44f));
            var done = Box(panel.transform, "Done", new Vector2(120f, -top + 34f), new Vector2(200f, 44f), new Color(0.26f, 0.45f, 0.30f, 1f));
            done.AddComponent<Button>().onClick.AddListener(() => _close = true);
            Label(done.transform, "DONE", 18, Color.white, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(200f, 44f));

            _root = shade;
            _root.SetActive(false);
        }

        private static GameObject Box(Transform parent, string name, Vector2 at, Vector2 size, Color colour)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchoredPosition = at;
            rt.sizeDelta = size;
            go.AddComponent<Image>().color = colour;
            return go;
        }

        private Text Label(Transform parent, string content, int size, Color colour, TextAnchor align, Vector2 at, Vector2 area)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchoredPosition = at;
            rt.sizeDelta = area;
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.text = content;
            t.fontSize = size;
            t.color = colour;
            t.alignment = align;
            t.raycastTarget = false;
            return t;
        }
    }
}
