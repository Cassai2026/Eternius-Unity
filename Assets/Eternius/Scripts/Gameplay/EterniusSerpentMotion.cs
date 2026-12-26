using System.Collections.Generic;
using UnityEngine;

namespace Eternius.Gameplay
{
    /// <summary>
    /// Brings the still serpent model to life by bending its mesh: the raised neck and head sway and
    /// breathe while the coil stays on the floor, and it lunges forward when told to strike.
    /// </summary>
    public class EterniusSerpentMotion : MonoBehaviour
    {
        private class Part
        {
            public Mesh mesh;
            public Vector3[] rest;   // as made, in the mesh's own space
            public Vector3[] body;   // the same points in the body's space
            public Vector3[] moved;
            public Vector3[] normals; // in the body's space
            public Vector3[] turned;
            public Matrix4x4 back;
        }

        private readonly List<Part> _parts = new List<Part>();
        private float _low, _height;
        private float _strikeAt = -10f;

        private const int Steps = 256;          // height slices that share one bend
        private const float Coil = 0.26f;       // below this it lies still on the floor
        private const float HeadFrom = 0.68f;   // above this it is all head, and moves as one solid piece
        private Vector3 _neck, _skull;          // where the neck leaves the coil, and the middle of the head
        private readonly Quaternion[] _bend = new Quaternion[Steps];
        private readonly Quaternion[] _look = new Quaternion[Steps];

        private void Start()
        {
            float low = float.MaxValue, high = float.MinValue;
            foreach (var filter in GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh == null || !filter.sharedMesh.isReadable) continue;
                var mesh = Instantiate(filter.sharedMesh);
                mesh.MarkDynamic();
                filter.sharedMesh = mesh;
                var toBody = transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                var part = new Part { mesh = mesh, rest = mesh.vertices, back = toBody.inverse };
                part.body = new Vector3[part.rest.Length];
                part.moved = new Vector3[part.rest.Length];
                var n = mesh.normals;
                part.turned = new Vector3[n.Length];
                part.normals = new Vector3[n.Length];
                for (int i = 0; i < n.Length; i++) part.normals[i] = toBody.MultiplyVector(n[i]).normalized;
                for (int i = 0; i < part.rest.Length; i++)
                {
                    part.body[i] = toBody.MultiplyPoint3x4(part.rest[i]);
                    low = Mathf.Min(low, part.body[i].y);
                    high = Mathf.Max(high, part.body[i].y);
                }
                _parts.Add(part);
            }
            _low = low;
            _height = Mathf.Max(0.01f, high - low);
            _neck = Middle(0.34f, 0.42f);
            _neck.y = _low + Coil * _height;
            _skull = Middle(HeadFrom, 1f);
        }

        private Vector3 Middle(float from, float to)
        {
            var sum = Vector3.zero;
            int count = 0;
            foreach (var part in _parts)
                foreach (var v in part.body)
                {
                    float y = (v.y - _low) / _height;
                    if (y < from || y > to) continue;
                    sum += v;
                    count++;
                }
            return count > 0 ? sum / count : new Vector3(0f, _low + from * _height, 0f);
        }

        public void Strike() => _strikeAt = Time.time;

        private void Update()
        {
            float t = Time.time;
            float p = (t - _strikeAt) / 0.9f;
            // draws back first, then throws itself forward
            // squared sines start and stop gently, so there is no jolt
            float ease = p < 0.3f ? Mathf.Sin(p / 0.3f * Mathf.PI) : Mathf.Sin((p - 0.3f) / 0.7f * Mathf.PI);
            float lunge = p < 0f || p > 1f ? 0f : (p < 0.3f ? -0.35f : 1f) * ease * ease;

            float draw = Mathf.Min(0f, lunge), thrust = Mathf.Max(0f, lunge);
            for (int k = 0; k < Steps; k++)
            {
                float y = k / (Steps - 1f);
                float w = Smooth((y - Coil) / (HeadFrom - Coil));
                float up = Mathf.Min(y, HeadFrom); // everything in the head shares one value, so it stays solid
                // each wave starts low and reaches the head a moment later
                float side = 8f * Mathf.Sin(t * 1.15f - up * 3.2f) + 2.5f * Mathf.Sin(t * 0.53f - up * 2f);
                float nod = 4.5f * Mathf.Sin(t * 0.8f - up * 3.6f) + draw * 34f + thrust * 30f;
                _bend[k] = Quaternion.Euler(nod * w, 0f, side * w);
                float head = Smooth((y - 0.52f) / (HeadFrom - 0.52f));
                float yaw = 13f * Mathf.Sin(t * 0.62f) + 5f * Mathf.Sin(t * 1.4f + 1f);
                _look[k] = Quaternion.Euler(0f, yaw * head * (1f - thrust), 0f);
            }

            var skull = new Vector3(_skull.x, 0f, _skull.z);
            foreach (var part in _parts)
            {
                bool lit = part.normals.Length == part.body.Length;
                for (int i = 0; i < part.body.Length; i++)
                {
                    var v = part.body[i];
                    int k = (int)(Mathf.Clamp01((v.y - _low) / _height) * (Steps - 1));
                    var flat = new Vector3(v.x, 0f, v.z);
                    var turned = skull + _look[k] * (flat - skull);
                    turned.y = v.y;
                    var placed = _neck + _bend[k] * (turned - _neck);
                    // a ripple runs out along the coil and tail; sideways only, so the belly stays down
                    float far = Smooth((new Vector2(v.x - _neck.x, v.z - _neck.z).magnitude / _height - 0.25f) / 0.6f);
                    float low = 1f - Smooth(((v.y - _low) / _height - Coil) / 0.2f);
                    placed.z += Mathf.Sin(t * 1.7f - v.x / _height * 7f) * 0.035f * _height * far * low;
                    part.moved[i] = part.back.MultiplyPoint3x4(placed);
                    if (lit) part.turned[i] = part.back.MultiplyVector(_bend[k] * (_look[k] * part.normals[i])).normalized;
                }
                part.mesh.vertices = part.moved;
                if (lit) part.mesh.normals = part.turned;
                part.mesh.RecalculateBounds();
            }
        }

        private static float Smooth(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        private void OnDestroy()
        {
            foreach (var part in _parts)
                if (part.mesh != null) Destroy(part.mesh);
        }
    }
}
