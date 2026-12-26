using System;
using Eternius.Core;
using Eternius.Data;
using UnityEngine;
using UnityEngine.AI;

namespace Eternius.Gameplay
{
    public class EterniusEnemy : EterniusCombatTarget
    {
        public string ArchetypeId = "wraith";
        public string SpecialPower;
        public bool IsGuardian;
        public float MoveSpeed = 3.5f;
        public float AttackDamage = 12f;
        public float PreferredRange;
        public float AttackRange = 1.6f;

        public event Action<EterniusEnemy> Died;

        private NavMeshAgent _agent;
        private EterniusMixamoAnim _anim;
        private float _attackCd;
        private float _specialCd = 4.5f;
        private bool _isRanged;
        private bool _aggroVoiced;

        /// <summary>Monsters get tougher as the hero levels up.</summary>
        public static float GrownHealth => Eternius.Core.EterniusLevels.MonsterHealth(EterniusGameLoop.Instance != null ? EterniusGameLoop.Instance.Level : 1);

        public const float HealthScale = 2.5f; // how tough ordinary monsters and guardians are

        public static EterniusEnemy Spawn(
            EterniusAssetCatalog catalog,
            EnemyArchetype arch,
            string kind,
            Vector3 worldPos,
            bool isGuardian = false,
            string overrideName = null,
            float hpMult = 1f,
            float sizeMult = 1f,
            string power = null,
            Transform parent = null,
            string preferredBody = null,
            string tintHex = null)
        {
            EterniusFall.Warm(catalog);
            bool treant = kind.StartsWith("treant");
            if (treant) sizeMult *= UnityEngine.Random.Range(0.85f, 1.18f); // no two trees the same size
            var go = new GameObject(isGuardian ? $"Guardian_{overrideName ?? kind}" : $"Enemy_{kind}");
            if (parent != null) go.transform.SetParent(parent, false);

            if (World.EterniusJourney.Stand(ref worldPos)) { }
            else if (Physics.Raycast(worldPos + Vector3.up * 15f, Vector3.down, out var hit, 40f, ~0, QueryTriggerInteraction.Ignore))
                worldPos.y = hit.point.y;

            if (NavMesh.SamplePosition(worldPos, out var nmHit, 6f, NavMesh.AllAreas))
                worldPos = nmHit.position;

            go.transform.position = worldPos;

            string modelPath = arch?.modelPath ?? (kind switch
            {
                "seer" => "Models/Characters/skeleton.glb",
                "brute" => "Models/Characters/maw.glb",
                "champion" => "Models/Characters/warrok.glb",
                "wolf" => "Models/Heroes_Procedural/wolf.glb",
                "imp" => "Models/Heroes_Procedural/imp.glb",
                _ => "Models/Characters/ganfaul.glb",
            });

            modelPath = EterniusBodies.ForMonster(kind) ?? modelPath;
            var prefab = catalog != null ? catalog.GetPrefab(modelPath) : null;
            float baseScale = (arch?.sizeScale ?? 1f) * sizeMult;
            bool tripo = EterniusBodies.TryTripo(catalog, kind, out var tripoPrefab, out float tripoHeight, string.IsNullOrEmpty(preferredBody) ? EterniusMobs.Body(kind) : preferredBody);
            if (tripo) { prefab = tripoPrefab; modelPath = "Models/Tripo"; }
            GameObject visual;
            if (prefab != null)
            {
                visual = Instantiate(prefab, go.transform);
                visual.name = "Model";
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = modelPath.Contains("Heroes_Procedural") ? Quaternion.Euler(0f, 180f, 0f) // the home-made models face backwards
                    : tripo && prefab.name.StartsWith("et_drake") ? Quaternion.Euler(0f, -90f, 0f) : Quaternion.identity; // the green drake was made side on
                visual.transform.localScale = Vector3.one * (baseScale * EterniusBodies.ModelScale(kind));
                if (tripo)
                {
                    // Tripo characters come about one unit tall, in their own colours and already armed
                    var parts = visual.GetComponentsInChildren<Renderer>();
                    if (parts.Length > 0)
                    {
                        var box = parts[0].bounds;
                        foreach (var r in parts) box.Encapsulate(r.bounds);
                        if (box.size.y > 0.01f) visual.transform.localScale = visual.transform.localScale * (tripoHeight * baseScale / box.size.y);
                    }
                    EterniusCritterGait.Dress(visual);
                    // the frost golem's feet were exported a little under the floor
                    if (tripoPrefab.name.StartsWith("et_frost_golem_anim"))
                        visual.transform.localPosition = Vector3.up * (0.07f * visual.transform.localScale.y);
                    Eternius.World.EterniusTown.Lift(visual, 0.25f);
                    if (treant) visual.transform.localPosition = Vector3.down * 0.14f; // the walking mesh sits a little above the floor, and roots should bite
                }
            }
            else
            {
                visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                visual.transform.SetParent(go.transform, false);
                visual.transform.localPosition = new Vector3(0f, 0.9f * baseScale, 0f);
                visual.transform.localScale = Vector3.one * baseScale;
                var c = visual.GetComponent<Collider>();
                if (c != null) Destroy(c);
            }

            var e = go.AddComponent<EterniusEnemy>();
            e.ArchetypeId = kind;
            e.DisplayName = !string.IsNullOrEmpty(overrideName) ? overrideName
                : kind == "treant_thin" ? "Sapling Stalker" : kind == "treant_stump" ? "Stumpback" : (EterniusMobs.Name(kind) ?? arch?.displayName ?? kind);
            e.IsGuardian = isGuardian;
            e.SpecialPower = power;
            e.MaxHp = Mathf.Round((arch?.hp ?? 35f) * hpMult * HealthScale * GrownHealth);
            e.Hp = e.MaxHp;
            e.MoveSpeed = Mathf.Max(2.9f, arch?.speedMetersPerSec ?? 3.4f);
            bool brisk = Core.EterniusSessionConfig.ActiveLevelIndex >= 20; // levels 21 on: orcs that charge rather than stroll
            if (brisk) e.MoveSpeed *= 1.5f;
            if (kind == "treant_stump") e.MoveSpeed *= 0.65f; // slow and heavy
            e.AttackDamage = Mathf.Max(6f, arch?.damageHp ?? 12f) * (isGuardian ? 1.15f : 1f);
            e.PreferredRange = arch?.preferredDistanceMeters ?? 0f;
            e._isRanged = e.PreferredRange > 1.5f;
            e.AttackRange = Mathf.Max(1.4f, (arch?.reachMeters ?? 1.0f) + 0.5f) * Mathf.Clamp(baseScale, 0.9f, 1.8f);
            e.HitRadius = Mathf.Clamp(0.75f * baseScale, 0.65f, 1.7f);
            e.CenterHeight = 1.05f * Mathf.Clamp(baseScale, 0.8f, 1.8f);
            e.XpReward = (arch?.xpReward ?? 10) * (isGuardian ? 4 : 1);
            e.CoinReward = (arch?.coinReward ?? 4) * (isGuardian ? 4 : 1);

            if (tripo) EterniusMobs.Colour(visual, tripoPrefab.name);
            if (prefab != null && !tripo) EterniusBodies.Tint(visual, EterniusBodies.MonsterTint(kind), 1f);
            if (prefab != null && !string.IsNullOrEmpty(tintHex)) EterniusBodies.Tint(visual, EterniusCoords.ParseHex(tintHex, Color.white), 1f);
            e._anim = go.AddComponent<EterniusMixamoAnim>();
            e._anim.Init(visual);

            // Attach real CC0 KayKit weapons/shields to Mixamo enemy hands + guardian aura!
            if (catalog != null && prefab != null && !tripo)
            {
                var rHand = EterniusHeroGearVisuals.FindBonePublic(visual.transform, "RightHand", "Hand_R", "mixamorig:RightHand");
                if (rHand != null)
                {
                    string weapPath = kind == "seer" ? "Packs/KayKitSkeletons/Skeleton_Staff.gltf"
                        : (kind == "brute" || kind == "champion" ? "Packs/KayKitSkeletons/Skeleton_Axe.gltf" : "Packs/KayKitSkeletons/Skeleton_Blade.gltf");
                    var wp = catalog.GetPrefab(weapPath);
                    if (wp != null)
                    {
                        var wi = Instantiate(wp, rHand);
                        wi.transform.localPosition = new Vector3(0.03f, 0.12f, 0.02f);
                        wi.transform.localRotation = Quaternion.Euler(75f, 0f, -10f);
                        wi.transform.localScale = Vector3.one * 0.72f;
                    }
                }
                if (isGuardian)
                {
                    var lHand = EterniusHeroGearVisuals.FindBonePublic(visual.transform, "LeftHand", "Hand_L", "mixamorig:LeftHand");
                    var shPrefab = catalog.GetPrefab("Packs/KayKitSkeletons/Skeleton_Shield_Large_A.gltf");
                    if (lHand != null && shPrefab != null)
                    {
                        var si = Instantiate(shPrefab, lHand);
                        si.transform.localPosition = new Vector3(-0.06f, 0.08f, 0.06f);
                        si.transform.localScale = Vector3.one * 0.78f;
                    }
                    EterniusVFX.AttachAmbientAura(go.transform, new Color(0.85f, 0.35f, 1f), 1.15f, 12f);
                }
            }

            e._agent = go.AddComponent<NavMeshAgent>();
            e._agent.speed = e.MoveSpeed;
            if (brisk) { e._agent.acceleration = 24f; e._agent.angularSpeed = 540f; }
            e._agent.radius = Mathf.Clamp(0.45f * baseScale, 0.35f, 1.1f);
            e._agent.height = 1.8f * baseScale;
            e._agent.stoppingDistance = e._isRanged ? Mathf.Max(4f, e.PreferredRange * 0.75f) : e.AttackRange * 0.85f;
            if (!e._agent.isOnNavMesh && NavMesh.SamplePosition(go.transform.position, out var h2, 8f, NavMesh.AllAreas))
                e._agent.Warp(h2.position);

            // long bodies stop with their nose at the hero, not inside her
            if (!e._isRanged && tripo)
            {
                float nose = 0f;
                foreach (var r in visual.GetComponentsInChildren<Renderer>())
                {
                    if (r is ParticleSystemRenderer) continue;
                    var b = r.bounds;
                    nose = Mathf.Max(nose, Vector3.Dot(b.center - go.transform.position, go.transform.forward) + (kind == "wolf" || kind == "drake" || kind == "golem" ? b.extents.z : 0f));
                }
                float keep = Mathf.Clamp(nose + 0.35f, e._agent.stoppingDistance, 2.6f);
                e._agent.stoppingDistance = keep;
                e.AttackRange = Mathf.Max(e.AttackRange, keep);
            }

            e.CacheRenderers();
            return e;
        }

