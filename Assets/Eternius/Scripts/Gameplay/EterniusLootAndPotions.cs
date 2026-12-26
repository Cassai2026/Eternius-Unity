using System.Collections.Generic;
using Eternius.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Eternius.Gameplay
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class EterniusLootAndPotions : MonoBehaviour
    {
        private static bool _hooked;
        private static EterniusLootAndPotions _instance;

        private enum LootKind { Coin, HealthOrb, HealthPotion, ManaPotion }

        private class LootDrop
        {
            public GameObject go;
            public LootKind kind;
            public int value;
            public Vector3 vel;
            public float groundY;
            public bool landed;
            public float age;
        }

        private readonly List<LootDrop> _drops = new List<LootDrop>();
        private readonly List<Material> _mats = new List<Material>();
        private Material _coinMat, _orbMat, _hpPotMat, _mpPotMat;

        private AudioClip _bottleClip;
        private AudioClip _bubble1;
        private AudioClip _bubble2;

        private float _hpPotCd;
        private float _mpPotCd;
        private UnityEngine.UI.Text _hpCountTxt;
        private UnityEngine.UI.Text _mpCountTxt;
        private UnityEngine.UI.Image _hpCdOverlay;
        private UnityEngine.UI.Image _mpCdOverlay;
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
            if (sceneName == "StartMenu" || _instance != null) return;
            var go = new GameObject("EterniusLootAndPotions");
            _instance = go.AddComponent<EterniusLootAndPotions>();
        }

        private void Awake()
        {
            _instance = this;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _bottleClip = Resources.Load<AudioClip>("Audio/SFX/Items/bottle");
            _bubble1 = Resources.Load<AudioClip>("Audio/SFX/Items/bubble");
            _bubble2 = Resources.Load<AudioClip>("Audio/SFX/Items/bubble2");

            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material MakeMat(Color c, float emi, float metal)
            {
                var m = new Material(sh) { color = c };
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.72f);
                if (emi > 0f && m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * emi); }
                _mats.Add(m);
                return m;
            }
            _coinMat = MakeMat(new Color(1f, 0.80f, 0.22f), 1.4f, 0.85f);
            _orbMat = MakeMat(new Color(0.95f, 0.22f, 0.28f), 2.1f, 0.1f);
            _hpPotMat = MakeMat(new Color(0.95f, 0.24f, 0.36f), 1.8f, 0.2f);
            _mpPotMat = MakeMat(new Color(0.24f, 0.58f, 1f), 1.8f, 0.2f);

            BuildPotionBeltUI();
        }

        private void OnEnable()
        {
            EterniusCombatTarget.AnyTargetDied += HandleTargetDied;
            EterniusChestInteractable.ChestOpened += HandleChestOpened;
        }

        private void OnDisable()
        {
            EterniusCombatTarget.AnyTargetDied -= HandleTargetDied;
            EterniusChestInteractable.ChestOpened -= HandleChestOpened;
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _mats.Count; i++)
                if (_mats[i] != null) Destroy(_mats[i]);
            _mats.Clear();
            if (_instance == this) _instance = null;
        }

        private void HandleTargetDied(EterniusCombatTarget target)
        {
            if (target == null) return;
            Vector3 pos = target.transform.position + Vector3.up * 0.6f;
            bool big = target.IsBoss || (target is EterniusEnemy en && en.IsGuardian);

            int coinCount = target.IsBoss ? 8 : (big ? 5 : Random.Range(2, 5));
            for (int i = 0; i < coinCount; i++)
                SpawnDrop(pos, LootKind.Coin, big ? 10 : 5);

            if (big || Random.value < 0.30f)
                SpawnDrop(pos, LootKind.HealthOrb, big ? 28 : 18);

            if (big || Random.value < 0.18f)
                SpawnDrop(pos, Random.value < 0.62f ? LootKind.HealthPotion : LootKind.ManaPotion, 1);
        }

        private void HandleChestOpened(EterniusChestInteractable chest)
        {
            if (chest == null) return;
            Vector3 pos = chest.transform.position + Vector3.up * 0.7f;
            int coins = chest.Rare ? 6 : 3;
            for (int i = 0; i < coins; i++)
                SpawnDrop(pos, LootKind.Coin, chest.Rare ? 10 : 5);
            SpawnDrop(pos, LootKind.HealthPotion, 1);
            if (chest.Rare || Random.value < 0.55f)
                SpawnDrop(pos, LootKind.ManaPotion, 1);
        }

        private void SpawnDrop(Vector3 origin, LootKind kind, int value)
        {
            if (_drops.Count >= 48) return; // stay light on laptops

            GameObject go;
            if (kind == LootKind.Coin)
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.transform.localScale = new Vector3(0.28f, 0.04f, 0.28f);
                go.transform.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
                go.GetComponent<Renderer>().sharedMaterial = _coinMat;
            }
            else if (kind == LootKind.HealthOrb)
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.transform.localScale = Vector3.one * 0.28f;
                go.GetComponent<Renderer>().sharedMaterial = _orbMat;
            }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                go.transform.localScale = new Vector3(0.22f, 0.20f, 0.22f);
                go.GetComponent<Renderer>().sharedMaterial = kind == LootKind.HealthPotion ? _hpPotMat : _mpPotMat;
            }

            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.name = $"Loot_{kind}";
            go.transform.position = origin;

            float ang = Random.Range(0f, Mathf.PI * 2f);
            float spd = Random.Range(1.8f, 4.2f);
            float groundY = SampleGroundY(origin);

            _drops.Add(new LootDrop
            {
                go = go,
                kind = kind,
                value = value,
                vel = new Vector3(Mathf.Cos(ang) * spd, Random.Range(4.0f, 6.2f), Mathf.Sin(ang) * spd),
                groundY = groundY + 0.30f,
            });
        }

        private static float SampleGroundY(Vector3 pos)
        {
            var terr = Terrain.activeTerrain;
            if (terr != null) return terr.SampleHeight(pos) + terr.transform.position.y;
            if (Physics.Raycast(pos + Vector3.up * 10f, Vector3.down, out var hit, 28f, ~0, QueryTriggerInteraction.Ignore))
                return hit.point.y;
            return pos.y - 0.5f;
        }

        private void Update()
        {
            var gl = EterniusGameLoop.Instance;
            bool paused = gl != null && gl.IsPaused;

            _hpPotCd = Mathf.Max(0f, _hpPotCd - Time.deltaTime);
            _mpPotCd = Mathf.Max(0f, _mpPotCd - Time.deltaTime);

            var kb = Keyboard.current;
            if (!paused && gl != null && gl.State == RunState.Running && kb != null)
            {
                if (EterniusKeys.Pressed(EterniusKeys.Act.HealthPotion)) UseHealthPotion();
                if (EterniusKeys.Pressed(EterniusKeys.Act.ManaPotion)) UseManaPotion();
            }

            UpdateDrops(Time.deltaTime);
            RefreshPotionUI();
        }

        private void UpdateDrops(float dt)
        {
            var hero = EterniusHeroController.Instance;
            Vector3 heroPos = hero != null ? hero.transform.position + Vector3.up * 0.9f : Vector3.zero;

            for (int i = _drops.Count - 1; i >= 0; i--)
            {
                var d = _drops[i];
                if (d.go == null) { _drops.RemoveAt(i); continue; }
                d.age += dt;
                if (d.age > 30f) { Destroy(d.go); _drops.RemoveAt(i); continue; }

                Vector3 p = d.go.transform.position;
                if (!d.landed)
                {
                    d.vel.y -= 14f * dt;
                    p += d.vel * dt;
                    if (p.y <= d.groundY)
                    {
                        p.y = d.groundY;
                        d.landed = true;
                        d.vel = Vector3.zero;
                    }
                }
                else
                {
                    p.y = d.groundY + Mathf.Sin(d.age * 4f + i) * 0.10f;
                }

                d.go.transform.Rotate(Vector3.up, 110f * dt, Space.World);

                if (hero != null && d.age > 0.25f)
                {
                    float dist = Vector3.Distance(p, heroPos);
                    if (dist <= 1.25f)
                    {
                        CollectDrop(d);
                        Destroy(d.go);
                        _drops.RemoveAt(i);
                        continue;
                    }
                    // auto loot: it scatters, lies a moment so you see what dropped, then comes to you by itself
                    if (dist <= 5.2f || d.age > 0.9f)
                    {
                        if (dist > 70f) p = heroPos; // you have gone through a portal
                        p = Vector3.MoveTowards(p, heroPos, (11.5f + Mathf.Max(0f, d.age - 0.9f) * 22f) * dt);
                        d.landed = true;
                        d.groundY = p.y;
                    }
                }

                d.go.transform.position = p;
            }
        }

        private void CollectDrop(LootDrop d)
        {
            var gl = EterniusGameLoop.Instance;
            switch (d.kind)
            {
                case LootKind.Coin:
                    gl?.AddRewards(0, d.value, false);
                    EterniusAudio.Instance?.PlayPickup();
                    break;
                case LootKind.HealthOrb:
                    gl?.HealScaled(d.value);
                    EterniusAudio.Instance?.PlayExternalClip(_bubble1, 0.55f, true);
                    break;
                case LootKind.HealthPotion:
                    EterniusSaveSystem.AddPotions(1, 0);
                    EterniusAudio.Instance?.PlayExternalClip(_bottleClip, 0.62f, true);
                    gl?.ShowBanner("+1 Health Potion (Press " + EterniusKeys.Label(EterniusKeys.Act.HealthPotion) + ")", 1.8f);
                    break;
                case LootKind.ManaPotion:
                    EterniusSaveSystem.AddPotions(0, 1);
                    EterniusAudio.Instance?.PlayExternalClip(_bottleClip, 0.62f, true);
                    gl?.ShowBanner("+1 Mana Potion (Press " + EterniusKeys.Label(EterniusKeys.Act.ManaPotion) + ")", 1.8f);
                    break;
            }
        }

        public void UseHealthPotion()
        {
            var gl = EterniusGameLoop.Instance;
            if (gl == null || gl.State != RunState.Running || gl.IsPaused || _hpPotCd > 0f) return;
            if (gl.Hp >= gl.MaxHp - 0.5f) return;
            if (!EterniusSaveSystem.TryConsumeHealthPotion()) { EterniusAudio.Instance?.PlayUiDisabled(); return; }

            _hpPotCd = 3.0f;
            gl.HealPlayer(gl.MaxHp * 0.45f);
            PlayDrinkSfx();
            var hero = EterniusHeroController.Instance;
            if (hero != null) EterniusVFX.SpawnNovaBurst(hero.transform.position + Vector3.up * 0.9f, 3.2f, new Color(0.32f, 0.95f, 0.52f));
        }

        public void UseManaPotion()
        {
            var gl = EterniusGameLoop.Instance;
            if (gl == null || gl.State != RunState.Running || gl.IsPaused || _mpPotCd > 0f) return;
            if (gl.Mana >= gl.MaxMana - 0.5f) return;
            if (!EterniusSaveSystem.TryConsumeManaPotion()) { EterniusAudio.Instance?.PlayUiDisabled(); return; }

            _mpPotCd = 3.0f;
            gl.AddMana(gl.MaxMana * 0.55f);
            PlayDrinkSfx();
            var hero = EterniusHeroController.Instance;
            if (hero != null) EterniusVFX.SpawnNovaBurst(hero.transform.position + Vector3.up * 0.9f, 3.2f, new Color(0.32f, 0.65f, 1f));
        }

        private void PlayDrinkSfx()
        {
            EterniusAudio.Instance?.PlayExternalClip(_bottleClip, 0.60f, true);
            EterniusAudio.Instance?.PlayExternalClip(Random.value < 0.5f ? _bubble1 : _bubble2, 0.68f, true);
        }

        private void RefreshPotionUI()
        {
            var s = EterniusSaveSystem.Current;
            SetKey(_hpCountTxt, EterniusKeys.Act.HealthPotion);
            SetKey(_mpCountTxt, EterniusKeys.Act.ManaPotion);
            if (_hpCountTxt != null) _hpCountTxt.text = $"x{s.healthPotions}";
            if (_mpCountTxt != null) _mpCountTxt.text = $"x{s.manaPotions}";
            if (_hpCdOverlay != null) _hpCdOverlay.fillAmount = Mathf.Clamp01(_hpPotCd / 3.0f);
            if (_mpCdOverlay != null) _mpCdOverlay.fillAmount = Mathf.Clamp01(_mpPotCd / 3.0f);
        }

        private static void SetKey(UnityEngine.UI.Text count, EterniusKeys.Act act)
        {
            var key = count != null ? count.transform.parent.Find("Key") : null;
            if (key != null) key.GetComponent<UnityEngine.UI.Text>().text = EterniusKeys.Label(act);
        }

        private void BuildPotionBeltUI()
        {
            var canvasGo = new GameObject("PotionBeltCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 19;
            var scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<UnityEngine.UI.GraphicRaycaster>();

            var belt = new GameObject("PotionBelt");
            belt.transform.SetParent(canvasGo.transform, false);
            var rt = belt.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(20f, 20f);
            rt.sizeDelta = new Vector2(224f, 62f);

            MakePotionSlot(belt.transform, "HpSlot", 0f, "1", "HP", new Color(0.68f, 0.14f, 0.22f, 0.92f), out _hpCountTxt, out _hpCdOverlay, UseHealthPotion);
            MakePotionSlot(belt.transform, "MpSlot", 116f, "2", "MP", new Color(0.14f, 0.34f, 0.72f, 0.92f), out _mpCountTxt, out _mpCdOverlay, UseManaPotion);
        }

        private void MakePotionSlot(Transform parent, string name, float x, string key, string label, Color tint, out UnityEngine.UI.Text countTxt, out UnityEngine.UI.Image cdImg, System.Action onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(x, 0f);
            rt.sizeDelta = new Vector2(108f, 62f);

            var bg = go.AddComponent<UnityEngine.UI.Image>();
            bg.color = new Color(0.07f, 0.06f, 0.10f, 0.90f);
            var outline = go.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = new Color(0.65f, 0.50f, 0.24f, 0.85f);
            outline.effectDistance = new Vector2(1f, -1f);

            var btn = go.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() => onClick?.Invoke());

            var pill = new GameObject("Fill");
            pill.transform.SetParent(go.transform, false);
            var pRt = pill.AddComponent<RectTransform>();
            pRt.anchorMin = Vector2.zero;
            pRt.anchorMax = Vector2.one;
            pRt.offsetMin = new Vector2(6f, 6f);
            pRt.offsetMax = new Vector2(-6f, -6f);
            var pImg = pill.AddComponent<UnityEngine.UI.Image>();
            pImg.color = tint;
            pImg.raycastTarget = false;

            var cdGo = new GameObject("Cooldown");
            cdGo.transform.SetParent(go.transform, false);
            var cdRt = cdGo.AddComponent<RectTransform>();
            cdRt.anchorMin = Vector2.zero;
            cdRt.anchorMax = Vector2.one;
            cdRt.offsetMin = Vector2.zero;
            cdRt.offsetMax = Vector2.zero;
            cdImg = cdGo.AddComponent<UnityEngine.UI.Image>();
            cdImg.color = new Color(0f, 0f, 0f, 0.65f);
            cdImg.type = UnityEngine.UI.Image.Type.Filled;
            cdImg.fillMethod = UnityEngine.UI.Image.FillMethod.Vertical;
            cdImg.fillAmount = 0f;
            cdImg.raycastTarget = false;

            var kTxt = MakeText(go.transform, "Key", key, 14, TextAnchor.UpperLeft, new Color(1f, 0.86f, 0.44f));
            kTxt.rectTransform.offsetMin = new Vector2(8f, 4f);
            kTxt.rectTransform.offsetMax = new Vector2(-8f, -4f);

            var lTxt = MakeText(go.transform, "Lbl", label, 18, TextAnchor.MiddleCenter, Color.white);
            lTxt.rectTransform.offsetMin = Vector2.zero;
            lTxt.rectTransform.offsetMax = new Vector2(-10f, 0f);

            countTxt = MakeText(go.transform, "Count", "x0", 15, TextAnchor.LowerRight, new Color(0.98f, 0.94f, 0.82f));
            countTxt.rectTransform.offsetMin = new Vector2(8f, 4f);
            countTxt.rectTransform.offsetMax = new Vector2(-8f, -4f);
        }

        private UnityEngine.UI.Text MakeText(Transform parent, string name, string content, int size, TextAnchor align, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            var t = go.AddComponent<UnityEngine.UI.Text>();
            t.font = _font;
            t.fontStyle = FontStyle.Bold;
            t.text = content;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            return t;
        }
    }
}
