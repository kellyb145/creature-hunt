using System;
using System.Collections.Generic;
using CreatureHunt.Core;
using UnityEngine;

namespace CreatureHunt.Game
{
    /// <summary>
    /// Simple animals made of rounded boxes, until the real models come. Each is one mesh, 0.30 m tall, standing on its origin
    /// and facing +Z. The colors, ears, horns, necks and tails tell them apart.
    /// </summary>
    public static class PlaceholderCreature
    {
        enum Ears { Small, Side, Pointy, Long }
        enum Horns { None, Short, Wide, Antlers }
        enum Tail { Thin, Bushy, Curl }

        sealed class Look
        {
            public Color32 Coat;
            public Color32 Second;
            public Color32 Nose;
            public Color32 Dark;
            public Ears Ears;
            public Horns Horns;
            public Tail Tail;
            public float Neck;
            public bool Mane;
            public bool Patches;
        }

        static readonly Color32 Eye = new Color32(12, 12, 12, 255);
        static readonly Color32 Horn = new Color32(225, 210, 175, 255);
        static readonly Color32 Antler = new Color32(120, 85, 55, 255);

        static readonly Dictionary<string, Look> Looks = new Dictionary<string, Look>
        {
            ["cow"] = new Look { Coat = C(250, 248, 240), Second = C(70, 55, 50), Nose = C(245, 170, 170), Dark = C(70, 55, 50), Ears = Ears.Side, Horns = Horns.Short, Patches = true },
            ["donkey"] = new Look { Coat = C(140, 140, 150), Second = C(235, 230, 220), Nose = C(235, 230, 220), Dark = C(70, 65, 75), Ears = Ears.Long, Neck = 0.12f, Mane = true },
            ["deer"] = new Look { Coat = C(205, 140, 85), Second = C(250, 235, 210), Nose = C(95, 60, 45), Dark = C(110, 70, 45), Ears = Ears.Side, Neck = 0.18f },
            ["alpaca"] = new Look { Coat = C(245, 228, 195), Second = C(250, 240, 220), Nose = C(190, 150, 120), Dark = C(150, 115, 90), Ears = Ears.Small, Neck = 0.38f },
            ["bull"] = new Look { Coat = C(105, 60, 45), Second = C(80, 45, 35), Nose = C(200, 150, 130), Dark = C(55, 40, 35), Ears = Ears.Side, Horns = Horns.Wide },
            ["fox"] = new Look { Coat = C(240, 125, 40), Second = C(255, 248, 238), Nose = C(255, 248, 238), Dark = C(75, 45, 35), Ears = Ears.Pointy, Tail = Tail.Bushy },
            ["shiba"] = new Look { Coat = C(235, 180, 110), Second = C(255, 245, 230), Nose = C(255, 245, 230), Dark = C(235, 180, 110), Ears = Ears.Pointy, Tail = Tail.Curl },
            ["stag"] = new Look { Coat = C(150, 90, 55), Second = C(215, 180, 140), Nose = C(80, 50, 40), Dark = C(85, 55, 40), Ears = Ears.Side, Horns = Horns.Antlers, Neck = 0.18f },
            ["husky"] = new Look { Coat = C(85, 105, 135), Second = C(255, 255, 255), Nose = C(255, 255, 255), Dark = C(255, 255, 255), Ears = Ears.Pointy, Tail = Tail.Curl },
            ["wolf"] = new Look { Coat = C(110, 108, 112), Second = C(180, 175, 170), Nose = C(180, 175, 170), Dark = C(80, 78, 82), Ears = Ears.Pointy, Tail = Tail.Bushy },
            ["whitehorse"] = new Look { Coat = C(250, 250, 252), Second = C(195, 200, 225), Nose = C(235, 205, 205), Dark = C(150, 150, 170), Ears = Ears.Small, Neck = 0.25f, Mane = true },
            ["horse"] = new Look { Coat = C(165, 90, 45), Second = C(60, 40, 30), Nose = C(210, 160, 120), Dark = C(60, 40, 30), Ears = Ears.Small, Neck = 0.25f, Mane = true },
        };

