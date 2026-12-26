using System.Collections;
using System.Collections.Generic;
using Eternius.Core;
using Eternius.Data;
using Eternius.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eternius.World
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class EterniusStoryStones : MonoBehaviour
    {
        private static bool _hooked;
        private static EterniusStoryStones _instance;

        public static int ReadCount { get; private set; }
        public static int TotalCount { get; private set; }

        private static readonly Dictionary<string, string[]> Tales = new Dictionary<string, string[]>
        {
            { "janus", new[] {
                "Two faces were carved so no traveller could slip past unseen.",
                "The baker swears the gate greeted him going out and cursed him coming in.",
                "He keeps every beginning. He has never forgiven an ending." } },
            { "jormungandr", new[] {
                "The fishers stopped naming the waves. Some of them were coils.",
                "It holds its own tail so the world will not come apart.",
                "Where the tide goes out too far, do not follow it." } },
            { "anubis", new[] {
                "A heart is weighed against a feather. Most people argue with the scales.",
                "The jackals are not cruel. They are only exact.",
                "Those who lied to themselves weigh the most." } },
            { "apep", new[] {
                "Each night the serpent swallows the sun. Each dawn someone cuts it free.",
                "The ground here remembers being whole.",
                "Chaos does not hate you. It has simply not noticed you." } },
            { "raven", new[] {
                "She carried the first secret and dropped it on purpose.",
                "Count the ravens twice. If the number changes, leave.",
                "What the raven sees, the gatekeeper hears." } },
            { "ravana", new[] {
                "He knew ten sciences and listened to none of them.",
                "Each head advised a different war.",
                "Great learning, worn as armour, stops nothing." } },
            { "vali", new[] {
                "Whoever stood before him gave up half their strength unasked.",
                "A brother's quarrel built this forge.",
                "He was beaten by an arrow from behind, and still calls it unfair." } },
            { "vritra", new[] {
                "The rivers were shut in his coils, and the fields learned to wait.",
                "Thunder was made for one purpose.",
                "Every drought begins with something that will not share." } },
            { "iris", new[] {
                "She runs the gods' messages and reads none of them aloud.",
                "The bridge is only there while it rains and shines at once.",
                "A promise sworn on her water cannot be taken back." } },
            { "iblis", new[] {
                "He would not bow, and has been explaining why ever since.",
                "A whisper asks only for a small thing first.",
                "Pride is a fire that calls itself light." } },
            { "sigyn", new[] {
                "She held the bowl while the venom fell, and did not complain.",
                "When the bowl is full she must turn away, and the earth shakes.",
                "Loyalty is not the same as agreeing." } },
            { "set", new[] {
                "The red land is his. Nothing was stolen; nothing grew.",
                "He guards the sun by night and envies it by day.",
                "Every storm thinks it is justice." } },
            { "horus", new[] {
                "One eye was lost and mended. He sees further with the mended one.",
                "The falcon waited eighty years to take back a chair.",
                "Kings are made by what they will give up." } },
            { "morrigan", new[] {
                "She does not choose who dies. She only arrives early.",
                "A crow on your shield is not a blessing or a curse. It is notice.",
                "Past the last gate there is only what you brought with you." } },
        };

        private class StoneEntry
        {
            public Transform root;
            public Transform rune;
            public Light glowLight;
            public string tale;
            public bool read;
        }

        private readonly List<StoneEntry> _stones = new List<StoneEntry>();
        private readonly List<Material> _mats = new List<Material>();
        private Color _accent = new Color(0.95f, 0.78f, 0.34f);

        private CanvasGroup _cardGroup;
        private UnityEngine.UI.Text _taleTxt;
        private Coroutine _cardRoutine;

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
            var go = new GameObject("EterniusStoryStones");
            _instance = go.AddComponent<EterniusStoryStones>();
        }

        private IEnumerator Start()
        {
            ReadCount = 0;
            TotalCount = 0;
            yield return null; // let EterniusLevelLoader finish building level geometry
            var loader = FindAnyObjectByType<EterniusLevelLoader>();
            var level = loader?.LoadedLevel;
            if (level?.stages == null || string.IsNullOrEmpty(level.id)) yield break;
            if (!Tales.TryGetValue(level.id.ToLowerInvariant(), out var tales) || tales.Length == 0) yield break;

            _accent = EterniusCoords.ParseHex(level.colors?.colour, _accent);
            BuildCardUI();
            PlaceStones(loader, level, tales);
        }

        private void PlaceStones(EterniusLevelLoader loader, LevelData level, string[] tales)
        {
            var pillarPrefab = loader.catalog != null ? loader.catalog.GetPrefab("Packs/KayKitDungeon/pillar_decorated.gltf.glb") : null;
            var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            var stoneMat = new Material(litShader) { color = new Color(0.28f, 0.27f, 0.33f) };
            var runeMat = new Material(litShader) { color = _accent };
            if (runeMat.HasProperty("_EmissionColor"))
            {
                runeMat.EnableKeyword("_EMISSION");
                runeMat.SetColor("_EmissionColor", _accent * 2.2f);
            }
            _mats.Add(stoneMat);
            _mats.Add(runeMat);

            var rootGroup = new GameObject("StoryStonesGroup");
            rootGroup.transform.SetParent(transform, false);

            int max = Mathf.Min(3, Mathf.Min(level.stages.Count, tales.Length));
            for (int i = 0; i < max; i++)
            {
                var st = level.stages[i];
                float[] anchorArr = null;
                if (st.lights != null && st.lights.Count > 0) anchorArr = st.lights[0].posMeters;
                else if (st.wells != null && st.wells.Count > 0) anchorArr = st.wells[0].posMeters;
                else if (st.holdCircle?.posMeters != null) anchorArr = st.holdCircle.posMeters;
                else if (st.guardians != null && st.guardians.Count > 0) anchorArr = st.guardians[0].posMeters;
                if (anchorArr == null) continue;

                Vector3 anchor = EterniusCoords.ToUnityPos(anchorArr);
                if (!TryFindClearSpot(anchor, i, out Vector3 spot)) continue;

                var go = new GameObject($"StoryStone_{i}");
                go.transform.SetParent(rootGroup.transform, false);
                go.transform.position = spot;

                if (pillarPrefab != null)
                {
                    var p = Instantiate(pillarPrefab, go.transform);
                    p.transform.localPosition = Vector3.down * 0.12f;
                    p.transform.localScale = new Vector3(0.55f, 0.62f, 0.55f);
                }
                else
                {
                    var mono = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    var mc = mono.GetComponent<Collider>();
                    if (mc != null) Destroy(mc);
                    mono.transform.SetParent(go.transform, false);
                    mono.transform.localPosition = new Vector3(0f, 0.9f, 0f);
                    mono.transform.localScale = new Vector3(0.55f, 0.95f, 0.55f);
                    mono.GetComponent<Renderer>().sharedMaterial = stoneMat;
                }

                var rune = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rune.name = "RuneCrystal";
                var rc = rune.GetComponent<Collider>();
                if (rc != null) Destroy(rc);
                rune.transform.SetParent(go.transform, false);
                rune.transform.localPosition = new Vector3(0f, 2.35f, 0f);
                rune.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
                rune.transform.localScale = Vector3.one * 0.28f;
                rune.GetComponent<Renderer>().sharedMaterial = runeMat;

                var lGo = new GameObject("StoneGlow");
                lGo.transform.SetParent(go.transform, false);
                lGo.transform.localPosition = new Vector3(0f, 2.2f, 0f);
                var light = lGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = _accent;
                light.intensity = 2.6f;
                light.range = 7.0f;
                light.shadows = LightShadows.None;

                EterniusVFX.AttachAmbientAura(go.transform, _accent, 0.72f, 7f);

                _stones.Add(new StoneEntry
                {
                    root = go.transform,
                    rune = rune.transform,
                    glowLight = light,
                    tale = tales[i],
                });
            }
            TotalCount = _stones.Count;
        }

        private static bool TryFindClearSpot(Vector3 anchor, int seed, out Vector3 result)
        {
            var terr = Terrain.activeTerrain;
            for (int k = 0; k < 20; k++)
            {
                float ang = ((seed * 73 + k * 47) % 360) * Mathf.Deg2Rad;
                float dist = 4.6f + (k % 4) * 1.1f;
                Vector3 candidate = anchor + new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);
                if (terr != null)
                    candidate.y = terr.SampleHeight(candidate) + terr.transform.position.y;
                else if (Physics.Raycast(candidate + Vector3.up * 16f, Vector3.down, out var hit, 40f, ~0, QueryTriggerInteraction.Ignore))
                    candidate.y = hit.point.y;

                bool blocked = false;
                var hits = Physics.OverlapSphere(candidate + Vector3.up * 1.0f, 1.05f);
                for (int h = 0; h < hits.Length; h++)
                {
                    var p = hits[h].transform.parent;
                    if (p != null && (p.name == "Buildings" || p.name == "Fences" || p.name == "Barriers"))
                    {
                        blocked = true;
                        break;
                    }
                }
                if (!blocked)
                {
                    result = candidate;
                    return true;
                }
            }
            result = anchor + new Vector3(4.5f, 0f, 0f);
            return true;
        }

        private void Update()
        {
            if (_stones.Count == 0) return;
            var hero = EterniusHeroController.Instance;
            float t = Time.time;

            for (int i = 0; i < _stones.Count; i++)
            {
                var s = _stones[i];
                if (s.root == null || s.read) continue;

                if (s.rune != null)
                {
                    s.rune.Rotate(Vector3.up, 72f * Time.deltaTime, Space.World);
                    s.rune.localPosition = new Vector3(0f, 2.35f + Mathf.Sin(t * 2.2f + i) * 0.16f, 0f);
                }

                if (hero != null && Vector2.Distance(new Vector2(hero.transform.position.x, hero.transform.position.z), new Vector2(s.root.position.x, s.root.position.z)) <= 2.6f)
                    ReadStone(s);
            }
        }

        private void ReadStone(StoneEntry s)
        {
            s.read = true;
            ReadCount++;
            if (s.rune != null) s.rune.gameObject.SetActive(false);
            if (s.glowLight != null) s.glowLight.intensity = 0.6f;

            var gl = EterniusGameLoop.Instance;
            if (gl != null)
            {
                gl.HealPlayer(gl.MaxHp);
                gl.AddMana(gl.MaxMana);
            }
            EterniusAudio.Instance?.PlayPickup();
            EterniusAudio.Instance?.PlayUiModal(true);
            EterniusVFX.SpawnNovaBurst(s.root.position + Vector3.up * 1.4f, 3.8f, _accent);

            if (_cardGroup != null && _taleTxt != null)
            {
                _taleTxt.text = $"\"{s.tale}\"";
                if (_cardRoutine != null) StopCoroutine(_cardRoutine);
                _cardRoutine = StartCoroutine(ShowCardRoutine());
            }
        }

        private IEnumerator ShowCardRoutine()
        {
            _cardGroup.gameObject.SetActive(true);
            float t = 0f;
            while (t < 0.45f)
            {
                t += Time.unscaledDeltaTime;
                _cardGroup.alpha = Mathf.Clamp01(t / 0.45f);
                yield return null;
            }
            _cardGroup.alpha = 1f;

            t = 0f;
            while (t < 6.5f)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }

            t = 0f;
            while (t < 0.65f)
            {
                t += Time.unscaledDeltaTime;
                _cardGroup.alpha = 1f - Mathf.Clamp01(t / 0.65f);
                yield return null;
            }
            _cardGroup.alpha = 0f;
            _cardGroup.gameObject.SetActive(false);
        }

        private void BuildCardUI()
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvasGo = new GameObject("StoryStoneCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 21;
            var scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var card = new GameObject("LoreCard");
            card.transform.SetParent(canvasGo.transform, false);
            var rt = card.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 152f);
            rt.sizeDelta = new Vector2(860f, 114f);

            var bg = card.AddComponent<UnityEngine.UI.Image>();
            bg.color = new Color(0.06f, 0.05f, 0.09f, 0.88f);
            bg.raycastTarget = false;

            var outline = card.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = new Color(_accent.r, _accent.g, _accent.b, 0.72f);
            outline.effectDistance = new Vector2(1f, -1f);

            _cardGroup = card.AddComponent<CanvasGroup>();
            _cardGroup.alpha = 0f;
            _cardGroup.blocksRaycasts = false;
            _cardGroup.interactable = false;

            var eyeGo = new GameObject("Eyebrow");
            eyeGo.transform.SetParent(card.transform, false);
            var eRt = eyeGo.AddComponent<RectTransform>();
            eRt.anchorMin = new Vector2(0.04f, 0.66f);
            eRt.anchorMax = new Vector2(0.96f, 0.94f);
            eRt.offsetMin = Vector2.zero;
            eRt.offsetMax = Vector2.zero;
            var eye = eyeGo.AddComponent<UnityEngine.UI.Text>();
            eye.font = font;
            eye.fontStyle = FontStyle.Bold;
            eye.fontSize = 14;
            eye.alignment = TextAnchor.MiddleCenter;
            eye.color = new Color(0.95f, 0.80f, 0.42f);
            eye.text = "STORY STONE  •  HEALTH & MANA RESTORED";
            eye.raycastTarget = false;

            var tGo = new GameObject("Tale");
            tGo.transform.SetParent(card.transform, false);
            var tRt = tGo.AddComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0.05f, 0.12f);
            tRt.anchorMax = new Vector2(0.95f, 0.68f);
            tRt.offsetMin = Vector2.zero;
            tRt.offsetMax = Vector2.zero;
            _taleTxt = tGo.AddComponent<UnityEngine.UI.Text>();
            _taleTxt.font = font;
            _taleTxt.fontStyle = FontStyle.Italic;
            _taleTxt.fontSize = 21;
            _taleTxt.alignment = TextAnchor.MiddleCenter;
            _taleTxt.color = new Color(0.95f, 0.91f, 0.80f);
            _taleTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            _taleTxt.raycastTarget = false;

            card.SetActive(false);
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _mats.Count; i++)
                if (_mats[i] != null) Destroy(_mats[i]);
            _mats.Clear();
            if (_instance == this) _instance = null;
        }
    }
}
