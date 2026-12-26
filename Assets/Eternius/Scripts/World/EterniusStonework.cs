using Eternius.Core;
using UnityEngine;

namespace Eternius.World
{
    /// <summary>The "wall" and "tomb" scenery pieces are plain grey blocks. This dresses each one in
    /// the stone village kit instead. The original stays for its collider; only its picture goes.</summary>
    public static class EterniusStonework
    {
        private const string Kit = "Packs/World/Village/";

        public static int Dress(Transform props, EterniusAssetCatalog catalog)
        {
            if (props == null || catalog == null || catalog.GetPrefab(Kit + "Wall_UnevenBrick_Straight.gltf") == null) return 0;
            int done = 0;
            foreach (Transform piece in props)
            {
                bool wall = piece.name.StartsWith("wall_"), tomb = piece.name.StartsWith("tomb_");
                if (!wall && !tomb) continue;
                if (piece.Find("Stonework") != null || !LocalBounds(piece, out var box)) continue;
                var old = piece.GetComponentsInChildren<Renderer>(true);

                var root = new GameObject("Stonework").transform;
                root.SetParent(piece, false);
                root.localPosition = new Vector3(box.center.x, box.min.y, box.center.z);
                if (wall) Wall(root, catalog, box.size, done);
                else House(root, catalog, box.size);
                foreach (var r in old) r.enabled = false;
                done++;
            }
            return done;
        }

        // a run of stone bays, faced on both sides, with a window or arch here and there
        private static void Wall(Transform root, EterniusAssetCatalog c, Vector3 size, int seed)
        {
            bool alongX = size.x >= size.z;
            float width = alongX ? size.x : size.z;
            if (!alongX) root.localRotation = Quaternion.Euler(0f, 90f, 0f);
            int n = Mathf.Max(1, Mathf.RoundToInt(width / 2f));
            var scale = new Vector3(width / (2f * n), size.y / 3f, 1f);
            for (int i = 0; i < n; i++)
            {
                float x = -width / 2f + (i + 0.5f) * width / n;
                bool window = (i + seed) % 3 == 1;
                foreach (float face in new[] { 0f, 180f })
                {
                    var at = new Vector3(x, 0f, face == 0f ? 0.12f : -0.12f);
                    Put(root, c, window ? "Wall_UnevenBrick_Window_Wide_Round" : "Wall_UnevenBrick_Straight", at, face, scale);
                    if (window) Put(root, c, "Window_Wide_Round1", at, face, scale);
                }
                if (i == 0) Put(root, c, "Corner_Exterior_Brick", new Vector3(-width / 2f, 0f, 0f), 0f, new Vector3(1f, scale.y, 1f));
                if (i == n - 1) Put(root, c, "Corner_Exterior_Brick", new Vector3(width / 2f, 0f, 0f), 0f, new Vector3(1f, scale.y, 1f));
            }
        }

        // a small stone house under a tiled roof, filling the same footprint
        private static void House(Transform root, EterniusAssetCatalog c, Vector3 size)
        {
            var whole = new GameObject("House").transform;
            whole.SetParent(root, false);
            int variant = Mathf.Abs(Mathf.RoundToInt(root.position.x + root.position.z));
            if (EterniusNewHouses.Place(whole, c, EterniusNewHouses.Home(variant), Mathf.Max(size.x, size.z) * 1.1f)) return;
            // built 4 m square and 3 m to the eaves, then fitted to the block it replaces
            whole.localScale = new Vector3(size.x / 4f, size.y / 4.8f, size.z / 4f);
            foreach (float yaw in new[] { 0f, 90f, 180f, 270f })
            {
                var turn = Quaternion.Euler(0f, yaw, 0f);
                for (int i = 0; i < 2; i++)
                {
                    var at = turn * new Vector3(-1f + i * 2f, 0f, 2f);
                    bool door = yaw == 0f && i == 0, window = !door && (i == 1 && yaw != 180f);
                    Put(whole, c, door ? "Wall_UnevenBrick_Door_Round" : window ? "Wall_UnevenBrick_Window_Wide_Round" : "Wall_UnevenBrick_Straight", at, yaw, Vector3.one);
                    if (door) Put(whole, c, "Door_1_Round", at, yaw, Vector3.one);
                    if (window) Put(whole, c, "Window_Wide_Round1", at, yaw, Vector3.one);
                }
                Put(whole, c, "Corner_Exterior_Brick", turn * new Vector3(2f, 0f, 2f), 0f, Vector3.one);
            }
            Put(whole, c, "Roof_RoundTiles_4x4", new Vector3(0f, 3f, 0f), 0f, Vector3.one);
            Put(whole, c, "Roof_Front_Brick4", new Vector3(0f, 3f, 2f), 0f, Vector3.one);
            Put(whole, c, "Roof_Front_Brick4", new Vector3(0f, 3f, -2f), 180f, Vector3.one);
        }

        private static void Put(Transform parent, EterniusAssetCatalog c, string name, Vector3 at, float yaw, Vector3 scale)
        {
            var prefab = c.GetPrefab(Kit + name + ".gltf");
            if (prefab == null) return;
            var go = Object.Instantiate(prefab, parent);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * prefab.transform.localRotation;
            go.transform.localScale = Vector3.Scale(prefab.transform.localScale, scale);
        }

        // the size of the piece as it was modelled, whichever way it has been turned
        private static bool LocalBounds(Transform piece, out Bounds box)
        {
            box = default;
            bool any = false;
            foreach (var filter in piece.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null) continue;
                var m = piece.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                var b = filter.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var p = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                    if (!any) { box = new Bounds(p, Vector3.zero); any = true; }
                    else box.Encapsulate(p);
                }
            }
            return any;
        }
    }
}
