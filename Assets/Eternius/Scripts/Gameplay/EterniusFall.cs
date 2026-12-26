using System.Collections.Generic;
using UnityEngine;

namespace Eternius.Gameplay
{
    /// <summary>
    /// Takes a monster to the floor a piece at a time. Two-legged ones follow a recorded fall (sway, knees go, the body
    /// lands and settles); four-legged ones lose their front legs, then the back, then roll over; ones without a
    /// skeleton stagger and roll. The body is always kept resting on the ground.
    /// </summary>
    public class EterniusFall
    {
        // ---- the recorded fall, read once from a character that has one ----
        private static readonly string[] Sources = { "Models/Characters/warrok.glb", "Models/Heroes/et_hero_class_warrior_male.glb" }; // the first is not in the shared project
        private const float Rate = 30f;
        private static readonly string[] Names =
        {
            "Hips", "Spine", "Spine1", "Spine2", "Neck", "Head",
            "LeftShoulder", "LeftArm", "LeftForeArm", "LeftHand", "RightShoulder", "RightArm", "RightForeArm", "RightHand",
            "LeftUpLeg", "LeftLeg", "LeftFoot", "RightUpLeg", "RightLeg", "RightFoot",
        };
        // the limbs are first turned to point the same way as the recorded character's; this is the joint each one points at
        private static readonly Dictionary<string, string> Next = new Dictionary<string, string>
        {
            { "LeftArm", "LeftForeArm" }, { "LeftForeArm", "LeftHand" }, { "RightArm", "RightForeArm" }, { "RightForeArm", "RightHand" },
            { "LeftUpLeg", "LeftLeg" }, { "LeftLeg", "LeftFoot" }, { "RightUpLeg", "RightLeg" }, { "RightLeg", "RightFoot" },
        };
        private static bool _tried;
        private static Quaternion[][] _turns; // [frame][bone]: how far each bone has turned from the rest pose
        private static Vector3[] _hips;       // in hip heights
        private static readonly Dictionary<string, Vector3> _points = new Dictionary<string, Vector3>();

        /// <summary>Reads the recorded fall ahead of time, so the first kill does not stutter.</summary>
        public static void Warm(Core.EterniusAssetCatalog catalog)
        {
            if (_tried || catalog == null) return;
            _tried = true;
            var prefab = catalog.GetPrefab(Sources[0]) ?? catalog.GetPrefab(Sources[1]);
            if (prefab == null) return;
            var go = Object.Instantiate(prefab);
            go.hideFlags = HideFlags.HideAndDontSave;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            var anim = go.GetComponentInChildren<Animation>(true);
            var rig = Rig.Of(go.transform);
            var clip = anim != null && anim["death"] != null ? anim["death"].clip : null;
            if (rig != null && clip != null)
            {
                anim.enabled = false;
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                int n = Mathf.FloorToInt(clip.length * Rate) + 1;
                _turns = new Quaternion[n][];
                _hips = new Vector3[n];
                float high = 1f;
                for (int f = 0; f < n; f++)
                {
                    clip.SampleAnimation(anim.gameObject, f / Rate);
                    _turns[f] = new Quaternion[Names.Length];
                    for (int b = 0; b < Names.Length; b++)
                        _turns[f][b] = rig.Bones[b] == null ? Quaternion.identity : rig.Bones[b].rotation * Quaternion.Inverse(rig.Rest[b]);
                    var p = rig.Bones[0].position;
                    if (f == 0) high = Mathf.Max(0.01f, p.y);
                    _hips[f] = p / high;
                }
                foreach (var pair in Next) _points[pair.Key] = rig.Points(pair.Key);
            }
            Object.Destroy(go);
        }

        /// <summary>True when this body can play the recorded fall.</summary>
        public static bool CanFollow(Transform root) => _turns != null && Rig.Of(root) != null;

        /// <summary>A two-legged skeleton and its rest pose, turned so that it faces +Z with Y up.</summary>
        private class Rig
        {
            public Transform[] Bones;
            public Quaternion[] Rest;
            private Vector3[] _at;

            public Vector3 Points(string bone) =>
                (_at[System.Array.IndexOf(Names, Next[bone])] - _at[System.Array.IndexOf(Names, bone)]).normalized;