        public static GameObject Build(string species)
        {
            if (!Looks.TryGetValue(species, out Look look))
                throw new ArgumentException($"There is no creature called '{species}'.", nameof(species));

            var creature = new GameObject(species, typeof(MeshFilter), typeof(MeshRenderer));
            creature.GetComponent<MeshFilter>().sharedMesh = MakeMesh(species, look);
            return creature;
        }

        // Sizes are in rough units; the whole animal is scaled to its height at the end.
        static Mesh MakeMesh(string species, Look look)
        {
            var mesh = new SoftMesh();
            foreach (float x in new[] { -0.15f, 0.15f })
                foreach (float z in new[] { -0.24f, 0.24f })
                {
                    mesh.AddBox(new Vector3(x, 0.20f, z), new Vector3(0.14f, 0.36f, 0.14f), 0.04f, look.Coat);
                    mesh.AddBox(new Vector3(x, 0.05f, z), new Vector3(0.15f, 0.10f, 0.16f), 0.03f, look.Dark);
                }
            mesh.AddBox(new Vector3(0, 0.50f, 0), new Vector3(0.46f, 0.40f, 0.78f), 0.12f, look.Coat);
            mesh.AddBox(new Vector3(0, 0.46f, 0.30f), new Vector3(0.34f, 0.34f, 0.24f), 0.08f, look.Second);
            if (look.Patches)
            {
                mesh.AddBox(new Vector3(0, 0.56f, -0.18f), new Vector3(0.48f, 0.24f, 0.26f), 0.08f, look.Second);
                mesh.AddBox(new Vector3(0.12f, 0.92f, 0.44f), new Vector3(0.18f, 0.22f, 0.30f), 0.06f, look.Second);
            }

            float headY = 0.84f + look.Neck;
            mesh.AddBox(new Vector3(0, 0.66f + look.Neck / 2, 0.32f), new Vector3(0.22f, 0.30f + look.Neck, 0.22f), 0.07f, look.Coat);
            mesh.AddBox(new Vector3(0, headY, 0.44f), new Vector3(0.38f, 0.34f, 0.34f), 0.11f, look.Coat);
            mesh.AddBox(new Vector3(0, headY - 0.07f, 0.64f), new Vector3(0.22f, 0.17f, 0.18f), 0.06f, look.Nose);
            mesh.AddBox(new Vector3(0, headY - 0.02f, 0.735f), new Vector3(0.08f, 0.05f, 0.03f), 0.01f, look.Dark);
            foreach (float side in new[] { -1f, 1f })
            {
                mesh.AddBox(new Vector3(side * 0.115f, headY + 0.06f, 0.605f), new Vector3(0.07f, 0.09f, 0.03f), 0.012f, Eye);
                AddEar(mesh, look, side, headY);
                AddHorn(mesh, look, side, headY);
            }
            if (look.Mane)
            {
                mesh.AddBox(new Vector3(0, 0.76f + look.Neck / 2, 0.21f), new Vector3(0.10f, 0.40f + look.Neck, 0.10f), 0.04f, look.Second);
                mesh.AddBox(new Vector3(0, headY + 0.17f, 0.44f), new Vector3(0.12f, 0.10f, 0.26f), 0.04f, look.Second);
            }
            AddTail(mesh, look);

            mesh.FitHeight(SpotFinder.CreatureHeight);
            return mesh.ToMesh(species);
        }

