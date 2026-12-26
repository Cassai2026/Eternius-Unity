using UnityEngine;

namespace Eternius.Core
{
    /// <summary>
    /// How heroes and monsters grow. The top level is "maxLevel" in heroes_and_abilities.json.
    /// Up to level 20 a hero's extra damage is matched by monster health, so those levels play as they always did.
    /// After that monsters grow faster and hit harder, to keep pace with the hero's extra talent points.
    /// </summary>
    public static class EterniusLevels
    {
        public const int DefaultMax = 99;
        private const int Early = 20;

        // About a level for each dungeon the first time through, then slower and slower towards the top.
        public static int XpToNext(int level) => 200 + level * 110 + level * level * 3;

        /// <summary>Later levels pay more: each one adds a tenth.</summary>
        public static int XpFor(int xp, int levelIndex) => Mathf.RoundToInt(xp * (1f + 0.1f * Mathf.Max(0, levelIndex)));

        public static float HeroDamage(int level) => 1f + 0.02f * (level - 1);
        public static float MonsterHealth(int level) => 1f + 0.02f * (Mathf.Min(level, Early) - 1) + 0.1f * Mathf.Max(0, level - Early);

        /// <summary>How much harder monsters hit. Fixed-size heals grow by the same amount.</summary>
        public static float MonsterHit(int level) => 1f + 0.04f * Mathf.Max(0, level - Early);
    }
}