        protected override void Update()
        {
            base.Update();
            if (!IsAlive) return;

            var hero = EterniusHeroController.Instance;
            if (hero == null || (EterniusGameLoop.Instance != null && EterniusGameLoop.Instance.State != RunState.Running))
                return;

            _attackCd = Mathf.Max(0f, _attackCd - Time.deltaTime);
            _specialCd = Mathf.Max(0f, _specialCd - Time.deltaTime);

            Vector3 toHero = hero.transform.position - transform.position;
            float dist = new Vector2(toHero.x, toHero.z).magnitude;
            bool room = Core.EterniusSessionConfig.ActiveLevelIndex >= 21; // small arenas: they wait until you come to them
            float aggro = room ? (IsGuardian ? 21f : 14f) : (IsGuardian ? 26f : 19f);

            if (IsStunned || IsCasting)
            {
                if (_agent != null && _agent.isOnNavMesh) { _agent.isStopped = true; _agent.velocity = Vector3.zero; }
                _anim?.SetMoving(0f, true);
                return;
            }
            if (_agent != null) _agent.speed = MoveSpeed * SpeedMult;

            if (dist > aggro)
            {
                if (_agent != null && _agent.isOnNavMesh) _agent.isStopped = true;
                _anim?.SetMoving(0f, true);
                return;
            }
            if (!_aggroVoiced)
            {
                _aggroVoiced = true;
                EterniusWorldAudio.PlayMonsterAggro(ArchetypeId);
            }

            Vector3 flatDir = new Vector3(toHero.x, 0f, toHero.z);
            if (flatDir.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flatDir.normalized), Time.deltaTime * 8f);

