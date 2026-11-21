using System.Collections.Generic;
using UnityEngine;

namespace FarmSide.Menu
{
    // Small procedural mesh writer for the M7 menu art. Every primitive is appended in the current
    // local frame (At/Push), so one kit becomes one mesh and one draw call per material.
    // Triangle winding is derived from the intended normal, so primitives are always front-facing.
    sealed class MenuMeshKit
    {
        public enum Uv { Local, Planar, Palette, StripeX }

        readonly List<Vector3> positions = new();
        readonly List<Vector3> normals = new();
        readonly List<Vector2> uvs = new();
        readonly List<int> indices = new();
        Matrix4x4 frame = Matrix4x4.identity;
        Uv mode = Uv.Local;
        Vector2 palette, offset;
        float scale = 2f;

        public int Triangles => indices.Count / 3;

        // An omitted Quaternion parameter is (0,0,0,0); Quaternion's == uses a dot product and cannot detect it.
        internal static Quaternion OrIdentity(Quaternion rotation) =>
            rotation.x == 0f && rotation.y == 0f && rotation.z == 0f && rotation.w == 0f ? Quaternion.identity : rotation;

        public MenuMeshKit Local(float repeatsPerMetre, Vector2 uvOffset = default)
        {
            mode = Uv.Local;
            scale = repeatsPerMetre;
            offset = uvOffset;
            return this;
        }

        public MenuMeshKit Planar(float repeatsPerMetre, Vector2 uvOffset = default)
        {
            mode = Uv.Planar;
            scale = repeatsPerMetre;
            offset = uvOffset;
            return this;
        }

        public MenuMeshKit Stripes(float repeatsPerMetre)
        {
            mode = Uv.StripeX;
            scale = repeatsPerMetre;
            return this;
        }

        public MenuMeshKit Paint(Vector2 paletteUv)
        {
            mode = Uv.Palette;
            palette = paletteUv;
            return this;
        }

        public MenuMeshKit At(Vector3 position, Quaternion rotation, Vector3? size = null)
        {
            frame = Matrix4x4.TRS(position, rotation, size ?? Vector3.one);
            return this;
        }

        public MenuMeshKit At(Matrix4x4 matrix)
        {
            frame = matrix;
            return this;
        }

        public Matrix4x4 Frame => frame;

        Vector2 UvFor(Vector3 world, Vector3 normal, Vector2 local)
        {
            switch (mode)
            {
                case Uv.Palette: return palette;
                case Uv.StripeX: return new Vector2(world.x * scale, 0.5f);
                case Uv.Planar:
                    var a = new Vector3(Mathf.Abs(normal.x), Mathf.Abs(normal.y), Mathf.Abs(normal.z));
                    var p = a.y >= a.x && a.y >= a.z ? new Vector2(world.x, world.z)
                        : a.x >= a.z ? new Vector2(world.z, world.y) : new Vector2(world.x, world.y);
                    return p * scale + offset;
                default: return local * scale + offset;
            }
        }

        int Vertex(Vector3 local, Vector3 localNormal, Vector2 localUv)
        {
            var world = frame.MultiplyPoint3x4(local);
            var normal = frame.MultiplyVector(localNormal).normalized;
            positions.Add(world);
            normals.Add(normal);
            uvs.Add(UvFor(world, normal, localUv));
            return positions.Count - 1;
        }

        void Triangle(int a, int b, int c, Vector3 worldNormal)
        {
            // Unity front faces are clockwise when viewed from the front: cross(b-a, c-a) points along the normal.
            var cross = Vector3.Cross(positions[b] - positions[a], positions[c] - positions[a]);
            if (Vector3.Dot(cross, worldNormal) < 0f) (b, c) = (c, b);
            indices.Add(a);
            indices.Add(b);
            indices.Add(c);
        }

        /// <summary>Planar quad. Corners in order around the edge; the normal decides the visible side.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            float width = Vector3.Distance(a, d), height = Vector3.Distance(a, b);
            // Wood grain runs along the longer side.
            bool wide = width >= height;
            Vector2 L(float x, float y) => wide ? new Vector2(x, y) : new Vector2(y, x);
            int i0 = Vertex(a, normal, L(0f, 0f));
            int i1 = Vertex(b, normal, L(0f, height));
            int i2 = Vertex(c, normal, L(width, height));
            int i3 = Vertex(d, normal, L(width, 0f));
            var n = frame.MultiplyVector(normal).normalized;
            Triangle(i0, i1, i2, n);
            Triangle(i0, i2, i3, n);
        }

