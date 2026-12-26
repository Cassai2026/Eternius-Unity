using UnityEngine;

namespace Eternius.Gameplay
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class EterniusChestInteractable : MonoBehaviour
    {
        public static event System.Action<EterniusChestInteractable> ChestOpened;

        public bool Rare;
        public bool Opened { get; private set; }

        private Transform _trim;
        private Transform _lid;

        private void Start()
        {
            _trim = transform.Find("ChestTrim");
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name.ToLowerInvariant().Contains("lid")) { _lid = t; break; }
            }
        }

        private void Update()
        {
            if (Opened) return;
            var hero = EterniusHeroController.Instance;
            if (hero != null && Vector3.Distance(transform.position, hero.transform.position) <= 2.4f)
                Open();
        }

        public void Open()
        {
            if (Opened) return;
            Opened = true;

            if (_lid != null)
            {
                _lid.localRotation = Quaternion.Euler(-65f, 0f, 0f);
            }
            else if (_trim != null)
            {
                _trim.localPosition += new Vector3(0f, 0.22f, -0.18f);
                _trim.localRotation = Quaternion.Euler(-48f, 0f, 0f);
            }

            EterniusVFX.SpawnNovaBurst(transform.position + Vector3.up * 0.6f, 3.2f, Rare ? new Color(0.82f, 0.45f, 1f) : new Color(1f, 0.84f, 0.30f));
            EterniusAudio.Instance?.PlayChest();
            EterniusWorldAudio.PlayChestCreak();
            EterniusGameLoop.Instance?.HealScaled(20f);
            EterniusGameLoop.Instance?.AddRewards(30, Rare ? 60 : 25, true);
            if (name.Contains("_Gear_")) EterniusRewards.FromHiddenChest(name);
            else if (Rare) EterniusRewards.FromRareChest();
            ChestOpened?.Invoke(this);
        }
    }
}
