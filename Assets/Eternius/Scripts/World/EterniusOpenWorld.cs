using System.Collections;
using System.Collections.Generic;
using Eternius.Core;
using Eternius.Gameplay;
using Eternius.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Eternius.World
{
    /// <summary>Open world: keeps monster camps stocked and takes the hero into dungeons.</summary>
    public class EterniusOpenWorld : MonoBehaviour
    {
        public const string SceneName = "OpenWorld";
        public const string DungeonScene = "Level01_Janus";

        public EterniusAssetCatalog catalog;
        public List<Transform> dungeonGates = new List<Transform>();
        public float heroScale = 0.65f;
        public float travelSpeed = 1.8f;
        private int _nearGate = -1;
        public List<Vector3> camps = new List<Vector3>();
        public float respawnSeconds = 45f;
        private float[] _clearedAt;

        private readonly List<List<EterniusEnemy>> _alive = new List<List<EterniusEnemy>>();
        private static readonly string[] Kinds = { "wraith", "imp", "wolf", "seer", "brute", "spider", "drake", "golem" };
        private bool _leaving;
        private EterniusBattle _battle;

        private IEnumerator Start()
        {
            _battle = gameObject.AddComponent<EterniusBattle>();
            yield return null; // let the hero and game loop finish starting
            var hud = FindAnyObjectByType<EterniusHUD>();
            if (hud != null && hud.ObjectiveLabel != null)
                hud.ObjectiveLabel.text = "The Open World - follow the roads to the gates";
            var small = EterniusHeroController.Instance;
            if (small != null)
            {
                small.transform.localScale = Vector3.one * heroScale;
                small.BaseMoveSpeed *= Mathf.Min(travelSpeed, 1.3f); // any faster and the legs cannot keep up
            }
            var cam = Camera.main;
            if (cam != null)
            {
                var cull = new float[32];
                cull[2] = 120f; // grass and pebbles
                cam.layerCullDistances = cull;
            }
            EterniusGameLoop.Instance?.ShowBanner("The open world. Walk into the golden gate to enter Janus's dungeon.", 6f);
            Landmarks();
            if (small != null) GreatTree(small.transform.position);
            _clearedAt = new float[camps.Count];
            for (int i = 0; i < camps.Count; i++)
            {
                _alive.Add(new List<EterniusEnemy>());
                _clearedAt[i] = -1f;
            }
            var wait = new WaitForSeconds(1f);
            while (true)
            {
                // only camps near the hero exist, so the vast world stays light
                var hero = EterniusHeroController.Instance;
                for (int i = 0; hero != null && i < camps.Count; i++)
                {
                    float d = Vector3.Distance(hero.transform.position, camps[i]);
                    int before = _alive[i].Count;
                    _alive[i].RemoveAll(e => e == null || !e.IsAlive);
                    if (before > 0 && _alive[i].Count == 0) _clearedAt[i] = Time.time;
                    bool resting = _clearedAt[i] >= 0f && Time.time - _clearedAt[i] < respawnSeconds;
                    if (_alive[i].Count == 0 && !resting && d < 80f && d > 18f) Fill(i);
                    else if (_alive[i].Count > 0 && d > 130f)
                    {
                        foreach (var e in _alive[i]) Destroy(e.gameObject);
                        _alive[i].Clear();
                    }
                }
                yield return wait;
            }
        }

        private const int Rootdeep = 31; // level 32, under the great tree
        private Vector3? _treeDoor;
        private bool _treeNamed;

        /// <summary>A stand-in for the giant tree: walking in between its roots starts the Rootdeep.</summary>
        private void GreatTree(Vector3 from)
        {
            var trunk = catalog != null ? catalog.GetPrefab("Models/Tripo/et_great_tree_door.glb") : null;
            if (trunk == null) return;
            var holder = new GameObject("GreatTree").transform;
            var at = OffTheRoad(from, 1f);
            var terrain = Terrain.activeTerrain;
            if (terrain != null) at.y = terrain.SampleHeight(at) + terrain.transform.position.y;
            // its doorway faces +z as made; the camera starts out looking west, so turn it to face east
            var tree = Instantiate(trunk, at, Quaternion.Euler(0f, 90f, 0f), holder);
            Fit(tree, at, 27f);
            EterniusTown.Lift(tree, 0.3f);
            Clearing(at, 16f, holder);
            const float size = 27f / 0.53f; // the model is 0.53 tall
            var doorway = at + new Vector3(0.092f * size, 0.085f * size, 0f);
            var glow = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(glow.GetComponent<Collider>());
            glow.transform.SetParent(holder, false);
            glow.transform.SetPositionAndRotation(doorway + Vector3.left * 0.6f, Quaternion.LookRotation(Vector3.left));
            glow.transform.localScale = new Vector3(0.06f * size, 0.11f * size, 1f);
            var gold = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            gold.SetColor("_BaseColor", new Color(1.6f, 1.15f, 0.45f));
            glow.GetComponent<Renderer>().sharedMaterial = gold;
            var door = at + Vector3.right * (0.092f * size + 2.5f);
            if (terrain != null) door.y = terrain.SampleHeight(door) + terrain.transform.position.y;
            var lamp = new GameObject("DoorLight").AddComponent<Light>();
            lamp.transform.SetParent(holder, false);
            lamp.transform.position = door + Vector3.up * 2f;
            lamp.color = new Color(1f, 0.75f, 0.35f);
            lamp.range = 14f;
            lamp.intensity = 6f;
            _treeDoor = door;
        }

        // scales a model to a height and stands it on a spot
        private static void Fit(GameObject go, Vector3 at, float height)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var box = renderers[0].bounds;
            foreach (var r in renderers) box.Encapsulate(r.bounds);
            if (box.size.y > 0.01f) go.transform.localScale *= height / box.size.y;
            box = renderers[0].bounds;
            foreach (var r in renderers) box.Encapsulate(r.bounds);
            go.transform.position += at - new Vector3(box.center.x, box.min.y + 0.2f, box.center.z);
        }

        /// <summary>A Tripo landmark beside each gate, so you can tell them apart from a distance.</summary>
        private void Landmarks()
        {
            if (catalog == null) return;
            var picks = new (string name, float height)[]
            {
                ("waterfall", 8f), ("arch_bridge", 6f), ("mine_entrance", 7f), ("dead_tree_cliff", 9f),
                ("crystal_spire", 12f), ("snow_gorge", 5f), ("lava_river", 4f),
            };
            var holder = new GameObject("Landmarks").transform;
            for (int i = 0; i < dungeonGates.Count; i++)
            {
                var (name, height) = picks[i % picks.Length];
                var prefab = catalog.GetPrefab($"Models/Tripo/et_{name}.glb");
                if (prefab == null || dungeonGates[i] == null) continue;
                var at = OffTheRoad(dungeonGates[i].position, i % 2 == 0 ? 1f : -1f);
                if (Terrain.activeTerrain != null) at.y = Terrain.activeTerrain.SampleHeight(at) + Terrain.activeTerrain.transform.position.y;
                var go = Instantiate(prefab, at, Quaternion.Euler(0f, (name == "mine_entrance" ? 180f : 0f) + (i % 2 == 0 ? -25f : 25f), 0f), holder);
                var renderers = go.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0) continue;
                var box = renderers[0].bounds;
                foreach (var r in renderers) box.Encapsulate(r.bounds);
                if (box.size.y > 0.01f) go.transform.localScale *= height / box.size.y; // they come about one unit across
                box = renderers[0].bounds;
                foreach (var r in renderers) box.Encapsulate(r.bounds);
                go.transform.position += at - new Vector3(box.center.x, box.min.y + 0.4f, box.center.z);
                Clearing(at, 17f, holder);
                EterniusTown.Lift(go, 0.3f);
                foreach (var f in go.GetComponentsInChildren<MeshFilter>()) f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
            }
        }

        // trees and rocks would hide a landmark, so none grow right round it
        private static void Clearing(Vector3 at, float radius, Transform keep)
        {
            foreach (var r in FindObjectsByType<Renderer>())
            {
                if (r.transform.IsChildOf(keep) || r.bounds.size.x > 24f || r.bounds.size.z > 24f) continue;
                var d = r.bounds.center - at;
                if (d.x * d.x + d.z * d.z > radius * radius || r.GetComponentInParent<EterniusHeroController>() != null) continue;
                r.enabled = false;
                foreach (var c in r.GetComponents<Collider>()) c.enabled = false;
            }
        }

        // whatever is painted under a gate is road; look beside it for ground with none of that near
        private static Vector3 OffTheRoad(Vector3 gate, float side)
        {
            var terrain = Terrain.activeTerrain;
            if (terrain == null) return gate + new Vector3(side * 20f, 0f, 10f);
            var data = terrain.terrainData;
            float[] Paint(Vector3 p)
            {
                var local = p - terrain.transform.position;
                int x = Mathf.Clamp((int)(local.x / data.size.x * data.alphamapWidth), 0, data.alphamapWidth - 1);
                int z = Mathf.Clamp((int)(local.z / data.size.z * data.alphamapHeight), 0, data.alphamapHeight - 1);
                var map = data.GetAlphamaps(x, z, 1, 1);
                var weights = new float[data.alphamapLayers];
                for (int i = 0; i < weights.Length; i++) weights[i] = map[0, 0, i];
                return weights;
            }
            var under = Paint(gate);
            int road = 0;
            for (int i = 1; i < under.Length; i++) if (under[i] > under[road]) road = i;
            foreach (float far in new[] { 20f, 26f, 32f })
                foreach (float turn in new[] { 25f, 55f, -10f, 90f, 140f })
                    foreach (float s in new[] { side, -side })
                    {
                        var at = gate + Quaternion.Euler(0f, -turn * s, 0f) * new Vector3(s * far, 0f, 0f);
                        bool clear = true;
                        for (int k = 0; k < 9 && clear; k++)
                        {
                            var probe = at + (k == 8 ? Vector3.zero : Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * 9f);
                            clear = Paint(probe)[road] < 0.3f;
                        }
                        if (clear) return at;
                    }
            return gate + new Vector3(side * 26f, 0f, 14f);
        }

        private void Fill(int camp)
        {
            for (int n = 0; n < 3; n++)
            {
                // two of the camp's own kind and one other
                string kind = Kinds[(n < 2 ? camp : camp + 3) % Kinds.Length];
                Vector3 pos = camps[camp] + new Vector3(Mathf.Cos(n * 2.1f) * 2.4f, 0f, Mathf.Sin(n * 2.1f) * 2.4f);
                if (Terrain.activeTerrain != null) pos.y = Terrain.activeTerrain.SampleHeight(pos) + Terrain.activeTerrain.transform.position.y;
                _alive[camp].Add(EterniusEnemy.Spawn(catalog, EterniusGameLoop.Instance?.GetArchetype(kind), kind, pos, false, null, 0.9f, 0.5f, null, transform));
                _alive[camp][_alive[camp].Count - 1].enabled = false; // wandering: cannot attack or be shot
                var agent = _alive[camp][_alive[camp].Count - 1].GetComponent<UnityEngine.AI.NavMeshAgent>();
                if (agent != null) agent.enabled = false; // Wander moves them; two movers made them jitter
            }
        }

        private void Update()
        {
            var hero = EterniusHeroController.Instance;
            var loop = EterniusGameLoop.Instance;
            if (_leaving || hero == null || loop == null) return;
            if (_battle == null || _battle.Active) return;
            if (Wander(hero)) return;
            if (_treeDoor.HasValue)
            {
                Vector3 d = hero.transform.position - _treeDoor.Value;
                float dist = new Vector2(d.x, d.z).magnitude;
                if (dist < 14f && !_treeNamed) { _treeNamed = true; loop.ShowBanner("The Great Tree. Walk in between its roots.", 4f); }
                if (dist < 2.5f) { _leaving = true; loop.LoadGate(Rootdeep); return; }
            }
            for (int i = 0; i < dungeonGates.Count; i++)
            {
                Vector3 d = hero.transform.position - dungeonGates[i].position;
                float dist = new Vector2(d.x, d.z).magnitude;
                if (dist < 14f && _nearGate != i)
                {
                    _nearGate = i;
                    var gate = loop.GetGateEntry(i);
                    loop.ShowBanner($"Gate {i + 1}: {gate?.gateTitle ?? gate?.name}. Walk in to enter.", 4f);
                }
                if (dist > 2.5f) continue;
                _leaving = true;
                loop.LoadGate(i); // picks that level, then opens the dungeon scene
                return;
            }
        }

        // Monsters stroll round their camp. Walking into one starts the fight with that whole group.
        private bool Wander(EterniusHeroController hero)
        {
            for (int i = 0; i < _alive.Count; i++)
            {
                for (int n = 0; n < _alive[i].Count; n++)
                {
                    var e = _alive[i][n];
                    if (e == null) continue;
                    float a = Time.time * 0.25f + n * 2.1f + i;
                    Vector3 aim = camps[i] + new Vector3(Mathf.Cos(a) * 3.2f, 0f, Mathf.Sin(a * 1.3f) * 3.2f);
                    Vector3 step = aim - e.transform.position;
                    step.y = 0f;
                    if (step.sqrMagnitude > 0.04f)
                    {
                        Vector3 pos = e.transform.position + step.normalized * Mathf.Min(step.magnitude, 1.1f * Time.deltaTime);
                        if (Terrain.activeTerrain != null) pos.y = Terrain.activeTerrain.SampleHeight(pos) + Terrain.activeTerrain.transform.position.y;
                        e.transform.SetPositionAndRotation(pos, Quaternion.Slerp(e.transform.rotation, Quaternion.LookRotation(step), Time.deltaTime * 4f));
                    }
                    e.GetComponent<EterniusMixamoAnim>()?.SetMoving(0.3f, true);

                    Vector3 gap = e.transform.position - hero.transform.position;
                    if (new Vector2(gap.x, gap.z).magnitude > 2.4f) continue;
                    StartBattle(i, e.transform.position);
                    return true;
                }
            }
            return false;
        }

        private void StartBattle(int camp, Vector3 where)
        {
            var kinds = new List<string>();
            foreach (var e in _alive[camp])
                if (e != null) { kinds.Add(e.ArchetypeId); Destroy(e.gameObject); }
            _alive[camp].Clear();
            _clearedAt[camp] = float.MaxValue; // no refill while this one is being fought
            _battle.Begin(where, kinds, catalog, () => _clearedAt[camp] = Time.time);
        }

        public static bool InDungeon => SceneManager.GetActiveScene().name == DungeonScene && Application.CanStreamedLevelBeLoaded(SceneName);

        public static void LeaveDungeon()
        {
            if (!InDungeon) return;
            Time.timeScale = 1f;
            EterniusCombatTarget.ActiveTargets.Clear();
            SceneManager.LoadScene(SceneName);
        }

        // In a dungeon, B takes you back out into the world.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == DungeonScene) new GameObject("ReturnToWorld").AddComponent<ReturnToWorld>();
        }

        private class ReturnToWorld : MonoBehaviour
        {
            private void Update()
            {
                if (!Eternius.Core.EterniusKeys.PanelOpen && Keyboard.current != null && Keyboard.current.bKey.wasPressedThisFrame) LeaveDungeon();
            }
        }
    }
}
