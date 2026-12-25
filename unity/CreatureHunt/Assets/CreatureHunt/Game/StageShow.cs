using System;
using System.Collections.Generic;
using CreatureHunt.Core;
using UnityEngine;

namespace CreatureHunt.Game
{
    /// <summary>
    /// The picture behind the buttons when nobody hunts: green hills, with one creature that looks out from behind the play button
    /// at the start, and all that were found dancing at the party. It hides the room, so there is nothing to run to.
    /// </summary>
    public sealed class StageShow : IDisposable
    {
        const float Near = 3, Far = 3.7f, Behind = 14;

        // How tall a creature is on the screen, as a part of its height, and where its feet are.
        const float GreeterHeight = 0.32f, GreeterFeet = 0.655f;
        const float DancerHeight = 0.24f, FrontFeet = 0.36f, BackFeet = 0.6f, OnlyFeet = 0.45f;
        const float SecondsBetweenTricks = 5;
        static readonly Color Sky = new Color32(140, 208, 245, 255);

        readonly Stage stage;
        readonly CreatureFactory factory;
        readonly GameObject hills;
        readonly Mesh hillsMesh;
        readonly Confetti confetti;
        readonly List<CreatureView> dancers = new List<CreatureView>();
        CreatureView greeter;
        int greeted;
        float greeterMeters;
        float time;
        bool isParty;

        public IReadOnlyList<CreatureView> Dancers => dancers;
        public CreatureView Greeter => greeter;

        /// <summary>True while it fills the screen.</summary>
        public bool IsShown { get; private set; }

        /// <param name="first">Which creature looks out first. After that each start shows another one.</param>
        public StageShow(Stage stage, CreatureFactory factory, int first)
        {
            this.stage = stage;
            this.factory = factory;
            greeted = (first & int.MaxValue) % Species.InHunt.Count;
            stage.Camera.backgroundColor = Sky;
            hillsMesh = MakeHills();
            hills = Stage.MakeThing("Hills", hillsMesh, factory.Material);
            // Drawn first, so that soft shadows lie on top of it.
            hills.GetComponent<MeshRenderer>().sortingOrder = -1;
            stage.Add(hills);
            confetti = new Confetti(stage, factory.Material);
            hills.SetActive(false);
        }

        /// <summary>Makes the dancers of a hunt, when it begins, so that nothing has to be made when the last one is found.</summary>
        public void Prepare(IReadOnlyList<string> species)
        {
            RemoveDancers();
            for (int i = 0; i < species.Count; i++)
                dancers.Add(Make(species[i], i + 1));
        }

        public void Tick(HuntGame game, float seconds)
        {
            time += seconds;
            bool isStart = game.Phase == GamePhase.Start;
            bool isDance = game.Phase == GamePhase.Party && game.IsDancing;
            IsShown = isStart || isDance;
            hills.SetActive(IsShown);
            if (isStart && greeter == null)
            {
                greeter = Make(Species.InHunt[greeted++ % Species.InHunt.Count], 1);
                greeterMeters = greeter.Bounds.size.y;
            }
            if (!isStart && greeter != null)
            {
                Clear.Away(greeter.gameObject);
                greeter = null;
            }
            if (greeter != null)
                PlaceGreeter();
            if (isDance != isParty)
            {
                isParty = isDance;
                foreach (CreatureView dancer in dancers)
                    dancer.gameObject.SetActive(isDance);
                if (isDance)
                    foreach (CreatureView dancer in dancers)
                        dancer.PlayDance();
            }
            if (isDance)
                PlaceDancers();
            confetti.Tick(isDance, seconds);
        }

        /// <summary>The creature of the picture under a finger does a trick. Gives false when there is none.</summary>
        public bool Tap(Vector2 finger)
        {
            if (!IsShown)
                return false;
            Ray ray = stage.Camera.ScreenPointToRay(finger);
            CreatureView touched = null;
            float nearest = float.PositiveInfinity;
            foreach (CreatureView view in greeter != null ? new List<CreatureView> { greeter } : dancers)
                if (view.Bounds.IntersectRay(ray, out float distance) && distance < nearest)
                {
                    touched = view;
                    nearest = distance;
                }
            if (touched != null)
                touched.PlayTrick();
            return touched != null;
        }

        CreatureView Make(string species, int number)
        {
            CreatureView view = CreatureView.Make(stage.transform, factory);
            view.Show(new HiddenCreature(number, species, new PoseData(new Vec3(0, 0, 0), 0, 0, 0, 1), Band.Open, PropKind.None, false, 1));
            stage.Add(view.gameObject);
            view.gameObject.SetActive(false);
            return view;
        }

