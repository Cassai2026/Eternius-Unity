using System.Collections.Generic;
using UnityEngine;

namespace Eternius.Gameplay
{
    /// <summary>A boss who hangs in the air flies there: no running legs. The body leans the way it travels, the legs trail
    /// behind with the toes pointed, and it steadies upright when it stops.</summary>
    [DefaultExecutionOrder(100)] // after the animation code
    public class EterniusGlide : MonoBehaviour
    {
        private const float Lean = 24f;

        private Transform _body;
        private Quaternion _upright;
        private readonly List<Transform> _thighs = new List<Transform>(), _shins = new List<Transform>(), _feet = new List<Transform>();
        // bones as the clip left them, put back each frame so nothing piles up
        private readonly List<(Transform bone, Quaternion rot)> _clean = new List<(Transform, Quaternion)>();
        private EterniusCombatTarget _self;
        private Vector3 _last, _flow;

        /// <summary>True if this body has legs to fly with; a dragon or serpent moves in its own way.</summary>
        public static bool Attach(EterniusCombatTarget self, Transform body, EterniusMixamoAnim anim)
        {
            var g = self.gameObject.AddComponent<EterniusGlide>();
            foreach (var t in body.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.Substring(t.name.IndexOf(':') + 1);
                if (n == "LeftUpLeg" || n == "RightUpLeg") g._thighs.Add(t);
                else if (n == "LeftLeg" || n == "RightLeg") g._shins.Add(t);
                else if (n == "LeftFoot" || n == "RightFoot") g._feet.Add(t);
            }
            if (g._thighs.Count < 2) { Destroy(g); return false; }
            g._self = self;
            g._body = body;
            g._upright = body.localRotation;
            g._last = self.transform.position;
            anim.Floating = true;
            return true;
        }

        private void Update()
        {
            foreach (var (bone, rot) in _clean) if (bone != null) bone.localRotation = rot;
            _clean.Clear();
        }

        private void LateUpdate()
        {
            if (_body == null || Time.deltaTime <= 0f) return;
            if (_self == null || !_self.IsAlive) { _body.localRotation = _upright; enabled = false; return; }

            Vector3 moved = transform.position - _last;
            _last = transform.position;
            moved.y = 0f;
            Vector3 speed = moved.magnitude > 3f ? Vector3.zero : moved / Time.deltaTime; // a blink is not a flight
            _flow = Vector3.Lerp(_flow, Vector3.ClampMagnitude(transform.InverseTransformDirection(speed) / 3.5f, 1f), 1f - Mathf.Exp(-4f * Time.deltaTime));

            float time = Time.time;
            _body.localRotation = Quaternion.Euler(_flow.z * Lean + Mathf.Sin(time * 1.3f) * 1.5f, 0f, -_flow.x * Lean + Mathf.Sin(time * 0.9f) * 2f) * _upright;

            Vector3 right = transform.right;
            for (int i = 0; i < _thighs.Count; i++)
            {
                // one leg hangs straight, the other is drawn up a little, and both stream back at speed
                float drawn = i == 0 ? 6f : -14f;
                Bend(_thighs[i], right, drawn + Mathf.Max(0f, _flow.z) * 16f + Mathf.Sin(time * 1.6f + i * 1.4f) * 4f);
                if (i < _shins.Count) Bend(_shins[i], right, (i == 0 ? 10f : 34f) + Mathf.Max(0f, _flow.z) * 10f + Mathf.Sin(time * 1.6f + i * 1.4f - 0.7f) * 5f);
                if (i < _feet.Count) Bend(_feet[i], right, 32f);
            }
        }

        // Positive swings the end of the bone backwards.
        private void Bend(Transform bone, Vector3 axis, float degrees)
        {
            _clean.Add((bone, bone.localRotation));
            bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
        }
    }
}
