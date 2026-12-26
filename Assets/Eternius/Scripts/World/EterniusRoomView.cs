using Eternius.Gameplay;
using UnityEngine;

namespace Eternius.World
{
    /// <summary>Inside an indoor room the camera sits lower and closer, so the walls can be seen.</summary>
    public class EterniusRoomView : MonoBehaviour
    {
        public float radius;
        private bool _inside;
        private EterniusCameraRig _rig;

        private void LateUpdate()
        {
            var hero = EterniusHeroController.Instance;
            if (hero == null) return;
            if (_rig == null) _rig = FindAnyObjectByType<EterniusCameraRig>();
            if (_rig == null) return;
            var gap = hero.transform.position - transform.position;
            bool inside = Mathf.Abs(gap.y) < 16f && new Vector2(gap.x, gap.z).magnitude < radius;
            if (inside == _inside) return;
            _inside = inside;
            _rig.bossRadius = inside ? 13f : EterniusDungeonCamera.BossRadius;
            _rig.SetView(inside ? 13f : EterniusDungeonCamera.ExploreRadius, inside ? 17f : EterniusDungeonCamera.Pitch);
        }
    }
}
