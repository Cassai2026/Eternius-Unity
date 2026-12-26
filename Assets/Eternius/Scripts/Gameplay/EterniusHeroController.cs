using System.Collections.Generic;
using Eternius.Core;
using Eternius.Data;
using Eternius.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Eternius.Gameplay
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    [RequireComponent(typeof(CharacterController))]
    public partial class EterniusHeroController : MonoBehaviour
    {
        public static EterniusHeroController Instance { get; private set; }

        public EterniusAssetCatalog catalog;
        public EterniusLevelLoader levelLoader;
        public EterniusGameLoop gameLoop;
        public EterniusAudio audioPlayer;
        public EterniusCameraRig cameraRig;

        public float BaseMoveSpeed = 6.4f;
        public float JumpSpeed = 7.4f;
        public float Gravity = -20f;
        public float DashSpeed = 16.5f;

        public HeroData ActiveHeroData { get; private set; }
        public Transform CameraPivot { get; private set; }
        public EterniusMixamoAnim AnimController { get; private set; }
        public EterniusHeroGearVisuals GearVisuals { get; private set; }

        public float PrimaryCd { get; private set; }
        public float StrikeCd { get; private set; }
        public float NovaCd { get; private set; }
        public float VolleyCd { get; private set; }
        public float ShieldCd { get; private set; }
        public float TransformCd { get; private set; }
        public float DashCd { get; private set; }
        public float InterruptCd { get; private set; }
        public float ShieldLeft { get; private set; }
        public float TransformLeft { get; private set; }
        public float HasteLeft { get; private set; }

        public float DamageMult
        {
            get
            {
                float chest = gameLoop != null ? gameLoop.ChestDamageBonus : 0f;
                float edge = gameLoop != null ? EterniusSaveSystem.GetGearStatCount("edge", gameLoop.ItemsDb) * 0.12f : 0f;
                float weap = GetEquippedWeaponMods()?.damageMult ?? 1f;
                float form = TransformLeft > 0f ? 1.55f : 1f;
                float level = gameLoop != null ? EterniusLevels.HeroDamage(gameLoop.Level) : 1f;
                return (1f + chest + edge) * weap * form * level * (_own?.damageMult ?? 1f);
            }
        }

        private CharacterController _cc;
        private GameObject _heroVisual;
        private HeroData _own; // who the player is; ActiveHeroData is who they look and fight like just now
        private float _checkPowers;
        private HashSet<string> _powers;
        private bool _hasMixamoAnim;
        private float _velY;
        private float _dashLeft;
        private float _invulnLeft;
        private Vector3 _dashDir;
        private GameObject _shieldDome;
        private GameObject _formAura;
        private Transform _orbitBlades;
        private float _orbitLeft;

        private void Awake()
        {
            Instance = this;
            _cc = GetComponent<CharacterController>();
            _cc.height = 1.85f;
            _cc.radius = 0.42f;
            _cc.center = new Vector3(0f, 0.925f, 0f);
            _cc.slopeLimit = 50f;
            _cc.stepOffset = 0.45f;
        }

        private void Start()
        {
            if (levelLoader == null) levelLoader = FindAnyObjectByType<EterniusLevelLoader>();
            if (gameLoop == null) gameLoop = EterniusGameLoop.Instance;
            if (audioPlayer == null) audioPlayer = EterniusAudio.Instance;
            if (cameraRig == null) cameraRig = FindAnyObjectByType<EterniusCameraRig>();

            ActiveHeroData = _own = gameLoop?.GetHeroData(EterniusSessionConfig.ActiveHeroId);
            SetPace();
            StartPlace();
        }

        private void SetPace()
        {
            if (ActiveHeroData != null)
            {
                BaseMoveSpeed = 6.4f * Mathf.Clamp(ActiveHeroData.speedMultiplier > 0.1f ? ActiveHeroData.speedMultiplier : 1f, 0.85f, 1.35f);
                JumpSpeed = 7.4f * Mathf.Clamp(ActiveHeroData.jumpMultiplier > 0.1f ? ActiveHeroData.jumpMultiplier : 1f, 0.9f, 1.35f);
            }
        }

        private void StartPlace()
        {
            var lvl = levelLoader?.LoadedLevel ?? levelLoader?.LoadJsonOnly();
            Vector3 startPos = lvl?.start != null ? EterniusCoords.ToUnityPos(lvl.start.posMeters) : new Vector3(33.78f, 0f, 38.51f);
            float startYaw = lvl?.start != null ? -lvl.start.yawDeg : -90f;

            _cc.enabled = false;
            if (levelLoader != null && levelLoader.LoadedLevel != null && levelLoader.LoadedLevel.journey != null) _cc.stepOffset = 0.75f; // as high as the route finder allows
            if (Physics.Raycast(startPos + Vector3.up * (lvl?.journey != null ? 3f : 15f), Vector3.down, out var hit, 40f, ~0, QueryTriggerInteraction.Ignore))
                startPos.y = hit.point.y + 0.05f;
            transform.position = startPos;
            transform.rotation = Quaternion.Euler(0f, startYaw, 0f);
            _cc.enabled = true;

            SpawnHeroModel();
            CreateAuraObjects();

            GearVisuals = gameObject.AddComponent<EterniusHeroGearVisuals>();
            GearVisuals.Init(_heroVisual);

            if (gameLoop != null) gameLoop.GearChanged += OnGearChanged;

            var pivotGo = new GameObject("CameraPivot");
            pivotGo.transform.SetParent(transform, false);
            pivotGo.transform.localPosition = new Vector3(0f, 1.55f, 0f);
            CameraPivot = pivotGo.transform;

            if (cameraRig != null)
                cameraRig.AttachTarget(CameraPivot, startYaw);

            var bw = FindAnyObjectByType<EterniusBiomeWeather>();
            if (bw != null) bw.SetFollowTarget(transform);

            // Subtle cool-warm hero rim light so metallic armor reads cleanly without blowing out
            var hlGo = new GameObject("HeroRimLight");
            hlGo.transform.SetParent(transform, false);
            hlGo.transform.localPosition = new Vector3(0f, 2.2f, -1.2f);
            var hl = hlGo.AddComponent<Light>();
            hl.type = LightType.Point;
            hl.color = new Color(0.88f, 0.80f, 0.72f);
            hl.intensity = 0.65f;
            hl.range = 4.5f;
            hl.shadows = LightShadows.None;
        }

        private void OnGearChanged()
        {
            GearVisuals?.RefreshVisuals();
        }

        private void OnDestroy()
        {
            if (gameLoop != null) gameLoop.GearChanged -= OnGearChanged;
            if (Instance == this) Instance = null;
        }

        private WeaponModifiers GetEquippedWeaponMods()
        {
            return gameLoop != null ? EterniusSaveSystem.GetEquippedWeapon(gameLoop.ItemsDb)?.modifiers : null;
        }

        /// <summary>This hero hovers rather than walks.</summary>
        public bool Floats { get; private set; }
        private bool _down; // beaten, and has gone down

        // Changes body, attack and abilities on the spot; health, mana and place stay as they are.
        private void Become(HeroData who)
        {
            if (who == null || who == ActiveHeroData) return;
            ActiveHeroData = who;
            SetPace();
            foreach (var cloud in GetComponents<EterniusFloat>()) Destroy(cloud);
            foreach (var name in new[] { "VoidSmoke", "VoidStars" })
            {
                var smoke = transform.Find(name);
                if (smoke != null) Destroy(smoke.gameObject);
            }
            Floats = false;
            if (_heroVisual != null)
            {
                _heroVisual.SetActive(false);
                _heroVisual.transform.SetParent(null); // gone at the end of the frame; nothing may find it before then
                Destroy(_heroVisual);
            }
            SpawnHeroModel();
            GearVisuals?.Init(_heroVisual);
            EterniusVFX.SpawnTransformPillar(transform.position, EterniusCoords.ParseHex(who.colors?.colour, new Color(1f, 0.86f, 0.35f)));
        }

        // Says so when a god has just been earned, by whatever road.
        private void WatchPowers()
        {
            _checkPowers -= Time.deltaTime;
            if (_checkPowers > 0f || gameLoop?.HeroesDb?.heroes == null) return;
            _checkPowers = 1f;
            var now = new HashSet<string>();
            foreach (var h in gameLoop.HeroesDb.heroes)
                if (!h.isClass && EterniusClasses.Earned(h.id, gameLoop.HeroesDb))
                {
                    now.Add(h.id);
                    if (_powers == null || _powers.Contains(h.id)) continue;
                    gameLoop.ShowBanner($"{h.displayName} has joined your powers", 3.5f);
                    if (string.IsNullOrEmpty(EterniusSaveSystem.Current.chosenPower))
                    {
                        EterniusSaveSystem.Current.chosenPower = h.id;
                        EterniusSaveSystem.Save();
                    }
                }
            _powers = now;
        }

        private void SpawnHeroModel()
        {
            string preferred = !string.IsNullOrEmpty(ActiveHeroData?.skinnedModelPath)
                ? ActiveHeroData.skinnedModelPath
                : ActiveHeroData?.proceduralModelPath;
            bool own = catalog != null && catalog.GetPrefab(EterniusBodies.HeroModel(ActiveHeroData?.id)) != null;
            if (own) preferred = EterniusBodies.HeroModel(ActiveHeroData.id);
            bool dragon = !own && EterniusBodies.IsDamaged(ActiveHeroData?.id) && catalog != null && catalog.GetPrefab(EterniusBodies.Dragon) != null;
            if (dragon) preferred = EterniusBodies.Dragon;

            GameObject prefab = catalog != null && !string.IsNullOrEmpty(preferred) ? catalog.GetPrefab(preferred) : null;
            if (prefab == null && catalog != null) prefab = catalog.GetPrefab("Models/Characters/maria.glb");

            if (prefab != null)
            {
                _heroVisual = Instantiate(prefab, transform);
                _heroVisual.name = $"HeroModel_{ActiveHeroData?.id ?? "lilieth"}";
                _heroVisual.transform.localPosition = Vector3.zero;
                // the home-made models were built facing backwards
                _heroVisual.transform.localRotation = preferred != null && preferred.Contains("Heroes_Procedural") && catalog.GetPrefab(preferred) != null ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
                bool odin = preferred == "Models/Characters/odin.glb";
                if ((odin || preferred == "Models/Characters/lilieth.glb") && catalog.GetPrefab(preferred) != null)
                {
                    _heroVisual.transform.localScale = Vector3.one * (odin ? 2.15f : 1.85f); // the files are about a metre tall
                    Floats = true;
                    if (odin) // his dark blue is lost in a warm level without a little light of its own
                        foreach (var r in _heroVisual.GetComponentsInChildren<Renderer>())
                        {
                            var m = r.material;
                            if (!m.HasProperty("baseColorTexture")) continue;
                            m.EnableKeyword("_EMISSIVE");
                            m.SetTexture("emissiveTexture", m.GetTexture("baseColorTexture"));
                            m.SetColor("emissiveFactor", new Color(0.3f, 0.45f, 0.8f));
                        }
                }
                if (dragon) EterniusBodies.DressDragon(_heroVisual, ActiveHeroData.id, 2.1f, 2.1f);
                if (own) _heroVisual.transform.localScale = Vector3.one * 2.05f; // the files are a metre tall
            }
            else
            {
                _heroVisual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                _heroVisual.name = "HeroModel_Fallback";
                _heroVisual.transform.SetParent(transform, false);
                _heroVisual.transform.localPosition = new Vector3(0f, 0.9f, 0f);
                var c = _heroVisual.GetComponent<Collider>();
                if (c != null) Destroy(c);
            }

            EterniusClasses.Dress(_heroVisual, ActiveHeroData);
            if (AnimController == null) AnimController = gameObject.AddComponent<EterniusMixamoAnim>();
            AnimController.Init(_heroVisual);
            _hasMixamoAnim = AnimController.RawAnimation != null;
            if (ActiveHeroData != null && ActiveHeroData.isClass && own) _heroVisual.AddComponent<EterniusRunLegs>().Init(AnimController);
            if (Floats)
            {
                // They walk like everyone else now. EterniusFloat is left switched off: only its cloud stays.
                // To make them hover again: keep it enabled and set AnimController.Floating.
                var cloud = ActiveHeroData?.id == "horus"
                    ? EterniusFloat.Attach(transform, _heroVisual, "Right", new Color(0.05f, 0.14f, 0.42f, 0.75f), new Color(0.6f, 1.3f, 2.4f, 1f))
                    : EterniusFloat.Attach(transform, _heroVisual);
                cloud.enabled = false;
            }
        }

        private void CreateAuraObjects()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            _shieldDome = EterniusShieldFx.Create(transform, EterniusCoords.ParseHex(ActiveHeroData?.colors?.colour, new Color(0.45f, 0.85f, 1f)));
            _shieldDome.SetActive(false);

            _formAura = new GameObject("LightFormAura");
            _formAura.transform.SetParent(transform, false);
            Color formCol = EterniusCoords.ParseHex(ActiveHeroData?.colors?.colour, new Color(1f, 0.86f, 0.35f));
            var goldMat = new Material(shader) { color = formCol };
            if (goldMat.HasProperty("_EmissionColor")) { goldMat.EnableKeyword("_EMISSION"); goldMat.SetColor("_EmissionColor", formCol * 2.2f); }

            var halo = new GameObject("Halo").AddComponent<LineRenderer>(); // a thin ring, not a disc
            halo.transform.SetParent(_formAura.transform, false);
            halo.useWorldSpace = false; halo.loop = true; halo.widthMultiplier = 0.05f; halo.positionCount = 32;
            for (int n = 0; n < 32; n++)
            {
                float ang = n * Mathf.PI * 2f / 32f;
                halo.SetPosition(n, new Vector3(Mathf.Cos(ang) * 0.3f, 2.2f, Mathf.Sin(ang) * 0.3f));
            }
            halo.sharedMaterial = goldMat;

            // glowing feathers: unlit, so they read as light rather than as slabs of metal
            var featherMat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? shader);
            featherMat.SetColor("_BaseColor", Color.Lerp(formCol, new Color(1f, 0.78f, 0.4f), 0.35f) * 0.8f);
            if (_own == null || !_own.isClass) EterniusWings.Attach(_formAura.transform, featherMat); // no wings on the classes
            _formAura.SetActive(false);

            var orbitGo = new GameObject("OrbitBlades");
            orbitGo.transform.SetParent(transform, false);
            orbitGo.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            for (int i = 0; i < 3; i++)
            {
                float a = i * 120f * Mathf.Deg2Rad;
                var blade = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(blade.GetComponent<Collider>());
                blade.transform.SetParent(orbitGo.transform, false);
                blade.transform.localPosition = new Vector3(Mathf.Cos(a) * 2.6f, 0f, Mathf.Sin(a) * 2.6f);
                blade.transform.localScale = Vector3.one * 0.45f;
                blade.GetComponent<Renderer>().sharedMaterial = goldMat;
            }
            _orbitBlades = orbitGo.transform;
            _orbitBlades.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (gameLoop != null && gameLoop.IsPaused) return;

            PrimaryCd = Mathf.Max(0f, PrimaryCd - Time.deltaTime);
            StrikeCd = Mathf.Max(0f, StrikeCd - Time.deltaTime);
            NovaCd = Mathf.Max(0f, NovaCd - Time.deltaTime);
            VolleyCd = Mathf.Max(0f, VolleyCd - Time.deltaTime);
            ShieldCd = Mathf.Max(0f, ShieldCd - Time.deltaTime);
            TransformCd = Mathf.Max(0f, TransformCd - Time.deltaTime);
            DashCd = Mathf.Max(0f, DashCd - Time.deltaTime);
            InterruptCd = Mathf.Max(0f, InterruptCd - Time.deltaTime);
            UpdateExtraAbilities();
            ShieldLeft = Mathf.Max(0f, ShieldLeft - Time.deltaTime);
            TransformLeft = Mathf.Max(0f, TransformLeft - Time.deltaTime);
            if (ActiveHeroData != _own && (TransformLeft <= 0f || (gameLoop != null && gameLoop.State != RunState.Running))) Become(_own);
            WatchPowers();
            HasteLeft = Mathf.Max(0f, HasteLeft - Time.deltaTime);
            _invulnLeft = Mathf.Max(0f, _invulnLeft - Time.deltaTime);

            if (_shieldDome != null) _shieldDome.SetActive(ShieldLeft > 0f);
            if (_formAura != null) _formAura.SetActive(TransformLeft > 0f);

            if (_orbitLeft > 0f && _orbitBlades != null)
            {
                _orbitLeft -= Time.deltaTime;
                _orbitBlades.gameObject.SetActive(true);
                _orbitBlades.Rotate(Vector3.up, 240f * Time.deltaTime);
                if (Time.frameCount % 6 == 0)
                {
                    foreach (var t in EterniusCombatTarget.ActiveTargets.ToArray())
                        if (t != null && t.IsAlive && Vector3.Distance(transform.position, t.transform.position) <= 3.3f)
                            t.TakeDamage(8f * DamageMult);
                }
            }
            else if (_orbitBlades != null && _orbitBlades.gameObject.activeSelf)
            {
                _orbitBlades.gameObject.SetActive(false);
            }

            if (EterniusKeys.PanelOpen) return; // the key screen is open

            var kb = Keyboard.current;
            var mouse = Mouse.current;

            if (gameLoop != null && gameLoop.State != RunState.Running)
            {
                // no steering any more, but still fall: nobody hangs in the air when it is over
                _velY = _cc.isGrounded && _velY < 0f ? -1.5f : _velY + Gravity * Time.deltaTime;
                if (_cc.enabled) _cc.Move(Vector3.up * _velY * Time.deltaTime);
                AnimController?.SetMoving(0f, _cc.isGrounded);
                if (gameLoop.State == RunState.Lost && !_down && _cc.isGrounded) { _down = true; AnimController?.PlayDeath(); }
                if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                    gameLoop.RestartRun();
                return;
            }

            Vector2 moveInput = Vector2.zero;
            if (kb != null)
            {
                if (EterniusKeys.Held(EterniusKeys.Act.Forward) || kb.upArrowKey.isPressed) moveInput.y += 1f;
                if (EterniusKeys.Held(EterniusKeys.Act.Back) || kb.downArrowKey.isPressed) moveInput.y -= 1f;
                if (EterniusKeys.Held(EterniusKeys.Act.Right) || kb.rightArrowKey.isPressed) moveInput.x += 1f;
                if (EterniusKeys.Held(EterniusKeys.Act.Left) || kb.leftArrowKey.isPressed) moveInput.x -= 1f;
            }
            // holding both mouse buttons runs forwards, the way the camera faces (not when the press is on a menu)
            var ui = UnityEngine.EventSystems.EventSystem.current;
            bool held = mouse != null && mouse.leftButton.isPressed && mouse.rightButton.isPressed;
            if (!held) _bothButtons = false;
            else if (ui == null || !ui.IsPointerOverGameObject()) _bothButtons = true;
            if (_bothButtons) moveInput.y = 1f;
            if (moveInput.sqrMagnitude > 1f) moveInput.Normalize();

            Transform camT = Camera.main != null ? Camera.main.transform : null;
            Vector3 fwd = camT != null ? Vector3.ProjectOnPlane(camT.forward, Vector3.up).normalized : Vector3.forward;
            Vector3 right = camT != null ? Vector3.ProjectOnPlane(camT.right, Vector3.up).normalized : Vector3.right;
            Vector3 moveDir = fwd * moveInput.y + right * moveInput.x;

            ReadClickToMove(mouse);
            if (moveDir.sqrMagnitude > 0.01f) _path.Clear(); // keys take over from a click
            else moveDir = PathDirection();

            if (EterniusKeys.Pressed(EterniusKeys.Act.Dash) && DashCd <= 0f)
            {
                DashCd = 0.68f;
                _dashLeft = 0.22f;
                _invulnLeft = 0.35f;
                _dashDir = moveDir.sqrMagnitude > 0.04f ? moveDir.normalized : transform.forward;
                audioPlayer?.PlayDash();
            }

            float feetBonus = 1f + (gameLoop != null ? EterniusSaveSystem.GetGearStatCount("feet", gameLoop.ItemsDb) * 0.06f : 0f);
            float speed = BaseMoveSpeed * feetBonus * (TransformLeft > 0f ? 1.25f : 1f) * (HasteLeft > 0f ? 1.35f : 1f);
            Vector3 horiz;
            if (_dashLeft > 0f)
            {
                _dashLeft -= Time.deltaTime;
                horiz = _dashDir * DashSpeed;
            }
            else
            {
                horiz = moveDir * speed;
                // while fighting, keep facing the enemy and sidestep
                if (moveDir.sqrMagnitude > 0.04f && !(Locked != null && Time.time < _faceUntil))
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(moveDir.normalized), Time.deltaTime * 12f);
            }

            if (_cc.isGrounded && _velY < 0f) _velY = -1.5f;
            if (EterniusKeys.Pressed(EterniusKeys.Act.Jump) && _cc.isGrounded)
            {
                _velY = JumpSpeed;
                AnimController?.PlayAction("jump", 0.35f);
            }
            _velY += Gravity * Time.deltaTime;

            _cc.Move((horiz + Vector3.up * _velY) * Time.deltaTime);

            float speedNorm = horiz.magnitude / Mathf.Max(0.1f, BaseMoveSpeed);
            if (_hasMixamoAnim)
                AnimController?.SetMoving(_dashLeft > 0f ? 1f : speedNorm, _cc.isGrounded, transform.InverseTransformDirection(horiz));
            else if (_heroVisual != null)
                _heroVisual.transform.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(Time.time * (speedNorm > 0.1f ? 9f : 2f))) * (speedNorm > 0.1f ? 0.12f : 0.04f), 0f);

            if (EterniusKeys.Pressed(EterniusKeys.Act.Target)) CycleTarget();
            UpdateLock();

            if ((mouse != null && mouse.leftButton.isPressed && !_bothButtons) || EterniusKeys.Held(EterniusKeys.Act.Attack))
                CastPrimary();

            if (EterniusKeys.Pressed(EterniusKeys.Act.Ability1)) CastSlot(0);
            if (EterniusKeys.Pressed(EterniusKeys.Act.Ability2)) CastSlot(1);
            if (EterniusKeys.Pressed(EterniusKeys.Act.Ability3)) CastSlot(2);
            if (EterniusKeys.Pressed(EterniusKeys.Act.Form)) CastTransform();
            if (EterniusKeys.Pressed(EterniusKeys.Act.Interrupt)) CastInterrupt();
            if (EterniusKeys.Pressed(EterniusKeys.Act.Chain)) CastChain();
            if (EterniusKeys.Pressed(EterniusKeys.Act.Frost)) CastFrost();
            if (EterniusKeys.Pressed(EterniusKeys.Act.Meteor)) CastMeteor();
            if (EterniusKeys.Pressed(EterniusKeys.Act.Mend)) CastMend();
        }

        // ---- right-click to move (dragging the right button still turns the camera) ----
        private readonly System.Collections.Generic.List<Vector3> _path = new System.Collections.Generic.List<Vector3>();
        private float _rmbDownAt, _rmbDrag;
        private bool _bothButtons;

        private void ReadClickToMove(Mouse mouse)
        {
            if (mouse == null) return;
            var events = UnityEngine.EventSystems.EventSystem.current;
            if (events != null && events.IsPointerOverGameObject()) return;
            if (mouse.rightButton.wasPressedThisFrame) { _rmbDownAt = Time.unscaledTime; _rmbDrag = 0f; }
            if (mouse.rightButton.isPressed) _rmbDrag += mouse.delta.ReadValue().magnitude;
            if (_bothButtons) _rmbDrag = 999f; // letting go after running is not a click-to-move
            if (mouse.rightButton.wasReleasedThisFrame && Time.unscaledTime - _rmbDownAt < 0.35f && _rmbDrag < 12f)
            {
                var target = TargetAt(mouse.position.ReadValue());
                if (target == null || !CastStrike(target)) MoveToScreenPoint(mouse.position.ReadValue());
            }
        }

        private static EterniusCombatTarget TargetAt(Vector2 screen)
        {
            var cam = Camera.main;
            if (cam == null) return null;
            EterniusCombatTarget best = null;
            float bestPixels = 70f * Screen.height / 1080f;
            foreach (var t in EterniusCombatTarget.ActiveTargets)
            {
                if (t == null || !t.IsAlive) continue;
                Vector3 at = cam.WorldToScreenPoint(t.TargetCenter);
                if (at.z <= 0f) continue;
                float pixels = Vector2.Distance(screen, at);
                if (pixels < bestPixels) { bestPixels = pixels; best = t; }
            }
            return best;
        }

        /// <summary>A bolt of light on one monster that also hurts those beside it.</summary>
        public bool CastStrike(EterniusCombatTarget target)
        {
            if (StrikeCd > 0f || target == null || !target.IsAlive) return false;
            Vector3 to = target.transform.position - transform.position;
            to.y = 0f;
            if (to.magnitude > 16f) return false; // too far: walk closer
            StrikeCd = 4f;
            Locked = target;
            _faceUntil = Time.time + 0.6f;
            _path.Clear();
            if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(to.normalized);
            Cast("cast_sky");
            Color col = new Color(1f, 0.85f, 0.4f);
            Vector3 at = target.transform.position;
            EterniusSpellFx.Lightning(at, col);
            var near = new System.Collections.Generic.List<EterniusCombatTarget>(EterniusCombatTarget.ActiveTargets);
            foreach (var t in near)
                if (t != null && t != target && t.IsAlive && Vector3.Distance(t.transform.position, at) < 3f)
                    t.TakeDamage(22f * DamageMult);
            target.TakeDamage(55f * DamageMult);
            return true;
        }

        public bool MoveToScreenPoint(Vector2 screen)
        {
            var cam = Camera.main;
            if (cam == null) return false;
            var hits = Physics.RaycastAll(cam.ScreenPointToRay(screen), 200f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (hit.collider.transform.IsChildOf(transform)) continue;
                MoveToWorldPoint(hit.point);
                return true;
            }
            return false;
        }

        public void StopMoving() => _path.Clear();

        public void MoveToWorldPoint(Vector3 point)
        {
            _path.Clear();
            var route = new UnityEngine.AI.NavMeshPath();
            if (UnityEngine.AI.NavMesh.SamplePosition(transform.position, out var from, 3f, UnityEngine.AI.NavMesh.AllAreas)
                && UnityEngine.AI.NavMesh.SamplePosition(point, out var to, 6f, UnityEngine.AI.NavMesh.AllAreas)
                && UnityEngine.AI.NavMesh.CalculatePath(from.position, to.position, UnityEngine.AI.NavMesh.AllAreas, route)
                && route.corners.Length > 0)
                _path.AddRange(route.corners);
            else
                _path.Add(point);
        }

        private Vector3 PathDirection()
        {
            while (_path.Count > 0)
            {
                Vector3 to = _path[0] - transform.position;
                to.y = 0f;
                if (to.magnitude > 0.35f) return to.normalized;
                _path.RemoveAt(0);
            }
            return Vector3.zero;
        }

        public void ReceiveEnemyHit(float dmg)
        {
            if (_invulnLeft > 0f) return;
            dmg *= 1f - (_own?.guard ?? 0f);
            if (gameLoop != null) gameLoop.DamagePlayer(dmg * EterniusLevels.MonsterHit(gameLoop.Level));
        }

        public string GetAbilityLabel(int slot)
        {
            if (ActiveHeroData?.abilities != null && slot >= 0 && slot < ActiveHeroData.abilities.Count)
                return ActiveHeroData.abilities[slot].name;
            return slot == 0 ? "Nova" : (slot == 1 ? "Volley" : "Shield");
        }

        // ---- target lock: Tab picks a monster and moves to the next; attacks always face it ----
        public EterniusCombatTarget Locked { get; private set; }
        private float _faceUntil;
        private LineRenderer _lockRing;

        public void CycleTarget()
        {
            var near = new System.Collections.Generic.List<EterniusCombatTarget>();
            foreach (var t in EterniusCombatTarget.ActiveTargets)
                if (t != null && t.IsAlive && Vector3.Distance(transform.position, t.transform.position) <= 26f) near.Add(t);
            near.Sort((a, b) => Vector3.Distance(transform.position, a.transform.position).CompareTo(Vector3.Distance(transform.position, b.transform.position)));
            Locked = near.Count == 0 ? null : near[(near.IndexOf(Locked) + 1) % near.Count];
            _faceUntil = Time.time + 0.6f;
        }

        private void UpdateLock()
        {
            if (Locked != null && (!Locked.IsAlive || Vector3.Distance(transform.position, Locked.transform.position) > 32f)) Locked = null;
            if (_lockRing == null)
            {
                _lockRing = new GameObject("LockRing").AddComponent<LineRenderer>();
                _lockRing.loop = true;
                _lockRing.widthMultiplier = 0.08f;
                _lockRing.positionCount = 40;
                var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                mat.SetColor("_BaseColor", new Color(1f, 0.25f, 0.15f) * 2f);
                _lockRing.sharedMaterial = mat;
            }
            _lockRing.enabled = Locked != null;
            if (Locked == null) return;
            float radius = Mathf.Max(0.6f, Locked.HitRadius * 1.2f);
            for (int i = 0; i < 40; i++)
            {
                float a = i * Mathf.PI * 2f / 40f + Time.time;
                _lockRing.SetPosition(i, Locked.transform.position + new Vector3(Mathf.Cos(a) * radius, 0.12f, Mathf.Sin(a) * radius));
            }
            if (Time.time < _faceUntil) FaceLocked();
        }

        private void FaceLocked()
        {
            if (Locked == null) return;
            Vector3 to = Locked.transform.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(to.normalized);
        }

        public void CastPrimary()
        {
            if (PrimaryCd > 0f) return;
            var weap = GetEquippedWeaponMods();
            float handsMult = 1f - (gameLoop != null ? Mathf.Min(0.4f, EterniusSaveSystem.GetGearStatCount("hands", gameLoop.ItemsDb) * 0.10f) : 0f);
            float baseRate = ActiveHeroData?.attack != null && ActiveHeroData.attack.rate > 0.05f ? ActiveHeroData.attack.rate : 0.30f;
            baseRate *= ActiveHeroData?.rateMult ?? 1f;
            string fights = ActiveHeroData?.attackKind;
            PrimaryCd = Mathf.Max(0.12f, baseRate * (weap?.rateMult ?? 1f) * handsMult);

            float baseDmg = ActiveHeroData?.attack != null && ActiveHeroData.attack.damage > 1f ? ActiveHeroData.attack.damage : 18f;
            int count = (ActiveHeroData?.attack != null ? Mathf.Max(1, ActiveHeroData.attack.count) : 1) + (weap?.extraShots ?? 0);
            float size = 0.18f * (weap?.sizeMult ?? 1f);
            float range = 22f * (weap?.rangeMult ?? 1f) * (ActiveHeroData?.rangeMult ?? 1f);
            bool pierce = (ActiveHeroData?.attack?.pierce ?? false) || (weap?.pierce ?? false);
            float blast = weap?.blastRadiusMeters ?? 0f;
            Color col = EterniusCoords.ParseHex(ActiveHeroData?.colors?.colour, new Color(1f, 0.85f, 0.32f));

            Vector3 origin = transform.position + Vector3.up * 1.25f + transform.forward * 0.6f;
            if (Locked == null || !Locked.IsAlive) Locked = FindBestTarget(range, -1f);
            var target = Locked;
            _faceUntil = Time.time + 0.6f;
            Vector3 baseDir = target != null ? (target.TargetCenter - origin).normalized : transform.forward;
            if (target != null)
            {
                Vector3 flat = Vector3.ProjectOnPlane(baseDir, Vector3.up);
                if (flat.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(flat.normalized);
            }

            if (fights == "melee")
            {
                Swing(target, baseDmg, col);
                return;
            }

            bool arrow = fights == "arrow";
            for (int i = 0; i < count; i++)
            {
                float a = count == 1 ? 0f : (i - (count - 1) * 0.5f) * 9f;
                Vector3 d = Quaternion.Euler(0f, a, 0f) * baseDir;
                var shot = EterniusProjectile.Spawn(origin, d, true, baseDmg * DamageMult, arrow ? 34f : 24f, range, size, col, target, blast, pierce, arrow);
                if (fights == "holy" && i == 0) shot.HealsOnHit = 3f;
            }

            var bowArm = arrow ? GetComponentInChildren<EterniusBowArm>() : null;
            if (bowArm != null)
            {
                bowArm.Loose(baseDir, PrimaryCd);
                audioPlayer?.PlayBolt();
                return;
            }

            // the light leaves the mace as it comes round
            var mace = GetComponentInChildren<EterniusBladeArm>();
            if (mace != null)
            {
                mace.Swing(PrimaryCd * 1.05f);
                audioPlayer?.PlayBolt();
                return;
            }

            _leftHand = !_leftHand;
            Cast(count >= 3 ? "cast_volley" : _leftHand ? "cast_bolt_left" : "cast_bolt_right", "slash", 0.28f);
            if (!arrow) EterniusVFX.SpawnSlashArc(origin, Quaternion.LookRotation(baseDir), col);
            audioPlayer?.PlayBolt();
        }

        // The sword: no bolt, but everything close in front is hit.
        private void Swing(EterniusCombatTarget target, float baseDmg, Color col)
        {
            const float reach = 3.4f;
            if (target != null)
            {
                Vector3 to = target.transform.position - transform.position;
                to.y = 0f;
                float gap = to.magnitude - target.HitRadius;
                if (gap > reach * 0.8f && gap < 8f)
                {
                    // a step in, but never off the edge of a platform
                    float step = Mathf.Min(2.5f, gap - reach * 0.6f);
                    Vector3 end = transform.position + to.normalized * step;
                    if (Physics.Raycast(end + Vector3.up, Vector3.down, 2.5f, ~0, QueryTriggerInteraction.Ignore)) _cc.Move(to.normalized * step);
                }
            }
            var blade = GetComponentInChildren<EterniusBladeArm>();
            if (blade != null) blade.Swing(PrimaryCd * 1.05f);
            else AnimController?.PlayAction("slash", 0.4f);
            Vector3 chest = transform.position + Vector3.up * 1.15f;
            EterniusVFX.SpawnSlashArc(chest + transform.forward * 1.2f, Quaternion.LookRotation(transform.forward), col);
            var all = EterniusCombatTarget.ActiveTargets;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                var t = all[i];
                if (t == null || !t.IsAlive) continue;
                Vector3 to = t.transform.position - transform.position;
                if (Mathf.Abs(to.y) > 3f) continue;
                to.y = 0f;
                if (to.magnitude > reach + t.HitRadius) continue;
                if (to.magnitude > 1f && Vector3.Angle(transform.forward, to) > 70f) continue;
                t.TakeDamage(baseDmg * 1.5f * DamageMult);
                EterniusVFX.SpawnHitBurst(t.TargetCenter, col);
            }
            audioPlayer?.PlayDash();
        }

        private bool _leftHand;

        // The casting clip for what is being cast, or the old swing on a model without them.
        // A swordfighter strikes instead of waving a hand, except to raise a guard or shout.
        private void Cast(string clip, string otherwise = "cast", float lockFor = 0.4f)
        {
            var blade = ActiveHeroData?.attackKind == "melee" && clip != "cast_guard" && clip != "cast_power" ? GetComponentInChildren<EterniusBladeArm>() : null;
            if (blade != null) { blade.Swing(0.6f, true); return; }
            if (AnimController != null && !AnimController.PlayCast(clip, 0.08f)) AnimController.PlayAction(otherwise, lockFor);
        }

        private static string CastClip(string kind) => kind switch
        {
            "shield" or "blink" => "cast_guard",
            "vortex" or "wall" or "summon" or "heal" => "cast_lift",
            "zone" or "turret" or "leap" => "cast_ground",
            "volley" or "chain" => "cast_volley",
            "beam" or "drain" => "cast_beam",
            "meteor" or "storm" => "cast_sky",
            "haste" => "cast_power",
            _ => "cast_burst", // nova, orbit, freeze
        };

        public void CastNova() => CastSlot(0);
        public void CastVolley() => CastSlot(1);
        public void CastShield() => CastSlot(2);

        /// <summary>G: cuts off the nearest cast within reach. The cooldown is only spent if it lands.</summary>
        public void CastInterrupt()
        {
            if (InterruptCd > 0f) return;
            EterniusCombatTarget best = null;
            float bestDistance = 16f;
            foreach (var t in EterniusCombatTarget.ActiveTargets)
            {
                if (t == null || !t.IsAlive || !t.IsCasting) continue;
                float d = Vector3.Distance(transform.position, t.transform.position);
                if (d < bestDistance) { best = t; bestDistance = d; }
            }
            if (best == null || !best.Interrupt()) return;

            InterruptCd = 10f;
            var to = best.transform.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.1f) transform.rotation = Quaternion.LookRotation(to.normalized);
            _faceUntil = Time.time + 0.6f;
            Cast("cast_bolt_right", "cast", 0.3f);
            best.TakeDamage(12f * DamageMult);
            EterniusSpellFx.Explosion(best.TargetCenter, 1.6f, new Color(1f, 0.85f, 0.3f));
            audioPlayer?.PlayBolt();
        }

        private void ControlInRadius(float radius, float stun, float slow, float push)
        {
            var targets = EterniusCombatTarget.ActiveTargets;
            for (int i = targets.Count - 1; i >= 0; i--)
            {
                var t = targets[i];
                if (t == null || !t.IsAlive || Vector3.Distance(transform.position, t.transform.position) > radius) continue;
                if (push != 0f) t.Knockback(transform.position, push);
                if (stun > 0f) t.Stun(stun);
                if (slow > 0f) t.Slow(slow);
            }
        }

        public void CastSlot(int slot)
        {
            if (gameLoop == null) return;
            float cd = slot == 0 ? NovaCd : (slot == 1 ? VolleyCd : ShieldCd);
            if (cd > 0f) return;
            _faceUntil = Time.time + 0.6f;
            FaceLocked();

            var ab = ActiveHeroData?.abilities != null && slot < ActiveHeroData.abilities.Count ? ActiveHeroData.abilities[slot] : null;
            string kind = ab?.kind ?? (slot == 0 ? "nova" : (slot == 1 ? "volley" : "shield"));
            float manaCost = ab != null ? Mathf.Clamp(ab.manaCost, 10f, 45f) : (slot == 0 ? 20f : (slot == 1 ? 25f : 30f));
            float focusMult = 1f - Mathf.Min(0.4f, EterniusSaveSystem.GetGearStatCount("focus", gameLoop.ItemsDb) * 0.08f);
            float cooldown = Mathf.Max(1.8f, (ab != null && ab.cooldownSec > 0.5f ? ab.cooldownSec : (slot == 0 ? 4f : (slot == 1 ? 5.5f : 9f))) * focusMult);

            if (!gameLoop.SpendMana(manaCost)) return;

            if (slot == 0) NovaCd = cooldown;
            else if (slot == 1) VolleyCd = cooldown;
            else ShieldCd = cooldown;

            var bowArm = kind == "volley" && ActiveHeroData?.attackKind == "arrow" ? GetComponentInChildren<EterniusBowArm>() : null;
            if (bowArm != null) bowArm.Loose(transform.forward, 0.6f);
            else Cast(CastClip(kind));
            Color col = EterniusCoords.ParseHex(ActiveHeroData?.colors?.colour, new Color(1f, 0.82f, 0.28f));

            switch (kind)
            {
                case "shield":
                    ShieldLeft = 5.0f;
                    gameLoop.HealScaled(25f);
                    ControlInRadius(4.5f, 0f, 2f, 3f);
                    EterniusSpellFx.Motes(transform, new Color(0.45f, 0.85f, 1f));
                    audioPlayer?.PlayPickup();
                    break;
                case "heal":
                    gameLoop.HealScaled(45f);
                    EterniusSpellFx.Motes(transform, new Color(0.45f, 1f, 0.65f));
                    SpawnExpandingRing(transform.position + Vector3.up * 0.3f, 4.5f, new Color(0.45f, 1f, 0.65f), 0.4f);
                    audioPlayer?.PlayPickup();
                    break;
                case "haste":
                    HasteLeft = 6.0f;
                    gameLoop.HealScaled(15f);
                    audioPlayer?.PlayDash();
                    break;
                case "blink":
                    _cc.Move(transform.forward * 7.5f);
                    _invulnLeft = 0.5f;
                    SpawnExpandingRing(transform.position + Vector3.up * 0.3f, 4f, col, 0.35f);
                    audioPlayer?.PlayDash();
                    break;
                case "leap":
                    _velY = JumpSpeed * 1.25f;
                    _cc.Move(transform.forward * 5.5f);
                    DamageInRadius(6.5f, 40f * DamageMult);
                    ControlInRadius(6.5f, 1f, 0f, 4f);
                    SpawnExpandingRing(transform.position + Vector3.up * 0.3f, 6.5f, col, 0.42f);
                    audioPlayer?.PlayNova();
                    break;
                case "orbit":
                    _orbitLeft = 6.5f;
                    audioPlayer?.PlayPickup();
                    break;
                case "volley":
                case "chain":
                case "beam":
                    FireHomingVolley(kind == "beam" ? 3 : 5, kind == "beam" ? 28f : 17f, col);
                    ControlInRadius(14f, 0f, 2.5f, 0f);
                    audioPlayer?.PlayBolt();
                    break;
                case "drain":
                    float drained = DamageInRadius(7.5f, 34f * DamageMult);
                    ControlInRadius(7.5f, 0f, 4f, 0f);
                    gameLoop.HealScaled(Mathf.Min(35f, drained * 0.25f + 12f));
                    SpawnExpandingRing(transform.position + Vector3.up * 0.3f, 7.5f, new Color(0.75f, 0.32f, 1f), 0.4f);
                    audioPlayer?.PlayNova();
                    break;
                default: // nova, storm, zone, wall, vortex, meteor, turret, freeze, summon
                    DamageInRadius(7.2f, 44f * DamageMult);
                    if (kind == "freeze") ControlInRadius(7.2f, 3f, 5f, 0f);
                    else if (kind == "vortex") ControlInRadius(9f, 0.6f, 3f, -4f);
                    else if (kind == "wall") ControlInRadius(7.2f, 0.5f, 3f, 5f);
                    else ControlInRadius(7.2f, 1.5f, 0f, 1.5f);
                    EterniusVFX.SpawnNovaBurst(transform.position + Vector3.up * 0.35f, 7.2f, col);
                    for (int b = 0; b < 6; b++)
                        EterniusSpellFx.Explosion(transform.position + Quaternion.Euler(0f, b * 60f, 0f) * Vector3.forward * 4.8f + Vector3.up * 0.4f, 1.7f, col);
                    audioPlayer?.PlayNova();
                    break;
            }
        }

        private float DamageInRadius(float radius, float dmg)
        {
            float hitSum = 0f;
            var targets = EterniusCombatTarget.ActiveTargets;
            for (int i = targets.Count - 1; i >= 0; i--)
            {
                var t = targets[i];
                if (t != null && t.IsAlive && Vector3.Distance(transform.position, t.transform.position) <= radius)
                {
                    t.TakeDamage(dmg);
                    hitSum += dmg;
                }
            }
            return hitSum;
        }

        private void FireHomingVolley(int count, float dmgPerBolt, Color col)
        {
            Vector3 origin = transform.position + Vector3.up * 1.35f + transform.forward * 0.55f;
            var targets = new List<EterniusCombatTarget>();
            foreach (var t in EterniusCombatTarget.ActiveTargets)
                if (t != null && t.IsAlive && Vector3.Distance(transform.position, t.transform.position) <= 24f)
                    targets.Add(t);
            targets.Sort((a, b) => Vector3.Distance(transform.position, a.transform.position).CompareTo(Vector3.Distance(transform.position, b.transform.position)));

            for (int i = 0; i < count; i++)
            {
                float angle = (i - (count - 1) * 0.5f) * 14f;
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * transform.forward;
                var lockT = targets.Count > 0 ? targets[i % targets.Count] : null;
                bool arrow = ActiveHeroData?.attackKind == "arrow";
                EterniusProjectile.Spawn(origin, dir, true, dmgPerBolt * DamageMult, arrow ? 30f : 20f, 26f, 0.17f, col, lockT, 0f, false, arrow);
            }
        }

        public void CastTransform()
        {
            if (TransformCd > 0f) return;
            TransformCd = 25.0f;
            TransformLeft = 20.0f;
            gameLoop?.HealScaled(30f);
            var power = _own != null && _own.isClass ? EterniusClasses.Power(gameLoop?.HeroesDb) : null;
            if (power != null)
            {
                Become(power);
                gameLoop?.ShowBanner($"You are {power.displayName}! (+55% Damage, +25% Speed)", 2.8f);
            }
            else gameLoop?.ShowBanner(_own != null && _own.isClass ? "Awakened! Earn a god and choose it on the Heroes page to become it" : "Awakened Form! (+55% Damage, +25% Speed)", 2.8f);
            if (power == null) EterniusVFX.SpawnTransformPillar(transform.position, EterniusCoords.ParseHex(ActiveHeroData?.colors?.colour, new Color(1f, 0.86f, 0.35f)));
            Cast("cast_power", "cast", 0.45f);
            audioPlayer?.PlayGateOpen();
        }

        private EterniusCombatTarget FindBestTarget(float maxDist, float minDot)
        {
            EterniusCombatTarget best = null;
            float bestScore = float.MaxValue;
            foreach (var t in EterniusCombatTarget.ActiveTargets)
            {
                if (t == null || !t.IsAlive) continue;
                Vector3 to = t.TargetCenter - transform.position;
                float d = to.magnitude;
                if (d > maxDist || d < 0.01f) continue;
                float dot = Vector3.Dot(transform.forward, new Vector3(to.x, 0f, to.z).normalized);
                if (dot < minDot && d > 4.5f) continue;
                float score = d * (1.25f - dot * 0.4f);
                if (score < bestScore) { bestScore = score; best = t; }
            }
            return best;
        }

        public static void SpawnExpandingRing(Vector3 pos, float endRadius, Color col, float duration)
        {
            EterniusSpellFx.Shockwave(pos, endRadius, col, duration);
        }

        private static void MakeTransparent(Material mat, Color emission)
        {
            if (mat.HasProperty("_Surface"))
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = 3000;
            }
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
            }
        }
    }

    public class ExpandingRingFx : MonoBehaviour
    {
        public float EndRadius = 6f;
        public float Duration = 0.35f;
        public Material Mat;
        private float _t;

        private void Update()
        {
            _t += Time.deltaTime;
            float u = Mathf.Clamp01(_t / Mathf.Max(0.01f, Duration));
            float s = Mathf.Lerp(0.4f, EndRadius * 2f, u);
            transform.localScale = new Vector3(s, 0.06f * (1f - u * 0.7f), s);
            if (u >= 1f)
            {
                if (Mat != null) Destroy(Mat);
                Destroy(gameObject);
            }
        }
    }
}
