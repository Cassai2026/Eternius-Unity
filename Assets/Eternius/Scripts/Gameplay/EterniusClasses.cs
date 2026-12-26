using System.Collections.Generic;
using Eternius.Core;
using Eternius.Data;
using UnityEngine;

namespace Eternius.Gameplay
{
    /// <summary>The classes a player picks from (Warrior, Mage, Ranger, Cleric), what they hold, and the gods they
    /// work towards: Lilieth at level 10, each other god by beating it.</summary>
    public static class EterniusClasses
    {
        public const int LiliethLevel = 10;

        public static bool Earned(string id, HeroesDatabase db)
        {
            var save = EterniusSaveSystem.Current;
            if (id == "lilieth") return save.level >= LiliethLevel;
            if (id != "prime") return save.clearedGateIds.Contains(id);
            if (db?.heroes == null) return false;
            foreach (var h in db.heroes)
                if (!h.isClass && h.id != "prime" && !Earned(h.id, db)) return false;
            return true;
        }

        public static string HowTo(HeroData h) => h.id == "lilieth" ? $"Reach level {LiliethLevel} to earn her"
            : h.id == "prime" ? "Earn every other power first" : $"Beat {h.displayName} to earn this power";

        /// <summary>The god the player has chosen to turn into, or null.</summary>
        public static HeroData Power(HeroesDatabase db)
        {
            string id = EterniusSaveSystem.Current.chosenPower;
            if (string.IsNullOrEmpty(id) || db?.heroes == null || !Earned(id, db)) return null;
            return db.heroes.Find(h => h.id == id && !h.isClass);
        }

        // ---- how a class looks until it has a model of its own ----

        public static void Dress(GameObject body, HeroData who)
        {
            if (body == null || who == null || !who.isClass) return;
            var catalog = EterniusHeroController.Instance?.catalog;
            if (catalog != null && catalog.GetPrefab(EterniusBodies.HeroModel(who.id)) != null) return; // a body of its own: no stand-in to dress
            string path = who.skinnedModelPath ?? "";
            if (path.Contains("/Tripo/")) // those stand about a metre tall
            {
                body.transform.localScale = Vector3.one * 1.75f;
                Eternius.World.EterniusTown.Lift(body, 0.25f);
            }
            if (path.EndsWith("maria.glb"))
                EterniusBodies.Tint(body, who.id == "class_ranger" ? new Color(0.42f, 0.55f, 0.32f) : new Color(0.55f, 0.42f, 0.85f), 0.85f);
        }

        /// <summary>Each class comes as a man and a woman; everyone else has the one body.</summary>
        public static string Look(string id) => id != null && id.StartsWith("class_") ? id + (EterniusSaveSystem.Current.figure == "female" ? "_female" : "_male") : id;

        public static void SetFigure(string figure)
        {
            EterniusSaveSystem.Current.figure = figure;
            EterniusSaveSystem.Save();
        }

        /// <summary>A weapon made for one class cannot be used by another; the shop's own suit everyone.</summary>
        public static bool CanUse(ShopWeaponItem w)
        {
            if (string.IsNullOrEmpty(w.fits)) return true;
            var who = EterniusGameLoop.Instance?.GetHeroData(EterniusSessionConfig.ActiveHeroId);
            return who != null && who.weapon == w.fits;
        }

        // how long each is, how far up it is held, and whether the model was made point down
        private static (float tall, float grip, bool flip) Fit(string model) => model switch
        {
            "bow" or "ornate_bow" => (1.45f, 0.5f, false),
            "magic_bow" => (1.55f, 0.5f, false),
            "staff" => (1.85f, 0.66f, false),
            "skull_staff" or "flaming_staff" or "electric_trident" => (1.75f, 0.48f, false),
            "winged_sword" => (1.25f, 0.17f, true),
            "flaming_greatsword" => (1.45f, 0.13f, true),
            "eternius_last_blade" => (1.35f, 0.17f, false),
            "magic_hammer" => (0.95f, 0.15f, false),
            "wooden_club" => (0.85f, 0.14f, false),
            _ => (1.1f, 0.16f, false),
        };

