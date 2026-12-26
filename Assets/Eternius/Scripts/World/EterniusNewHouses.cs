using Eternius.Core;
using UnityEngine;

namespace Eternius.World
{
    /// <summary>Stands the new Tripo buildings where the old orange-roofed houses were, in every level
    /// and the open world. Their front is +z, the same as the old ones.</summary>
    public static class EterniusNewHouses
    {
        /// <summary>Which new building takes an old one's place, and how wide it is in metres.</summary>
        public static bool Swap(string oldPath, int variant, out string model, out float width)
        {
            (model, width) = oldPath switch
            {
                "Models/Village/cottage.glb" => (variant % 2 == 0 ? "et_potion_shop" : "et_inn", 7.6f),
                "Models/Village/manor.glb" => ("et_auction_house", 8f),
                "Models/Village/smithy.glb" => ("et_forge", 7.6f),
                "Models/Village/temple.glb" => ("et_cathedral", 9f),
                "Models/Village/tower.glb" => ("et_wall_tower", 7.5f),
                _ => (null, 0f),
            };
            return model != null;
        }

        /// <summary>A small home for village rows, so neighbours differ.</summary>
        public static string Home(int variant) => (variant % 3) switch { 0 => "et_potion_shop", 1 => "et_inn", _ => "et_forge" };

        /// <summary>Puts a new building under <paramref name="holder"/>. Returns false (nothing changed) if the model is missing.</summary>
        public static bool Place(Transform holder, EterniusAssetCatalog catalog, string model, float width)
        {
            var prefab = catalog != null ? catalog.GetPrefab($"Models/Tripo/{model}.glb") : null;
            if (prefab == null) return false;
            var go = Object.Instantiate(prefab);
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) { Object.Destroy(go); return false; }
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            float scale = width / Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.z));
            go.name = model;
            go.transform.SetParent(holder, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localScale *= scale;
            EterniusTown.Lift(go, model == "et_wall_tower" ? 0.7f : 0.25f);
            return true;
        }
    }
}
