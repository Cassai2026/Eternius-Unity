using UnityEngine;

namespace Eternius.Gameplay
{
    /// <summary>The class heroes' hips are wide, and their run keeps the feet as far apart as the hips, which looks
    /// bow-legged. While they run this brings each leg in under the body, as a runner's is.</summary>
    [DefaultExecutionOrder(90)] // after the animation, before the arms
    public class EterniusRunLegs : MonoBehaviour
    {
        private const float In = 0.6f; // how much of the hip's distance from the middle the foot comes in by

        private readonly Transform[] _thigh = new Transform[2], _foot = new Transform[2];
        private readonly Quaternion[] _was = new Quaternion[4];
        private EterniusMixamoAnim _moves;
        private float _w;
        private bool _changed;

        public void Init(EterniusMixamoAnim moves)
        {
            _moves = moves;
            foreach (var t in GetComponentsInChildren<Transform>(true))
                switch (t.name.Substring(t.name.IndexOf(':') + 1))
                {
                    case "LeftUpLeg": _thigh[0] = t; break;
                    case "RightUpLeg": _thigh[1] = t; break;
                    case "LeftFoot": _foot[0] = t; break;
                    case "RightFoot": _foot[1] = t; break;
                }
            enabled = _thigh[0] != null && _thigh[1] != null && _foot[0] != null && _foot[1] != null;
        }

        private void Update()
        {
            if (!_changed) return; // put back what was added, so it can never pile up
            _changed = false;
            for (int i = 0; i < 2; i++) { _thigh[i].localRotation = _was[i]; _foot[i].localRotation = _was[i + 2]; }
        }

        private void LateUpdate()
        {
            if (_moves == null || Time.deltaTime <= 0f) return;
            string clip = _moves.CurrentClip ?? "";
            float want = clip.StartsWith("run") ? 1f : clip.StartsWith("walk") ? 0.5f : 0f;
            _w = Mathf.MoveTowards(_w, want, Time.deltaTime * 5f);
            if (_w <= 0f) return;
            Vector3 right = transform.right, middle = (_thigh[0].position + _thigh[1].position) * 0.5f;
            for (int i = 0; i < 2; i++) { _was[i] = _thigh[i].localRotation; _was[i + 2] = _foot[i].localRotation; }
            _changed = true;
            for (int i = 0; i < 2; i++)
            {
                Vector3 leg = _foot[i].position - _thigh[i].position;
                float hip = Vector3.Dot(_thigh[i].position - middle, right);
                Quaternion sole = _foot[i].rotation;
                _thigh[i].rotation = Quaternion.FromToRotation(leg, leg - right * (hip * In * _w)) * _thigh[i].rotation;
                _foot[i].rotation = sole; // still flat on the ground
            }
        }
    }
}
