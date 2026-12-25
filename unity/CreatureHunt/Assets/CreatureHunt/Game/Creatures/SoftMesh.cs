using System.Collections.Generic;
using UnityEngine;

namespace CreatureHunt.Game
{
    /// <summary>
    /// Collects simple shapes into one mesh for Soft.shader: the color in each corner, and how shiny it is in the color's alpha.
    /// An alpha of 0 is a soft shadow on the floor, and red then says how dark it is.
    /// </summary>
    public sealed class SoftMesh
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Color32> colors = new List<Color32>();
        readonly List<int> triangles = new List<int>();
        readonly List<BoneWeight> weights = new List<BoneWeight>();

        const byte DullestAlpha = 10;

        /// <summary>How shiny the next shape is, from 0 (a wall) through 0.28 (soft clay) to 1 (an eye).</summary>
        public float Gloss { get; set; }

        /// <summary>The number of the moving part that the next shape belongs to. Only for ToMovingMesh.</summary>
        public int Bone { get; set; }

        /// <summary>The size of everything so far.</summary>
        public Bounds Bounds
        {
            get
            {
                var bounds = new Bounds(vertices[0], Vector3.zero);
                foreach (Vector3 vertex in vertices)
                    bounds.Encapsulate(vertex);
                return bounds;
            }
        }

        /// <summary>The color as it is stored for something this shiny.</summary>
        public static Color32 Painted(Color32 color, float gloss) =>
            new Color32(color.r, color.g, color.b, (byte)Mathf.Max(DullestAlpha, Mathf.RoundToInt(gloss * 255)));

        void AddPoint(Vector3 point, Vector3 normal, Color32 stored)
        {
            vertices.Add(point);
            normals.Add(normal);
            colors.Add(stored);
            weights.Add(new BoneWeight { boneIndex0 = Bone, weight0 = 1 });
        }

        public void AddShape(Vector3[] points, Vector3[] normalsOfPoints, Color32[] colorsOfPoints, int[] corners)
        {
            int start = vertices.Count;
            for (int i = 0; i < points.Length; i++)
                AddPoint(points[i], normalsOfPoints[i], Painted(colorsOfPoints[i], Gloss));
            foreach (int corner in corners)
                triangles.Add(start + corner);
        }

        /// <summary>
        /// Adds a ball of 80 triangles that is one color at the bottom and another at the top. Bumps above 0 push its points in
        /// and out, like leaves. A simple one has 20 triangles, and one that is seen large has 320.
        /// </summary>
        public void AddBall(Vector3 center, Vector3 radius, Color32 low, Color32 high, float bumps = 0, bool isSimple = false,
            bool isLarge = false)
        {
            var points = new List<Vector3>();
            float g = (1 + Mathf.Sqrt(5)) / 2;
            foreach ((float x, float y, float z) in new[]
                { (-1f, g, 0f), (1f, g, 0f), (-1f, -g, 0f), (1f, -g, 0f), (0f, -1f, g), (0f, 1f, g), (0f, -1f, -g), (0f, 1f, -g), (g, 0f, -1f), (g, 0f, 1f), (-g, 0f, -1f), (-g, 0f, 1f) })
                points.Add(new Vector3(x, y, z).normalized);
            int[] faces = { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
            if (!isSimple)
                faces = Finer(points, faces);
            if (isLarge)
                faces = Finer(points, faces);

            int start = vertices.Count;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 way = points[i];
                float size = 1 + bumps * Mathf.Sin(i * 2.4f + center.x * 40);
                Vector3 normal = new Vector3(way.x / radius.x, way.y / radius.y, way.z / radius.z).normalized;
                AddPoint(center + Vector3.Scale(way, radius) * size, normal, Painted(Color32.Lerp(low, high, way.y * 0.5f + 0.5f), Gloss));
            }
            for (int i = 0; i < faces.Length; i += 3)
                AddTriangle(center, start + faces[i], start + faces[i + 1], start + faces[i + 2]);
        }