        public void TriangleFace(Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
        {
            int i0 = Vertex(a, normal, Vector2.zero);
            int i1 = Vertex(b, normal, new Vector2(0f, Vector3.Distance(a, b)));
            int i2 = Vertex(c, normal, new Vector2(Vector3.Distance(a, c), 0f));
            Triangle(i0, i1, i2, frame.MultiplyVector(normal).normalized);
        }

        public void Box(Vector3 centre, Vector3 size, Quaternion rotation = default)
        {
            rotation = OrIdentity(rotation);
            var half = size * 0.5f;
            Face(Vector3.forward, Vector3.up);
            Face(Vector3.back, Vector3.up);
            Face(Vector3.right, Vector3.up);
            Face(Vector3.left, Vector3.up);
            Face(Vector3.up, Vector3.forward);
            Face(Vector3.down, Vector3.forward);

            void Face(Vector3 n, Vector3 up)
            {
                var right = Vector3.Cross(n, up);
                var c = centre + rotation * Vector3.Scale(n, half);
                var r = rotation * Vector3.Scale(right, half);
                var u = rotation * Vector3.Scale(up, half);
                Quad(c - r - u, c - r + u, c + r + u, c + r - u, rotation * n);
            }
        }

        /// <summary>Two-sided thin panel (awning cloth, paper tags).</summary>
        public void Panel(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            var n = Vector3.Cross(b - a, d - a).normalized;
            Quad(a, b, c, d, n);
            Quad(a, b, c, d, -n);
        }

        /// <summary>Frustum along local +Y from <paramref name="bottom"/>. Flat-shaded sides for a cosy low-poly look.</summary>
        public void Cylinder(Vector3 bottom, float radiusBottom, float radiusTop, float height, int sides,
            Quaternion rotation = default, bool capBottom = true, bool capTop = true)
        {
            rotation = OrIdentity(rotation);
            var up = rotation * Vector3.up;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                var d0 = rotation * new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                var d1 = rotation * new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                var b0 = bottom + d0 * radiusBottom;
                var b1 = bottom + d1 * radiusBottom;
                var t0 = bottom + up * height + d0 * radiusTop;
                var t1 = bottom + up * height + d1 * radiusTop;
                var mid = (d0 + d1).normalized;
                var n = (mid + up * ((radiusBottom - radiusTop) / Mathf.Max(0.0001f, height))).normalized;
                if (radiusTop <= 0.0001f) TriangleFace(b0, t0, b1, n);
                else Quad(b0, t0, t1, b1, n);
                if (capTop && radiusTop > 0.0001f) TriangleFace(bottom + up * height, t0, t1, up);
                if (capBottom && radiusBottom > 0.0001f) TriangleFace(bottom, b0, b1, -up);
            }
        }

        /// <summary>Smooth ellipsoid for produce.</summary>
        public void Ellipsoid(Vector3 centre, Vector3 radii, int rings = 6, int segments = 8)
        {
            int start = positions.Count;
            for (int r = 0; r <= rings; r++)
            {
                float v = Mathf.PI * r / rings;
                for (int s = 0; s <= segments; s++)
                {
                    float u = Mathf.PI * 2f * s / segments;
                    var unit = new Vector3(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u));
                    var p = centre + Vector3.Scale(unit, radii);
                    var n = new Vector3(unit.x / radii.x, unit.y / radii.y, unit.z / radii.z);
                    Vertex(p, n, new Vector2(s / (float)segments, r / (float)rings));
                }
            }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < segments; s++)
                {
                    int a = start + r * (segments + 1) + s, b = a + segments + 1;
                    var outward = normals[a] + normals[b + 1];
                    if (r != 0) Triangle(a, b, a + 1, outward);
                    if (r != rings - 1) Triangle(a + 1, b, b + 1, outward);
                }
        }

        /// <summary>Annulus sector slab. Angles in degrees from +Z towards +X around the local origin.</summary>
        public void Sector(float innerRadius, float outerRadius, float fromDegrees, float toDegrees, float bottom, float top,
            int segments, bool innerFace = true, bool outerFace = true, bool caps = true, bool bottomFace = true)
        {
            Vector3 P(float degrees, float radius, float y)
            {
                float a = degrees * Mathf.Deg2Rad;
                return new Vector3(Mathf.Sin(a) * radius, y, Mathf.Cos(a) * radius);
            }
            Vector3 Out(float degrees)
            {
                float a = degrees * Mathf.Deg2Rad;
                return new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            }

            for (int i = 0; i < segments; i++)
            {
                float a0 = Mathf.Lerp(fromDegrees, toDegrees, i / (float)segments);
                float a1 = Mathf.Lerp(fromDegrees, toDegrees, (i + 1) / (float)segments);
                Quad(P(a0, innerRadius, top), P(a0, outerRadius, top), P(a1, outerRadius, top), P(a1, innerRadius, top), Vector3.up);
                if (bottomFace)
                    Quad(P(a0, innerRadius, bottom), P(a0, outerRadius, bottom), P(a1, outerRadius, bottom), P(a1, innerRadius, bottom), Vector3.down);
                float mid = (a0 + a1) * 0.5f;
                if (innerFace)
                    Quad(P(a0, innerRadius, bottom), P(a0, innerRadius, top), P(a1, innerRadius, top), P(a1, innerRadius, bottom), -Out(mid));
                if (outerFace)
                    Quad(P(a0, outerRadius, bottom), P(a0, outerRadius, top), P(a1, outerRadius, top), P(a1, outerRadius, bottom), Out(mid));
            }
            if (!caps) return;
            var tangentFrom = Quaternion.Euler(0f, fromDegrees, 0f) * Vector3.left;
            var tangentTo = Quaternion.Euler(0f, toDegrees, 0f) * Vector3.right;
            Quad(P(fromDegrees, innerRadius, bottom), P(fromDegrees, innerRadius, top), P(fromDegrees, outerRadius, top),
                P(fromDegrees, outerRadius, bottom), tangentFrom);
            Quad(P(toDegrees, innerRadius, bottom), P(toDegrees, innerRadius, top), P(toDegrees, outerRadius, top),
                P(toDegrees, outerRadius, bottom), tangentTo);
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (positions.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }
    }
}
