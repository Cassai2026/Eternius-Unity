// Minimap for dungeons and the open world. M cycles corner / big map / hidden; click the big or corner map to walk there.

using System.Collections.Generic;
using Eternius.Core;
using Eternius.Data;
using Eternius.Gameplay;
using Eternius.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Eternius.UI
{
    public class EterniusMinimap : MonoBehaviour
    {
        private const int TexSize = 256;
        private const float DungeonWorldHalf = 62f * Eternius.World.EterniusLevelScale.Factor;

        private enum MapMode { Corner, Expanded, Hidden }
        private MapMode _mode = MapMode.Corner;

        private Texture2D _tex;
        private Color32[] _pixels;
        private Color32[] _basePixels;

        private RectTransform _frameRt;
        private RawImage _image;
        private Text _modeHint;
        private Transform _labelLayer;
        private readonly List<Text> _gateLabels = new List<Text>();

        private EterniusLevelLoader _loader;
        private EterniusOpenWorld _openWorld;
        private Vector2 _worldMin = new Vector2(-DungeonWorldHalf, -DungeonWorldHalf);
        private Vector2 _worldSize = new Vector2(DungeonWorldHalf * 2f, DungeonWorldHalf * 2f);
        private Vector3 _villagePos = new Vector3(33.78f, 0f, 38.51f);
        private bool _isOpenWorld;
        private float _nextUpdate;

        // Palette
        private readonly Color32 _colBg = new Color32(18, 15, 28, 225);
        private readonly Color32 _colWater = new Color32(24, 52, 82, 240);
        private readonly Color32 _colRoad = new Color32(196, 166, 118, 255);
        private readonly Color32 _colVillage = new Color32(255, 232, 160, 255);
        private readonly Color32 _colGateOpen = new Color32(255, 198, 48, 255);
        private readonly Color32 _colGateCleared = new Color32(68, 226, 148, 255);
        private readonly Color32 _colGateLocked = new Color32(115, 110, 125, 255);
        private readonly Color32 _colGatePulse = new Color32(255, 250, 210, 255);
        private readonly Color32 _colBarrier = new Color32(255, 168, 52, 255);
        private readonly Color32 _colHero = new Color32(255, 255, 255, 255);
        private readonly Color32 _colLight = new Color32(255, 218, 72, 255);
        private readonly Color32 _colWell = new Color32(188, 76, 255, 255);
        private readonly Color32 _colEnemy = new Color32(240, 68, 78, 255);
        private readonly Color32 _colCamp = new Color32(190, 72, 72, 180);
        private readonly Color32 _colChest = new Color32(82, 222, 255, 255);

        private void Start()
        {
            _loader = FindAnyObjectByType<EterniusLevelLoader>();
            _openWorld = FindAnyObjectByType<EterniusOpenWorld>();
            _isOpenWorld = _openWorld != null;

            if (_isOpenWorld && Terrain.activeTerrain != null)
            {
                var tPos = Terrain.activeTerrain.transform.position;
                var tSize = Terrain.activeTerrain.terrainData.size;
                _worldMin = new Vector2(tPos.x, tPos.z);
                _worldSize = new Vector2(tSize.x, tSize.z);
            }
            else if (_isOpenWorld)
            {
                _worldMin = new Vector2(_villagePos.x - 500f, _villagePos.z - 500f);
                _worldSize = new Vector2(1000f, 1000f);
            }

            _tex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            _pixels = new Color32[TexSize * TexSize];
            _basePixels = new Color32[TexSize * TexSize];

            BuildUI();
            if (_isOpenWorld) BakeOpenWorldTerrain();
            else BakeDungeonRoads();
            ApplyMode();
            StartCoroutine(PhotographWorld());
        }

        // Once the scenery is in place, photograph it from straight above and use that as the map.
        private System.Collections.IEnumerator PhotographWorld()
        {
            yield return new WaitForSecondsRealtime(1.5f);

            float top = 400f;
            var camGo = new GameObject("MapCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.orthographic = true;
            cam.orthographicSize = _worldSize.y * 0.5f;
            cam.aspect = _worldSize.x / Mathf.Max(1f, _worldSize.y);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.06f, 0.11f);
            cam.nearClipPlane = 1f;
            cam.farClipPlane = top + 300f;
            camGo.transform.position = new Vector3(_worldMin.x + _worldSize.x * 0.5f, top, _worldMin.y + _worldSize.y * 0.5f);
            camGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            var rt = RenderTexture.GetTemporary(TexSize, TexSize, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            var request = new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = rt };
            if (UnityEngine.Rendering.RenderPipeline.SupportsRenderRequest(cam, request))
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(cam, request);
            RenderSettings.fog = fog;

            var before = RenderTexture.active;
            RenderTexture.active = rt;
            var shot = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false);
            shot.ReadPixels(new Rect(0, 0, TexSize, TexSize), 0, 0);
            shot.Apply();
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(rt);
            Destroy(camGo);

            var px = shot.GetPixels32();
            Destroy(shot);

            // night scenes photograph very dark, so lift them to a readable level
            float sum = 0f;
            for (int i = 0; i < px.Length; i += 37) sum += (px[i].r + px[i].g + px[i].b) / 765f;
            float average = sum / Mathf.Max(1, px.Length / 37);
            if (average < 0.005f) yield break; // nothing was photographed: keep the drawn map
            float gamma = Mathf.Clamp(Mathf.Log(0.36f) / Mathf.Log(average), 0.45f, 1f);
            var lift = new byte[256];
            for (int i = 0; i < 256; i++) lift[i] = (byte)(Mathf.Pow(i / 255f, gamma) * 255f);
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(lift[px[i].r], lift[px[i].g], lift[px[i].b], 255);
            System.Array.Copy(px, _basePixels, px.Length);
            if (!_isOpenWorld) DrawRoadsAndGate();
        }

        private void BuildUI()
        {
            var canvasGo = new GameObject("EterniusMinimapCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 11;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var frameGo = new GameObject("MinimapFrame");
            frameGo.transform.SetParent(canvasGo.transform, false);
            _frameRt = frameGo.AddComponent<RectTransform>();
            var fImg = frameGo.AddComponent<Image>();
            fImg.color = new Color(0.86f, 0.68f, 0.32f, 1f);
            frameGo.AddComponent<Outline>().effectColor = new Color(0.07f, 0.05f, 0.09f, 1f);
            var outline = frameGo.AddComponent<Outline>();
            outline.effectColor = new Color(0.45f, 0.32f, 0.12f, 1f);
            outline.effectDistance = new Vector2(3f, -3f);

            var mapGo = new GameObject("MinimapImage");
            mapGo.transform.SetParent(frameGo.transform, false);
            var mRt = mapGo.AddComponent<RectTransform>();
            mRt.anchorMin = Vector2.zero;
            mRt.anchorMax = Vector2.one;
            mRt.offsetMin = new Vector2(4f, 4f);
            mRt.offsetMax = new Vector2(-4f, -4f);
            _image = mapGo.AddComponent<RawImage>();
            _image.texture = _tex;

            foreach (var corner in new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) })
            {
                var gem = new GameObject("Gem").AddComponent<Image>();
                gem.transform.SetParent(frameGo.transform, false);
                gem.color = new Color(0.45f, 0.12f, 0.5f);
                gem.raycastTarget = false;
                gem.rectTransform.anchorMin = gem.rectTransform.anchorMax = corner;
                gem.rectTransform.sizeDelta = new Vector2(14f, 14f);
                gem.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                gem.gameObject.AddComponent<Outline>().effectColor = new Color(1f, 0.82f, 0.4f, 1f);
            }

            var click = mapGo.AddComponent<MapClickRelay>();
            click.OnClickNormalized = OnMapClicked;

            var labelsGo = new GameObject("GateLabels");
            labelsGo.transform.SetParent(mapGo.transform, false);
            var lRt = labelsGo.AddComponent<RectTransform>();
            lRt.anchorMin = Vector2.zero;
            lRt.anchorMax = Vector2.one;
            lRt.offsetMin = lRt.offsetMax = Vector2.zero;
            _labelLayer = labelsGo.transform;

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_isOpenWorld && _openWorld.dungeonGates != null)
            {
                for (int i = 0; i < _openWorld.dungeonGates.Count; i++)
                {
                    var g = _openWorld.dungeonGates[i];
                    if (g == null) continue;
                    var tGo = new GameObject($"GateLbl_{i + 1}");
                    tGo.transform.SetParent(_labelLayer, false);
                    var rt = tGo.AddComponent<RectTransform>();
                    Vector2 uv = WorldToUV(g.position);
                    rt.anchorMin = rt.anchorMax = uv;
                    rt.pivot = new Vector2(0.5f, 0f);
                    rt.anchoredPosition = new Vector2(0f, 8f);
                    rt.sizeDelta = new Vector2(120f, 22f);
                    var txt = tGo.AddComponent<Text>();
                    txt.font = font;
                    txt.fontSize = 13;
                    txt.alignment = TextAnchor.LowerCenter;
                    txt.color = new Color(1f, 0.94f, 0.72f, 0.95f);
                    txt.raycastTarget = false;
                    var entry = EterniusGameLoop.Instance?.GetGateEntry(i);
                    txt.text = entry != null ? $"{i + 1}. {entry.name}" : $"Gate {i + 1}";
                    tGo.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.9f);
                    _gateLabels.Add(txt);
                }
            }

            var hintGo = new GameObject("MapHint");
            hintGo.transform.SetParent(frameGo.transform, false);
            var hRt = hintGo.AddComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 0f);
            hRt.anchorMax = new Vector2(1f, 0f);
            hRt.pivot = new Vector2(0.5f, 1f);
            hRt.anchoredPosition = new Vector2(0f, -4f);
            hRt.sizeDelta = new Vector2(0f, 22f);
            _modeHint = hintGo.AddComponent<Text>();
            _modeHint.font = font;
            _modeHint.fontSize = 13;
            _modeHint.alignment = TextAnchor.UpperCenter;
            _modeHint.color = new Color(0.95f, 0.88f, 0.68f, 0.9f);
            _modeHint.raycastTarget = false;
            _modeHint.text = _isOpenWorld ? "[M] World Map" : "[M] Map";
            hintGo.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.85f);
        }

        private void ApplyMode()
        {
            if (_frameRt == null) return;
            _frameRt.gameObject.SetActive(_mode != MapMode.Hidden);
            if (_labelLayer != null) _labelLayer.gameObject.SetActive(_mode == MapMode.Expanded);

            if (_mode == MapMode.Corner)
            {
                _frameRt.anchorMin = _frameRt.anchorMax = _frameRt.pivot = new Vector2(1f, 1f);
                _frameRt.anchoredPosition = new Vector2(-24f, -24f);
                _frameRt.sizeDelta = new Vector2(216f, 216f);
                _image.color = Color.white;
                if (_modeHint != null) _modeHint.text = _isOpenWorld ? "[M] Expand Map" : "[M] Map";
            }
            else if (_mode == MapMode.Expanded)
            {
                _frameRt.anchorMin = _frameRt.anchorMax = _frameRt.pivot = new Vector2(0.5f, 0.5f);
                _frameRt.anchoredPosition = Vector2.zero;
                _frameRt.sizeDelta = new Vector2(680f, 680f);
                _image.color = new Color(1f, 1f, 1f, 0.92f);
                if (_modeHint != null) _modeHint.text = "[M] Hide  |  Click map to travel";
            }
        }

        private void BakeOpenWorldTerrain()
        {
            var terrain = Terrain.activeTerrain;
            if (terrain == null || terrain.terrainData == null)
            {
                for (int i = 0; i < _basePixels.Length; i++) _basePixels[i] = _colBg;
                return;
            }

            var td = terrain.terrainData;
            int hmRes = td.heightmapResolution;
            int amRes = td.alphamapResolution;
            int layers = td.alphamapLayers;
            float[,] heights = td.GetHeights(0, 0, hmRes, hmRes);
            float[,,] alphas = layers > 0 ? td.GetAlphamaps(0, 0, amRes, amRes) : null;
            float baseY = terrain.transform.position.y;
            float scaleY = td.size.y;

            for (int py = 0; py < TexSize; py++)
            {
                float v = py / (float)(TexSize - 1);
                int hy = Mathf.Clamp(Mathf.RoundToInt(v * (hmRes - 1)), 0, hmRes - 1);
                int ay = Mathf.Clamp(Mathf.RoundToInt(v * (amRes - 1)), 0, amRes - 1);

                for (int px = 0; px < TexSize; px++)
                {
                    float u = px / (float)(TexSize - 1);
                    int hx = Mathf.Clamp(Mathf.RoundToInt(u * (hmRes - 1)), 0, hmRes - 1);
                    int ax = Mathf.Clamp(Mathf.RoundToInt(u * (amRes - 1)), 0, amRes - 1);

                    float worldH = baseY + heights[hy, hx] * scaleY;
                    float road = (alphas != null && layers > 1) ? alphas[ay, ax, 1] : 0f;
                    float cliff = (alphas != null && layers > 2) ? alphas[ay, ax, 2] : 0f;

                    Color32 c;
                    if (worldH < -2.0f)
                    {
                        c = _colWater;
                    }
                    else
                    {
                        // Classic FF world map elevation tint: lush valley -> highland olive -> mountain stone
                        float elev = Mathf.Clamp01((worldH + 2f) / 38f);
                        float shade = 0.72f + elev * 0.45f;
                        // Simple directional hillshade from NW
                        float hL = heights[hy, Mathf.Max(0, hx - 2)];
                        float hR = heights[hy, Mathf.Min(hmRes - 1, hx + 2)];
                        float hD = heights[Mathf.Max(0, hy - 2), hx];
                        float hU = heights[Mathf.Min(hmRes - 1, hy + 2), hx];
                        float hill = Mathf.Clamp((hL - hR + hU - hD) * 6f, -0.18f, 0.18f);
                        shade = Mathf.Clamp(shade + hill, 0.45f, 1.25f);

                        Color land = Color.Lerp(new Color(0.24f, 0.46f, 0.24f), new Color(0.46f, 0.44f, 0.36f), elev);
                        land = Color.Lerp(land, new Color(0.50f, 0.48f, 0.52f), cliff * 0.85f);
                        land = Color.Lerp(land, new Color(0.82f, 0.70f, 0.48f), Mathf.Clamp01(road * 1.4f));
                        land *= shade;
                        c = new Color32(
                            (byte)Mathf.Clamp(Mathf.RoundToInt(land.r * 255f), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt(land.g * 255f), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt(land.b * 255f), 0, 255),
                            235);
                    }
                    _basePixels[py * TexSize + px] = c;
                }
            }

            // Crisp road line connecting Village -> Gate 0 and Gate 1..13 so roads remain readable at 200x200
            if (_openWorld.dungeonGates != null && _openWorld.dungeonGates.Count > 0)
            {
                var vPx = WorldToPixel(_villagePos);
                if (_openWorld.dungeonGates[0] != null)
                {
                    var g0 = WorldToPixel(_openWorld.dungeonGates[0].position);
                    DrawLine(_basePixels, vPx.x, vPx.y, g0.x, g0.y, _colRoad, 1);
                }
                if (_openWorld.dungeonGates.Count > 1 && _openWorld.dungeonGates[1] != null)
                {
                    var g1 = WorldToPixel(_openWorld.dungeonGates[1].position);
                    DrawLine(_basePixels, vPx.x, vPx.y, g1.x, g1.y, _colRoad, 1);
                }
                for (int i = 2; i < _openWorld.dungeonGates.Count; i++)
                {
                    if (_openWorld.dungeonGates[i - 1] == null || _openWorld.dungeonGates[i] == null) continue;
                    var a = WorldToPixel(_openWorld.dungeonGates[i - 1].position);
                    var b = WorldToPixel(_openWorld.dungeonGates[i].position);
                    DrawLine(_basePixels, a.x, a.y, b.x, b.y, _colRoad, 1);
                }
            }

            // Village marker (square)
            var vp = WorldToPixel(_villagePos);
            DrawSquare(_basePixels, vp.x, vp.y, 4, _colVillage);
        }

        private void BakeDungeonRoads()
        {
            for (int i = 0; i < _basePixels.Length; i++) _basePixels[i] = _colBg;
            DrawRoadsAndGate();
        }

        private void DrawRoadsAndGate()
        {
            var lvl = _loader?.LoadedLevel;
            if (lvl?.roadSegmentsMeters != null)
            {
                foreach (var seg in lvl.roadSegmentsMeters)
                {
                    if (seg == null || seg.Length < 2) continue;
                    var a = WorldToPixel(EterniusCoords.ToUnityPos(seg[0]));
                    var b = WorldToPixel(EterniusCoords.ToUnityPos(seg[1]));
                    DrawLine(_basePixels, a.x, a.y, b.x, b.y, _colRoad, 2);
                }
            }
            if (lvl?.greatGate?.posMeters != null)
            {
                var gp = WorldToPixel(EterniusCoords.ToUnityPos(lvl.greatGate.posMeters));
                DrawDot(_basePixels, gp.x, gp.y, 4, _colGateCleared);
            }
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (!Eternius.Core.EterniusKeys.PanelOpen && kb != null && kb.mKey.wasPressedThisFrame && (EterniusGameLoop.Instance == null || !EterniusGameLoop.Instance.IsPaused))
            {
                _mode = (MapMode)(((int)_mode + 1) % 3);
                ApplyMode();
            }

            if (_mode == MapMode.Hidden || _tex == null || Time.unscaledTime < _nextUpdate) return;
            _nextUpdate = Time.unscaledTime + 0.12f;

            System.Array.Copy(_basePixels, _pixels, _pixels.Length);

            if (_isOpenWorld) DrawOpenWorldDynamic();
            else DrawDungeonDynamic();

            // Hero directional chevron
            var hero = EterniusHeroController.Instance;
            if (hero != null)
            {
                var hp = WorldToPixel(hero.transform.position);
                DrawHeroArrow(_pixels, hp.x, hp.y, hero.transform.forward);
            }

            _tex.SetPixels32(_pixels);
            _tex.Apply(false);
        }

        private void DrawOpenWorldDynamic()
        {
            var hero = EterniusHeroController.Instance;
            var loop = EterniusGameLoop.Instance;
            var save = EterniusSaveSystem.Current;

            // Monster camps (subtle red ticks)
            if (_openWorld.camps != null)
            {
                for (int i = 0; i < _openWorld.camps.Count; i++)
                {
                    var cp = WorldToPixel(_openWorld.camps[i]);
                    DrawDot(_pixels, cp.x, cp.y, 1, _colCamp);
                }
            }

            // Active spawned enemies
            foreach (var t in EterniusCombatTarget.ActiveTargets)
            {
                if (t == null || !t.IsAlive) continue;
                var ep = WorldToPixel(t.transform.position);
                DrawDot(_pixels, ep.x, ep.y, 2, _colEnemy);
            }

            // 14 Dungeon Gates (status-colored + pulse ring on nearest gate)
            int nearestIdx = -1;
            float nearestSqr = float.MaxValue;
            if (hero != null && _openWorld.dungeonGates != null)
            {
                for (int i = 0; i < _openWorld.dungeonGates.Count; i++)
                {
                    var g = _openWorld.dungeonGates[i];
                    if (g == null) continue;
                    float s = (g.position - hero.transform.position).sqrMagnitude;
                    if (s < nearestSqr) { nearestSqr = s; nearestIdx = i; }
                }
            }

            bool pulseOn = (Mathf.FloorToInt(Time.unscaledTime * 3f) % 2) == 0;
            if (_openWorld.dungeonGates != null)
            {
                for (int i = 0; i < _openWorld.dungeonGates.Count; i++)
                {
                    var g = _openWorld.dungeonGates[i];
                    if (g == null) continue;
                    var entry = loop?.GetGateEntry(i);
                    bool cleared = entry != null && save.clearedGateIds != null && save.clearedGateIds.Contains(entry.id);
                    
                    Color32 col = cleared ? _colGateCleared : _colGateOpen;
                    var gp = WorldToPixel(g.position);
                    if (i == nearestIdx && pulseOn)
                        DrawRing(_pixels, gp.x, gp.y, 6, _colGatePulse);
                    DrawDot(_pixels, gp.x, gp.y, 3, col);
                }
            }
        }

        private void DrawDungeonDynamic()
        {
            if (_loader?.SpawnedBarriers != null)
            {
                foreach (var b in _loader.SpawnedBarriers)
                {
                    if (b == null || !b.activeSelf) continue;
                    var p = WorldToPixel(b.transform.position);
                    DrawDot(_pixels, p.x, p.y, 3, _colBarrier);
                }
            }
            if (_loader?.SpawnedChests != null)
            {
                foreach (var c in _loader.SpawnedChests)
                {
                    if (c == null) continue;
                    var ci = c.GetComponent<EterniusChestInteractable>();
                    if (ci != null && ci.Opened) continue;
                    var p = WorldToPixel(c.transform.position);
                    DrawDot(_pixels, p.x, p.y, 2, _colChest);
                }
            }
            foreach (var t in EterniusCombatTarget.ActiveTargets)
            {
                if (t == null || !t.IsAlive) continue;
                var p = WorldToPixel(t.transform.position);
                if (t.IsBoss) DrawDot(_pixels, p.x, p.y, 4, _colEnemy);
                else if (t is EterniusDarkWell) DrawDot(_pixels, p.x, p.y, 3, _colWell);
                else DrawDot(_pixels, p.x, p.y, 2, _colEnemy);
            }
        }

        private void OnMapClicked(Vector2 uv)
        {
            if (!_isOpenWorld) return;
            var hero = EterniusHeroController.Instance;
            if (hero == null) return;

            float wx = _worldMin.x + Mathf.Clamp01(uv.x) * _worldSize.x;
            float wz = _worldMin.y + Mathf.Clamp01(uv.y) * _worldSize.y;
            float wy = Terrain.activeTerrain != null
                ? Terrain.activeTerrain.SampleHeight(new Vector3(wx, 0f, wz)) + Terrain.activeTerrain.transform.position.y
                : hero.transform.position.y;

            hero.MoveToWorldPoint(new Vector3(wx, wy, wz));
        }

        private Vector2 WorldToUV(Vector3 w)
        {
            float u = Mathf.Clamp01((w.x - _worldMin.x) / Mathf.Max(1f, _worldSize.x));
            float v = Mathf.Clamp01((w.z - _worldMin.y) / Mathf.Max(1f, _worldSize.y));
            return new Vector2(u, v);
        }

        private Vector2Int WorldToPixel(Vector3 w)
        {
            var uv = WorldToUV(w);
            return new Vector2Int(Mathf.RoundToInt(uv.x * (TexSize - 1)), Mathf.RoundToInt(uv.y * (TexSize - 1)));
        }

        private void DrawHeroArrow(Color32[] buf, int cx, int cy, Vector3 fwd)
        {
            Vector2 d = new Vector2(fwd.x, fwd.z);
            if (d.sqrMagnitude < 0.001f) d = Vector2.up;
            else d.Normalize();
            Vector2 r = new Vector2(d.y, -d.x);

            DrawDot(buf, cx, cy, 3, _colHero);
            int tipX = Mathf.RoundToInt(cx + d.x * 6f);
            int tipY = Mathf.RoundToInt(cy + d.y * 6f);
            DrawLine(buf, cx, cy, tipX, tipY, _colHero, 1);
            int lwX = Mathf.RoundToInt(cx + (d.x - r.x) * 3f);
            int lwY = Mathf.RoundToInt(cy + (d.y - r.y) * 3f);
            int rwX = Mathf.RoundToInt(cx + (d.x + r.x) * 3f);
            int rwY = Mathf.RoundToInt(cy + (d.y + r.y) * 3f);
            DrawDot(buf, lwX, lwY, 1, _colHero);
            DrawDot(buf, rwX, rwY, 1, _colHero);
        }

        private static void DrawDot(Color32[] buf, int cx, int cy, int r, Color32 col)
        {
            int r2 = r * r;
            for (int y = -r; y <= r; y++)
            {
                int py = cy + y;
                if (py < 0 || py >= TexSize) continue;
                for (int x = -r; x <= r; x++)
                {
                    int px = cx + x;
                    if (px < 0 || px >= TexSize || x * x + y * y > r2) continue;
                    buf[py * TexSize + px] = col;
                }
            }
        }

        private static void DrawRing(Color32[] buf, int cx, int cy, int r, Color32 col)
        {
            int inner2 = (r - 1) * (r - 1);
            int outer2 = r * r;
            for (int y = -r; y <= r; y++)
            {
                int py = cy + y;
                if (py < 0 || py >= TexSize) continue;
                for (int x = -r; x <= r; x++)
                {
                    int px = cx + x;
                    int d2 = x * x + y * y;
                    if (px < 0 || px >= TexSize || d2 > outer2 || d2 < inner2) continue;
                    buf[py * TexSize + px] = col;
                }
            }
        }

        private static void DrawSquare(Color32[] buf, int cx, int cy, int half, Color32 col)
        {
            for (int y = -half; y <= half; y++)
            {
                int py = cy + y;
                if (py < 0 || py >= TexSize) continue;
                for (int x = -half; x <= half; x++)
                {
                    int px = cx + x;
                    if (px < 0 || px >= TexSize) continue;
                    buf[py * TexSize + px] = col;
                }
            }
        }

        private static void DrawLine(Color32[] buf, int x0, int y0, int x1, int y1, Color32 col, int r)
        {
            int steps = Mathf.Max(1, Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)));
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps;
                DrawDot(buf, Mathf.RoundToInt(Mathf.Lerp(x0, x1, t)), Mathf.RoundToInt(Mathf.Lerp(y0, y1, t)), r, col);
            }
        }

        private void OnDestroy()
        {
            if (_tex != null) Destroy(_tex);
        }

        private class MapClickRelay : MonoBehaviour, IPointerClickHandler
        {
            public System.Action<Vector2> OnClickNormalized;

            public void OnPointerClick(PointerEventData eventData)
            {
                if (OnClickNormalized == null) return;
                var rt = (RectTransform)transform;
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, eventData.position, eventData.pressEventCamera, out var local))
                    return;
                var rect = rt.rect;
                Vector2 uv = new Vector2((local.x - rect.x) / rect.width, (local.y - rect.y) / rect.height);
                OnClickNormalized(uv);
            }
        }
    }
}
