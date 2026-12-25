using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CreatureHunt.Core;
using CreatureHunt.Game;
using Unity.Profiling;
using UnityEngine;

namespace CreatureHunt.Pretend
{
    /// <summary>
    /// Pictures of every creature and prop close up, far away from the pretend room, and a count of what the heaviest round
    /// costs to draw. The creatures are seen exactly as in the pictures they were designed by: from three quarters, the front,
    /// the side, the back, and in the middle of a hop.
    /// </summary>
    sealed class PretendGallery
    {
        const int Width = 2000, Height = 520, Columns = 5;
        static readonly Color Paper = new Color(0.992f, 0.965f, 0.918f);
        static readonly Vector3 Away = new Vector3(100, 0, 0);

        readonly CreatureFactory factory;
        readonly Action<Texture2D, string> save;
        readonly Action<bool, string> check;

        public PretendGallery(CreatureFactory factory, Action<Texture2D, string> save, Action<bool, string> check)
        {
            this.factory = factory;
            this.save = save;
            this.check = check;
        }

        public IEnumerator Run()
        {
            var place = new GameObject("Gallery");
            place.transform.position = Away;
            Camera camera = new GameObject("Gallery camera").AddComponent<Camera>();
            camera.transform.SetParent(place.transform, false);
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.Color;
            camera.backgroundColor = Paper;
            camera.nearClipPlane = 0.05f;

            foreach (string species in Species.InHunt)
                Portrait(place.transform, camera, species);
            string[] behind = { "ladybug", "bat", "unicorn" };
            PropKind[] props = { PropKind.Bush, PropKind.Log, PropKind.Box };
            for (int i = 0; i < props.Length; i++)
                yield return PropPictures(place.transform, camera, props[i], behind[i], i);
            yield return CountDrawing(place.transform, camera);
            UnityEngine.Object.Destroy(place);
        }

        void Portrait(Transform place, Camera camera, string species)
        {
            camera.transform.localPosition = new Vector3(0, 0.33f, 1.5f);
            camera.transform.localRotation = Quaternion.Euler(0.115f * Mathf.Rad2Deg, 180, 0);
            camera.fieldOfView = 2 * Mathf.Atan(0.42f / (Width / (float)Columns / Height) / 2 / 1.5f) * Mathf.Rad2Deg;
            float[] turns = { 0.5f, 0, Mathf.PI / 2, Mathf.PI, 0.35f };
            var picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            for (int i = 0; i < Columns; i++)
            {
                ICreatureBody body = factory.Make(species);
                body.Root.transform.SetParent(place, false);
                body.Root.transform.localRotation = Quaternion.Euler(0, turns[i] * Mathf.Rad2Deg, 0);
                var motion = new CreatureMotion(0);
                motion.Tick(0.3f);
                if (i == Columns - 1)
                {
                    motion.Play(Move.Trick);
                    motion.Tick(0.42f * CreatureMotion.FoundSeconds);
                    // Without the turn, to see its face.
                    body.Root.transform.localRotation *= Quaternion.Euler(0, -motion.Turn, 0);
                }
                body.Show(motion);
                Render(camera, picture, i * Width / Columns, Width / Columns);
                UnityEngine.Object.DestroyImmediate(body.Root);
            }
            picture.Apply();
            save(picture, "9-creature-" + species);
            UnityEngine.Object.Destroy(picture);
        }

