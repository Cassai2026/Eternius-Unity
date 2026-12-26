using System.Collections.Generic;
using UnityEngine;

namespace Eternius.Gameplay
{
    /// <summary>The spider and the lava lizard were made as solid lumps with nothing inside to move. This gives each a
    /// simple skeleton, worked out from its shape, then walks it: spiders four legs at a time, lizards by opposite corners.</summary>
    public class EterniusCritterGait : MonoBehaviour
    {
        private class Leg
        {
            public Vector3 Hip, Knee, Foot; // where they are on the model as it was made
            public int Side, Pair;
            public Transform Upper, Lower;
        }

        // the shapes inside et_spider.glb and et_lava_lizard.glb: the measurements below only suit these two
        private const string SpiderMesh = "2317bd42", LizardMesh = "bbbfa2b4";

        private static readonly Dictionary<Mesh, Mesh> Rigged = new Dictionary<Mesh, Mesh>();

        private bool _spider;
        private readonly List<Leg> _legs = new List<Leg>();
        private Transform[] _spine; // front to back
        private float[] _at;        // how far forward each spine joint is
        private Transform _root;
        private float _phase, _breath, _walk;

        /// <summary>Does nothing for any other model, or for one already done.</summary>
        public static EterniusCritterGait Dress(GameObject model)
        {
            if (model == null) return null;
            var done = model.GetComponentInChildren<EterniusCritterGait>(true);
            if (done != null) return done;
            foreach (var f in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null || !f.sharedMesh.isReadable) continue;
                bool spider = f.sharedMesh.name.Contains(SpiderMesh);
                if (!spider && !f.sharedMesh.name.Contains(LizardMesh)) continue;
                var gait = f.gameObject.AddComponent<EterniusCritterGait>();
                gait.Build(f, spider);
                return gait;
            }
            return null;
        }

        private void Build(MeshFilter filter, bool spider)
        {
            _spider = spider;
            _breath = Random.value * 6f;
            _phase = Random.value;
            _at = spider ? new[] { 0.06f, -0.04f } : new[] { 0.37f, 0.27f, 0.14f, 0.02f, -0.09f, -0.18f, -0.27f, -0.36f, -0.44f };
            foreach (int side in new[] { -1, 1 })
            {
                if (spider)
                {
                    AddLeg(side, 0, new Vector3(0.08f, 0.17f, 0.10f), new Vector3(0.14f, 0.25f, 0.18f), new Vector3(0.23f, 0.02f, 0.29f));
                    AddLeg(side, 1, new Vector3(0.09f, 0.17f, 0.06f), new Vector3(0.22f, 0.26f, 0.09f), new Vector3(0.40f, 0.03f, 0.14f));
                    AddLeg(side, 2, new Vector3(0.10f, 0.17f, 0.01f), new Vector3(0.24f, 0.29f, -0.03f), new Vector3(0.48f, 0.03f, -0.07f));
                    AddLeg(side, 3, new Vector3(0.10f, 0.17f, -0.03f), new Vector3(0.22f, 0.30f, -0.11f), new Vector3(0.38f, 0.02f, -0.23f));
                }
                else
                {
                    AddLeg(side, 0, new Vector3(0.06f, 0.20f, 0.26f), new Vector3(0.08f, 0.105f, 0.25f), new Vector3(0.09f, 0.02f, 0.28f));
                    AddLeg(side, 1, new Vector3(0.05f, 0.18f, 0.03f), new Vector3(0.08f, 0.09f, 0.00f), new Vector3(0.08f, 0.02f, 0.04f));
                }
            }

            // bones: the spine from front to back, then an upper and a lower for each leg
            _root = new GameObject("Bones").transform;
            _root.SetParent(filter.transform, false);
            _spine = new Transform[_at.Length];
            var bones = new List<Transform>();
            var places = new List<Vector3>();
            int middle = spider ? 0 : 2; // the joint the others hang from
            for (int i = 0; i < _at.Length; i++) _spine[i] = new GameObject("Spine" + i).transform;
            for (int i = 0; i < _at.Length; i++)
            {
                var parent = i == middle ? _root : i < middle ? _spine[i + 1] : _spine[i - 1];
                var at = new Vector3(0f, spider ? 0.17f : Mathf.Lerp(0.07f, 0.2f, Mathf.InverseLerp(-0.45f, 0f, _at[i])), _at[i]);
                _spine[i].SetParent(parent, false);
                bones.Add(_spine[i]);
                places.Add(at);
            }
            foreach (var leg in _legs)
            {
                leg.Upper = new GameObject("Upper").transform;
                leg.Lower = new GameObject("Lower").transform;
                leg.Upper.SetParent(spider ? _spine[0] : leg.Pair == 0 ? _spine[1] : _spine[3], false);
                leg.Lower.SetParent(leg.Upper, false);
                bones.Add(leg.Upper); places.Add(leg.Hip);
                bones.Add(leg.Lower); places.Add(leg.Knee);
            }
            for (int i = 0; i < bones.Count; i++)
            {
                int up = bones.IndexOf(bones[i].parent);
                bones[i].localPosition = places[i] - (up >= 0 ? places[up] : Vector3.zero);
            }

            var source = filter.sharedMesh;
            if (!Rigged.TryGetValue(source, out var mesh) || mesh == null)
            {
                mesh = Instantiate(source);
                mesh.name = source.name + "_rigged";
                var binds = new Matrix4x4[bones.Count];
                for (int i = 0; i < binds.Length; i++) binds[i] = Matrix4x4.Translate(-places[i]);
                var points = source.vertices;
                var weights = new BoneWeight[points.Length];
                var (whose, far) = spider ? TraceLegs(points, source.triangles) : (null, null);
                for (int i = 0; i < points.Length; i++) weights[i] = Weigh(points[i], whose != null ? whose[i] : -1, far != null ? far[i] : 0f);
                mesh.boneWeights = weights;
                mesh.bindposes = binds;
                Rigged[source] = mesh;
            }

            var old = filter.GetComponent<MeshRenderer>();
            var mats = old.sharedMaterials;
            DestroyImmediate(old);
            DestroyImmediate(filter);
            var skin = gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = mesh;
            skin.bones = bones.ToArray();
            skin.sharedMaterials = mats;
            var box = mesh.bounds;
            box.Expand(0.2f);
            skin.localBounds = box;
        }

