using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Game;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace CreatureHunt.Editor
{
    /// <summary>
    /// Turns a .creature file (JSON, made outside Unity) into one mesh with moving parts. Unity runs this by itself when a file
    /// or this code changes, so the app never reads the text. The file is right-handed and Unity is left-handed, so X is
    /// flipped and each triangle turned round.
    /// </summary>
    [ScriptedImporter(1, "creature")]
    public sealed class CreatureImporter : ScriptedImporter
    {
        public const string Folder = "Assets/CreatureHunt/Creatures";
        const int Format = 1;

        // Separate in the file only because it is shinier.
        const string StillPart = "horn";

#pragma warning disable 0649 // JsonUtility fills these in.
        [Serializable]
        sealed class FilePart
        {
            public string name;
            public string parent;
            public float[] pivot;
            public float gloss;
            public float[] positions;
            public float[] normals;
            public float[] colors;
            public int[] triangles;
        }

        [Serializable]
        sealed class FileCreature
        {
            public string id;
            public int format;
            public FilePart[] parts;
        }
#pragma warning restore 0649

        public override void OnImportAsset(AssetImportContext ctx)
        {
            var file = JsonUtility.FromJson<FileCreature>(File.ReadAllText(ctx.assetPath));
            if (file?.parts == null || file.parts.Length == 0 || file.format != Format)
                throw new InvalidDataException($"{ctx.assetPath} is not a creature file of format {Format}.");
            CreatureModel model = Read(file);
            ctx.AddObjectToAsset("mesh", model.Mesh);
            ctx.AddObjectToAsset("model", model);
            ctx.SetMainObject(model);
        }

        static CreatureModel Read(FileCreature file)
        {
            var shape = new SoftMesh();
            var parts = new List<CreatureModel.Part>();
            foreach (FilePart part in file.parts)
            {
                Vector3 pivot = Flipped(part.pivot, 0);
                int bone = 0;
                if (parts.Count == 0 || part.name != StillPart)
                {
                    int parent = string.IsNullOrEmpty(part.parent) ? 0 : parts.FindIndex(other => other.name == part.parent);
                    if (parent < 0)
                        throw new InvalidDataException($"{file.id}: {part.name} hangs on {part.parent}, which does not come before it.");
                    bone = parts.Count;
                    // The body itself is moved as a whole, about the creature's origin.
                    parts.Add(new CreatureModel.Part { name = part.name, parent = bone == 0 ? -1 : parent, pivot = bone == 0 ? Vector3.zero : pivot });
                }
                AddPart(shape, file.id, part, pivot, bone);
            }
            Bounds bounds = shape.Bounds;

            shape.Bone = parts.Count;
            shape.AddShadow(new Vector3(0, 0, 0.003f), 0.17f, 0.13f);
            parts.Add(new CreatureModel.Part { name = CreatureModel.Shadow, parent = -1 });
            return CreatureModel.Make(file.id, shape.ToMovingMesh(file.id, parts.Select(part => part.pivot).ToArray()), parts.ToArray(), bounds);
        }

        static void AddPart(SoftMesh shape, string id, FilePart part, Vector3 pivot, int bone)
        {
            int count = part.positions.Length / 3;
            if (part.positions.Length != count * 3 || part.normals.Length != count * 3 || part.colors.Length != count * 3
                || part.triangles.Length % 3 != 0 || part.triangles.Any(corner => corner < 0 || corner >= count))
                throw new InvalidDataException($"{id}: the lists of {part.name} do not fit together.");
            var positions = new Vector3[count];
            var normals = new Vector3[count];
            var colors = new Color32[count];
            for (int i = 0; i < count; i++)
            {
                positions[i] = pivot + Flipped(part.positions, i);
                normals[i] = Flipped(part.normals, i);
                colors[i] = new Color(part.colors[3 * i], part.colors[3 * i + 1], part.colors[3 * i + 2]);
            }
            var triangles = new int[part.triangles.Length];
            for (int i = 0; i < triangles.Length; i += 3)
            {
                triangles[i] = part.triangles[i];
                triangles[i + 1] = part.triangles[i + 2];
                triangles[i + 2] = part.triangles[i + 1];
            }
            shape.Bone = bone;
            shape.Gloss = part.gloss;
            shape.AddShape(positions, normals, colors, triangles);
        }

        static Vector3 Flipped(float[] list, int i) => new Vector3(-list[3 * i], list[3 * i + 1], list[3 * i + 2]);

        /// <summary>The models of all creatures that are hunted. One that is missing is an error, and not a surprise on the iPad.</summary>
        public static CreatureModel[] LoadAll() => Species.InHunt.Select(species =>
            AssetDatabase.LoadAssetAtPath<CreatureModel>($"{Folder}/{species}.creature")
                ?? throw new FileNotFoundException($"There is no model of the {species} in {Folder}.")).ToArray();
    }
}
