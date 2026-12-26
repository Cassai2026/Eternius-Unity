using Eternius.Core;
using UnityEngine;

namespace Eternius.Gameplay
{
    /// <summary>Four powers every hero has, on top of their own three.</summary>
    public partial class EterniusHeroController
    {
        public float ChainCd { get; private set; }
        public float FrostCd { get; private set; }
        public float MeteorCd { get; private set; }
        public float MendCd { get; private set; }

        private void UpdateExtraAbilities()
        {
            ChainCd = Mathf.Max(0f, ChainCd - Time.deltaTime);
            FrostCd = Mathf.Max(0f, FrostCd - Time.deltaTime);
            MeteorCd = Mathf.Max(0f, MeteorCd - Time.deltaTime);
            MendCd = Mathf.Max(0f, MendCd - Time.deltaTime);
        }

        private bool Ready(float cooldown, float mana)
        {
            return gameLoop != null && gameLoop.State == RunState.Running && cooldown <= 0f && gameLoop.SpendMana(mana);
        }

        /// <summary>Dash the given way, if it is ready.</summary>
        public void Dash(Vector3 direction)
        {
            if (DashCd > 0f || direction.sqrMagnitude < 0.01f) return;
            DashCd = 0.68f;
            _dashLeft = 0.22f;
            _invulnLeft = 0.35f;
            _dashDir = direction.normalized;
            audioPlayer?.PlayDash();
        }

        /// <summary>Lightning that jumps across up to four monsters.</summary>
        public void CastChain()
        {
            if (Locked == null || !Locked.IsAlive || Vector3.Distance(transform.position, Locked.transform.position) > 18f) Locked = FindBestTarget(18f, -1f);
            var first = Locked;
            if (first == null || Vector3.Distance(transform.position, first.transform.position) > 18f) return;
            if (!Ready(ChainCd, 22f)) return;
            ChainCd = 7f;
            _faceUntil = Time.time + 0.6f;
            FaceLocked();
            Cast("cast_volley");

            var near = new System.Collections.Generic.List<EterniusCombatTarget>(EterniusCombatTarget.ActiveTargets);
            var at = first.transform.position;
            near.RemoveAll(t => t == null || !t.IsAlive || Vector3.Distance(t.transform.position, at) > 9f);
            near.Sort((a, b) => Vector3.Distance(at, a.transform.position).CompareTo(Vector3.Distance(at, b.transform.position)));
            float damage = 60f;
            for (int i = 0; i < near.Count && i < 4; i++, damage *= 0.8f)
            {
                EterniusSpellFx.Lightning(near[i].transform.position, new Color(0.45f, 0.75f, 1f));
                near[i].TakeDamage(damage * DamageMult);
            }
            audioPlayer?.PlayBolt();
        }

        /// <summary>Freezes everything close by.</summary>
        public void CastFrost()
        {
            if (!Ready(FrostCd, 25f)) return;
            FrostCd = 12f;
            Cast("cast_burst");
            var ice = new Color(0.55f, 0.90f, 1f);
            ControlInRadius(7f, 1.5f, 4f, 0f);
            DamageInRadius(7f, 24f * DamageMult);
            SpawnExpandingRing(transform.position + Vector3.up * 0.3f, 7f, ice, 0.45f);
            EterniusVFX.SpawnNovaBurst(transform.position + Vector3.up * 0.35f, 7f, ice);
            audioPlayer?.PlayNova();
        }

        /// <summary>Fire from above on the target, or just ahead when there is none.</summary>
        public void CastMeteor()
        {
            if (Locked == null || !Locked.IsAlive || Vector3.Distance(transform.position, Locked.transform.position) > 20f) Locked = FindBestTarget(20f, -1f);
            Vector3 at = Locked != null ? Locked.transform.position : transform.position + transform.forward * 6f;
            if (Vector3.Distance(transform.position, at) > 20f) return;
            if (!Ready(MeteorCd, 35f)) return;
            MeteorCd = 14f;
            _faceUntil = Time.time + 0.6f;
            FaceLocked();
            Cast("cast_sky");
            var fire = new Color(1f, 0.45f, 0.12f);
            var hit = new System.Collections.Generic.List<EterniusCombatTarget>(EterniusCombatTarget.ActiveTargets);
            foreach (var t in hit)
                if (t != null && t.IsAlive && Vector3.Distance(t.transform.position, at) <= 5f)
                    t.TakeDamage(70f * DamageMult);
            EterniusSpellFx.Lightning(at, fire);
            EterniusSpellFx.Explosion(at + Vector3.up * 0.6f, 4.5f, fire);
            SpawnExpandingRing(at + Vector3.up * 0.3f, 5f, fire, 0.5f);
            audioPlayer?.PlayNova();
        }

        /// <summary>Heals the hero.</summary>
        public void CastMend()
        {
            if (gameLoop == null || gameLoop.Hp >= gameLoop.MaxHp - 0.5f || !Ready(MendCd, 30f)) return;
            MendCd = 18f;
            Cast("cast_lift");
            gameLoop.HealPlayer(gameLoop.MaxHp * 0.35f);
            var green = new Color(0.45f, 1f, 0.6f);
            EterniusSpellFx.Motes(transform, green);
            SpawnExpandingRing(transform.position + Vector3.up * 0.3f, 3f, green, 0.4f);
            audioPlayer?.PlayPickup();
        }
    }
}
