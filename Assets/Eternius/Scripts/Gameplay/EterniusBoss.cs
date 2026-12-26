using System.Collections.Generic;
using Eternius.Core;
using Eternius.Data;
using Eternius.World;
using UnityEngine;
using UnityEngine.AI;

namespace Eternius.Gameplay
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class EterniusBoss : EterniusCombatTarget
    {
        public static event System.Action<EterniusBoss> BossAwakened;
        public static event System.Action<EterniusBoss> BossEnteredPhase2;
        public static event System.Action<EterniusBoss> BossSlain;

        protected enum BossState { Steer, Telegraph, Attack, Rest }

        public string BossId { get; protected set; } = "janus";
        public string SpecialId { get; protected set; } = "swap";
        public Color AccentColor => _accent;
        public Color DarkColor => _dark;
        public Transform NeckBone { get; protected set; }
        public Transform TwinHeadRoot { get; protected set; }
        public bool IsPhase2 => Hp <= MaxHp * 0.5f;
        public override float DamageTakenMultiplier => _state == BossState.Rest ? 2.0f : 1.0f;

        private BossState _state = BossState.Steer;
        private float _stateTimer = 2.0f;
        private int _turnIndex;
        private EterniusMixamoAnim _anim;
        private NavMeshAgent _agent;
        private Color _accent = new Color(1f, 0.82f, 0.32f);
        private Color _dark = new Color(0.66f, 0.38f, 1f);
        private bool _isSerpent;
        protected bool _ownBody;
        private bool _phase2Announced;
        private EterniusBossKits.Move[] _kit;
        private EterniusBossKits.Move _move;
        private BossFight _fight;
        private Vector3 _home;
        private string _kitId;
        private bool _inCave;
        private float _hoverHeight;
        private float _moveSpeed = 3.8f;
        private float _baseBodyY;
        private readonly List<Material> _runtimeMats = new List<Material>();
        private string _caveStyle;
        private Coroutine _signatureRoutine;
        private bool _signatureBusy;
        private readonly List<GameObject> _signatureTelegraphs = new List<GameObject>();

        private bool IsDarkV2Boss => _caveStyle == "scales" || _caveStyle == "forge" || _caveStyle == "archive";

        /// <summary>A version 2 room may give its boss a different body; empty everywhere else.</summary>
        public static string BodyOverride;

        public static EterniusBoss Spawn(
            EterniusAssetCatalog catalog,
            BossData data,
            Vector3 courtPos,
            float difficultyHealthMult = 1f,
            float difficultySpeedMult = 1f,
            Transform parent = null)
        {
            if (Physics.Raycast(courtPos + Vector3.up * 20f, Vector3.down, out var hit, 50f, ~0, QueryTriggerInteraction.Ignore))
                courtPos.y = hit.point.y;
            if (NavMesh.SamplePosition(courtPos, out var nmHit, 10f, NavMesh.AllAreas))
                courtPos = nmHit.position;

            string id = data?.id ?? "janus";
            var go = new GameObject($"Boss_{id}");
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = courtPos;

            bool useMixamo = data?.bossLook != null && !string.IsNullOrEmpty(data.bossLook.skinnedBodyModelPath);
            string modelPath = useMixamo
                ? data.bossLook.skinnedBodyModelPath
                : (EterniusBodies.IsDamaged(id) && catalog != null && catalog.GetPrefab(EterniusBodies.Dragon) != null
                    ? EterniusBodies.Dragon
                    : (data?.proceduralModelPath ?? $"Models/Heroes_Procedural/{id}.glb"));
            // a boss with an animated model of their own wears that, untinted and with their own head
            string ownModel = EterniusBodies.BossModel(catalog, id);
            bool own = catalog != null && catalog.GetPrefab(ownModel) != null;
            if (own) { modelPath = ownModel; useMixamo = true; }

            var prefab = catalog != null ? catalog.GetPrefab(modelPath) : null;
            float scale = useMixamo ? 1.45f : 1.35f;
            bool swapped = BodyOverride != null && catalog != null && catalog.GetPrefab(BodyOverride) != null;
            if (swapped) { modelPath = BodyOverride; prefab = catalog.GetPrefab(BodyOverride); useMixamo = false; own = false; }

            var level = FindAnyObjectByType<Eternius.World.EterniusLevelLoader>()?.LoadedLevel;
            bool special = !string.IsNullOrEmpty(level?.bossBody) && catalog != null && catalog.GetPrefab(level.bossBody) != null;
            if (special) { prefab = catalog.GetPrefab(level.bossBody); modelPath = level.bossBody; useMixamo = true; own = true; swapped = false; }

            GameObject body;
            if (prefab != null)
            {
                body = Instantiate(prefab, go.transform);
                body.name = useMixamo && !special ? $"BossBody_{data?.bossLook?.bodyId}" : $"BossBody_{id}";
                body.transform.localPosition = Vector3.zero;
                // the home-made models were built facing backwards
                body.transform.localRotation = modelPath.Contains("Heroes_Procedural") ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
                body.transform.localScale = Vector3.one * scale;
                if (own) body.transform.localScale = Vector3.one * EterniusBodies.BossScale(modelPath);
                if (special) // these creature files are a metre tall with their feet at the bottom
                {
                    body.transform.localScale = Vector3.one * 6.5f;
                    body.transform.localPosition = Vector3.zero;
                }
                if (modelPath.StartsWith("Models/Bosses/")) EterniusMobs.Colour(body, "boss");
                if (modelPath == EterniusBodies.Dragon) EterniusBodies.DressDragon(body, id, 2f, 2f);
                if (swapped)
                {
                    StandOnFloor(body, 5.6f);
                    body.AddComponent<EterniusSerpentMotion>();
                }
            }
            else
            {
                body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.name = $"BossBody_Fallback_{id}";
                body.transform.SetParent(go.transform, false);
                body.transform.localPosition = new Vector3(0f, 1.4f, 0f);
                body.transform.localScale = Vector3.one * 1.45f;
                var c = body.GetComponent<Collider>();
                if (c != null) Destroy(c);
            }

            var boss = go.AddComponent<EterniusBoss>();
            boss._ownBody = own && prefab != null;
            boss.InitBoss(data, body, useMixamo, difficultyHealthMult, difficultySpeedMult);
            return boss;
        }

        protected void InitBoss(BossData data, GameObject body, bool useMixamo, float diffHpMult, float diffSpdMult)
        {
            BossId = data?.id ?? "janus";
            SpecialId = data?.special?.id ?? "swap";
            var caveData = FindAnyObjectByType<EterniusLevelLoader>()?.LoadedLevel?.cave;
            _caveStyle = caveData != null ? CaveStyle.Normalize(caveData.style) : null;

            var gate = EterniusGameLoop.Instance?.GetGateEntry(EterniusSessionConfig.ActiveLevelIndex);
            if (IsDarkV2Boss && data != null && !string.IsNullOrEmpty(data.name) && !string.IsNullOrEmpty(data.shadowName))
            {
                DisplayName = $"{data.name} — {data.shadowName}";
            }
            else if (data != null && !string.IsNullOrEmpty(data.name))
            {
                if (!string.IsNullOrEmpty(gate?.guardianTitle))
                    DisplayName = $"{data.name}, {gate.guardianTitle}";
                else if (!string.IsNullOrEmpty(data.shadowName))
                    DisplayName = $"{data.name} — {data.shadowName}";
                else
                    DisplayName = $"{data.name}, Keeper of the Gate";
            }
            else
            {
                DisplayName = "Janus, Keeper of the Gate";
            }
            var own_ = FindAnyObjectByType<Eternius.World.EterniusLevelLoader>()?.LoadedLevel;
            if (!string.IsNullOrEmpty(own_?.bossName)) DisplayName = own_.bossName;
            _accent = EterniusCoords.ParseHex(data?.colors?.colour, new Color(1f, 0.82f, 0.32f));
            _dark = EterniusCoords.ParseHex(data?.colors?.dark, new Color(0.66f, 0.38f, 1f));
            _isSerpent = !useMixamo;
            _home = transform.position;
            _kitId = string.IsNullOrEmpty(own_?.bossBody) ? BossId : "oak"; // the one creature that borrows a god's level
            _hoverHeight = (data?.movementStyle != null && data.movementStyle.hover > 10f)
                ? Mathf.Clamp(data.movementStyle.hover / 110f, 0.35f, 1.75f)
                : 0f;
            _baseBodyY = body.transform.localPosition.y;
            if (BodyOverride != null || !string.IsNullOrEmpty(own_?.bossBody)) _hoverHeight = 0f; // a snake stays on the ground, and so does a level's own creature

            float hpMul = data != null && data.healthMultiplier > 0.1f ? data.healthMultiplier : 1f;
            // by level, not by which god it is: long enough to see every ability at least twice
            float baseHp = (5500f + EterniusSessionConfig.ActiveLevelIndex * 350f) * hpMul * Mathf.Max(0.5f, diffHpMult);

            IsBoss = true;
            MaxHp = Mathf.Round(baseHp * EterniusEnemy.GrownHealth);
            Hp = MaxHp;
            HitRadius = useMixamo ? 1.35f : 1.75f;
            CenterHeight = useMixamo ? 1.65f : 1.85f;
            XpReward = data != null && data.bossXpReward > 0 ? data.bossXpReward : 300;
            CoinReward = data != null && data.bossCoinReward > 0 ? data.bossCoinReward : 150;

            // Optional Mixamo color tint (bosses.js)
            if (useMixamo && !_ownBody && !string.IsNullOrEmpty(data?.bossLook?.tintHex))
            {
                Color tint = EterniusCoords.ParseHex(data.bossLook.tintHex, Color.white);
                foreach (var r in body.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.sharedMaterial == null) continue;
                    var mat = new Material(r.sharedMaterial);
                    mat.color *= tint;
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", mat.GetColor("_BaseColor") * tint);
                    r.sharedMaterial = mat;
                    _runtimeMats.Add(mat);
                }
            }

            _anim = gameObject.AddComponent<EterniusMixamoAnim>();
            _anim.Init(body);
            if (_hoverHeight > 0.05f && useMixamo) EterniusGlide.Attach(this, body.transform, _anim);

            // Shrink Mixamo Neck to 0.02 and mount signature head for head-swap bosses
            if (useMixamo && !_ownBody && data?.bossLook != null && data.bossLook.keepProceduralHead)
                AttachSignatureHead(body, BossId);

            // In the new v2 boss rooms (18-20), present the god's dark version glowing in its dark colour
            if (IsDarkV2Boss)
            {
                var cat0 = EterniusHeroController.Instance?.catalog;
                if (EterniusBodies.BossModel(cat0, BossId) != EterniusBodies.DarkModel(BossId)) // the dark models are dark already
                    ApplyDarkGodLook(body, _dark, m => _runtimeMats.Add(m));
                if (TwinHeadRoot != null) ApplyDarkGodLook(TwinHeadRoot.gameObject, _dark, m => _runtimeMats.Add(m));
                EterniusVFX.AttachAmbientAura(gameObject.transform, _dark, 2.0f, 18f);
            }

            // Attach menacing boss aura particles
            EterniusVFX.AttachAmbientAura(gameObject.transform, _accent, 1.35f, 14f);
            EterniusVFX.AttachAmbientAura(gameObject.transform, _dark, 1.65f, 12f);

            // Attach a real CC0 KayKit staff/axe weapon to humanoid boss right hand
            var cat = EterniusHeroController.Instance?.catalog;
            if (useMixamo && !_ownBody && cat != null)
            {
                var rHand = EterniusHeroGearVisuals.FindBonePublic(body.transform, "RightHand", "Hand_R", "mixamorig:RightHand");
                var wp = cat.GetPrefab(BossId == "janus" || BossId == "raven" || BossId == "anubis" ? "Packs/KayKitSkeletons/Skeleton_Staff.gltf" : "Packs/KayKitSkeletons/Skeleton_Axe.gltf");
                if (rHand != null && wp != null)
                {
                    var wi = Instantiate(wp, rHand);
                    wi.transform.localPosition = new Vector3(0.03f, 0.12f, 0.02f);
                    wi.transform.localRotation = Quaternion.Euler(75f, 0f, -10f);
                    wi.transform.localScale = Vector3.one * 0.85f;
                }
            }

            _agent = gameObject.AddComponent<NavMeshAgent>();
            float spd = (data?.movementStyle != null && data.movementStyle.speed > 20f)
                ? Mathf.Clamp(data.movementStyle.speed / 65f, 3.0f, 5.4f)
                : 3.8f;
            _moveSpeed = spd * Mathf.Max(0.75f, diffSpdMult);
            _agent.speed = _moveSpeed;
            _agent.radius = useMixamo ? 0.75f : 1.05f;
            _agent.height = 2.8f;
            _agent.stoppingDistance = 4.4f;
            if (!_agent.isOnNavMesh && NavMesh.SamplePosition(transform.position, out var h2, 10f, NavMesh.AllAreas))
                _agent.Warp(h2.position);

            CacheRenderers();
            EterniusAudio.Instance?.PlayBossRoar();
            EterniusAudio.Instance?.SetMusicIntensity(0.62f);
            EterniusGameLoop.Instance?.RegisterBoss(this);
            EterniusGameLoop.Instance?.ShowBanner($"{DisplayName} Awakens!", 3.8f);
            BossAwakened?.Invoke(this);
        }

        private static void StandOnFloor(GameObject body, float length)
        {
            var renderers = body.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            Bounds Measure() { var all = renderers[0].bounds; foreach (var r in renderers) all.Encapsulate(r.bounds); return all; }
            var bounds = Measure();
            body.transform.localScale = Vector3.one * (length / Mathf.Max(0.01f, Mathf.Max(bounds.size.x, bounds.size.z)));
            body.transform.position += Vector3.up * (body.transform.parent.position.y - Measure().min.y);
            foreach (var r in renderers) // lifted, or it is lost against the dark walls
                foreach (var m in r.materials)
                    if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", new Color(1.35f, 1.7f, 1.6f));
        }

        /// <summary>Makes this boss tower: bigger, easier to reach, and lifted so it does not dip into the floor.</summary>
        public void Grow(float by, float lift)
        {
            transform.localScale *= by;
            HitRadius *= 1f + (by - 1f) * 0.8f;
            CenterHeight *= 1.5f;
            if (transform.childCount > 0) _baseBodyY += lift / transform.localScale.y;
        }

        /// <summary>Sets a hovering boss's float height in world metres (used in scaled boss rooms).</summary>
        public void SetHoverWorldHeight(float worldMeters)
        {
            float sy = Mathf.Max(0.1f, transform.localScale.y);
            _hoverHeight = worldMeters / sy;
        }

        /// <summary>Lifts the boss's visual child by world metres so its feet sit cleanly on the floor.</summary>
        public void LiftBodyWorld(float worldMeters)
        {
            if (transform.childCount == 0) return;
            float sy = Mathf.Max(0.1f, transform.localScale.y);
            float delta = worldMeters / sy;
            _baseBodyY += delta;
            var body = transform.GetChild(0);
            body.localPosition += Vector3.up * delta;
        }

        /// <summary>Darkens a god's body and makes its dark colour glow (used only in v2 boss rooms 18-20).</summary>
        public static void ApplyDarkGodLook(GameObject body, Color darkColor, System.Action<Material> track)
        {
            if (body == null) return;
            var shade = new Color(0.32f, 0.30f, 0.36f, 1f);
            foreach (var r in body.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    var m = new Material(mats[i]);
                    if (m.HasProperty("_BaseColor"))
                        m.SetColor("_BaseColor", m.GetColor("_BaseColor") * shade);
                    if (m.HasProperty("baseColorFactor"))
                        m.SetColor("baseColorFactor", m.GetColor("baseColorFactor") * shade);
                    if (m.HasProperty("_Color"))
                        m.SetColor("_Color", m.GetColor("_Color") * shade);

                    if (m.HasProperty("emissiveFactor"))
                    {
                        if (m.HasProperty("baseColorTexture") && m.GetTexture("baseColorTexture") != null && m.HasProperty("emissiveTexture"))
                            m.SetTexture("emissiveTexture", m.GetTexture("baseColorTexture"));
                        m.SetColor("emissiveFactor", darkColor * 0.65f);
                        m.EnableKeyword("_EMISSIVE");
                    }
                    if (m.HasProperty("_EmissionColor"))
                    {
                        m.EnableKeyword("_EMISSION");
                        m.SetColor("_EmissionColor", darkColor * 0.65f);
                    }

                    track?.Invoke(m);
                    mats[i] = m;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        private void AttachSignatureHead(GameObject body, string id)
        {
            NeckBone = EterniusHeroGearVisuals.FindBonePublic(body.transform, "Neck", "mixamorig:Neck");
            if (NeckBone != null)
                NeckBone.localScale = Vector3.one * 0.02f;

            var headGo = new GameObject($"BossSignatureHead_{id}");
            headGo.transform.SetParent(transform, false);
            headGo.transform.localPosition = new Vector3(0f, 2.65f, 0f);
            TwinHeadRoot = headGo.transform;

            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material MakeMat(Color c, float emi)
            {
                var m = new Material(shader) { color = c };
                if (emi > 0f && m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * emi); }
                _runtimeMats.Add(m);
                return m;
            }

            var mainMat = MakeMat(_accent, 0.55f);
            var darkMat = MakeMat(new Color(0.22f, 0.13f, 0.32f), 0.45f);
            var goldMat = MakeMat(new Color(0.72f, 0.54f, 0.22f), 0.55f);
            if (goldMat.HasProperty("_Metallic")) goldMat.SetFloat("_Metallic", 0.78f);
            if (goldMat.HasProperty("_Smoothness")) goldMat.SetFloat("_Smoothness", 0.58f);
            if (darkMat.HasProperty("_Metallic")) darkMat.SetFloat("_Metallic", 0.45f);

            switch (id)
            {
                case "janus":
                    // Sculpted Dawn (Gold) + Dusk (Violet) twin masks with glowing eyes, sun-crest spikes & crescent horns
                    var eyeGold = MakeMat(new Color(1f, 0.96f, 0.65f), 2.8f);
                    var eyeViolet = MakeMat(new Color(0.88f, 0.62f, 1f), 2.8f);
                    AddPart(headGo.transform, "DawnFace", PrimitiveType.Sphere, new Vector3(-0.24f, 0f, 0.09f), Vector3.zero, new Vector3(0.46f, 0.52f, 0.38f), goldMat);
                    AddPart(headGo.transform, "DawnEyeL", PrimitiveType.Sphere, new Vector3(-0.34f, 0.06f, 0.27f), Vector3.zero, new Vector3(0.09f, 0.06f, 0.06f), eyeGold);
                    AddPart(headGo.transform, "DawnEyeR", PrimitiveType.Sphere, new Vector3(-0.14f, 0.06f, 0.27f), Vector3.zero, new Vector3(0.09f, 0.06f, 0.06f), eyeGold);
                    AddPart(headGo.transform, "DawnCrest", PrimitiveType.Cube, new Vector3(-0.24f, 0.34f, 0.04f), new Vector3(0f, 0f, 12f), new Vector3(0.10f, 0.36f, 0.14f), goldMat);

                    AddPart(headGo.transform, "DuskFace", PrimitiveType.Sphere, new Vector3(0.24f, 0f, -0.07f), Vector3.zero, new Vector3(0.46f, 0.52f, 0.38f), darkMat);
                    AddPart(headGo.transform, "DuskEyeL", PrimitiveType.Sphere, new Vector3(0.14f, 0.06f, -0.25f), Vector3.zero, new Vector3(0.09f, 0.06f, 0.06f), eyeViolet);
                    AddPart(headGo.transform, "DuskEyeR", PrimitiveType.Sphere, new Vector3(0.34f, 0.06f, -0.25f), Vector3.zero, new Vector3(0.09f, 0.06f, 0.06f), eyeViolet);
                    AddPart(headGo.transform, "DuskHorn", PrimitiveType.Cube, new Vector3(0.34f, 0.38f, -0.09f), new Vector3(-10f, 0f, -22f), new Vector3(0.10f, 0.42f, 0.12f), darkMat);

                    AddPart(headGo.transform, "JanusHalo", PrimitiveType.Cylinder, new Vector3(0f, 0.56f, 0f), Vector3.zero, new Vector3(1.22f, 0.05f, 1.22f), goldMat);
                    break;

                case "anubis":
                    AddPart(headGo.transform, "JackalSkull", PrimitiveType.Cube, Vector3.zero, Vector3.zero, new Vector3(0.40f, 0.44f, 0.46f), darkMat);
                    AddPart(headGo.transform, "Snout", PrimitiveType.Cube, new Vector3(0f, -0.06f, 0.36f), Vector3.zero, new Vector3(0.22f, 0.20f, 0.42f), goldMat);
                    AddPart(headGo.transform, "EarL", PrimitiveType.Cube, new Vector3(-0.16f, 0.48f, -0.05f), new Vector3(0f, 0f, 12f), new Vector3(0.11f, 0.62f, 0.14f), goldMat);
                    AddPart(headGo.transform, "EarR", PrimitiveType.Cube, new Vector3(0.16f, 0.48f, -0.05f), new Vector3(0f, 0f, -12f), new Vector3(0.11f, 0.62f, 0.14f), goldMat);
                    break;

                case "raven":
                    AddPart(headGo.transform, "RavenHead", PrimitiveType.Sphere, Vector3.zero, Vector3.zero, new Vector3(0.46f, 0.44f, 0.50f), darkMat);
                    AddPart(headGo.transform, "Beak", PrimitiveType.Cube, new Vector3(0f, -0.04f, 0.36f), new Vector3(18f, 45f, 0f), new Vector3(0.18f, 0.16f, 0.36f), mainMat);
                    AddPart(headGo.transform, "Crest", PrimitiveType.Cube, new Vector3(0f, 0.30f, -0.10f), new Vector3(-25f, 0f, 0f), new Vector3(0.12f, 0.36f, 0.30f), mainMat);
                    break;

                case "ravana":
                    AddPart(headGo.transform, "CenterFace", PrimitiveType.Sphere, Vector3.zero, Vector3.zero, new Vector3(0.42f, 0.46f, 0.38f), mainMat);
                    for (int i = -2; i <= 2; i++)
                    {
                        if (i == 0) continue;
                        AddPart(headGo.transform, $"CrownHead_{i}", PrimitiveType.Sphere, new Vector3(i * 0.24f, 0.14f, -Mathf.Abs(i) * 0.08f), Vector3.zero, new Vector3(0.24f, 0.28f, 0.24f), goldMat);
                    }
                    AddPart(headGo.transform, "CrownRing", PrimitiveType.Cylinder, new Vector3(0f, 0.42f, 0f), Vector3.zero, new Vector3(1.15f, 0.06f, 0.45f), goldMat);
                    break;

                case "set":
                    AddPart(headGo.transform, "SetHead", PrimitiveType.Cube, Vector3.zero, Vector3.zero, new Vector3(0.40f, 0.44f, 0.42f), mainMat);
                    AddPart(headGo.transform, "Snout", PrimitiveType.Cube, new Vector3(0f, -0.08f, 0.34f), new Vector3(15f, 0f, 0f), new Vector3(0.16f, 0.14f, 0.40f), darkMat);
                    AddPart(headGo.transform, "HornL", PrimitiveType.Cube, new Vector3(-0.18f, 0.44f, -0.04f), new Vector3(-12f, 0f, 18f), new Vector3(0.10f, 0.56f, 0.12f), goldMat);
                    AddPart(headGo.transform, "HornR", PrimitiveType.Cube, new Vector3(0.18f, 0.44f, -0.04f), new Vector3(-12f, 0f, -18f), new Vector3(0.10f, 0.56f, 0.12f), goldMat);
                    break;

                case "horus":
                    AddPart(headGo.transform, "FalconHead", PrimitiveType.Sphere, Vector3.zero, Vector3.zero, new Vector3(0.46f, 0.46f, 0.48f), goldMat);
                    AddPart(headGo.transform, "FalconBeak", PrimitiveType.Cube, new Vector3(0f, -0.05f, 0.35f), new Vector3(24f, 45f, 0f), new Vector3(0.18f, 0.16f, 0.30f), mainMat);
                    AddPart(headGo.transform, "SunDisk", PrimitiveType.Cylinder, new Vector3(0f, 0.58f, 0f), new Vector3(90f, 0f, 0f), new Vector3(0.56f, 0.06f, 0.56f), goldMat);
                    break;

                default:
                    AddPart(headGo.transform, "DawnFace", PrimitiveType.Sphere, Vector3.zero, Vector3.zero, new Vector3(0.44f, 0.48f, 0.42f), mainMat);
                    AddPart(headGo.transform, "Halo", PrimitiveType.Cylinder, new Vector3(0f, 0.44f, 0f), Vector3.zero, new Vector3(0.9f, 0.05f, 0.9f), goldMat);
                    break;
            }
        }

        private static void AddPart(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 rot, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(rot);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private void LateUpdate()
        {
            if (NeckBone != null && TwinHeadRoot != null)
            {
                TwinHeadRoot.position = NeckBone.position + Vector3.up * 0.16f;
                TwinHeadRoot.rotation = transform.rotation;
            }
        }

        protected override void Update()
        {
            base.Update();
            if (!IsAlive) return;

            var hero = EterniusHeroController.Instance;
            if (hero == null || (EterniusGameLoop.Instance != null && EterniusGameLoop.Instance.State != RunState.Running))
                return;

            if (!_phase2Announced && IsPhase2)
            {
                _phase2Announced = true;
                EterniusAudio.Instance?.PlayBossRoar();
                EterniusAudio.Instance?.SetMusicIntensity(0.75f);
                EterniusHeroController.SpawnExpandingRing(transform.position + Vector3.up * 0.4f, 10f, _accent, 0.7f);
                BossEnteredPhase2?.Invoke(this);
            }

            // the bending serpent moves itself, so its body is held still on the floor
            bool bends = transform.childCount > 0 && transform.GetChild(0).GetComponent<EterniusSerpentMotion>() != null;
            if (bends) transform.GetChild(0).localPosition = new Vector3(0f, _baseBodyY, 0f);

            if (!bends && (_isSerpent || _hoverHeight > 0.05f) && transform.childCount > 0)
            {
                var body = transform.GetChild(0);
                float swayX = _isSerpent ? Mathf.Sin(Time.time * 2.4f) * 0.28f : 0f;
                float bobY = _hoverHeight > 0.05f
                    ? _hoverHeight + Mathf.Sin(Time.time * 2.6f) * 0.22f
                    : Mathf.Sin(Time.time * 3.1f) * 0.18f;
                body.localPosition = new Vector3(swayX, _baseBodyY + bobY, 0f);
            }

            _stateTimer -= Time.deltaTime;
            Vector3 toHero = hero.transform.position - transform.position;
            Vector3 flat = new Vector3(toHero.x, 0f, toHero.z);
            if (flat.sqrMagnitude > 0.05f && _state != BossState.Rest && !_signatureBusy)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat.normalized), Time.deltaTime * (bends ? 2f : 6f));

            switch (_state)
            {
                case BossState.Steer:
                    if (_agent != null && _agent.isOnNavMesh)
                    {
                        _agent.isStopped = false;
                        _agent.speed = _moveSpeed * SpeedMult;
                        _agent.SetDestination(hero.transform.position);
                        _anim?.SetMoving(_agent.velocity.magnitude / 4f, true);
                    }
                    else if (flat.magnitude > 4.4f)
                    {
                        Vector3 nextPos = transform.position + flat.normalized * (_moveSpeed * SpeedMult * Time.deltaTime);
                        if (Physics.Raycast(nextPos + Vector3.up * 12f, Vector3.down, out var groundHit, 30f, ~0, QueryTriggerInteraction.Ignore))
                            nextPos.y = groundHit.point.y;
                        transform.position = nextPos;
                        _anim?.SetMoving(0.85f, true);
                    }
                    else
                    {
                        _anim?.SetMoving(0f, true);
                    }
                    if (_stateTimer <= 0f)
                    {
                        _state = BossState.Telegraph;
                        _kit ??= EterniusBossKits.For(_kitId);
                        _move = _kit[_turnIndex % _kit.Length];
                        // in the styled caves the first ability is the bigger version made for that room
                        _inCave = _turnIndex % _kit.Length == 0 && TryGetV2SignatureName(out _);
                        _stateTimer = _move.Cast;
                        BeginCast(_move.Name, _stateTimer, null);
                        if (_turnIndex < _kit.Length) EterniusGameLoop.Instance?.ShowBanner($"{DisplayName.Split(',')[0]}: {_move.Name}", 2.2f);
                        if (_agent != null && _agent.isOnNavMesh) _agent.isStopped = true;
                        _anim?.PlayAction(_move.Clip, 0.7f);
                    }
                    break;

                case BossState.Telegraph:
                    if (_stateTimer <= 0f)
                    {
                        _state = BossState.Attack;
                        _stateTimer = 0.28f;
                        ExecuteMove(hero);
                    }
                    break;

                case BossState.Attack:
                    if (!_signatureBusy && _stateTimer <= 0f)
                    {
                        _state = BossState.Rest;
                        _stateTimer = IsPhase2 ? 1.1f : 1.6f;
                        _anim?.SetMoving(0f, true);
                    }
                    break;

                case BossState.Rest:
                    if (_stateTimer <= 0f)
                    {
                        _state = BossState.Steer;
                        _stateTimer = IsPhase2 ? 1.0f : 1.5f;
                        _turnIndex++;
                    }
                    break;
            }
        }

        // An interrupted boss staggers into its open, double-damage rest.
        protected override void OnInterrupted()
        {
            StopSignature();
            _state = BossState.Rest;
            _stateTimer = 2.6f;
            _anim?.SetMoving(0f, true);
        }

        private bool TryGetV2SignatureName(out string sigName)
        {
            if (_caveStyle == "scales" && SpecialId == "halves") { sigName = "The Scales Fall"; return true; }
            if (_caveStyle == "forge" && SpecialId == "hammer") { sigName = "The Hammer Comes Down"; return true; }
            if (_caveStyle == "archive" && SpecialId == "hang") { sigName = "Feathers Wait"; return true; }
            sigName = null;
            return false;
        }

        private void StopSignature()
        {
            if (_signatureRoutine != null)
            {
                StopCoroutine(_signatureRoutine);
                _signatureRoutine = null;
            }
            _signatureBusy = false;
            Hide(false);
            for (int i = _signatureTelegraphs.Count - 1; i >= 0; i--)
                if (_signatureTelegraphs[i] != null) Destroy(_signatureTelegraphs[i]);
            _signatureTelegraphs.Clear();
            if (_caveStyle == "scales") EterniusCaveLevel.Active?.TipScales(0, 0.5f);
        }

        private void ExecuteMove(EterniusHeroController hero)
        {
            GetComponentInChildren<EterniusSerpentMotion>()?.Strike();
            float dmgBase = 12f + (EterniusSessionConfig.ActiveLevelIndex * 0.8f);
            _signatureTelegraphs.RemoveAll(g => g == null);
            _signatureBusy = true;
            void Done() { _signatureBusy = false; _signatureRoutine = null; }
            if (_inCave)
            {
                _signatureRoutine = StartCoroutine(_caveStyle == "archive" ? EterniusBossAttacks.RunFeathersWait(this, dmgBase, _signatureTelegraphs, Done)
                    : _caveStyle == "scales" ? EterniusBossAttacks.RunScalesFall(this, dmgBase, _signatureTelegraphs, Done)
                    : EterniusBossAttacks.RunHammerComesDown(this, _agent, _anim, dmgBase, _signatureTelegraphs, Done));
                return;
            }
            _fight ??= new BossFight { Boss = this, Agent = _agent, Anim = _anim, Marks = _signatureTelegraphs, Home = _home };
            _fight.Damage = dmgBase;
            _signatureRoutine = StartCoroutine(RunMove(_move, Done));
        }

        private System.Collections.IEnumerator RunMove(EterniusBossKits.Move move, System.Action done)
        {
            yield return move.Run(_fight);
            done();
        }

        /// <summary>Out of sight, under the sand.</summary>
        public void Hide(bool hidden)
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = hidden;
        }

        protected override void OnDied()
        {
            base.OnDied();
            StopSignature();
            if (_agent != null) _agent.enabled = false;
            if (_fight != null) { var p = transform.position; p.y = _fight.Floor(p); transform.position = p; } // killed in mid-air, it falls
            _anim?.PlayDeath();
            EterniusVFX.SpawnDeathPuff(transform.position, _dark);
            EterniusVFX.SpawnNovaBurst(transform.position + Vector3.up * 1.2f, 7.5f, _accent);
            EterniusAudio.Instance?.SetMusicIntensity(0.45f);
            BossSlain?.Invoke(this);
            EterniusRewards.FromBoss(!EterniusSaveSystem.Current.clearedGateIds.Contains(BossId));
            EterniusSaveSystem.MarkGateCleared(BossId, EterniusSessionConfig.ActiveLevelIndex);
            EterniusGameLoop.Instance?.Win();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            StopSignature();
            foreach (var m in _runtimeMats) if (m != null) Destroy(m);
            _runtimeMats.Clear();
        }
    }
}
