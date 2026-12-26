using System.Collections.Generic;
using UnityEngine;

namespace Eternius.Gameplay
{
    public class EterniusMixamoAnim : MonoBehaviour
    {
        private Animation _anim;
        private readonly Dictionary<string, string> _clipMap = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase);
        private float _actionLockUntil;
        private bool _dead;
        private string _currentLocomotion = "";
        private string _fallbackLoopClip;

        public Animation RawAnimation => _anim;

        /// <summary>Hovering heroes keep the standing pose while they travel.</summary>
        public bool Floating;

        // Models with no animations of their own are moved as a whole instead.
        private Transform _still;
        private Vector3 _stillPos;
        private Quaternion _stillRot;
        private EterniusCritterGait _critter; // solid models given a skeleton of their own
        private float _speed, _step, _swingStart = -10f, _diedAt;

        private EterniusBeastGait _beast; // four-legged monsters that came with only a walk

        private Vector3 _lastPos;
        private float _ground;

        // Casting: the arms and chest can cast on their own layer while the legs carry on.
        private Transform _spine;
        private string _upper, _fullCast;
        private bool _fading, _moving, _reverse, _odin, _short;

        // Legs turn over as fast as the ground is actually going by, so the feet do not slide.
        private bool? _fourLegs;

        private void MatchStride()
        {
            if (Time.deltaTime <= 0f) return;
            Vector3 moved = transform.position - _lastPos;
            _lastPos = transform.position;
            moved.y = 0f;
            if (moved.magnitude > 2f) return; // teleported
            _ground = Mathf.Lerp(_ground, moved.magnitude / Time.deltaTime, Time.deltaTime * 10f);
            if (_dead || _anim == null || string.IsNullOrEmpty(_currentLocomotion)) return;

            string clip = _currentLocomotion.ToLowerInvariant();
            // Tripo animals have only a walk: freeze it when they stand, or they march on the spot
            if (clip.EndsWith(":walk"))
            {
                _anim[_currentLocomotion].speed = _beast != null ? _beast.WalkRate(_ground) : _ground < 0.15f ? 0f : Mathf.Clamp(_ground / 1.6f, 0.7f, 2.4f);
                return;
            }
            bool hero = _anim["strafe_left"] != null; // the hero files were measured: their strides are shorter, and the run is let slide a little or they scurry
            float natural = clip.StartsWith("run") || clip.StartsWith("gallop") ? (hero ? (_odin ? 2.4f : 2.75f) : 4.6f)
                : clip.StartsWith("walk") ? (hero ? (_odin ? 0.52f : 0.6f) : 1.6f)
                : clip.StartsWith("strafe") ? (_odin ? 1.43f : 1.7f) : 0f; // metres a second at full size
            if (natural <= 0f) return;
            if (_fourLegs == null) _fourLegs = EterniusHeroGearVisuals.FindBonePublic(_anim.transform, "upF.L", "upF_L", "upF.L") != null;
            if (_fourLegs == true) natural = clip.StartsWith("run") ? 1.6f : 0.3f; // the animals' steps, measured
            if (hero && _short) natural *= 0.89f; // the dragon people have shorter legs
            float size = Mathf.Max(0.2f, _anim.transform.lossyScale.y);
            _anim[_currentLocomotion].speed = Mathf.Clamp(_ground / (natural * size), 0.7f, 2.4f) * (_reverse ? -1f : 1f);
        }

        // Lets the upper-body cast go gently instead of snapping back to the running arms.
        private void EaseOutCast()
        {
            if (_upper == null) return;
            if (!_anim.IsPlaying(_upper)) { _upper = null; return; }
            var st = _anim[_upper];
            if (!_fading && st.length - st.time < 0.12f) { _fading = true; _anim.Blend(_upper, 0f, 0.12f); }
        }

        private void PlayUpper(string name, float from)
        {
            _upper = name;
            _fading = false;
            _anim[name].time = from;
            _anim[name].speed = 1f;
            _anim.CrossFade(name, 0.08f);
        }

        private void StopUpper()
        {
            if (_upper != null) _anim.Stop(_upper);
            _upper = null;
        }

