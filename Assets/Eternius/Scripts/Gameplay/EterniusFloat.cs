using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Eternius.Gameplay
{
    /// <summary>A hero who hovers instead of walking. The legs keep the pose the gown was modelled over
    /// and only ever swing together, so it cannot tear; the gown trails as she travels, her arms drift
    /// out, her body sways and a void cloud swirls under her feet.</summary>
    [DefaultExecutionOrder(100)] // after the animation code, so the legs stay put
    public class EterniusFloat : MonoBehaviour
    {
        public const float Height = 0.3f, Bob = 0.11f, Lean = 15f;

        private Transform _visual;
        private readonly List<(Transform bone, Quaternion rot)> _legs = new List<(Transform, Quaternion)>();
        private Vector3 _last;
        // bones as the clip left them, put back each frame so the added sway can never pile up
        private readonly List<(Transform bone, Quaternion rot)> _clean = new List<(Transform, Quaternion)>();
        private Animation _anim;
        private Transform _spine, _head, _leftArm, _rightArm, _leftForearm, _rightForearm;
        private float _drift; // arms are out while drifting, and drawn back in for a spell
        private float _lean;

        public static EterniusFloat Attach(Transform hero, GameObject visual, string stillArm = null,
            Color? smoke = null, Color? stars = null)
        {
            var f = hero.gameObject.AddComponent<EterniusFloat>();
            f._visual = visual.transform;
            f._last = hero.position;

            f._anim = visual.GetComponentInChildren<Animation>(true);
            foreach (var t in visual.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.Substring(t.name.IndexOf(':') + 1);
                if (n == "Spine1") f._spine = t;
                else if (n == "Head") f._head = t;
                else if (n == "LeftArm") f._leftArm = t;
                else if (n == "RightArm") f._rightArm = t;
                else if (n == "LeftForeArm") f._leftForearm = t;
                else if (n == "RightForeArm") f._rightForearm = t;
            }

            if (f._anim != null) f._anim.cullingType = AnimationCullingType.AlwaysAnimate;

            // hold the legs exactly as the gown was modelled over them, so it cannot open up
            var bind = new Dictionary<Transform, Matrix4x4>();
            foreach (var skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var poses = skin.sharedMesh.bindposes;
                for (int i = 0; i < skin.bones.Length && i < poses.Length; i++)
                    if (skin.bones[i] != null) bind[skin.bones[i]] = poses[i].inverse;
            }
            foreach (var t in visual.GetComponentsInChildren<Transform>(true))
                if ((t.name.Contains("Leg") || t.name.Contains("Foot") || t.name.Contains("Toe")
                        || (stillArm != null && (t.name.Contains(stillArm + "Shoulder") || t.name.Contains(stillArm + "Arm")
                            || t.name.Contains(stillArm + "ForeArm") || t.name.Contains(stillArm + "Hand"))))
                    && bind.TryGetValue(t, out var own) && bind.TryGetValue(t.parent, out var parent))
                    f._legs.Add((t, (parent.inverse * own).rotation));

            // a held arm gets no drifting either
            if (stillArm == "Right") { f._rightArm = null; f._rightForearm = null; }

            f.Cloud(hero, "VoidSmoke", EterniusVFX.SoftMaterial(), smoke ?? new Color(0.2f, 0.06f, 0.42f, 0.75f), 40f, 0.35f, 0.85f, 0.45f);
            f.Cloud(hero, "VoidStars", EterniusVFX.GlowMaterial(), stars ?? new Color(1.3f, 0.55f, 2.4f, 1f), 22f, 0.05f, 0.12f, 0.6f);
            return f;
        }

        private static void Turn(Transform bone, Vector3 axis, float degrees)
        {
            if (bone != null) bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
        }

        private void Cloud(Transform hero, string name, Material mat, Color colour, float rate, float small, float big, float radius)
        {
            var go = new GameObject(name);
            go.transform.SetParent(hero, false);
            go.transform.localPosition = new Vector3(0f, 0.28f, 0f);
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(small, big);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = colour;
            main.maxParticles = 120;
            main.simulationSpace = ParticleSystemSimulationSpace.World; // trails behind her as she moves

            var emission = ps.emission;
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius;

            var swirl = ps.velocityOverLifetime;
            swirl.enabled = true;
            swirl.space = ParticleSystemSimulationSpace.Local;
            swirl.orbitalX = 0f; swirl.orbitalY = 0f; swirl.orbitalZ = 1.6f;

            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
        }

        private void Update()
        {
            foreach (var (bone, rot) in _clean) bone.localRotation = rot;
            _clean.Clear();
        }

        private void LateUpdate()
        {
            if (_visual == null || Time.deltaTime <= 0f) return;
            foreach (var (bone, rot) in _legs) bone.localRotation = rot;

            Vector3 moved = transform.position - _last;
            _last = transform.position;
            moved.y = 0f;
            float speed = moved.magnitude > 2f ? 0f : moved.magnitude / Time.deltaTime;
            _lean = Mathf.Lerp(_lean, Mathf.Clamp01(speed / 5f) * Lean, Time.deltaTime * 6f);

            float time = Time.time, move = _lean / Lean;
            _visual.localPosition = new Vector3(0f, Height + Mathf.Sin(time * 2.1f) * Bob, 0f);
            _visual.localRotation = Quaternion.Euler(_lean, Mathf.Sin(time * 0.7f) * 6f * (1f - move), Mathf.Sin(time * 1.1f) * 2.5f);

            // both legs turn by the same amount, carrying the gown with them: back when travelling
            var trail = Quaternion.AngleAxis(16f * move + Mathf.Sin(time * 1.7f) * 3.5f, _visual.right)
                      * Quaternion.AngleAxis(Mathf.Sin(time * 1.2f) * 3f, _visual.forward);
            foreach (var (bone, _) in _legs)
                if (bone.name.EndsWith("UpLeg")) bone.rotation = trail * bone.rotation;

            // the rest is added on top of the clip, which rewrites these bones every frame
            if (_anim == null || !_anim.isPlaying) return;
            foreach (var bone in new[] { _spine, _head, _leftArm, _rightArm, _leftForearm, _rightForearm })
                if (bone != null) _clean.Add((bone, bone.localRotation));
            _drift = Mathf.MoveTowards(_drift, _anim.IsPlaying("idle") ? 1f : 0f, Time.deltaTime * 4f);
            Turn(_spine, _visual.forward, Mathf.Sin(time * 1.1f + 1f) * 3f);
            Turn(_head, _visual.forward, -Mathf.Sin(time * 1.1f + 1f) * 3f);
            Turn(_spine, _visual.right, Mathf.Sin(time * 2.1f - 0.8f) * 2.5f); // breathing
            float lift = (24f + Mathf.Sin(time * 2.1f - 0.9f) * 9f) * _drift;
            Turn(_leftArm, _visual.forward, -lift);
            Turn(_rightArm, _visual.forward, lift);
            float curl = (10f + Mathf.Sin(time * 2.1f - 1.8f) * 8f) * _drift;
            Turn(_leftForearm, _visual.right, -curl);
            Turn(_rightForearm, _visual.right, -curl);
        }
    }
}
