using UnityEngine;

namespace Eternius.Gameplay
{
    /// <summary>Swinging a sword or mace: wound up over the shoulder, cut through and carried on, one blow after another
    /// from different sides. Posed on top of whatever the legs are doing, so it works on the run.</summary>
    [DefaultExecutionOrder(200)] // after the animation code
    public class EterniusBladeArm : MonoBehaviour
    {
        // where the arm and the blade point at the wind-up, the hit and the end: right, up, forward
        private struct Cut { public Vector3 armA, armB, armC, bladeA, bladeB, bladeC; public float turnA, turnC, bendA, bendC; }

        private static readonly Cut[] Cuts =
        {
            new Cut // down across the body from the right shoulder
            {
                armA = new Vector3(0.55f, 0.75f, -0.05f), bladeA = new Vector3(0.15f, 0.65f, -0.75f),
                armB = new Vector3(0.15f, 0.1f, 1f), bladeB = new Vector3(0.45f, 0.5f, 0.75f),
                armC = new Vector3(-0.6f, -0.45f, 0.65f), bladeC = new Vector3(-0.95f, -0.2f, 0.05f),
                turnA = 32f, turnC = -34f, bendA = -6f, bendC = 14f,
            },
            new Cut // back again, level, from the left
            {
                armA = new Vector3(-0.7f, 0.15f, 0.6f), bladeA = new Vector3(-0.65f, 0.55f, -0.5f),
                armB = new Vector3(0f, 0.02f, 1f), bladeB = new Vector3(-0.65f, 0.15f, 0.75f),
                armC = new Vector3(0.9f, -0.05f, 0.35f), bladeC = new Vector3(0.75f, 0.05f, -0.65f),
                turnA = -36f, turnC = 34f, bendA = 4f, bendC = 6f,
            },
            new Cut // straight down over the head
            {
                armA = new Vector3(0.2f, 1f, 0f), bladeA = new Vector3(0.05f, 0.3f, -0.95f),
                armB = new Vector3(0.1f, 0.4f, 0.9f), bladeB = new Vector3(0f, 0.95f, 0.35f),
                armC = new Vector3(0f, -0.5f, 0.85f), bladeC = new Vector3(0f, 0.05f, 1f),
                turnA = 14f, turnC = -10f, bendA = -14f, bendC = 26f,
            },
        };

        private Transform _spine, _head, _arm, _forearm, _hand;
        private Quaternion _palm;
        private TrailRenderer _trail;
        private float _start = -99f, _long = 0.45f, _from;
        private int _next = -1;

        public void Init(Transform body)
        {
            foreach (var t in body.GetComponentsInChildren<Transform>(true))
                switch (t.name.Substring(t.name.IndexOf(':') + 1))
                {
                    case "Spine1": _spine = t; break;
                    case "Head": _head = t; break;
                    case "RightArm": _arm = t; break;
                    case "RightForeArm": _forearm = t; break;
                    case "RightHand": _hand = t; break;
                }
            _palm = Quaternion.Inverse(transform.localRotation);
            var tip = new GameObject("BladeTrail").transform;
            tip.SetParent(transform, false);
            tip.localPosition = Vector3.forward * 1.05f;
            _trail = tip.gameObject.AddComponent<TrailRenderer>();
            _trail.time = 0.14f;
            _trail.minVertexDistance = 0.04f;
            _trail.widthCurve = AnimationCurve.Linear(0f, 0.5f, 1f, 0.05f);
            _trail.sharedMaterial = EterniusVFX.Glow();
            _trail.startColor = new Color(1f, 0.93f, 0.8f, 0.4f);
            _trail.endColor = new Color(1f, 0.7f, 0.4f, 0f);
            _trail.emitting = false;
        }

        /// <summary>Strikes once. Quick blows run into each other; a heavy one comes down over the head.</summary>
        public void Swing(float seconds, bool heavy = false)
        {
            bool flowing = Time.time - _start < _long * 1.6f;
            _next = heavy ? 2 : flowing ? (_next + 1) % 3 : 0;
            _from = Time.time - _start < _long ? 1f : 0f; // still up from the last one
            _long = Mathf.Clamp(seconds, 0.34f, 0.7f);
            _start = Time.time;
        }

