using System.Collections.Generic;
using UnityEngine;

namespace CreatureHunt.Game
{
    /// <summary>Collects boxes with rounded edges into one mesh, with the colors in its corners. Drawn with Soft.shader.</summary>
    public sealed class SoftMesh
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Color32> colors = new List<Color32>();
        readonly List<int> triangles = new List<int>();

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
                    vertices.Add(center + turn * point);
                    normals.Add(turn * normal);
                    colors.Add(color);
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
            bool outward = Vector3.Dot(face, vertices[a] + vertices[b] + vertices[c] - 3 * center) > 0;
            triangles.Add(a);
            triangles.Add(outward ? b : c);
            triangles.Add(outward ? c : b);
        }
    }
}
