using System;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using UnityEngine;

namespace CreatureHunt.Game
{
    public enum Icon
    {
        Play, Check, House, Gear, Paw, Walk1, Walk2, Tablet, Again, NoCamera, Easy, Medium, Hard, Short, Normal, Long, GrownUp, HoldUp,
    }

    /// <summary>Every picture on the screens, drawn in code when the game starts: what is on the buttons, and the round plates they are.</summary>
    public sealed class Icons : IDisposable
    {
        const int Large = 512, Small = 256;

        // How far the plate itself reaches, as a part of its picture. The rest is for its shadow.
        const float Reach = 0.88f;

        public static readonly Color32 Green = new Color32(64, 190, 84, 255), Blue = new Color32(66, 150, 235, 255),
            Yellow = new Color32(255, 200, 40, 255), Sky = new Color32(150, 215, 245, 255), Pale = new Color32(206, 216, 226, 255),
            Orange = new Color32(255, 140, 40, 255), Dark = new Color32(58, 66, 78, 255);
        static readonly Color32 White = new Color32(255, 255, 255, 255), Pink = new Color32(240, 70, 140, 255),
            Skin = new Color32(238, 184, 140, 255), Black = new Color32(35, 35, 45, 255);

        readonly Dictionary<Icon, Sprite> icons = new Dictionary<Icon, Sprite>();
        readonly Dictionary<string, Sprite> faces = new Dictionary<string, Sprite>();
        readonly Dictionary<(Color32, bool), Sprite> plates = new Dictionary<(Color32, bool), Sprite>();

        /// <summary>A plain rounded box for the grown-ups' screens. Its corners stay as they are at any size.</summary>
        public Sprite Slate { get; }

        /// <summary>The ring that fills round a button while it is held.</summary>
        public Sprite Ring { get; }

        public Sprite this[Icon icon] => icons[icon];

        /// <summary>The face of a creature, for the paw that it fills.</summary>
        public Sprite Face(string species) => faces[species];

        public Icons(CreatureFactory factory)
        {
            using (var taker = new PictureTaker(factory.Material))
            {
                void Add(Icon icon, float units, int pixels, Action<SoftMesh> draw)
                {
                    var shape = new SoftMesh { Gloss = 0.3f };
                    draw(shape);
                    icons[icon] = ToSprite(taker.TakeFlat(shape, units, pixels));
                }
                Add(Icon.Play, 1.2f, Large, shape =>
                    shape.AddSlab(SoftMesh.Rounded(new[] { new Vector2(-0.3f, -0.46f), new Vector2(-0.3f, 0.46f), new Vector2(0.5f, 0) }, 0.2f), 0, 0.2f, 0.2f, White));
                Add(Icon.Check, 1.2f, Large, shape =>
                {
                    AddLine(shape, 0.11f, White, new Vector2(-0.34f, -0.02f), new Vector2(-0.1f, -0.27f), new Vector2(0.36f, 0.27f));
                });
                Add(Icon.House, 1.2f, Small, DrawHouse);
                Add(Icon.Gear, 1.2f, Small, DrawGear);
                Add(Icon.Paw, 1.15f, Small, shape => AddPaw(shape, Vector2.zero, 1, Orange));
                Add(Icon.Walk1, 1.2f, Small, shape => DrawWalker(shape, 1));
                Add(Icon.Walk2, 1.2f, Small, shape => DrawWalker(shape, 0.25f));
                Add(Icon.Tablet, 1.2f, Small, DrawTablet);
                Add(Icon.Again, 1.2f, Small, DrawAgain);
                Add(Icon.NoCamera, 1.2f, Small, DrawNoCamera);
                Add(Icon.GrownUp, 1.2f, Large, DrawGrownUp);
                Add(Icon.HoldUp, 1.2f, Large, DrawHoldUp);
                Add(Icon.Short, 1.2f, Small, shape => AddPaws(shape, 2));
                Add(Icon.Normal, 1.2f, Small, shape => AddPaws(shape, 3));
                Add(Icon.Long, 1.2f, Small, shape => AddPaws(shape, 4));
                icons[Icon.Easy] = ToSprite(TakeLevel(taker, factory, PropKind.None, 0));
                icons[Icon.Medium] = ToSprite(TakeLevel(taker, factory, PropKind.Bush, 0));
                icons[Icon.Hard] = ToSprite(TakeLevel(taker, factory, PropKind.Bush, -0.075f));
                foreach (string species in Species.InHunt)
                    faces[species] = ToSprite(TakeFace(taker, factory, species));
            }
            Slate = ToSprite(Paint(64, (x, y) => new Color(1, 1, 1, Edge(Box(x, y, 0.94f, 0.5f), 64))), new Vector4(24, 24, 24, 24));
            Ring = ToSprite(Paint(Small, (x, y) => new Color(1, 1, 1, Edge(Mathf.Abs(Mathf.Sqrt(x * x + y * y) - 0.9f) - 0.085f, Small))));
        }

