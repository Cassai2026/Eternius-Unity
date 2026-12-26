using System.Collections.Generic;
using Eternius.Core;
using UnityEngine;

namespace Eternius.Gameplay
{
    // Weapon & gear pieces on the hero's body. Switched off: equipped items are only shown on the equipment page.
    public class EterniusHeroGearVisuals : MonoBehaviour
    {
        private static readonly bool ShowOnBody = false;
        private GameObject _modelRoot;
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private readonly List<Material> _mats = new List<Material>();
        private Transform _orbitCharm;

        public void Init(GameObject modelRoot)
        {
            _modelRoot = modelRoot;
            RefreshVisuals();
        }

        public static Transform FindBonePublic(Transform root, params string[] names) => FindBone(root, names);

        public void RefreshVisuals()
        {
            ClearVisuals();
            if (_modelRoot != null) EterniusClasses.GiveWeapon(_modelRoot, EterniusHeroController.Instance?.ActiveHeroData, EterniusSaveSystem.GetEquippedWeapon(EterniusGameLoop.Instance?.ItemsDb)?.model);
            if (_modelRoot == null || !ShowOnBody) return;

            var save = EterniusSaveSystem.Current;
            string weaponId = save.equippedWeaponId ?? "plain";
            var gear = save.equippedGearBySlot;

            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material MakeMat(Color baseCol, Color emi)
            {
                var m = new Material(shader) { color = baseCol };
                if (emi.maxColorComponent > 0.01f && m.HasProperty("_EmissionColor"))
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", emi);
                }
                _mats.Add(m);
                return m;
            }

            // Weapon visual on right hand bone (real CC0 KayKit 3D blade/axe/staff when available)
            var hero = EterniusHeroController.Instance;
            var catalog = hero != null ? hero.catalog : null;
            bool floats = hero != null && hero.Floats;
            var hand = FindBone(_modelRoot.transform, "RightHand", "Hand_R", "mixamorig:RightHand") ?? transform;
            bool useLocal = hand != transform;
            var wGo = new GameObject($"EquippedWeapon_{weaponId}");
            wGo.transform.SetParent(hand, false);
            wGo.transform.localPosition = useLocal ? new Vector3(0.03f, 0.12f, 0.02f) : new Vector3(0.55f, 1.08f, 0.35f);
            wGo.transform.localRotation = useLocal ? Quaternion.Euler(75f, 0f, -15f) : Quaternion.Euler(0f, 0f, 15f);
            if (hero != null && EterniusBodies.IsDamaged(hero.ActiveHeroData?.id)) wGo.SetActive(false); // a dragon holds no sword
            if (floats)
            {
                wGo.transform.localScale = Vector3.one / 1.85f; // her model is scaled up
                wGo.transform.localPosition /= 1.85f;
                if (weaponId == "plain") wGo.SetActive(false); // she casts with her hands
            }

            GameObject kkWeap = null;
            if (catalog != null)
            {
                if (weaponId.Contains("staff") || weaponId.Contains("lance"))
                    kkWeap = catalog.GetPrefab("Packs/KayKitSkeletons/Skeleton_Staff.gltf");
                else if (weaponId.Contains("cleaver") || weaponId.Contains("axe"))
                    kkWeap = catalog.GetPrefab("Packs/KayKitSkeletons/Skeleton_Axe.gltf");
                else
                    kkWeap = catalog.GetPrefab("Packs/KayKitSkeletons/Skeleton_Blade.gltf");
            }

            if (kkWeap != null)
            {
                var inst = Instantiate(kkWeap, wGo.transform);
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localScale = Vector3.one * (weaponId == "plain" ? 0.68f : 0.85f);
                if (weaponId != "plain")
                {
                    Color wCol = weaponId.Contains("void") || weaponId.Contains("scythe") ? new Color(0.68f, 0.32f, 1f)
                        : weaponId.Contains("ember") || weaponId.Contains("fire") ? new Color(1f, 0.45f, 0.18f)
                        : new Color(1f, 0.84f, 0.32f);
                    EterniusVFX.AttachAmbientAura(wGo.transform, wCol, 0.25f, 6f);
                }
            }
            else if (weaponId != "plain")
            {
                Color wCol = weaponId.Contains("void") || weaponId.Contains("scythe") ? new Color(0.68f, 0.32f, 1f)
                    : weaponId.Contains("ember") || weaponId.Contains("fire") ? new Color(1f, 0.45f, 0.18f)
                    : new Color(1f, 0.84f, 0.32f);
                var wMat = MakeMat(wCol, wCol * 1.4f);
                AddPiece(wGo.transform, PrimitiveType.Cube, new Vector3(0f, 0.45f, 0f), Vector3.zero, new Vector3(0.11f, 0.92f, 0.05f), wMat);
                AddPiece(wGo.transform, PrimitiveType.Cube, Vector3.zero, Vector3.zero, new Vector3(0.32f, 0.07f, 0.10f), MakeMat(new Color(0.85f, 0.72f, 0.32f), Color.black));
            }
            _spawned.Add(wGo);