        static void AddEar(SoftMesh mesh, Look look, float side, float headY)
        {
            switch (look.Ears)
            {
                case Ears.Small:
                    mesh.AddBox(new Vector3(side * 0.12f, headY + 0.21f, 0.40f), new Vector3(0.08f, 0.14f, 0.06f), 0.025f, look.Coat);
                    break;
                case Ears.Side:
                    mesh.AddBox(new Vector3(side * 0.26f, headY + 0.09f, 0.38f), new Vector3(0.20f, 0.10f, 0.06f), 0.025f, look.Coat, Quaternion.Euler(0, 0, side * -12f));
                    break;
                case Ears.Pointy:
                    mesh.AddBox(new Vector3(side * 0.12f, headY + 0.19f, 0.42f), new Vector3(0.13f, 0.13f, 0.06f), 0.02f, look.Coat);
                    mesh.AddBox(new Vector3(side * 0.12f, headY + 0.28f, 0.42f), new Vector3(0.07f, 0.10f, 0.05f), 0.02f, look.Coat);
                    mesh.AddBox(new Vector3(side * 0.12f, headY + 0.20f, 0.452f), new Vector3(0.06f, 0.09f, 0.01f), 0.004f, look.Second);
                    break;
                case Ears.Long:
                    mesh.AddBox(new Vector3(side * 0.13f, headY + 0.32f, 0.38f), new Vector3(0.10f, 0.36f, 0.07f), 0.03f, look.Coat, Quaternion.Euler(0, 0, side * -12f));
                    break;
            }
        }

        static void AddHorn(SoftMesh mesh, Look look, float side, float headY)
        {
            switch (look.Horns)
            {
                case Horns.Short:
                    mesh.AddBox(new Vector3(side * 0.13f, headY + 0.22f, 0.44f), new Vector3(0.07f, 0.13f, 0.07f), 0.025f, Horn);
                    break;
                case Horns.Wide:
                    mesh.AddBox(new Vector3(side * 0.24f, headY + 0.17f, 0.44f), new Vector3(0.20f, 0.08f, 0.08f), 0.03f, Horn);
                    mesh.AddBox(new Vector3(side * 0.32f, headY + 0.26f, 0.44f), new Vector3(0.07f, 0.20f, 0.07f), 0.025f, Horn);
                    break;
                case Horns.Antlers:
                    mesh.AddBox(new Vector3(side * 0.14f, headY + 0.32f, 0.42f), new Vector3(0.05f, 0.36f, 0.05f), 0.015f, Antler, Quaternion.Euler(0, 0, side * -20f));
                    mesh.AddBox(new Vector3(side * 0.24f, headY + 0.32f, 0.42f), new Vector3(0.18f, 0.05f, 0.05f), 0.015f, Antler, Quaternion.Euler(0, 0, side * 25f));
                    mesh.AddBox(new Vector3(side * 0.27f, headY + 0.46f, 0.42f), new Vector3(0.16f, 0.05f, 0.05f), 0.015f, Antler, Quaternion.Euler(0, 0, side * 35f));
                    break;
            }
        }

        static void AddTail(SoftMesh mesh, Look look)
        {
            switch (look.Tail)
            {
                case Tail.Thin:
                    mesh.AddBox(new Vector3(0, 0.50f, -0.42f), new Vector3(0.07f, 0.32f, 0.07f), 0.03f, look.Mane ? look.Second : look.Coat);
                    break;
                case Tail.Bushy:
                    mesh.AddBox(new Vector3(0, 0.56f, -0.50f), new Vector3(0.18f, 0.18f, 0.34f), 0.07f, look.Coat, Quaternion.Euler(25f, 0, 0));
                    mesh.AddBox(new Vector3(0, 0.65f, -0.67f), new Vector3(0.14f, 0.14f, 0.14f), 0.05f, look.Second, Quaternion.Euler(25f, 0, 0));
                    break;
                case Tail.Curl:
                    mesh.AddBox(new Vector3(0, 0.74f, -0.38f), new Vector3(0.14f, 0.24f, 0.14f), 0.05f, look.Coat);
                    mesh.AddBox(new Vector3(0, 0.84f, -0.28f), new Vector3(0.13f, 0.12f, 0.20f), 0.05f, look.Second);
                    break;
            }
        }

        static Color32 C(byte r, byte g, byte b) => new Color32(r, g, b, 255);
    }
}
