using System;
using Eternius.Core;
using UnityEngine;

namespace Eternius.Gameplay
{
    // Grounded dark-fantasy ember shrine wisp (replaces the old 15m solid yellow cylinder + spinning cube)
    // and cleanly destroys runtime materials on collection/destroy.
    public class EterniusLightBeacon : MonoBehaviour
    {
        public string Kind = "true";
        public bool Collected { get; private set; }
        public event Action<EterniusLightBeacon> OnCollected;

        private Transform _wisp;
        private Material _coreMat;
        private Material _ringMat;

        public static EterniusLightBeacon Spawn(Vector3 worldPos, string kind = "true", Transform parent = null, EterniusAssetCatalog catalog = null)
        {
            // Prefer sampling active Terrain height directly so beacons never snap onto arches or roofs
            var activeTerrain = Terrain.activeTerrain;
            if (World.EterniusJourney.Stand(ref worldPos)) { }
            else if (activeTerrain != null)
            {
                worldPos.y = activeTerrain.SampleHeight(worldPos) + activeTerrain.transform.position.y;
            }
            else if (Physics.Raycast(worldPos + Vector3.up * 15f, Vector3.down, out var hit, 40f, ~0, QueryTriggerInteraction.Ignore))
            {
                worldPos.y = hit.point.y;
            }

            var go = new GameObject($"LightBeacon_{kind}");
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = worldPos;

            Color col = kind == "dark" ? new Color(0.68f, 0.34f, 0.95f) : new Color(1f, 0.74f, 0.28f);
            var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            // Grounded stone brazier base if catalog provides it
            var basePrefab = catalog?.GetPrefab("Models/Props/stone_fire_pit.glb")
                ?? catalog?.GetPrefab("Packs/KayKitDungeon/candle_triple.gltf.glb");
            if (basePrefab != null)
            {
                var baseInst = Instantiate(basePrefab, go.transform);
                baseInst.name = "ShrineBase";
                baseInst.transform.localPosition = Vector3.down * 0.04f;
                baseInst.transform.localScale = Vector3.one * 0.58f;
            }

            // Small glowing ember wisp orb (0.24m instead of 0.65m cube + 15m vertical cylinder)
            var wisp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            wisp.name = "EmberWisp";
            Destroy(wisp.GetComponent<Collider>());
            wisp.transform.SetParent(go.transform, false);
            wisp.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            wisp.transform.localScale = Vector3.one * 0.24f;

            var coreMat = new Material(litShader) { color = col };
            if (coreMat.HasProperty("_EmissionColor"))
            {
                coreMat.EnableKeyword("_EMISSION");
                coreMat.SetColor("_EmissionColor", col * 2.4f);
            }
            wisp.GetComponent<Renderer>().sharedMaterial = coreMat;

            // Subtle low ground runic ring
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "ShrineRing";
            Destroy(ring.GetComponent<Collider>());
            ring.transform.SetParent(go.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            ring.transform.localScale = new Vector3(1.55f, 0.015f, 1.55f);

            var ringMat = new Material(litShader) { color = new Color(col.r, col.g, col.b, 0.22f) };
            if (ringMat.HasProperty("_Surface"))
            {
                ringMat.SetFloat("_Surface", 1f);
                ringMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                ringMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                ringMat.SetInt("_ZWrite", 0);
                ringMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                ringMat.renderQueue = 3000;
            }
            if (ringMat.HasProperty("_EmissionColor"))
            {
                ringMat.EnableKeyword("_EMISSION");
                ringMat.SetColor("_EmissionColor", col * 0.9f);
            }
            ring.GetComponent<Renderer>().sharedMaterial = ringMat;

            var b = go.AddComponent<EterniusLightBeacon>();
            b.Kind = kind;
            b._wisp = wisp.transform;
            b._coreMat = coreMat;
            b._ringMat = ringMat;

            EterniusVFX.AttachAmbientAura(go.transform, col, 0.65f, 12f);

            var plGo = new GameObject("BeaconLight");
            plGo.transform.SetParent(go.transform, false);
            plGo.transform.localPosition = new Vector3(0f, 1.35f, 0f);
            var pl = plGo.AddComponent<Light>();
            pl.type = LightType.Point;
            pl.color = col;
            pl.intensity = 3.2f;
            pl.range = 8.5f;
            pl.shadows = LightShadows.None;
            var flicker = plGo.AddComponent<EterniusLightFlicker>();
            flicker.BaseIntensity = 3.2f;
            flicker.Amplitude = 0.55f;
            flicker.Speed = 5.0f;

            return b;
        }

        private void Update()
        {
            if (Collected) return;

            if (_wisp != null)
            {
                float t = Time.time;
                _wisp.localPosition = new Vector3(Mathf.Sin(t * 1.6f) * 0.08f, 1.15f + Mathf.Sin(t * 2.6f) * 0.16f, Mathf.Cos(t * 1.4f) * 0.08f);
            }

            var hero = EterniusHeroController.Instance;
            if (hero != null && Vector3.Distance(transform.position, hero.transform.position) <= 2.4f)
                Collect();
        }

        public void Collect()
        {
            if (Collected) return;
            Collected = true;
            EterniusAudio.Instance?.PlayPickup();
            EterniusGameLoop.Instance?.HealScaled(15f);
            EterniusGameLoop.Instance?.AddMana(25f);
            EterniusVFX.SpawnNovaBurst(transform.position + Vector3.up * 0.4f, 3.6f, new Color(1f, 0.78f, 0.28f));
            OnCollected?.Invoke(this);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (_coreMat != null) Destroy(_coreMat);
            if (_ringMat != null) Destroy(_ringMat);
        }
    }
}
