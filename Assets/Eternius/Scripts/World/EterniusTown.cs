using System.Collections.Generic;
using Eternius.Core;
using Eternius.Gameplay;
using Eternius.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Eternius.World
{
    /// <summary>Aurelhold, the town: a walled city on three levels with a market, an auction house and
    /// townsfolk. It stands well off the edge of the open world. H goes there and back.</summary>
    public class EterniusTown : MonoBehaviour
    {
        private static readonly Vector3 Origin = new Vector3(1600f, 0f, 0f);
        public static bool InTown { get; private set; }

        private EterniusOpenWorld _world;
        private GameObject _town;
        private Vector3 _arch, _return;
        private float _worldScale = 1f, _noArchUntil;
        private readonly List<Townsfolk> _folk = new List<Townsfolk>();
        private Townsfolk _talking;
        private EterniusAuctionHouse _auction;
        private string _worldTitle;
        private EterniusAssetCatalog _catalog;
        private Light _sun;
        private Quaternion _sunWas;
        private readonly List<(Vector3 at, string words, bool shut)> _portals = new List<(Vector3, string, bool)>();
        private bool _portalTaken;
        private Material _paving, _stone, _darkStone, _wood, _red, _cream, _gold, _water;

        private class Townsfolk
        {
            public string Name, Role, Line, Action;
            public Transform Body;
            public EterniusMixamoAnim Anim;
            public Vector3 From, To; // townsfolk who stroll walk between these
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            InTown = false;
            if (scene.name == EterniusOpenWorld.SceneName) new GameObject("Town").AddComponent<EterniusTown>();
        }

        private System.Collections.IEnumerator Start()
        {
            yield return new WaitForSeconds(0.6f); // the open world shrinks the hero and places them first
            _world = FindAnyObjectByType<EterniusOpenWorld>();
            var hero = EterniusHeroController.Instance;
            if (_world == null || hero == null) yield break;
            _catalog = _world.catalog;
            _auction = gameObject.AddComponent<EterniusAuctionHouse>();
            Materials();
            _arch = OnGround(hero.transform.position + new Vector3(11f, 0f, -3f));
            Gate(_arch, "AURELHOLD  -  town  (H)");
        }

        private static Vector3 OnGround(Vector3 p)
        {
            var t = Terrain.activeTerrain;
            if (t != null) p.y = t.SampleHeight(p) + t.transform.position.y;
            return p;
        }

        // ---------------------------------------------------------------- coming and going

        public void Enter()
        {
            var hero = EterniusHeroController.Instance;
            if (InTown || hero == null) return;
            if (_town == null) Build();
            _town.SetActive(true);
            InTown = true;
            _return = hero.transform.position;
            TurnSun();
            _worldScale = hero.transform.localScale.x;
            Move(hero, Origin + new Vector3(0f, 0.3f, 36f), 1f);
            var hud = FindAnyObjectByType<EterniusHUD>();
            if (hud != null && hud.ObjectiveLabel != null)
            {
                _worldTitle = hud.ObjectiveLabel.text;
                hud.ObjectiveLabel.text = "Aurelhold - the golden city";
            }
            EterniusGameLoop.Instance?.ShowBanner("Aurelhold. Portals to your levels are on the right, past the fountain. Press X to talk to people.", 5f);
        }

        public void Leave()
        {
            var hero = EterniusHeroController.Instance;
            if (!InTown || hero == null) return;
            Close();
            InTown = false;
            _noArchUntil = Time.time + 3f;
            Move(hero, _return + Vector3.up * 0.3f, _worldScale);
            var hud = FindAnyObjectByType<EterniusHUD>();
            if (hud != null && hud.ObjectiveLabel != null && _worldTitle != null) hud.ObjectiveLabel.text = _worldTitle;
            _town.SetActive(false);
            if (_sun != null) _sun.transform.rotation = _sunWas;
        }

        // The camera looks north, so the sun comes over its shoulder and lights every front.
        private void TurnSun()
        {
            _sun = RenderSettings.sun;
            if (_sun == null)
                foreach (var l in FindObjectsByType<Light>())
                    if (l.type == LightType.Directional) { _sun = l; break; }
            if (_sun == null) return;
            _sunWas = _sun.transform.rotation;
            _sun.transform.rotation = Quaternion.Euler(58f, 148f, 0f);
        }

        private static void Move(EterniusHeroController hero, Vector3 to, float scale)
        {
            var cc = hero.GetComponent<CharacterController>();
            cc.enabled = false;
            hero.transform.position = to;
            hero.transform.localScale = Vector3.one * scale;
            cc.enabled = true;
        }

        private void Update()
        {
            var hero = EterniusHeroController.Instance;
            var kb = Keyboard.current;
            if (_world == null || hero == null) return;

            if (_talking != null || _auction.IsOpen)
            {
                if (!Eternius.Core.EterniusKeys.PanelOpen && kb != null && kb.xKey.wasPressedThisFrame) Close();
                return;
            }
            if (!Eternius.Core.EterniusKeys.PanelOpen && kb != null && kb.hKey.wasPressedThisFrame) { if (InTown) Leave(); else Enter(); return; }

            if (!InTown)
            {
                var d = hero.transform.position - _arch;
                if (Time.time > _noArchUntil && new Vector2(d.x, d.z).magnitude < 1.6f) Enter();
                return;
            }

            // out through the south gate
            var local = hero.transform.position - Origin;
            if (local.z > 40.5f && Mathf.Abs(local.x) < 6f) { Leave(); return; }
            if (local.y < -5f) Move(hero, Origin + new Vector3(0f, 0.3f, 36f), 1f);

            foreach (var f in _folk)
            {
                if (f.From == f.To) continue;
                bool near = (f.Body.position - hero.transform.position).sqrMagnitude < 9f; // they stop for you
                float t = Mathf.PingPong(Time.time * 1.2f / Vector3.Distance(f.From, f.To), 1f);
                var next = near ? f.Body.position : Vector3.MoveTowards(f.Body.position, Vector3.Lerp(f.From, f.To, t), 1.3f * Time.deltaTime);
                var step = next - f.Body.position;
                if (step.sqrMagnitude > 0.000001f) f.Body.rotation = Quaternion.Slerp(f.Body.rotation, Quaternion.LookRotation(step), Time.deltaTime * 6f);
                f.Body.position = next;
                f.Anim.SetMoving(step.sqrMagnitude > 0.000001f ? 0.35f : 0f, true);
            }

            var nearest = Nearest(hero.transform.position);
            if (!Eternius.Core.EterniusKeys.PanelOpen && nearest != null && kb != null && kb.xKey.wasPressedThisFrame) Talk(nearest);
        }

        private Townsfolk Nearest(Vector3 p)
        {
            Townsfolk best = null;
            float bestDistance = 4f;
            foreach (var f in _folk)
            {
                float d = Vector3.Distance(f.Body.position, p);
                if (d < bestDistance) { best = f; bestDistance = d; }
            }
            return best;
        }

        private void Talk(Townsfolk f)
        {
            _talking = f;
            var to = EterniusHeroController.Instance.transform.position - f.Body.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f) f.Body.rotation = Quaternion.LookRotation(to);
            f.Anim.SetMoving(0f, true);
            EterniusGameLoop.Instance?.SetPaused(true);
        }

        private void Close()
        {
            _talking = null;
            if (_auction != null) _auction.Close();
            EterniusGameLoop.Instance?.SetPaused(false);
        }

        private void Choose(Townsfolk f)
        {
            var loop = EterniusGameLoop.Instance;
            switch (f.Action)
            {
                case "auction":
                    _talking = null;
                    _auction.Open(Close);
                    break;
                case "shop":
                    Close();
                    EterniusMenusUI.Instance?.OpenTab("Shop");
                    break;
                case "rest":
                    loop?.HealPlayer(9999f);
                    Close();
                    loop?.ShowBanner("You rest a while. Health restored.", 3f);
                    break;
                default:
                    Close();
                    break;
            }
        }

        // ---------------------------------------------------------------- names and talk

        private GUIStyle _name, _text, _button;

        private void OnGUI()
        {
            if (!InTown || _auction.IsOpen || (_talking == null && EterniusGameLoop.Instance != null && EterniusGameLoop.Instance.IsPaused)) return;
            var cam = Camera.main;
            var hero = EterniusHeroController.Instance;
            if (cam == null || hero == null) return;
            float k = Screen.height / 1080f;
            _name ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerCenter, fontStyle = FontStyle.Bold };
            _text ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, wordWrap = true };
            _button ??= new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold };
            _name.fontSize = Mathf.RoundToInt(16f * k);
            _text.fontSize = Mathf.RoundToInt(20f * k);
            _button.fontSize = Mathf.RoundToInt(18f * k);

            var nearest = Nearest(hero.transform.position);
            foreach (var f in _folk)
            {
                if ((f.Body.position - hero.transform.position).sqrMagnitude > 900f) continue;
                var p = cam.WorldToScreenPoint(f.Body.position + Vector3.up * 2.25f);
                if (p.z <= 0f) continue;
                var r = new Rect(p.x - 150f * k, Screen.height - p.y - 44f * k, 300f * k, 44f * k);
                Shadowed(r, $"{f.Name}\n<{f.Role}>", _name, new Color(1f, 0.85f, 0.4f));
            }

            foreach (var gate in _portals)
            {
                if ((gate.at - hero.transform.position).sqrMagnitude > 24f * 24f) continue;
                var p = cam.WorldToScreenPoint(gate.at + Vector3.up * 6.3f);
                if (p.z <= 0f) continue;
                Shadowed(new Rect(p.x - 150f * k, Screen.height - p.y - 44f * k, 300f * k, 44f * k), gate.words, _name, gate.shut ? new Color(0.62f, 0.58f, 0.68f) : new Color(0.86f, 0.74f, 1f));
            }

            if (_talking != null)
            {
                var box = new Rect(Screen.width * 0.5f - 320f * k, Screen.height - 440f * k, 640f * k, 220f * k);
                GUI.color = new Color(0.07f, 0.05f, 0.1f, 0.95f);
                GUI.DrawTexture(box, Texture2D.whiteTexture);
                Shadowed(new Rect(box.x, box.y + 14f * k, box.width, 30f * k), $"{_talking.Name}, {_talking.Role}", _name, new Color(1f, 0.85f, 0.4f));
                Shadowed(new Rect(box.x + 30f * k, box.y + 62f * k, box.width - 60f * k, 80f * k), _talking.Line, _text, Color.white);
                GUI.color = Color.white;
                string label = _talking.Action == "auction" ? "Open the auction house" : _talking.Action == "shop" ? "Show me your wares" : _talking.Action == "rest" ? "Rest here" : null;
                var f = _talking;
                if (label != null && GUI.Button(new Rect(box.x + 90f * k, box.yMax - 62f * k, 280f * k, 44f * k), label, _button)) Choose(f);
                if (GUI.Button(new Rect(box.x + (label != null ? 390f : 240f) * k, box.yMax - 62f * k, 160f * k, 44f * k), "Goodbye (X)", _button)) Close();
            }
            else if (nearest != null)
                Shadowed(new Rect(Screen.width * 0.5f - 200f * k, Screen.height - 240f * k, 400f * k, 30f * k), $"X   Talk to {nearest.Name}", _text, Color.white);
            GUI.color = Color.white;
        }

        private static void Shadowed(Rect r, string text, GUIStyle style, Color colour)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.9f);
            GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), text, style);
            GUI.color = colour;
            GUI.Label(r, text, style);
        }

        // ---------------------------------------------------------------- building it

        private void Materials()
        {
            _paving = Surface("tile", new Color(0.66f, 0.63f, 0.62f), tiling: 0.45f);
            _stone = Surface("tile", new Color(1f, 0.92f, 0.8f), tiling: 0.55f);
            _darkStone = Surface("tile", new Color(0.62f, 0.53f, 0.48f), tiling: 0.55f);
            _wood = Surface("bark", new Color(0.62f, 0.42f, 0.28f));
            _red = Surface(null, new Color(0.55f, 0.06f, 0.08f));
            _cream = Surface(null, new Color(0.86f, 0.76f, 0.55f));
            _gold = Surface(null, new Color(0.95f, 0.68f, 0.2f), 0.6f, new Color(0.35f, 0.22f, 0.04f));
            _water = Surface(null, new Color(0.25f, 0.62f, 0.8f), 0.92f, new Color(0.05f, 0.2f, 0.3f));
        }

        private Material Surface(string picture, Color tint, float smooth = 0.08f, Color glow = default, float tiling = 1f)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            if (picture != null)
            {
                var tex = _catalog.GetTexture($"Textures/Surfaces/{picture}.png");
                var normal = _catalog.GetTexture($"Textures/Surfaces/{picture}_normal.png");
                if (tex != null) mat.SetTexture("_BaseMap", tex);
                if (normal != null) { mat.SetTexture("_BumpMap", normal); mat.EnableKeyword("_NORMALMAP"); }
            }
            mat.SetTextureScale("_BaseMap", Vector2.one * tiling); // URP Lit bends the normal map by the same scale
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Smoothness", smooth);
            if (glow != default) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", glow); }
            return mat;
        }

        private EterniusBoxes _paveBoxes, _stoneBoxes, _darkBoxes, _woodBoxes, _redBoxes, _creamBoxes, _goldBoxes, _purpleBoxes;

        private void Build()
        {
            _town = new GameObject("Aurelhold");
            _town.transform.SetParent(transform, false);
            _town.transform.position = Origin;
            _paveBoxes = new EterniusBoxes(); _stoneBoxes = new EterniusBoxes(); _darkBoxes = new EterniusBoxes();
            _woodBoxes = new EterniusBoxes(); _redBoxes = new EterniusBoxes(); _creamBoxes = new EterniusBoxes(); _goldBoxes = new EterniusBoxes(); _purpleBoxes = new EterniusBoxes();

            Ground();
            Walls();
            Market();
            Upper();
            HallOfGates();
            People();

            _paveBoxes.Attach(_town.transform, "Paving", _paving);
            _stoneBoxes.Attach(_town.transform, "Stonework", _stone);
            _darkBoxes.Attach(_town.transform, "Trim", _darkStone);
            _woodBoxes.Attach(_town.transform, "Woodwork", _wood);
            _redBoxes.Attach(_town.transform, "Red cloth", _red);
            _creamBoxes.Attach(_town.transform, "Cream cloth", _cream);
            _goldBoxes.Attach(_town.transform, "Gilding", _gold);
            _purpleBoxes.Attach(_town.transform, "Purple cloth", Surface(null, new Color(0.24f, 0.08f, 0.42f)));
        }

        private void Solid(Vector3 centre, Vector3 size, Quaternion turn)
        {
            var go = new GameObject("Block");
            go.transform.SetParent(_town.transform, false);
            go.transform.localPosition = centre;
            go.transform.localRotation = turn;
            go.AddComponent<BoxCollider>().size = size;
        }

        // boxes are given in town space; the meshes hang off the town, so no offset is added here
        private void Block(EterniusBoxes into, Vector3 centre, Vector3 size, bool solid = true)
        {
            into.Box(centre, size, Quaternion.identity);
            if (solid) Solid(centre, size, Quaternion.identity);
        }

        private void Ground()
        {
            Block(_paveBoxes, new Vector3(0f, -1f, 16f), new Vector3(68f, 2f, 56f));      // market square, y 0
            Block(_paveBoxes, new Vector3(0f, 1f, -27f), new Vector3(68f, 6f, 30f));      // auction terrace, y 4
            Block(_paveBoxes, new Vector3(0f, 3f, -59f), new Vector3(46f, 10f, 34f));     // high hall, y 8
            Stair(-2f, -12f, 0f, 4f, 14f);
            Stair(-32f, -42f, 4f, 8f, 12f);

            // a red and gold way from the gate up both stairs
            Carpet(0f, 41f, 23f);
            Carpet(0f, 13f, -1.8f);
            Carpet(4f, -12.2f, -31.8f);
            Greenery();

            // round the lip of each terrace
            foreach (float side in new[] { -1f, 1f })
            {
                Parapet(new Vector3(side * 7.6f, 4f, -12.4f), new Vector3(side * 34f, 4f, -12.4f));
                Parapet(new Vector3(side * 6.6f, 8f, -42.4f), new Vector3(side * 23f, 8f, -42.4f));
            }
        }

        private void Carpet(float y, float from, float to)
        {
            float length = from - to, mid = (from + to) * 0.5f;
            Block(_redBoxes, new Vector3(0f, y + 0.02f, mid), new Vector3(3.6f, 0.04f, length), false);
            foreach (float x in new[] { -1.95f, 1.95f })
                Block(_goldBoxes, new Vector3(x, y + 0.025f, mid), new Vector3(0.3f, 0.05f, length), false);
        }

        // Planters with trees down the sides.
        private void Greenery()
        {
            void Planter(Vector3 at, string tree, float height)
            {
                Block(_stoneBoxes, at + Vector3.up * 0.3f, new Vector3(2.4f, 0.6f, 2.4f));
                Place($"Packs/QuaterniusNature/{tree}.gltf", at + Vector3.up * 0.6f, height, at.z * 37f, false);
                Place("Packs/QuaterniusNature/Bush_Common.gltf", at + new Vector3(0.6f, 0.6f, 0.5f), 0.8f, at.x * 23f, false);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                Planter(new Vector3(side * 31f, 0f, 30f), "CommonTree_1", 7f);
                Planter(new Vector3(side * 31f, 0f, side > 0f ? 16f : 10f), "CommonTree_2", 6f);
                Planter(new Vector3(side * 10f, 0f, 36f), "CommonTree_2", 5f);
                Planter(new Vector3(side * 31f, 4f, -16f), "CommonTree_2", 5.5f);
                Planter(new Vector3(side * 30f, 4f, -38f), "CommonTree_1", 6.5f);
                Planter(new Vector3(side * 19f, 8f, -46f), "CommonTree_1", 6f);
            }
        }

        // Steps to look at, over a smooth slope to walk on.
        private void Stair(float zLow, float zHigh, float yLow, float yHigh, float width)
        {
            const int steps = 14;
            float run = (zLow - zHigh) / steps, rise = (yHigh - yLow) / steps;
            for (int i = 0; i < steps; i++)
            {
                float top = yLow + rise * (i + 1);
                Block(_stoneBoxes, new Vector3(0f, (top + yLow) * 0.5f - 0.1f, zLow - run * (i + 0.5f)), new Vector3(width, top - yLow + 0.2f, run), false);
            }
            var a = new Vector3(0f, yLow, zLow);
            var b = new Vector3(0f, yHigh, zHigh);
            var turn = Quaternion.LookRotation(b - a);
            Solid((a + b) * 0.5f - turn * Vector3.up * 0.25f, new Vector3(width, 0.5f, (b - a).magnitude), turn);
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (width * 0.5f + 0.4f);
                Solid(new Vector3(x, yHigh, (zLow + zHigh) * 0.5f), new Vector3(0.8f, yHigh - yLow + 3f, zLow - zHigh), Quaternion.identity);
                for (int i = 0; i < steps; i += 2)
                    Block(_darkBoxes, new Vector3(x, yLow + rise * (i + 1.5f), zLow - run * (i + 1f)), new Vector3(0.8f, rise * 2f + 0.9f, run * 2f), false);
                Lamp(new Vector3(x, yLow, zLow + 0.8f));
            }
        }

        private void Parapet(Vector3 a, Vector3 b)
        {
            float length = Mathf.Abs(b.x - a.x);
            var mid = (a + b) * 0.5f;
            Block(_darkBoxes, mid + Vector3.up * 0.45f, new Vector3(length, 0.9f, 0.6f), false);
            Solid(mid + Vector3.up * 1.2f, new Vector3(length, 2.4f, 0.6f), Quaternion.identity);
            for (float x = 0f; x <= length; x += 4f)
                Block(_stoneBoxes, new Vector3(Mathf.Min(a.x, b.x) + x, a.y + 0.7f, a.z), new Vector3(0.9f, 1.4f, 0.9f), false);
        }

        private void Walls()
        {
            void Run(Vector3 centre, Vector3 size)
            {
                Block(_stoneBoxes, centre, size);
                bool alongX = size.x > size.z;
                float length = alongX ? size.x : size.z;
                for (float d = -length * 0.5f + 1f; d < length * 0.5f; d += 2.6f)
                    Block(_darkBoxes, centre + new Vector3(alongX ? d : 0f, size.y * 0.5f + 0.4f, alongX ? 0f : d), new Vector3(alongX ? 1.4f : size.x, 0.8f, alongX ? size.z : 1.4f), false);
            }

            foreach (float side in new[] { -1f, 1f })
            {
                if (side > 0f) Run(new Vector3(side * 34.8f, 3f, 16f), new Vector3(1.6f, 6f, 56f));
                else // the way through to the Hall of Gates
                {
                    Run(new Vector3(side * 34.8f, 3f, 33.5f), new Vector3(1.6f, 6f, 21f));
                    Run(new Vector3(side * 34.8f, 3f, 0.5f), new Vector3(1.6f, 6f, 25f));
                }
                Run(new Vector3(side * 34.8f, 7f, -27f), new Vector3(1.6f, 6f, 30f));
                Run(new Vector3(side * 23.8f, 11f, -59f), new Vector3(1.6f, 6f, 34f));
                Run(new Vector3(side * 20.5f, 3f, 44.8f), new Vector3(29f, 6f, 1.6f));
                Place("Models/Tripo/et_wall_tower.glb", new Vector3(side * 9.5f, 0f, 44f), 13f, 0f);
                Place("Models/Tripo/et_wall_tower.glb", new Vector3(side * 34f, 0f, 43f), 12f, 0f);
                Place("Models/Tripo/et_wall_tower.glb", new Vector3(side * 23f, 8f, -74f), 12f, 0f);
                Banner(new Vector3(side * 5.6f, 0f, 43f));
                for (float z = 34f; z > -40f; z -= 13f)
                    if (side > 0f || Mathf.Abs(z - HallZ) > 5.5f) Banner(new Vector3(side * 33.4f, z > -12f ? 0f : 4f, z));
            }
            Run(new Vector3(0f, 11f, -76.8f), new Vector3(49f, 6f, 1.6f));
            // the gate you came in by
            Block(_stoneBoxes, new Vector3(0f, 6.4f, 44.8f), new Vector3(12f, 1.4f, 2f), false);
            Block(_goldBoxes, new Vector3(0f, 7.3f, 44.8f), new Vector3(10f, 0.4f, 2.2f), false);
            Block(_paveBoxes, new Vector3(0f, -1f, 46f), new Vector3(12f, 2f, 6f));
            Solid(new Vector3(0f, 3f, 48f), new Vector3(14f, 8f, 1f), Quaternion.identity);
        }

        private void Banner(Vector3 foot)
        {
            Block(_woodBoxes, foot + Vector3.up * 2.6f, new Vector3(0.18f, 5.2f, 0.18f), false);
            Block(_goldBoxes, foot + Vector3.up * 5.25f, new Vector3(0.34f, 0.34f, 0.34f), false);
            bool sideways = Mathf.Abs(foot.x) > 20f;
            var face = sideways ? new Vector3(-Mathf.Sign(foot.x) * 0.12f, 0f, 0f) : new Vector3(0f, 0f, -0.12f);
            var cloth = sideways ? new Vector3(0.08f, 3f, 1.3f) : new Vector3(1.3f, 3f, 0.08f);
            Block(_redBoxes, foot + face + Vector3.up * 3.4f, cloth, false);
            Block(_goldBoxes, foot + face * 1.4f + Vector3.up * 3.5f, sideways ? new Vector3(0.06f, 0.7f, 0.5f) : new Vector3(0.5f, 0.7f, 0.06f), false);
        }

        private void Lamp(Vector3 foot)
        {
            Block(_darkBoxes, foot + Vector3.up * 1.1f, new Vector3(0.3f, 2.2f, 0.3f), false);
            Block(_goldBoxes, foot + Vector3.up * 2.35f, new Vector3(0.5f, 0.3f, 0.5f), false);
            var flame = new GameObject("Flame");
            flame.transform.SetParent(_town.transform, false);
            flame.transform.localPosition = foot + Vector3.up * 2.65f;
            EterniusVFX.AttachTorchFlame(flame.transform, Vector3.zero, true, 9f, new Color(1f, 0.6f, 0.22f));
        }

        /// <summary>Stands a model on a spot at a given height, and makes it solid.</summary>
        private GameObject Place(string path, Vector3 at, float height, float yaw, bool solid = true)
        {
            var prefab = _catalog.GetPrefab(path);
            if (prefab == null) return null;
            var go = Instantiate(prefab, _town.transform);
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var bounds = Bounds(go);
            if (bounds.size.y > 0.01f) go.transform.localScale *= height / bounds.size.y;
            go.transform.position = Origin + at;
            bounds = Bounds(go);
            go.transform.position += Origin + at - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            if (path.StartsWith("Models/Tripo")) Lift(go, path.EndsWith("et_wall_tower.glb") ? 0.7f : 0.25f); // the tower paint is very dark
            if (solid)
                Solid(at + Vector3.up * (bounds.size.y * 0.5f), new Vector3(bounds.size.x * 0.82f, bounds.size.y, bounds.size.z * 0.82f), Quaternion.identity);
            return go;
        }

        /// <summary>The sun is behind most fronts from where the camera sits, so let the paint glow a little.</summary>
        internal static void Lift(GameObject go, float amount)
        {
            foreach (var renderer in go.GetComponentsInChildren<Renderer>())
            {
                var mat = renderer.material;
                if (!mat.HasProperty("emissiveFactor") || !mat.HasProperty("baseColorTexture")) continue;
                mat.SetTexture("emissiveTexture", mat.GetTexture("baseColorTexture"));
                mat.SetColor("emissiveFactor", new Color(amount, amount * 0.94f, amount * 0.86f));
                mat.EnableKeyword("_EMISSIVE");
            }
        }

        private static Bounds Bounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            return b;
        }

        private void Stall(Vector3 at)
        {
            Place("Models/Tripo/et_market_stall.glb", at, 4.2f, at.x < 0f ? 90f : -90f);
            Place("Models/Props/wooden_barrels_01.glb", at + new Vector3(0f, 0f, -3f), 1.1f, 30f);
            Place("Packs/KayKitDungeon/crates_stacked.gltf.glb", at + new Vector3(0f, 0f, 3f), 1.3f, -15f);
        }

        private void Market()
        {
            // fountain: two basins and a gilded spire
            Disc(new Vector3(0f, 0.35f, 18f), 4.2f, 0.7f, _darkStone);
            Disc(new Vector3(0f, 0.72f, 18f), 3.7f, 0.06f, _water);
            Disc(new Vector3(0f, 1.3f, 18f), 0.8f, 1.8f, _stone);
            Disc(new Vector3(0f, 2.3f, 18f), 1.7f, 0.25f, _stone);
            Disc(new Vector3(0f, 2.46f, 18f), 1.45f, 0.05f, _water);
            Disc(new Vector3(0f, 3.3f, 18f), 0.28f, 1.7f, _gold);
            Solid(new Vector3(0f, 1.5f, 18f), new Vector3(7f, 3f, 7f), Quaternion.identity);

            Stall(new Vector3(-16f, 0f, 24f));
            Stall(new Vector3(-16f, 0f, 12f));
            Stall(new Vector3(16f, 0f, 24f));
            Stall(new Vector3(16f, 0f, 12f));
            Place("Models/Tripo/et_forge.glb", new Vector3(-27f, 0f, 0f), 11f, 90f);
            Place("Models/Scenery/anvil_v0.glb", new Vector3(-20f, 0f, 1f), 0.9f, 20f);
            Place("Models/Tripo/et_potion_shop.glb", new Vector3(27f, 0f, 1f), 11f, -90f);
            Place("Models/Village/well.glb", new Vector3(24f, 0f, 33f), 3f, 0f);
            Place("Models/Tripo/et_inn.glb", new Vector3(-26f, 0f, 35f), 7.5f, 130f);
            Place("Models/Tripo/et_mossy_boulders.glb", new Vector3(-31f, 0f, 25.5f), 2.2f, 40f);
            Place("Models/Tripo/et_mossy_boulders.glb", new Vector3(30f, 0f, 16f), 1.8f, 200f);
            foreach (float x in new[] { -6f, 6f })
                for (float z = 34f; z > 2f; z -= 14f) Lamp(new Vector3(x, 0f, z));
        }

        private const float HallZ = 18f; // level with the fountain, between the stalls

        /// <summary>West of the market: one portal for every level reached so far, and the next one still dark.
        /// Reached means by beating the one before; the menu's own list can open everything, this does not.</summary>
        private void HallOfGates()
        {
            const int across = 7;
            const float apart = 7f, deep = 11f, east = -35.6f;
            var levels = EterniusGameLoop.Instance?.LevelsCatalog?.gates;
            if (levels == null) return;
            int open = Mathf.Clamp(EterniusSaveSystem.Current.highestUnlockedLevel + 1, 1, levels.Count);
            int shown = Mathf.Min(open + 1, levels.Count);
            int rows = (shown + across - 1) / across;
            int columns = Mathf.Max(3, Mathf.Min(across, shown));
            float wide = columns * apart + 5f, west = east - wide, south = HallZ + 6f, first = HallZ - 7.5f, north = first - (rows - 1) * deep - 5f;
            float midX = (east + west) * 0.5f, midZ = (south + north) * 0.5f;

            Block(_paveBoxes, new Vector3(midX, -1f, midZ), new Vector3(wide, 2f, south - north));
            Block(_paveBoxes, new Vector3(-34.8f, -1f, HallZ), new Vector3(2.4f, 2f, 9f));
            // walls behind and at the far end; the near side stays low so the camera sees over it
            Block(_stoneBoxes, new Vector3(midX, 3f, north - 0.8f), new Vector3(wide + 3.2f, 6f, 1.6f));
            Block(_stoneBoxes, new Vector3(west - 0.8f, 3f, midZ), new Vector3(1.6f, 6f, south - north));
            for (float x = west; x < east; x += 2.6f) Block(_darkBoxes, new Vector3(x, 6.4f, north - 0.8f), new Vector3(1.4f, 0.8f, 1.6f), false);
            for (float z = north + 1f; z < south; z += 2.6f) Block(_darkBoxes, new Vector3(west - 0.8f, 6.4f, z), new Vector3(1.6f, 0.8f, 1.4f), false);
            Parapet(new Vector3(west, 0f, south - 0.3f), new Vector3(east, 0f, south - 0.3f));
            if (north < -12f) Solid(new Vector3(east + 0.4f, 3f, (north - 12f) * 0.5f), new Vector3(0.8f, 8f, -12f - north), Quaternion.identity);

            // a purple and gold way in from the fountain
            float to = west + 3f, from = -5f;
            Block(_purpleBoxes, new Vector3((from + to) * 0.5f, 0.02f, HallZ), new Vector3(from - to, 0.04f, 3.4f), false);
            foreach (float z in new[] { -1.85f, 1.85f })
                Block(_goldBoxes, new Vector3((from + to) * 0.5f, 0.025f, HallZ + z), new Vector3(from - to, 0.05f, 0.3f), false);
            foreach (float z in new[] { -4.2f, 4.2f })
            {
                Block(_darkBoxes, new Vector3(-34.8f, 3.6f, HallZ + z), new Vector3(2.4f, 7.2f, 1.4f));
                Block(_goldBoxes, new Vector3(-34.8f, 7.4f, HallZ + z), new Vector3(2.6f, 0.4f, 1.6f), false);
                Lamp(new Vector3(-32.6f, 0f, HallZ + z * 0.9f));
            }
            Lamp(new Vector3(west + 1.5f, 0f, south - 1.8f));
            Lamp(new Vector3(west + 1.5f, 0f, HallZ - 3f));

            for (int i = 0; i < shown; i++)
            {
                int level = i;
                var at = Origin + new Vector3(east - 5.5f - (i % across) * apart, 0f, first - (i / across) * deep);
                bool shut = i >= open;
                EterniusTilePortal.SpawnInTown(_town.transform, at, _catalog, shut, () =>
                {
                    if (_portalTaken) return;
                    _portalTaken = true;
                    InTown = false;
                    EterniusGameLoop.Instance?.LoadGate(level);
                });
                _portals.Add((at, shut ? $"Level {i + 1}\nBeat level {i} to open" : $"Level {i + 1}\n{levels[i].name}", shut));
            }
        }

        private void Disc(Vector3 at, float radius, float height, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(_town.transform, false);
            go.transform.localPosition = at;
            go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private void Upper()
        {
            // the auction house stands behind its open-air counter
            var at = new Vector3(-20f, 4f, -28f);
            Block(_darkBoxes, at + new Vector3(0f, 0.15f, 0f), new Vector3(18f, 0.3f, 13f), false);
            Place("Models/Tripo/et_auction_house.glb", at + new Vector3(0f, 0.3f, -6f), 16f, 0f);
            Block(_woodBoxes, at + new Vector3(0f, 0.85f, 0.5f), new Vector3(8f, 1.1f, 1.2f)); // the counter
            Place("Packs/KayKitDungeon/chest_gold.glb", at + new Vector3(-7f, 0.3f, 2.5f), 1.2f, 20f);
            Place("Packs/KayKitDungeon/crates_stacked.gltf.glb", at + new Vector3(7f, 0.3f, 2.5f), 2f, -10f);

            Place("Models/Tripo/et_inn.glb", new Vector3(23f, 4f, -29f), 13f, -90f);   // bank and inn
            foreach (float side in new[] { -1f, 1f })
            {
                Place("Models/Props/gothic_statue.glb", new Vector3(side * 10f, 4f, -34f), 5f, 0f);
                Place("Models/Props/horse_statue_01.glb", new Vector3(side * 13f, 0f, 2f), 3.2f, side * -30f);
                Place("Models/Props/gothic_statue.glb", new Vector3(side * 9f, 8f, -47f), 6f, 0f);
                Lamp(new Vector3(side * 4f, 8f, -54f));
                Lamp(new Vector3(side * 10f, 8f, -64f));
            }
            Place("Models/Tripo/et_cathedral.glb", new Vector3(0f, 8f, -68f), 22f, 0f);
        }

        // ---------------------------------------------------------------- townsfolk

        private void People()
        {
            Person("maria", "Seraphine", "Auctioneer", "auction", "Lots are moving fast today. Buy, bid, or put something of your own under my hammer.", new Vector3(-20f, 4f, -26.2f), 0f, Color.white);
            Person("et_dwarf_blacksmith", "Borin Hale", "Blacksmith", "shop", "Steel, plate and charms. Pay in coin and it is yours.", new Vector3(-20f, 0f, 3f), 90f, new Color(1f, 0.75f, 0.6f));
            Person("maria", "Old Wenna", "Apothecary", "shop", "Red for the body, blue for the mind. Do not mix them up.", new Vector3(-16f, 0f, 21.8f), 0f, new Color(0.6f, 0.9f, 0.7f));
            Person("et_dwarf_merchant", "Tobin", "Trader", "shop", "Good wares, fair prices. Mostly fair.", new Vector3(12f, 0f, 21f), -90f, new Color(0.7f, 0.8f, 1f));
            Person("et_dwarf_innkeeper", "Mistress Ilva", "Innkeeper", "rest", "You look half dead. Sit by the fire a while.", new Vector3(15f, 4f, -29f), -90f, new Color(1f, 0.8f, 0.75f));
            Person("et_dwarf_gate_guard", "Captain Aldric", "Gate Guard", "", "The roads are thick with monsters. Keep your wits about you out there.", new Vector3(4.6f, 0f, 37f), -30f, Color.white);
            Person("paladin", "Sergeant Mira", "Guard", "", "The High Hall is up both stairs. Mind your manners in there.", new Vector3(8.6f, 4f, -14.5f), 0f, Color.white);
            Person("et_dwarf_rune_priest", "Archmage Corvus", "Keeper of Gates", "", "Every light here leads somewhere you have earned the right to go. Beat what waits in the newest, and the next will wake.", new Vector3(-31.5f, 0f, 21.6f), 60f, new Color(0.75f, 0.6f, 1f));
            Person("et_dwarf_king", "King Thrain", "King under the Hill", "", "My hall is open to any who will face what is past the gates.", new Vector3(5f, 8f, -55f), -10f, Color.white);
            Person("maria", "Lysa", "Townsfolk", "", "Did you see what went under the hammer this morning?", new Vector3(-10f, 0f, 30f), 0f, new Color(0.9f, 0.7f, 1f), new Vector3(10f, 0f, 30f));
            Person("ganfaul", "Pell", "Porter", "", "Crates up the stairs, crates down the stairs.", new Vector3(10f, 0f, 6f), 0f, new Color(0.85f, 0.75f, 0.6f), new Vector3(-10f, 0f, 8f));
            Person("paladin", "Watchman Oren", "Patrol", "", "All quiet. Just how I like it.", new Vector3(-28f, 4f, -16f), 0f, Color.white, new Vector3(28f, 4f, -17f));
        }

        private void Person(string model, string name, string role, string action, string line, Vector3 at, float yaw, Color tint, Vector3? walkTo = null)
        {
            bool dwarf = model.StartsWith("et_");
            var prefab = (dwarf ? _catalog.GetPrefab($"Models/Tripo/{model}_anim.glb") : null) // the moving one, once it is in
                ?? _catalog.GetPrefab($"Models/{(dwarf ? "Tripo" : "Characters")}/{model}.glb");
            bool stand = prefab == null; // the shared project leaves some townsfolk out: our own heroes fill in
            if (stand) prefab = _catalog.GetPrefab($"Models/Heroes/et_hero_class_{(model == "maria" ? "mage_female" : model == "paladin" ? "warrior_male" : "cleric_male")}.glb");
            if (prefab == null) return;
            var body = new GameObject(name);
            body.transform.SetParent(_town.transform, false);
            body.transform.localPosition = at;
            body.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var visual = Instantiate(prefab, body.transform);
            if (dwarf)
            {
                // Tripo models come one unit tall
                var size = Bounds(visual);
                if (size.size.y > 0.01f) visual.transform.localScale *= 1.55f / size.size.y;
                Lift(visual, 0.3f);
            }
            else EterniusBodies.Tint(visual, tint, 0.8f);
            if (stand) visual.transform.localScale = Vector3.one * 1.85f; // these files are a metre tall
            var anim = body.AddComponent<EterniusMixamoAnim>();
            anim.Init(visual);
            _folk.Add(new Townsfolk
            {
                Name = name, Role = role, Action = action, Line = line, Body = body.transform, Anim = anim,
                From = body.transform.position, To = walkTo.HasValue ? Origin + walkTo.Value : body.transform.position,
            });
        }

        private void Gate(Vector3 at, string title)
        {
            var prefab = _catalog.GetPrefab("Models/Tripo/et_entrance_gate.glb");
            if (prefab == null) { Arch(transform, at, title); return; }
            var gate = Instantiate(prefab, transform);
            var size = Bounds(gate);
            if (size.size.y > 0.01f) gate.transform.localScale *= 7f / size.size.y;
            gate.transform.position = at;
            size = Bounds(gate);
            gate.transform.position += at - new Vector3(size.center.x, size.min.y, size.center.z);
            Sign(transform, at + new Vector3(0f, 7.8f, 0f), title);
        }

        private void Sign(Transform parent, Vector3 where, string title)
        {
            var sign = new GameObject("Sign").AddComponent<TextMesh>();
            sign.transform.SetParent(parent, false);
            sign.transform.position = where;
            sign.transform.rotation = Quaternion.Euler(0f, 180f, 0f); // readable from the south-facing camera
            sign.text = title;
            sign.characterSize = 0.12f;
            sign.fontSize = 60;
            sign.anchor = TextAnchor.MiddleCenter;
            sign.color = new Color(1f, 0.85f, 0.4f);
        }

        private void Arch(Transform parent, Vector3 at, string title)
        {
            var mat = _stone;
            foreach (float x in new[] { -2f, 2f })
            {
                var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                post.transform.SetParent(parent, false);
                post.transform.position = at + new Vector3(x, 2f, 0f);
                post.transform.localScale = new Vector3(0.9f, 4f, 0.9f);
                post.GetComponent<Renderer>().sharedMaterial = mat;
            }
            var top = GameObject.CreatePrimitive(PrimitiveType.Cube);
            top.transform.SetParent(parent, false);
            top.transform.position = at + new Vector3(0f, 4.3f, 0f);
            top.transform.localScale = new Vector3(5.6f, 0.8f, 1.1f);
            top.GetComponent<Renderer>().sharedMaterial = _gold;
            Sign(parent, at + new Vector3(0f, 5.4f, 0f), title);
        }
    }
}
