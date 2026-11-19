using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarmSide.Finale.EditorTools
{
    /// <summary>
    /// Builds one mesh out of simple parts (boxes, cylinders, spheres, planes), one sub-mesh per material, with UVs in
    /// metres / tile so textures keep their size on parts of any size. Used for the architecture and the prop prefabs:
    /// every prop is a single MeshFilter + MeshRenderer, which keeps the object count low and makes "replace the mesh
    /// in the prefab" a one-field change. Unity front faces: Cross(b - a, c - a) points toward the viewer.
    /// </summary>
    internal class MeshBuilder
    {
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<Material> materials = new List<Material>();
        readonly List<List<int>> subMeshes = new List<List<int>>();

        /// <summary>Applied to every part added afterwards (e.g. to lay a whole robot head on its side).</summary>
        public Matrix4x4 Matrix = Matrix4x4.identity;

        public bool IsEmpty => verts.Count == 0;

        List<int> Sub(Material m)
        {
            int i = materials.IndexOf(m);
            if (i < 0)
            {
                materials.Add(m);
                subMeshes.Add(new List<int>());
                i = materials.Count - 1;
            }
            return subMeshes[i];
        }

        int Vertex(Vector3 p, Vector3 n, Vector2 uv)
        {
            verts.Add(Matrix.MultiplyPoint3x4(p));
            normals.Add(Matrix.MultiplyVector(n).normalized);
            uvs.Add(uv);
            return verts.Count - 1;
        }

        /// <summary>Quad a-b-c-d (around the edge) with per-corner normals; oriented so its front faces faceNormal.</summary>
        void Quad(Material m, Vector3[] p, Vector3[] n, Vector2[] uv, Vector3 faceNormal)
        {
            var tris = Sub(m);
            int i0 = Vertex(p[0], n[0], uv[0]);
            int i1 = Vertex(p[1], n[1], uv[1]);
            int i2 = Vertex(p[2], n[2], uv[2]);
            int i3 = Vertex(p[3], n[3], uv[3]);
            bool front = Vector3.Dot(Vector3.Cross(p[1] - p[0], p[2] - p[0]), faceNormal) >= 0f;
            if (front)
            {
                tris.Add(i0); tris.Add(i1); tris.Add(i2);
                tris.Add(i0); tris.Add(i2); tris.Add(i3);
            }
            else
            {
                tris.Add(i0); tris.Add(i2); tris.Add(i1);
                tris.Add(i0); tris.Add(i3); tris.Add(i2);
            }
        }

        void Triangle(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Vector2 ua, Vector2 ub, Vector2 uc, Vector3 faceNormal)
        {
            var tris = Sub(m);
            int i0 = Vertex(a, na, ua), i1 = Vertex(b, nb, ub), i2 = Vertex(c, nc, uc);
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), faceNormal) >= 0f) { tris.Add(i0); tris.Add(i1); tris.Add(i2); }
            else { tris.Add(i0); tris.Add(i2); tris.Add(i1); }
        }

        static readonly Vector3[,] BoxFaces =
        {
            // normal, u axis, v axis
            { Vector3.right, Vector3.forward, Vector3.up },
            { Vector3.left, Vector3.forward, Vector3.up },
            { Vector3.up, Vector3.right, Vector3.forward },
            { Vector3.down, Vector3.right, Vector3.forward },
            { Vector3.forward, Vector3.right, Vector3.up },
            { Vector3.back, Vector3.right, Vector3.up },
        };

        /// <summary>Box centred at center, size before rotation. UVs = (box-space position + center) / tile.</summary>
        public void Box(Material m, Vector3 center, Vector3 size, Quaternion rotation, float tile = 1f)
        {
            Vector3 h = size * 0.5f;
            tile = Mathf.Max(0.01f, tile);
            for (int f = 0; f < 6; f++)
            {
                Vector3 n = BoxFaces[f, 0], u = BoxFaces[f, 1], v = BoxFaces[f, 2];
                float hn = Mathf.Abs(Vector3.Dot(h, n)), hu = Mathf.Abs(Vector3.Dot(h, u)), hv = Mathf.Abs(Vector3.Dot(h, v));
                var p = new Vector3[4];
                var uv = new Vector2[4];
                var ns = new Vector3[4];
                float[] su = { -1f, 1f, 1f, -1f }, sv = { -1f, -1f, 1f, 1f };
                for (int k = 0; k < 4; k++)
                {
                    Vector3 local = n * hn + u * (su[k] * hu) + v * (sv[k] * hv);
                    p[k] = center + rotation * local;
                    ns[k] = rotation * n;
                    uv[k] = new Vector2(Vector3.Dot(local + center, u), Vector3.Dot(local + center, v)) / tile;
                }
                Quad(m, p, ns, uv, rotation * n);
            }
        }

        /// <summary>Axis-aligned box between two corners.</summary>
        public void BoxMinMax(Material m, Vector3 min, Vector3 max, float tile = 1f) =>
            Box(m, (min + max) * 0.5f, max - min, Quaternion.identity, tile);

        /// <summary>Cylinder along rotation * up, centred at center.</summary>
        public void Cylinder(Material m, Vector3 center, float radius, float height, Quaternion rotation, int segments = 12, float tile = 1f, bool caps = true)
        {
            segments = Mathf.Max(3, segments);
            tile = Mathf.Max(0.01f, tile);
            float hh = height * 0.5f;
            float circumference = 2f * Mathf.PI * radius;
            Vector3 axis = rotation * Vector3.up;
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2f / segments, a1 = (i + 1) * Mathf.PI * 2f / segments;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 n0 = rotation * d0, n1 = rotation * d1;
                var p = new[]
                {
                    center + rotation * (d0 * radius + Vector3.down * hh),
                    center + rotation * (d1 * radius + Vector3.down * hh),
                    center + rotation * (d1 * radius + Vector3.up * hh),
                    center + rotation * (d0 * radius + Vector3.up * hh),
                };
                float u0 = (float)i / segments * circumference / tile, u1 = (float)(i + 1) / segments * circumference / tile;
                float v0 = -hh / tile, v1 = hh / tile;
                var uv = new[] { new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1) };
                Quad(m, p, new[] { n0, n1, n1, n0 }, uv, (n0 + n1).normalized);

                if (!caps) continue;
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 c = center + axis * (hh * s);
                    Vector3 e0 = c + rotation * (d0 * radius), e1 = c + rotation * (d1 * radius);
                    Vector3 cn = axis * s;
                    Triangle(m, c, e0, e1, cn, cn, cn,
                        Vector2.zero, new Vector2(d0.x, d0.z) * radius / tile, new Vector2(d1.x, d1.z) * radius / tile, cn);
                }
            }
        }

        /// <summary>Ellipsoid (radii before rotation).</summary>
        public void Sphere(Material m, Vector3 center, Vector3 radii, Quaternion rotation, int longitude = 12, int latitude = 8)
        {
            longitude = Mathf.Max(3, longitude);
            latitude = Mathf.Max(2, latitude);
            for (int j = 0; j < latitude; j++)
            {
                float t0 = Mathf.PI * j / latitude, t1 = Mathf.PI * (j + 1) / latitude;
                for (int i = 0; i < longitude; i++)
                {
                    float p0 = 2f * Mathf.PI * i / longitude, p1 = 2f * Mathf.PI * (i + 1) / longitude;
                    Vector3 a = Dir(t0, p0), b = Dir(t0, p1), c = Dir(t1, p1), d = Dir(t1, p0);
                    var pts = new[] { Pt(a), Pt(b), Pt(c), Pt(d) };
                    var ns = new[] { rotation * a, rotation * b, rotation * c, rotation * d };
                    var uv = new[]
                    {
                        new Vector2((float)i / longitude, 1f - (float)j / latitude), new Vector2((float)(i + 1) / longitude, 1f - (float)j / latitude),
                        new Vector2((float)(i + 1) / longitude, 1f - (float)(j + 1) / latitude), new Vector2((float)i / longitude, 1f - (float)(j + 1) / latitude),
                    };
                    Vector3 faceN = rotation * (a + b + c + d).normalized;
                    if (j == 0) Triangle(m, pts[0], pts[2], pts[3], ns[0], ns[2], ns[3], uv[0], uv[2], uv[3], faceN);
                    else if (j == latitude - 1) Triangle(m, pts[0], pts[1], pts[2], ns[0], ns[1], ns[2], uv[0], uv[1], uv[2], faceN);
                    else Quad(m, pts, ns, uv, faceN);
                }
            }

            Vector3 Dir(float theta, float phi) => new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(phi));
            Vector3 Pt(Vector3 dir) => center + rotation * Vector3.Scale(dir, radii);
        }

        /// <summary>A single-sided rectangle facing rotation * up (horizontal by default).</summary>
        public void Plane(Material m, Vector3 center, Vector2 size, Quaternion rotation, float tile = 1f)
        {
            tile = Mathf.Max(0.01f, tile);
            Vector3 u = rotation * Vector3.right, v = rotation * Vector3.forward, n = rotation * Vector3.up;
            float hx = size.x * 0.5f, hz = size.y * 0.5f;
            var p = new[] { center - u * hx - v * hz, center + u * hx - v * hz, center + u * hx + v * hz, center - u * hx + v * hz };
            var uv = new[] { new Vector2(0f, 0f), new Vector2(size.x / tile, 0f), new Vector2(size.x / tile, size.y / tile), new Vector2(0f, size.y / tile) };
            Quad(m, p, new[] { n, n, n, n }, uv, n);
        }

        public Mesh Build(string meshName, out Material[] usedMaterials)
        {
            var mesh = new Mesh { name = meshName };
            mesh.indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = subMeshes.Count;
            for (int i = 0; i < subMeshes.Count; i++) mesh.SetTriangles(subMeshes[i], i);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            usedMaterials = materials.ToArray();
            return mesh;
        }

        /// <summary>Save (or overwrite in place, keeping the GUID) a mesh asset.</summary>
        public static Mesh Save(Mesh mesh, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, existing);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        public static int Triangles(Mesh m)
        {
            if (m == null) return 0;
            long n = 0;
            for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i);
            return (int)(n / 3);
        }
    }
}
