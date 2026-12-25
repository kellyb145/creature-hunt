using CreatureHunt.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CreatureHunt.Game
{
    /// <summary>
    /// The plain gear on the start screen. A grown-up holds it for 3 seconds to get to the test screen. It also opens the test
    /// screen when the app starts, if that was used last.
    /// </summary>
    public sealed class TestScreenDoor : MonoBehaviour
    {
        const float SecondsToHold = 3;
        const int Teeth = 8;
        const int PictureSize = 128;

        [SerializeField] Canvas canvas;
        [SerializeField] HuntDirector director;
        [SerializeField] string buildSha = "";

        GameObject gear;
        Texture2D picture;

        public RectTransform Gear => (RectTransform)gear.transform;

        void Start()
        {
            picture = Draw();
            gear = new GameObject("Gear", typeof(RectTransform), typeof(RawImage), typeof(HoldButton));
            gear.transform.SetParent(canvas.transform, false);
            gear.GetComponent<RawImage>().texture = picture;
            gear.GetComponent<HoldButton>().WaitFor(SecondsToHold, AppScreens.OpenTest);
            float size = Screen.height * 0.09f;
            Gear.anchorMin = Gear.anchorMax = Gear.pivot = Vector2.one;
            Gear.sizeDelta = Vector2.one * size;
            Gear.anchoredPosition = Vector2.one * (-0.3f * size);

            var label = new GameObject("Build", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(gear.transform, false);
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = Mathf.RoundToInt(size * 0.25f);
            label.alignment = TextAnchor.UpperRight;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.raycastTarget = false;
            label.text = buildSha.Length == 0 ? "" : "Build " + buildSha;
            label.rectTransform.anchorMin = new Vector2(0, -0.4f);
            label.rectTransform.anchorMax = new Vector2(1, -0.05f);
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;

            AppScreens.OpenLast();
        }

        void Update() => gear.SetActive(director.Game.Phase == GamePhase.Start);

        void OnDestroy() => Destroy(picture);

        static Texture2D Draw()
        {
            var drawn = new Texture2D(PictureSize, PictureSize, TextureFormat.RGBA32, false);
            const float middle = (PictureSize - 1) / 2f;
            for (int y = 0; y < PictureSize; y++)
                for (int x = 0; x < PictureSize; x++)
                {
                    float far = new Vector2(x - middle, y - middle).magnitude / middle;
                    bool isTooth = Mathf.Cos(Mathf.Atan2(y - middle, x - middle) * Teeth) > 0;
                    bool isGear = far > 0.32f && far < (isTooth ? 0.98f : 0.74f);
                    drawn.SetPixel(x, y, isGear ? new Color(1, 1, 1, 0.8f) : Color.clear);
                }
            drawn.Apply();
            return drawn;
        }
    }
}
