using System.Collections;
using Eternius.Gameplay;
using Eternius.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eternius.UI
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class EterniusVictorySummary : MonoBehaviour
    {
        private static bool _hooked;
        private static EterniusVictorySummary _instance;

        private float _elapsed;
        private int _kills;
        private float _damageTaken;
        private bool _shown;

        private GameObject _overlay;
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
            if (sceneName == "StartMenu" || sceneName == "OpenWorld" || _instance != null) return;
            var go = new GameObject("EterniusVictorySummary");
            _instance = go.AddComponent<EterniusVictorySummary>();
        }

        private void Awake()
        {
            _instance = this;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private void OnEnable()
        {
            EterniusCombatTarget.AnyTargetDied += HandleKill;
            EterniusGameLoop.PlayerDamaged += HandleDamageTaken;
            StartCoroutine(WaitForGameLoop());
        }

        private void OnDisable()
        {
            EterniusCombatTarget.AnyTargetDied -= HandleKill;
            EterniusGameLoop.PlayerDamaged -= HandleDamageTaken;
            if (EterniusGameLoop.Instance != null)
                EterniusGameLoop.Instance.StateChanged -= HandleStateChanged;
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private IEnumerator WaitForGameLoop()
        {
            while (EterniusGameLoop.Instance == null) yield return null;
            EterniusGameLoop.Instance.StateChanged += HandleStateChanged;
        }

        private void Update()
        {
            var gl = EterniusGameLoop.Instance;
            if (gl != null && gl.State == RunState.Running && !gl.IsPaused)
                _elapsed += Time.deltaTime;
        }

        private void HandleKill(EterniusCombatTarget t) => _kills++;
        private void HandleDamageTaken(float dmg, bool shielded) => _damageTaken += dmg;

        private void HandleStateChanged(RunState state)
        {
            if (state == RunState.Won && !_shown)
            {
                _shown = true;
                StartCoroutine(ShowDelayed());
            }
        }

        private IEnumerator ShowDelayed()
        {
            yield return new WaitForSecondsRealtime(1.6f); // let Boss Kill Slow-Mo play first!
            BuildAndShow();
        }

        private string ComputeRank(int chests, int stonesRead)
        {
            int score = 0;
            if (_elapsed <= 150f) score += 2;
            else if (_elapsed <= 260f) score += 1;
            if (_damageTaken <= 120f) score += 2;
            else if (_damageTaken <= 260f) score += 1;
            if (chests >= 2) score += 1;
            if (stonesRead >= 1) score += 1;
            if (score >= 5) return "S";
            if (score >= 3) return "A";
            return "B";
        }

        private void BuildAndShow()
        {
            var gl = EterniusGameLoop.Instance;
            var loader = FindAnyObjectByType<EterniusLevelLoader>();
            string gateTitle = loader?.LoadedLevel?.gateTitle ?? "Gate Cleared";
            int chests = gl != null ? gl.ChestsOpened : 0;
            int totalChests = loader?.SpawnedChests != null ? loader.SpawnedChests.Count : chests;
            int stonesRead = EterniusStoryStones.ReadCount;
            int stonesTotal = EterniusStoryStones.TotalCount;
            float totalDmg = EterniusDamageMeter.LastTotalDamage;
            float dps = EterniusDamageMeter.LastDps;
            string rank = ComputeRank(chests, stonesRead);

            int mins = Mathf.FloorToInt(_elapsed / 60f);
            int secs = Mathf.FloorToInt(_elapsed % 60f);

            var canvasGo = new GameObject("VictorySummaryCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 26;
            var scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<UnityEngine.UI.GraphicRaycaster>();

            _overlay = new GameObject("VictoryOverlay");
            _overlay.transform.SetParent(canvasGo.transform, false);
            var oRt = _overlay.AddComponent<RectTransform>();
            oRt.anchorMin = Vector2.zero;
            oRt.anchorMax = Vector2.one;
            oRt.offsetMin = Vector2.zero;
            oRt.offsetMax = Vector2.zero;
            _overlay.AddComponent<UnityEngine.UI.Image>().color = new Color(0.03f, 0.02f, 0.06f, 0.78f);

            var card = new GameObject("Card");
            card.transform.SetParent(_overlay.transform, false);
            var cRt = card.AddComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.5f, 0.5f);
            cRt.anchorMax = new Vector2(0.5f, 0.5f);
            cRt.pivot = new Vector2(0.5f, 0.5f);
            cRt.sizeDelta = new Vector2(760f, 520f);
            card.AddComponent<UnityEngine.UI.Image>().color = new Color(0.08f, 0.06f, 0.13f, 0.96f);
            var outline = card.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = new Color(0.95f, 0.78f, 0.32f, 0.90f);
            outline.effectDistance = new Vector2(2f, -2f);

            var eye = MakeText(card.transform, "Eye", "VICTORY  •  GATE CLEARED", 16, new Color(0.95f, 0.80f, 0.38f), TextAnchor.MiddleCenter, FontStyle.Bold);
            SetAnchor(eye.rectTransform, 0.06f, 0.88f, 0.94f, 0.96f);

            var title = MakeText(card.transform, "Title", gateTitle.ToUpperInvariant(), 32, new Color(0.97f, 0.94f, 0.86f), TextAnchor.MiddleCenter, FontStyle.Bold);
            SetAnchor(title.rectTransform, 0.06f, 0.76f, 0.94f, 0.89f);

            Color rankCol = rank == "S" ? new Color(1f, 0.82f, 0.24f) : (rank == "A" ? new Color(0.52f, 0.88f, 1f) : new Color(0.84f, 0.82f, 0.90f));
            var rTxt = MakeText(card.transform, "Rank", $"RANK  {rank}", 42, rankCol, TextAnchor.MiddleCenter, FontStyle.Bold);
            SetAnchor(rTxt.rectTransform, 0.25f, 0.61f, 0.75f, 0.76f);

            // 2-column stats grid
            AddStat(card.transform, "Clear Time", $"{mins:00}:{secs:00}", 0.08f, 0.49f, 0.48f, 0.58f);
            AddStat(card.transform, "Enemies Slain", _kills.ToString(), 0.52f, 0.49f, 0.92f, 0.58f);
            AddStat(card.transform, "Total Damage", $"{Mathf.RoundToInt(totalDmg):N0}", 0.08f, 0.38f, 0.48f, 0.47f);
            AddStat(card.transform, "Active DPS", $"{dps:F1}", 0.52f, 0.38f, 0.92f, 0.47f);
            AddStat(card.transform, "Chests Found", $"{chests}/{totalChests}", 0.08f, 0.27f, 0.48f, 0.36f);
            AddStat(card.transform, "Story Stones", $"{stonesRead}/{stonesTotal}", 0.52f, 0.27f, 0.92f, 0.36f);

            var won = EterniusRewards.Won;
            if (won != null)
            {
                var wonTxt = MakeText(card.transform, "Won", $"YOU WON  {won.Name.ToUpperInvariant()}   ({won.Rarity}{(won.PutOn ? ", now in use" : ", in your Shop page")})", 18, EterniusRewards.Colour(won.Rarity), TextAnchor.MiddleCenter, FontStyle.Bold);
                SetAnchor(wonTxt.rectTransform, 0.06f, 0.195f, 0.94f, 0.265f);
            }

            // Buttons
            MakeBtn(card.transform, "NextGate", "Next Gate →", 0.08f, 0.08f, 0.38f, 0.19f, new Color(0.80f, 0.58f, 0.16f), () =>
            {
                EterniusAudio.Instance?.PlayUiConfirm();
                gl?.NextGate();
            });
            if (Application.CanStreamedLevelBeLoaded("OpenWorld"))
            {
                MakeBtn(card.transform, "World", "Open World", 0.40f, 0.08f, 0.66f, 0.19f, new Color(0.24f, 0.44f, 0.58f), () =>
                {
                    EterniusAudio.Instance?.PlayUiConfirm();
                    Time.timeScale = 1f;
                    EterniusCombatTarget.ActiveTargets.Clear();
                    SceneManager.LoadScene("OpenWorld");
                });
            }
            MakeBtn(card.transform, "Replay", "Replay Gate", 0.68f, 0.08f, 0.92f, 0.19f, new Color(0.34f, 0.26f, 0.48f), () =>
            {
                EterniusAudio.Instance?.PlayUiClick();
                gl?.RestartRun();
            });
        }

        private void AddStat(Transform parent, string label, string value, float xMin, float yMin, float xMax, float yMax)
        {
            var row = new GameObject($"Stat_{label}");
            row.transform.SetParent(parent, false);
            var rRt = row.AddComponent<RectTransform>();
            SetAnchor(rRt, xMin, yMin, xMax, yMax);
            row.AddComponent<UnityEngine.UI.Image>().color = new Color(0.14f, 0.11f, 0.22f, 0.85f);

            var l = MakeText(row.transform, "L", label, 15, new Color(0.78f, 0.74f, 0.86f), TextAnchor.MiddleLeft, FontStyle.Normal);
            SetAnchor(l.rectTransform, 0.06f, 0f, 0.62f, 1f);
            var v = MakeText(row.transform, "V", value, 18, new Color(1f, 0.88f, 0.48f), TextAnchor.MiddleRight, FontStyle.Bold);
            SetAnchor(v.rectTransform, 0.55f, 0f, 0.94f, 1f);
        }

        private void MakeBtn(Transform parent, string name, string label, float xMin, float yMin, float xMax, float yMax, Color col, System.Action onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            SetAnchor(rt, xMin, yMin, xMax, yMax);
            var img = go.AddComponent<UnityEngine.UI.Image>();
            img.color = col;
            var btn = go.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick?.Invoke());
            var t = MakeText(go.transform, "Lbl", label, 18, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            SetAnchor(t.rectTransform, 0f, 0f, 1f, 1f);
        }

        private UnityEngine.UI.Text MakeText(Transform parent, string name, string content, int size, Color color, TextAnchor align, FontStyle style)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var t = go.AddComponent<UnityEngine.UI.Text>();
            t.font = _font;
            t.fontStyle = style;
            t.text = content;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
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
