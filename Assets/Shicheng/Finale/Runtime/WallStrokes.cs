using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarmSide.Finale
{
    /// <summary>A single-line alphabet. Each pair is an X/Y point on an eight-unit grid; spaces lift the pen.</summary>
    internal sealed class WallStrokes
    {
        const float Grid = 8f;
        const string UnknownGlyph = "0607183847463532 2122";
        public const float LetterAdvance = 0.76f;

        readonly struct Stroke
        {
            public readonly Vector2 Start, End;
            public readonly float Depth, Width, Length;

            public Stroke(Vector2 start, Vector2 end, float depth, float width)
            {
                Start = start;
                End = end;
                Depth = depth;
                Width = width;
                Length = Vector2.Distance(start, end);
            }
        }

        static readonly List<Vector3> vertices = new List<Vector3>();
        static readonly List<Vector3> normals = new List<Vector3>();
        static readonly List<int> indices = new List<int>();
        readonly List<Stroke> strokes = new List<Stroke>();
        float totalLength;

        public void AddLine(Vector2 start, Vector2 end, float width, float depth = 0f)
        {
            var stroke = new Stroke(start, end, depth, width);
            if (stroke.Length <= 0f) return;
            totalLength += stroke.Length;
            strokes.Add(stroke);
        }

        public void AddText(string text, Vector2 origin, float height, float width)
        {
            foreach (char character in text)
            {
                string glyph = Glyph(character);
                int i = 0;
                while (i < glyph.Length)
                {
                    Vector2 previous = Point(glyph, i);
                    i += 2;
                    while (i < glyph.Length && glyph[i] != ' ')
                    {
                        Vector2 next = Point(glyph, i);
                        AddLine(origin + previous * height, origin + next * height, width);
                        previous = next;
                        i += 2;
                    }
                    i++;
                }
                origin.x += height * LetterAdvance;
            }
        }

        static Vector2 Point(string glyph, int index) =>
            new Vector2((glyph[index] - '0') / Grid, (glyph[index + 1] - '0') / Grid - 0.5f);

        public Mesh CreateMesh(Transform parent, string objectName, Material material, bool animated, Color? pigment)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(parent, false);
            var mesh = new Mesh { name = objectName };
            if (animated) mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (pigment.HasValue)
            {
                var properties = new MaterialPropertyBlock();
                properties.SetColor("_BaseColor", pigment.Value);
                renderer.SetPropertyBlock(properties);
            }
            Draw(mesh, animated ? 0f : 1f);
            return mesh;
        }

        public void Draw(Mesh mesh, float progress)
        {
            vertices.Clear();
            normals.Clear();
            indices.Clear();
            float remaining = Mathf.Clamp01(progress) * totalLength;
            foreach (var stroke in strokes)
            {
                if (remaining <= 0f) break;
                float length = Mathf.Min(remaining, stroke.Length);
                Vector2 direction = (stroke.End - stroke.Start) / stroke.Length;
                Vector2 tangent = direction * (stroke.Width * 0.5f);
                Vector2 side = new Vector2(-tangent.y, tangent.x);
                Vector2 start = stroke.Start - tangent;
                Vector2 end = stroke.Start + direction * length + tangent;
                int vertex = vertices.Count;
                AddVertex(start - side, stroke.Depth);
                AddVertex(start + side, stroke.Depth);
                AddVertex(end + side, stroke.Depth);
                AddVertex(end - side, stroke.Depth);
                indices.Add(vertex);
                indices.Add(vertex + 1);
                indices.Add(vertex + 2);
                indices.Add(vertex);
                indices.Add(vertex + 2);
                indices.Add(vertex + 3);
                remaining -= stroke.Length;
            }

            mesh.Clear();
            if (vertices.Count == 0) return;
            mesh.indexFormat = vertices.Count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(indices, 0);
        }

        static void AddVertex(Vector2 point, float depth)
        {
            vertices.Add(new Vector3(point.x, point.y, depth));
            normals.Add(Vector3.back);
        }

        internal static bool Supports(char character) => character == '?' || Glyph(character) != UnknownGlyph;

        static string Glyph(char character) => character switch
        {
            'A' => "01284551 1353",       'a' => "551504021151 5551",
            'B' => "0118183847463531 15454553524101", 'b' => "0801 0415455452411102",
            'C' => "573818070201115147",  'c' => "551504021151",
            'D' => "0108183847524101",    'd' => "5851 54150402114152",
            'E' => "5808080151 0545",    'e' => "035354451504021151",
            'F' => "580801 0545",        'f' => "5838272121 0545",
            'G' => "57381807020141525333", 'g' => "551504021141525550401000",
            'H' => "0801 5851 0555",      'h' => "0801 0415455451",
            'I' => "0858 2821 0151",      'i' => "2521 2728",
            'J' => "182858 5852411102",   'j' => "4540311000 4748",
            'K' => "0801 580551",         'k' => "0801 550351",
            'L' => "080151",             'l' => "282131",
            'M' => "0108245851",          'm' => "010504152421 2415354451",
            'N' => "01085158",            'n' => "0105 0415455451",
            'O' => "183847524111020718",  'o' => "154554524111020415",
            'P' => "0108183847463505",    'p' => "0005 0415455452411102",
            'Q' => "183847524111020718 3350", 'q' => "55150402114152 5550",
            'R' => "0108183847463505 2551", 'r' => "0105 041535",
            'S' => "5738180706154554411102", 's' => "55150403435352411102",
            'T' => "0858 2821",           't' => "27213151 0545",
            'U' => "080211415258",        'u' => "0502114152 5551",
            'V' => "082158",             'v' => "052155",
            'W' => "0811244158",          'w' => "0511234155",
            'X' => "0851 0158",           'x' => "0551 0155",
            'Y' => "082458 2421",         'y' => "052255 221000",
            'Z' => "08580151",            'z' => "05550151",
            '\'' => "2728",             '.' => "2122",
            ',' => "2211",              '-' => "1444",
            '—' => "0454",              '!' => "2823 2122",
            ' ' => "",
            _ => UnknownGlyph,
        };
    }
}
