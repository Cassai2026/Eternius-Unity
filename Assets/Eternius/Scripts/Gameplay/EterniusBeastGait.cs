using System.Collections.Generic;
using UnityEngine;

namespace Eternius.Gameplay
{
    /// <summary>Tripo's four-legged monsters come with nothing but a slow walk. This gives them the rest:
    /// a standing pose that breathes, a run with the legs really reaching, and a lunge for the bite.</summary>
    public class EterniusBeastGait
    {
        private class Leg
        {
            public Transform Hip, Knee, Ankle;
            public bool Front, Left;
        }

        private readonly Transform _model, _body, _root;
        private readonly List<Transform> _joints = new List<Transform>();
        private readonly List<Quaternion> _rest = new List<Quaternion>();
        private readonly List<Leg> _legs = new List<Leg>();
        private readonly List<Transform> _spine = new List<Transform>(), _head = new List<Transform>(), _tail = new List<Transform>();
        private readonly Vector3 _rootRest;
        private readonly float _legLength;
        private readonly bool _heavy; // tortoises and drakes trot; dogs and wolves gallop
        private bool CanRun => _legs.Count == 4; // the odder skeletons keep their walk and just stand and bite
        private float _stand = 1f, _run, _phase, _breath, _bitAt = -10f;

        /// <summary>Metres a second above which the walk gives way to the run.</summary>
        public const float RunFrom = 1.9f;

        /// <param name="body">Whatever turns to face the way it is going; some models stand sideways inside it.</param>
        public static EterniusBeastGait For(GameObject model, Transform body, bool gallops)
        {
            var gait = new EterniusBeastGait(model.transform, body, gallops);
            return gait._root != null ? gait : null;
        }

        private EterniusBeastGait(Transform model, Transform body, bool gallops)
        {
            _model = model;
            _body = body;
            _heavy = !gallops;
            _breath = Random.value * 6f;
            var limbs = new Dictionary<string, List<Transform>>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                bool named = t.name.Contains("tripo::");
                if (!named && !t.name.StartsWith("bone_")) continue;
                _joints.Add(t);
                _rest.Add(t.localRotation);
                if (t.name.EndsWith("::Root")) _root = t;
                else if (t.name.Contains("Spine_")) _spine.Add(t);
                else if (t.name.Contains("Head_")) _head.Add(t);
                else if (t.name.Contains("Tail_")) _tail.Add(t);
                else if (t.name.Contains("_Limb_"))
                {
                    string key = t.name.Substring(0, t.name.LastIndexOf('_'));
                    if (!limbs.TryGetValue(key, out var chain))
                    {
                        limbs[key] = chain = new List<Transform>();
                        for (var up = t.parent; up != null && up.name.StartsWith("bone_"); up = up.parent) chain.Insert(0, up);
                    }
                    chain.Add(t);
                }
                else if (!named && t.parent != null && (t.parent.name.EndsWith("Spine_0") || _tail.Contains(t.parent))) _tail.Add(t);
            }
            if (_root == null) return;
            _rootRest = _root.localPosition;

            float middle = 0f;
            var found = new List<(Leg leg, float z)>();
            foreach (var pair in limbs)
            {
                var chain = pair.Value;
                float top = Height(chain[0]);
                if (top <= 0.01f || Height(chain[chain.Count - 1]) > top * 0.45f) continue; // a wing, not a leg
                var leg = new Leg { Hip = chain[0], Left = pair.Key.Contains("Left") };
                foreach (var b in chain)
                {
                    float h = Height(b) / top;
                    if (h >= 0.85f) leg.Hip = b;
                    else if (leg.Knee == null && h < 0.7f) leg.Knee = b;
                    else if (leg.Ankle == null && leg.Knee != null && h < 0.4f) leg.Ankle = b;
                }
                if (leg.Knee == null) continue;
                float z = Vector3.Dot(leg.Hip.position - model.position, body.forward);
                found.Add((leg, z));
                middle += z;
                _legLength += top;
                foreach (var b in chain) _tail.Remove(b);
            }
            if (found.Count != 4)
            {
                float low = 0f;
                foreach (var t in _joints) low = Mathf.Max(low, Height(t));
                _legLength = low * 0.45f;
                return;
            }
            middle /= found.Count;
            _legLength /= found.Count;
            foreach (var (leg, z) in found)
            {
                leg.Front = z > middle;
                _legs.Add(leg);
            }
        }

        private float Height(Transform t) => Vector3.Dot(t.position - _model.position, Vector3.up);

        public void Bite() => _bitAt = Time.time;

