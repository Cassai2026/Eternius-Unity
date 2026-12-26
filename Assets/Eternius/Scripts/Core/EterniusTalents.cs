using UnityEngine;

namespace Eternius.Core
{
    public readonly struct TalentDef
    {
        public readonly string id;
        public readonly string name;
        public readonly string desc;
        public readonly int maxRank;

        public TalentDef(string id, string name, string desc, int maxRank = 5)
        {
            this.id = id;
            this.name = name;
            this.desc = desc;
            this.maxRank = maxRank;
        }
    }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class EterniusTalents
    {
        // the ranks add up to 99: one point a level, and every point has somewhere to go
        public static readonly TalentDef[] All =
        {
            new TalentDef("might", "Blade Mastery", "+8% total damage per rank", 20),
            new TalentDef("precision", "Keen Edge", "+4% crit chance & +10% crit damage per rank", 15),
            new TalentDef("vitality", "Iron Heart", "+25 Max Health per rank", 32),
            new TalentDef("leech", "Soul Siphon", "+3 Health healed on every kill per rank", 15),
            new TalentDef("aegis", "Warden's Ward", "-5% incoming damage per rank", 7),
            new TalentDef("arcana", "Font of Mana", "+20 Max Mana & +2.5/s regen per rank", 10),
        };

        public static float DamageMult => 1f + EterniusSaveSystem.GetTalentRank("might") * 0.08f;
        public static float CritChanceBonus => EterniusSaveSystem.GetTalentRank("precision") * 0.04f;
        public static float CritDamageBonus => EterniusSaveSystem.GetTalentRank("precision") * 0.10f;
        public static float BonusMaxHp => EterniusSaveSystem.GetTalentRank("vitality") * 25f;
        public static float KillHealBonus => EterniusSaveSystem.GetTalentRank("leech") * 3f;
        public static float DamageTakenMult => Mathf.Max(0.65f, 1f - EterniusSaveSystem.GetTalentRank("aegis") * 0.05f);
        public static float BonusMaxMana => EterniusSaveSystem.GetTalentRank("arcana") * 20f;
        public static float BonusManaRegen => EterniusSaveSystem.GetTalentRank("arcana") * 2.5f;
    }
}
