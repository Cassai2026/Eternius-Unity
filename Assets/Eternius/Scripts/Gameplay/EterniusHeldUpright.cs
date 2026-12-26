using UnityEngine;

namespace Eternius.Gameplay
{
    /// <summary>Keeps a staff or bow upright in the hand: the moves were made for swords and would swing it across the face.</summary>
    [DefaultExecutionOrder(200)]
    public class EterniusHeldUpright : MonoBehaviour
    {
        public float Lean;

        private void LateUpdate()
        {
            var hero = EterniusHeroController.Instance;
            if (hero == null) return;
            var body = hero.transform;
            float side = Vector3.Dot(transform.position - body.position, body.right) < 0f ? 1f : -1f;
            transform.rotation = Quaternion.LookRotation(Quaternion.AngleAxis(Lean * side, body.forward) * Vector3.up, body.forward);
        }
    }
}