        // Cuts each triangle into four and puts the new points on the ball.
        static int[] Finer(List<Vector3> points, int[] faces)
        {
            var middles = new Dictionary<(int, int), int>();
            int Middle(int a, int b)
            {
                (int, int) key = (Mathf.Min(a, b), Mathf.Max(a, b));
                if (!middles.TryGetValue(key, out int middle))
                {
                    middles[key] = middle = points.Count;
                    points.Add((points[a] + points[b]).normalized);
                }
                return middle;
            }
            var finer = new List<int>();
            for (int i = 0; i < faces.Length; i += 3)
            {
                int a = faces[i], b = faces[i + 1], c = faces[i + 2], ab = Middle(a, b), bc = Middle(b, c), ca = Middle(c, a);
                finer.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            return finer.ToArray();
        }

        /// <summary>Adds a round bar from one point to another, with ends of another color. It has 4 triangles for each side.</summary>
        public void AddBar(Vector3 from, Vector3 to, float radius, int sides, Color32 low, Color32 high, Color32 ends)
        {
            Quaternion turn = Quaternion.LookRotation(to - from, Mathf.Abs((to - from).normalized.y) > 0.9f ? Vector3.forward : Vector3.up);
            Vector3 middle = (from + to) / 2, along = (to - from).normalized;
            int start = vertices.Count;
            for (int i = 0; i < sides; i++)
            {
                float angle = i * 2 * Mathf.PI / sides;
                Vector3 way = turn * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
                Color32 side = Painted(Color32.Lerp(low, high, way.y * 0.5f + 0.5f), Gloss), end = Painted(ends, Gloss);
                AddPoint(from + way * radius, way, side);
                AddPoint(to + way * radius, way, side);
                AddPoint(from + way * radius, -along, end);
                AddPoint(to + way * radius, along, end);
            }
            int At(int side, int which) => start + side % sides * 4 + which;
            for (int i = 0; i < sides; i++)
                AddQuad(middle, At(i, 0), At(i + 1, 0), At(i + 1, 1), At(i, 1));
            for (int i = 1; i + 1 < sides; i++)
            {
                AddTriangle(middle, At(0, 2), At(i, 2), At(i + 1, 2));
                AddTriangle(middle, At(0, 3), At(i, 3), At(i + 1, 3));
            }
        }

        /// <summary>Adds a low round cushion that lies on the floor: 3 triangles for each side.</summary>
        public void AddCushion(Vector3 center, float radiusX, float radiusZ, float height, float degrees, Color32 color, int sides = 14)
        {
            Quaternion turn = Quaternion.Euler(0, degrees, 0);
            var outline = new Vector2[sides];
            for (int i = 0; i < sides; i++)
            {
                float angle = i * 2 * Mathf.PI / sides;
                Vector3 p = turn * new Vector3(Mathf.Cos(angle) * radiusX, 0, Mathf.Sin(angle) * radiusZ);
                outline[i] = new Vector2(center.x + p.x, center.z + p.z);
            }
            AddSlab(outline, center.y, center.y + height, 0.35f, color, isOpen: true);
        }

        /// <summary>
        /// Adds a flat thing with a round edge, lying down. Its outline, seen from above, may not have any dents.
        /// </summary>
        /// <param name="round">The part of the way to the middle that the round edge takes.</param>
        /// <param name="isOpen">True to leave out the side and the bottom, for something nobody sees from below.</param>
        public void AddSlab(IReadOnlyList<Vector2> outline, float bottom, float top, float round, Color32 color, bool isOpen = false)
        {
            Vector2 middle = Vector2.zero;
            foreach (Vector2 p in outline)
                middle += p / outline.Count;
            Color32 painted = Painted(color, Gloss);
            int start = vertices.Count, count = outline.Count;
            float edge = isOpen ? bottom : Mathf.Lerp(bottom, top, 0.45f);
            foreach (Vector2 p in outline)
            {
                Vector2 way = (p - middle).normalized, inner = Vector2.Lerp(p, middle, round);
                AddPoint(new Vector3(inner.x, top, inner.y), new Vector3(way.x * 0.15f, 1, way.y * 0.15f).normalized, painted);
                AddPoint(new Vector3(p.x, edge, p.y), new Vector3(way.x, 0.45f, way.y).normalized, painted);
                if (!isOpen)
                {
                    AddPoint(new Vector3(p.x, bottom, p.y), new Vector3(way.x, -0.2f, way.y).normalized, painted);
                    AddPoint(new Vector3(p.x, bottom, p.y), Vector3.down, painted);
                }
            }
            AddPoint(new Vector3(middle.x, top, middle.y), Vector3.up, painted);
            int rings = isOpen ? 2 : 4, center = vertices.Count - 1;
            var inside = new Vector3(middle.x, bottom - (isOpen ? 1 : -0.4f * (top - bottom)), middle.y);
            int At(int i, int ring) => start + i % count * rings + ring;
            for (int i = 0; i < count; i++)
            {
                AddTriangle(inside, center, At(i, 0), At(i + 1, 0));
                AddQuad(inside, At(i, 0), At(i + 1, 0), At(i + 1, 1), At(i, 1));
                if (isOpen)
                    continue;
                AddQuad(inside, At(i, 1), At(i + 1, 1), At(i + 1, 2), At(i, 2));
                if (i > 0 && i + 1 < count)
                    AddTriangle(inside, At(0, 3), At(i, 3), At(i + 1, 3));
            }
        }

        /// <summary>Adds a ring that lies down.</summary>
        public void AddRing(Vector3 center, float radius, float thick, int sides, int round, Color32 color)
        {
            Color32 painted = Painted(color, Gloss);
            int start = vertices.Count;
            for (int i = 0; i < sides; i++)
            {
                float angle = i * 2 * Mathf.PI / sides;
                var way = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                for (int j = 0; j < round; j++)
                {
                    float up = j * 2 * Mathf.PI / round;
                    Vector3 normal = way * Mathf.Cos(up) + Vector3.up * Mathf.Sin(up);
                    AddPoint(center + way * radius + normal * thick, normal, painted);
                }
            }
            int At(int i, int j) => start + i % sides * round + j % round;
            for (int i = 0; i < sides; i++)
            {
                float angle = (i + 0.5f) * 2 * Mathf.PI / sides;
                Vector3 inside = center + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius;
                for (int j = 0; j < round; j++)
                    AddQuad(inside, At(i, j), At(i + 1, j), At(i + 1, j + 1), At(i, j + 1));
            }
        }

        /// <summary>The same outline with round corners. It has to go round its middle one way or the other, without dents.</summary>
        public static Vector2[] Rounded(IReadOnlyList<Vector2> corners, float radius, int parts = 6)
        {
            var outline = new List<Vector2>();
            for (int i = 0; i < corners.Count; i++)
            {
                Vector2 corner = corners[i], before = corners[(i + corners.Count - 1) % corners.Count], after = corners[(i + 1) % corners.Count];
                Vector2 from = corner + (before - corner).normalized * radius, to = corner + (after - corner).normalized * radius;
                for (int part = 0; part <= parts; part++)
                {
                    float at = (float)part / parts;
                    outline.Add(Vector2.Lerp(Vector2.Lerp(from, corner, at), Vector2.Lerp(corner, to, at), at));
                }
            }
            return outline.ToArray();
        }

        /// <summary>Adds a soft shadow just above the floor: 36 triangles.</summary>
        public void AddShadow(Vector3 center, float radiusX, float radiusZ)
        {
            const int sides = 12;
            const float aboveFloor = 0.002f;
            center.y += aboveFloor;
            int start = vertices.Count;
            AddPoint(center, Vector3.up, new Color32(128, 0, 0, 0));
            for (int i = 0; i < sides * 2; i++)
            {
                float angle = i / 2 * 2 * Mathf.PI / sides, away = i % 2 == 0 ? 0.55f : 1;
                AddPoint(center + new Vector3(Mathf.Cos(angle) * radiusX, 0, Mathf.Sin(angle) * radiusZ) * away, Vector3.up,
                    new Color32((byte)(i % 2 == 0 ? 43 : 0), 0, 0, 0));
            }
            int At(int side, int ring) => start + 1 + side % sides * 2 + ring;
            Vector3 below = center + Vector3.down;
            for (int i = 0; i < sides; i++)
            {
                AddTriangle(below, start, At(i, 0), At(i + 1, 0));
                AddQuad(below, At(i, 0), At(i + 1, 0), At(i + 1, 1), At(i, 1));
            }
        }

        /// <summary>A mesh whose parts move by themselves, each about its own point.</summary>
        public Mesh ToMovingMesh(string name, Vector3[] pivots)
        {
            Mesh mesh = ToMesh(name);
            mesh.boneWeights = weights.ToArray();
            var rest = new Matrix4x4[pivots.Length];
            for (int i = 0; i < pivots.Length; i++)
                rest[i] = Matrix4x4.Translate(-pivots[i]);
            mesh.bindposes = rest;
            return mesh;
        }

        /// <summary>Adds a box: 44 triangles, or 12 when it is not rounded.</summary>
        public void AddBox(Vector3 center, Vector3 size, float round, Color32 color, Quaternion turn = default)
        {
            if (turn == default)
                turn = Quaternion.identity;
            Vector3 half = size / 2;
            Vector3 inner = new Vector3(Mathf.Max(0, half.x - round), Mathf.Max(0, half.y - round), Mathf.Max(0, half.z - round));
            int start = vertices.Count;

            // Each corner has three points, one on each side it touches. The normals between them make the edge look round.
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 sign = Sign(corner);
                for (int axis = 0; axis < 3; axis++)
                {
                    Vector3 point = Vector3.Scale(sign, inner);
                    point[axis] = sign[axis] * half[axis];
                    Vector3 normal = Vector3.zero;
                    normal[axis] = sign[axis];
                    AddPoint(center + turn * point, turn * normal, Painted(color, Gloss));
                }
            }

            int At(int corner, int axis) => start + corner * 3 + axis;
            for (int axis = 0; axis < 3; axis++)
            {
                int u = 1 << (axis + 1) % 3, v = 1 << (axis + 2) % 3;
                for (int side = 0; side < 2; side++)
                {
                    int c = side << axis;
                    AddQuad(center, At(c, axis), At(c | u, axis), At(c | u | v, axis), At(c | v, axis));
                }
                if (round <= 0)
                    continue;
                // The four edges that run along this axis.
                int a1 = (axis + 1) % 3, a2 = (axis + 2) % 3, along = 1 << axis;
                for (int edge = 0; edge < 4; edge++)
                {
                    int c = ((edge & 1) << a1) | ((edge >> 1) << a2);
                    AddQuad(center, At(c, a1), At(c | along, a1), At(c | along, a2), At(c, a2));
                }
            }
            if (round > 0)
                for (int corner = 0; corner < 8; corner++)
                    AddTriangle(center, At(corner, 0), At(corner, 1), At(corner, 2));
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            // The floor of a big room has more corners than a small number can count.
            if (vertices.Count > ushort.MaxValue)
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Scales and moves everything so that it stands on y = 0 with this height.</summary>
        public void FitHeight(float height)
        {
            float low = float.MaxValue, high = float.MinValue;
            foreach (Vector3 vertex in vertices)
            {
                low = Mathf.Min(low, vertex.y);
                high = Mathf.Max(high, vertex.y);
            }
            float scale = height / (high - low);
            for (int i = 0; i < vertices.Count; i++)
                vertices[i] = (vertices[i] - new Vector3(0, low, 0)) * scale;
        }

        static Vector3 Sign(int corner) => new Vector3((corner & 1) * 2 - 1, (corner >> 1 & 1) * 2 - 1, (corner >> 2 & 1) * 2 - 1);

        void AddQuad(Vector3 center, int a, int b, int c, int d)
        {
            AddTriangle(center, a, b, c);
            AddTriangle(center, a, c, d);
        }

        // Turns the triangle round if it would face into the box.
        void AddTriangle(Vector3 center, int a, int b, int c)
        {
            Vector3 face = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
            bool outward = Vector3.Dot(face, vertices[a] - center + (vertices[b] - center) + (vertices[c] - center)) > 0;
            triangles.Add(a);
            triangles.Add(outward ? b : c);
            triangles.Add(outward ? c : b);
        }
    }
}