            if (gear == null) return;

            // Head circlet / helm glow
            if (gear.TryGetValue("Head", out string headId) && !string.IsNullOrEmpty(headId))
            {
                var head = FindBone(_modelRoot.transform, "Head", "mixamorig:Head") ?? transform;
                bool useHeadLocal = head != transform;
                var hGo = new GameObject($"EquippedHead_{headId}");
                hGo.transform.SetParent(head, false);
                hGo.transform.localPosition = useHeadLocal ? new Vector3(0f, 0.18f, 0f) : new Vector3(0f, 1.88f, 0f);
                var mat = MakeMat(new Color(1f, 0.85f, 0.34f), new Color(1f, 0.78f, 0.25f) * 1.2f);
                AddPiece(hGo.transform, PrimitiveType.Cylinder, Vector3.zero, Vector3.zero, new Vector3(0.38f, 0.05f, 0.38f), mat);
                _spawned.Add(hGo);
            }

            // Body pauldron accent
            if (gear.TryGetValue("Body", out string bodyId) && !string.IsNullOrEmpty(bodyId))
            {
                var spine = FindBone(_modelRoot.transform, "Spine2", "UpperChest", "Spine1") ?? transform;
                bool useBodyLocal = spine != transform;
                var bGo = new GameObject($"EquippedBody_{bodyId}");
                bGo.transform.SetParent(spine, false);
                bGo.transform.localPosition = useBodyLocal ? Vector3.zero : new Vector3(0f, 1.32f, 0f);
                var mat = MakeMat(new Color(0.52f, 0.76f, 1f), new Color(0.38f, 0.65f, 1f) * 1.1f);
                AddPiece(bGo.transform, PrimitiveType.Sphere, new Vector3(-0.32f, 0.14f, 0f), Vector3.zero, new Vector3(0.22f, 0.16f, 0.22f), mat);
                AddPiece(bGo.transform, PrimitiveType.Sphere, new Vector3(0.32f, 0.14f, 0f), Vector3.zero, new Vector3(0.22f, 0.16f, 0.22f), mat);
                _spawned.Add(bGo);
            }

            // Feet glowing trail rings
            if (gear.TryGetValue("Feet", out string feetId) && !string.IsNullOrEmpty(feetId))
            {
                var fGo = new GameObject($"EquippedFeet_{feetId}");
                fGo.transform.SetParent(transform, false);
                fGo.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                var mat = MakeMat(new Color(0.45f, 1f, 0.78f), new Color(0.35f, 1f, 0.72f) * 1.3f);
                AddPiece(fGo.transform, PrimitiveType.Cylinder, Vector3.zero, Vector3.zero, new Vector3(0.95f, 0.02f, 0.95f), mat);
                _spawned.Add(fGo);
            }

            // Orbiting Charm crystal
            if (gear.TryGetValue("Charm", out string charmId) && !string.IsNullOrEmpty(charmId))
            {
                var cGo = new GameObject($"EquippedCharm_{charmId}");
                cGo.transform.SetParent(transform, false);
                cGo.transform.localPosition = new Vector3(0.65f, 1.48f, -0.25f);
                var mat = MakeMat(new Color(0.95f, 0.45f, 1f), new Color(0.92f, 0.35f, 1f) * 1.8f);
                AddPiece(cGo.transform, PrimitiveType.Cube, Vector3.zero, new Vector3(45f, 45f, 0f), Vector3.one * 0.18f, mat);
                _orbitCharm = cGo.transform;
                _spawned.Add(cGo);
            }
        }

        private void Update()
        {
            if (_orbitCharm != null)
            {
                float a = Time.time * 2.2f;
                _orbitCharm.localPosition = new Vector3(Mathf.Cos(a) * 0.85f, 1.45f + Mathf.Sin(Time.time * 3f) * 0.14f, Mathf.Sin(a) * 0.85f);
                _orbitCharm.Rotate(Vector3.up, 110f * Time.deltaTime, Space.World);
            }
        }

        private static Transform FindBone(Transform root, params string[] names)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                foreach (var n in names)
                {
                    if (t.name.Equals(n, System.StringComparison.OrdinalIgnoreCase) || t.name.EndsWith(":" + n, System.StringComparison.OrdinalIgnoreCase))
                        return t;
                }
            }
            return null;
        }

        private static void AddPiece(Transform parent, PrimitiveType type, Vector3 pos, Vector3 rot, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(rot);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private void ClearVisuals()
        {
            _orbitCharm = null;
            foreach (var g in _spawned) if (g != null) Destroy(g);
            _spawned.Clear();
            foreach (var m in _mats) if (m != null) Destroy(m);
            _mats.Clear();
        }

        private void OnDestroy()
        {
            ClearVisuals();
        }
    }
}
