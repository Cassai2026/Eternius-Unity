using UnityEngine;

namespace Eternius.Gameplay
{
    /// <summary>Brings a dead body down: whatever held it in the air, it falls until it touches the floor and stays resting on
    /// it while its death plays, neither hanging above nor sunk in.</summary>
    [DefaultExecutionOrder(300)] // after the animation code
    public class EterniusLanding : MonoBehaviour
    {
        private EterniusFall _shape;
        private float _floor, _speed, _born;

        public static void Begin(Transform body)
        {
            var l = body.gameObject.AddComponent<EterniusLanding>();
            l._shape = new EterniusFall(body, 2f);
            l._floor = Floor(body.position, body);
            l._born = Time.time;
        }

        /// <summary>The height of the floor below a point, looking past the bodies standing there.</summary>
        public static float Floor(Vector3 at, Transform self)
        {
            float best = float.MinValue;
            foreach (var h in Physics.RaycastAll(at + Vector3.up * 1.2f, Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore))
                if (h.point.y > best && !h.transform.IsChildOf(self) && h.collider.GetComponentInParent<EterniusCombatTarget>() == null && !(h.collider is CharacterController))
                    best = h.point.y;
            return best > float.MinValue ? best : at.y;
        }

        private void LateUpdate()
        {
            // a tail, a wing tip or a sword does not count once it is lying down
            float low = _shape.Lowest(0.08f * Mathf.Clamp01((Time.time - _born) / 1.5f));
            if (low > 1e6f) return;
            float gap = low - _floor;
            if (gap > 0.02f)
            {
                _speed += 18f * Time.deltaTime;
                transform.position += Vector3.down * Mathf.Min(gap, _speed * Time.deltaTime);
            }
            else
            {
                _speed = 0f;
                transform.position += Vector3.down * gap * Mathf.Clamp01(10f * Time.deltaTime);
            }
        }
    }
}