        public static void GiveWeapon(GameObject body, HeroData who, string won = null)
        {
            if (who == null || !who.isClass) return;
            string starter = who.weapon switch { "Sword" => "medieval_sword", "Mace" => "wooden_club", "Bow" => "bow", _ => "staff" };
            string model = string.IsNullOrEmpty(won) ? starter : won;
            var mark = body.transform.Find("ClassWeapon");
            if (mark != null)
            {
                if (mark.childCount > 0 && mark.GetChild(0).name == model) return; // already in the hand
                foreach (var t in body.GetComponentsInChildren<Transform>(true))
                    if (t != null && t.name.StartsWith("Held_")) { t.gameObject.SetActive(false); t.name = "Old"; Object.Destroy(t.gameObject); }
                mark.name = "Old";
                Object.Destroy(mark.gameObject);
            }
            mark = new GameObject("ClassWeapon").transform;
            mark.SetParent(body.transform, false);
            new GameObject(model).transform.SetParent(mark, false);

            // two of the stand-in bodies have a weapon modelled into the hand
            var catalog = EterniusHeroController.Instance?.catalog;
            string path = who.skinnedModelPath ?? "";
            bool own = catalog != null && catalog.GetPrefab(EterniusBodies.HeroModel(who.id)) != null;
            if (!own && (path.EndsWith("paladin.glb") || path.Contains("rune_priest"))) return;

            bool bow = who.weapon == "Bow";
            var hand = EterniusHeroGearVisuals.FindBonePublic(body.transform, bow ? "LeftHand" : "RightHand");
            if (hand == null) return;
            var held = new GameObject("Held_" + who.weapon).transform;
            held.SetParent(hand, false);
            float size = Mathf.Max(0.0001f, hand.lossyScale.y);
            held.localScale = Vector3.one / size;
            var turn = Palm(body, hand);
            held.localRotation = turn;
            held.localPosition = turn * new Vector3(0f, 0.09f, 0.03f) / size;
            if (bow) held.gameObject.AddComponent<EterniusBowArm>().Init(body.transform);
            else if (who.weapon == "Sword" || who.weapon == "Mace") held.gameObject.AddComponent<EterniusBladeArm>().Init(body.transform);
            else if (who.weapon == "Staff") held.gameObject.AddComponent<EterniusHeldUpright>().Lean = 9f;

            var made = catalog != null ? catalog.GetPrefab($"Models/Tripo/et_weapon_{model}.glb") : null;
            if (made != null)
            {
                // the models stand a metre tall on their end; a bow's string has to face the archer
                var fit = Fit(model);
                var item = Object.Instantiate(made, held).transform;
                item.localScale = Vector3.one * fit.tall;
                item.localRotation = Quaternion.LookRotation(fit.flip ? Vector3.up : Vector3.down, fit.flip ? Vector3.back : Vector3.forward);
                item.localPosition = new Vector3(0f, bow ? -0.12f : who.weapon == "Staff" ? 0.06f : 0f, fit.flip ? (1f - fit.grip) * fit.tall : -fit.grip * fit.tall);
                if (model == "magic_bow") item.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.forward); // made facing the other way
                foreach (var c in item.GetComponentsInChildren<Collider>()) Object.Destroy(c);
                return;
            }
            if (bow) Bow(held);
            else if (who.weapon == "Staff") Staff(held);
        }

        // Weapons are placed for a hand whose Y runs along the fingers and whose Z faces the way the body does.
        // The class heroes' hands are turned every which way, so the difference is read from their standing pose. How far
        // each one's palms are turned there, from forward (0) to facing the body (90), was measured by Tools/lend_moves.py.
        private static float PalmTurn(string look) => look switch
        {
            "class_cleric_male" => 13f, "class_cleric_female" => 106f, "class_mage_male" => 61f, "class_mage_female" => 16f,
            "class_ranger_male" => 28f, "class_ranger_female" => 77f, "class_warrior_male" => 98f, "class_warrior_female" => 104f,
            _ => 90f,
        };

        internal static Quaternion Palm(GameObject body, Transform hand)
        {
            if (hand.name.Contains(":")) return Quaternion.identity;
            foreach (var skin in body.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                int h = System.Array.IndexOf(skin.bones, hand), arm = System.Array.IndexOf(skin.bones, hand.parent);
                if (h < 0 || arm < 0) continue;
                var binds = skin.sharedMesh.bindposes;
                Matrix4x4 at = binds[h].inverse, from = binds[arm].inverse;
                Vector3 along = ((Vector3)(at.GetColumn(3) - from.GetColumn(3))).normalized;
                var stands = Quaternion.LookRotation(at.GetColumn(2), at.GetColumn(1));
                float turned = PalmTurn(Look(EterniusSaveSystem.Current.selectedHeroId)) * Mathf.Deg2Rad;
                var thumb = Vector3.right * (Mathf.Sign(at.GetColumn(3).x) * Mathf.Cos(turned)) + Vector3.forward * Mathf.Sin(turned);
                return Quaternion.Inverse(stands) * Quaternion.LookRotation(Vector3.ProjectOnPlane(thumb, along), along);
            }
            return Quaternion.identity;
        }

