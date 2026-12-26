using System.Collections.Generic;
using UnityEngine;

namespace Eternius.Gameplay
{
    /// <summary>Which monsters belong on which level, which body each one wears there, and how that body is coloured.
    /// Packs, waves, dark wells and guardians' summons all draw from here, so nothing turns up out of place.</summary>
    public static class EterniusMobs
    {
        public enum Place { Any, Forest, Water, Desert, Fire, Cold, Storm, Sky, Shadow, Cave }

        /// <summary>The number of the level being played, or 0 outside one.</summary>
        public static int Level;

        public static Place Here => Of(Level);

        public static Place Of(int level) => level switch
        {
            1 or 11 or 16 or 21 or 32 => Place.Forest,
            2 or 17 or 25 or 33 => Place.Water,
            3 or 12 or 18 or 27 => Place.Desert,
            4 or 6 or 10 or 15 or 31 => Place.Fire,
            7 or 19 or 22 or 23 => Place.Cold,
            8 or 30 => Place.Storm,
            9 or 13 or 26 => Place.Sky,
            5 or 14 or 20 or 24 or 29 => Place.Shadow,
            28 => Place.Cave,
            _ => Place.Any,
        };

        /// <summary>The monsters of a place. Wraiths live only in shadow, and never beside anything made of ice.</summary>
        public static string[] Kinds(Place place) => place switch
        {
            Place.Water when New => new[] { "drake", "seer", "wraith", "wolf", "brute" },
            Place.Desert when New => new[] { "seer", "wraith", "wolf", "brute", "spider" },
            Place.Fire when New => new[] { "imp", "wraith", "wolf", "drake", "seer", "brute" },
            Place.Cold when New => new[] { "wraith", "wolf", "seer", "brute", "golem" },
            Place.Storm when New => new[] { "wraith", "wolf", "seer", "brute", "drake" },
            Place.Sky when New => new[] { "seer", "wraith", "wolf", "drake", "brute" },
            Place.Shadow when New => new[] { "wraith", "seer", "wolf", "imp", "brute" },
            Place.Forest => new[] { "wolf", "spider", "treant_thin", "treant_stump" },
            Place.Water => new[] { "drake", "spider", "golem" },
            Place.Desert => new[] { "seer", "spider", "imp", "brute" },
            Place.Fire => new[] { "imp", "drake", "brute", "golem" },
            Place.Cold => new[] { "wolf", "golem", "brute" },
            Place.Storm => new[] { "drake", "golem", "brute" },
            Place.Sky => new[] { "seer", "drake", "imp" },
            Place.Shadow => new[] { "wraith", "seer", "imp" },
            Place.Cave => new[] { "spider", "golem", "imp", "brute" },
            _ => new[] { "imp", "seer", "spider", "wolf", "brute", "drake" },
        };

        private static bool New => Level > 0 && !EterniusBodies.OriginalLevel;

        /// <summary>Something from this level for a well or a guardian to call up.</summary>
        public static string Summon()
        {
            var kinds = Kinds(Here);
            return kinds[Random.Range(0, kinds.Length)];
        }

        /// <summary>The tree creatures borrow the numbers of an ordinary monster.</summary>
        public static string Stats(string kind) => kind == "treant_thin" ? "wolf" : kind == "treant_stump" ? "brute" : kind;

        /// <summary>The body a monster wears here: ice golems only in the cold, fire lizards only by the lava.</summary>
        public static string Body(string kind)
        {
            var place = Here;
            if (place == Place.Any) return null;
            if (New && Themed(place, kind) is string own) return own;
            bool cold = place == Place.Cold, fire = place == Place.Fire;
            return kind switch
            {
                "golem" => cold ? "frost_golem" : fire ? "tree_beast" : "crystal_tortoise",
                "wolf" => cold ? "wolf" : "hound",
                "brute" => fire ? "fire_brute" : "brute",
                "drake" => fire ? "lava_lizard" : "drake",
                _ => null,
            };
        }

