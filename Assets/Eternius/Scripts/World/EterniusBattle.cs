using System.Collections;
using System.Collections.Generic;
using Eternius.Core;
using Eternius.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace Eternius.World
{
    /// <summary>
    /// Final Fantasy style encounters in the open world. Monsters wander harmlessly; walking into
    /// one flashes the screen and takes you to a separate battlefield for a live fight.
    /// </summary>
    public class EterniusBattle : MonoBehaviour
    {
        private const float ArenaRadius = 15f;
        private static readonly Vector3 ArenaCentre = new Vector3(-3000f, 0f, -3000f); // far off the world map

        public bool Active { get; private set; }
        private Vector3 _centre, _returnTo;
        private GameObject _arena, _minimap;
        private GameObject _ring;
        private readonly List<EterniusEnemy> _foes = new List<EterniusEnemy>();
        private Image _flash, _barTop, _barBottom;
        private Text _title;
        private EterniusCameraRig _rig;
        private float _exploreRadius;

        private void Awake()
        {
            var canvasGo = new GameObject("BattleCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            _flash = Panel(canvasGo.transform, new Vector2(0f, 0f), new Vector2(1f, 1f));
            _barTop = Panel(canvasGo.transform, new Vector2(0f, 1f), new Vector2(1f, 1f));
            _barBottom = Panel(canvasGo.transform, new Vector2(0f, 0f), new Vector2(1f, 0f));

            _title = new GameObject("Title").AddComponent<Text>();
            _title.transform.SetParent(canvasGo.transform, false);
            _title.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _title.fontSize = 110;
            _title.fontStyle = FontStyle.BoldAndItalic;
            _title.alignment = TextAnchor.MiddleCenter;
            _title.horizontalOverflow = HorizontalWrapMode.Overflow;
            _title.verticalOverflow = VerticalWrapMode.Overflow;
            _title.color = Color.clear;
            _title.raycastTarget = false;
            _title.gameObject.AddComponent<Outline>().effectDistance = new Vector2(4f, -4f);
        }

        private static Image Panel(Transform parent, Vector2 min, Vector2 max)
        {
            var img = new GameObject("Panel").AddComponent<Image>();
            img.transform.SetParent(parent, false);
            var rt = img.rectTransform;
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.pivot = new Vector2(0.5f, min.y);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            img.color = Color.clear;
            img.raycastTarget = false;
            return img;
        }

        public void Begin(Vector3 where, List<string> kinds, EterniusAssetCatalog catalog, System.Action onWon)
        {
            if (Active) return;
            Active = true;
            StartCoroutine(Fight(where, kinds, catalog, onWon));
        }

        private IEnumerator Fight(Vector3 where, List<string> kinds, EterniusAssetCatalog catalog, System.Action onWon)
        {
            var hero = EterniusHeroController.Instance;
            var loop = EterniusGameLoop.Instance;
            _centre = hero.transform.position;
            EterniusAudio.Instance?.PlayBossRoar();

            // swirl in: two white flashes, then black bars slam shut
            Time.timeScale = 0f;
            for (float t = 0f; t < 0.45f; t += Time.unscaledDeltaTime)
            {
                _flash.color = new Color(1f, 1f, 1f, Mathf.Abs(Mathf.Sin(t / 0.45f * Mathf.PI * 2f)));
                yield return null;
            }
            _flash.color = Color.clear;
            for (float t = 0f; t < 0.3f; t += Time.unscaledDeltaTime)
            {
                Bars(t / 0.3f * 540f);
                yield return null;
            }
            Bars(540f);

            // set the stage behind the closed bars
            _returnTo = _centre;
            Vector3 toward = where - _centre;
            toward.y = 0f;
            toward = toward.sqrMagnitude > 0.01f ? toward.normalized : Vector3.forward;
            _arena = BuildArena();
            _centre = ArenaCentre;
            MoveHero(_centre - toward * 5f, toward);
            var minimap = GameObject.Find("EterniusMinimapCanvas");
            _minimap = minimap;
            if (_minimap != null) _minimap.SetActive(false);
            Physics.SyncTransforms();
            _foes.Clear();
            for (int i = 0; i < kinds.Count; i++)
            {
                float spread = (i - (kinds.Count - 1) * 0.5f) * 32f;
                Vector3 pos = _centre + Quaternion.Euler(0f, spread, 0f) * toward * 6f;
                var foe = EterniusEnemy.Spawn(catalog, loop?.GetArchetype(kinds[i]), kinds[i], pos, false, null, 0.9f, 0.85f, null, transform);
                foe.transform.rotation = Quaternion.LookRotation(-toward);
                _foes.Add(foe);
            }
            _ring = BuildRing(_centre);
            _ring.transform.SetParent(_arena.transform, true);
            _rig = FindAnyObjectByType<EterniusCameraRig>();
            if (_rig != null) { _exploreRadius = _rig.Radius; _rig.Radius = 12f; }
            EterniusAudio.Instance?.SetMusicIntensity(1f);

            for (float t = 0f; t < 0.7f; t += Time.unscaledDeltaTime)
            {
                Title("BATTLE!", new Color(1f, 0.82f, 0.3f), Mathf.Clamp01(t * 6f));
                _title.rectTransform.localScale = Vector3.one * Mathf.Lerp(2.4f, 1f, t * 4f);
                yield return null;
            }
            for (float t = 0f; t < 0.3f; t += Time.unscaledDeltaTime)
            {
                Bars(540f * (1f - t / 0.3f));
                Title("BATTLE!", new Color(1f, 0.82f, 0.3f), 1f - t / 0.3f);
                yield return null;
            }
            Bars(0f);
            Title("", Color.white, 0f);
            Time.timeScale = 1f;

            while (_foes.Exists(f => f != null && f.IsAlive)) yield return null;

            EterniusAudio.Instance?.PlayVictory();
            for (float t = 0f; t < 1.8f; t += Time.unscaledDeltaTime)
            {
                Title("VICTORY", new Color(1f, 0.92f, 0.55f), Mathf.Clamp01(Mathf.Min(t * 4f, (1.8f - t) * 3f)));
                _title.rectTransform.localScale = Vector3.one;
                yield return null;
            }
            Title("", Color.white, 0f);
            for (float t = 0f; t < 0.35f; t += Time.unscaledDeltaTime)
            {
                Bars(t / 0.35f * 540f);
                yield return null;
            }
            Bars(540f);
            _ring = null; // stop holding the hero inside the ring before sending them home
            MoveHero(_returnTo, toward);
            if (_minimap != null) _minimap.SetActive(true);
            Destroy(_arena);
            if (_rig != null) _rig.Radius = _exploreRadius;
            EterniusAudio.Instance?.SetMusicIntensity(0.25f);
            yield return new WaitForSecondsRealtime(0.25f);
            for (float t = 0f; t < 0.35f; t += Time.unscaledDeltaTime)
            {
                Bars(540f * (1f - t / 0.35f));
                yield return null;
            }
            Bars(0f);
            Active = false;
            onWon?.Invoke();
        }

        private static void MoveHero(Vector3 to, Vector3 facing)
        {
            var hero = EterniusHeroController.Instance;
            var cc = hero.GetComponent<CharacterController>();
            Vector3 delta = to + Vector3.up * 0.1f - hero.transform.position;
            if (cc != null) cc.enabled = false;
            hero.transform.SetPositionAndRotation(hero.transform.position + delta, Quaternion.LookRotation(facing));
            if (cc != null) cc.enabled = true;
            hero.StopMoving();
            // tell the camera we jumped, so it cuts instead of sweeping across the world
            foreach (Transform t in hero.GetComponentsInChildren<Transform>())
                Unity.Cinemachine.CinemachineCore.OnTargetObjectWarped(t, delta);
            Physics.SyncTransforms();
        }

        // A stone clearing ringed by the world's own trees and rocks, with fires round the edge.
        private static GameObject BuildArena()
        {
            var root = new GameObject("Battlefield");
            root.transform.position = ArenaCentre;

            const int sides = 72;
            const float outer = 70f;
            var verts = new Vector3[sides + 1];
            var uvs = new Vector2[sides + 1];
            var tris = new int[sides * 3];
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                verts[i + 1] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * outer;
                uvs[i + 1] = new Vector2(verts[i + 1].x, verts[i + 1].z) / 6f;
                tris[i * 3] = 0;
                tris[i * 3 + 1] = i == sides - 1 ? 1 : i + 2;
                tris[i * 3 + 2] = i + 1;
            }
            var mesh = new Mesh { name = "ArenaFloor", vertices = verts, uv = uvs, triangles = tris };
            mesh.RecalculateNormals();
            var floor = new GameObject("Floor");
            floor.transform.SetParent(root.transform, false);
            floor.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            var layers = Terrain.activeTerrain != null ? Terrain.activeTerrain.terrainData.terrainLayers : null;
            if (layers != null && layers.Length > 0)
            {
                var layer = layers[Mathf.Min(2, layers.Length - 1)]; // bare rock
                mat.SetTexture("_BaseMap", layer.diffuseTexture);
            }
            mat.SetColor("_BaseColor", new Color(0.62f, 0.56f, 0.68f));
            mat.SetFloat("_Smoothness", 0.1f);
            floor.AddComponent<MeshRenderer>().sharedMaterial = mat;
            floor.AddComponent<MeshCollider>().sharedMesh = mesh;

            var trees = new List<GameObject>();
            var rocks = new List<GameObject>();
            foreach (var t in Object.FindObjectsByType<Transform>())
            {
                if (trees.Count < 6 && (t.name.StartsWith("Pine_") || t.name.StartsWith("DeadTree") || t.name.StartsWith("TwistedTree"))) trees.Add(t.gameObject);
                else if (rocks.Count < 4 && t.name.StartsWith("Rock_Medium")) rocks.Add(t.gameObject);
                if (trees.Count >= 6 && rocks.Count >= 4) break;
            }
            var random = new System.Random(7);
            float Next(float min, float max) => min + (float)random.NextDouble() * (max - min);
            void Place(List<GameObject> from, int count, float near, float far, float small, float big)
            {
                for (int i = 0; from.Count > 0 && i < count; i++)
                {
                    float a = i * Mathf.PI * 2f / count + Next(-0.05f, 0.05f);
                    var at = ArenaCentre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Next(near, far);
                    var copy = Object.Instantiate(from[random.Next(from.Count)], at, Quaternion.Euler(0f, Next(0f, 360f), 0f), root.transform);
                    copy.transform.localScale = Vector3.one * Next(small, big);
                    var lod = copy.GetComponent<LODGroup>();
                    if (lod != null) Object.Destroy(lod);
                    foreach (var r in copy.GetComponentsInChildren<Renderer>()) { r.enabled = true; r.gameObject.layer = 0; }
                }
            }
            Place(rocks, 34, ArenaRadius + 2f, ArenaRadius + 4f, 0.8f, 1.8f);
            Place(trees, 40, ArenaRadius + 6f, ArenaRadius + 12f, 0.9f, 1.4f);
            Place(trees, 70, ArenaRadius + 14f, ArenaRadius + 34f, 1.1f, 1.8f);

            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f + 0.39f;
                var at = ArenaCentre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (ArenaRadius + 0.8f);
                var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                post.name = "Brazier";
                post.transform.SetParent(root.transform, false);
                post.transform.position = at + Vector3.up * 0.8f;
                post.transform.localScale = new Vector3(0.4f, 0.8f, 0.4f);
                post.GetComponent<Renderer>().sharedMaterial = mat;
                var fire = new GameObject("Fire");
                fire.transform.SetParent(root.transform, false);
                fire.transform.position = at + Vector3.up * 1.7f;
                EterniusVFX.AttachTorchFlame(fire.transform, Vector3.zero, true, 11f);
            }
            return root;
        }

        private void Bars(float height)
        {
            _barTop.rectTransform.sizeDelta = _barBottom.rectTransform.sizeDelta = new Vector2(0f, height);
            _barTop.color = _barBottom.color = height > 0f ? new Color(0.02f, 0.01f, 0.05f, 1f) : Color.clear;
        }

        private void Title(string text, Color colour, float alpha)
        {
            _title.text = text;
            colour.a = alpha;
            _title.color = colour;
        }

        private static GameObject BuildRing(Vector3 centre)
        {
            var root = new GameObject("BattleRing");
            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            mat.SetColor("_BaseColor", new Color(0.55f, 0.35f, 1f) * 2.2f);
            foreach (float lift in new[] { 0.15f, 0.55f })
            {
                var line = new GameObject("Edge").AddComponent<LineRenderer>();
                line.transform.SetParent(root.transform, false);
                line.loop = true;
                line.widthMultiplier = lift < 0.3f ? 0.14f : 0.04f;
                line.positionCount = 96;
                for (int n = 0; n < 96; n++)
                {
                    float a = n * Mathf.PI * 2f / 96f;
                    var p = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * ArenaRadius;
                    if (Terrain.activeTerrain != null) p.y = Terrain.activeTerrain.SampleHeight(p) + Terrain.activeTerrain.transform.position.y;
                    line.SetPosition(n, p + Vector3.up * lift);
                }
                line.sharedMaterial = mat;
            }
            return root;
        }

        // nobody leaves the ring until the fight is over
        private void LateUpdate()
        {
            var hero = EterniusHeroController.Instance;
            if (!Active || _ring == null || hero == null) return;
            Vector3 d = hero.transform.position - _centre;
            var flat = new Vector2(d.x, d.z);
            if (flat.magnitude <= ArenaRadius - 0.5f) return;
            flat = flat.normalized * (ArenaRadius - 0.5f);
            hero.transform.position = new Vector3(_centre.x + flat.x, hero.transform.position.y, _centre.z + flat.y);
            Physics.SyncTransforms();
        }
    }
}
