using System.Collections.Generic;
using UnityEngine;

namespace EngagedProductions.Horses
{
    /// <summary>
    /// Tiny low-poly modelling kit: lofted tubes (body, legs, neck...) and boxes, flat shaded
    /// so they match Valheim's faceted look.
    /// </summary>
    internal class MeshKit
    {
        private readonly List<Vector3> _verts = new List<Vector3>();
        private readonly List<int> _tris = new List<int>();
        private readonly Vector3 _pivot;

        /// <param name="pivot">Model-space point that becomes (0,0,0) of the mesh (the bone's position).</param>
        public MeshKit(Vector3 pivot) { _pivot = pivot; }

        public void Tri(Vector3 a, Vector3 b, Vector3 c)
        {
            int i = _verts.Count;
            _verts.Add(a - _pivot); _verts.Add(b - _pivot); _verts.Add(c - _pivot);
            _tris.Add(i); _tris.Add(i + 1); _tris.Add(i + 2);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { Tri(a, b, c); Tri(a, c, d); }

        /// <summary>
        /// A tube through <paramref name="centers"/>; radii.x is the side-to-side width,
        /// radii.y the other axis (height for horizontal tubes, front-back depth for vertical ones).
        /// </summary>
        public MeshKit Loft(Vector3[] centers, Vector2[] radii, int sides = 8, bool capStart = true, bool capEnd = true, float twist = 0f)
        {
            int n = centers.Length;
            var rings = new Vector3[n][];
            for (int i = 0; i < n; i++)
            {
                Vector3 t = (centers[Mathf.Min(i + 1, n - 1)] - centers[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 refv = Mathf.Abs(t.y) > 0.9f ? Vector3.forward : Vector3.up;
                Vector3 right = Vector3.Cross(refv, t).normalized;
                Vector3 up = Vector3.Cross(t, right);
                rings[i] = new Vector3[sides];
                for (int k = 0; k < sides; k++)
                {
                    float a = (k / (float)sides) * Mathf.PI * 2f + twist;
                    rings[i][k] = centers[i] + right * (Mathf.Cos(a) * radii[i].x) + up * (Mathf.Sin(a) * radii[i].y);
                }
            }

            for (int i = 0; i < n - 1; i++)
                for (int k = 0; k < sides; k++)
                {
                    int k1 = (k + 1) % sides;
                    Quad(rings[i][k], rings[i][k1], rings[i + 1][k1], rings[i + 1][k]);
                }

            if (capStart)
                for (int k = 0; k < sides; k++) Tri(centers[0], rings[0][(k + 1) % sides], rings[0][k]);
            if (capEnd)
                for (int k = 0; k < sides; k++) Tri(centers[n - 1], rings[n - 1][k], rings[n - 1][(k + 1) % sides]);
            return this;
        }

        public MeshKit Box(Vector3 center, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            Vector3 P(float x, float y, float z) => center + new Vector3(x * h.x, y * h.y, z * h.z);
            Quad(P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1)); // back
            Quad(P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1));     // front
            Quad(P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1)); // left
            Quad(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1));     // right
            Quad(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1));     // top
            Quad(P(-1, -1, 1), P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1)); // bottom
            return this;
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(_verts);
            mesh.SetTriangles(_tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Adds a child GameObject at <paramref name="pivot"/> (model space) showing the mesh.</summary>
        public static GameObject Part(Transform parent, Vector3 parentModelPos, string name, Mesh mesh, Material mat, Vector3 pivot)
        {
            var go = new GameObject(name);
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pivot - parentModelPos;
            if (mesh != null)
            {
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
            return go;
        }
    }
}
