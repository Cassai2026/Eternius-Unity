using System.Collections.Generic;
using Eternius.Core;
using UnityEngine;

namespace Eternius.Gameplay
{
    /// <summary>Gear is won: always something the first time a boss falls, sometimes after that, and sometimes from a
    /// rare chest. Weapons are always for the class being played.</summary>
    public static class EterniusRewards
    {
        public class Item
        {
            public string Id, Name, Rarity, Slot;
            public int Level;
            public bool PutOn;
        }

        /// <summary>What the boss of this run gave, for the victory page.</summary>
        public static Item Won { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Reset()
        {
            Won = null;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= Forget;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += Forget;
        }

        private static void Forget(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => Won = null;

        public static Color Colour(string rarity) => rarity switch
        {
            "Legendary" => new Color(1f, 0.68f, 0.22f),
            "Epic" => new Color(0.80f, 0.50f, 1f),
            "Rare" => new Color(0.45f, 0.75f, 1f),
            _ => new Color(0.90f, 0.88f, 0.82f),
        };

        public static void FromBoss(bool firstTime)
        {
            if (firstTime || Random.value < 0.4f) Won = Give(true);
        }

        public static void FromRareChest()
        {
            if (Random.value < 0.3f) Give(false);
        }

        /// <summary>The gear chest in a hidden room always pays the first time you find it, and half the time after that.</summary>
        public static void FromHiddenChest(string chest)
        {
            string key = EterniusSessionConfig.ActiveLevelIndex + ":" + chest;
            var found = EterniusSaveSystem.Current.foundSecrets;
            if (found.Contains(key) && Random.value > 0.5f) return;
            if (!found.Contains(key)) found.Add(key);
            Give(false, true);
        }

        private static Item Give(bool boss, bool hidden = false)
        {
            var game = EterniusGameLoop.Instance;
            var db = game?.ItemsDb;
            if (db == null) return null;
            int level = game.Level;
            var weapons = new List<Item>();
            var armour = new List<Item>();
            if (boss && db.shopWeapons != null)
                foreach (var w in db.shopWeapons)
                    if (w.reward && w.requiredLevel <= level && !EterniusSaveSystem.IsOwned(w.id) && EterniusClasses.CanUse(w))
                        weapons.Add(new Item { Id = w.id, Name = w.name, Rarity = w.rarity, Level = w.requiredLevel });
            if (db.shopGear != null)
                foreach (var g in db.shopGear)
                    if (g.requiredLevel <= level && g.found == hidden && !EterniusSaveSystem.IsOwned(g.id))
                        armour.Add(new Item { Id = g.id, Name = g.name, Rarity = g.rarity, Slot = g.slot, Level = g.requiredLevel });

            if (hidden && armour.Count == 0) return Give(false); // every hidden piece for this level is already yours
            var from = weapons.Count > 0 && (armour.Count == 0 || Random.value < 0.6f) ? weapons : armour;
            if (from.Count == 0)
            {
                game.AddRewards(0, 150); // nothing left to win at this level
                return null;
            }
            from.Sort((a, b) => a.Level.CompareTo(b.Level)); // the plainest first, so there is always something better to come
            var item = from == weapons ? from[0] : hidden ? from[from.Count - 1 - Random.Range(0, Mathf.Min(3, from.Count))] : from[Random.Range(0, Mathf.Min(4, from.Count))];

            var save = EterniusSaveSystem.Current;
            save.ownedIds.Add(item.Id);
            if (item.Slot == null)
            {
                // put it on if it beats what is in the hand; a shop weapon the player chose stays
                var now = EterniusSaveSystem.GetEquippedWeapon(db);
                item.PutOn = now == null || now.id == "plain" || (now.reward && now.requiredLevel < item.Level);
                if (item.PutOn) EterniusSaveSystem.EquipWeapon(item.Id);
            }
            else if (!save.equippedGearBySlot.TryGetValue(item.Slot, out string worn) || string.IsNullOrEmpty(worn))
            {
                item.PutOn = true;
                EterniusSaveSystem.EquipGear(item.Slot, item.Id);
            }
            EterniusSaveSystem.Save();
            game.NotifyGearChanged();
            game.ShowBanner($"You {(hidden ? "found" : "won")} {item.Name}!  ({item.Rarity})", 4f);
            return item;
        }
    }
}
