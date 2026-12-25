using System;
using UnityEngine;

namespace CreatureHunt.Game
{
    /// <summary>24 bright squares that fly up round a creature that was just found. They are one mesh, made once and used again.</summary>
    public sealed class Sparkles : IDisposable
    {
        public const float Seconds = 1.5f;
        public const int Count = 24;
        const float Size = 0.022f;

        // They stay within the room that a creature has.
        const float Farthest = 0.2f;

        static readonly Color32[] Colors = { new Color32(255, 215, 70, 255), new Color32(255, 130, 180, 255), new Color32(120, 215, 255, 255), new Color32(255, 255, 255, 255) };

        readonly Mesh mesh;
        readonly MeshRenderer renderer;
        readonly Vector3[] corners = new Vector3[Count * 4];
        float time = Seconds;

        public GameObject Root { get; }
        public bool IsPlaying => time < Seconds;

        public Sparkles(Material material)
        {
            Root = new GameObject("Sparkles", typeof(MeshFilter), typeof(MeshRenderer));
            var normals = new Vector3[corners.Length];
            var colors = new Color32[corners.Length];
            var triangles = new int[Count * 12];
            for (int i = 0; i < corners.Length; i++)
            {
                normals[i] = Vector3.up;
                colors[i] = SoftMesh.Painted(Colors[i / 4 % Colors.Length], 0.3f);
            }
            // Each square can be seen from both sides.
            int[] square = { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 };
            for (int i = 0; i < triangles.Length; i++)
                triangles[i] = i / 12 * 4 + square[i % 12];
            mesh = new Mesh { name = "Sparkles" };
            mesh.MarkDynamic();
            mesh.SetVertices(corners);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.bounds = new Bounds(new Vector3(0, 0.4f, 0), new Vector3(0.6f, 1, 0.6f));
            Root.GetComponent<MeshFilter>().sharedMesh = mesh;
            renderer = Root.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.enabled = false;
        }

        public void Play()
        {
            time = 0;
            Tick(0);
        }

        public void Tick(float seconds)
        {
            if (!IsPlaying)
                return;
            time += seconds;
            renderer.enabled = IsPlaying;
            if (!IsPlaying)
                return;
            float part = time / Seconds, outward = 1 - (1 - part) * (1 - part);
            for (int i = 0; i < Count; i++)
            {
                // Each goes its own way: a turn of 137.5 degrees never comes back to the same direction.
                float angle = i * 2.39996f + part * 1.2f, far = Farthest * (0.45f + 0.55f * (i * 7 % Count) / Count), spin = time * (5 + i % 5) + i;
                float height = 0.12f + (0.25f + 0.35f * (i * 5 % Count) / Count) * outward - 0.12f * part * part;
                var middle = new Vector3(Mathf.Cos(angle) * far * outward, height, Mathf.Sin(angle) * far * outward);
                float size = Size * Mathf.Sin(Mathf.PI * Mathf.Sqrt(part)) * (0.75f + 0.25f * Mathf.Sin(spin * 2));
                Vector3 across = new Vector3(Mathf.Cos(spin), 0.3f, Mathf.Sin(spin)).normalized * size;
                Vector3 upward = new Vector3(-0.3f * Mathf.Cos(spin), 1, -0.3f * Mathf.Sin(spin)).normalized * size;
                corners[i * 4] = middle - across;
                corners[i * 4 + 1] = middle + upward;
                corners[i * 4 + 2] = middle + across;
                corners[i * 4 + 3] = middle - upward;
            }
            mesh.SetVertices(corners, 0, corners.Length, UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
        }

        public void Dispose() => Clear.Away(mesh);
    }

    static class Clear
    {
        /// <summary>Also works in tests, where nothing plays.</summary>
        public static void Away(UnityEngine.Object thing)
        {
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(thing);
            else
                UnityEngine.Object.DestroyImmediate(thing);
        }
    }
}