        /// <summary>Plays one of the hero casting clips; false when this model has none.</summary>
        public bool PlayCast(string clip, float from = 0f)
        {
            if (_dead || _anim == null || _anim[clip] == null) return false;
            string upper = clip + "_upper";
            if (_anim[upper] == null && _spine != null)
            {
                _anim.AddClip(_anim[clip].clip, upper);
                _anim[upper].layer = 1;
                _anim[upper].wrapMode = WrapMode.Once;
                _anim[upper].AddMixingTransform(_spine, true);
            }
            if (_moving && _anim[upper] != null)
            {
                _fullCast = null;
                _actionLockUntil = 0f;
                PlayUpper(upper, from);
                return true;
            }
            StopUpper();
            _fullCast = clip;
            _actionLockUntil = Time.time + Mathf.Max(0.2f, _anim[clip].length - from - 0.1f);
            _currentLocomotion = clip;
            _reverse = false;
            _anim[clip].time = from;
            _anim[clip].speed = 1f;
            _anim.CrossFade(clip, 0.08f);
            return true;
        }

        // ---- the jump: arms swing up and knees tuck, laid over whatever the clips are doing ----
        private static readonly string[] JumpBones = { "LeftArm", "LeftForeArm", "LeftHand", "RightArm", "RightForeArm", "RightHand", "LeftUpLeg", "LeftLeg", "LeftFoot", "RightUpLeg", "RightLeg", "RightFoot" };
        private Transform[] _limbs;
        private bool _airborne;
        private float _airFor, _jumping;

        private void PoseJump()
        {
            _airFor = _airborne ? _airFor + Time.deltaTime : 0f; // a step off a kerb is not a jump
            bool want = _airFor > 0.06f && !_dead && !Floating && _upper == null && _fullCast == null;
            _jumping = Mathf.MoveTowards(_jumping, want ? 1f : 0f, Time.deltaTime * (want ? 9f : 6f));
            if (_jumping <= 0f) return;
            if (_limbs == null)
            {
                _limbs = new Transform[JumpBones.Length];
                foreach (var t in _anim.GetComponentsInChildren<Transform>(true))
                    for (int i = 0; i < JumpBones.Length; i++)
                        if (_limbs[i] == null && t.name.EndsWith(JumpBones[i])) _limbs[i] = t;
            }

            Vector3 up = Vector3.up, forward = transform.forward;
            float w = Mathf.SmoothStep(0f, 1f, _jumping);
            for (int side = 0; side < 2; side++)
            {
                Vector3 out_ = transform.right * (side == 0 ? -1f : 1f);
                int arm = side * 3, leg = 6 + side * 3;
                Aim(arm, out_ * 0.6f + up * 0.8f + forward * 0.2f, w);
                Aim(arm + 1, out_ * 0.15f + up + forward * 0.3f, w);
                float tuck = side == 0 ? 0.9f : 0.35f; // one knee higher than the other
                Aim(leg, -up + forward * tuck, w);
                Aim(leg + 1, -up - forward * (tuck * 0.8f), w);
            }
        }

        // turns a bone so that it points at its child the given way
        private void Aim(int i, Vector3 way, float weight)
        {
            var bone = _limbs[i];
            var child = _limbs[i + 1];
            if (bone == null || child == null) return;
            var turn = Quaternion.FromToRotation(child.position - bone.position, way);
            bone.rotation = Quaternion.Slerp(Quaternion.identity, turn, weight) * bone.rotation;
        }

        private void LateUpdate()
        {
            MatchStride();
            if (_anim != null) { EaseOutCast(); PoseJump(); }
            if (_beast != null && !_dead) _beast.Pose(_ground, Time.deltaTime);
            if (_still == null) return;
            if (_dead)
            {
                if (GetComponentInParent<EterniusDeath>() != null) return; // monsters have their own death
                float fall = Mathf.Clamp01((Time.time - _diedAt) * 2.2f);
                _still.localRotation = Quaternion.Euler(0f, 0f, 85f * fall * fall) * _stillRot;
                return;
            }
            if (_still.GetComponent<EterniusSerpentMotion>() != null) return; // it bends itself: no hop, rock or tip
            if (_critter != null)
            {
                float bite = Mathf.Clamp01((Time.time - _swingStart) / 0.45f);
                bite = bite < 1f ? Mathf.Sin(bite * Mathf.PI) : 0f;
                _critter.Pose(_ground, bite, Time.deltaTime);
                _still.localPosition = _stillPos + new Vector3(0f, 0f, bite * 0.5f);
                return;
            }
            float walk = Mathf.Clamp01(_speed * 1.6f);
            _step += Time.deltaTime * Mathf.Lerp(2f, 7.5f, walk);
            float hop = Mathf.Abs(Mathf.Sin(_step)) * Mathf.Lerp(0.025f, 0.2f, walk);
            float rock = Mathf.Sin(_step) * Mathf.Lerp(1.5f, 9f, walk);
            float swing = Mathf.Clamp01((Time.time - _swingStart) / 0.45f);
            float lunge = swing < 1f ? Mathf.Sin(swing * Mathf.PI) : 0f;
            _still.localPosition = _stillPos + new Vector3(0f, hop, lunge * 0.55f);
            _still.localRotation = Quaternion.Euler(walk * 7f + lunge * 24f, 0f, rock) * _stillRot;
        }
        public string CurrentClip => _currentLocomotion;

