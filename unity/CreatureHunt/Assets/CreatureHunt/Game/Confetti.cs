using System;
using UnityEngine;

namespace CreatureHunt.Game
{
    /// <summary>Colored paper that falls in front of the party. It is one mesh whose points are moved, so it is drawn in one go.</summary>
    sealed class Confetti : IDisposable
    {
        const int Pieces = 130;
        const float Nearest = 2, Farthest = 5, Size = 0.02f;
        static readonly Color32[] Colors =
        {
            new Color32(240, 70, 140, 255), new Color32(255, 200, 40, 255), new Color32(66, 150, 235, 255),
            new Color32(80, 200, 100, 255), new Color32(255, 130, 40, 255), new Color32(160, 100, 230, 255),
        };

        readonly Stage stage;
        readonly GameObject holder;
        readonly Mesh mesh;
        readonly Vector3[] points = new Vector3[Pieces * 4];
        float time;

        public bool IsShown => holder.activeSelf;

        public Confetti(Stage stage, Material material)
        {
            this.stage = stage;
            var normals = new Vector3[points.Length];
            var colors = new Color32[points.Length];
            var corners = new int[Pieces * 12];
            for (int i = 0; i < points.Length; i++)
            {
                normals[i] = new Vector3(-0.3f, 0.6f, -0.7f).normalized;
                colors[i] = SoftMesh.Painted(Colors[i / 4 % Colors.Length], 0.1f);
            }
            // Both sides can be seen.
            int[] square = { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 };
            for (int i = 0; i < corners.Length; i++)
                corners[i] = i / 12 * 4 + square[i % 12];
            mesh = new Mesh { name = "Confetti" };
            mesh.MarkDynamic();
            mesh.vertices = points;
            mesh.normals = normals;
            mesh.colors32 = colors;
            mesh.triangles = corners;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100);
            holder = Stage.MakeThing("Confetti", mesh, material);
            stage.Add(holder);
            holder.SetActive(false);
        }

        public void Tick(bool isShown, float seconds)
        {
            if (isShown != holder.activeSelf)
            {
                holder.SetActive(isShown);
                time = 0;
            }
            if (!isShown)
                return;
            time += seconds;
            for (int i = 0; i < Pieces; i++)
            {
                float chance = i * 0.618034f % 1, other = i * 0.754878f % 1;
                float away = Mathf.Lerp(Nearest, Farthest, other);
                Vector2 half = stage.HalfView(away);
                // They all start above the picture, and come around again.
                float fallen = time * Mathf.Lerp(0.22f, 0.4f, chance) - other * 1.2f;
                float y = fallen < 0 ? 2 : 1.1f - fallen % 1.1f * 2;
                float x = ((i * 0.569840f % 1) * 2 - 1) * 1.05f + 0.06f * Mathf.Sin(time * 1.7f + i);
                Quaternion turn = Quaternion.Euler(time * (150 + 130 * chance) + i * 40, i * 77, time * 90 * (other - 0.5f) + i * 31);
                var middle = new Vector3(x * half.x, y * half.y, away);
                Vector3 right = turn * Vector3.right * (Size * half.y), up = turn * Vector3.up * (Size * 1.5f * half.y);
                points[i * 4] = middle - right - up;
                points[i * 4 + 1] = middle - right + up;
                points[i * 4 + 2] = middle + right + up;
                points[i * 4 + 3] = middle + right - up;
            }
            mesh.vertices = points;
        }

        public void Dispose() => Clear.Away(mesh);
    }
}