        // It bobs behind the play button and looks about. Its face can always be seen, also that of the ones with a leaf or horns on top.
        void PlaceGreeter()
        {
            float up = Mathf.SmoothStep(0, 1, 0.75f + 0.7f * Mathf.Sin(time * 1.1f));
            Place(greeter, 0, GreeterFeet - 0.025f * (1 - up), GreeterHeight, Near, greeterMeters);
            greeter.gameObject.SetActive(true);
            if (time % SecondsBetweenTricks < 0.05f && greeter.Move == Move.Idle)
                greeter.PlayTooFar();
        }

        // Up to four stand in one row, and more in two.
        void PlaceDancers()
        {
            int back = dancers.Count > 4 ? dancers.Count / 2 : 0, front = dancers.Count - back;
            for (int i = 0; i < dancers.Count; i++)
            {
                bool isBack = i < back;
                int count = isBack ? back : front, column = isBack ? i : i - back;
                float step = Mathf.Min(0.31f, 0.9f * stage.Camera.aspect / count);
                float feet = back == 0 ? OnlyFeet : isBack ? BackFeet : FrontFeet;
                Place(dancers[i], (column - (count - 1) / 2f) * step, feet, DancerHeight, isBack ? Far : Near);
            }
        }

        /// <param name="x">From the middle, in parts of the screen's height.</param>
        void Place(CreatureView view, float x, float feet, float height, float distance, float meters = SpotFinder.CreatureHeight)
        {
            float screen = 2 * stage.HalfView(distance).y;
            view.transform.localPosition = new Vector3(x * screen, (feet - 0.5f) * screen, distance);
            // Turned to the camera and seen a little from above, so that its shadow shows.
            view.transform.localRotation = Quaternion.Euler(-12, 0, 0) * Quaternion.Euler(0, 180, 0);
            view.transform.localScale = Vector3.one * (height * screen / meters);
        }

        static Mesh MakeHills()
        {
            var shape = new SoftMesh();
            float up = Behind * 0.364f;
            void Hill(float x, float top, float wide, float z, Color32 low, Color32 high) =>
                shape.AddShape(HillPoints(x * up, top * up, wide * up, Behind + z, out Vector3[] normals), normals, HillColors(low, high), HillCorners());
            Hill(-0.9f, 0.5f, 1.5f, 3, new Color32(120, 190, 110, 255), new Color32(150, 215, 135, 255));
            Hill(1.0f, 0.56f, 1.4f, 2, new Color32(110, 185, 100, 255), new Color32(140, 210, 125, 255));
            Hill(0.0f, 0.36f, 3.2f, 0, new Color32(80, 165, 75, 255), new Color32(125, 205, 95, 255));
            var white = new Color32(255, 255, 255, 255);
            var gray = new Color32(225, 238, 248, 255);
            foreach ((float x, float y, float size) in new[] { (-0.95f, 0.72f, 1f), (0.85f, 0.82f, 0.8f) })
                foreach ((float dx, float dy, float r) in new[] { (0f, 0f, 0.13f), (-0.14f, -0.03f, 0.09f), (0.15f, -0.02f, 0.1f) })
                    shape.AddBall(new Vector3((x + dx * size) * up, (y + dy * size) * up, Behind + 4), new Vector3(r * 1.25f, r, r) * size * up, gray, white, isLarge: true);
            return shape.ToMesh("Hills");
        }

        // A hill is the smooth upper edge of a wide low ball, with its front straight down.
        const int HillSteps = 32;

        static Vector3[] HillPoints(float x, float top, float wide, float z, out Vector3[] normals)
        {
            var points = new Vector3[(HillSteps + 1) * 2];
            normals = new Vector3[points.Length];
            for (int i = 0; i <= HillSteps; i++)
            {
                float across = i * 2f / HillSteps - 1;
                float y = top - wide * 0.35f * across * across;
                points[i * 2] = new Vector3(x + across * wide, y, z);
                points[i * 2 + 1] = new Vector3(x + across * wide, -Behind, z);
                normals[i * 2] = new Vector3(across * 0.5f, 1, -0.5f).normalized;
                normals[i * 2 + 1] = new Vector3(0, 0.6f, -0.8f);
            }
            return points;
        }

        static Color32[] HillColors(Color32 low, Color32 high)
        {
            var colors = new Color32[(HillSteps + 1) * 2];
            for (int i = 0; i < colors.Length; i++)
                colors[i] = i % 2 == 0 ? high : low;
            return colors;
        }

        static int[] HillCorners()
        {
            var corners = new List<int>();
            for (int i = 0; i < HillSteps; i++)
                corners.AddRange(new[] { i * 2, i * 2 + 2, i * 2 + 1, i * 2 + 1, i * 2 + 2, i * 2 + 3 });
            return corners.ToArray();
        }

        void RemoveDancers()
        {
            foreach (CreatureView dancer in dancers)
                if (dancer != null)
                    Clear.Away(dancer.gameObject);
            dancers.Clear();
            isParty = false;
        }

        public void Dispose()
        {
            RemoveDancers();
            confetti.Dispose();
            Clear.Away(hillsMesh);
        }
    }
}