        public void Init(GameObject modelRoot)
        {
            // the body can change in the middle of a level, so nothing of the last one may linger
            _still = null;
            _critter = null;
            _upper = _fullCast = null;
            _dead = false;
            _actionLockUntil = 0f;
            _currentLocomotion = "";
            _jumping = 0f;
            _beast = null;
            _anim = modelRoot != null ? modelRoot.GetComponentInChildren<Animation>(true) : GetComponentInChildren<Animation>(true);
            if (_anim == null)
            {
                if (modelRoot == null) return;
                _still = modelRoot.transform;
                _critter = EterniusCritterGait.Dress(modelRoot);
                _stillPos = _still.localPosition;
                _stillRot = _still.localRotation;
                _step = Random.value * 6f;
                return;
            }

            _spine = null;
            _limbs = null;
            _beast = null;
            foreach (var t in _anim.GetComponentsInChildren<Transform>(true))
                if (t.name.EndsWith("Spine")) { _spine = t; break; }
            _odin = modelRoot != null && modelRoot.name.EndsWith("horus");
            _short = modelRoot != null && (modelRoot.name.EndsWith("apep") || modelRoot.name.EndsWith("jormungandr") || modelRoot.name.EndsWith("vritra"));

            _clipMap.Clear();
            _fallbackLoopClip = null;
            _anim.playAutomatically = false;
            foreach (AnimationState st in _anim)
            {
                if (st == null || st.clip == null) continue;
                string n = st.name.ToLowerInvariant();
                _clipMap[st.name] = st.name;

                if (n == "death" || n == "die" || n.StartsWith("death_"))
                    st.wrapMode = WrapMode.ClampForever;
                else if (n == "slash" || n.StartsWith("cast") || n == "jump" || n.Contains("attack") || n.Contains("spellcast"))
                    st.wrapMode = WrapMode.Once;
                else
                {
                    st.wrapMode = WrapMode.Loop;
                    if (_fallbackLoopClip == null) _fallbackLoopClip = st.name;
                }

                if (n == "run") st.speed = 1.15f;
                else if (n == "walk") st.speed = 1.08f;
            }

            if (_clipMap.Count == 1 && _fallbackLoopClip != null && _fallbackLoopClip.EndsWith("quadruped:walk"))
            {
                _beast = EterniusBeastGait.For(_anim.gameObject, transform, GetComponent<EterniusEnemy>()?.ArchetypeId == "wolf");
                _lastPos = transform.position;
                if (_beast != null) _anim.cullingType = AnimationCullingType.AlwaysAnimate; // the bones must be fresh each frame
            }

            string idle = ResolveClip("idle", "Idle", "flying", "walk", "run") ?? _fallbackLoopClip;
            if (!string.IsNullOrEmpty(idle))
            {
                _currentLocomotion = idle;
                _anim.Play(idle);
            }
        }

        private string ResolveClip(params string[] candidates)
        {
            if (_anim == null) return null;
            foreach (var c in candidates)
            {
                if (string.IsNullOrEmpty(c)) continue;
                if (_anim[c] != null) return c;
                if (_clipMap.TryGetValue(c, out string real) && _anim[real] != null)
                    return real;
            }
            return null;
        }

