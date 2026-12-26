using System.Collections;
using System.Collections.Generic;
using Eternius.Data;
using Eternius.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eternius.World
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class EterniusShrinesAndElites : MonoBehaviour
    {
        private static bool _hooked;
        private static EterniusShrinesAndElites _instance;

        public static float ActiveShrineDamageMult { get; private set; } = 1f;
        public static float ActiveShrineDamageTakenMult { get; private set; } = 1f;
        public static float ActiveShrineCritBonus { get; private set; } = 0f;

        private enum ShrineKind { Power, Aegis, Frenzy }

        private class ShrineEntry
        {
            public ShrineKind kind;
            public Transform root;
            public Transform orb;
            public Light light;
            public bool used;
        }

        private class EliteEntry
        {
            public EterniusEnemy enemy;
            public string affix;
            public float timer;
        }

        private readonly List<ShrineEntry> _shrines = new List<ShrineEntry>();
        private readonly List<EliteEntry> _elites = new List<EliteEntry>();
        private readonly HashSet<EterniusEnemy> _seenEnemies = new HashSet<EterniusEnemy>();
        private readonly List<Material> _mats = new List<Material>();
        private int _enemyCounter;

        private ShrineKind _activeKind;
        private float _buffLeft;
        private GameObject _buffChip;
        private UnityEngine.UI.Text _buffTxt;
        private UnityEngine.UI.Image _buffAccent;

        private static readonly string[] Affixes = { "Vampiric", "Arcane", "Frenzied", "Frostbound" };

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
            ResetBuffs();
            TrySpawn(scene.name);
        }

        private static void TrySpawn(string sceneName)
        {
            if (sceneName == "StartMenu" || sceneName == "OpenWorld" || _instance != null) return;
            var go = new GameObject("EterniusShrinesAndElites");
            _instance = go.AddComponent<EterniusShrinesAndElites>();
        }

        private static void ResetBuffs()
        {
            ActiveShrineDamageMult = 1f;
            ActiveShrineDamageTakenMult = 1f;
            ActiveShrineCritBonus = 0f;
        }

        private IEnumerator Start()
        {
            ResetBuffs();
            BuildBuffChipUI();
            yield return null;
            var loader = FindAnyObjectByType<EterniusLevelLoader>();
            var lvl = loader?.LoadedLevel;
            if (lvl?.roadSegmentsMeters != null && lvl.roadSegmentsMeters.Count > 2)
                SpawnShrines(loader, lvl);
        }

        private void SpawnShrines(EterniusLevelLoader loader, LevelData lvl)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var pedMat = new Material(sh) { color = new Color(0.28f, 0.27f, 0.34f) };
            _mats.Add(pedMat);

            var group = new GameObject("RoadShrinesGroup");
            group.transform.SetParent(transform, false);

            var segs = lvl.roadSegmentsMeters;
            int[] indices = { segs.Count / 3, (segs.Count * 2) / 3 };
            for (int i = 0; i < indices.Length; i++)
            {
                var seg = segs[Mathf.Clamp(indices[i], 0, segs.Count - 1)];
                if (seg == null || seg.Length < 2) continue;
                Vector3 a = EterniusCoords.ToUnityPos(seg[0]);
                Vector3 b = EterniusCoords.ToUnityPos(seg[1]);
                Vector3 right = Vector3.Cross(Vector3.up, (b - a).normalized);
                Vector3 pos = Vector3.Lerp(a, b, 0.5f) + right * (i == 0 ? 4.4f : -4.4f);

                var terr = Terrain.activeTerrain;
                if (terr != null) pos.y = terr.SampleHeight(pos) + terr.transform.position.y;
                else if (Physics.Raycast(pos + Vector3.up * 12f, Vector3.down, out var hit, 30f, ~0, QueryTriggerInteraction.Ignore))
                    pos.y = hit.point.y;

                ShrineKind kind = (ShrineKind)((lvl.levelNumber + i) % 3);
                Color col = ShrineColor(kind);

                var orbMat = new Material(sh) { color = col };
                if (orbMat.HasProperty("_EmissionColor")) { orbMat.EnableKeyword("_EMISSION"); orbMat.SetColor("_EmissionColor", col * 2.2f); }
                _mats.Add(orbMat);

                var go = new GameObject($"Shrine_{kind}");
                go.transform.SetParent(group.transform, false);
                go.transform.position = pos;

                // a carved stone bowl with a coloured crystal turning above it
                var ped = Piece(loader, "Models/Props/stone_fire_pit.glb", go.transform, 1.9f, false);
                if (ped == null)
                {
                    ped = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    Destroy(ped.GetComponent<Collider>());
                    ped.transform.SetParent(go.transform, false);
                    ped.transform.localPosition = new Vector3(0f, 0.6f, 0f);
                    ped.transform.localScale = new Vector3(0.7f, 0.6f, 0.7f);
                    ped.GetComponent<Renderer>().sharedMaterial = pedMat;
                }
                var solid = go.AddComponent<CapsuleCollider>();
                solid.radius = 0.7f; solid.height = 1.6f; solid.center = Vector3.up * 0.5f;

                var orb = new GameObject("ShrineCrystal");
                orb.transform.SetParent(go.transform, false);
                orb.transform.localPosition = new Vector3(0f, 1.75f, 0f);
                var gem = Piece(loader, "Models/Tripo/et_crystal_spire.glb", orb.transform, 1.5f, true);
                if (gem != null)
                {
                    EterniusTown.Lift(gem, 1f);
                    foreach (var rend in gem.GetComponentsInChildren<Renderer>())
                        foreach (var m in rend.materials)
                        {
                            _mats.Add(m);
                            if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", col * 1.6f);
                            if (m.HasProperty("emissiveFactor")) { m.SetTexture("emissiveTexture", Texture2D.whiteTexture); m.SetColor("emissiveFactor", col * 0.16f); }
                        }
                }
                else
                {
                    var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Destroy(ball.GetComponent<Collider>());
                    ball.transform.SetParent(orb.transform, false);
                    ball.transform.localScale = Vector3.one * 0.42f;
                    ball.GetComponent<Renderer>().sharedMaterial = orbMat;
                }

                var lGo = new GameObject("ShrineLight");
                lGo.transform.SetParent(go.transform, false);
                lGo.transform.localPosition = new Vector3(0f, 1.9f, 0f);
                var light = lGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = col;
                light.intensity = 3.2f;
                light.range = 8f;
                light.shadows = LightShadows.None;

                EterniusVFX.AttachAmbientAura(go.transform, col, 0.85f, 8f);

                _shrines.Add(new ShrineEntry { kind = kind, root = go.transform, orb = orb.transform, light = light });
            }
        }

        /// <summary>Places a catalog model scaled to a size: across, standing on its base; or tall, centred on the spot.</summary>
        private static GameObject Piece(EterniusLevelLoader loader, string path, Transform parent, float size, bool tall)
        {
            var prefab = loader.catalog != null ? loader.catalog.GetPrefab(path) : null;
            if (prefab == null) return null;
            var go = Instantiate(prefab, parent);
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return go;
            Bounds Box() { var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b; }
            var box = Box();
            go.transform.localScale *= size / Mathf.Max(0.01f, tall ? box.size.y : Mathf.Max(box.size.x, box.size.z));
            box = Box();
            go.transform.position += parent.position - (tall ? box.center : new Vector3(box.center.x, box.min.y, box.center.z));
            return go;
        }

        private static Color ShrineColor(ShrineKind kind) => kind switch
        {
            ShrineKind.Power => new Color(1f, 0.56f, 0.16f),
            ShrineKind.Aegis => new Color(0.32f, 0.82f, 1f),
            _ => new Color(0.95f, 0.28f, 0.86f),
        };

        private static string ShrineLabel(ShrineKind kind) => kind switch
        {
            ShrineKind.Power => "POWER SHRINE (+40% DMG)",
            ShrineKind.Aegis => "AEGIS SHRINE (-45% DMG TAKEN)",
            _ => "FRENZY SHRINE (+30% CRIT)",
        };

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_buffLeft > 0f)
            {
                _buffLeft -= dt;
                if (_buffLeft <= 0f)
                {
                    _buffLeft = 0f;
                    ResetBuffs();
                    if (_buffChip != null) _buffChip.SetActive(false);
                }
                else if (_buffTxt != null)
                {
                    _buffTxt.text = $"{ShrineLabel(_activeKind)}  •  {_buffLeft:F0}s";
                }
            }

            var hero = EterniusHeroController.Instance;
            for (int i = 0; i < _shrines.Count; i++)
            {
                var s = _shrines[i];
                if (s.root == null || s.used) continue;
                if (s.orb != null)
                {
                    s.orb.Rotate(Vector3.up, 85f * dt, Space.World);
                    s.orb.localPosition = new Vector3(0f, 1.75f + Mathf.Sin(Time.time * 2.5f + i) * 0.18f, 0f);
                }
                if (hero != null && Vector2.Distance(new Vector2(hero.transform.position.x, hero.transform.position.z), new Vector2(s.root.position.x, s.root.position.z)) <= 2.6f)
                    ActivateShrine(s);
            }

            ScanForElites();
            UpdateElites(hero, dt);
        }

        private void ActivateShrine(ShrineEntry s)
        {
            s.used = true;
            if (s.orb != null) s.orb.gameObject.SetActive(false);
            if (s.light != null) s.light.intensity = 0.5f;

            ResetBuffs();
            _activeKind = s.kind;
            _buffLeft = 20f;
            if (s.kind == ShrineKind.Power) ActiveShrineDamageMult = 1.40f;
            else if (s.kind == ShrineKind.Aegis) ActiveShrineDamageTakenMult = 0.55f;
            else ActiveShrineCritBonus = 0.30f;

            Color col = ShrineColor(s.kind);
            EterniusVFX.SpawnTransformPillar(s.root.position, col);
            EterniusAudio.Instance?.PlayGateOpen();
            EterniusGameLoop.Instance?.ShowBanner($"{ShrineLabel(s.kind)} — 20s!", 3.0f);

            if (_buffChip != null)
            {
                _buffChip.SetActive(true);
                if (_buffAccent != null) _buffAccent.color = col;
                if (_buffTxt != null) _buffTxt.text = $"{ShrineLabel(s.kind)}  •  20s";
            }
        }

        private void ScanForElites()
        {
            var list = EterniusCombatTarget.ActiveTargets;
            for (int i = 0; i < list.Count; i++)
            {
                if (!(list[i] is EterniusEnemy en) || !en.IsAlive || _seenEnemies.Contains(en)) continue;
                _seenEnemies.Add(en);
                _enemyCounter++;

                if (en.IsGuardian || _enemyCounter % 4 == 0)
                {
                    string affix = Affixes[(_enemyCounter + 1) % Affixes.Length];
                    // ice belongs on the cold levels, not in a jungle or a desert
                    if (affix == "Frostbound" && EterniusMobs.Here != EterniusMobs.Place.Cold) affix = Affixes[_enemyCounter % 3];
                    en.DisplayName = $"{affix} {en.DisplayName}";
                    en.MaxHp = Mathf.Round(en.MaxHp * 1.35f);
                    en.Hp = en.MaxHp;
                    en.CoinReward = Mathf.RoundToInt(en.CoinReward * 2.5f);
                    en.XpReward = Mathf.RoundToInt(en.XpReward * 2.2f);
                    Color aura = affix switch
                    {
                        "Vampiric" => new Color(0.92f, 0.16f, 0.28f),
                        "Arcane" => new Color(0.76f, 0.34f, 1f),
                        "Frenzied" => new Color(1f, 0.52f, 0.12f),
                        _ => new Color(0.38f, 0.85f, 1f),
                    };
                    EterniusVFX.AttachAmbientAura(en.transform, aura, 1.05f, 10f);
                    _elites.Add(new EliteEntry { enemy = en, affix = affix, timer = 3.5f });
                }
            }
        }

        private void UpdateElites(EterniusHeroController hero, float dt)
        {
            if (hero == null || (EterniusGameLoop.Instance != null && EterniusGameLoop.Instance.State != RunState.Running))
                return;

            for (int i = _elites.Count - 1; i >= 0; i--)
            {
                var el = _elites[i];
                if (el.enemy == null || !el.enemy.IsAlive) { _elites.RemoveAt(i); continue; }
                float dist = Vector3.Distance(el.enemy.transform.position, hero.transform.position);
                if (dist > 20f) continue;

                if (el.affix == "Frenzied" && el.enemy.Hp < el.enemy.MaxHp * 0.5f)
                    el.enemy.MoveSpeed = Mathf.Max(el.enemy.MoveSpeed, 4.8f);

                el.timer -= dt;
                if (el.timer > 0f) continue;

                if (el.affix == "Arcane")
                {
                    el.timer = 6.0f;
                    EterniusHeroController.SpawnExpandingRing(el.enemy.transform.position + Vector3.up * 0.25f, 5.2f, new Color(0.76f, 0.34f, 1f), 0.5f);
                    if (dist <= 5.2f) hero.ReceiveEnemyHit(el.enemy.AttackDamage * 0.85f);
                }
                else if (el.affix == "Frostbound")
                {
                    el.timer = 5.0f;
                    Vector3 origin = el.enemy.TargetCenter;
                    Vector3 dir = (hero.transform.position + Vector3.up * 1f - origin).normalized;
                    EterniusProjectile.Spawn(origin, dir, false, el.enemy.AttackDamage * 0.8f, 10.5f, 18f, 0.22f, new Color(0.38f, 0.85f, 1f));
                }
                else
                {
                    el.timer = 5.5f;
                    if (el.affix == "Vampiric")
                        el.enemy.Hp = Mathf.Min(el.enemy.MaxHp, el.enemy.Hp + el.enemy.MaxHp * 0.08f);
                }
            }
        }

        private void BuildBuffChipUI()
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvasGo = new GameObject("ShrineBuffCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 19;
            var scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _buffChip = new GameObject("ShrineBuffChip");
            _buffChip.transform.SetParent(canvasGo.transform, false);
            var rt = _buffChip.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(20f, 188f);
            rt.sizeDelta = new Vector2(310f, 34f);

            var bg = _buffChip.AddComponent<UnityEngine.UI.Image>();
            bg.color = new Color(0.06f, 0.05f, 0.09f, 0.86f);
            bg.raycastTarget = false;

            var acc = new GameObject("Accent");
            acc.transform.SetParent(_buffChip.transform, false);
            var aRt = acc.AddComponent<RectTransform>();
            aRt.anchorMin = new Vector2(0f, 0f);
            aRt.anchorMax = new Vector2(0f, 1f);
            aRt.offsetMin = Vector2.zero;
            aRt.offsetMax = new Vector2(5f, 0f);
            _buffAccent = acc.AddComponent<UnityEngine.UI.Image>();
            _buffAccent.raycastTarget = false;

            var tGo = new GameObject("Text");
            tGo.transform.SetParent(_buffChip.transform, false);
            var tRt = tGo.AddComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero;
            tRt.anchorMax = Vector2.one;
            tRt.offsetMin = new Vector2(12f, 0f);
            tRt.offsetMax = new Vector2(-8f, 0f);
            _buffTxt = tGo.AddComponent<UnityEngine.UI.Text>();
            _buffTxt.font = font;
            _buffTxt.fontStyle = FontStyle.Bold;
            _buffTxt.fontSize = 13;
            _buffTxt.alignment = TextAnchor.MiddleLeft;
            _buffTxt.color = new Color(0.96f, 0.92f, 0.82f);
            _buffTxt.raycastTarget = false;

            _buffChip.SetActive(false);
        }

        private void OnDestroy()
        {
            ResetBuffs();
            for (int i = 0; i < _mats.Count; i++)
                if (_mats[i] != null) Destroy(_mats[i]);
            _mats.Clear();
            if (_instance == this) _instance = null;
        }
    }
}