        /// <summary>A plate with a white edge and a shadow, so that it can be seen on a camera picture of any brightness.</summary>
        public Sprite Plate(Color32 color, bool isRound)
        {
            if (plates.TryGetValue((color, isRound), out Sprite plate))
                return plate;
            return plates[(color, isRound)] = Draw(color, isRound);
        }

        // On its own, as what its lambda needs would be made anew for every plate that is only looked up.
        static Sprite Draw(Color32 color, bool isRound)
        {
            int pixels = isRound ? Large : Small;
            const float rim = 0.075f;
            float corner = isRound ? Reach : 0.34f;
            Color bright = Color.Lerp(color, Color.white, 0.22f), low = Color.Lerp(color, Color.black, 0.12f);
            return ToSprite(Paint(pixels, (x, y) =>
            {
                float shade = 0.42f * Mathf.SmoothStep(1, 0, Box(x, y + 0.045f, Reach - 0.02f, corner) / 0.1f);
                float out1 = Box(x, y, Reach, corner);
                Color face = Color.Lerp(low, bright, Mathf.Clamp01(y * 0.5f + 0.5f));
                // Light from above on a soft round edge.
                float inner = out1 + rim;
                face = Color.Lerp(face, Color.white, 0.4f * Mathf.Clamp01(1 + inner / 0.12f) * Mathf.Clamp01(y * 1.2f));
                face = Color.Lerp(face, Color.black, 0.16f * Mathf.Clamp01(1 + inner / 0.12f) * Mathf.Clamp01(-y * 1.2f));
                Color solid = Color.Lerp(Color.white, face, Edge(inner, pixels));
                float a = Edge(out1, pixels), all = a + shade * (1 - a);
                Color mixed = solid * (all <= 0 ? 0 : a / all);
                mixed.a = all;
                return mixed;
            }));
        }

        // How far a point is outside a box with round corners. Everything goes from -1 to 1.
        static float Box(float x, float y, float reach, float corner)
        {
            float dx = Mathf.Abs(x) - reach + corner, dy = Mathf.Abs(y) - reach + corner;
            float far = Mathf.Sqrt(Mathf.Max(dx, 0) * Mathf.Max(dx, 0) + Mathf.Max(dy, 0) * Mathf.Max(dy, 0));
            return far + Mathf.Min(Mathf.Max(dx, dy), 0) - corner;
        }

        static float Edge(float outside, int pixels) => Mathf.Clamp01(0.5f - outside * pixels / 2 / 1.5f);

