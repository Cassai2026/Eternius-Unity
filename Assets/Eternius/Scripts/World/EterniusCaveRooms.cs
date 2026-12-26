using System.Collections.Generic;
using Eternius.Core;
using Eternius.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace Eternius.World
{
    internal abstract class CaveRoomFeature
    {
        public abstract void Build(EterniusCaveLevel cave, EterniusAssetCatalog catalog);
        public virtual void Tick(float dt) { }
        public virtual void OnBossSpawned(EterniusBoss boss) { }
        public virtual void OnPhase2(EterniusBoss boss) { }
        public virtual void TipScales(int side, float duration) { }
    }

    // =========================================================================
    // LEVEL 18: Anubis — Hall of the Last Weighing ("scales")
    // =========================================================================
    internal sealed class ScalesRoom : CaveRoomFeature
    {
        private EterniusCaveLevel _cave;
        private Transform _beam;
        private Transform _leftPan;
        private Transform _rightPan;
        private Material _leftPanCoreMat;
        private Material _rightPanCoreMat;
        private readonly List<Transform> _sandMotes = new List<Transform>();
        private readonly List<Light> _bowlLights = new List<Light>();
        private readonly List<ParticleSystem> _bowlFlames = new List<ParticleSystem>();
        private readonly List<Material> _bowlCoreMats = new List<Material>();
        private Material _goldBeamMat;
        private Light _daisLight;

        private float _sandSpeed = 2.2f;
        private float _beamAngle;
        private float _beamFrom;
        private float _beamTarget;
        private float _beamElapsed;
        private float _beamDuration = 1f;
        private int _tipSide;
        private Vector3 _fulcrum;
        private const float HalfBeam = 8.6f;

        private static readonly Color Turquoise = new Color(0.227f, 0.839f, 0.816f); // #3ad6d0
        private static readonly Color Violet = new Color(0.627f, 0.361f, 1f);        // #a05cff
        private static readonly Color GoldGlow = new Color(1.45f, 1.15f, 0.45f);

        public override void Build(EterniusCaveLevel cave, EterniusAssetCatalog catalog)
        {
            _cave = cave;
            var darkStone = cave.SurfaceLit(catalog, "tile", new Color(0.18f, 0.14f, 0.09f), 0.22f, 0.5f);
            var warmStone = cave.SurfaceLit(catalog, "sand", new Color(0.42f, 0.31f, 0.14f), 0.16f, 0.6f);
            var goldMetal = cave.Lit(null, null, new Color(0.88f, 0.68f, 0.24f), 0.62f);
            if (goldMetal.HasProperty("_Metallic")) goldMetal.SetFloat("_Metallic", 0.72f);

            BuildCorridor(darkStone, warmStone, goldMetal);
            BuildPillarsAndBowls(darkStone, goldMetal);
            BuildFloorMarkings();
            BuildSandThreads();
            BuildDaisAndScales(darkStone, goldMetal, catalog);
        }

        private void BuildCorridor(Material darkStone, Material wallStone, Material goldMetal)
        {
            float hw = _cave.EntryWidth * 0.5f;
            float zSouth = -_cave.Radius - _cave.EntryLength;
            float zNorth = -_cave.Radius;
            float h = 2.4f;

            // Single-sided inward-facing corridor side walls so orbiting camera is never occluded
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            void WallQuad(Vector3 bl, Vector3 br, Vector3 tr, Vector3 tl, Vector3 inward)
            {
                int n = verts.Count;
                verts.Add(bl); verts.Add(br); verts.Add(tr); verts.Add(tl);
                float len = Vector3.Distance(bl, br) / 6f;
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(len, 0f)); uvs.Add(new Vector2(len, h / 6f)); uvs.Add(new Vector2(0f, h / 6f));
                if (Vector3.Dot(Vector3.Cross(br - bl, tr - bl), inward) >= 0f)
                    tris.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
                else
                    tris.AddRange(new[] { n, n + 2, n + 1, n, n + 3, n + 2 });
            }
            float wx = hw + 0.4f;
            WallQuad(new Vector3(-wx, 0f, zSouth), new Vector3(-wx, 0f, zNorth), new Vector3(-wx, h, zNorth), new Vector3(-wx, h, zSouth), Vector3.right);
            WallQuad(new Vector3(wx, 0f, zNorth), new Vector3(wx, 0f, zSouth), new Vector3(wx, h, zSouth), new Vector3(wx, h, zNorth), Vector3.left);
            var corrWalls = _cave.Solid("CorridorWalls", verts, uvs, tris, wallStone, false);
            corrWalls.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Dark temple pillars lining the corridor + doorway arch lintel
            var stoneBoxes = new EterniusBoxes();
            var goldBoxes = new EterniusBoxes();
            for (int i = 0; i < 4; i++)
            {
                float z = Mathf.Lerp(zSouth + 1.5f, zNorth - 0.8f, i / 3f);
                foreach (float side in new[] { -1f, 1f })
                {
                    float x = side * (hw + 0.7f);
                    stoneBoxes.Box(new Vector3(x, 1.1f, z), new Vector3(1.2f, 2.2f, 1.2f), Quaternion.identity);
                    goldBoxes.Box(new Vector3(x, 2.35f, z), new Vector3(1.5f, 0.38f, 1.5f), Quaternion.identity);
                    goldBoxes.Box(new Vector3(x, 0.3f, z), new Vector3(1.45f, 0.6f, 1.45f), Quaternion.identity);
                }
            }
            // Grand doorway lintel at hall threshold

            AttachBoxes(stoneBoxes, "CorridorPillars", darkStone);
            AttachBoxes(goldBoxes, "CorridorTrim", goldMetal);
        }

        private void BuildPillarsAndBowls(Material darkStone, Material goldMetal)
        {
            const int sides = 8;
            float cornerR = (_cave.Radius + 0.8f) / Mathf.Cos(Mathf.PI / 8f);
            var stoneBoxes = new EterniusBoxes();
            var goldBoxes = new EterniusBoxes();
            var root = new GameObject("TempleFrame").transform;
            root.SetParent(_cave.transform, false);

            // Eight huge square pillars: 4 m wide, 24 m tall at the 8 corners
            for (int i = 0; i < sides; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / sides;
                var pos = new Vector3(Mathf.Cos(a) * cornerR, 0f, Mathf.Sin(a) * cornerR);
                var rot = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
                stoneBoxes.Box(pos + Vector3.up * 12f, new Vector3(4.0f, 24f, 4.0f), rot);
                stoneBoxes.Box(pos + Vector3.up * 0.9f, new Vector3(4.8f, 1.8f, 4.8f), rot);
                goldBoxes.Box(pos + Vector3.up * 23.8f, new Vector3(4.9f, 0.9f, 4.9f), rot);
                goldBoxes.Box(pos + Vector3.up * 1.9f, new Vector3(4.5f, 0.35f, 4.5f), rot);
                goldBoxes.Box(pos + Vector3.up * 12f, new Vector3(4.25f, 0.45f, 4.25f), rot);

                var colGo = new GameObject($"PillarCol_{i}");
                colGo.transform.SetParent(root, false);
                colGo.transform.SetPositionAndRotation(pos + Vector3.up * 4f, rot);
                colGo.AddComponent<BoxCollider>().size = new Vector3(4.2f, 8f, 4.2f);
            }

            // Turquoise fire bowls between the pillars (two flanking the south entrance)
            var bowlSpots = new List<Vector3>();
            for (int i = 0; i < sides; i++)
            {
                if (i == 5) // south side: flank the corridor doorway
                {
                    bowlSpots.Add(new Vector3(-7.2f, 0f, -(_cave.Radius - 2.2f)));
                    bowlSpots.Add(new Vector3(7.2f, 0f, -(_cave.Radius - 2.2f)));
                    continue;
                }
                float midA = (i + 1f) * Mathf.PI * 2f / sides;
                float r = _cave.Radius - 2.2f;
                bowlSpots.Add(new Vector3(Mathf.Cos(midA) * r, 0f, Mathf.Sin(midA) * r));
            }

            for (int i = 0; i < bowlSpots.Count; i++)
            {
                var p = bowlSpots[i];
                stoneBoxes.Box(p + Vector3.up * 1.0f, new Vector3(1.8f, 2.0f, 1.8f), Quaternion.identity);
                goldBoxes.Box(p + Vector3.up * 2.15f, new Vector3(2.3f, 0.36f, 2.3f), Quaternion.Euler(0f, 45f, 0f));

                var coreMat = _cave.Unlit(Turquoise * 2.0f);
                _bowlCoreMats.Add(coreMat);
                var core = _cave.Shape(PrimitiveType.Cylinder, $"BowlFireCore_{i}", coreMat, root);
                core.localPosition = p + Vector3.up * 2.38f;
                core.localScale = new Vector3(1.5f, 0.08f, 1.5f);

                var flameHost = new GameObject($"FireBowl_{i}").transform;
                flameHost.SetParent(root, false);
                flameHost.localPosition = p + Vector3.up * 2.48f;
                EterniusVFX.AttachTorchFlame(flameHost, Vector3.zero, true, 17f, Turquoise);
                var ps = flameHost.GetComponentInChildren<ParticleSystem>();
                if (ps != null) _bowlFlames.Add(ps);
                var lt = flameHost.GetComponentInChildren<Light>();
                if (lt != null)
                {
                    lt.intensity = 14f;
                    var fl = lt.GetComponent<EterniusLightFlicker>();
                    if (fl != null) { fl.BaseIntensity = 14f; fl.Amplitude = 2.4f; }
                    _bowlLights.Add(lt);
                }
            }

            AttachBoxes(stoneBoxes, "HallPillars", darkStone);
            AttachBoxes(goldBoxes, "HallGilding", goldMetal);
        }

        private void BuildFloorMarkings()
        {
            var goldLine = _cave.Unlit(new Color(1.55f, 1.22f, 0.42f));
            var goldSoft = _cave.Unlit(new Color(0.85f, 0.65f, 0.22f));

            // Wide gold ring around arena centre + inner ring around dais
            _cave.Ring(Vector3.zero, 18.0f, 0.55f, goldLine, 80);
            _cave.Ring(Vector3.zero, 19.2f, 0.16f, goldSoft, 80);
            _cave.Ring(_cave.Lair, 7.6f, 0.26f, goldLine, 64);

            // One crisp thin line splitting the room into left (x < 0) and right (x > 0) halves
            float len = _cave.Radius * 2f - 1.2f;
            var divider = _cave.Shape(PrimitiveType.Cube, "ScaleDividerLine", goldLine);
            divider.localPosition = new Vector3(0f, 0.045f, 0f);
            divider.localScale = new Vector3(0.24f, 0.02f, len);
        }

        private void BuildSandThreads()
        {
            var threadMat = _cave.Unlit(new Color(0.95f, 0.72f, 0.25f));
            var moteMat = _cave.Unlit(new Color(1.9f, 1.55f, 0.65f));
            var root = new GameObject("FallingSand").transform;
            root.SetParent(_cave.transform, false);

            for (int i = 0; i < 40; i++)
            {
                float a = _cave.R(0f, Mathf.PI * 2f);
                float d = _cave.R(3.5f, _cave.Radius - 4f);
                float x = Mathf.Cos(a) * d;
                float z = Mathf.Sin(a) * d;
                float bottom = _cave.R(0.6f, 5f);
                float top = _cave.Style.CeilingHeight - 0.5f;

                var thread = _cave.Shape(PrimitiveType.Cylinder, "SandThread", threadMat, root);
                thread.localPosition = new Vector3(x, (bottom + top) * 0.5f, z);
                thread.localScale = new Vector3(0.032f, (top - bottom) * 0.5f, 0.032f);

                for (int m = 0; m < 3; m++)
                {
                    var mote = _cave.Shape(PrimitiveType.Sphere, "SandMote", moteMat, root);
                    mote.localPosition = new Vector3(x, _cave.R(0.5f, top), z);
                    mote.localScale = Vector3.one * _cave.R(0.09f, 0.20f);
                    _sandMotes.Add(mote);
                }
            }
        }

        private void BuildDaisAndScales(Material darkStone, Material goldMetal, EterniusAssetCatalog catalog)
        {
            var lair = _cave.Lair;

            // Stepped dais (low enough for smooth walking and NavMesh)
            var daisMat = darkStone;
            float[] radii = { 7.0f, 5.6f, 4.3f };
            for (int i = 0; i < radii.Length; i++)
            {
                var step = _cave.Shape(PrimitiveType.Cylinder, $"DaisStep_{i}", i == 2 ? goldMetal : daisMat);
                step.localPosition = lair + Vector3.up * (0.07f + i * 0.14f);
                step.localScale = new Vector3(radii[i] * 2f, 0.07f, radii[i] * 2f);
            }

            // Tall column of pale gold light over Anubis
            _goldBeamMat = _cave.ClearGlow(new Color(1f, 0.88f, 0.52f, 0.13f), new Color(0.55f, 0.42f, 0.14f), 0.1f);
            var beamCyl = _cave.Shape(PrimitiveType.Cylinder, "GoldLightColumn", _goldBeamMat);
            beamCyl.localPosition = lair + Vector3.up * (_cave.Style.CeilingHeight * 0.5f);
            beamCyl.localScale = new Vector3(8.6f, _cave.Style.CeilingHeight * 0.5f, 8.6f);

            var lightGo = new GameObject("DaisLight");
            lightGo.transform.SetParent(_cave.transform, false);
            lightGo.transform.localPosition = lair + new Vector3(0f, 8f, -3f);
            _daisLight = lightGo.AddComponent<Light>();
            _daisLight.type = LightType.Point;
            _daisLight.color = new Color(1f, 0.86f, 0.50f);
            _daisLight.range = 28f;
            _daisLight.intensity = 95f;
            _daisLight.shadows = LightShadows.None;

            // Giant Scales above and behind Anubis (18 m beam + two hanging pans)
            _fulcrum = new Vector3(0f, 19.5f, lair.z + 6.5f);
            var scalesRoot = new GameObject("GiantScales").transform;
            scalesRoot.SetParent(_cave.transform, false);

            // Monumental upright support & hanging mount
            var post = _cave.Shape(PrimitiveType.Cube, "ScalesPillar", darkStone, scalesRoot);
            post.localPosition = new Vector3(0f, _cave.Style.CeilingHeight * 0.5f, _fulcrum.z + 1.2f);
            post.localScale = new Vector3(1.6f, _cave.Style.CeilingHeight, 1.6f);

            var mount = _cave.Shape(PrimitiveType.Cylinder, "ScalesFulcrum", goldMetal, scalesRoot);
            mount.localPosition = _fulcrum;
            mount.localRotation = Quaternion.Euler(90f, 0f, 0f);
            mount.localScale = new Vector3(2.4f, 0.9f, 2.4f);

            // Pivoting 18 m beam
            _beam = new GameObject("ScalesBeamPivot").transform;
            _beam.SetParent(scalesRoot, false);
            _beam.localPosition = _fulcrum;

            var bar = _cave.Shape(PrimitiveType.Cube, "BeamBar", goldMetal, _beam);
            bar.localPosition = Vector3.zero;
            bar.localScale = new Vector3(18f, 0.85f, 0.85f);

            var spine = _cave.Shape(PrimitiveType.Cube, "BeamSpine", darkStone, _beam);
            spine.localPosition = Vector3.up * 0.1f;
            spine.localScale = new Vector3(16.8f, 0.45f, 1.05f);

            foreach (float side in new[] { -1f, 1f })
            {
                var cap = _cave.Shape(PrimitiveType.Sphere, "BeamCap", goldMetal, _beam);
                cap.localPosition = new Vector3(side * 9.0f, 0f, 0f);
                cap.localScale = Vector3.one * 1.35f;
            }

            _leftPanCoreMat = _cave.Unlit(Turquoise * 1.4f);
            _rightPanCoreMat = _cave.Unlit(Turquoise * 1.4f);
            _leftPan = BuildScalePan(scalesRoot, "LeftPan", darkStone, goldMetal, _leftPanCoreMat);
            _rightPan = BuildScalePan(scalesRoot, "RightPan", darkStone, goldMetal, _rightPanCoreMat);
            UpdatePanPositions();

            if (Application.isPlaying)
            {
                var holder = new GameObject("WaitingAnubis");
                holder.transform.SetParent(_cave.transform, false);
                holder.transform.position = lair;
                _cave.SpawnWaitingBossFigure(catalog, holder.transform, "anubis", _cave.Style.BossTargetHeight, lair + Vector3.up * 0.42f, 180f, _cave.Style.DangerColor);
                _cave.SetWaiting(holder);
            }
        }

        private Transform BuildScalePan(Transform parent, string name, Material darkStone, Material goldMetal, Material coreMat)
        {
            var pan = new GameObject(name).transform;
            pan.SetParent(parent, false);

            // Three hanging rods from pivot down 6.8 m to the circular pan
            const float drop = 6.8f;
            const float panR = 3.2f;
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2f / 3f;
                var top = Vector3.zero;
                var bot = new Vector3(Mathf.Cos(a) * (panR - 0.25f), -drop, Mathf.Sin(a) * (panR - 0.25f));
                var diff = bot - top;
                var rod = _cave.Shape(PrimitiveType.Cylinder, $"Rod_{i}", goldMetal, pan);
                rod.localPosition = (top + bot) * 0.5f;
                rod.localRotation = Quaternion.FromToRotation(Vector3.up, diff.normalized);
                rod.localScale = new Vector3(0.14f, diff.magnitude * 0.5f, 0.14f);
            }

            // Dish & rim
            var dish = _cave.Shape(PrimitiveType.Cylinder, "Dish", darkStone, pan);
            dish.localPosition = Vector3.down * (drop + 0.18f);
            dish.localScale = new Vector3(panR * 2f, 0.24f, panR * 2f);

            var rim = _cave.Ring(Vector3.down * (drop - 0.04f), panR - 0.25f, 0.35f, goldMetal, 36, pan);
            rim.name = "PanRim";

            var glow = _cave.Shape(PrimitiveType.Cylinder, "PanGlow", coreMat, pan);
            glow.localPosition = Vector3.down * (drop - 0.05f);
            glow.localScale = new Vector3(panR * 1.45f, 0.06f, panR * 1.45f);

            return pan;
        }

        private void UpdatePanPositions()
        {
            if (_beam == null || _leftPan == null || _rightPan == null) return;
            _beam.localRotation = Quaternion.Euler(0f, 0f, _beamAngle);
            float rad = _beamAngle * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
            // Positive Z rotation tips left (-X) DOWN and right (+X) UP
            _leftPan.localPosition = _fulcrum + new Vector3(-HalfBeam * cos, -HalfBeam * sin, 0f);
            _rightPan.localPosition = _fulcrum + new Vector3(HalfBeam * cos, HalfBeam * sin, 0f);
        }

        public override void TipScales(int side, float duration)
        {
            _tipSide = side;
            _beamFrom = _beamAngle;
            // side = -1 (left sinks => positive Z tilt), +1 (right sinks => negative Z tilt), 0 (level)
            _beamTarget = side < 0 ? 24f : side > 0 ? -24f : 0f;
            _beamElapsed = 0f;
            _beamDuration = Mathf.Max(0.15f, duration);

            Color idleCol = Turquoise * 1.4f;
            if (_leftPanCoreMat != null)
                _leftPanCoreMat.SetColor("_BaseColor", side < 0 ? Violet * 2.6f : idleCol);
            if (_rightPanCoreMat != null)
                _rightPanCoreMat.SetColor("_BaseColor", side > 0 ? Violet * 2.6f : idleCol);
        }

        public override void Tick(float dt)
        {
            float top = _cave.Style.CeilingHeight - 0.5f;
            for (int i = 0; i < _sandMotes.Count; i++)
            {
                var m = _sandMotes[i];
                if (m == null) continue;
                var p = m.localPosition;
                p.y -= _sandSpeed * dt;
                if (p.y < 0.4f) p.y = top;
                m.localPosition = p;
            }

            if (_beam != null)
            {
                if (_beamElapsed < _beamDuration)
                {
                    _beamElapsed = Mathf.Min(_beamDuration, _beamElapsed + dt);
                    float u = _beamElapsed / _beamDuration;
                    float ease = u * u * (3f - 2f * u);
                    _beamAngle = Mathf.Lerp(_beamFrom, _beamTarget, ease);
                }
                else if (_tipSide == 0)
                {
                    _beamAngle = Mathf.Sin(Time.time * 0.8f) * 2.2f; // gentle idle balance sway
                }
                UpdatePanPositions();
            }
        }

        public override void OnPhase2(EterniusBoss boss)
        {
            // Fire bowls turn from turquoise to violet, gold light dims, sand falls faster
            _sandSpeed = 6.5f;
            Color violetBright = Violet * 2.2f;

            foreach (var mat in _bowlCoreMats)
                if (mat != null) mat.SetColor("_BaseColor", violetBright);
            foreach (var lt in _bowlLights)
                if (lt != null) lt.color = Violet;
            foreach (var ps in _bowlFlames)
            {
                if (ps == null) continue;
                var main = ps.main;
                main.startColor = new Color(Violet.r * 1.8f, Violet.g * 1.5f, Violet.b * 1.8f, 0.95f);
            }

            if (_goldBeamMat != null)
            {
                _goldBeamMat.SetColor("_BaseColor", new Color(0.52f, 0.36f, 0.72f, 0.08f));
                if (_goldBeamMat.HasProperty("_EmissionColor"))
                    _goldBeamMat.SetColor("_EmissionColor", new Color(0.22f, 0.14f, 0.34f));
            }
            if (_daisLight != null)
            {
                _daisLight.intensity = 45f;
                _daisLight.color = Color.Lerp(GoldGlow, Violet, 0.55f);
            }

            RenderSettings.ambientSkyColor *= 0.72f;
            RenderSettings.ambientEquatorColor *= 0.72f;
            foreach (var sun in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (sun.type == LightType.Directional) sun.intensity *= 0.68f;
        }

        private void AttachBoxes(EterniusBoxes boxes, string name, Material mat)
        {
            boxes.Attach(_cave.transform, name, mat);
            var go = _cave.transform.Find(name);
            var mf = go != null ? go.GetComponent<MeshFilter>() : null;
            if (mf != null && mf.sharedMesh != null) _cave.Track(mf.sharedMesh);
        }
    }

    // =========================================================================
    // LEVEL 19: Vali — The Frozen Forge ("forge")
    // =========================================================================
    internal sealed class ForgeRoom : CaveRoomFeature
    {
        private EterniusCaveLevel _cave;
        private readonly List<Transform> _snow = new List<Transform>();
        private readonly List<Transform> _embers = new List<Transform>();
        private readonly List<Material> _crackMats = new List<Material>();
        private readonly List<Transform> _burningCrackVisuals = new List<Transform>();
        private readonly List<(Vector2 a, Vector2 b)> _burningSegments = new List<(Vector2 a, Vector2 b)>();
        private readonly List<Light> _underLights = new List<Light>();

        private bool _phase2;
        private float _phase2Time;
        private float _burnTick;

        private static readonly Color MoltenOrange = new Color(1f, 0.616f, 0.235f); // #ff9d3c
        private static readonly Color IceBlue = new Color(0.76f, 0.90f, 1f);

        public override void Build(EterniusCaveLevel cave, EterniusAssetCatalog catalog)
        {
            _cave = cave;
            var iceSlabMat = cave.ClearGlow(new Color(0.74f, 0.90f, 1f, 0.58f), new Color(0.14f, 0.24f, 0.36f), 0.88f);
            var solidIceMat = cave.SurfaceLit(catalog, "snow", new Color(0.72f, 0.88f, 1f), 0.72f, 0.25f);
            var furnaceStone = cave.SurfaceLit(catalog, "rock", new Color(0.24f, 0.22f, 0.25f), 0.14f, 0.7f);
            var ironMat = cave.Lit(null, null, new Color(0.14f, 0.13f, 0.15f), 0.45f);
            if (ironMat.HasProperty("_Metallic")) ironMat.SetFloat("_Metallic", 0.75f);

            BuildIceSplitEntry(solidIceMat, iceSlabMat);
            BuildIceSlabs(solidIceMat, iceSlabMat);
            BuildFurnaces(furnaceStone, ironMat);
            BuildFloorHammerAndCracks();
            BuildSnowAndEmbers();
            BuildFrozenValiCentrepiece(ironMat, catalog);
        }

        private void BuildIceSplitEntry(Material solidIce, Material clearIce)
        {
            float hw = _cave.EntryWidth * 0.5f;
            float zSouth = -_cave.Radius - _cave.EntryLength;
            float zNorth = -_cave.Radius;
            var root = new GameObject("IceSplit").transform;
            root.SetParent(_cave.transform, false);

            // Jagged leaning ice faces narrowing the way in; kept outside the center camera corridor
            for (int i = 0; i < 6; i++)
            {
                float z = Mathf.Lerp(zSouth + 1.2f, zNorth + 0.5f, i / 5f);
                foreach (float side in new[] { -1f, 1f })
                {
                    float x = side * (hw + _cave.R(1.6f, 2.6f));
                    float tall = _cave.R(1.8f, 3.2f);
                    var slab = _cave.Shape(PrimitiveType.Cube, $"SplitIce_{i}", i % 2 == 0 ? solidIce : clearIce, root);
                    slab.localPosition = new Vector3(x, tall * 0.45f, z);
                    slab.localRotation = Quaternion.Euler(_cave.R(-6f, 6f), _cave.R(-15f, 15f), side * _cave.R(8f, 16f));
                    slab.localScale = new Vector3(_cave.R(1.8f, 2.8f), tall, _cave.R(2.6f, 3.6f));
                }
            }
        }

        private void BuildIceSlabs(Material solidIce, Material clearIce)
        {
            var root = new GameObject("IceSlabs").transform;
            root.SetParent(_cave.transform, false);
            float hw = _cave.EntryWidth * 0.5f + 2.5f;

            for (int i = 0; i < 30; i++)
            {
                float a = i * Mathf.PI * 2f / 30f + _cave.R(-0.04f, 0.04f);
                float d = _cave.Radius + _cave.R(0.4f, 2.8f);
                float x = Mathf.Cos(a) * d;
                float z = Mathf.Sin(a) * d;
                // Keep entry split and near camera sightline clear
                if (z < -_cave.Radius * 0.65f && Mathf.Abs(x) < hw + 3f) continue;
                bool near = Mathf.Sin(a) < -0.35f;

                float tall = near ? _cave.R(1.5f, 3f) : _cave.R(10f, 19f);
                float wide = _cave.R(2.2f, 4.4f);
                var slab = _cave.Shape(PrimitiveType.Cube, $"IceSlab_{i}", i % 3 == 0 ? clearIce : solidIce, root);
                slab.localPosition = new Vector3(x, tall * 0.42f, z);
                float inwardYaw = Mathf.Atan2(-x, -z) * Mathf.Rad2Deg;
                slab.localRotation = Quaternion.Euler(_cave.R(-14f, 18f), inwardYaw + _cave.R(-20f, 20f), _cave.R(-14f, 14f));
                slab.localScale = new Vector3(wide, tall, _cave.R(1.2f, 2.4f));
            }
        }

        private void BuildFurnaces(Material stoneMat, Material ironMat)
        {
            var glowMouthMat = _cave.Unlit(MoltenOrange * 2.8f);
            var stoneBoxes = new EterniusBoxes();
            var ironBoxes = new EterniusBoxes();
            var root = new GameObject("StoneFurnaces").transform;
            root.SetParent(_cave.transform, false);

            // Two stone furnaces, 14 m tall, behind the boss with glowing molten mouths
            foreach (float side in new[] { -1f, 1f })
            {
                var basePos = new Vector3(side * 12.5f, 0f, _cave.Lair.z + 11.5f);
                var rot = Quaternion.Euler(0f, side * -18f, 0f);
                var fwd = rot * Vector3.back; // faces south toward arena

                // Lower furnace body (7.5 m tall) + tapered chimney (reaching 14 m tall)
                stoneBoxes.Box(basePos + Vector3.up * 3.75f, new Vector3(6.8f, 7.5f, 5.6f), rot);
                stoneBoxes.Box(basePos + Vector3.up * 10.6f, new Vector3(4.6f, 6.8f, 4.2f), rot);
                stoneBoxes.Box(basePos + Vector3.up * 14.1f, new Vector3(5.3f, 0.8f, 4.9f), rot);

                // Heavy iron forge bands
                ironBoxes.Box(basePos + Vector3.up * 7.4f, new Vector3(7.1f, 0.55f, 5.9f), rot);
                ironBoxes.Box(basePos + Vector3.up * 11.2f, new Vector3(4.9f, 0.45f, 4.5f), rot);
                ironBoxes.Box(basePos + Vector3.up * 0.4f, new Vector3(7.4f, 0.8f, 6.2f), rot);

                // Glowing furnace mouth facing the fight
                var mouth = _cave.Shape(PrimitiveType.Cube, "FurnaceMouth", glowMouthMat, root);
                mouth.localPosition = basePos + fwd * 2.85f + Vector3.up * 2.9f;
                mouth.localRotation = rot;
                mouth.localScale = new Vector3(3.6f, 3.8f, 0.35f);

                // Mouth iron grate bars
                for (int b = -1; b <= 1; b++)
                {
                    var right = rot * Vector3.right;
                    ironBoxes.Box(basePos + fwd * 3.05f + right * (b * 0.9f) + Vector3.up * 2.9f, new Vector3(0.22f, 3.9f, 0.25f), rot);
                }

                // Roaring orange flames & warm point light
                var flameHost = new GameObject("FurnaceFire").transform;
                flameHost.SetParent(root, false);
                flameHost.localPosition = basePos + fwd * 3.3f + Vector3.up * 2.4f;
                EterniusVFX.AttachTorchFlame(flameHost, Vector3.zero, true, 34f, MoltenOrange);
                var lt = flameHost.GetComponentInChildren<Light>();
                if (lt != null)
                {
                    lt.intensity = 65f;
                    var fl = lt.GetComponent<EterniusLightFlicker>();
                    if (fl != null) { fl.BaseIntensity = 65f; fl.Amplitude = 10f; }
                    _underLights.Add(lt);
                }

                var colGo = new GameObject("FurnaceCollider");
                colGo.transform.SetParent(root, false);
                colGo.transform.SetPositionAndRotation(basePos + Vector3.up * 4f, rot);
                colGo.AddComponent<BoxCollider>().size = new Vector3(7f, 8f, 5.8f);
            }

            stoneBoxes.Attach(_cave.transform, "FurnaceMasonry", stoneMat);
            var fmf = _cave.transform.Find("FurnaceMasonry")?.GetComponent<MeshFilter>();
            if (fmf != null && fmf.sharedMesh != null) _cave.Track(fmf.sharedMesh);
            ironBoxes.Attach(_cave.transform, "FurnaceIron", ironMat);
            var imf = _cave.transform.Find("FurnaceIron")?.GetComponent<MeshFilter>();
            if (imf != null && imf.sharedMesh != null) _cave.Track(imf.sharedMesh);
        }

        private void BuildFloorHammerAndCracks()
        {
            var lair = _cave.Lair;
            var root = new GameObject("ForgeFloorMarks").transform;
            root.SetParent(_cave.transform, false);

            var hammerBorder = _cave.Unlit(new Color(0.28f, 0.34f, 0.42f));
            var hammerGlow = _cave.Unlit(MoltenOrange * 1.45f);

            // Hammer-shaped mark on the floor under Vali
            var headOuter = _cave.Shape(PrimitiveType.Cube, "HammerHeadOuter", hammerBorder, root);
            headOuter.localPosition = lair + new Vector3(0f, 0.03f, 0.8f);
            headOuter.localScale = new Vector3(8.2f, 0.02f, 4.0f);
            var headInner = _cave.Shape(PrimitiveType.Cube, "HammerHeadGlow", hammerGlow, root);
            headInner.localPosition = lair + new Vector3(0f, 0.042f, 0.8f);
            headInner.localScale = new Vector3(7.4f, 0.02f, 3.2f);

            var handleOuter = _cave.Shape(PrimitiveType.Cube, "HammerHandleOuter", hammerBorder, root);
            handleOuter.localPosition = lair + new Vector3(0f, 0.03f, -4.6f);
            handleOuter.localScale = new Vector3(1.5f, 0.02f, 7.2f);
            var handleInner = _cave.Shape(PrimitiveType.Cube, "HammerHandleGlow", hammerGlow, root);
            handleInner.localPosition = lair + new Vector3(0f, 0.042f, -4.6f);
            handleInner.localScale = new Vector3(0.85f, 0.02f, 6.6f);

            // Six jagged radial cracks running out from the lair to the cavern wall
            // Four of these become burning magma fissures in Phase 2, leaving wide safe wedges between them
            float[] anglesDeg = { -152f, -112f, -68f, -28f, 22f, 158f };
            bool[] burnsInPhase2 = { true, false, true, false, true, true };
            var darkCrackColor = new Color(0.12f, 0.14f, 0.20f);

            for (int c = 0; c < anglesDeg.Length; c++)
            {
                var mat = _cave.Unlit(darkCrackColor);
                _crackMats.Add(mat);

                float baseRad = anglesDeg[c] * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Cos(baseRad), Mathf.Sin(baseRad));
                var perp = new Vector2(-dir.y, dir.x);
                var origin = new Vector2(lair.x, lair.z);

                // Ray-circle distance from lair to outer wall
                float maxDist = DistanceToCircle(origin, dir, _cave.Radius - 1.2f);
                const int segs = 5;
                Vector2 prev = origin + dir * 4.5f;
                for (int s = 1; s <= segs; s++)
                {
                    float dist = Mathf.Lerp(4.5f, maxDist, s / (float)segs);
                    float jag = s < segs ? _cave.R(-1.6f, 1.6f) : 0f;
                    Vector2 next = origin + dir * dist + perp * jag;
                    Vector2 delta = next - prev;
                    float segLen = delta.magnitude;
                    Vector2 mid = (prev + next) * 0.5f;
                    float yaw = Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg;

                    var strip = _cave.Shape(PrimitiveType.Cube, $"FloorCrack_{c}_{s}", mat, root);
                    strip.localPosition = new Vector3(mid.x, 0.038f, mid.y);
                    strip.localRotation = Quaternion.Euler(0f, yaw, 0f);
                    strip.localScale = new Vector3(0.32f, 0.02f, segLen + 0.35f);

                    if (burnsInPhase2[c])
                    {
                        _burningCrackVisuals.Add(strip);
                        _burningSegments.Add((prev, next));
                    }
                    prev = next;
                }
            }

            // Warm molten orange under-lights glowing up from below the floor
            Vector3[] underSpots =
            {
                new Vector3(0f, 1.4f, -12f),
                new Vector3(-13f, 1.4f, -2f),
                new Vector3(13f, 1.4f, -2f),
                new Vector3(0f, 1.4f, lair.z),
            };
            foreach (var p in underSpots)
            {
                var lt = new GameObject("ForgeUnderLight").AddComponent<Light>();
                lt.transform.SetParent(root, false);
                lt.transform.localPosition = p;
                lt.type = LightType.Point;
                lt.color = MoltenOrange;
                lt.range = 24f;
                lt.intensity = 28f;
                lt.shadows = LightShadows.None;
                _underLights.Add(lt);
            }
        }

        private static float DistanceToCircle(Vector2 origin, Vector2 dir, float radius)
        {
            // Solve |origin + t*dir|^2 = radius^2 for t > 0
            float b = Vector2.Dot(origin, dir);
            float c = origin.sqrMagnitude - radius * radius;
            float disc = Mathf.Max(0f, b * b - c);
            return Mathf.Max(6f, -b + Mathf.Sqrt(disc));
        }

        private void BuildSnowAndEmbers()
        {
            var snowMat = _cave.Unlit(new Color(0.95f, 0.98f, 1.15f));
            var emberMat = _cave.Unlit(MoltenOrange * 2.8f);
            var root = new GameObject("ForgeAir").transform;
            root.SetParent(_cave.transform, false);

            for (int i = 0; i < 85; i++)
            {
                float a = _cave.R(0f, Mathf.PI * 2f), d = _cave.R(1f, _cave.Radius - 2f);
                var flake = _cave.Shape(PrimitiveType.Sphere, "Snowflake", snowMat, root);
                flake.localPosition = new Vector3(Mathf.Cos(a) * d, _cave.R(1f, 27f), Mathf.Sin(a) * d);
                flake.localScale = Vector3.one * _cave.R(0.10f, 0.22f);
                _snow.Add(flake);
            }

            for (int i = 0; i < 70; i++)
            {
                float a = _cave.R(0f, Mathf.PI * 2f), d = _cave.R(2f, _cave.Radius - 3f);
                var ember = _cave.Shape(PrimitiveType.Sphere, "Ember", emberMat, root);
                ember.localPosition = new Vector3(Mathf.Cos(a) * d, _cave.R(0.3f, 20f), Mathf.Sin(a) * d);
                ember.localScale = Vector3.one * _cave.R(0.08f, 0.19f);
                _embers.Add(ember);
            }
        }

        private void BuildFrozenValiCentrepiece(Material ironMat, EterniusAssetCatalog catalog)
        {
            if (!Application.isPlaying) return;
            var lair = _cave.Lair;
            var holder = new GameObject("FrozenVali");
            holder.transform.SetParent(_cave.transform, false);
            holder.transform.position = lair;

            // Waiting dark Vali inside the clear ice block
            _cave.SpawnWaitingBossFigure(catalog, holder.transform, "vali", _cave.Style.BossTargetHeight, lair + Vector3.up * 0.2f, 180f, _cave.Style.DangerColor);

            // Raised forge warhammer silhouette beside/above his right shoulder
            var hammer = new GameObject("WaitingHammer").transform;
            hammer.SetParent(holder.transform, false);
            hammer.localPosition = new Vector3(-2.1f, 4.9f, 0.4f);
            hammer.localRotation = Quaternion.Euler(14f, 0f, -24f);
            var shaft = _cave.Shape(PrimitiveType.Cylinder, "Shaft", ironMat, hammer);
            shaft.localPosition = Vector3.zero;
            shaft.localScale = new Vector3(0.24f, 2.7f, 0.24f);
            var hHead = _cave.Shape(PrimitiveType.Cube, "Head", ironMat, hammer);
            hHead.localPosition = Vector3.up * 2.55f;
            hHead.localScale = new Vector3(2.2f, 1.15f, 1.15f);
            var hBand = _cave.Shape(PrimitiveType.Cube, "HeadGlow", _cave.Unlit(MoltenOrange * 2.2f), hammer);
            hBand.localPosition = Vector3.up * 2.55f;
            hBand.localScale = new Vector3(2.28f, 0.24f, 1.22f);

            // Ember glow at his chest inside the ice
            var emberCore = _cave.Shape(PrimitiveType.Sphere, "ChestEmber", _cave.Unlit(MoltenOrange * 3.0f), holder.transform);
            emberCore.localPosition = new Vector3(0f, 4.4f, -0.55f);
            emberCore.localScale = Vector3.one * 0.72f;

            var chestLight = new GameObject("ChestEmberLight").AddComponent<Light>();
            chestLight.transform.SetParent(holder.transform, false);
            chestLight.transform.localPosition = new Vector3(0f, 4.4f, -1.6f);
            chestLight.type = LightType.Point;
            chestLight.color = MoltenOrange;
            chestLight.range = 20f;
            chestLight.intensity = 55f;
            chestLight.shadows = LightShadows.None;

            // Jagged 10 m tall clear ice block encasing Vali
            var clearIce = _cave.ClearGlow(new Color(0.70f, 0.90f, 1f, 0.26f), new Color(0.18f, 0.34f, 0.50f), 0.94f);
            BuildJaggedIceBlock(holder.transform, clearIce, 10.0f, 3.6f);
            _cave.SetWaiting(holder);
        }

        private void BuildJaggedIceBlock(Transform parent, Material iceMat, float height, float baseRadius)
        {
            const int sides = 9;
            var ring0 = new Vector3[sides];
            var ring1 = new Vector3[sides];
            var ring2 = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                ring0[i] = dir * (baseRadius * _cave.R(0.88f, 1.20f));
                ring1[i] = dir * (baseRadius * _cave.R(0.75f, 1.12f)) + Vector3.up * (height * _cave.R(0.55f, 0.68f));
                ring2[i] = dir * (baseRadius * _cave.R(0.28f, 0.52f)) + Vector3.up * (height * _cave.R(0.86f, 1.0f));
            }
            var apex = new Vector3(0f, height + 0.6f, 0f);
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                int n = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                foreach (var p in new[] { a, b, c }) uvs.Add(new Vector2(p.x + p.z, p.y) / 4f);
                var mid = (a + b + c) / 3f;
                var outward = new Vector3(mid.x, 0.2f, mid.z);
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) >= 0f)
                    tris.AddRange(new[] { n, n + 1, n + 2 });
                else
                    tris.AddRange(new[] { n, n + 2, n + 1 });
            }
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                Tri(ring0[i], ring0[j], ring1[j]); Tri(ring0[i], ring1[j], ring1[i]);
                Tri(ring1[i], ring1[j], ring2[j]); Tri(ring1[i], ring2[j], ring2[i]);
                Tri(ring2[i], ring2[j], apex);
            }
            var block = _cave.Solid("ClearIcePrison", verts, uvs, tris, iceMat, false, parent);
            block.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Smaller angled ice crystals clustered around the base
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI * 2f / 6f + 0.3f;
                var shard = _cave.Shape(PrimitiveType.Cube, $"IceShard_{i}", iceMat, parent);
                shard.localPosition = new Vector3(Mathf.Cos(a) * 3.4f, 1.8f, Mathf.Sin(a) * 3.4f);
                shard.localRotation = Quaternion.Euler(_cave.R(-24f, 24f), a * Mathf.Rad2Deg, _cave.R(-24f, 24f));
                shard.localScale = new Vector3(1.1f, _cave.R(3.2f, 5.2f), 0.9f);
            }
        }

        public override void OnBossSpawned(EterniusBoss boss)
        {
            // Ice block bursts dramatically when the guards die
            EterniusVFX.SpawnNovaBurst(_cave.Lair + Vector3.up * 3.5f, 11f, IceBlue);
            EterniusVFX.SpawnSpellExplosion(_cave.Lair + Vector3.up * 2.5f, 6f, MoltenOrange);
        }

        public override void OnPhase2(EterniusBoss boss)
        {
            _phase2 = true;
            _phase2Time = 0f;
            _burnTick = 0f;

            // Cracks fill with molten orange light; burning lines widen visibly
            Color magma = MoltenOrange * 2.6f;
            foreach (var mat in _crackMats)
                if (mat != null) mat.SetColor("_BaseColor", magma);

            foreach (var strip in _burningCrackVisuals)
            {
                if (strip == null) continue;
                var s = strip.localScale;
                strip.localScale = new Vector3(1.35f, 0.03f, s.z);
            }

            foreach (var lt in _underLights)
                if (lt != null) lt.intensity *= 1.85f;
        }

        public override void Tick(float dt)
        {
            // Snow drifts down
            for (int i = 0; i < _snow.Count; i++)
            {
                var f = _snow[i];
                if (f == null) continue;
                var p = f.localPosition;
                p.y -= 1.6f * dt;
                p.x += Mathf.Sin(Time.time * 0.9f + i) * 0.35f * dt;
                if (p.y < 0.3f) p.y = 27f;
                f.localPosition = p;
            }

            // Embers drift up (faster in Phase 2)
            float emberRise = _phase2 ? 4.4f : 2.1f;
            for (int i = 0; i < _embers.Count; i++)
            {
                var e = _embers[i];
                if (e == null) continue;
                var p = e.localPosition;
                p.y += emberRise * dt;
                p.z += Mathf.Cos(Time.time * 1.4f + i) * 0.4f * dt;
                if (p.y > 24f) p.y = 0.25f;
                e.localPosition = p;
            }

            if (!_phase2) return;
            _phase2Time += dt;

            // Smoothly swing room lighting from ice blue towards molten orange over 2.5 s
            if (_phase2Time <= 2.6f)
            {
                float u = Mathf.Clamp01(_phase2Time / 2.5f);
                RenderSettings.fogColor = Color.Lerp(_cave.Style.FogColor, new Color(0.60f, 0.38f, 0.22f), u);
                RenderSettings.ambientSkyColor = Color.Lerp(_cave.Style.AmbientSky, new Color(0.95f, 0.72f, 0.52f), u);
                RenderSettings.ambientEquatorColor = Color.Lerp(_cave.Style.AmbientEquator, new Color(0.92f, 0.56f, 0.30f), u);
                RenderSettings.ambientGroundColor = Color.Lerp(_cave.Style.AmbientGround, new Color(0.95f, 0.45f, 0.14f), u);
                var cam = Camera.main;
                if (cam != null) cam.backgroundColor = RenderSettings.fogColor;
                foreach (var sun in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (sun.type == LightType.Directional)
                        sun.color = Color.Lerp(_cave.Style.SunColor, new Color(1f, 0.72f, 0.44f), u);
            }

            // Pulse burning cracks; after 1.5 s telegraph grace period, standing on a burning crack hurts
            float pulse = 2.2f + Mathf.Sin(Time.time * 5.5f) * 0.5f;
            foreach (var mat in _crackMats)
                if (mat != null) mat.SetColor("_BaseColor", MoltenOrange * pulse);

            if (_phase2Time < 1.5f) return;
            var hero = EterniusHeroController.Instance;
            if (hero == null || (EterniusGameLoop.Instance != null && EterniusGameLoop.Instance.State != RunState.Running))
                return;

            var hp = new Vector2(hero.transform.position.x, hero.transform.position.z);
            bool onFireLine = false;
            for (int i = 0; i < _burningSegments.Count; i++)
            {
                var (a, b) = _burningSegments[i];
                if (DistanceToSegment(hp, a, b) <= 0.85f) { onFireLine = true; break; }
            }
            if (onFireLine)
            {
                _burnTick += dt;
                if (_burnTick >= 0.65f)
                {
                    _burnTick = 0f;
                    hero.ReceiveEnemyHit(9f);
                }
            }
            else
            {
                _burnTick = 0.45f; // brief grace before first burn tick if stepping across
            }
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float l2 = ab.sqrMagnitude;
            if (l2 < 0.0001f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2);
            return Vector2.Distance(p, a + ab * t);
        }
    }

    // =========================================================================
    // LEVEL 20: Raven — The Archive of Whispers ("archive")
    // =========================================================================
    internal sealed class ArchiveRoom : CaveRoomFeature
    {
        private struct FloatingCandle
        {
            public Transform Root;
            public Transform Flame;
            public float BaseY;
            public float Phase;
            public float Z;
            public bool Extinguished;
        }

        private struct FloatingCase
        {
            public Transform Root;
            public float BaseY;
            public float Phase;
            public float Amp;
        }

        private EterniusCaveLevel _cave;
        private Transform _bookcaseRing;
        private readonly List<FloatingCase> _cases = new List<FloatingCase>();
        private readonly List<FloatingCandle> _candles = new List<FloatingCandle>();
        private readonly List<Light> _candleLights = new List<Light>();
        private readonly List<Transform> _whirlFeathers = new List<Transform>();
        private Transform _hourHand;
        private Transform _minuteHand;
        private Material _moonMat;
        private Material _moonHaloMat;
        private Light _moonLight;

        private bool _phase2;
        private float _phase2Time;
        private float _ringAngle;

        private static readonly Color CandleGold = new Color(1f, 0.812f, 0.541f); // #ffcf8a
        private static readonly Color MoonPale = new Color(1.35f, 1.38f, 1.60f);
        private static readonly Color MoonBlood = new Color(2.10f, 0.24f, 0.34f); // #ff4058 glow

        public override void Build(EterniusCaveLevel cave, EterniusAssetCatalog catalog)
        {
            _cave = cave;
            var darkStone = cave.SurfaceLit(catalog, "tile", new Color(0.18f, 0.15f, 0.30f), 0.22f, 0.5f);
            var woodMat = cave.SurfaceLit(catalog, "bark", new Color(0.22f, 0.16f, 0.28f), 0.16f, 0.5f);
            var bookMatA = cave.Lit(null, null, new Color(0.32f, 0.22f, 0.46f), 0.15f);
            var bookMatB = cave.Lit(null, null, new Color(0.46f, 0.34f, 0.24f), 0.18f);
            var goldLine = cave.Unlit(CandleGold * 1.45f);

            BuildPlatformRimAndBridge(darkStone, goldLine);
            BuildStarfieldAndMoon();
            BuildClockFloor(goldLine);
            BuildBookcases(woodMat, bookMatA, bookMatB);
            BuildCandles();
            BuildReadingStands(woodMat, goldLine);
            BuildWaitingRaven(catalog);
        }

        private void BuildPlatformRimAndBridge(Material darkStone, Material goldLine)
        {
            // Ornate rim and tapering floating masonry underside for the 30 m platform
            var rim = _cave.Ring(Vector3.down * 0.02f, _cave.Radius - 0.5f, 0.9f, darkStone, 64);
            rim.name = "PlatformRim";

            var underside = _cave.Shape(PrimitiveType.Cylinder, "PlatformBase", darkStone);
            underside.localPosition = new Vector3(0f, -1.6f, 0f);
            underside.localScale = new Vector3(_cave.Radius * 1.98f, 1.55f, _cave.Radius * 1.98f);

            var taper = _cave.Shape(PrimitiveType.Cylinder, "PlatformUnderside", darkStone);
            taper.localPosition = new Vector3(0f, -5.2f, 0f);
            taper.localScale = new Vector3(_cave.Radius * 1.35f, 2.2f, _cave.Radius * 1.35f);

            // Bridge underside slab and slim curbs (nothing either side — open night sky)
            float hw = _cave.EntryWidth * 0.5f;
            float zSouth = -_cave.Radius - _cave.EntryLength;
            float zJoin = -Mathf.Sqrt(Mathf.Max(1f, _cave.Radius * _cave.Radius - hw * hw));
            float len = zJoin - zSouth + 1f;
            float midZ = (zSouth + zJoin) * 0.5f;

            var bridgeSlab = _cave.Shape(PrimitiveType.Cube, "BridgeUnderside", darkStone);
            bridgeSlab.localPosition = new Vector3(0f, -0.55f, midZ);
            bridgeSlab.localScale = new Vector3(_cave.EntryWidth, 1.05f, len);

            foreach (float side in new[] { -1f, 1f })
            {
                var curb = _cave.Shape(PrimitiveType.Cube, "BridgeCurb", darkStone);
                curb.localPosition = new Vector3(side * (hw - 0.15f), 0.18f, midZ);
                curb.localScale = new Vector3(0.32f, 0.36f, len);

                var trim = _cave.Shape(PrimitiveType.Cube, "BridgeTrim", goldLine);
                trim.localPosition = new Vector3(side * (hw - 0.15f), 0.37f, midZ);
                trim.localScale = new Vector3(0.10f, 0.03f, len);
            }
        }

        private void BuildStarfieldAndMoon()
        {
            var root = new GameObject("NightSky").transform;
            root.SetParent(_cave.transform, false);

            var starMat = _cave.Unlit(new Color(1.2f, 1.25f, 1.65f));
            for (int i = 0; i < 130; i++)
            {
                float az = _cave.R(0f, Mathf.PI * 2f);
                float el = _cave.R(0.06f, 1.25f);
                float d = _cave.R(95f, 145f);
                var star = _cave.Shape(PrimitiveType.Sphere, "Star", starMat, root);
                star.localPosition = new Vector3(Mathf.Cos(az) * Mathf.Cos(el) * d, Mathf.Sin(el) * d, Mathf.Sin(az) * Mathf.Cos(el) * d);
                star.localScale = Vector3.one * _cave.R(0.25f, 0.65f);
            }

            // Huge pale moon directly behind Raven
            var moonPos = new Vector3(0f, 18f, 62f);
            _moonMat = _cave.Unlit(MoonPale);
            var moon = _cave.Shape(PrimitiveType.Sphere, "GreatMoon", _moonMat, root);
            moon.localPosition = moonPos;
            moon.localScale = Vector3.one * 26f;

            _moonHaloMat = _cave.ClearGlow(new Color(0.75f, 0.78f, 1f, 0.15f), new Color(0.35f, 0.36f, 0.55f), 0.1f);
            var halo = _cave.Shape(PrimitiveType.Sphere, "MoonHalo", _moonHaloMat, root);
            halo.localPosition = moonPos;
            halo.localScale = Vector3.one * 33f;

            _moonLight = new GameObject("MoonBeaconLight").AddComponent<Light>();
            _moonLight.transform.SetParent(root, false);
            _moonLight.transform.localPosition = new Vector3(0f, 16f, 34f);
            _moonLight.type = LightType.Point;
            _moonLight.color = new Color(0.82f, 0.84f, 1f);
            _moonLight.range = 65f;
            _moonLight.intensity = 110f;
            _moonLight.shadows = LightShadows.None;
        }

        private void BuildClockFloor(Material goldLine)
        {
            var goldSoft = _cave.Unlit(CandleGold * 0.75f);
            var root = new GameObject("FloorClock").transform;
            root.SetParent(_cave.transform, false);

            _cave.Ring(Vector3.zero, 25.5f, 0.24f, goldLine, 96, root);
            _cave.Ring(Vector3.zero, 23.8f, 0.12f, goldSoft, 96, root);
            _cave.Ring(Vector3.zero, 14.0f, 0.18f, goldSoft, 72, root);
            _cave.Ring(Vector3.zero, 3.4f, 0.16f, goldLine, 48, root);

            // 12 radial hour marks around the outer clock face
            for (int h = 0; h < 12; h++)
            {
                float a = h * Mathf.PI * 2f / 12f;
                bool cardinal = h % 3 == 0;
                float rMid = cardinal ? 22.8f : 24.4f;
                float tickLen = cardinal ? 4.8f : 2.1f;
                float thick = cardinal ? 0.26f : 0.15f;
                var tick = _cave.Shape(PrimitiveType.Cube, $"HourTick_{h}", cardinal ? goldLine : goldSoft, root);
                tick.localPosition = new Vector3(Mathf.Sin(a) * rMid, 0.042f, Mathf.Cos(a) * rMid);
                tick.localRotation = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
                tick.localScale = new Vector3(thick, 0.02f, tickLen);
            }

            // Two long thin clock hands rotating slowly across the floor
            _hourHand = new GameObject("ClockHourHand").transform;
            _hourHand.SetParent(root, false);
            _hourHand.localPosition = Vector3.up * 0.045f;
            var hh = _cave.Shape(PrimitiveType.Cube, "HourBar", goldLine, _hourHand);
            hh.localPosition = new Vector3(0f, 0f, 7.2f);
            hh.localScale = new Vector3(0.24f, 0.02f, 14.4f);

            _minuteHand = new GameObject("ClockMinuteHand").transform;
            _minuteHand.SetParent(root, false);
            _minuteHand.localPosition = Vector3.up * 0.048f;
            _minuteHand.localRotation = Quaternion.Euler(0f, 128f, 0f);
            var mh = _cave.Shape(PrimitiveType.Cube, "MinuteBar", goldSoft, _minuteHand);
            mh.localPosition = new Vector3(0f, 0f, 11.2f);
            mh.localScale = new Vector3(0.14f, 0.02f, 22.4f);
        }

        private void BuildBookcases(Material woodMat, Material bookMatA, Material bookMatB)
        {
            _bookcaseRing = new GameObject("BookcaseRing").transform;
            _bookcaseRing.SetParent(_cave.transform, false);

            // Broken ring of 12 curved/angled bookcases (12 to 18 m tall) standing beyond the edge
            // Leave south bridge (~270°) and north moon (~90°) framed open
            float[] anglesDeg = { -55f, -30f, -6f, 18f, 42f, 64f, 116f, 138f, 162f, 186f, 210f, 235f };
            for (int i = 0; i < anglesDeg.Length; i++)
            {
                float a = anglesDeg[i] * Mathf.Deg2Rad;
                float dist = _cave.Radius + _cave.R(4.2f, 7.0f);
                float tall = _cave.R(12.5f, 18.0f);
                float wide = _cave.R(5.4f, 7.2f);
                float baseY = 0f;

                var host = new GameObject($"Bookcase_{i}").transform;
                host.SetParent(_bookcaseRing, false);
                host.localPosition = new Vector3(Mathf.Cos(a) * dist, baseY, Mathf.Sin(a) * dist);
                float faceInward = Mathf.Atan2(-Mathf.Cos(a), -Mathf.Sin(a)) * Mathf.Rad2Deg;
                host.localRotation = Quaternion.Euler(0f, faceInward, 0f);

                var wood = new EterniusBoxes();
                var booksA = new EterniusBoxes();
                var booksB = new EterniusBoxes();

                // Back panel, side uprights, top cornice, bottom plinth
                wood.Box(new Vector3(0f, tall * 0.5f, -0.75f), new Vector3(wide, tall, 0.35f), Quaternion.identity);
                wood.Box(new Vector3(-wide * 0.48f, tall * 0.5f, 0f), new Vector3(0.45f, tall, 1.7f), Quaternion.identity);
                wood.Box(new Vector3(wide * 0.48f, tall * 0.5f, 0f), new Vector3(0.45f, tall, 1.7f), Quaternion.identity);
                wood.Box(new Vector3(0f, tall + 0.35f, 0.1f), new Vector3(wide + 0.7f, 0.7f, 2.0f), Quaternion.identity);
                wood.Box(new Vector3(0f, 0.4f, 0.1f), new Vector3(wide + 0.5f, 0.8f, 1.9f), Quaternion.identity);

                // the pier it stands on, going down out of sight
                wood.Box(new Vector3(0f, -9f, 0f), new Vector3(wide + 1.1f, 18f, 2.8f), Quaternion.identity);

                // Shelves & book rows
                int shelves = Mathf.Max(5, Mathf.FloorToInt(tall / 2.2f));
                float step = (tall - 1.2f) / shelves;
                for (int s = 0; s < shelves; s++)
                {
                    float sy = 0.8f + s * step;
                    wood.Box(new Vector3(0f, sy, 0f), new Vector3(wide - 0.5f, 0.24f, 1.5f), Quaternion.identity);
                    float bookY = sy + step * 0.42f;
                    float bh = step * 0.68f;
                    var target = (s + i) % 2 == 0 ? booksA : booksB;
                    target.Box(new Vector3(-wide * 0.22f, bookY, 0.12f), new Vector3(wide * 0.38f, bh, 1.05f), Quaternion.identity);
                    var other = (s + i) % 2 == 0 ? booksB : booksA;
                    other.Box(new Vector3(wide * 0.22f, bookY, 0.12f), new Vector3(wide * 0.36f, bh * 0.9f, 1.05f), Quaternion.identity);
                }

                AttachTo(wood, host, "Wood", woodMat);
                AttachTo(booksA, host, "BooksA", bookMatA);
                AttachTo(booksB, host, "BooksB", bookMatB);

                _cases.Add(new FloatingCase
                {
                    Root = host,
                    BaseY = baseY,
                    Phase = _cave.R(0f, Mathf.PI * 2f),
                    Amp = 0f,
                });
            }
        }

        private void BuildCandles()
        {
            var waxMat = _cave.Lit(null, null, new Color(0.86f, 0.80f, 0.72f), 0.2f);
            var flameMat = _cave.Unlit(CandleGold * 2.8f);
            var root = new GameObject("FloatingCandles").transform;
            root.SetParent(_cave.transform, false);

            // candles standing along the bridge and round the edge of the floor, and some hanging high overhead
            for (int i = 0; i < 180; i++)
            {
                float tall = i < 120 ? _cave.R(0.7f, 1.7f) : _cave.R(0.45f, 1.05f);
                float thick = i < 120 ? 0.26f : 0.14f;
                Vector3 pos;
                if (i < 42)
                {
                    // Along both sides of the 20 m bridge
                    float side = i % 2 == 0 ? -1f : 1f;
                    float z = Mathf.Lerp(-_cave.Radius - _cave.EntryLength + 0.6f, -_cave.Radius - 0.4f, (i / 2) / 20f);
                    pos = new Vector3(side * (_cave.EntryWidth * 0.5f - 0.15f), 0.36f + tall * 0.5f, z);
                }
                else if (i < 120)
                {
                    // in little groups of three round the rim, leaving the way in clear
                    float a = Mathf.PI * (-0.44f + 1.88f * ((i - 42) / 3) / 25f) + _cave.R(-0.025f, 0.025f);
                    float d = _cave.Radius - _cave.R(0.7f, 1.7f);
                    pos = new Vector3(Mathf.Cos(a) * d, tall * 0.5f, Mathf.Sin(a) * d);
                }
                else
                {
                    float a = _cave.R(0f, Mathf.PI * 2f);
                    float d = _cave.R(_cave.Radius * 0.62f, _cave.Radius + 7.5f);
                    pos = new Vector3(Mathf.Cos(a) * d, _cave.R(13f, 24f), Mathf.Sin(a) * d);
                }

                var cRoot = new GameObject("Candle").transform;
                cRoot.SetParent(root, false);
                cRoot.localPosition = pos;

                var wax = _cave.Shape(PrimitiveType.Cylinder, "Wax", waxMat, cRoot);
                wax.localPosition = Vector3.zero;
                wax.localScale = new Vector3(thick, tall * 0.5f, thick);

                var flame = _cave.Shape(PrimitiveType.Sphere, "Flame", flameMat, cRoot);
                flame.localPosition = Vector3.up * (tall * 0.5f + 0.16f);
                flame.localScale = new Vector3(0.18f, 0.30f, 0.18f);

                _candles.Add(new FloatingCandle
                {
                    Root = cRoot,
                    Flame = flame,
                    BaseY = pos.y,
                    Phase = _cave.R(0f, Mathf.PI * 2f),
                    Z = pos.z,
                    Extinguished = false,
                });
            }

            // 6 soft warm candle point lights around the platform so the floor feels candlelit
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI * 2f / 6f + 0.4f;
                var lt = new GameObject($"CandleLight_{i}").AddComponent<Light>();
                lt.transform.SetParent(root, false);
                lt.transform.localPosition = new Vector3(Mathf.Cos(a) * 20f, 5.5f, Mathf.Sin(a) * 20f);
                lt.type = LightType.Point;
                lt.color = CandleGold;
                lt.range = 24f;
                lt.intensity = 22f;
                lt.shadows = LightShadows.None;
                _candleLights.Add(lt);
            }
        }

        private void BuildReadingStands(Material woodMat, Material goldLine)
        {
            var pageMat = _cave.Unlit(new Color(1.3f, 1.15f, 0.85f));
            var root = new GameObject("ReadingStands").transform;
            root.SetParent(_cave.transform, false);

            // Tall reading stand beside each seer keeper (seers at ±10, 7)
            foreach (float side in new[] { -1f, 1f })
            {
                var at = new Vector3(side * 13.0f, 0f, 7.0f);
                var stand = new GameObject("ReadingStand").transform;
                stand.SetParent(root, false);
                stand.localPosition = at;
                stand.localRotation = Quaternion.Euler(0f, side * -18f, 0f);

                var basePlinth = _cave.Shape(PrimitiveType.Cube, "Base", woodMat, stand);
                basePlinth.localPosition = Vector3.up * 0.25f;
                basePlinth.localScale = new Vector3(1.5f, 0.5f, 1.5f);

                var post = _cave.Shape(PrimitiveType.Cube, "Post", woodMat, stand);
                post.localPosition = Vector3.up * 1.65f;
                post.localScale = new Vector3(0.55f, 2.5f, 0.55f);

                var desk = _cave.Shape(PrimitiveType.Cube, "Desk", woodMat, stand);
                desk.localPosition = Vector3.up * 3.05f;
                desk.localRotation = Quaternion.Euler(28f, 0f, 0f);
                desk.localScale = new Vector3(1.7f, 0.18f, 1.25f);

                var tome = _cave.Shape(PrimitiveType.Cube, "OpenTome", pageMat, stand);
                tome.localPosition = Vector3.up * 3.18f;
                tome.localRotation = Quaternion.Euler(28f, 0f, 0f);
                tome.localScale = new Vector3(1.25f, 0.08f, 0.85f);

                var trim = _cave.Shape(PrimitiveType.Cube, "StandTrim", goldLine, stand);
                trim.localPosition = Vector3.up * 2.85f;
                trim.localScale = new Vector3(0.75f, 0.10f, 0.75f);

                var col = stand.gameObject.AddComponent<BoxCollider>();
                col.center = Vector3.up * 1.6f;
                col.size = new Vector3(1.6f, 3.2f, 1.6f);
            }
        }

        private void BuildWaitingRaven(EterniusAssetCatalog catalog)
        {
            if (!Application.isPlaying) return;
            var lair = _cave.Lair;
            var holder = new GameObject("WaitingRaven");
            holder.transform.SetParent(_cave.transform, false);
            holder.transform.position = lair;

            // Raven standing in the middle, wings folded
            _cave.SpawnWaitingBossFigure(catalog, holder.transform, "raven", _cave.Style.BossTargetHeight, lair, 180f, _cave.Style.DangerColor);

            // Folded dark feather wings tucked behind Raven's shoulders
            var featherMat = _cave.Lit(null, null, new Color(0.06f, 0.05f, 0.10f), 0.35f);
            if (featherMat.HasProperty("_EmissionColor"))
            {
                featherMat.EnableKeyword("_EMISSION");
                featherMat.SetColor("_EmissionColor", _cave.Style.DangerColor * 0.25f);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                var wing = new GameObject(side < 0 ? "FoldedWingL" : "FoldedWingR").transform;
                wing.SetParent(holder.transform, false);
                wing.localPosition = new Vector3(side * 1.15f, 3.6f, 0.85f);
                wing.localRotation = Quaternion.Euler(10f, side * -28f, side * -12f);
                for (int f = 0; f < 5; f++)
                {
                    var plume = _cave.Shape(PrimitiveType.Cube, $"Plume_{f}", featherMat, wing);
                    plume.localPosition = new Vector3(side * f * 0.16f, -f * 0.55f, f * 0.12f);
                    plume.localRotation = Quaternion.Euler(6f, 0f, side * (8f + f * 3f));
                    plume.localScale = new Vector3(0.22f, 3.6f - f * 0.35f, 0.85f);
                }
            }

            // Slow whirl of 36 black feathers orbiting around Raven
            for (int i = 0; i < 36; i++)
            {
                var f = _cave.Shape(PrimitiveType.Cube, $"WhirlFeather_{i}", featherMat, holder.transform);
                f.localScale = new Vector3(0.14f, 0.05f, 0.85f);
                _whirlFeathers.Add(f);
            }

            var ravenLight = new GameObject("RavenSpotLight").AddComponent<Light>();
            ravenLight.transform.SetParent(holder.transform, false);
            ravenLight.transform.localPosition = new Vector3(0f, 7.5f, -3.5f);
            ravenLight.type = LightType.Point;
            ravenLight.color = new Color(0.85f, 0.72f, 1f);
            ravenLight.range = 24f;
            ravenLight.intensity = 65f;
            ravenLight.shadows = LightShadows.None;

            _cave.SetWaiting(holder);
        }

        public override void OnPhase2(EterniusBoss boss)
        {
            _phase2 = true;
            _phase2Time = 0f;

            // Keep the floor clearly readable even as the candles blow out and the moon turns blood-red
            RenderSettings.ambientSkyColor = new Color(0.68f, 0.54f, 0.82f);
            RenderSettings.ambientEquatorColor = new Color(0.56f, 0.44f, 0.68f);
            RenderSettings.ambientGroundColor = new Color(0.32f, 0.24f, 0.40f);
        }

        public override void Tick(float dt)
        {
            float t = Time.time;

            // Slow floor clock rotation
            if (_hourHand != null) _hourHand.localRotation = Quaternion.Euler(0f, t * 1.2f, 0f);
            if (_minuteHand != null) _minuteHand.localRotation = Quaternion.Euler(0f, 128f + t * 5.5f, 0f);

            // Drifting bookcases
            for (int i = 0; i < _cases.Count; i++)
            {
                var c = _cases[i];
                if (c.Root == null) continue;
                var p = c.Root.localPosition;
                p.y = c.BaseY + Mathf.Sin(t * 0.55f + c.Phase) * c.Amp;
                c.Root.localPosition = p;
            }

            // Orbiting black feathers while Raven waits
            for (int i = 0; i < _whirlFeathers.Count; i++)
            {
                var f = _whirlFeathers[i];
                if (f == null) continue;
                float a = t * 0.75f + i * Mathf.PI * 2f / _whirlFeathers.Count;
                float r = 3.2f + (i % 5) * 0.65f;
                float y = 2.6f + (i % 9) * 0.82f + Mathf.Sin(t * 1.4f + i) * 0.35f;
                f.localPosition = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                f.localRotation = Quaternion.Euler(20f, -a * Mathf.Rad2Deg, 15f);
            }

            // Floating candles gentle bob + Phase 2 front-to-back blowout wave
            float waveZ = -999f;
            if (_phase2)
            {
                _phase2Time += dt;
                float u = Mathf.Clamp01(_phase2Time / 2.4f);
                waveZ = Mathf.Lerp(-_cave.Radius - _cave.EntryLength - 2f, _cave.Radius + 10f, u);

                // Moon turns blood red
                float moonU = Mathf.Clamp01(_phase2Time / 1.8f);
                if (_moonMat != null)
                    _moonMat.SetColor("_BaseColor", Color.Lerp(MoonPale, MoonBlood, moonU));
                if (_moonHaloMat != null)
                {
                    _moonHaloMat.SetColor("_BaseColor", Color.Lerp(new Color(0.75f, 0.78f, 1f, 0.15f), new Color(1f, 0.18f, 0.28f, 0.24f), moonU));
                    if (_moonHaloMat.HasProperty("_EmissionColor"))
                        _moonHaloMat.SetColor("_EmissionColor", Color.Lerp(new Color(0.35f, 0.36f, 0.55f), new Color(0.9f, 0.12f, 0.20f), moonU));
                }
                if (_moonLight != null)
                    _moonLight.color = Color.Lerp(new Color(0.82f, 0.84f, 1f), new Color(1f, 0.45f, 0.52f), moonU);

                // Dim candle point lights smoothly without darkening the floor
                foreach (var lt in _candleLights)
                    if (lt != null) lt.intensity = Mathf.Lerp(22f, 6f, u);

                // Bookcase ring circles the room
                if (_bookcaseRing != null)
                {
                    _ringAngle += 6.5f * dt;
                    _bookcaseRing.localRotation = Quaternion.Euler(0f, _ringAngle, 0f);
                }
            }

            for (int i = 0; i < _candles.Count; i++)
            {
                var c = _candles[i];
                if (c.Root == null) continue;
                var p = c.Root.localPosition;
                if (c.BaseY > 5f) p.y = c.BaseY + Mathf.Sin(t * 1.1f + c.Phase) * 0.25f; // only the hanging ones drift
                c.Root.localPosition = p;

                if (_phase2 && !c.Extinguished && c.Z <= waveZ)
                {
                    c.Extinguished = true;
                    if (c.Flame != null) c.Flame.gameObject.SetActive(false);
                    _candles[i] = c;
                }
            }
        }

        private void AttachTo(EterniusBoxes boxes, Transform parent, string name, Material mat)
        {
            boxes.Attach(parent, name, mat);
            var go = parent.Find(name);
            var mf = go != null ? go.GetComponent<MeshFilter>() : null;
            if (mf != null && mf.sharedMesh != null) _cave.Track(mf.sharedMesh);
        }
    }
}
