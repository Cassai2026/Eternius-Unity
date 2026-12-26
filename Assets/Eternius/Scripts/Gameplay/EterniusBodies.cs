using UnityEngine;

namespace Eternius.Gameplay
{
    /// <summary>Some stiff home-made monsters have no skeleton, so they borrow an
    /// animated body instead. Heroes and bosses always keep their own look.</summary>
    public static class EterniusBodies
    {
        /// <summary>The hero's own animated model (made in Tripo), if there is one.</summary>
        public static string HeroModel(string id) => $"Models/Heroes/et_hero_{EterniusClasses.Look(id)}.glb";

        /// <summary>The body a boss wears. The original fourteen levels keep the look they always had; every newer level
        /// has the god's dark version, once there is one.</summary>
        public static string BossModel(Eternius.Core.EterniusAssetCatalog catalog, string id)
        {
            string dark = DarkModel(id);
            bool plain = OriginalLevel && catalog != null && catalog.GetPrefab(HeroModel(id)) != null; // Odin has no other body
            return !plain && catalog != null && catalog.GetPrefab(dark) != null ? dark : HeroModel(id);
        }

        /// <summary>True on the first fourteen levels as they were first made, which keep their old look.</summary>
        public static bool OriginalLevel
        {
            get
            {
                string file = System.IO.Path.GetFileNameWithoutExtension(Eternius.Core.EterniusSessionConfig.ActiveLevelFile ?? "");
                return !file.EndsWith("_v2") && file.Length > 8 && int.TryParse(file.Substring(6, 2), out int n) && n <= 14;
            }
        }

        // low animals would be stretched into giants if they were made as tall as a person
        private static float MonsterHeight(string name, float usual) => name switch
        {
            "reef_crocodile" => 0.95f, "glacier_bear" => 1.75f, "magma_boar" => 1.35f, "thunder_ram" => 1.55f,
            "rift_panther" => 1.25f, "dune_jackal" => 1.3f,
            "slag_brute" or "storm_hulk" or "frostbound_warden" or "tomb_sentinel" or "tide_raider" or "void_reaver" => 1.8f,
            _ => usual,
        };

        /// <summary>How big a god stands as a boss: the dark ones tower over their own monsters.</summary>
        public static float BossScale(string model) => model.StartsWith("Models/Bosses/") ? 4.2f : 2.9f;

        public static string DarkModel(string id) => $"Models/Bosses/et_boss_{(id == "horus" ? "odin" : id == "morrigan" ? "hecate" : id)}.glb"; // two are still filed under their old names


        private const string Folder = "Models/Characters/";

        public static string ForMonster(string kind) => kind switch
        {
            "imp" => Folder + "demon.glb",
            "golem" => Folder + "maw.glb",
            "wolf" => "Models/Beasts/wolf.glb", // Quaternius, CC0
            _ => null,
        };

        /// <summary>Brings a borrowed model to the right size.</summary>
        /// <summary>The Tripo body for a monster, once one has been brought in, and how tall it stands.</summary>
        public static bool TryTripo(Eternius.Core.EterniusAssetCatalog catalog, string kind, out GameObject prefab, out float height, string preferredBody = null)
        {
            // some kinds have more than one body; take whichever has been brought in, at random unless named
            (string[] names, float tall) = kind switch
            {
                "wraith" => (new[] { "wraith" }, 2f), "seer" => (new[] { "seer" }, 2f), "imp" => (new[] { "imp" }, 1.35f),
                "brute" => (new[] { "brute", "fire_brute" }, 2.3f), "golem" => (new[] { "frost_golem", "tree_beast", "crystal_tortoise" }, 2.6f),
                "champion" => (new[] { "minotaur" }, 2.5f), "wolf" => (new[] { "wolf", "hound" }, 1.6f),
                "treant_thin" => (new[] { "monster_treant_thin", "monster_treant_thin_autumn" }, 2.5f),
                "treant_stump" => (new[] { "monster_treant_stump", "monster_treant_stump_autumn" }, 2.1f),
                "spider" => (new[] { "spider" }, 1.1f), "drake" => (new[] { "drake", "lava_lizard" }, 2.1f), _ => (null, 0f),
            };
            height = tall > 0.1f ? tall : 2.3f;
            prefab = null;
            if (catalog == null) return false;
            if (!string.IsNullOrEmpty(preferredBody))
            {
                prefab = catalog.GetPrefab($"Models/Tripo/et_{preferredBody}_anim.glb") ?? catalog.GetPrefab($"Models/Tripo/et_{preferredBody}.glb");
                if (prefab != null) return true;
                prefab = catalog.GetPrefab($"Models/Monsters/et_mon_{preferredBody}.glb");
                if (prefab != null) { height = MonsterHeight(preferredBody, height); return true; }
            }
            if (names == null) return false;
            var found = new System.Collections.Generic.List<GameObject>();
            foreach (var name in names)
            {
                // the ones that bend badly have only a still body; those hop and rock instead
                var body = catalog.GetPrefab($"Models/Tripo/et_{name}_anim.glb") ?? catalog.GetPrefab($"Models/Tripo/et_{name}.glb");
                if (body != null) found.Add(body);
            }
            if (found.Count > 0) prefab = found[Random.Range(0, found.Count)];
            return prefab != null;
        }

        public static float ModelScale(string kind) => kind == "wolf" ? 0.45f : 1f;

        public static Color MonsterTint(string kind) => kind switch
        {
            "imp" => new Color(1f, 0.55f, 0.45f),
            "golem" => new Color(0.66f, 0.68f, 0.72f),
            _ => Color.white,
        };

        public const string Dragon = "Models/Beasts/dragon.glb";

        /// <summary>The home-made models for these three have no body, so the rigged dragon stands in.</summary>
        public static bool IsDamaged(string id) => id == "vritra" || id == "apep" || id == "jormungandr";

        /// <summary>Sizes and colours the dragon. Its flying animation lifts it well above its
        /// origin, so it is sunk back down until it hovers at the height asked for.</summary>
        public static void DressDragon(GameObject body, string id, float scale, float hover)
        {
            body.transform.localScale = Vector3.one * scale;
            body.transform.localPosition = new Vector3(0f, hover - 2.34f * scale, 0f);
            Color colour = id == "jormungandr" ? new Color(0.8f, 2.2f, 1f)
                : id == "apep" ? new Color(2.2f, 0.6f, 0.45f)
                : new Color(2.6f, 2.7f, 3.1f); // Vritra is white
            foreach (var r in body.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.materials)
                    if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", colour);
        }

        public static void Tint(GameObject body, Color colour, float strength)
        {
            if (body == null || colour == Color.white) return;
            Color tint = Color.Lerp(Color.white, colour, strength);
            // one coloured copy of each material is shared by every monster of that colour
            foreach (var r in body.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    var key = (mats[i], tint);
                    if (!_tinted.TryGetValue(key, out var m) || m == null)
                    {
                        m = new Material(mats[i]);
                        foreach (var property in TintProperties)
                            if (m.HasProperty(property))
                            {
                                m.SetColor(property, m.GetColor(property) * tint);
                                break;
                            }
                        _tinted[key] = m;
                    }
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
        }

        private static readonly string[] TintProperties = { "_BaseColor", "baseColorFactor", "_Color" };
        private static readonly System.Collections.Generic.Dictionary<(Material, Color), Material> _tinted = new System.Collections.Generic.Dictionary<(Material, Color), Material>();
    }
}
