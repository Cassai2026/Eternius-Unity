using System.Collections.Generic;
using UnityEngine;

namespace Eternius.Gameplay
{
    public class EterniusProjectile : MonoBehaviour
    {
        public bool FromPlayer;
        public bool Pierce;
        public float Damage = 15f;
        public float Speed = 18f;
        public float MaxRange = 22f;
        public float HitRadius = 0.48f;
        public float BlastRadius;
        public EterniusCombatTarget HomingTarget;
        public float HealsOnHit; // the cleric's light gives a little back

        private Vector3 _dir = Vector3.forward;
        private float _traveled;
        private bool _arrow;
        private Color _tint;
        private HashSet<EterniusCombatTarget> _hitSet;

        public static EterniusProjectile Spawn(
            Vector3 origin,
            Vector3 direction,
            bool fromPlayer,
            float damage,
            float speed,
            float maxRange,
            float radius,
            Color color,
            EterniusCombatTarget homing = null,
            float blastRadius = 0f,
            bool pierce = false,
            bool arrow = false)
        {
            var go = new GameObject(fromPlayer ? "HeroBolt" : "EnemyBolt"); // the comet is the whole look

            go.transform.position = origin;
            go.transform.localScale = Vector3.one * (radius * 2f);

            var p = go.AddComponent<EterniusProjectile>();
            p.FromPlayer = fromPlayer;
            p.Pierce = pierce;
            p.Damage = damage;
            p.Speed = speed;
            p.MaxRange = maxRange;
            p.HitRadius = Mathf.Max(0.35f, radius + 0.25f);
            p.HomingTarget = homing;
            p.BlastRadius = blastRadius;
            p._dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            if (pierce) p._hitSet = new HashSet<EterniusCombatTarget>();

            p._tint = color * 1.6f;
            p._arrow = arrow;
            if (arrow) EterniusClasses.DressArrow(go.transform, p._dir);
            else EterniusSpellFx.Comet(go.transform, color, Mathf.Max(0.14f, radius * 0.95f));
            return p;
        }

        private void Update()
        {
            if (FromPlayer && HomingTarget != null && HomingTarget.IsAlive)
            {
                Vector3 toT = (HomingTarget.TargetCenter - transform.position);
                if (toT.sqrMagnitude > 0.01f)
                    _dir = Vector3.RotateTowards(_dir, toT.normalized, 6.2f * Time.deltaTime, 0f).normalized;
            }

            float step = Speed * Time.deltaTime;
            transform.position += _dir * step;
            if (_arrow) transform.rotation = Quaternion.LookRotation(_dir);
            _traveled += step;

            if (FromPlayer)
            {
                var list = EterniusCombatTarget.ActiveTargets;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var t = list[i];
                    if (t == null || !t.IsAlive) continue;
                    if (_hitSet != null && _hitSet.Contains(t)) continue;

                    float r = HitRadius + t.HitRadius;
                    if ((t.TargetCenter - transform.position).sqrMagnitude <= r * r)
                    {
                        if (BlastRadius > 0.1f)
                        {
                            for (int j = list.Count - 1; j >= 0; j--)
                            {
                                var o = list[j];
                                if (o != null && o.IsAlive && (o.TargetCenter - transform.position).sqrMagnitude <= BlastRadius * BlastRadius)
                                    o.TakeDamage(Damage);
                            }
                            EterniusVFX.SpawnSpellExplosion(transform.position, BlastRadius, _tint);
                            if (!Pierce) { Destroy(gameObject); return; }
                            _hitSet?.Add(t);
                        }
                        else
                        {
                            t.TakeDamage(Damage);
                            if (HealsOnHit > 0f) EterniusGameLoop.Instance?.HealScaled(HealsOnHit);
                            EterniusVFX.SpawnHitBurst(transform.position, _tint);
                            if (!Pierce) { Destroy(gameObject); return; }
                            _hitSet?.Add(t);
                        }
                    }
                }
            }
            else
            {
                var hero = EterniusHeroController.Instance;
                if (hero != null)
                {
                    float r = HitRadius + 0.65f;
                    if ((hero.transform.position + Vector3.up * 1.0f - transform.position).sqrMagnitude <= r * r)
                    {
                        hero.ReceiveEnemyHit(Damage);
                        Destroy(gameObject);
                        return;
                    }
                }
            }

            if (_traveled >= MaxRange)
                Destroy(gameObject);
        }
    }
}