            if (_agent != null && _agent.isOnNavMesh)
            {
                _agent.isStopped = false;
                _agent.SetDestination(hero.transform.position);
                // it cannot brake in time from a run, so it is stopped at arm's length and eased back out if pushed in
                if (!_isRanged && dist <= _agent.stoppingDistance)
                {
                    _agent.isStopped = true;
                    _agent.velocity = Vector3.zero;
                    if (dist > 0.01f && dist < _agent.stoppingDistance * 0.8f) _agent.Move(-flatDir / dist * (1.5f * Time.deltaTime));
                }
                _anim?.SetMoving(_agent.velocity.magnitude / Mathf.Max(0.1f, MoveSpeed), true);
            }
            else
            {
                float stopD = _isRanged ? 7.5f : AttackRange;
                if (dist > stopD)
                {
                    transform.position += flatDir.normalized * (MoveSpeed * SpeedMult * Time.deltaTime);
                    _anim?.SetMoving(0.8f, true);
                }
                else _anim?.SetMoving(0f, true);
            }

            if (_isRanged)
            {
                if (dist <= 16f && _attackCd <= 0f)
                {
                    _attackCd = 2.8f;
                    _anim?.PlayAction("cast", 0.9f);
                    BeginCast("Shadow Bolt", 0.9f, () =>
                    {
                        Vector3 origin = TargetCenter;
                        Vector3 dir = (hero.transform.position + Vector3.up * 1.0f - origin).normalized;
                        EterniusProjectile.Spawn(origin, dir, false, AttackDamage, 10.5f, 20f, 0.22f, new Color(0.75f, 0.32f, 1f));
                    });
                }
            }
            else if (dist <= AttackRange + 0.5f && _attackCd <= 0f)
            {
                _attackCd = 1.35f;
                hero.ReceiveEnemyHit(AttackDamage);
                _anim?.PlayAction("slash", 0.35f);
            }