        private void LateUpdate()
        {
            float t = (Time.time - _start) / _long;
            bool on = t < 1.35f && _spine != null && _arm != null && _forearm != null && _hand != null;
            if (_trail != null) _trail.emitting = on && t > 0.28f && t < 0.62f;
            var hero = EterniusHeroController.Instance;
            if (!on || hero == null) return;

            // up quickly, through fast, then held a moment and let down
            float w = t < 0.15f ? Mathf.Lerp(_from, 1f, t / 0.15f) : Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.85f, 1.35f, t));
            float cut = Mathf.InverseLerp(0.26f, 0.62f, t);
            cut = cut * cut * (3f - 2f * cut);
            var c = Cuts[Mathf.Clamp(_next, 0, Cuts.Length - 1)];
            Transform body = hero.transform;
            Vector3 Through(Vector3 a, Vector3 b, Vector3 d) => body.TransformDirection(
                (cut < 0.5f ? Vector3.Slerp(a.normalized, b.normalized, cut * 2f) : Vector3.Slerp(b.normalized, d.normalized, cut * 2f - 1f)).normalized);

            // the body goes with the blow, the eyes stay on the enemy
            Quaternion look = _head != null ? _head.rotation : Quaternion.identity;
            _spine.rotation = Quaternion.AngleAxis(Mathf.Lerp(c.turnA, c.turnC, cut) * w, Vector3.up)
                * Quaternion.AngleAxis(Mathf.Lerp(c.bendA, c.bendC, cut) * w, body.right) * _spine.rotation;
            if (_head != null) _head.rotation = Quaternion.Slerp(_head.rotation, look, 0.8f * w);

            Vector3 way = Through(c.armA, c.armB, c.armC), blade = Through(c.bladeA, c.bladeB, c.bladeC);
            float whole = Vector3.Distance(_arm.position, _forearm.position) + Vector3.Distance(_forearm.position, _hand.position);
            float out_ = cut < 0.5f ? Mathf.Lerp(0.72f, 0.97f, cut * 2f) : Mathf.Lerp(0.97f, 0.88f, cut * 2f - 1f);
            Reach(_arm.position + way * whole * out_, body.right * 0.8f - Vector3.up * 0.6f, w);

            // the blade is set by where it points; the forearm takes half of the twist
            Quaternion to = Quaternion.LookRotation(blade, way) * _palm;
            Vector3 line = (_hand.position - _forearm.position).normalized;
            Quaternion from = _hand.rotation, change = to * Quaternion.Inverse(from);
            float twist = Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(Vector3.Dot(new Vector3(change.x, change.y, change.z), line), change.w) * Mathf.Rad2Deg);
            _forearm.rotation = Quaternion.AngleAxis(twist * 0.5f * w, line) * _forearm.rotation;
            _hand.rotation = Quaternion.Slerp(from, to, w);
        }

        private static void Point(Transform bone, Transform end, Vector3 way, float w)
        {
            Quaternion to = Quaternion.FromToRotation(end.position - bone.position, way) * bone.rotation;
            bone.rotation = Quaternion.Slerp(bone.rotation, to, w);
        }

        private void Reach(Vector3 at, Vector3 elbowSide, float w)
        {
            Vector3 from = _arm.position;
            float a = Vector3.Distance(from, _forearm.position), b = Vector3.Distance(_forearm.position, _hand.position);
            Vector3 to = at - from;
            float c = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.01f, a + b - 0.01f);
            to.Normalize();
            float x = (a * a - b * b + c * c) / (2f * c);
            Vector3 side = Vector3.ProjectOnPlane(elbowSide, to).normalized;
            Vector3 elbow = from + to * x + side * Mathf.Sqrt(Mathf.Max(0f, a * a - x * x));
            Vector3 hand = from + to * c;
            Point(_arm, _forearm, elbow - from, w);
            Point(_forearm, _hand, hand - _forearm.position, w);
        }
    }
}