        /// <param name="heading">Which way the body is travelling, as seen by the one travelling.</param>
        public void SetMoving(float speedNorm, bool grounded, Vector3 heading = default)
        {
            _speed = speedNorm;
            _airborne = !grounded;
            if (_dead || _anim == null) return;
            _moving = grounded && speedNorm > 0.08f;
            // setting off in the middle of a standing cast: the arms finish it, the legs go
            if (_moving && _fullCast != null && Time.time < _actionLockUntil)
            {
                string upper = _fullCast + "_upper";
                float at = _anim[_fullCast].time;
                if (_anim[upper] == null && _spine != null) PlayCast(_fullCast, at);
                if (_anim[upper] != null)
                {
                    _actionLockUntil = 0f;
                    _fullCast = null;
                    PlayUpper(upper, at);
                }
            }
            if (Time.time < _actionLockUntil) return;
            _fullCast = null;
            _reverse = false;

            string target;
            if (Floating)
                target = ResolveClip("idle") ?? _fallbackLoopClip;
            else if (!grounded)
                target = ResolveClip("jump", "Jump_Idle", "Jump_Start", "flying") ?? ResolveClip("idle", "Idle") ?? _fallbackLoopClip;
            else if (speedNorm > 0.55f)
                target = ResolveClip("run", "Running_A", "Gallop", "walk", "Walking_A", "flying") ?? _fallbackLoopClip;
            else if (speedNorm > 0.08f)
                target = ResolveClip("walk", "Walking_A", "Walk", "run", "Running_A", "flying") ?? _fallbackLoopClip;
            else
                target = ResolveClip("idle", "Idle", "flying") ?? _fallbackLoopClip;

            // facing an enemy while going sideways or backwards
            if (_moving && !Floating && heading.sqrMagnitude > 0.01f && heading.normalized.z < 0.5f && _anim["strafe_left"] != null)
            {
                Vector3 way = heading.normalized;
                if (Mathf.Abs(way.x) > Mathf.Abs(way.z) * 0.8f) target = way.x < 0f ? "strafe_left" : "strafe_right";
                else if (way.z < 0f) _reverse = true;
            }

            if (string.IsNullOrEmpty(target)) return;
            if (_currentLocomotion != target || !_anim.IsPlaying(target))
            {
                _currentLocomotion = target;
                _anim.CrossFade(target, 0.16f);
            }
        }

        public void PlayAction(string clipName, float lockDuration = 0.45f)
        {
            if (!_dead && _still != null) { _swingStart = Time.time; return; }
            if (!_dead && _beast != null) { _beast.Bite(); return; }
            if (_dead || _anim == null || string.IsNullOrEmpty(clipName)) return;
            if (Floating && clipName == "slash") clipName = "cast"; // the sword swing doubles her over; she casts instead
            string resolved = clipName switch
            {
                "slash" => ResolveClip("slash", "attack", "Attack", "1H_Melee_Attack_Slice_Diagonal", "1H_Melee_Attack_Chop"),
                "cast" => ResolveClip("cast", "cast_a_spell", "attack", "Spellcast_Shoot", "slash"),
                "jump" => ResolveClip("jump", "Jump_Start", "Jump_Idle"),
                _ => ResolveClip(clipName),
            };
            if (string.IsNullOrEmpty(resolved)) return;

            StopUpper();
            _fullCast = null;
            _actionLockUntil = Time.time + lockDuration;
            _currentLocomotion = resolved;
            _anim[resolved].time = 0f;
            _anim[resolved].speed = clipName == "slash" ? 1.85f : (clipName == "cast" ? 1.65f : 1.0f);
            // these two clips are seconds long: start where the arm actually strikes
            if (resolved == "cast_a_spell") _anim[resolved].time = 2.1f;
            // some swings run for seconds; squeeze them into one blow you can see
            if (clipName == "slash" && _anim[resolved].length > 3f)
            {
                _anim[resolved].speed = _anim[resolved].length / 1.3f;
                _actionLockUntil = Time.time + 1.2f;
            }
            _anim.CrossFade(resolved, 0.08f);
        }

        /// <summary>How long the model's own fall takes, or 0 when it has none.</summary>
        public float DeathClipLength
        {
            get
            {
                string clip = ResolveClip("death", "die", "Death_A", "Death");
                return clip != null ? _anim[clip].length : 0f;
            }
        }

        public void PlayDeath()
        {
            if (_dead) return;
            _dead = true;
            _diedAt = Time.time;
            if (_anim == null) return;
            StopUpper();
            string death = ResolveClip("death", "die", "Death_A", "Death");
            if (!string.IsNullOrEmpty(death))
            {
                _currentLocomotion = death;
                _anim[death].time = 0f;
                _anim.CrossFade(death, 0.1f);
            }
            else
            {
                // nothing to play, so let the body topple
                _anim.Stop();
                _still = _anim.transform;
                _stillPos = _still.localPosition;
                _stillRot = _still.localRotation;
            }
        }
    }
}
