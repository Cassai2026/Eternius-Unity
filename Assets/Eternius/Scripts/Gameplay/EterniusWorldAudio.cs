using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eternius.Gameplay
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class EterniusWorldAudio : MonoBehaviour
    {
        private static bool _hooked;
        private static EterniusWorldAudio _instance;

        private AudioClip[] _footsteps;
        private AudioClip[] _clashes;
        private AudioClip[] _creaks;
        private AudioClip[] _monsterAggro;
        private AudioClip _monsterDie;
        private AudioClip _wolfHowl;
        private AudioClip _spiderBite;
        private AudioClip _ogreGrunt;
        private AudioClip _shadeWail;
        private AudioClip _shadeDie;
        private AudioClip _metalClash;

        private Vector3 _lastHeroPos;
        private bool _hasHeroPos;
        private float _stepAccum;
        private float _lastClashTime = -10f;
        private float _lastAggroTime = -10f;
        private float _lastDeathTime = -10f;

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
            if (sceneName == "StartMenu" || _instance != null) return;
            var go = new GameObject("EterniusWorldAudio");
            _instance = go.AddComponent<EterniusWorldAudio>();
        }

        private void Awake()
        {
            _instance = this;
            _footsteps = LoadArray(new[]
            {
                "Audio/SFX/Footsteps/footstep00",
                "Audio/SFX/Footsteps/footstep01",
                "Audio/SFX/Footsteps/footstep02",
                "Audio/SFX/Footsteps/footstep03",
                "Audio/SFX/Footsteps/footstep04",
                "Audio/SFX/Footsteps/footstep05",
                "Audio/SFX/Footsteps/footstep06",
                "Audio/SFX/Footsteps/footstep07",
            });
            _clashes = LoadArray(new[]
            {
                "Audio/SFX/Combat/metal_clash",
                "Audio/SFX/Combat/sword_draw1",
                "Audio/SFX/Combat/sword_draw2",
            });
            _creaks = LoadArray(new[]
            {
                "Audio/SFX/Combat/chest_creak1",
                "Audio/SFX/Combat/chest_creak2",
            });
            _monsterAggro = LoadArray(new[]
            {
                "Audio/SFX/Monsters/monster_aggro1",
                "Audio/SFX/Monsters/monster_aggro2",
            });
            _metalClash = Resources.Load<AudioClip>("Audio/SFX/Combat/metal_clash");
            _monsterDie = Resources.Load<AudioClip>("Audio/SFX/Monsters/monster_die");
            _wolfHowl = Resources.Load<AudioClip>("Audio/SFX/Monsters/wolf_howl");
            _spiderBite = Resources.Load<AudioClip>("Audio/SFX/Monsters/spider_bite");
            _ogreGrunt = Resources.Load<AudioClip>("Audio/SFX/Monsters/ogre_grunt");
            _shadeWail = Resources.Load<AudioClip>("Audio/SFX/Monsters/shade_wail");
            _shadeDie = Resources.Load<AudioClip>("Audio/SFX/Monsters/shade_die");
        }

        private void OnEnable()
        {
            EterniusCombatTarget.AnyTargetDamaged += HandleTargetDamaged;
            EterniusGameLoop.PlayerDamaged += HandlePlayerDamaged;
        }

        private void OnDisable()
        {
            EterniusCombatTarget.AnyTargetDamaged -= HandleTargetDamaged;
            EterniusGameLoop.PlayerDamaged -= HandlePlayerDamaged;
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private void Update()
        {
            var hero = EterniusHeroController.Instance;
            if (hero == null || EterniusAudio.Instance == null) { _hasHeroPos = false; return; }
            if (EterniusGameLoop.Instance != null && (EterniusGameLoop.Instance.IsPaused || EterniusGameLoop.Instance.State != RunState.Running))
                return;

            Vector3 pos = hero.transform.position;
            if (!_hasHeroPos)
            {
                _lastHeroPos = pos;
                _hasHeroPos = true;
                return;
            }

            float dx = pos.x - _lastHeroPos.x;
            float dz = pos.z - _lastHeroPos.z;
            float dist = Mathf.Sqrt(dx * dx + dz * dz);
            _lastHeroPos = pos;

            var cc = hero.GetComponent<CharacterController>();
            bool grounded = cc == null || cc.isGrounded;
            if (!grounded || dist > 4f) return; // ignore teleports/blinks

            _stepAccum += dist;
            if (_stepAccum >= 2.05f)
            {
                _stepAccum = 0f;
                PlayRandom(_footsteps, 0.26f, true);
            }
        }

        private void HandleTargetDamaged(EterniusCombatTarget target, float raw, float finalDmg, bool isCrit, bool isWeakPoint)
        {
            if (!isCrit && !isWeakPoint) return;
            if (Time.time - _lastClashTime < 0.25f) return;
            _lastClashTime = Time.time;
            PlayRandom(_clashes, isWeakPoint ? 0.44f : 0.34f, true);
        }

        private void HandlePlayerDamaged(float dmg, bool wasShielded)
        {
            if (!wasShielded || _metalClash == null) return;
            if (Time.time - _lastClashTime < 0.20f) return;
            _lastClashTime = Time.time;
            EterniusAudio.Instance?.PlayExternalClip(_metalClash, 0.42f, true);
        }

        public static void PlayMonsterAggro(string kind)
        {
            if (_instance == null || EterniusAudio.Instance == null) return;
            if (Time.time - _instance._lastAggroTime < 2.2f) return;
            _instance._lastAggroTime = Time.time;

            string k = (kind ?? "").ToLowerInvariant();
            AudioClip clip = k switch
            {
                "wolf" => _instance._wolfHowl,
                "spider" => _instance._spiderBite,
                "brute" or "champion" or "golem" => _instance._ogreGrunt,
                "wraith" or "seer" => _instance._shadeWail,
                _ => null,
            };
            if (clip != null)
                EterniusAudio.Instance.PlayExternalClip(clip, 0.40f, true);
            else
                _instance.PlayRandom(_instance._monsterAggro, 0.36f, true);
        }

        public static void PlayMonsterDeath(string kind)
        {
            if (_instance == null || EterniusAudio.Instance == null) return;
            if (Time.time - _instance._lastDeathTime < 0.45f) return;
            _instance._lastDeathTime = Time.time;

            string k = (kind ?? "").ToLowerInvariant();
            AudioClip clip = (k == "wraith" || k == "seer") && _instance._shadeDie != null
                ? _instance._shadeDie
                : _instance._monsterDie;
            if (clip != null)
                EterniusAudio.Instance.PlayExternalClip(clip, 0.44f, true);
        }

        public static void PlayChestCreak()
        {
            if (_instance == null || EterniusAudio.Instance == null) return;
            _instance.PlayRandom(_instance._creaks, 0.52f, true);
        }

        private void PlayRandom(AudioClip[] clips, float vol, bool varyPitch)
        {
            if (clips == null || clips.Length == 0 || EterniusAudio.Instance == null) return;
            var clip = clips[Random.Range(0, clips.Length)];
            if (clip != null) EterniusAudio.Instance.PlayExternalClip(clip, vol, varyPitch);
        }

        private static AudioClip[] LoadArray(string[] paths)
        {
            var list = new List<AudioClip>(paths.Length);
            foreach (var p in paths)
            {
                var c = Resources.Load<AudioClip>(p);
                if (c != null) list.Add(c);
            }
            return list.ToArray();
        }
    }
}