        // Hidden, peeking, going down, found, and as it is left behind. Seen by a child who stands 1.5 m away.
        IEnumerator PropPictures(Transform place, Camera camera, PropKind prop, string species, int number)
        {
            camera.transform.localPosition = new Vector3(0, 1, 1.5f);
            camera.transform.localRotation = Quaternion.LookRotation(new Vector3(0, 0.2f, 0.05f) - camera.transform.localPosition);
            camera.fieldOfView = 28;
            CreatureView view = CreatureView.Make(place, factory);
            view.enabled = false;
            view.Show(new HiddenCreature(1, species, new PoseData(new Vec3(0, 0, 0), 0, 0, 0, 1), Band.Tucked, prop, prop == PropKind.Box, 1));
            var picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            // Unity works out the moving parts once in each frame.
            IEnumerator Shoot(int column)
            {
                yield return null;
                yield return new WaitForEndOfFrame();
                Render(camera, picture, column * Width / Columns, Width / Columns);
            }
            void Pass(float seconds)
            {
                for (int i = Mathf.RoundToInt(seconds * 30); i > 0; i--)
                    view.Tick(1f / 30);
            }

            Pass(1);
            yield return Shoot(0);
            for (int i = 0; i < 400 && view.Move != Move.Peek; i++)
                view.Tick(1f / 30);
            Pass(CreatureMotion.PeekSeconds / 2);
            yield return Shoot(1);
            Pass(2);
            view.PlayFound();
            Pass(0.17f);
            yield return Shoot(2);
            Pass(0.6f);
            yield return Shoot(3);
            Pass(3);
            yield return Shoot(4);
            picture.Apply();
            save(picture, $"9-prop-{number + 1}-{prop}-hidden-to-found");
            UnityEngine.Object.Destroy(picture);
            UnityEngine.Object.DestroyImmediate(view.gameObject);
        }

        static void Render(Camera camera, Texture2D picture, int x, int width)
        {
            RenderTexture target = RenderTexture.GetTemporary(width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            picture.ReadPixels(new Rect(0, 0, width, Height), x, 0);
            RenderTexture.active = null;
            camera.targetTexture = null;
            RenderTexture.ReleaseTemporary(target);
        }

        // Unity counts what it draws in each frame. The same frame without the creatures is taken off.
        IEnumerator CountDrawing(Transform place, Camera camera)
        {
            var views = new List<CreatureView>();
            string[] heaviest = Species.InHunt.Where(species => species != "sprout").ToArray();
            PropKind[] props = { PropKind.Bush, PropKind.Log, PropKind.Box };
            for (int i = 0; i < heaviest.Length; i++)
            {
                CreatureView view = CreatureView.Make(place, factory);
                view.Show(new HiddenCreature(i + 1, heaviest[i], new PoseData(new Vec3(-1.05f + i % 4 * 0.7f, 0, -(i / 4) * 0.8f), 0, 0, 0, 1),
                    Band.Tucked, props[i % 3], i % 3 == 2, 1));
                views.Add(view);
            }
            camera.transform.localPosition = new Vector3(0, 1.4f, 2.6f);
            camera.transform.localRotation = Quaternion.LookRotation(new Vector3(0, 0.1f, -0.3f) - camera.transform.localPosition);
            camera.fieldOfView = 50;
            camera.depth = 10;
            camera.enabled = true;

            using ProfilerRecorder draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            using ProfilerRecorder batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            using ProfilerRecorder passes = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            using ProfilerRecorder triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            long[] Now() => new[] { draws.LastValue, batches.LastValue, passes.LastValue, triangles.LastValue };
            string Difference(long[] with, long[] without) =>
                $"{with[0] - without[0]} draw calls, {with[1] - without[1]} batches, {with[2] - without[2]} material changes, {with[3] - without[3]} triangles";

            yield return new WaitForSeconds(0.5f);
            long[] hidden = Now();
            yield return new WaitForEndOfFrame();
            save(ScreenCapture.CaptureScreenshotAsTexture(), "9-round-of-8-hidden");
            foreach (CreatureView view in views)
                view.PlayFound();
            yield return new WaitForSeconds(0.8f);
            long[] sparkling = Now();
            yield return new WaitForEndOfFrame();
            save(ScreenCapture.CaptureScreenshotAsTexture(), "9-round-of-8-all-found-at-once");
            foreach (CreatureView view in views)
                view.gameObject.SetActive(false);
            yield return new WaitForSeconds(0.2f);
            long[] nothing = Now();
            check(draws.Valid && hidden[0] > nothing[0], "gallery: nothing was counted");
            Debug.Log("SHOTS: a round of 8 with props: " + Difference(hidden, nothing));
            Debug.Log("SHOTS: the same, with all 8 sparkling: " + Difference(sparkling, nothing));
            Debug.Log("SHOTS: the empty picture alone: " + string.Join(", ", nothing));
            check(hidden[0] - nothing[0] <= 16, "gallery: a round of 8 takes more than 16 draw calls");
            check(sparkling[3] - nothing[3] <= 30000, "gallery: a round of 8 has more than 30,000 triangles");
        }
    }
}
