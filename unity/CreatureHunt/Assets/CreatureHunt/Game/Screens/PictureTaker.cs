using System;
using UnityEngine;

namespace CreatureHunt.Game
{
    /// <summary>
    /// Takes small pictures of things made in code, with nothing behind them, so that buttons look just like the creatures. All
    /// are taken once when the game starts.
    /// </summary>
    sealed class PictureTaker : IDisposable
    {
        const float FieldOfView = 20;
        static readonly Vector3 Away = new Vector3(0, -600, 0);

        readonly Material material;
        readonly GameObject place;
        readonly Camera camera;

        public PictureTaker(Material material)
        {
            this.material = material;
            place = new GameObject("Pictures");
            place.transform.position = Away;
            camera = new GameObject("Picture camera").AddComponent<Camera>();
            camera.transform.SetParent(place.transform, false);
            camera.enabled = false;
            camera.cullingMask = 1 << Stage.Layer;
            camera.clearFlags = CameraClearFlags.Color;
            camera.backgroundColor = Color.clear;
            camera.allowHDR = false;
            camera.fieldOfView = FieldOfView;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 20;
        }

        /// <summary>A picture of something flat that lies down, seen from above. It is square, and this many units wide.</summary>
        public Texture2D TakeFlat(SoftMesh shape, float units, int pixels)
        {
            Mesh mesh = shape.ToMesh("Picture");
            GameObject thing = Stage.MakeThing("Thing", mesh, material);
            Texture2D taken = Take(thing, Vector3.zero, Quaternion.LookRotation(Vector3.down, Vector3.forward), units, pixels);
            Clear.Away(mesh);
            return taken;
        }

        /// <summary>Takes a picture and throws the thing away.</summary>
        public Texture2D Take(GameObject thing, Vector3 middle, Quaternion view, float units, int pixels)
        {
            thing.transform.SetParent(place.transform, false);
            foreach (Transform part in thing.GetComponentsInChildren<Transform>(true))
                part.gameObject.layer = Stage.Layer;
            float distance = units / 2 / Mathf.Tan(FieldOfView / 2 * Mathf.Deg2Rad);
            camera.transform.localRotation = view;
            camera.transform.localPosition = middle - view * Vector3.forward * distance;

            RenderTexture target = RenderTexture.GetTemporary(pixels, pixels, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4);
            RenderTexture before = RenderTexture.active;
            camera.targetTexture = target;
            camera.Render();
            camera.targetTexture = null;
            RenderTexture.active = target;
            var picture = new Texture2D(pixels, pixels, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            picture.ReadPixels(new Rect(0, 0, pixels, pixels), 0, 0, false);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(target);
            if (Application.isPlaying)
                thing.SetActive(false);
            Clear.Away(thing);

            Color32[] colors = picture.GetPixels32();
            Unmix(colors);
            picture.SetPixels32(colors);
            picture.Apply(true, true);
            return picture;
        }

        // The camera mixed the edges with black. The screen mixes them again with what is behind, so that has to come out, and the
        // empty places next to an edge take its color.
        static void Unmix(Color32[] colors)
        {
            Color32 last = Color.white;
            for (int i = 0; i < colors.Length; i++)
            {
                Color32 c = colors[i];
                if (c.a == 0)
                {
                    colors[i] = new Color32(last.r, last.g, last.b, 0);
                    continue;
                }
                byte Full(byte part) => (byte)Mathf.Min(255, part * 255 / c.a);
                colors[i] = last = new Color32(Full(c.r), Full(c.g), Full(c.b), c.a);
            }
        }

        public void Dispose() => Clear.Away(place);
    }
}