        private static Material _wood, _string, _glow, _metal;

        private static Material Paint(ref Material m, Color colour, bool glows = false)
        {
            if (m != null) return m;
            m = new Material(Shader.Find(glows ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", colour);
            return m;
        }

        private static Transform Rod(Transform parent, Vector3 a, Vector3 b, float thick, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = (a + b) * 0.5f;
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
            go.transform.localScale = new Vector3(thick, (b - a).magnitude * 0.5f, thick);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }

        private static Mesh _point;

        // A flat, four-sided steel point, widest just in front of the shaft.
        private static Mesh ArrowPoint()
        {
            if (_point != null) return _point;
            Vector3 tip = new Vector3(0f, 0f, 0.17f), back = Vector3.zero;
            var rim = new[] { new Vector3(0.038f, 0f, 0.035f), new Vector3(0f, 0.014f, 0.035f), new Vector3(-0.038f, 0f, 0.035f), new Vector3(0f, -0.014f, 0.035f) };
            var v = new List<Vector3>();
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = rim[i], b = rim[(i + 1) % 4];
                v.AddRange(new[] { a, b, tip, b, a, back });
            }
            var order = new int[v.Count];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            _point = new Mesh { name = "ArrowPoint" };
            _point.SetVertices(v);
            _point.SetTriangles(order, 0);
            _point.RecalculateNormals();
            return _point;
        }

        // A bent bow with a string, held across the hand.
        private static void Bow(Transform held)
        {
            var wood = Paint(ref _wood, new Color(0.30f, 0.17f, 0.08f));
            Vector3 At(float t) => new Vector3(0f, -0.34f * t * t + 0.05f, t * 0.72f);
            const int parts = 10;
            for (int i = 0; i < parts; i++)
            {
                float a = -1f + 2f * i / parts, b = -1f + 2f * (i + 1) / parts;
                Rod(held, At(a), At(b), Mathf.Lerp(0.045f, 0.022f, Mathf.Abs(a + b) * 0.5f), wood);
            }
            Rod(held, At(-1f), At(1f), 0.008f, Paint(ref _string, new Color(0.85f, 0.82f, 0.72f)));
        }

        // A long staff with a crystal held in a fork at the top.
        private static void Staff(Transform held)
        {
            var wood = Paint(ref _wood, new Color(0.30f, 0.17f, 0.08f));
            Rod(held, new Vector3(0f, 0f, -0.75f), new Vector3(0f, 0f, 0.85f), 0.045f, wood);
            for (int i = 0; i < 3; i++)
            {
                Vector3 out_ = Quaternion.Euler(0f, 0f, i * 120f) * Vector3.up * 0.09f;
                Rod(held, new Vector3(0f, 0f, 0.82f), new Vector3(out_.x, out_.y, 0.95f), 0.025f, wood);
                Rod(held, new Vector3(out_.x, out_.y, 0.95f), new Vector3(out_.x * 0.6f, out_.y * 0.6f, 1.1f), 0.018f, wood);
            }
            var gem = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            Object.Destroy(gem.GetComponent<Collider>());
            gem.SetParent(held, false);
            gem.localPosition = new Vector3(0f, 0f, 1f);
            gem.localRotation = Quaternion.Euler(45f, 35f, 0f);
            gem.localScale = new Vector3(0.08f, 0.08f, 0.08f);
            gem.GetComponent<Renderer>().sharedMaterial = Paint(ref _glow, new Color(1.5f, 0.7f, 2.8f), true);
        }

        /// <summary>A shaft, a head and feathers, with a thin line of air behind it.</summary>
        public static void DressArrow(Transform shot, Vector3 way)
        {
            shot.localScale = Vector3.one;
            shot.rotation = Quaternion.LookRotation(way);
            ArrowBody(shot);
            var trail = shot.gameObject.AddComponent<TrailRenderer>();
            trail.time = 0.14f;
            trail.startWidth = 0.05f;
            trail.endWidth = 0f;
            trail.sharedMaterial = EterniusVFX.GlowMaterial();
            trail.startColor = new Color(0.9f, 0.95f, 0.85f, 0.45f);
            trail.endColor = new Color(0.9f, 0.95f, 0.85f, 0f);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public static void ArrowBody(Transform shot)
        {
            Rod(shot, new Vector3(0f, 0f, -0.45f), new Vector3(0f, 0f, 0.4f), 0.028f, Paint(ref _wood, new Color(0.30f, 0.17f, 0.08f)));
            var metal = Paint(ref _metal, new Color(0.36f, 0.38f, 0.42f));
            var point = new GameObject("Point", typeof(MeshFilter), typeof(MeshRenderer));
            point.transform.SetParent(shot, false);
            point.transform.localPosition = new Vector3(0f, 0f, 0.38f);
            point.GetComponent<MeshFilter>().sharedMesh = ArrowPoint();
            point.GetComponent<MeshRenderer>().sharedMaterial = metal;
            var feather = Paint(ref _string, new Color(0.85f, 0.82f, 0.72f));
            for (int i = 0; i < 3; i++)
            {
                Vector3 out_ = Quaternion.Euler(0f, 0f, i * 120f) * Vector3.up * 0.06f;
                Rod(shot, new Vector3(0f, 0f, -0.26f), new Vector3(out_.x, out_.y, -0.44f), 0.018f, feather);
            }
        }

        // ---- the picture in the corner ----

        private static readonly Dictionary<string, Texture2D> Badges = new Dictionary<string, Texture2D>();

        public static Sprite Badge(HeroData who)
        {
            var tex = Resources.Load<Texture2D>("Portraits/portrait_" + Look(who.id)) ?? BadgePicture(who.id);
            return tex == null ? null : Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }

        /// <summary>A coloured badge with the class's weapon on it, for as long as there is no portrait.</summary>
        public static Texture2D BadgePicture(string id)
        {
            if (Badges.TryGetValue(id, out var done) && done != null) return done;
            // each weapon is a few strokes: from, to, thickness
            (Color ground, float[] s) = id switch
            {
                "class_warrior" => (new Color(0.55f, 0.18f, 0.12f), new[] { .5f,.28f,.5f,.86f,.05f, .34f,.32f,.66f,.32f,.035f, .5f,.16f,.5f,.3f,.03f }),
                "class_mage" => (new Color(0.32f, 0.12f, 0.58f), new[] { .34f,.12f,.56f,.64f,.026f, .56f,.64f,.48f,.76f,.02f, .48f,.76f,.56f,.86f,.016f, .56f,.64f,.7f,.72f,.02f, .7f,.72f,.7f,.84f,.016f, .6f,.76f,.62f,.8f,.05f }),
                "class_ranger" => (new Color(0.16f, 0.36f, 0.14f), new[] { .36f,.16f,.6f,.32f,.03f, .6f,.32f,.66f,.5f,.035f, .66f,.5f,.6f,.68f,.035f, .6f,.68f,.36f,.84f,.03f, .36f,.16f,.36f,.84f,.01f, .22f,.5f,.8f,.5f,.018f }),
                "class_cleric" => (new Color(0.52f, 0.38f, 0.10f), new[] { .5f,.14f,.5f,.62f,.03f, .5f,.7f,.5f,.76f,.13f }),
                _ => (Color.clear, null),
            };
            if (s == null) return null;
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
                    float from = Vector2.Distance(p, new Vector2(0.5f, 0.5f));
                    var c = ground * Mathf.Lerp(1.35f, 0.45f, from * 2f);
                    float ink = 0f;
                    for (int i = 0; i < s.Length; i += 5)
                    {
                        Vector2 a = new Vector2(s[i], s[i + 1]), b = new Vector2(s[i + 2], s[i + 3]);
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude);
                        ink = Mathf.Max(ink, Mathf.Clamp01((s[i + 4] - Vector2.Distance(p, a + (b - a) * t)) * size * 0.5f + 0.5f));
                    }
                    c = Color.Lerp(c, new Color(0.96f, 0.90f, 0.74f), ink);
                    c.a = Mathf.Clamp01((0.5f - from) * size * 0.5f);
                    px[y * size + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply();
            Badges[id] = tex;
            return tex;
        }
    }
}
