using Eternius.Core;
using UnityEngine;

namespace Eternius.World
{
    /// <summary>Scenery saved in the Level 1 scene that must vanish when another level is loaded into it.</summary>
    public class EterniusLevelOnly : MonoBehaviour
    {
        public int levelIndex;

        private void Awake()
        {
            EterniusSessionConfig.EnsureInitialized();
            if (EterniusSessionConfig.ActiveLevelIndex != levelIndex) gameObject.SetActive(false);
        }
    }
}
