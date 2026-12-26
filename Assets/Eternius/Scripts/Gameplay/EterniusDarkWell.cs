using System;
using Eternius.Core;
using Eternius.Data;
using UnityEngine;

namespace Eternius.Gameplay
{
    public class EterniusDarkWell : EterniusCombatTarget
    {
        public event Action<EterniusDarkWell> Destroyed;

        private Transform _orb;
        private EterniusAssetCatalog _catalog;
        private EnemyArchetype _wraithArch;
        private float _summonCd = 6f;

        public static EterniusDarkWell Spawn(EterniusAssetCatalog catalog, EnemyArchetype wraithArch, Vector3 worldPos, float hpScale = 1f, Transform parent = null)
        {
            if (World.EterniusJourney.Stand(ref worldPos)) { }
            else if (Physics.Raycast(worldPos + Vector3.up * 15f, Vector3.down, out var hit, 40f, ~0, QueryTriggerInteraction.Ignore))
                worldPos.y = hit.point.y;

            var go = new GameObject("DarkWell");
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = worldPos;

            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var stoneMat = new Material(shader) { color = new Color(0.18f, 0.10f, 0.26f) };
            var glowMat = new Material(shader) { color = new Color(0.76f, 0.28f, 1f) };
            if (glowMat.HasProperty("_EmissionColor")) { glowMat.EnableKeyword("_EMISSION"); glowMat.SetColor("_EmissionColor", new Color(0.78f, 0.25f, 1f) * 2.5f); }

            var phPit = catalog != null ? catalog.GetPrefab("Models/Props/stone_fire_pit.glb") : null;
            var phStatue = catalog != null ? catalog.GetPrefab("Models/Props/gothic_statue.glb") : null;
            if (phPit != null)
            {
                var pInst = Instantiate(phPit, go.transform);
                pInst.name = "WellFirePit";
                pInst.transform.localPosition = Vector3.down * 0.08f;
                pInst.transform.localScale = Vector3.one * 1.45f;
                if (phStatue != null)
                {
                    var sInst = Instantiate(phStatue, go.transform);
                    sInst.name = "WellStatue";
                    sInst.transform.localPosition = new Vector3(0f, 0.35f, -0.45f);
                    sInst.transform.localScale = Vector3.one * 0.85f;
                }
            }
            else
            {
                var baseCyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                baseCyl.transform.SetParent(go.transform, false);
                baseCyl.transform.localPosition = new Vector3(0f, 0.6f, 0f);
                baseCyl.transform.localScale = new Vector3(1.8f, 0.6f, 1.8f);
                baseCyl.GetComponent<Renderer>().sharedMaterial = stoneMat;
            }

            var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(orb.GetComponent<Collider>());
            orb.transform.SetParent(go.transform, false);
            orb.transform.localPosition = new Vector3(0f, 2.25f, 0f);
            orb.transform.localScale = Vector3.one * 0.72f;
            orb.GetComponent<Renderer>().sharedMaterial = glowMat;

            EterniusVFX.AttachAmbientAura(go.transform, new Color(0.68f, 0.24f, 0.95f), 1.3f, 18f);
            EterniusVFX.AttachTorchFlame(go.transform, new Vector3(0f, 1.15f, 0f), true, 12f, new Color(0.68f, 0.26f, 0.95f));

            var w = go.AddComponent<EterniusDarkWell>();
            w.DisplayName = "Dark Well";
            w.MaxHp = Mathf.Round(165f * hpScale * EterniusEnemy.GrownHealth);
            w.Hp = w.MaxHp;
            w.HitRadius = 1.25f;
            w.CenterHeight = 1.8f;
            w.XpReward = 35;
            w.CoinReward = 15;
            w._orb = orb.transform;
            w._catalog = catalog;
            w._wraithArch = wraithArch;
            w.CacheRenderers();
            return w;
        }

        protected override void Update()
        {
            base.Update();
            if (!IsAlive) return;

            if (_orb != null)
            {
                _orb.localPosition = new Vector3(0f, 2.25f + Mathf.Sin(Time.time * 3f) * 0.18f, 0f);
                _orb.Rotate(Vector3.up, 70f * Time.deltaTime);
            }

            _summonCd -= Time.deltaTime;
            var hero = EterniusHeroController.Instance;
            if (_summonCd <= 0f && hero != null && Vector3.Distance(transform.position, hero.transform.position) <= 24f)
            {
                _summonCd = 11f;
                if (ActiveTargets.Count < 8)
                {
                    Vector3 spawnAt = transform.position + new Vector3(UnityEngine.Random.Range(-2.5f, 2.5f), 0f, UnityEngine.Random.Range(-2.5f, 2.5f));
                    string kind = EterniusMobs.Summon();
                    EterniusEnemy.Spawn(_catalog, EterniusGameLoop.Instance?.GetArchetype(EterniusMobs.Stats(kind)) ?? _wraithArch, kind, spawnAt, false, null, 0.85f, 0.95f, null, transform.parent);
                }
            }
        }

        protected override void OnDied()
        {
            base.OnDied();
            EterniusVFX.SpawnSpellExplosion(transform.position + Vector3.up * 1.4f, 5.5f, new Color(0.8f, 0.35f, 1f));
            Destroyed?.Invoke(this);
            Destroy(gameObject);
        }
    }
}