        static Texture2D Paint(int pixels, Func<float, float, Color> color)
        {
            var picture = new Texture2D(pixels, pixels, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var colors = new Color32[pixels * pixels];
            for (int y = 0; y < pixels; y++)
                for (int x = 0; x < pixels; x++)
                    colors[y * pixels + x] = color((x + 0.5f) * 2 / pixels - 1, (y + 0.5f) * 2 / pixels - 1);
            picture.SetPixels32(colors);
            picture.Apply(true, true);
            return picture;
        }

        static Sprite ToSprite(Texture2D picture, Vector4 border = default) =>
            Sprite.Create(picture, new Rect(0, 0, picture.width, picture.height), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, border);

        // The same creature each time, so that only its hiding differs: in the open, half behind a bush, and only its ears.
        static Texture2D TakeLevel(PictureTaker taker, CreatureFactory factory, PropKind prop, float up)
        {
            var scene = new GameObject("Level");
            Pose(factory, "bat", scene.transform).Root.transform.localPosition = new Vector3(0, up, 0);
            if (prop != PropKind.None)
            {
                PropView front = factory.MakeProp(prop);
                front.Root.transform.SetParent(scene.transform, false);
                front.Show(0, new CreatureMotion(0));
            }
            var ground = new SoftMesh();
            ground.AddBall(new Vector3(0, -0.3f, 0.1f), new Vector3(0.36f, 0.3f, 0.5f), new Color32(70, 150, 70, 255), new Color32(140, 205, 90, 255), isLarge: true);
            Mesh mesh = ground.ToMesh("Grass");
            Stage.MakeThing("Grass", mesh, factory.Material).transform.SetParent(scene.transform, false);
            Texture2D taken = taker.Take(scene, new Vector3(0, 0.125f, 0), Quaternion.Euler(10, 180, 0), 0.56f, Small);
            Clear.Away(mesh);
            return taken;
        }

        static Texture2D TakeFace(PictureTaker taker, CreatureFactory factory, string species)
        {
            var scene = new GameObject("Face");
            Bounds size = Pose(factory, species, scene.transform).Bounds;
            float shownHeight = Mathf.Max(size.size.y * 0.8f, 0.22f);
            return taker.Take(scene, new Vector3(0, size.max.y - shownHeight / 2 + 0.01f, 0), Quaternion.Euler(4, 180, 0), shownHeight * 1.12f, Small);
        }

        static ICreatureBody Pose(CreatureFactory factory, string species, Transform parent)
        {
            ICreatureBody body = factory.Make(species);
            body.Root.transform.SetParent(parent, false);
            body.HasShadow = false;
            var motion = new CreatureMotion(0);
            motion.Tick(0.3f);
            body.Show(motion);
            return body;
        }

        static void AddDisc(SoftMesh shape, Vector2 at, float radius, float bottom, float top, Color32 color) =>
            shape.AddCushion(new Vector3(at.x, bottom, at.y), radius, radius, top - bottom, 0, color, 28);

        static void AddRect(SoftMesh shape, Vector2 middle, Vector2 size, float corner, float bottom, float top, Color32 color, float degrees = 0)
        {
            Vector2 half = size / 2;
            var corners = new[] { new Vector2(-half.x, -half.y), new Vector2(-half.x, half.y), new Vector2(half.x, half.y), new Vector2(half.x, -half.y) };
            for (int i = 0; i < 4; i++)
                corners[i] = middle + (Vector2)(Quaternion.Euler(0, 0, degrees) * corners[i]);
            shape.AddSlab(SoftMesh.Rounded(corners, corner), bottom, top, 0.12f, color);
        }

        static void AddLine(SoftMesh shape, float radius, Color32 color, params Vector2[] points)
        {
            for (int i = 0; i < points.Length; i++)
            {
                var at = new Vector3(points[i].x, 0, points[i].y);
                shape.AddBall(at, Vector3.one * radius, color, color);
                if (i > 0)
                    shape.AddBar(new Vector3(points[i - 1].x, 0, points[i - 1].y), at, radius, 24, color, color, color);
            }
        }

        static void AddPaw(SoftMesh shape, Vector2 at, float size, Color32 color)
        {
            void Pad(float x, float y, float wide, float high, float degrees) =>
                shape.AddCushion(new Vector3(at.x + x * size, 0, at.y + y * size), wide * size, high * size, 0.1f * size, degrees, color, 24);
            Pad(0, -0.17f, 0.3f, 0.24f, 0);
            foreach (int side in new[] { -1, 1 })
            {
                Pad(side * 0.14f, 0.3f, 0.1f, 0.145f, side * 6);
                Pad(side * 0.36f, 0.12f, 0.09f, 0.13f, side * 24);
            }
        }

        // Two rows, so that the three pictures get longer and longer.
        static void AddPaws(SoftMesh shape, int columns)
        {
            float step = columns == 2 ? 0.5f : columns == 3 ? 0.4f : 0.3f;
            for (int column = 0; column < columns; column++)
                foreach (int row in new[] { -1, 1 })
                    AddPaw(shape, new Vector2((column - (columns - 1) / 2f) * step, row * step * 0.55f), step * 1.02f, Pink);
        }

        static void DrawHouse(SoftMesh shape)
        {
            var wall = new Color32(255, 246, 225, 255);
            AddRect(shape, new Vector2(0, -0.17f), new Vector2(0.56f, 0.46f), 0.07f, 0, 0.12f, wall);
            shape.AddSlab(SoftMesh.Rounded(new[] { new Vector2(-0.48f, 0.02f), new Vector2(0, 0.46f), new Vector2(0.48f, 0.02f) }, 0.09f), 0.05f, 0.2f, 0.2f, new Color32(235, 80, 70, 255));
            AddRect(shape, new Vector2(0, -0.24f), new Vector2(0.18f, 0.3f), 0.06f, 0.05f, 0.16f, new Color32(150, 95, 60, 255));
        }

        static void DrawGear(SoftMesh shape)
        {
            var gray = new Color32(90, 100, 112, 255);
            shape.Gloss = 0.1f;
            for (int tooth = 0; tooth < 8; tooth++)
                AddRect(shape, Quaternion.Euler(0, 0, tooth * 45) * new Vector2(0, 0.36f), new Vector2(0.17f, 0.2f), 0.04f, -0.05f, 0.05f, gray, tooth * 45);
            shape.AddRing(Vector3.zero, 0.25f, 0.105f, 40, 10, gray);
        }

        // Someone grown up walks to the right with an iPad held in front of them.
        static void DrawWalker(SoftMesh shape, float stride)
        {
            var shirt = new Color32(70, 120, 215, 255);
            var trousers = new Color32(60, 70, 100, 255);
            var shoe = new Color32(225, 80, 60, 255);
            foreach (int side in new[] { -1, 1 })
            {
                var foot = new Vector2(-0.06f + side * 0.2f * stride, -0.43f);
                AddLine(shape, 0.062f, trousers, new Vector2(-0.05f, -0.1f), new Vector2(-0.05f + side * 0.12f * stride + 0.03f, -0.27f), foot);
                AddLine(shape, 0.055f, shoe, foot + new Vector2(0, -0.02f), foot + new Vector2(0.08f, -0.02f));
            }
            AddLine(shape, 0.115f, shirt, new Vector2(-0.05f, -0.06f), new Vector2(-0.04f, 0.1f));
            AddDisc(shape, new Vector2(-0.02f, 0.37f), 0.15f, 0.02f, 0.14f, Skin);
            shape.AddCushion(new Vector3(-0.06f, 0.1f, 0.43f), 0.15f, 0.1f, 0.08f, 0, new Color32(95, 60, 40, 255), 24);
            shape.AddBall(new Vector3(0.06f, 0.16f, 0.36f), Vector3.one * 0.02f, Black, Black, isSimple: true);
            AddRect(shape, new Vector2(0.33f, 0.12f), new Vector2(0.07f, 0.3f), 0.03f, 0.1f, 0.18f, Black, -12);
            shape.Gloss = 0.2f;
            var shoulder = new Vector3(-0.03f, 0.16f, 0.13f);
            var elbow = new Vector3(0.1f, 0.16f, 0);
            var hand = new Vector3(0.29f, 0.16f, 0.07f);
            var sleeve = new Color32(105, 155, 240, 255);
            shape.AddBar(shoulder, elbow, 0.05f, 16, sleeve, sleeve, sleeve);
            shape.AddBar(elbow, hand, 0.045f, 16, sleeve, sleeve, sleeve);
            shape.AddBall(shoulder, Vector3.one * 0.05f, sleeve, sleeve);
            shape.AddBall(elbow, Vector3.one * 0.05f, sleeve, sleeve);
            shape.AddBall(hand, Vector3.one * 0.055f, Skin, Skin);
        }

        // Someone grown up and a child, hand in hand. Both stand still and look out of the picture.
        static void DrawGrownUp(SoftMesh shape)
        {
            void Person(float x, float size, Color32 shirt, Color32 trousers, Color32 hair, float handX, float handY)
            {
                const float ground = -0.5f;
                Vector2 At(float right, float up) => new Vector2(x + right * size, ground + up * size);
                foreach (int side in new[] { -1, 1 })
                {
                    AddLine(shape, 0.06f * size, trousers, At(side * 0.075f, 0.42f), At(side * 0.085f, 0.07f));
                    AddLine(shape, 0.05f * size, Black, At(side * 0.09f, 0.03f), At(side * 0.12f, 0.03f));
                }
                AddLine(shape, 0.12f * size, shirt, At(0, 0.46f), At(0, 0.62f));
                AddDisc(shape, At(0, 0.9f), 0.155f * size, 0.02f, 0.14f, hair);
                AddDisc(shape, At(0, 0.86f), 0.135f * size, 0.12f, 0.2f, Skin);
                foreach (int side in new[] { -1, 1 })
                    AddDisc(shape, At(side * 0.05f, 0.88f), 0.018f * size, 0.2f, 0.22f, Black);
                int toOther = handX > x ? 1 : -1;
                AddLine(shape, 0.042f * size, shirt, At(-toOther * 0.12f, 0.66f), At(-toOther * 0.2f, 0.42f));
                AddLine(shape, 0.042f * size, shirt, At(toOther * 0.12f, 0.66f), new Vector2(handX, handY));
                AddDisc(shape, new Vector2(handX, handY), 0.05f * size, 0.05f, 0.1f, Skin);
            }
            Person(-0.15f, 1, new Color32(70, 120, 215, 255), new Color32(60, 70, 100, 255), new Color32(95, 60, 40, 255), 0.1f, -0.09f);
            Person(0.29f, 0.6f, Yellow, new Color32(70, 150, 90, 255), new Color32(150, 95, 50, 255), 0.1f, -0.11f);
            shape.Gloss = 0.2f;
        }

        // An iPad with eyes.
        static void DrawTablet(SoftMesh shape)
        {
            AddRect(shape, Vector2.zero, new Vector2(0.96f, 0.7f), 0.1f, 0, 0.1f, Black);
            AddRect(shape, Vector2.zero, new Vector2(0.82f, 0.56f), 0.05f, 0.05f, 0.12f, new Color32(130, 205, 245, 255));
            foreach (int side in new[] { -1, 1 })
            {
                AddDisc(shape, new Vector2(side * 0.17f, 0.02f), 0.13f, 0.12f, 0.17f, White);
                AddDisc(shape, new Vector2(side * 0.17f + 0.04f, 0.02f), 0.065f, 0.17f, 0.2f, Black);
            }
        }

        // The iPad between two hands that lift it, looking up, and an arrow.
        static void DrawHoldUp(SoftMesh shape)
        {
            const float middle = -0.17f;
            Vector2 At(float x, float y) => new Vector2(x, middle + y);
            foreach (int side in new[] { -1, 1 })
            {
                AddLine(shape, 0.075f, Pink, At(side * 0.44f, -0.36f), At(side * 0.44f, -0.14f));
                AddDisc(shape, At(side * 0.41f, -0.04f), 0.1f, 0, 0.16f, Skin);
            }
            AddRect(shape, At(0, 0), new Vector2(0.78f, 0.56f), 0.09f, 0, 0.1f, Black);
            AddRect(shape, At(0, 0), new Vector2(0.66f, 0.44f), 0.05f, 0.05f, 0.12f, new Color32(130, 205, 245, 255));
            foreach (int side in new[] { -1, 1 })
            {
                AddDisc(shape, At(side * 0.14f, 0.05f), 0.1f, 0.12f, 0.17f, White);
                AddDisc(shape, At(side * 0.14f, 0.085f), 0.05f, 0.17f, 0.2f, Black);
                // The thumbs, over the edge.
                AddDisc(shape, At(side * 0.35f, -0.03f), 0.05f, 0.12f, 0.2f, Skin);
            }
            shape.AddSlab(SoftMesh.Rounded(new[] { new Vector2(-0.2f, 0.32f), new Vector2(0, 0.56f), new Vector2(0.2f, 0.32f) }, 0.05f), 0, 0.12f, 0.2f, Green);
            AddRect(shape, new Vector2(0, 0.26f), new Vector2(0.14f, 0.2f), 0.03f, 0, 0.12f, Green);
        }

        static void DrawAgain(SoftMesh shape)
        {
            const float radius = 0.33f, from = 60, to = 350;
            var points = new Vector2[25];
            for (int i = 0; i < points.Length; i++)
            {
                float angle = Mathf.Lerp(from, to, i / (points.Length - 1f)) * Mathf.Deg2Rad;
                points[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            }
            AddLine(shape, 0.075f, White, points);
            // At the first point, turning to the right.
            Vector2 tip = points[0];
            Vector2 way = new Vector2(tip.y, -tip.x).normalized, across = new Vector2(way.y, -way.x);
            shape.AddSlab(SoftMesh.Rounded(new[] { tip - across * 0.21f - way * 0.05f, tip + way * 0.32f, tip + across * 0.21f - way * 0.05f }, 0.05f), -0.05f, 0.09f, 0.2f, White);
        }

        static void DrawNoCamera(SoftMesh shape)
        {
            var body = new Color32(90, 100, 115, 255);
            AddRect(shape, new Vector2(-0.08f, 0.26f), new Vector2(0.3f, 0.2f), 0.06f, 0, 0.1f, body);
            AddRect(shape, Vector2.zero, new Vector2(0.9f, 0.56f), 0.12f, 0, 0.12f, body);
            AddDisc(shape, Vector2.zero, 0.21f, 0.12f, 0.17f, White);
            AddDisc(shape, Vector2.zero, 0.15f, 0.17f, 0.21f, Black);
            var red = new Color32(230, 50, 45, 255);
            foreach ((float thick, Color32 color, float up) in new[] { (0.085f, White, 0.3f), (0.06f, red, 0.36f) })
            {
                var a = new Vector3(-0.42f, up, -0.4f);
                var b = new Vector3(0.42f, up, 0.4f);
                shape.AddBar(a, b, thick, 20, color, color, color);
                shape.AddBall(a, Vector3.one * thick, color, color);
                shape.AddBall(b, Vector3.one * thick, color, color);
            }
        }

        public void Dispose()
        {
            foreach (Sprite sprite in icons.Values.Concat(faces.Values).Concat(plates.Values))
                Remove(sprite);
            Remove(Slate);
            Remove(Ring);
        }

        static void Remove(Sprite sprite)
        {
            Clear.Away(sprite.texture);
            Clear.Away(sprite);
        }
    }
}