            if (IsGuardian && _specialCd <= 0f && dist <= 18f)
            {
                _specialCd = 6.5f;
                string name = SpecialPower == "shockwave" ? "Shockwave" : SpecialPower == "rain" ? "Fire Rain" : SpecialPower == "summon" ? "Summon" : "Bolt Ring";
                _anim?.PlayAction("cast", 1.4f);
                BeginCast(name, 1.4f, () => FireGuardianSpecial(hero));
            }
        }

        private void FireGuardianSpecial(EterniusHeroController hero)
        {
            if (SpecialPower == "shockwave")
            {
                EterniusHeroController.SpawnExpandingRing(transform.position + Vector3.up * 0.25f, 8.5f, new Color(0.85f, 0.35f, 1f), 0.65f);
                if (Vector3.Distance(transform.position, hero.transform.position) <= 8.5f)
                    hero.ReceiveEnemyHit(AttackDamage * 1.15f);
            }
            else if (SpecialPower == "rain")
            {
                Color rainCol = new Color(1f, 0.42f, 0.18f);
                Vector3[] offsets = { Vector3.zero, new Vector3(3.5f, 0f, 1.2f), new Vector3(-3.5f, 0f, -1.2f) };
                foreach (var off in offsets)
                    EterniusBossMark.Circle(BossFight.At_(hero.transform.position), hero.transform.position + off, 2.4f, 0.95f, AttackDamage * 1.1f, EterniusBossMark.Nearest(rainCol));
            }
            else if (SpecialPower == "summon")
            {
                if (EterniusCombatTarget.ActiveTargets.Count < 8)
                {
                    var cat = EterniusHeroController.Instance?.catalog;
                    var gl = EterniusGameLoop.Instance;
                    for (int i = 0; i < 2; i++)
                    {
                        string mk = EterniusMobs.Summon();
                        Vector3 side = transform.right * (i == 0 ? -2.5f : 2.5f);
                        Spawn(cat, gl?.GetArchetype(EterniusMobs.Stats(mk)), mk, transform.position + side, false, null, 0.55f, 0.85f, null, transform.parent);
                    }
                }
            }
            else
            {
                int count = 8;
                for (int i = 0; i < count; i++)
                {
                    float a = (i * 360f / count) * Mathf.Deg2Rad;
                    Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    EterniusProjectile.Spawn(TargetCenter, d, false, AttackDamage * 0.9f, 7.8f, 16f, 0.20f, new Color(0.95f, 0.42f, 1f));
                }
            }
        }

        protected override void OnDied()
        {
            base.OnDied();
            if (_agent != null) _agent.enabled = false;
            _anim?.PlayDeath();
            EterniusVFX.SpawnDeathPuff(transform.position, IsGuardian ? new Color(0.88f, 0.36f, 1f) : new Color(0.45f, 0.25f, 0.65f));
            EterniusWorldAudio.PlayMonsterDeath(ArchetypeId);
            var ember = ArchetypeId == "brute" || ArchetypeId == "champion" || ArchetypeId == "drake" || ArchetypeId == "wolf"
                ? new Color(1f, 0.45f, 0.12f) : new Color(0.66f, 0.36f, 1f);
            bool tree = ArchetypeId.StartsWith("treant"); // they have a falling clip of their own
            var death = gameObject.AddComponent<EterniusDeath>();
            death.Begin(tree ? new Color(0.55f, 0.85f, 0.25f) : ember,
                tree || !EterniusFall.CanFollow(transform) ? (_anim != null ? _anim.DeathClipLength : 0f) : 0f);
            Died?.Invoke(this);
            Destroy(gameObject, death.Length + 0.05f);
        }
    }
}