        // the creatures made for each kind of place, on the new levels
        private static string Themed(Place place, string kind) => (place, kind) switch
        {
            (Place.Fire, "seer") => "ash_priest", (Place.Fire, "wraith") => "ember_husk",
            (Place.Fire, "brute") => "slag_brute", (Place.Fire, "wolf") => "magma_boar",
            (Place.Water, "seer") => "coral_oracle", (Place.Water, "wraith") => "drowned_sailor",
            (Place.Water, "brute") => "tide_raider", (Place.Water, "wolf") => "reef_crocodile",
            (Place.Desert, "seer") => "dune_mummy_mage", (Place.Desert, "wraith") => "scarab_raider",
            (Place.Desert, "brute") => "tomb_sentinel", (Place.Desert, "wolf") => "dune_jackal",
            (Place.Cold, "seer") => "rime_shaman", (Place.Cold, "wraith") => "icicle_stalker",
            (Place.Cold, "brute") => "frostbound_warden", (Place.Cold, "wolf") => "glacier_bear",
            (Place.Storm or Place.Sky, "seer") => "storm_caller", (Place.Storm or Place.Sky, "wraith") => "gale_talon",
            (Place.Storm or Place.Sky, "brute") => "storm_hulk", (Place.Storm or Place.Sky, "wolf") => "thunder_ram",
            (Place.Shadow, "seer") => "starless_acolyte", (Place.Shadow, "wraith") => "hollow_watcher",
            (Place.Shadow, "brute") => "void_reaver", (Place.Shadow, "wolf") => "rift_panther",
            _ => null,
        };

        private static string Title(string body) => System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(body.Replace('_', ' '));

        /// <summary>What to call that body, or null to keep the ordinary name.</summary>
        public static string Name(string kind) => New && Themed(Here, kind) is string own ? Title(own) : Body(kind) switch
        {
            "frost_golem" => "Frost Golem",
            "tree_beast" => "Ember Beast",
            "crystal_tortoise" => "Crystal Tortoise",
            "hound" => "Grave Hound",
            "wolf" => "Frost Wolf",
            "fire_brute" => "Fire Brute",
            "lava_lizard" => "Lava Lizard",
            _ => null,
        };

        // The open world has no level, so it goes back to the general mix.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Watch()
        {
            Level = 0;
            UnityEngine.SceneManagement.SceneManager.sceneUnloaded -= Forget;
            UnityEngine.SceneManagement.SceneManager.sceneUnloaded += Forget;
        }

        private static void Forget(UnityEngine.SceneManagement.Scene scene)
        {
            if (EterniusStageManager.Instance == null) Level = 0;
        }

        // The bodies were painted very dark and count as metal, so in the levels they went nearly black.
        // Each is lifted by its own amount; the ice golem is paled from its hard plastic blue.
        private static Color Lift(string body)
        {
            if (body == "boss") return new Color(1.9f, 1.9f, 1.9f);
            if (body.Contains("hollow_watcher") || body.Contains("void_reaver") || body.Contains("starless")) return new Color(1.7f, 1.7f, 1.7f);
            if (body.StartsWith("et_mon_")) return new Color(1.2f, 1.2f, 1.2f);
            if (body.Contains("wraith")) return new Color(1.55f, 1.55f, 1.8f);
            if (body.Contains("spider")) return new Color(1.5f, 1.5f, 1.55f);
            if (body.Contains("frost_golem")) return new Color(2.3f, 1.3f, 0.92f);
            if (body.Contains("tree_beast")) return new Color(1.6f, 1.45f, 1.35f);
            if (body.Contains("fire_brute")) return new Color(1.55f, 1.4f, 1.35f);
            if (body.Contains("wolf")) return new Color(1.2f, 1.2f, 1.2f);
            if (body.Contains("seer") || body.Contains("treant")) return new Color(1.25f, 1.25f, 1.25f);
            return new Color(1.4f, 1.4f, 1.4f);
        }

        private static readonly Dictionary<Material, Material> Lifted = new Dictionary<Material, Material>();

        public static void Colour(GameObject model, string body)
        {
            var lift = Lift(body);
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var from = mats[i];
                    if (from == null || !from.HasProperty("baseColorFactor")) continue;
                    if (!Lifted.TryGetValue(from, out var to) || to == null)
                    {
                        to = new Material(from);
                        to.SetColor("baseColorFactor", from.GetColor("baseColorFactor") * lift);
                        if (to.HasProperty("metallicFactor")) to.SetFloat("metallicFactor", 0.2f);
                        Lifted[from] = to;
                    }
                    mats[i] = to;
                }
                r.sharedMaterials = mats;
            }
        }
    }
}