            public static Rig Of(Transform root)
            {
                var skin = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (skin == null || skin.sharedMesh == null) return null;
                var binds = skin.sharedMesh.bindposes;
                var rig = new Rig { Bones = new Transform[Names.Length], Rest = new Quaternion[Names.Length], _at = new Vector3[Names.Length] };
                for (int i = 0; i < skin.bones.Length && i < binds.Length; i++)
                {
                    var t = skin.bones[i];
                    if (t == null) continue;
                    int k = System.Array.IndexOf(Names, t.name.Substring(t.name.LastIndexOf(':') + 1));
                    if (k < 0) continue;
                    var m = binds[i].inverse;
                    rig.Bones[k] = t;
                    rig.Rest[k] = Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1));
                    rig._at[k] = m.GetColumn(3);
                }
                foreach (var need in new[] { "Hips", "Spine", "Head", "LeftArm", "RightArm", "LeftUpLeg", "RightUpLeg", "LeftLeg", "RightLeg", "LeftFoot", "RightFoot", "LeftForeArm", "RightForeArm", "LeftHand", "RightHand" })
                    if (rig.Bones[System.Array.IndexOf(Names, need)] == null) return null;

                Vector3 At(string s) => rig._at[System.Array.IndexOf(Names, s)];
                var up = Axis(At("Head") - (At("LeftFoot") + At("RightFoot")) * 0.5f);
                var right = Axis(Vector3.ProjectOnPlane(At("RightUpLeg") - At("LeftUpLeg"), up));
                var toFront = Quaternion.Inverse(Quaternion.LookRotation(Vector3.Cross(right, up), up));
                for (int k = 0; k < Names.Length; k++) { rig.Rest[k] = toFront * rig.Rest[k]; rig._at[k] = toFront * rig._at[k]; }
                return rig;
            }

