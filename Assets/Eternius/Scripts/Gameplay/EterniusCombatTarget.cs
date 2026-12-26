using System.Collections.Generic;
using Eternius.Core;
using Eternius.World;
using UnityEngine;

namespace Eternius.Gameplay
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class EterniusCombatTarget : MonoBehaviour
    {
        public static readonly List<EterniusCombatTarget> ActiveTargets = new List<EterniusCombatTarget>();
        public static event System.Action<EterniusCombatTarget, float, float, bool, bool> AnyTargetDamaged;
        public static event System.Action<EterniusCombatTarget> AnyTargetDied;

        public string DisplayName = "Enemy";
        public float MaxHp = 40f;
        public float Hp = 40f;
        public float HitRadius = 0.85f;
        public float CenterHeight = 1.0f;
        public bool IsBoss;
        public int XpReward = 10;
        public int CoinReward = 4;

        public bool IsAlive => Hp > 0f && !_died;

        // ---- crowd control: bosses can be slowed and interrupted, never stunned or shoved ----
        public float StunLeft { get; private set; }
        public float SlowLeft { get; private set; }
        public float CastLeft { get; private set; }
        public float CastTotal { get; private set; }
        public string CastName { get; private set; }
        public bool IsStunned => StunLeft > 0f;
        public bool IsCasting => CastLeft > 0f;
        public float SpeedMult => SlowLeft > 0f ? 0.5f : 1f;
        private System.Action _castDone;

        public void BeginCast(string name, float seconds, System.Action done)
        {
            CastName = name;
            CastTotal = CastLeft = seconds;
            _castDone = done;
        }

        private void CancelCast()
        {
            CastLeft = 0f;
            _castDone = null;
        }

        /// <summary>Cuts off a cast in progress. False if there was nothing to cut off.</summary>
        public bool Interrupt()
        {
            if (!IsAlive || !IsCasting) return false;
            CancelCast();
            OnInterrupted();
            return true;
        }

        protected virtual void OnInterrupted() => Stun(1.5f);

        public void Stun(float seconds)
        {
            if (!IsAlive || IsBoss) return;
            StunLeft = Mathf.Max(StunLeft, seconds);
            CancelCast();
        }

        public void Slow(float seconds)
        {
            if (IsAlive) SlowLeft = Mathf.Max(SlowLeft, seconds);
        }

        /// <summary>Shoves away from a point; a negative distance pulls towards it.</summary>
        public void Knockback(Vector3 from, float metres)
        {
            if (!IsAlive || IsBoss) return;
            var away = transform.position - from;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) return;
            if (metres < 0f) metres = -Mathf.Min(-metres, away.magnitude - 1.5f);
            var step = away.normalized * metres;
            var agent = GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null && agent.isOnNavMesh) agent.Move(step); // stays on the walkable ground
            else transform.position += step;
        }
        public virtual float DamageTakenMultiplier => 1f;
        public Vector3 TargetCenter => transform.position + Vector3.up * CenterHeight;

        private bool _died;
        private Renderer[] _renderers;
        private Color[] _origColors;
        private float _flashUntil;
        private MaterialPropertyBlock _mpb;

        protected virtual void OnEnable()
        {
            if (!ActiveTargets.Contains(this)) ActiveTargets.Add(this);
        }

        protected virtual void OnDisable()
        {
            ActiveTargets.Remove(this);
        }

        protected virtual void OnDestroy()
        {
            ActiveTargets.Remove(this);
        }

        protected void CacheRenderers()
        {
            _renderers = GetComponentsInChildren<Renderer>(true);
            _origColors = new Color[_renderers.Length];
            _mpb = new MaterialPropertyBlock();
            for (int i = 0; i < _renderers.Length; i++)
            {
                var r = _renderers[i];
                if (r != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty("_BaseColor"))
                    _origColors[i] = r.sharedMaterial.GetColor("_BaseColor");
                else if (r != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty("_Color"))
                    _origColors[i] = r.sharedMaterial.GetColor("_Color");
                else
                    _origColors[i] = Color.white;
            }
        }

        protected virtual void Update()
        {
            StunLeft = Mathf.Max(0f, StunLeft - Time.deltaTime);
            SlowLeft = Mathf.Max(0f, SlowLeft - Time.deltaTime);
            var loop = EterniusGameLoop.Instance;
            if (CastLeft > 0f && IsAlive && (loop == null || loop.State == RunState.Running))
            {
                CastLeft = Mathf.Max(0f, CastLeft - Time.deltaTime);
                if (CastLeft <= 0f)
                {
                    var done = _castDone;
                    _castDone = null;
                    done?.Invoke();
                }
            }
            if (_flashUntil > 0f && Time.time >= _flashUntil)
            {
                _flashUntil = 0f;
                ClearFlash();
            }
        }

        public virtual void TakeDamage(float rawAmount)
        {
            if (!IsAlive || rawAmount <= 0f) return;

            bool isWeakPoint = DamageTakenMultiplier > 1.05f;
            float critChance = 0.15f + EterniusTalents.CritChanceBonus + EterniusShrinesAndElites.ActiveShrineCritBonus;
            bool isCrit = !isWeakPoint && Random.value < critChance;
            float critMult = 1.5f + EterniusTalents.CritDamageBonus;
            float dmg = rawAmount * EterniusTalents.DamageMult * EterniusShrinesAndElites.ActiveShrineDamageMult * DamageTakenMultiplier * (isCrit ? critMult : 1f);
            Hp = Mathf.Max(0f, Hp - dmg);
            TriggerFlash();
            EterniusAudio.Instance?.PlayHit();
            AnyTargetDamaged?.Invoke(this, rawAmount, dmg, isCrit, isWeakPoint);

            if (Hp <= 0f)
            {
                _died = true;
                ActiveTargets.Remove(this);
                OnDied();
            }
        }

        private void TriggerFlash()
        {
            if (_renderers == null) CacheRenderers();
            _flashUntil = Time.time + 0.11f;
            for (int i = 0; i < _renderers.Length; i++)
            {
                var r = _renderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor("_EmissionColor", new Color(1.4f, 0.9f, 0.6f));
                r.SetPropertyBlock(_mpb);
            }
        }

        private void ClearFlash()
        {
            if (_renderers == null) return;
            for (int i = 0; i < _renderers.Length; i++)
            {
                var r = _renderers[i];
                if (r == null) continue;
                r.SetPropertyBlock(null);
            }
        }

        protected virtual void OnDied()
        {
            AnyTargetDied?.Invoke(this);
            EterniusGameLoop.Instance?.AddRewards(XpReward, CoinReward, false);
        }

        public static void PruneNulls()
        {
            for (int i = ActiveTargets.Count - 1; i >= 0; i--)
            {
                if (ActiveTargets[i] == null || !ActiveTargets[i].IsAlive)
                    ActiveTargets.RemoveAt(i);
            }
        }
    }
}