        private void AddLeg(int side, int pair, Vector3 hip, Vector3 knee, Vector3 foot)
        {
            hip.x *= side; knee.x *= side; foot.x *= side;
            _legs.Add(new Leg { Side = side, Pair = pair, Hip = hip, Knee = knee, Foot = foot });
        }

        // Follows the skin out from every foot: which leg each point belongs to, and how far up that leg it is.
        private (int[] whose, float[] far) TraceLegs(Vector3[] points, int[] faces)
        {
            // corners split for the texture are joined back together first
            var ids = new Dictionary<Vector3Int, int>();
            var to = new int[points.Length];
            var at = new List<Vector3>();
            for (int i = 0; i < points.Length; i++)
            {
                var key = Vector3Int.RoundToInt(points[i] * 5000f);
                if (!ids.TryGetValue(key, out to[i])) { ids[key] = to[i] = at.Count; at.Add(points[i]); }
            }
            var next = new List<int>[at.Count];
            for (int i = 0; i < next.Length; i++) next[i] = new List<int>(8);
            for (int i = 0; i < faces.Length; i += 3)
                for (int k = 0; k < 3; k++)
                {
                    int a = to[faces[i + k]], b = to[faces[i + (k + 1) % 3]];
                    if (a != b) { next[a].Add(b); next[b].Add(a); }
                }

            var leg = new int[at.Count];
            var dist = new float[at.Count];
            var open = new SortedSet<(float d, int i)>();
            for (int i = 0; i < at.Count; i++)
            {
                leg[i] = -1;
                dist[i] = float.MaxValue;
                for (int l = 0; l < _legs.Count; l++)
                    if (at[i].y < 0.05f && Vector3.Distance(at[i], _legs[l].Foot) < 0.05f)
                    {
                        leg[i] = l;
                        dist[i] = Vector3.Distance(at[i], _legs[l].Foot);
                        open.Add((dist[i], i));
                    }
            }
            while (open.Count > 0)
            {
                var (d, i) = open.Min;
                open.Remove((d, i));
                if (d > 0.9f) break;
                foreach (int n in next[i])
                {
                    float far = d + Vector3.Distance(at[i], at[n]);
                    if (far >= dist[n]) continue;
                    if (dist[n] < float.MaxValue) open.Remove((dist[n], n));
                    dist[n] = far;
                    leg[n] = leg[i];
                    open.Add((far, n));
                }
            }

            // loose tufts go with whatever skin is nearest
            var reached = new List<int>();
            for (int i = 0; i < at.Count; i++) if (leg[i] >= 0) reached.Add(i);
            for (int i = 0; i < at.Count; i++)
            {
                if (leg[i] >= 0) continue;
                float near = 0.05f * 0.05f;
                int with = -1;
                for (int k = 0; k < reached.Count; k++)
                {
                    float d = (at[reached[k]] - at[i]).sqrMagnitude;
                    if (d < near) { near = d; with = reached[k]; }
                }
                if (with >= 0) { leg[i] = leg[with]; dist[i] = dist[with]; }
            }
            var whose = new int[points.Length];
            var along = new float[points.Length];
            for (int i = 0; i < points.Length; i++) { whose[i] = leg[to[i]]; along[i] = dist[to[i]]; }
            return (whose, along);
        }

