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
    public class EterniusLevelAtmosphere : MonoBehaviour
    {
        private static bool _hooked;
        private static EterniusLevelAtmosphere _instance;

        private float _baseFogDensity;
        private bool _fogReady;
        private bool _arrivalsReady;
        private readonly HashSet<EterniusCombatTarget> _seenTargets = new HashSet<EterniusCombatTarget>();
        private Color _puffColor = new Color(0.32f, 0.24f, 0.48f);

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
            var go = new GameObject("EterniusLevelAtmosphere");
            _instance = go.AddComponent<EterniusLevelAtmosphere>();
        }

        private IEnumerator Start()
        {
            yield return null; // let EterniusBiomeWeather and level loader settle
            var loader = FindAnyObjectByType<EterniusLevelLoader>();
            var lvl = loader?.LoadedLevel;
            _baseFogDensity = RenderSettings.fogDensity;
            _fogReady = RenderSettings.fog && _baseFogDensity > 0.0005f;

            if (lvl != null)
            {
                Color accent = EterniusCoords.ParseHex(lvl.colors?.colour, new Color(1f, 0.80f, 0.34f));
                _puffColor = EterniusCoords.ParseHex(lvl.colors?.dark, _puffColor);
                SpawnGateBeacon(lvl.greatGate?.posMeters, accent, "GreatGateBeacon");
                SpawnGateBeacon(lvl.bossCourt?.posMeters, _puffColor, "BossCourtAura");
            }

            // Snapshot initial scene enemies so only newly arriving spawns trigger dust puffs
            yield return new WaitForSeconds(1.5f);
            foreach (var t in EterniusCombatTarget.ActiveTargets)
                if (t != null) _seenTargets.Add(t);
            _arrivalsReady = true;
        }

        /// <summary>For a place that sets its own air after loading, so it is not written back over.</summary>
        public static void UseFog(float density)
        {
            if (_instance == null) return;
            _instance._baseFogDensity = density;
            _instance._fogReady = true;
        }

        private void SpawnGateBeacon(float[] posMeters, Color col, string name)
        {
            if (posMeters == null || posMeters.Length < 3) return;
            Vector3 p = EterniusCoords.ToUnityPos(posMeters);
            var terr = Terrain.activeTerrain;
            if (terr != null)
                p.y = terr.SampleHeight(p) + terr.transform.position.y;
            else if (Physics.Raycast(p + Vector3.up * 16f, Vector3.down, out var hit, 40f, ~0, QueryTriggerInteraction.Ignore))
                p.y = hit.point.y;

            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = p + Vector3.up * 0.5f;

            EterniusVFX.AttachAmbientAura(go.transform, col, 2.2f, 10f);

            var lGo = new GameObject("BeaconLight");
            lGo.transform.SetParent(go.transform, false);
            lGo.transform.localPosition = new Vector3(0f, 3.2f, 0f);
            var light = lGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = col;
            light.intensity = name == "GreatGateBeacon" ? 4.2f : 2.6f;
            light.range = 16f;
            light.shadows = LightShadows.None;
        }

        private void Update()
        {
            // Gently breathe fog density so the mist feels alive
            if (_fogReady && (!EterniusSettings.IsInitialized || EterniusSettings.WeatherEffects))
            {
                float wave = 1f + Mathf.Sin(Time.time * 0.45f) * 0.06f;
                RenderSettings.fogDensity = _baseFogDensity * wave;
            }

            // Trigger emergence smoke puffs for newly spawned enemies near the hero
            if (!_arrivalsReady) return;
            var hero = EterniusHeroController.Instance;
            if (hero == null) return;

            var list = EterniusCombatTarget.ActiveTargets;
            for (int i = 0; i < list.Count; i++)
            {
                var t = list[i];
                if (t == null || !t.IsAlive || _seenTargets.Contains(t)) continue;
                _seenTargets.Add(t);
                if (Vector3.Distance(t.transform.position, hero.transform.position) <= 26f)
                    EterniusVFX.SpawnDeathPuff(t.transform.position + Vector3.up * 0.25f, _puffColor);
            }
        }

        private void OnDestroy()
        {
            if (_fogReady) RenderSettings.fogDensity = _baseFogDensity;
            if (_instance == this) _instance = null;
        }
    }
}
