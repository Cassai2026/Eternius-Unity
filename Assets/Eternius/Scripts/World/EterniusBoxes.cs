using System.Collections.Generic;
using UnityEngine;

namespace Eternius.World
{
    /// <summary>Plain textured boxes gathered into one mesh.</summary>
    internal class EterniusBoxes
    {
        public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>();
        public readonly List<Vector2> UV = new List<Vector2>();
        public readonly List<int> T = new List<int>();

        public void Box(Vector3 centre, Vector3 size, Quaternion turn)
        {
            Vector3 h = size * 0.5f;
            Face(centre, turn, Vector3.up, Vector3.right, Vector3.forward, h.y, h.x, h.z);
            Face(centre, turn, Vector3.down, Vector3.right, Vector3.back, h.y, h.x, h.z);
            Face(centre, turn, Vector3.right, Vector3.back, Vector3.up, h.x, h.z, h.y);
            Face(centre, turn, Vector3.left, Vector3.forward, Vector3.up, h.x, h.z, h.y);
            Face(centre, turn, Vector3.forward, Vector3.right, Vector3.up, h.z, h.x, h.y);
            Face(centre, turn, Vector3.back, Vector3.left, Vector3.up, h.z, h.x, h.y);
        }

        private void Face(Vector3 c, Quaternion turn, Vector3 n, Vector3 u, Vector3 v, float d, float hu, float hv)
        {
            int start = V.Count;
            for (int i = 0; i < 4; i++)
            {
                float su = i == 1 || i == 2 ? 1f : -1f, sv = i >= 2 ? 1f : -1f;
                V.Add(c + turn * (n * d + u * (su * hu) + v * (sv * hv)));
                N.Add(turn * n);
                UV.Add(new Vector2(su * hu, sv * hv) * 0.6f);
            }
            if (Vector3.Dot(Vector3.Cross(u, v), n) > 0f) T.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            else T.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
        }
    
        public void Attach(Transform parent, string name, Material mat)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(V);
            mesh.SetNormals(N);
            mesh.SetUVs(0, UV);
            mesh.SetTriangles(T, 0);
            mesh.RecalculateTangents();
            var part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }
    }
}