            private static Vector3 Axis(Vector3 v)
            {
                float x = Mathf.Abs(v.x), y = Mathf.Abs(v.y), z = Mathf.Abs(v.z);
                return x > y && x > z ? new Vector3(Mathf.Sign(v.x), 0f, 0f) : y > z ? new Vector3(0f, Mathf.Sign(v.y), 0f) : new Vector3(0f, 0f, Mathf.Sign(v.z));
            }
        }

        // ---- one monster ----
        private enum Kind { Recorded, FourLegs, Solid }
        private Kind _kind;
        private Transform _root, _body;
        private Quaternion _face;
        private float _ground, _high, _side, _pace, _lift, _drop, _first;
        private bool _begun;
        private Vector3 _bodyAt;
        private Rig _rig;
        private Quaternion[] _aim;
        private float _stand;
        private Vector3 _hipsFrom;
        private readonly List<Transform> _all = new List<Transform>();
        private readonly List<Quaternion> _was = new List<Quaternion>();
        private Transform[][] _legs; // front left, front right, back left, back right
        private Transform _head, _neck;
        private bool _shell, _spider;
        private EterniusCritterGait _critter;

        /// <summary>When the body hits the floor and when it has come to rest, in seconds.</summary>
        public float Lands { get; private set; }
        public float Rests { get; private set; }

        public EterniusFall(Transform root, float high, float? floor = null)
        {
            _root = root;
            _high = high;
            _ground = floor ?? root.position.y;
            _face = Quaternion.Euler(0f, root.eulerAngles.y, 0f);
            _side = Random.value < 0.5f ? -1f : 1f;
            _pace = Random.Range(0.92f, 1.1f); // so a pack does not go down in step
            Weigh();

            _rig = _turns != null ? Rig.Of(root) : null;
            if (_rig != null) StartRecorded();
            else if (FindLegs()) StartFourLegs();
            else StartSolid();
            foreach (var t in _body.GetComponentsInChildren<Transform>(true)) { _all.Add(t); _was.Add(t.localRotation); }
            _bodyAt = _body.position;
        }

        public void Pose(float t)
        {
            t = Mathf.Min(t, Rests) * _pace;
            for (int i = 0; i < _all.Count; i++) if (_all[i] != null) _all[i].localRotation = _was[i];
            _body.position = _bodyAt;
            if (_kind == Kind.Recorded) Recorded(t);
            else if (_kind == Kind.FourLegs) FourLegs(t);
            else Solid(t);
            Rest(t);
        }

        // --- two legs ---
        private const float From = 0.75f, Impact = 2.2f, End = 3.6f;
        private const float Sway = 1.6f, Fall = 1.2f, Turn = 1.55f; // speeds, and the moment the knees go

        private static float ClipTime(float t)
        {
            float sway = (Turn - From) / Sway;
            return t < sway ? From + t * Sway : Mathf.Min(End, Turn + (t - sway) * Fall);
        }

        private void StartRecorded()
        {
            _kind = Kind.Recorded;
            _body = _rig.Bones[0];
            _aim = new Quaternion[Names.Length];
            for (int b = 0; b < Names.Length; b++)
                _aim[b] = Next.ContainsKey(Names[b]) ? Quaternion.FromToRotation(_rig.Points(Names[b]), _points[Names[b]]) : Quaternion.identity;
            _aim[9] = _aim[8]; _aim[13] = _aim[12]; // the hands go with the forearms
            _hipsFrom = _body.position;
            _stand = (_body.position.y - _ground) / Mathf.Max(0.2f, _hips[Mathf.RoundToInt(From * Rate)].y);
            Lands = ((Turn - From) / Sway + (Impact - Turn) / Fall) / _pace;
            Rests = ((Turn - From) / Sway + (End - Turn) / Fall) / _pace;
        }

        private void Recorded(float t)
        {
            float at = ClipTime(t) * Rate;
            int f = Mathf.Clamp((int)at, 0, _turns.Length - 2);
            float mix = Mathf.Clamp01(at - f), ease = Mathf.SmoothStep(0f, 1f, t / 0.25f);
            var now = new Quaternion[Names.Length];
            for (int b = 0; b < Names.Length; b++) if (_rig.Bones[b] != null) now[b] = _rig.Bones[b].rotation; // the pose it died in

            var hips = Vector3.Lerp(_hips[f], _hips[f + 1], mix);
            var first = _hips[Mathf.RoundToInt(From * Rate)];
            var way = hips - first;
            way.x *= _side;
            _body.position = _hipsFrom + _face * way * _stand;
            for (int b = 0; b < Names.Length; b++)
            {
                if (_rig.Bones[b] == null) continue;
                int s = _side > 0f ? b : Other(b);
                var turn = Quaternion.Slerp(_turns[f][s], _turns[f + 1][s], mix);
                if (_side < 0f) turn = new Quaternion(turn.x, -turn.y, -turn.z, turn.w); // seen in a mirror
                _rig.Bones[b].rotation = Quaternion.Slerp(now[b], _face * turn * _aim[b] * _rig.Rest[b], ease);
            }
        }

        private static int Other(int b)
        {
            string n = Names[b];
            string o = n.StartsWith("Left") ? "Right" + n.Substring(4) : n.StartsWith("Right") ? "Left" + n.Substring(5) : n;
            return System.Array.IndexOf(Names, o);
        }

        // --- four legs ---
        private bool FindLegs()
        {
            var found = new Dictionary<string, Transform>();
            foreach (var t in _root.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("tripo::")) found[t.name.Substring(7)] = t;
            if (!found.ContainsKey("Root")) return false;
            _legs = new Transform[4][];
            string[] legs = { "0_Left", "0_Right", "1_Left", "1_Right" };
            for (int i = 0; i < 4; i++)
            {
                var chain = new List<Transform>();
                for (int k = 0; found.TryGetValue($"{legs[i]}_Limb_{k}", out var t); k++) chain.Add(t);
                if (chain.Count == 0) return false;
                _legs[i] = chain.ToArray();
            }
            _body = found["Root"];
            found.TryGetValue("Head_0", out _neck);
            found.TryGetValue("Head_2", out _head);
            return true;
        }

        private void StartFourLegs()
        {
            _kind = Kind.FourLegs;
            Vector3 Mid(int a, int b) => (_legs[a][0].position + _legs[b][0].position) * 0.5f;
            var ahead = Vector3.ProjectOnPlane(Mid(0, 1) - Mid(2, 3), Vector3.up);
            if (ahead.sqrMagnitude > 0.0001f) _face = Quaternion.LookRotation(ahead); // some were modelled facing sideways
            // short legs set wide apart: too squat to roll over, so it drops flat with its legs splayed
            float wide = 0f;
            for (int i = 0; i < 4; i += 2)
                wide += Mathf.Abs(Vector3.Dot(_legs[i][_legs[i].Length - 1].position - _legs[i + 1][_legs[i + 1].Length - 1].position, _face * Vector3.right)) * 0.5f;
            _shell = wide > 1.2f * (Mid(0, 1).y * 0.5f + Mid(2, 3).y * 0.5f - _ground);
            Lands = (_shell ? 0.8f : 1.12f) / _pace;
            Rests = 1.75f / _pace;
        }

        private static float Go(float t, float a, float b) { float u = Mathf.Clamp01((t - a) / (b - a)); return u * u * (3f - 2f * u); }
        private static float Drop(float t, float a, float b) { float u = Mathf.Clamp01((t - a) / (b - a)); return u * u; }
        private static float Knock(float t, float at, float len) => t < at || t > at + len ? 0f : Mathf.Sin((t - at) / len * Mathf.PI);

        private void FourLegs(float t)
        {
            Vector3 fwd = _face * Vector3.forward, right = _face * Vector3.right;
            float jolt = Knock(t, 0f, 0.3f);
            float front = Go(t, 0.12f, 0.5f), back = Go(t, 0.38f, 0.8f);
            float roll = _shell ? 0f : Drop(t, 0.62f, 1.12f);
            float bounce = Knock(t, _shell ? 0.8f : 1.12f, 0.24f);

            // the legs fold under it, each a little after the last
            for (int i = 0; i < 4; i++)
            {
                bool isFront = i < 2;
                float late = (i % 2 == 0) == (_side > 0f) ? 0f : 0.09f;
                float fold = isFront ? Go(t - late, 0.12f, 0.5f) : Go(t - late, 0.38f, 0.8f);
                float limp = Go(t - late, 0.95f, 1.45f); // and go slack once it is down
                float loose = fold * (1f - limp * 0.6f);
                var leg = _legs[i];
                if (_shell)
                {
                    float outward = Vector3.Dot(leg[0].position - _bodyAt, right) >= 0f ? 1f : -1f;
                    Twist(leg[0], fwd, outward * 48f * fold);
                    if (leg.Length > 1) Twist(leg[1], fwd, outward * 24f * fold);
                    continue;
                }
                Twist(leg[0], right, (isFront ? -52f : -44f) * loose);
                if (leg.Length > 1) Twist(leg[1], right, (isFront ? 100f : 92f) * loose);
                if (leg.Length > 2) Twist(leg[2], right, (isFront ? 40f : -48f) * loose);
            }
            // the head is thrown up by the blow, hangs as the front goes, and lands last
            float hang = Go(t, 0.15f, 0.55f), flop = Drop(t, 1.05f, 1.35f);
            if (_neck != null) Twist(_neck, right, -22f * jolt + 24f * hang - 10f * flop);
            if (_head != null) Twist(_head, right, -12f * jolt + 14f * hang + 8f * flop);

            float pitch = -7f * jolt + 15f * (front - back);
            float over = _shell ? 7f * Go(t, 0.5f, 0.85f) : 84f * roll;
            _body.rotation = Quaternion.AngleAxis(_side * (over - 7f * bounce), fwd) * Quaternion.AngleAxis(pitch, right) * _body.rotation;
        }

        private static void Twist(Transform t, Vector3 axis, float degrees) => t.rotation = Quaternion.AngleAxis(degrees, axis) * t.rotation;

        // --- no skeleton ---
        private void StartSolid()
        {
            _kind = Kind.Solid;
            _spider = _root.TryGetComponent<EterniusEnemy>(out var e) && e.ArchetypeId == "spider";
            _body = _root;
            foreach (Transform c in _root) if (c.name == "Model" || c.GetComponentInChildren<MeshRenderer>() != null || c.GetComponentInChildren<EterniusCritterGait>() != null) { _body = c; break; }
            _critter = _body.GetComponentInChildren<EterniusCritterGait>();
            Lands = 1.05f / _pace;
            Rests = 1.7f / _pace;
        }

        private void Solid(float t)
        {
            Vector3 fwd = _face * Vector3.forward, right = _face * Vector3.right;
            float jolt = Knock(t, 0f, 0.28f), knees = Go(t, 0.18f, 0.5f), roll = Drop(t, 0.5f, 1.05f);
            float bounce = Knock(t, 1.05f, 0.26f) - 0.4f * Knock(t, 1.31f, 0.2f);
            float stagger = Mathf.Sin(Mathf.Clamp01(t / 0.6f) * Mathf.PI * 2f) * 9f * (1f - roll);
            if (_critter != null) _critter.Curl(Go(t, 0.45f, 1.2f));
            float over = _spider ? 168f : 82f; // spiders end up on their backs
            _body.rotation = Quaternion.AngleAxis(_side * (roll * over - 9f * bounce + stagger), fwd)
                * Quaternion.AngleAxis(-12f * jolt + 14f * knees * (1f - roll), right) * _body.rotation;
        }

        // ---- keeping it on the ground ----
        private class Shape { public Vector3[] At; public int[] Bone; }
        private static readonly Dictionary<Mesh, Shape> _shapes = new Dictionary<Mesh, Shape>();
        private readonly List<(Renderer r, Shape s, Transform[] bones)> _parts = new List<(Renderer, Shape, Transform[])>();

        private void Weigh()
        {
            foreach (var r in _root.GetComponentsInChildren<Renderer>(true))
            {
                var skin = r as SkinnedMeshRenderer;
                var mesh = skin != null ? skin.sharedMesh : r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null;
                if (mesh == null) continue;
                if (!_shapes.TryGetValue(mesh, out var shape)) _shapes[mesh] = shape = Measure(mesh, skin != null);
                if (shape != null) _parts.Add((r, shape, skin != null ? skin.bones : null));
            }
        }

        private static Shape Measure(Mesh mesh, bool skinned)
        {
            var binds = mesh.bindposes;
            if (!mesh.isReadable)
            {
                if (!skinned) return null;
                var only = new Shape { At = new Vector3[binds.Length], Bone = new int[binds.Length] };
                for (int i = 0; i < binds.Length; i++) only.Bone[i] = i;
                return only;
            }
            var v = mesh.vertices;
            var w = skinned ? mesh.boneWeights : null;
            int step = Mathf.Max(1, v.Length / 700);
            var at = new List<Vector3>();
            var bone = new List<int>();
            for (int i = 0; i < v.Length; i += step)
            {
                int b = skinned && w.Length == v.Length ? w[i].boneIndex0 : -1;
                at.Add(b >= 0 ? binds[b].MultiplyPoint3x4(v[i]) : v[i]);
                bone.Add(b);
            }
            return new Shape { At = at.ToArray(), Bone = bone.ToArray() };
        }

        private readonly List<float> _heights = new List<float>();

        /// <summary>The lowest point of the body as it is posed now, leaving out that share of it: a tail or a sword
        /// must not prop the whole body up.</summary>
        public float Lowest(float ignore = 0f)
        {
            _heights.Clear();
            foreach (var (r, s, bones) in _parts)
            {
                if (r == null || !r.enabled) continue;
                Matrix4x4[] m = null;
                if (bones != null)
                {
                    m = new Matrix4x4[bones.Length];
                    for (int i = 0; i < m.Length; i++) if (bones[i] != null) m[i] = bones[i].localToWorldMatrix;
                }
                var self = r.transform.localToWorldMatrix;
                for (int i = 0; i < s.At.Length; i++)
                    _heights.Add((s.Bone[i] >= 0 && m != null ? m[s.Bone[i]] : self).MultiplyPoint3x4(s.At[i]).y);
            }
            if (_heights.Count == 0) return float.MaxValue;
            _heights.Sort();
            return _heights[(int)((_heights.Count - 1) * ignore)];
        }

        private void Rest(float t)
        {
            float down = Mathf.Clamp01((t - Lands * _pace + 0.45f) / 0.45f);
            float low = Lowest(0.1f * down);
            if (low > 1e6f) return;
            float want = _ground - 0.015f * _high - low; // how far it must move to touch
            if (!_begun) { _begun = true; _first = want; }
            want -= _first * (1f - Mathf.SmoothStep(0f, 1f, t / (Lands * _pace))); // a tail that was already in the floor must not make it hop
            if (_kind == Kind.Recorded && want < 0f) want *= down; // still on its feet: leave it be
            if (want >= _lift || t <= 0f) { _lift = want; _drop = 0f; }
            else
            {
                _drop += 16f * Time.deltaTime; // falls, rather than being pulled
                _lift = Mathf.Max(want, _lift - _drop * Time.deltaTime);
            }
            _body.position += Vector3.up * _lift;
        }
    }
}