        private BoneWeight Weigh(Vector3 v, int traced, float along)
        {
            // the body: shared between the two nearest spine joints
            int a = 0;
            while (a < _at.Length - 2 && v.z < _at[a + 1]) a++;
            float back = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_at[a], _at[a + 1], v.z));

            // and the nearest leg
            int leg = -1;
            float best = float.MaxValue, limb = 0f, low = 0f;
            if (_spider) leg = traced;
            else for (int i = 0; i < _legs.Count; i++)
            {
                var l = _legs[i];
                if (l.Side * v.x <= 0f) continue;
                float d = Mathf.Abs(v.z - Mathf.Lerp(l.Foot.z, l.Hip.z, 0.5f));
                if (d < best) { best = d; leg = i; }
            }
            if (leg >= 0)
            {
                var l = _legs[leg];
                float x = Mathf.Abs(v.x);
                if (_spider)
                {
                    float shin = Vector3.Distance(l.Foot, l.Knee), whole = shin + Vector3.Distance(l.Knee, l.Hip);
                    limb = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(whole * 1.02f, whole * 0.84f, along));
                    low = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(shin + 0.03f, shin - 0.03f, along));
                }
                else
                {
                    limb = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.20f, 0.12f, v.y)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.045f, x))
                        * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.115f, 0.075f, best));
                    low = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(l.Knee.y + 0.025f, l.Knee.y - 0.025f, v.y));
                }
            }
            int first = _at.Length + Mathf.Max(0, leg) * 2;
            var parts = new List<(int bone, float w)> { (a, (1f - back) * (1f - limb)), (a + 1, back * (1f - limb)), (first, limb * (1f - low)), (first + 1, limb * low) };
            parts.Sort((p, q) => q.w.CompareTo(p.w));
            return new BoneWeight
            {
                boneIndex0 = parts[0].bone, weight0 = parts[0].w, boneIndex1 = parts[1].bone, weight1 = parts[1].w,
                boneIndex2 = parts[2].bone, weight2 = parts[2].w, boneIndex3 = parts[3].bone, weight3 = parts[3].w,
            };
        }

        /// <param name="ground">metres a second over the floor</param>
        /// <param name="bite">0 to 1 and back while it attacks</param>
        public void Pose(float ground, float bite, float dt)
        {
            _breath += dt;
            _walk = Mathf.MoveTowards(_walk, ground > 0.15f ? 1f : 0f, dt * 5f);
            float size = Mathf.Max(0.01f, transform.lossyScale.y);
            float swing = _spider ? 17f : 24f;                           // degrees each way
            float step = (_spider ? 0.19f : 0.15f) * size;               // how far that carries the body
            const float down = 0.58f;                                    // the share of each step the foot is on the floor
            _phase = Mathf.Repeat(_phase + Mathf.Min(ground / step * down, 3.6f) * dt, 1f);

            foreach (var leg in _legs)
            {
                bool other = _spider ? (leg.Pair + (leg.Side > 0 ? 1 : 0)) % 2 == 1 : leg.Pair == 0 == leg.Side > 0;
                float p = Mathf.Repeat(_phase + (other ? 0.5f : 0f) + (_spider ? leg.Pair * 0.04f : 0f), 1f);
                float reach, lift = 0f;
                if (p < down) reach = Mathf.Lerp(1f, -1f, p / down);
                else
                {
                    float q = (p - down) / (1f - down);
                    reach = Mathf.Lerp(-1f, 1f, Mathf.SmoothStep(0f, 1f, q));
                    lift = Mathf.Sin(q * Mathf.PI);
                }
                reach *= _walk;
                lift *= _walk;
                if (_spider)
                {
                    var way = leg.Foot - leg.Hip;
                    way.y = 0f;
                    var hinge = Vector3.Cross(way.normalized, Vector3.up);
                    float rear = leg.Pair == 0 ? bite * 48f : 0f; // the front pair go up as it strikes
                    float fidget = (1f - _walk) * Mathf.Max(0f, Mathf.Sin(_breath * 0.9f + leg.Pair * 1.7f + leg.Side) - 0.93f) * 120f;
                    leg.Upper.localRotation = Quaternion.AngleAxis(-leg.Side * reach * swing, Vector3.up) * Quaternion.AngleAxis(lift * 15f + rear + fidget, hinge);
                    leg.Lower.localRotation = Quaternion.AngleAxis(-lift * 12f - rear * 0.35f, hinge);
                }
                else
                {
                    leg.Upper.localRotation = Quaternion.AngleAxis(-reach * swing - lift * 8f, Vector3.right);
                    leg.Lower.localRotation = Quaternion.AngleAxis(lift * 42f, Vector3.right);
                }
            }

            float round = _phase * Mathf.PI * 2f, breath = Mathf.Sin(_breath * 1.7f);
            if (_spider)
            {
                _root.localPosition = new Vector3(0f, Mathf.Sin(round * 2f) * 0.006f * _walk + breath * 0.003f, 0f);
                _spine[0].localRotation = Quaternion.Euler(-bite * 13f, Mathf.Sin(round) * 2.5f * _walk, 0f);
                _spine[1].localRotation = Quaternion.Euler(breath * 1.6f + bite * 9f, -Mathf.Sin(round) * 5f * _walk, 0f);
                return;
            }
            _root.localPosition = new Vector3(0f, Mathf.Sin(round * 2f) * 0.005f * _walk, 0f);
            float sway = Mathf.Sin(round) * _walk;
            _spine[1].localRotation = Quaternion.Euler(breath * 0.8f, sway * 6f, 0f);
            _spine[0].localRotation = Quaternion.Euler(-bite * 16f + breath, -sway * 6f + (1f - _walk) * Mathf.Sin(_breath * 0.5f) * 9f, 0f);
            _spine[3].localRotation = Quaternion.Euler(0f, sway * 6f, 0f);
            for (int i = 4; i < _spine.Length; i++) // the tail follows in a wave
                _spine[i].localRotation = Quaternion.Euler(0f, Mathf.Sin(round - (i - 3) * 0.75f) * 9f * _walk + Mathf.Sin(_breath * 1.1f - i * 0.6f) * 4.5f * (1f - 0.6f * _walk), 0f);
        }

        /// <summary>A dead spider's legs fold in over it.</summary>
        public void Curl(float amount)
        {
            if (!_spider) return;
            foreach (var leg in _legs)
            {
                var way = leg.Foot - leg.Hip;
                way.y = 0f;
                var hinge = Vector3.Cross(way.normalized, Vector3.up);
                leg.Upper.localRotation = Quaternion.AngleAxis(amount * 22f, hinge);
                leg.Lower.localRotation = Quaternion.AngleAxis(-amount * 72f, hinge);
            }
        }
    }
}