        /// <summary>How fast to run the walk clip: it covers about 1.3 leg lengths a second.</summary>
        public float WalkRate(float ground) => ground < 0.15f ? 0f : Mathf.Clamp(ground / Mathf.Max(0.3f, _legLength * 1.3f), 0.5f, 2.2f);

        /// <summary>Call after the walk clip has posed the bones this frame.</summary>
        public void Pose(float ground, float dt)
        {
            float bite = (Time.time - _bitAt) / 0.55f;
            _stand = Mathf.MoveTowards(_stand, ground < 0.25f ? 1f : 0f, dt * 5f);
            _run = Mathf.MoveTowards(_run, CanRun && ground > RunFrom ? 1f : 0f, dt * 5f);
            float reach = _heavy ? 24f : 34f;
            // one full stride covers this much ground, so the feet keep pace with it
            float stride = 2f * _legLength * Mathf.Sin(reach * Mathf.Deg2Rad) / (_heavy ? 0.5f : 0.38f);
            _phase += dt * Mathf.Clamp(ground / Mathf.Max(0.3f, stride), 0f, 3.2f);
            _breath += dt;
            Apply(_stand, _run, _phase, _breath, bite, reach);
        }

        public void Apply(float stand, float run, float phase, float breath, float bite, float reach)
        {
            float still = Mathf.Max(Mathf.SmoothStep(0f, 1f, stand), Mathf.SmoothStep(0f, 1f, run));
            for (int i = 0; i < _joints.Count; i++)
                if (_joints[i] != null) _joints[i].localRotation = Quaternion.Slerp(_joints[i].localRotation, _rest[i], still);

            Vector3 right = _body.right, up = Vector3.up, forward = _body.forward;
            float turn = phase * Mathf.PI * 2f;
            float snap = bite >= 0f && bite < 1f ? Mathf.Sin(bite * bite * (3f - 2f * bite) * Mathf.PI) : 0f;
            float wind = bite >= 0f && bite < 0.3f ? Mathf.Sin(bite / 0.3f * Mathf.PI) : 0f; // draws back first

            // the whole body: bounds along when running, throws itself forward to bite
            float bob = _heavy ? Mathf.Abs(Mathf.Sin(turn)) * 0.05f : (0.5f + 0.5f * Mathf.Sin(turn + 0.6f)) * 0.16f;
            float pitch = _heavy ? 0f : Mathf.Sin(turn - 0.5f) * 6f;
            _root.localPosition = _rootRest;
            _root.position += up * (bob * run + snap * 0.12f) * _legLength + forward * (snap * 0.7f - wind * 0.25f) * _legLength;
            Turn(_root, right, pitch * run - snap * 5f);

            foreach (var leg in _legs)
            {
                float beat = _heavy ? (leg.Front == leg.Left ? 0f : 0.5f) // diagonal pairs
                    : (leg.Front ? 0.5f : 0f) + (leg.Left ? 0f : 0.12f);  // hind pair, then front pair
                float a = turn + beat * Mathf.PI * 2f;
                float swing = Mathf.Cos(a) * reach;                       // forward at 0, back at half way
                float lift = Mathf.Max(0f, -Mathf.Sin(a));                // folds while it comes forward again
                Turn(leg.Hip, right, -swing * run);
                Turn(leg.Knee, right, lift * (leg.Front ? 62f : 48f) * run);
                if (leg.Ankle != null) Turn(leg.Ankle, right, lift * (leg.Front ? 25f : -30f) * run);
                if (leg.Front && snap > 0f) Turn(leg.Hip, right, -14f * snap);
            }

            float sigh = Mathf.Sin(breath * 1.9f);
            for (int i = 0; i < _spine.Count; i++)
                Turn(_spine[i], right, sigh * 0.7f * stand + (_heavy ? 0f : Mathf.Cos(turn) * 4f * run * (i == 0 ? 1f : -0.5f)));
            for (int i = 0; i < _head.Count && i < 2; i++)
            {
                Turn(_head[i], right, sigh * 1.2f * stand - wind * 12f + snap * 10f - pitch * 0.4f * run);
                Turn(_head[i], up, Mathf.Sin(breath * 0.6f) * 7f * stand);
            }
            for (int i = 0; i < _tail.Count && i < 6; i++)
                Turn(_tail[i], up, Mathf.Sin(breath * (2.2f + run * 3f) - i * 0.5f) * (6f + 4f * run));
        }

        private static void Turn(Transform bone, Vector3 axis, float degrees)
        {
            if (bone != null && Mathf.Abs(degrees) > 0.01f) bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
        }
    }
}
